using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// Durations as a person reads them, in the three styles Asura shows, with
/// the units from <see cref="FormatsText"/> and the numbers written for the
/// region (<see cref="CultureInfo.CurrentCulture"/>). A negative duration
/// reads as zero.
/// </summary>
public static class DurationText
{
    /// <summary>
    /// A measured duration such as how long a command took: "250 ms" under a
    /// second, "1.5 s" from a second on.
    /// </summary>
    public static string Elapsed(long milliseconds)
    {
        var formats = CultureInfo.CurrentCulture;
        return milliseconds < 1_000
            ? FormatsText.DurationMilliseconds(milliseconds.ToString("N0", formats))
            : FormatsText.DurationSeconds((milliseconds / 1_000d).ToString("0.#", formats));
    }

    /// <summary>A whole number of milliseconds: "12 ms".</summary>
    public static string Milliseconds(long milliseconds) =>
        FormatsText.DurationMilliseconds(milliseconds.ToString(CultureInfo.CurrentCulture));

    /// <summary>A sample's age on a chart: "5 s" under a minute, "2 min 5 s" from a minute on.</summary>
    public static string MinutesSeconds(TimeSpan duration)
    {
        var bounded = NotNegative(duration);
        var formats = CultureInfo.CurrentCulture;
        return bounded.TotalSeconds < 60
            ? FormatsText.DurationSeconds(((int)bounded.TotalSeconds).ToString(formats))
            : FormatsText.DurationMinutesSeconds(((int)bounded.TotalMinutes).ToString(formats), bounded.Seconds.ToString(formats));
    }

    /// <summary>
    /// How long a session lasted, in its two largest units: "45 sec", "12 min",
    /// "2 hr 5 min", "3 d 4 hr".
    /// </summary>
    public static string Abbreviated(TimeSpan duration)
    {
        var bounded = NotNegative(duration);
        var formats = CultureInfo.CurrentCulture;
        if (bounded < TimeSpan.FromMinutes(1))
        {
            return FormatsText.DurationAbbreviatedSeconds(((int)bounded.TotalSeconds).ToString(formats));
        }

        if (bounded < TimeSpan.FromHours(1))
        {
            return FormatsText.DurationAbbreviatedMinutes(((int)bounded.TotalMinutes).ToString(formats));
        }

        return bounded < TimeSpan.FromDays(1)
            ? FormatsText.DurationAbbreviatedHoursMinutes(((int)bounded.TotalHours).ToString(formats), bounded.Minutes.ToString(formats))
            : FormatsText.DurationAbbreviatedDaysHours(((int)bounded.TotalDays).ToString(formats), bounded.Hours.ToString(formats));
    }

    /// <summary>An uptime: "4h 5m", or "3d 4h 5m" from a day on.</summary>
    public static string Compact(TimeSpan duration)
    {
        var bounded = NotNegative(duration);
        var formats = CultureInfo.CurrentCulture;
        return bounded.TotalDays >= 1
            ? FormatsText.DurationCompactDaysHoursMinutes(
                ((int)bounded.TotalDays).ToString(formats),
                bounded.Hours.ToString(formats),
                bounded.Minutes.ToString(formats))
            : FormatsText.DurationCompactHoursMinutes(bounded.Hours.ToString(formats), bounded.Minutes.ToString(formats));
    }

    /// <summary>How long ago something happened: "5 s ago", "2 min 5 s ago".</summary>
    public static string Ago(string duration) => FormatsText.DurationAgo(duration);

    private static TimeSpan NotNegative(TimeSpan duration) => duration < TimeSpan.Zero ? TimeSpan.Zero : duration;
}
