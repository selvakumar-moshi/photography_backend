using Photo.Admin.Backend.Models;

namespace Photo.Admin.Backend.Services
{
    /// <summary>
    /// Server-side calendar for registration rules. "Today" always comes from the server clock
    /// (converted to the configured contest time zone) — never from the client.
    /// </summary>
    public static class RegistrationCalendar
    {
        public static DateOnly Today(RegistrationOptions options, TimeProvider? clock = null)
        {
            var utcNow = (clock ?? TimeProvider.System).GetUtcNow();
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(utcNow, ResolveTimeZone(options.TimeZoneId)).DateTime);
        }

        /// <summary>Latest date of birth that has completed <paramref name="minimumAge"/> years on <paramref name="onDate"/>.</summary>
        public static DateOnly LatestEligibleBirthDate(DateOnly onDate, int minimumAge) => onDate.AddYears(-minimumAge);

        /// <summary>Age in completed years on <paramref name="onDate"/>.</summary>
        public static int AgeOn(DateOnly dateOfBirth, DateOnly onDate)
        {
            var age = onDate.Year - dateOfBirth.Year;
            if (dateOfBirth > onDate.AddYears(-age)) age--;
            return age;
        }

        private static TimeZoneInfo ResolveTimeZone(string? id)
        {
            if (string.IsNullOrWhiteSpace(id)) return TimeZoneInfo.Utc;
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { return TimeZoneInfo.Utc; }
            catch (InvalidTimeZoneException) { return TimeZoneInfo.Utc; }
        }
    }
}
