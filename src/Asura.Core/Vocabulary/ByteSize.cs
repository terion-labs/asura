using System.Globalization;

namespace Asura.Core.Vocabulary;

/// <summary>
/// Sizes as a person reads them. One implementation, so a file's size in a
/// listing, in a preview's details and inside an archive all read the same.
/// Units are decimal (1 KB = 1000 bytes), as macOS Finder and
/// <c>ByteCountFormatter</c> count them and as Docker and Git report sizes, so
/// two panels never show the same file under two different numbers.
///
/// The number follows the region (<see cref="CultureInfo.CurrentCulture"/>):
/// "1.5 MB" in en-US, "1,5 MB" in de-DE. The unit symbols come from
/// <see cref="FormatsText"/>. Text for a log, an audit record, a diagnostics
/// bundle or the model uses <see cref="FormatInvariant"/>.
/// </summary>
public static class ByteSize
{
    private const double Step = 1000;

    /// <summary>The size for a person, in the region's number format.</summary>
    public static string Format(long bytes) => FormatForRegion(bytes, CultureInfo.CurrentCulture);

    /// <summary>
    /// The size with the number written for <paramref name="formats"/>, such
    /// as the sample of a region a person has not applied yet.
    /// </summary>
    public static string FormatForRegion(long bytes, CultureInfo formats)
    {
        ArgumentNullException.ThrowIfNull(formats);
        var (value, unit) = Scale(bytes);
        var number = unit == 0
            ? bytes.ToString(formats)
            : value.ToString("0.#", formats);
        return unit switch
        {
            0 => FormatsText.SizeBytes(number),
            1 => FormatsText.SizeKilobytes(number),
            2 => FormatsText.SizeMegabytes(number),
            3 => FormatsText.SizeGigabytes(number),
            4 => FormatsText.SizeTerabytes(number),
            _ => FormatsText.SizePetabytes(number),
        };
    }

    /// <summary>
    /// The same size in English with a decimal point, for text that is not
    /// for a person: logs, audit records, diagnostics and what the model reads.
    /// </summary>
    public static string FormatInvariant(long bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB", "PB"];
        var (value, unit) = Scale(bytes);
        var number = unit == 0
            ? bytes.ToString(CultureInfo.InvariantCulture)
            : value.ToString("0.#", CultureInfo.InvariantCulture);
        return $"{number} {units[unit]}";
    }

    /// <summary>
    /// A size in binary units (1 KiB = 1024 bytes) with one decimal, for the
    /// places that count storage the way the operating system allocates it,
    /// such as Asura's own caches and logs.
    /// </summary>
    public static string FormatBinary(long bytes)
    {
        const long kibibyte = 1024;
        const long mebibyte = kibibyte * 1024;
        const long gibibyte = mebibyte * 1024;
        var formats = CultureInfo.CurrentCulture;
        return bytes switch
        {
            < kibibyte => FormatsText.SizeBytes(bytes.ToString("N0", formats)),
            < mebibyte => FormatsText.SizeKibibytes((bytes / (double)kibibyte).ToString("0.0", formats)),
            < gibibyte => FormatsText.SizeMebibytes((bytes / (double)mebibyte).ToString("0.0", formats)),
            _ => FormatsText.SizeGibibytes((bytes / (double)gibibyte).ToString("0.0", formats)),
        };
    }

    /// <summary>A rate such as "1.5 MB/s"; a negative rate reads as zero.</summary>
    public static string PerSecond(long bytesPerSecond) =>
        FormatsText.RatePerSecond(FormatForRegion(Math.Max(0, bytesPerSecond), CultureInfo.CurrentCulture));

    private static (double Value, int Unit) Scale(long bytes)
    {
        const int largest = 5;
        if (bytes < Step)
        {
            return (bytes, 0);
        }

        var value = (double)bytes;
        var unit = 0;
        while (value >= Step && unit < largest)
        {
            value /= Step;
            unit++;
        }

        // 999,960 bytes rounds to "1000 KB"; carry it into the next unit so
        // the number stays below 1000 the way ByteCountFormatter shows it.
        if (Math.Round(value, 1) >= Step && unit < largest)
        {
            value /= Step;
            unit++;
        }

        return (value, unit);
    }
}
