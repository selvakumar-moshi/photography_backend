using Microsoft.Extensions.Options;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// DEVELOPMENT ONLY: stores images on local disk instead of S3, so the app can be run
    /// without AWS credentials. Files go to {ContentRoot}/uploads/{KeyPrefix}/{userId}/{guid}.{ext}
    /// and are served (without authentication) under <see cref="RequestPath"/>.
    /// Program.cs only registers this in the Development environment.
    /// </summary>
    public class LocalStorageService : IStorageService
    {
        public const string RequestPath = "/api/local-files";
        public const string FolderName = "uploads";

        private readonly PhotoUploadOptions _options;
        private readonly ILogger<LocalStorageService> _logger;
        private readonly string _root;

        public LocalStorageService(IWebHostEnvironment env, IOptions<PhotoUploadOptions> options, ILogger<LocalStorageService> logger)
        {
            _options = options.Value;
            _logger = logger;
            _root = GetRootPath(env);
            Directory.CreateDirectory(_root);
        }

        public static string GetRootPath(IWebHostEnvironment env) => Path.GetFullPath(Path.Combine(env.ContentRootPath, FolderName));

        public async Task<StoredFile> UploadImageAsync(IFormFile file, string ownerId, CancellationToken ct = default)
        {
            var contentType = await ImageFileValidator.ValidateAsync(file, _options, ct);
            var extension = ImageFileValidator.ExtensionFor(contentType);

            // Same key shape as S3; ownerId is a server-side id, Guard against path characters anyway.
            var safeOwner = string.Concat(ownerId.Where(char.IsLetterOrDigit));
            var key = $"{_options.KeyPrefix.Trim('/')}/{safeOwner}/{Guid.NewGuid():N}{extension}";

            var fullPath = ResolveKey(key);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);

            await using (var source = file.OpenReadStream())
            await using (var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write))
            {
                await source.CopyToAsync(target, ct);
            }

            _logger.LogInformation("Stored image locally at {Key} ({Size} bytes)", key, file.Length);
            return new StoredFile(key, contentType, file.Length, ImageFileValidator.SanitizeFileName(file.FileName));
        }

        public async Task PutAsync(string key, byte[] data, string contentType, string? downloadFileName, CancellationToken ct = default)
        {
            var fullPath = ResolveKey(key);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            await using var target = new FileStream(fullPath, FileMode.CreateNew, FileAccess.Write);
            await target.WriteAsync(data, ct);
            _logger.LogInformation("Stored file locally at {Key} ({Size} bytes)", key, data.Length);
        }

        public Task<byte[]> ReadAsync(string key, CancellationToken ct = default) => File.ReadAllBytesAsync(ResolveKey(key), ct);

        public Task DeleteAsync(string key, CancellationToken ct = default)
        {
            if (string.IsNullOrWhiteSpace(key)) return Task.CompletedTask;
            try
            {
                var fullPath = ResolveKey(key);
                if (File.Exists(fullPath)) File.Delete(fullPath);
            }
            catch (Exception ex)
            {
                // Orphaned files are harmless; don't fail the user's request over cleanup.
                _logger.LogWarning(ex, "Failed to delete local file {Key}", key);
            }
            return Task.CompletedTask;
        }

        public string GetReadUrl(string key)
        {
            if (string.IsNullOrWhiteSpace(key)) return string.Empty;
            var encoded = string.Join('/', key.Split('/').Select(Uri.EscapeDataString));
            return $"{RequestPath}/{encoded}";
        }

        /// <summary>Maps a storage key to a path, refusing anything that escapes the uploads folder.</summary>
        private string ResolveKey(string key)
        {
            var fullPath = Path.GetFullPath(Path.Combine(_root, key.Replace('/', Path.DirectorySeparatorChar)));
            if (!fullPath.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("Invalid storage key.");
            return fullPath;
        }
    }
}
