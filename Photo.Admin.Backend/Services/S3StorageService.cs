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
            var contentType = await ImageFileValidator.ValidateAsync(file, _options, ct);
            var extension = ImageFileValidator.ExtensionFor(contentType);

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
            return new StoredFile(key, contentType, file.Length, ImageFileValidator.SanitizeFileName(file.FileName));
        }

        public async Task PutAsync(string key, byte[] data, string contentType, string? downloadFileName, CancellationToken ct = default)
        {
            using var stream = new MemoryStream(data, writable: false);
            var request = new PutObjectRequest
            {
                BucketName = _bucketName,
                Key = key,
                InputStream = stream,
                ContentType = contentType,
                ServerSideEncryptionMethod = ServerSideEncryptionMethod.AES256,
                AutoCloseStream = false
            };
            if (!string.IsNullOrWhiteSpace(downloadFileName))
                request.Headers.ContentDisposition = $"inline; filename=\"{ImageFileValidator.SanitizeFileName(downloadFileName).Replace("\"", "")}\"";

            var response = await _s3.PutObjectAsync(request, ct);
            if (response.HttpStatusCode != System.Net.HttpStatusCode.OK)
                throw new AppException($"Image upload failed (S3 status {response.HttpStatusCode}).", System.Net.HttpStatusCode.BadGateway);
        }

        public async Task<byte[]> ReadAsync(string key, CancellationToken ct = default)
        {
            using var response = await _s3.GetObjectAsync(_bucketName, key, ct);
            await using var body = response.ResponseStream;
            using var buffer = new MemoryStream();
            await body.CopyToAsync(buffer, ct);
            return buffer.ToArray();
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

    }
}
