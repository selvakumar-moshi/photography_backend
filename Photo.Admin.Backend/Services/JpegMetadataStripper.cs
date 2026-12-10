namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Makes the metadata-free "judging copy" of a contest JPEG without re-encoding it, so the pixels are
    /// bit-for-bit identical to the original.
    ///
    /// Removed: EXIF (camera owner/artist, copyright, camera and lens serial numbers, GPS, dates, embedded
    /// thumbnail), XMP, IPTC/Photoshop (APP13), MPF secondary images, comments (COM), every other APPn block,
    /// JFIF thumbnails and any bytes after the end-of-image marker.
    ///
    /// Kept, because removing them would change how the photograph looks:
    /// the JFIF header (without thumbnail), the ICC colour profile (APP2 "ICC_PROFILE"), the Adobe colour-transform
    /// marker (APP14 "Adobe") and the EXIF Orientation value, re-written as a minimal EXIF block holding only that tag.
    /// </summary>
    public static class JpegMetadataStripper
    {
        private const byte SOI = 0xD8, EOI = 0xD9, SOS = 0xDA, TEM = 0x01, COM = 0xFE;
        private const byte APP0 = 0xE0, APP1 = 0xE1, APP2 = 0xE2, APP14 = 0xEE, APP15 = 0xEF;

        private static readonly byte[] JfifId = "JFIF\0"u8.ToArray();
        private static readonly byte[] ExifId = "Exif\0\0"u8.ToArray();
        private static readonly byte[] IccId = "ICC_PROFILE\0"u8.ToArray();
        private static readonly byte[] AdobeId = "Adobe"u8.ToArray();

        /// <exception cref="InvalidDataException">The bytes are not a well-formed JPEG.</exception>
        public static byte[] Strip(ReadOnlySpan<byte> src)
        {
            if (src.Length < 4 || src[0] != 0xFF || src[1] != SOI)
                throw new InvalidDataException("Not a JPEG file.");

            var orientation = ReadOrientation(src);
            using var output = new MemoryStream(src.Length);
            output.Write([0xFF, SOI]);

            var orientationWritten = false;
            var pos = 2;
            while (pos < src.Length)
            {
                // ── Marker ──
                if (src[pos] != 0xFF) throw new InvalidDataException("Corrupt JPEG: expected a marker.");
                while (pos < src.Length && src[pos] == 0xFF) pos++; // fill bytes
                if (pos >= src.Length) break;
                var marker = src[pos++];

                if (marker == EOI) break;
                if (marker == TEM || (marker >= 0xD0 && marker <= 0xD7)) // stand-alone markers (no length)
                {
                    output.Write([0xFF, marker]);
                    continue;
                }
                if (marker == SOI || marker == 0x00) throw new InvalidDataException("Corrupt JPEG: unexpected marker.");

                if (pos + 2 > src.Length) throw new InvalidDataException("Corrupt JPEG: truncated segment.");
                var length = (src[pos] << 8) | src[pos + 1];
                if (length < 2 || pos + length > src.Length) throw new InvalidDataException("Corrupt JPEG: bad segment length.");
                var payload = src.Slice(pos + 2, length - 2);
                pos += length;

                var isApp = marker >= APP0 && marker <= APP15;
                if (isApp || marker == COM)
                {
                    if (marker == APP0 && payload.StartsWith(JfifId) && payload.Length >= 14)
                        WriteJfifWithoutThumbnail(output, payload);
                    else if (marker == APP2 && payload.StartsWith(IccId))
                        WriteSegment(output, marker, payload);
                    else if (marker == APP14 && payload.StartsWith(AdobeId))
                        WriteSegment(output, marker, payload);
                    // everything else (EXIF, XMP, IPTC, MPF, maker data, comments…) is dropped
                    continue;
                }

                // First image-structure segment: put the orientation-only EXIF block in front of it.
                if (!orientationWritten)
                {
                    if (orientation is > 1 and <= 8) WriteOrientationExif(output, orientation.Value);
                    orientationWritten = true;
                }

                WriteSegment(output, marker, payload);

                if (marker == SOS)
                {
                    // ── Entropy-coded scan data: copy up to the next real marker ──
                    var start = pos;
                    while (pos < src.Length)
                    {
                        if (src[pos] == 0xFF && pos + 1 < src.Length)
                        {
                            var next = src[pos + 1];
                            if (next == 0x00 || (next >= 0xD0 && next <= 0xD7)) { pos += 2; continue; } // stuffed byte / restart marker
                            if (next == 0xFF) { pos++; continue; } // fill byte before a marker
                            break;
                        }
                        pos++;
                    }
                    output.Write(src[start..pos]);
                }
            }

            // Anything after EOI (camera trailers, appended preview images) is not copied.
            output.Write([0xFF, EOI]);
            return output.ToArray();
        }

        /// <summary>EXIF Orientation (1-8) from the first EXIF block before the image data, or null.</summary>
        public static int? ReadOrientation(ReadOnlySpan<byte> src)
        {
            var pos = 2;
            while (pos + 4 <= src.Length && src[pos] == 0xFF)
            {
                while (pos < src.Length && src[pos] == 0xFF) pos++;
                if (pos >= src.Length) return null;
                var marker = src[pos++];
                if (marker == SOS || marker == EOI) return null;
                if (marker == TEM || (marker >= 0xD0 && marker <= 0xD7)) continue;
                if (pos + 2 > src.Length) return null;
                var length = (src[pos] << 8) | src[pos + 1];
                if (length < 2 || pos + length > src.Length) return null;
                var payload = src.Slice(pos + 2, length - 2);
                pos += length;

                if (marker == APP1 && payload.StartsWith(ExifId))
                    return OrientationFromTiff(payload[ExifId.Length..]);
            }
            return null;
        }

        private static int? OrientationFromTiff(ReadOnlySpan<byte> tiff)
        {
            if (tiff.Length < 8) return null;
            bool little;
            if (tiff[0] == 'I' && tiff[1] == 'I') little = true;
            else if (tiff[0] == 'M' && tiff[1] == 'M') little = false;
            else return null;

            if (U16(tiff, 2, little) != 42) return null;
            var ifd = U32(tiff, 4, little);
            if (ifd < 8 || ifd + 2 > tiff.Length) return null;
            var count = U16(tiff, (int)ifd, little);
            for (var i = 0; i < count; i++)
            {
                var entry = (int)ifd + 2 + i * 12;
                if (entry + 12 > tiff.Length) return null;
                if (U16(tiff, entry, little) != 0x0112) continue;   // Orientation
                if (U16(tiff, entry + 2, little) != 3) return null;  // SHORT
                var value = U16(tiff, entry + 8, little);
                return value is >= 1 and <= 8 ? value : null;
            }
            return null;
        }

        private static int U16(ReadOnlySpan<byte> b, int o, bool little) =>
            little ? b[o] | (b[o + 1] << 8) : (b[o] << 8) | b[o + 1];

        private static long U32(ReadOnlySpan<byte> b, int o, bool little) => little
            ? (uint)(b[o] | (b[o + 1] << 8) | (b[o + 2] << 16)) | ((uint)b[o + 3] << 24)
            : ((uint)b[o] << 24) | (uint)((b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3]);

        private static void WriteSegment(Stream output, byte marker, ReadOnlySpan<byte> payload)
        {
            var length = payload.Length + 2;
            output.Write([0xFF, marker, (byte)(length >> 8), (byte)length]);
            output.Write(payload);
        }

        /// <summary>JFIF APP0 with version and density kept and the thumbnail size set to 0x0.</summary>
        private static void WriteJfifWithoutThumbnail(Stream output, ReadOnlySpan<byte> payload)
        {
            Span<byte> jfif = stackalloc byte[14];
            payload[..12].CopyTo(jfif); // "JFIF\0" + version(2) + units(1) + Xdensity(2) + Ydensity(2)
            jfif[12] = 0;
            jfif[13] = 0;
            WriteSegment(output, APP0, jfif);
        }

        /// <summary>Minimal big-endian EXIF block: IFD0 with a single Orientation entry.</summary>
        private static void WriteOrientationExif(Stream output, int orientation)
        {
            byte[] payload =
            [
                .. ExifId,
                (byte)'M', (byte)'M', 0x00, 0x2A, 0x00, 0x00, 0x00, 0x08, // TIFF header, IFD0 at offset 8
                0x00, 0x01,                                                 // one entry
                0x01, 0x12, 0x00, 0x03, 0x00, 0x00, 0x00, 0x01,             // Orientation, SHORT, count 1
                0x00, (byte)orientation, 0x00, 0x00,                        // value
                0x00, 0x00, 0x00, 0x00                                      // no next IFD
            ];
            WriteSegment(output, APP1, payload);
        }
    }
}
