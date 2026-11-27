using System;

namespace TimeTrack.Services;

public static class TimeMath
{
    /// <summary>
    /// Returns the next local-midnight instant strictly after <paramref name="localTime"/>, in UTC.
    /// </summary>
    public static DateTime NextLocalMidnightUtc(DateTime localTime)
    {
        var tomorrowLocal = localTime.Date.AddDays(1);
        return DateTime.SpecifyKind(tomorrowLocal, DateTimeKind.Local).ToUniversalTime();
    }

    public static DateTime ToLocal(this DateTime utc)
    {
        if (utc.Kind == DateTimeKind.Unspecified)
            utc = DateTime.SpecifyKind(utc, DateTimeKind.Utc);
        return utc.ToLocalTime();
    }

    public static DateTime UtcNow() => DateTime.UtcNow;

    /// <summary>
    /// Decimal hours rounded to the nearest quarter hour, with a comma separator:
    /// 03:00:00 → "3", 00:30:00 → "0,5", 00:15:00 → "0,25", 01:20:00 → "1,25".
    /// </summary>
    public static string FormatQuarterHours(TimeSpan t)
    {
        if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        var quarters = Math.Round(t.TotalHours * 4, MidpointRounding.AwayFromZero) / 4;
        return quarters.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
    }

    public static string FormatHms(TimeSpan t)
    {
        if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        var total = (int)t.TotalSeconds;
        var h = total / 3600;
        var m = (total / 60) % 60;
        var s = total % 60;
        return $"{h:D2}:{m:D2}:{s:D2}";
    }

    public static string FormatShort(TimeSpan t)
    {
        if (t.TotalSeconds < 0) t = TimeSpan.Zero;
        var total = (int)t.TotalSeconds;
        var h = total / 3600;
        var m = (total / 60) % 60;
        if (h > 0) return $"{h} h {m:D2} min";
        var s = total % 60;
        if (m > 0) return $"{m} min {s:D2} s";
        return $"{s} s";
    }
}
