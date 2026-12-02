using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    public record StoredFile(string Key, string ContentType, long SizeBytes, string OriginalFileName);

    /// <summary>
    /// Uploads contest images to S3. Files are validated by size, extension AND magic bytes
    /// (the client-supplied Content-Type is not trusted). Objects are written with SSE-S3 encryption
    /// and served through short-lived pre-signed URLs by default, so the bucket can remain private.
    /// </summary>
    public class S3StorageService : IStorageService
    {
        private static readonly Dictionary<string, string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".jpeg"] = "image/jpeg",
            [".png"] = "image/png",
            [".webp"] = "image/webp"
        };

        private readonly IAmazonS3 _s3;
        private readonly PhotoUploadOptions _options;
        private readonly ILogger<S3StorageService> _logger;
        private readonly string _bucketName;
        private readonly string _region;

        // Dedicated, size-bounded cache for signed read URLs (one entry per image).
        private readonly MemoryCache _urlCache = new(new MemoryCacheOptions { SizeLimit = 50_000 });

        public S3StorageService(IAmazonS3 s3, IConfiguration configuration, IOptions<PhotoUploadOptions> options, ILogger<S3StorageService> logger)
        {
            _s3 = s3;
            _options = options.Value;
            _logger = logger;
            _bucketName = configuration["AWS:S3:BucketName"] ?? throw new InvalidOperationException("AWS:S3:BucketName is not configured");
            _region = configuration["AWS:S3:Region"] ?? configuration["AWS:Region"] ?? "ap-south-1";
        }

        public async Task<StoredFile> UploadImageAsync(IFormFile file, string ownerId, CancellationToken ct = default)
        {
            var contentType = await ValidateImageAsync(file, ct);
            var extension = contentType switch
            {
                "image/png" => ".png",
                "image/webp" => ".webp",
                _ => ".jpg"
            };

            var key = $"{_options.KeyPrefix.Trim('/')}/{ownerId}/{Guid.NewGuid():N}{extension}";

            await using var stream = file.OpenReadStream();
            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = stream,
                ContentType = contentType,
                ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256,
                AutoCloseStream = false
            };

            var response = await _s3.PutObjectAsync(request, ct);
            if (response.HttpStatusCode != System.Net.HttpStatusCode.OK)
                throw new AppException($"Image upload failed (S3 status {response.HttpStatusCode}).", System.Net.HttpStatusCode.BadGateway);

            _logger.LogInformation("Uploaded image to S3 key {Key} ({Size} bytes)", key, file.Length);
            return new StoredFile(key, contentType, file.Length, SanitizeFileName(file.FileName));
        }

        public async Task DeleteAsync(string key, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(key)) return;
            try
            {
                await _s3.DeleteObjectAsync(new DeleteObjectRequest { BucketName = _bucketName, Key = key }, ct);
            }
            catch (Exception ex)
            {
                // Orphaned objects are harmless; don't fail the user's request over cleanup.
                _logger.LogWarning(ex, "Failed to delete S3 object {Key}", key);
            }
        }

        public string GetReadUrl(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return string.Empty;

            if (!_options.UsePresignedUrls)
                return $"https://{_bucketName}.s3.{_region}.amazonaws.com/{key}";

            // Re-use the same signed URL for most of its lifetime. A fresh signature on every API call
            // gives the browser a new URL each time, so every page view re-downloads full-size images.
            return _urlCache.GetOrCreate($"s3url:{key}", entry =>
            {
                var lifetime = TimeSpan.FromMinutes(Math.Max(1, _options.PresignedUrlExpiryMinutes));
                // Hand the URL out for 75% of its validity so clients always get >= 25% of the lifetime left.
                entry.AbsoluteExpirationRelativeToNow = lifetime * 0.75;
                entry.Size = 1;

                return _s3.GetPreSignedURL(new GetPreSignedUrlRequest
                {
                    BucketName = _bucketName,
                    Key = key,
                    Verb = HttpVerb.GET,
                    Expires = DateTime.UtcNow.Add(lifetime),
                    // Let the viewer's browser (not shared proxies) cache the image while the URL is valid.
                    ResponseHeaderOverrides = new ResponseHeaderOverrides
                    {
                        CacheControl = $"private, max-age={(int)(lifetime * 0.75).TotalSeconds}"
                    }
                });
            })!;
        }

        private async Task<string> ValidateImageAsync(IFormFile file, CancellationToken ct)
        {
            if (file == null || file.Length == 0)
                throw new ValidationException("Image file is required.");

            if (file.Length < _options.MinFileSizeBytes || file.Length > _options.MaxFileSizeBytes)
                throw new ValidationException(
                    $"Image size must be between {_options.MinFileSizeMB} MB and {_options.MaxFileSizeMB} MB " +
                    $"(uploaded file is {file.Length / (1024d * 1024d):0.##} MB).");

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(ext) || !AllowedExtensions.ContainsKey(ext))
                throw new ValidationException("Only JPG, PNG or WEBP images are allowed.");

            var header = new byte[12];
            await using (var s = file.OpenReadStream())
            {
                var read = await s.ReadAtLeastAsync(header, header.Length, throwOnEndOfStream: false, ct);
                if (read < header.Length)
                    throw new ValidationException("The uploaded file is not a valid image.");
            }

            var detected = DetectImageType(header)
                ?? throw new ValidationException("The uploaded file is not a valid JPG, PNG or WEBP image.");

            return detected;
        }

        private static string? DetectImageType(byte[] h)
        {
            if (h[0] == 0xFF && h[1] == 0xD8 && h[2] == 0xFF) return "image/jpeg";
            if (h[0] == 0x89 && h[1] == 0x50 && h[2] == 0x4E && h[3] == 0x47) return "image/png";
            if (h[0] == 'R' && h[1] == 'I' && h[2] == 'F' && h[3] == 'F' &&
                h[8] == 'W' && h[9] == 'E' && h[10] == 'B' && h[11] == 'P') return "image/webp";
            return null;
        }

        private static string SanitizeFileName(string fileName)
        {
            var name = Path.GetFileName(fileName ?? string.Empty);
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Length > 200 ? name[..200] : name;
        }
    }
}
