namespace Wink.Core.Notifications
{
    using System;

    /// <summary>
    /// Quiet hours: a range of minutes of the day in the household time zone. A start after the end wraps midnight,
    /// so 22:00 to 07:00 is quiet from ten in the evening until seven in the morning.
    /// Thread safety: safe for concurrent use.
    /// </summary>
    public static class QuietHours
    {
        #region Public-Members

        /// <summary>
        /// Minutes in a day.
        /// </summary>
        public const int MinutesPerDay = 1440;

        #endregion

        #region Public-Methods

        /// <summary>
        /// Whether a moment is inside quiet hours.
        /// </summary>
        /// <param name="startMinute">Start, minutes after midnight, or null for none.</param>
        /// <param name="endMinute">End, minutes after midnight, or null for none.</param>
        /// <param name="nowUtc">The moment.</param>
        /// <param name="zone">Household time zone.</param>
        /// <returns>True when quiet. False when either end is null or both are equal.</returns>
        /// <exception cref="ArgumentNullException">Thrown when zone is null.</exception>
        public static bool IsQuiet(int? startMinute, int? endMinute, DateTime nowUtc, TimeZoneInfo zone)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            if (startMinute == null || endMinute == null || startMinute.Value == endMinute.Value) return false;

            DateTime utc = nowUtc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc) : nowUtc.ToUniversalTime();
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
            int minute = local.Hour * 60 + local.Minute;
            int start = startMinute.Value;
            int end = endMinute.Value;
            if (start < end) return minute >= start && minute < end;
            return minute >= start || minute < end;
        }

        /// <summary>
        /// When the quiet hours that hold a moment end: the next time the clock in the household time zone reaches the end
        /// minute. A clock time skipped by a daylight saving change ends at the first valid minute after it.
        /// </summary>
        /// <param name="endMinute">End, minutes after midnight, 0 to 1439.</param>
        /// <param name="nowUtc">The moment.</param>
        /// <param name="zone">Household time zone.</param>
        /// <returns>The end, in UTC, after nowUtc.</returns>
        /// <exception cref="ArgumentNullException">Thrown when zone is null.</exception>
        public static DateTime EndUtc(int endMinute, DateTime nowUtc, TimeZoneInfo zone)
        {
            if (zone == null) throw new ArgumentNullException(nameof(zone));
            int minute = ((endMinute % MinutesPerDay) + MinutesPerDay) % MinutesPerDay;
            DateTime utc = nowUtc.Kind == DateTimeKind.Unspecified ? DateTime.SpecifyKind(nowUtc, DateTimeKind.Utc) : nowUtc.ToUniversalTime();
            DateTime local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
            DateTime end = DateTime.SpecifyKind(local.Date.AddMinutes(minute), DateTimeKind.Unspecified);
            if (end <= local) end = end.AddDays(1);
            for (int i = 0; i < 180 && zone.IsInvalidTime(end); i++) end = end.AddMinutes(1);
            DateTime result = TimeZoneInfo.ConvertTimeToUtc(end, zone);
            return result > utc ? result : utc;
        }

        /// <summary>
        /// The household time zone: the IANA zone in Cameras.TimeZone, or the server's own zone when it is not set or not known.
        /// </summary>
        /// <param name="timeZone">IANA time zone, such as America/Los_Angeles, or null.</param>
        /// <returns>Time zone.</returns>
        public static TimeZoneInfo Zone(string? timeZone)
        {
            if (String.IsNullOrWhiteSpace(timeZone)) return TimeZoneInfo.Local;
            TimeZoneInfo? zone;
            return TimeZoneInfo.TryFindSystemTimeZoneById(timeZone, out zone) && zone != null ? zone : TimeZoneInfo.Local;
        }

        #endregion
    }
}
