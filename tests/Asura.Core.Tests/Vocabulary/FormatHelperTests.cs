using System.Globalization;
using Asura.Core.Vocabulary;

namespace Asura.Core.Tests.Vocabulary;

/// <summary>
/// The format helpers follow the region (<see cref="CultureInfo.CurrentCulture"/>)
/// with the UI language left English. Expected values are what .NET's ICU data
/// writes for each region.
/// </summary>
public sealed class FormatHelperTests
{
    private const string NarrowNoBreakSpace = " ";
    private const string NoBreakSpace = " ";

    private static readonly DateTimeOffset Moment = new(2026, 10, 7, 16, 4, 9, 250, TimeSpan.Zero);

    public static TheoryData<string, string, string, string> Sizes => new()
    {
        { "en-US", "512 B", "1.5 MB", "1.2 GB" },
        { "de-DE", "512 B", "1,5 MB", "1,2 GB" },
        { "ru-RU", "512 B", "1,5 MB", "1,2 GB" },
        { "ja-JP", "512 B", "1.5 MB", "1.2 GB" },
        { "fr-FR", "512 B", "1,5 MB", "1,2 GB" },
    };

    [Theory]
    [MemberData(nameof(Sizes))]
    public void A_size_writes_its_number_for_the_region(string region, string bytes, string megabytes, string gigabytes)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal(bytes, ByteSize.Format(512));
        Assert.Equal(megabytes, ByteSize.Format(1_500_000));
        Assert.Equal(gigabytes, ByteSize.Format(1_234_567_890));
    }

    [Theory]
    [InlineData(0, "0 B")]
    [InlineData(999, "999 B")]
    [InlineData(1_000, "1 KB")]
    [InlineData(999_960, "1 MB")]
    [InlineData(1_000_000_000_000_000, "1 PB")]
    [InlineData(long.MaxValue, "9223.4 PB")]
    public void A_size_keeps_decimal_units_and_carries_a_rounded_thousand(long bytes, string expected)
    {
        using var scope = new CultureScope("en-US", "en-US");
        Assert.Equal(expected, ByteSize.Format(bytes));
    }

    [Theory]
    [InlineData("de-DE")]
    [InlineData("ru-RU")]
    [InlineData("fr-FR")]
    public void The_invariant_size_ignores_the_region(string region)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal("1.5 MB", ByteSize.FormatInvariant(1_500_000));
        Assert.Equal("512 B", ByteSize.FormatInvariant(512));
    }

    [Fact]
    public void A_size_for_another_region_uses_that_region() =>
        Assert.Equal("1,5 MB", ByteSize.FormatForRegion(1_500_000, CultureInfo.GetCultureInfo("de-DE")));

    [Theory]
    [InlineData("en-US", "1,000 B", "1.5 KiB", "2.0 MiB")]
    [InlineData("de-DE", "1.000 B", "1,5 KiB", "2,0 MiB")]
    [InlineData("ru-RU", "1" + NoBreakSpace + "000 B", "1,5 KiB", "2,0 MiB")]
    [InlineData("ja-JP", "1,000 B", "1.5 KiB", "2.0 MiB")]
    [InlineData("fr-FR", "1" + NarrowNoBreakSpace + "000 B", "1,5 KiB", "2,0 MiB")]
    public void A_binary_size_writes_its_number_for_the_region(string region, string bytes, string kibibytes, string mebibytes)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal(bytes, ByteSize.FormatBinary(1_000));
        Assert.Equal(kibibytes, ByteSize.FormatBinary(1_536));
        Assert.Equal(mebibytes, ByteSize.FormatBinary(2 * 1024 * 1024));
    }

    [Theory]
    [InlineData("en-US", "1.5 MB/s")]
    [InlineData("de-DE", "1,5 MB/s")]
    [InlineData("ru-RU", "1,5 MB/s")]
    [InlineData("ja-JP", "1.5 MB/s")]
    [InlineData("fr-FR", "1,5 MB/s")]
    public void A_rate_is_a_size_per_second(string region, string expected)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal(expected, ByteSize.PerSecond(1_500_000));
        Assert.Equal("0 B/s", ByteSize.PerSecond(-5));
    }

    [Theory]
    [InlineData("en-US", "12.5%", "12.5 percent")]
    [InlineData("de-DE", "12,5%", "12,5 percent")]
    [InlineData("ru-RU", "12,5%", "12,5 percent")]
    [InlineData("ja-JP", "12.5%", "12.5 percent")]
    [InlineData("fr-FR", "12,5%", "12,5 percent")]
    public void A_percentage_writes_its_number_for_the_region(string region, string written, string spoken)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal(written, PercentText.Format(12.5, "0.#"));
        Assert.Equal(spoken, PercentText.Spoken(12.5, "0.0"));
        Assert.Equal("100%", PercentText.Format(100));
    }

    [Theory]
    [InlineData("en-US", "1.5 s")]
    [InlineData("de-DE", "1,5 s")]
    [InlineData("ru-RU", "1,5 s")]
    [InlineData("ja-JP", "1.5 s")]
    [InlineData("fr-FR", "1,5 s")]
    public void An_elapsed_time_switches_to_seconds_at_one_second(string region, string seconds)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal("999 ms", DurationText.Elapsed(999));
        Assert.Equal("1 s", DurationText.Elapsed(1_000));
        Assert.Equal(seconds, DurationText.Elapsed(1_500));
        Assert.Equal("1204 ms", DurationText.Milliseconds(1_204));
    }

    [Theory]
    [InlineData(-5, "0 sec")]
    [InlineData(59, "59 sec")]
    [InlineData(60, "1 min")]
    [InlineData(3_599, "59 min")]
    [InlineData(3_600, "1 hr 0 min")]
    [InlineData(86_399, "23 hr 59 min")]
    [InlineData(86_400, "1 d 0 hr")]
    [InlineData(1_000 * 86_400, "1000 d 0 hr")]
    public void An_abbreviated_duration_names_its_two_largest_units(int seconds, string expected)
    {
        using var scope = new CultureScope("de-DE", "en-US");
        Assert.Equal(expected, DurationText.Abbreviated(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(-5, "0h 0m")]
    [InlineData(3_660, "1h 1m")]
    [InlineData(90_060, "1d 1h 1m")]
    public void A_compact_duration_reads_like_an_uptime(int seconds, string expected)
    {
        using var scope = new CultureScope("ru-RU", "en-US");
        Assert.Equal(expected, DurationText.Compact(TimeSpan.FromSeconds(seconds)));
    }

    [Theory]
    [InlineData(0, "0 s")]
    [InlineData(59, "59 s")]
    [InlineData(60, "1 min 0 s")]
    [InlineData(125, "2 min 5 s")]
    public void A_chart_age_reads_in_minutes_and_seconds(int seconds, string expected)
    {
        using var scope = new CultureScope("ja-JP", "en-US");
        Assert.Equal(expected, DurationText.MinutesSeconds(TimeSpan.FromSeconds(seconds)));
        Assert.Equal(expected + " ago", DurationText.Ago(DurationText.MinutesSeconds(TimeSpan.FromSeconds(seconds))));
    }

    public static TheoryData<string, string, string, string, string> Dates => new()
    {
        { "en-US", "10/7/2026", "4:04" + NarrowNoBreakSpace + "PM", "10/7/2026 4:04" + NarrowNoBreakSpace + "PM", "4:04:09.250" + NarrowNoBreakSpace + "PM" },
        { "de-DE", "07.10.2026", "16:04", "07.10.2026 16:04", "16:04:09,250" },
        { "ru-RU", "07.10.2026", "16:04", "07.10.2026 16:04", "16:04:09,250" },
        { "ja-JP", "2026/10/07", "16:04", "2026/10/07 16:04", "16:04:09.250" },
        { "fr-FR", "07/10/2026", "16:04", "07/10/2026 16:04", "16:04:09,250" },
    };

    [Theory]
    [MemberData(nameof(Dates))]
    public void A_moment_is_written_in_the_region_s_patterns(string region, string date, string time, string dateAndTime, string precise)
    {
        var formats = CultureInfo.GetCultureInfo(region);
        Assert.Equal(date, DateText.Format(Moment, DateTextStyle.Date, formats, TimeZoneInfo.Utc));
        Assert.Equal(time, DateText.Format(Moment, DateTextStyle.Time, formats, TimeZoneInfo.Utc));
        Assert.Equal(dateAndTime, DateText.Format(Moment, DateTextStyle.DateAndTime, formats, TimeZoneInfo.Utc));
        Assert.Equal(precise, DateText.Format(Moment, DateTextStyle.PreciseTime, formats, TimeZoneInfo.Utc));
    }

    [Fact]
    public void A_moment_is_written_in_the_given_time_zone()
    {
        var zone = TimeZoneInfo.CreateCustomTimeZone("Plus3", TimeSpan.FromHours(3), "Plus3", "Plus3");
        Assert.Equal("19:04", DateText.Format(Moment, DateTextStyle.Time, CultureInfo.GetCultureInfo("de-DE"), zone));
    }

    [Fact]
    public void A_time_follows_the_clock_the_person_chose()
    {
        // Asura applies the 12- or 24-hour choice to a writable copy of the
        // region's culture at startup; every time written here reads it.
        var twentyFourHour = (CultureInfo)CultureInfo.GetCultureInfo("en-US").Clone();
        twentyFourHour.DateTimeFormat.ShortTimePattern = "HH:mm";
        twentyFourHour.DateTimeFormat.LongTimePattern = "HH:mm:ss";
        Assert.Equal("16:04", DateText.Format(Moment, DateTextStyle.Time, twentyFourHour, TimeZoneInfo.Utc));
        Assert.Equal("10/7/2026 16:04:09", DateText.Format(Moment, DateTextStyle.DateAndTimeWithSeconds, twentyFourHour, TimeZoneInfo.Utc));

        var twelveHour = (CultureInfo)CultureInfo.GetCultureInfo("de-DE").Clone();
        twelveHour.DateTimeFormat.ShortTimePattern = "h:mm tt";
        twelveHour.DateTimeFormat.AMDesignator = "AM";
        twelveHour.DateTimeFormat.PMDesignator = "PM";
        Assert.Equal("07.10.2026 4:04 PM", DateText.Format(Moment, DateTextStyle.DateAndTime, twelveHour, TimeZoneInfo.Utc));
    }

    [Fact]
    public void A_compact_column_shows_the_time_today_and_the_date_before()
    {
        using var scope = new CultureScope("de-DE", "en-US");
        var now = DateTimeOffset.Now;
        var earlierToday = now.Date == now.AddMinutes(-1).Date ? now.AddMinutes(-1) : now;
        Assert.Equal(DateText.FormatShortTime(earlierToday), DateText.FormatDateOrTime(earlierToday, now));
        Assert.Equal(DateText.FormatDate(now.AddDays(-2)), DateText.FormatDateOrTime(now.AddDays(-2), now));
        Assert.Matches(@"^\d\d\.\d\d\.\d{4}$", DateText.FormatDateOrTime(now.AddDays(-2), now));
    }

    [Theory]
    [InlineData(-60, "Just now")]
    [InlineData(0, "Just now")]
    [InlineData(59, "Just now")]
    [InlineData(60, "1 min ago")]
    [InlineData(3_599, "59 min ago")]
    [InlineData(3_600, "1 hr ago")]
    [InlineData(86_399, "23 hr ago")]
    [InlineData(86_400, "1 d ago")]
    [InlineData((7 * 86_400) - 1, "6 d ago")]
    public void Relative_time_crosses_its_boundaries_on_the_minute_hour_and_day(int secondsAgo, string expected)
    {
        using var scope = new CultureScope("fr-FR", "en-US");
        var now = new DateTimeOffset(2026, 10, 7, 16, 4, 9, TimeSpan.Zero);
        Assert.Equal(expected, DateText.FormatRelative(now.AddSeconds(-secondsAgo), now));
    }

    [Fact]
    public void Relative_time_turns_into_the_date_after_a_week()
    {
        using var scope = new CultureScope("de-DE", "en-US");
        var now = new DateTimeOffset(2026, 10, 7, 16, 4, 9, TimeSpan.Zero);
        var weekAgo = now.AddDays(-7);
        Assert.Equal(DateText.Format(weekAgo), DateText.FormatRelative(weekAgo, now));
    }

    [Theory]
    [InlineData("en-US")]
    [InlineData("de-DE")]
    [InlineData("ru-RU")]
    [InlineData("ja-JP")]
    [InlineData("fr-FR")]
    public void Lists_join_with_the_language_s_separators(string region)
    {
        using var scope = new CultureScope(region, "en-US");
        Assert.Equal(string.Empty, ListText.Join([]));
        Assert.Equal("web", ListText.Join(["web"]));
        Assert.Equal("web, api, db", ListText.Join(["web", "api", "db"]));
        Assert.Equal(string.Empty, ListText.JoinAnd([]));
        Assert.Equal("camera", ListText.JoinAnd(["camera"]));
        Assert.Equal("camera and microphone", ListText.JoinAnd(["camera", "microphone"]));
        Assert.Equal("camera, microphone and location", ListText.JoinAnd(["camera", "microphone", "location"]));
        Assert.Equal("a, b, c and d", ListText.JoinAnd(new List<string> { "a", "b", "c", "d" }.Select(item => item)));
    }
}
