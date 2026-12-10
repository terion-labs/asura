using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>The forms in which <see cref="DateText"/> writes a moment.</summary>
public enum DateTextStyle
{
    /// <summary>The region's short date and short time: 10/7/2026 4:04 PM.</summary>
    DateAndTime,

    /// <summary>The short date and the time with seconds: 10/7/2026 4:04:09 PM.</summary>
    DateAndTimeWithSeconds,

    /// <summary>The short date: 10/7/2026.</summary>
    Date,

    /// <summary>The short time: 4:04 PM.</summary>
    Time,

    /// <summary>The time with seconds: 4:04:09 PM.</summary>
    TimeWithSeconds,

    /// <summary>The time to the millisecond: 4:04:09.250 PM.</summary>
    PreciseTime,
}

/// <summary>
/// How a moment is written where people read it: in the local time zone and
/// in the region's own patterns (<see cref="CultureInfo.CurrentCulture"/>).
/// Asura applies the person's 12- or 24-hour choice to that culture's time
/// patterns at startup, so every time written here follows it.
///
/// Logs, file names, audit records, protocol values and what the model reads
/// keep their invariant forms and do not use this.
/// </summary>
public static class DateText
{
    /// <summary>A date and time in a list cell or a detail row.</summary>
    public static string Format(DateTimeOffset value) => Format(value, DateTextStyle.DateAndTime);

    /// <summary>The same, or <paramref name="missing"/> for a moment nobody recorded.</summary>
    public static string Format(DateTimeOffset? value, string missing) =>
        value is { } moment ? Format(moment) : missing;

    /// <summary>
    /// A date and a time with seconds, for a record whose entries can fall
    /// within one minute, such as the agent's recorded actions.
    /// </summary>
    public static string FormatWithSeconds(DateTimeOffset value) => Format(value, DateTextStyle.DateAndTimeWithSeconds);

    /// <summary>A date without a time.</summary>
    public static string FormatDate(DateTimeOffset value) => Format(value, DateTextStyle.Date);

    /// <summary>A time of day with seconds, for "captured at" readings.</summary>
    public static string FormatTime(DateTimeOffset value) => Format(value, DateTextStyle.TimeWithSeconds);

    /// <summary>The same, or <paramref name="missing"/> for a moment nobody recorded.</summary>
    public static string FormatTime(DateTimeOffset? value, string missing) =>
        value is { } moment ? FormatTime(moment) : missing;

    /// <summary>A time of day without seconds, for the ends of a span such as the hour a chart covers.</summary>
    public static string FormatShortTime(DateTimeOffset value) => Format(value, DateTextStyle.Time);

    /// <summary>
    /// A time of day to the millisecond, for log lines, where many lines
    /// share one second: the region's time pattern with the fraction written
    /// after the seconds the way the region writes decimals.
    /// </summary>
    public static string FormatPreciseTime(DateTimeOffset value) => Format(value, DateTextStyle.PreciseTime);

    /// <summary>
    /// A compact column: the time for a moment earlier on the same local day
    /// as <paramref name="now"/>, otherwise the date.
    /// </summary>
    public static string FormatDateOrTime(DateTimeOffset value, DateTimeOffset now) =>
        value.ToLocalTime().Date == now.ToLocalTime().Date
            ? Format(value, DateTextStyle.Time)
            : Format(value, DateTextStyle.Date);

    /// <summary>
    /// How long before <paramref name="now"/> a moment was, for a list of
    /// recent items: "Just now", "5 min ago", "2 hr ago", "3 d ago", and from
    /// a week on the date and time. A moment after <paramref name="now"/>
    /// reads "Just now".
    /// </summary>
    public static string FormatRelative(DateTimeOffset value, DateTimeOffset now)
    {
        var age = now.ToUniversalTime() - value.ToUniversalTime();
        if (age < TimeSpan.FromMinutes(1))
        {
            return FormatsText.RelativeJustNow;
        }

        if (age < TimeSpan.FromHours(1))
        {
            return FormatsText.RelativeMinutesAgo(Math.Max(1, (long)age.TotalMinutes));
        }

        if (age < TimeSpan.FromDays(1))
        {
            return FormatsText.RelativeHoursAgo(Math.Max(1, (long)age.TotalHours));
        }

        return age < TimeSpan.FromDays(7)
            ? FormatsText.RelativeDaysAgo(Math.Max(1, (long)age.TotalDays))
            : Format(value);
    }

    /// <summary>A moment in the local time zone and the region's patterns.</summary>
    public static string Format(DateTimeOffset value, DateTextStyle style) =>
        Format(value, style, CultureInfo.CurrentCulture, TimeZoneInfo.Local);

    /// <summary>A moment in <paramref name="zone"/>, written the way <paramref name="formats"/> writes it.</summary>
    public static string Format(DateTimeOffset value, DateTextStyle style, CultureInfo formats, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(formats);
        ArgumentNullException.ThrowIfNull(zone);
        var local = TimeZoneInfo.ConvertTime(value, zone);
        var pattern = style switch
        {
            DateTextStyle.DateAndTime => "g",
            DateTextStyle.DateAndTimeWithSeconds => "G",
            DateTextStyle.Date => "d",
            DateTextStyle.Time => "t",
            DateTextStyle.TimeWithSeconds => "T",
            DateTextStyle.PreciseTime => PreciseTimePattern(formats),
            _ => throw new ArgumentOutOfRangeException(nameof(style), style, null),
        };
        return local.ToString(pattern, formats);
    }

    private static string PreciseTimePattern(CultureInfo formats)
    {
        var pattern = formats.DateTimeFormat.LongTimePattern;
        return pattern.Contains("ss", StringComparison.Ordinal)
            ? pattern.Replace("ss", $"ss'{formats.NumberFormat.NumberDecimalSeparator}'fff", StringComparison.Ordinal)
            : pattern;
    }
}
