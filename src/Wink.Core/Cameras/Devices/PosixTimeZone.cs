namespace Wink.Core.Cameras.Devices
{
    using System;
    using System.Globalization;
    using System.IO;
    using System.Linq;
    using System.Text;
    using System.Text.RegularExpressions;

    /// <summary>
    /// A time zone as cameras understand it: a standard offset, and the rules for daylight saving time, if any.
    /// </summary>
    public class PosixTimeZone
    {
        #region Public-Members

        /// <summary>
        /// Name of standard time, such as PST.
        /// </summary>
        public string StandardName { get; set; } = "UTC";

        /// <summary>
        /// Offset of standard time from UTC. Negative west of Greenwich.
        /// </summary>
        public TimeSpan StandardOffset { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// Name of daylight saving time, such as PDT, or null when there is none.
        /// </summary>
        public string? DaylightName { get; set; } = null;

        /// <summary>
        /// Offset of daylight saving time from UTC.
        /// </summary>
        public TimeSpan DaylightOffset { get; set; } = TimeSpan.Zero;

        /// <summary>
        /// When daylight saving time starts, as a POSIX rule such as M3.2.0/2, or null.
        /// </summary>
        public string? DaylightStart { get; set; } = null;

        /// <summary>
        /// When daylight saving time ends, as a POSIX rule such as M11.1.0/2, or null.
        /// </summary>
        public string? DaylightEnd { get; set; } = null;

        /// <summary>
        /// Offset from UTC in effect now, when known.
        /// </summary>
        public TimeSpan? CurrentOffset { get; set; } = null;

        /// <summary>
        /// Whether the zone has daylight saving time.
        /// </summary>
        public bool HasDaylightTime
        {
            get
            {
                return DaylightName != null && DaylightStart != null && DaylightEnd != null;
            }
        }

        #endregion

        #region Private-Members

        private static readonly Regex _Footer = new Regex(@"^(?<sn>[A-Za-z]{3,}|<[^>]+>)(?<so>[+-]?\d{1,2}(:\d{2}){0,2})((?<dn>[A-Za-z]{3,}|<[^>]+>)(?<do>[+-]?\d{1,2}(:\d{2}){0,2})?(,(?<start>[^,]+),(?<end>[^,]+))?)?$", RegexOptions.CultureInvariant);

        #endregion

        #region Public-Methods

        /// <summary>
        /// Read a zone by its IANA name, such as America/Los_Angeles.
        /// </summary>
        /// <param name="id">IANA name.</param>
        /// <returns>Zone.</returns>
        /// <exception cref="ArgumentException">Thrown when the name is not a known time zone.</exception>
        public static PosixTimeZone FromId(string id)
        {
            TimeZoneInfo zone = Find(id) ?? throw new ArgumentException("'" + id + "' is not a time zone such as America/Los_Angeles.");
            PosixTimeZone result = Read(zone);
            result.CurrentOffset = zone.GetUtcOffset(DateTime.UtcNow);
            return result;
        }

        /// <summary>
        /// Find a zone by its IANA name.
        /// </summary>
        /// <param name="id">IANA name.</param>
        /// <returns>Zone, or null.</returns>
        public static TimeZoneInfo? Find(string? id)
        {
            if (String.IsNullOrWhiteSpace(id) || id.Contains("..", StringComparison.Ordinal)) return null;
            TimeZoneInfo? zone;
            return TimeZoneInfo.TryFindSystemTimeZoneById(id.Trim(), out zone) ? zone : null;
        }

        /// <summary>
        /// Parse a POSIX TZ string, such as PST8PDT,M3.2.0,M11.1.0.
        /// </summary>
        /// <param name="text">Text.</param>
        /// <returns>Zone, or null when the text is not one.</returns>
        public static PosixTimeZone? Parse(string? text)
        {
            if (String.IsNullOrWhiteSpace(text)) return null;
            Match match = _Footer.Match(text.Trim());
            if (!match.Success) return null;

            PosixTimeZone zone = new PosixTimeZone();
            zone.StandardName = match.Groups["sn"].Value;

            // POSIX counts hours west of Greenwich, so its sign is the opposite of the usual one.
            zone.StandardOffset = -Offset(match.Groups["so"].Value);
            if (!match.Groups["dn"].Success) return zone;
            zone.DaylightName = match.Groups["dn"].Value;
            zone.DaylightOffset = match.Groups["do"].Success ? -Offset(match.Groups["do"].Value) : zone.StandardOffset + TimeSpan.FromHours(1);
            zone.DaylightStart = match.Groups["start"].Success ? match.Groups["start"].Value : "M3.2.0";
            zone.DaylightEnd = match.Groups["end"].Success ? match.Groups["end"].Value : "M11.1.0";
            return zone;
        }

        /// <summary>
        /// Write the zone in a camera's style.
        /// </summary>
        /// <param name="style">Style.</param>
        /// <returns>Text.</returns>
        public string Format(TimeZoneStyleEnum style)
        {
            switch (style)
            {
                case TimeZoneStyleEnum.Hikvision:
                    StringBuilder hik = new StringBuilder(Name(StandardName, "STD") + Hours(-StandardOffset, true, true));
                    if (HasDaylightTime)
                    {
                        hik.Append(Name(DaylightName!, "DST") + Hours(DaylightOffset - StandardOffset, false, true));
                        hik.Append("," + Rule(DaylightStart!, true) + "," + Rule(DaylightEnd!, true));
                    }

                    return hik.ToString();
                case TimeZoneStyleEnum.Gmt:
                    return "GMT" + Hours(StandardOffset, true, false);
                case TimeZoneStyleEnum.GmtNow:
                    return "GMT" + Hours(CurrentOffset ?? StandardOffset, true, false);
                case TimeZoneStyleEnum.Utc:
                    return "UTC" + Hours(StandardOffset, true, false);
                default:
                    StringBuilder posix = new StringBuilder(Name(StandardName, "STD") + Compact(-StandardOffset));
                    if (HasDaylightTime)
                    {
                        posix.Append(Name(DaylightName!, "DST"));
                        if (DaylightOffset - StandardOffset != TimeSpan.FromHours(1)) posix.Append(Compact(-DaylightOffset));
                        posix.Append("," + DaylightStart + "," + DaylightEnd);
                    }

                    return posix.ToString();
            }
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return Format(TimeZoneStyleEnum.Posix);
        }

        #endregion

        #region Private-Methods

        private static PosixTimeZone Read(TimeZoneInfo zone)
        {
            // The zone files end with the POSIX rule for the years after the last listed change: exactly what cameras need.
            foreach (string folder in new string[] { "/usr/share/zoneinfo", "/usr/lib/zoneinfo", "/usr/share/lib/zoneinfo" })
            {
                string file = Path.Combine(folder, zone.Id);
                if (!File.Exists(file)) continue;
                PosixTimeZone? parsed = Parse(Footer(File.ReadAllBytes(file)));
                if (parsed != null) return parsed;
            }

            return FromRules(zone);
        }

        private static string? Footer(byte[] file)
        {
            // TZif version 2 and later: the last line is the POSIX rule, between newlines.
            if (file.Length < 2 || file[file.Length - 1] != (byte)'\n') return null;
            int start = Array.LastIndexOf(file, (byte)'\n', file.Length - 2);
            if (start < 0) return null;
            return Encoding.ASCII.GetString(file, start + 1, file.Length - start - 2);
        }

        private static PosixTimeZone FromRules(TimeZoneInfo zone)
        {
            PosixTimeZone result = new PosixTimeZone { StandardName = Abbreviate(zone.StandardName, "STD"), StandardOffset = zone.BaseUtcOffset };
            DateTime now = DateTime.UtcNow;
            TimeZoneInfo.AdjustmentRule? rule = zone.GetAdjustmentRules().FirstOrDefault(r => r.DateStart <= now && r.DateEnd >= now && !r.DaylightTransitionStart.IsFixedDateRule && r.DaylightDelta != TimeSpan.Zero);
            if (rule == null) return result;
            result.StandardOffset = zone.BaseUtcOffset + rule.BaseUtcOffsetDelta;
            result.DaylightName = Abbreviate(zone.DaylightName, "DST");
            result.DaylightOffset = result.StandardOffset + rule.DaylightDelta;
            result.DaylightStart = Transition(rule.DaylightTransitionStart);
            result.DaylightEnd = Transition(rule.DaylightTransitionEnd);
            return result;
        }

        private static string Transition(TimeZoneInfo.TransitionTime time)
        {
            string rule = "M" + time.Month + "." + time.Week + "." + (int)time.DayOfWeek;
            // 2:00 is the POSIX default, and the zone files leave it out: write it the same way from Windows' own rules.
            if (time.TimeOfDay.TimeOfDay == TimeSpan.FromHours(2)) return rule;
            string at = time.TimeOfDay.Minute == 0 && time.TimeOfDay.Second == 0 ? time.TimeOfDay.Hour.ToString(CultureInfo.InvariantCulture) : time.TimeOfDay.ToString("H:mm", CultureInfo.InvariantCulture);
            return rule + "/" + at;
        }

        private static string Abbreviate(string name, string fallback)
        {
            string letters = new string(name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(w => w[0]).Where(Char.IsAsciiLetterUpper).ToArray());
            return letters.Length >= 3 && letters.Length <= 5 ? letters : fallback;
        }

        private static string Name(string name, string fallback)
        {
            // Names such as <-03> are valid POSIX, but cameras do not read them.
            return Regex.IsMatch(name, "^[A-Za-z]{3,}$") ? name : fallback;
        }

        private static TimeSpan Offset(string text)
        {
            bool negative = text.StartsWith('-');
            string[] parts = text.TrimStart('+', '-').Split(':');
            TimeSpan value = new TimeSpan(Int32.Parse(parts[0], CultureInfo.InvariantCulture), parts.Length > 1 ? Int32.Parse(parts[1], CultureInfo.InvariantCulture) : 0, parts.Length > 2 ? Int32.Parse(parts[2], CultureInfo.InvariantCulture) : 0);
            return negative ? -value : value;
        }

        private static string Compact(TimeSpan value)
        {
            string sign = value < TimeSpan.Zero ? "-" : String.Empty;
            TimeSpan size = value.Duration();
            string text = ((int)size.TotalHours).ToString(CultureInfo.InvariantCulture);
            if (size.Minutes != 0 || size.Seconds != 0) text += ":" + size.Minutes.ToString("00", CultureInfo.InvariantCulture);
            if (size.Seconds != 0) text += ":" + size.Seconds.ToString("00", CultureInfo.InvariantCulture);
            return sign + text;
        }

        private static string Hours(TimeSpan value, bool signed, bool seconds)
        {
            string sign = value < TimeSpan.Zero ? "-" : "+";
            TimeSpan size = value.Duration();
            string hours = seconds ? ((int)size.TotalHours).ToString(CultureInfo.InvariantCulture) : ((int)size.TotalHours).ToString("00", CultureInfo.InvariantCulture);
            string text = hours + ":" + size.Minutes.ToString("00", CultureInfo.InvariantCulture) + (seconds ? ":" + size.Seconds.ToString("00", CultureInfo.InvariantCulture) : String.Empty);
            return (signed ? sign : String.Empty) + (!signed && seconds ? text.PadLeft(8, '0') : text);
        }

        private static string Rule(string rule, bool seconds)
        {
            // Hikvision writes the time of the change in full, such as M3.2.0/02:00:00.
            string[] parts = rule.Split('/');
            TimeSpan at = parts.Length > 1 ? Offset(parts[1]) : TimeSpan.FromHours(2);
            return parts[0] + "/" + (seconds ? at.ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture) : Compact(at));
        }

        #endregion
    }
}
