using Microsoft.Extensions.Options;
using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Interface;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <inheritdoc cref="IJudgingImageService"/>
    public class JudgingImageService : IJudgingImageService
    {
        private readonly IStorageService _storage;
        private readonly PhotoUploadOptions _options;

        public JudgingImageService(IStorageService storage, IOptions<PhotoUploadOptions> options)
        {
            _storage = storage;
            _options = options.Value;
        }

        public async Task<string> CreateAsync(byte[] original, string entryCode, CancellationToken ct = default)
        {
            byte[] clean;
            try
            {
                clean = JpegMetadataStripper.Strip(original);
            }
            catch (InvalidDataException)
            {
                throw new ValidationException("The uploaded file is not a valid JPG / JPEG photograph.");
            }

            // Random suffix: a replaced image gets a new object, so the previous copy can be rolled back to or removed safely.
            // The key holds only the entry code — no contestant id — because it is visible in the image URL.
            var suffix = Guid.NewGuid().ToString("N")[..8];
            var key = $"{_options.JudgingKeyPrefix.Trim('/')}/{entryCode}-{suffix}.jpg";
            await _storage.PutAsync(key, clean, ImageFileValidator.JpegContentType, $"{entryCode}.jpg", ct);
            return key;
        }

        public string GetUrl(ContestPhoto photo) =>
            string.IsNullOrWhiteSpace(photo.JudgingKey) ? string.Empty : _storage.GetReadUrl(photo.JudgingKey);
    }
}
