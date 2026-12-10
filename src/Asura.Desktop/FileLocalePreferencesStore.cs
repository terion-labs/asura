using System.Text.Json.Serialization;
using Asura.Application.Localization;

namespace Asura.Desktop;

/// <summary>
/// Keeps Settings › Appearance › Language &amp; Region in a small file beside
/// the profile. It is read at the very start of every process, before the
/// profile database opens; anything it cannot read means the defaults.
/// </summary>
internal sealed class FileLocalePreferencesStore(string path) : ILocalePreferencesStore
{
    internal const string FileName = "locale-preferences.json";
    private const int SchemaVersion = 1;

    private readonly JsonPreferenceFile<LocalePreferencesDocument> _file = new(
        path,
        LocalePreferencesJsonContext.Default.LocalePreferencesDocument,
        "locale-preferences");

    public static FileLocalePreferencesStore InDataDirectory(string dataDirectory) =>
        new(Path.Combine(dataDirectory, FileName));

    public LocalePreferences Load() =>
        _file.Load() is { SchemaVersion: SchemaVersion } document
            ? new LocalePreferences(
                Trimmed(document.Language),
                Trimmed(document.Region),
                document.Clock is { } clock && Enum.IsDefined(clock) ? clock : ClockPreference.System)
            : LocalePreferences.Default;

    public void Save(LocalePreferences preferences)
    {
        ArgumentNullException.ThrowIfNull(preferences);
        _file.Save(new LocalePreferencesDocument(
            SchemaVersion,
            preferences.Language,
            preferences.Region,
            preferences.Clock));
    }

    private static string? Trimmed(string? value) =>
        string.IsNullOrWhiteSpace(value) || value.Length > 85 ? null : value.Trim();
}

internal sealed record LocalePreferencesDocument(
    int SchemaVersion,
    string? Language,
    string? Region,
    ClockPreference? Clock);

[JsonSourceGenerationOptions(
    PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase,
    UseStringEnumConverter = true)]
[JsonSerializable(typeof(LocalePreferencesDocument))]
internal sealed partial class LocalePreferencesJsonContext : JsonSerializerContext;
