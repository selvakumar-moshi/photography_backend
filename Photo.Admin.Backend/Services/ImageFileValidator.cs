using Photo.Admin.Backend.Exceptions;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Shared upload checks for every storage backend (DJMPC 2027 rules): JPG/JPEG only and 1–5 MB.
    /// Any pixel dimensions, orientation and aspect ratio are accepted. The format is verified from the file's
    /// own bytes (JPEG signature and a readable frame header); the file name, extension and client-supplied
    /// Content-Type are never trusted on their own.
    /// </summary>
    public static class ImageFileValidator
    {
        public const string JpegContentType = "image/jpeg";
        public const string FormatMessage = "Only JPG / JPEG photographs are allowed.";

        private static readonly HashSet<string> AllowedExtensions = new(StringComparer.OrdinalIgnoreCase) { ".jpg", ".jpeg" };

        /// <summary>Validates the file and returns its content type (always image/jpeg).</summary>
        public static async Task<string> ValidateAsync(IFormFile file, PhotoUploadOptions options, CancellationToken ct)
        {
            if (file == null || file.Length == 0)
                throw new ValidationException("Please choose a photograph to upload.");

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrEmpty(ext) || !AllowedExtensions.Contains(ext))
                throw new ValidationException(FormatMessage);

            if (file.Length < options.MinFileSizeBytes || file.Length > options.MaxFileSizeBytes)
                throw new ValidationException(
                    $"The photograph must be between {options.MinFileSizeMB} MB and {options.MaxFileSizeMB} MB " +
                    $"(this file is {file.Length / (1024d * 1024d):0.##} MB).");

            await using var stream = file.OpenReadStream();
            // Small reads below: buffer them so a non-buffered request stream is not hit byte by byte.
            await using var buffered = new BufferedStream(stream, 64 * 1024);
            // Content check only: a real JPEG has a readable frame header. Its width and height are not restricted.
            _ = await JpegDimensions.ReadAsync(buffered, ct)
                ?? throw new ValidationException("The uploaded file is not a valid JPG / JPEG photograph.");

            return JpegContentType;
        }

        public static string ExtensionFor(string contentType) => ".jpg";

        public static string SanitizeFileName(string fileName)
        {
            var name = Path.GetFileName(fileName ?? string.Empty);
            foreach (var c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '_');
            return name.Length > 200 ? name[..200] : name;
        }
    }

    /// <summary>
    /// Reads a JPEG's pixel size from its start-of-frame (SOFn) header without decoding the image.
    /// Returns null when the bytes are not a JPEG (no SOI marker) or no frame header comes before the image data.
    /// </summary>
    public static class JpegDimensions
    {
        public static async Task<(int Width, int Height)?> ReadAsync(Stream s, CancellationToken ct)
        {
            var b2 = new byte[2];
            if (!await ReadExactAsync(s, b2, ct) || b2[0] != 0xFF || b2[1] != 0xD8) return null; // SOI

            var one = new byte[1];
            while (true)
            {
                // Next marker: 0xFF (possibly repeated as fill bytes) followed by the marker code.
                if (!await ReadExactAsync(s, one, ct)) return null;
                if (one[0] != 0xFF) return null;
                byte marker;
                do
                {
                    if (!await ReadExactAsync(s, one, ct)) return null;
                    marker = one[0];
                } while (marker == 0xFF);

                if (marker == 0xD8 || marker == 0x01 || (marker >= 0xD0 && marker <= 0xD7)) continue; // no length field
                if (marker == 0xD9 || marker == 0xDA) return null; // end of image / image data reached before any frame header

                if (!await ReadExactAsync(s, b2, ct)) return null;
                var length = (b2[0] << 8) | b2[1];
                if (length < 2) return null;

                if (IsStartOfFrame(marker))
                {
                    var sof = new byte[5]; // precision(1) height(2) width(2)
                    if (length < 7 || !await ReadExactAsync(s, sof, ct)) return null;
                    var height = (sof[1] << 8) | sof[2];
                    var width = (sof[3] << 8) | sof[4];
                    return width > 0 && height > 0 ? (width, height) : null;
                }

                if (!await SkipAsync(s, length - 2, ct)) return null;
            }
        }

        // SOF0–SOF15 except DHT (C4), JPG (C8) and DAC (CC).
        private static bool IsStartOfFrame(byte m) => m >= 0xC0 && m <= 0xCF && m != 0xC4 && m != 0xC8 && m != 0xCC;

        private static async Task<bool> ReadExactAsync(Stream s, byte[] buffer, CancellationToken ct) =>
            await s.ReadAtLeastAsync(buffer, buffer.Length, throwOnEndOfStream: false, ct) == buffer.Length;

        private static async Task<bool> SkipAsync(Stream s, int count, CancellationToken ct)
        {
            var buffer = new byte[Math.Min(count, 8192)];
            while (count > 0)
            {
                var read = await s.ReadAsync(buffer.AsMemory(0, Math.Min(count, buffer.Length)), ct);
                if (read == 0) return false;
                count -= read;
            }
            return true;
        }
    }
}
