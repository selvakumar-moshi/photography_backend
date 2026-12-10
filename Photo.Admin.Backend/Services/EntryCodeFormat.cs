using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Formats for the two public identifiers used in blind judging.
    ///
    /// Contestant number: {EditionLetters}{YY}-{00001}, e.g. DJMPC27-00255. Sequential, admin/contestant facing.
    /// Photo entry code:  {Theme}-{YY}-{XXXXX},        e.g. WP-27-7K4Q9.  Random, carries nothing about the contestant,
    ///                    so photographs from the same person cannot be grouped by their codes.
    /// </summary>
    public static partial class EntryCodeFormat
    {
        /// <summary>Digits and capitals without the look-alikes 0/O, 1/I/L (31 symbols, 31^5 ≈ 28.6 million codes per theme and year).</summary>
        public const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
        public const int RandomLength = 5;

        /// <summary>
        /// Theme part of the entry code: WP = Wild Portraits, NS = NatureScapes, AV = Aerial View.
        /// Codes issued earlier with the old prefixes (WL, NA) stay valid and are not rewritten.
        /// </summary>
        public static string ThemeCode(PhotoTheme theme) => theme switch
        {
            PhotoTheme.Wildlife => "WP",
            PhotoTheme.Nature => "NS",
            PhotoTheme.AerialView => "AV",
            _ => theme.ToString().ToUpperInvariant()[..2]
        };

        /// <summary>True when the code starts with the current abbreviation of the theme.</summary>
        public static bool HasThemePrefix(string? code, PhotoTheme theme) =>
            code != null && code.StartsWith(ThemeCode(theme) + "-", StringComparison.Ordinal);

        /// <summary>"DJMPC 2027" → ("DJMPC", "27"). Falls back to the current UTC year when the edition has no year.</summary>
        public static (string Letters, string Year) ParseEdition(string? edition)
        {
            edition ??= string.Empty;
            var letters = new string(edition.Where(char.IsAsciiLetter).Select(char.ToUpperInvariant).ToArray());
            var year = YearPattern().Matches(edition).LastOrDefault()?.Value ?? DateTime.UtcNow.Year.ToString();
            return (letters.Length > 0 ? letters : "C", year[^2..]);
        }

        public static string ContestantNumber(string edition, long sequence)
        {
            var (letters, year) = ParseEdition(edition);
            return $"{letters}{year}-{sequence:D5}";
        }

        /// <summary>Counter document id, one sequence per edition (e.g. "contestant:DJMPC27").</summary>
        public static string ContestantCounterId(string edition)
        {
            var (letters, year) = ParseEdition(edition);
            return $"contestant:{letters}{year}";
        }

        public static string NewEntryCode(PhotoTheme theme, string edition)
        {
            var (_, year) = ParseEdition(edition);
            Span<char> random = stackalloc char[RandomLength];
            for (var i = 0; i < random.Length; i++)
                random[i] = Alphabet[RandomNumberGenerator.GetInt32(Alphabet.Length)];
            return $"{ThemeCode(theme)}-{year}-{random}";
        }

        /// <summary>Upper-cases and checks a code typed or passed in a URL; null when it is not a well-formed entry code.</summary>
        public static string? NormalizeEntryCode(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var code = value.Trim().ToUpperInvariant();
            return EntryCodePattern().IsMatch(code) ? code : null;
        }

        [GeneratedRegex(@"\d{4}")]
        private static partial Regex YearPattern();

        [GeneratedRegex(@"^[A-Z]{2}-\d{2}-[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{5}$")]
        private static partial Regex EntryCodePattern();
    }
}
