namespace Asura.Application.Localization;

/// <summary>
/// Turns the locale names operating systems use into .NET culture names.
/// The results are candidates: <see cref="LocaleResolution"/> decides
/// whether .NET knows them.
/// </summary>
public static class LocaleNames
{
    /// <summary>
    /// A POSIX locale (<c>de_DE.UTF-8@euro</c>, <c>pt_BR</c>, <c>sr_RS@latin</c>)
    /// as a culture name (<c>de-DE</c>, <c>pt-BR</c>, <c>sr-Latn-RS</c>);
    /// null for <c>C</c>, <c>POSIX</c> and anything empty.
    /// </summary>
    public static string? FromPosix(string? locale)
    {
        if (string.IsNullOrWhiteSpace(locale))
        {
            return null;
        }

        var name = locale.Trim();
        string? modifier = null;
        var at = name.IndexOf('@', StringComparison.Ordinal);
        if (at >= 0)
        {
            modifier = name[(at + 1)..];
            name = name[..at];
        }

        var dot = name.IndexOf('.', StringComparison.Ordinal);
        if (dot >= 0)
        {
            name = name[..dot];
        }

        if (name.Length == 0
            || string.Equals(name, "C", StringComparison.Ordinal)
            || string.Equals(name, "POSIX", StringComparison.Ordinal))
        {
            return null;
        }

        var parts = name.Split('_');
        if (parts.Length > 2 || !IsLanguage(parts[0]) || (parts.Length == 2 && !IsRegion(parts[1])))
        {
            return null;
        }

        var script = modifier switch
        {
            "latin" => "Latn",
            "cyrillic" => "Cyrl",
            _ => null,
        };
        return string.Join('-', new[] { parts[0], script, parts.Length == 2 ? parts[1] : null }.OfType<string>());
    }

    /// <summary>
    /// An Apple locale identifier (<c>en_US</c>, <c>zh-Hans_CN</c>,
    /// <c>en_US@rg=uazzzz</c>) as a culture name. A region override
    /// (<c>rg=</c>) replaces the region, as the system applies it to formats:
    /// <c>en_US@rg=uazzzz</c> is <c>en-UA</c>.
    /// </summary>
    public static string? FromApple(string? identifier)
    {
        if (string.IsNullOrWhiteSpace(identifier))
        {
            return null;
        }

        var name = identifier.Trim();
        string? regionOverride = null;
        var at = name.IndexOf('@', StringComparison.Ordinal);
        if (at >= 0)
        {
            foreach (var keyword in name[(at + 1)..].Split(';'))
            {
                var pair = keyword.Split('=', 2);
                if (pair.Length == 2
                    && string.Equals(pair[0], "rg", StringComparison.OrdinalIgnoreCase)
                    && pair[1].Length == 6
                    && pair[1].EndsWith("zzzz", StringComparison.OrdinalIgnoreCase)
                    && IsRegion(pair[1][..2]))
                {
                    regionOverride = pair[1][..2].ToUpperInvariant();
                }
            }

            name = name[..at];
        }

        var parts = name.Replace('_', '-').Split('-', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0 || !IsLanguage(parts[0]))
        {
            return null;
        }

        var result = new List<string> { parts[0] };
        string? region = null;
        foreach (var part in parts.Skip(1))
        {
            if (part.Length == 4 && part.All(char.IsAsciiLetter))
            {
                result.Add(part);
            }
            else if (IsRegion(part))
            {
                region = part;
            }
        }

        if ((regionOverride ?? region) is { } chosen)
        {
            result.Add(chosen);
        }

        return string.Join('-', result);
    }

    private static bool IsLanguage(string value) =>
        value.Length is 2 or 3 && value.All(char.IsAsciiLetterLower);

    private static bool IsRegion(string value) =>
        (value.Length == 2 && value.All(char.IsAsciiLetter))
        || (value.Length == 3 && value.All(char.IsAsciiDigit));
}

/// <summary>
/// What a Linux session's environment says, read the way the C library reads
/// it: <c>LC_ALL</c> overrides each category, then the category's own
/// variable, then <c>LANG</c>. <c>LANGUAGE</c> lists the preferred
/// languages in order and, as in GNU gettext, counts only when the message
/// locale is not <c>C</c>.
/// </summary>
public static class LinuxLocaleEnvironment
{
    public static SystemLocale Read(Func<string, string?> variable)
    {
        ArgumentNullException.ThrowIfNull(variable);
        var messages = FirstSet(variable, "LC_ALL", "LC_MESSAGES", "LANG");
        var formats = FirstSet(variable, "LC_ALL", "LC_TIME", "LANG");
        var messageCulture = LocaleNames.FromPosix(messages);
        var preferred = new List<string>();
        if (messageCulture is not null)
        {
            foreach (var entry in (variable("LANGUAGE") ?? string.Empty).Split(':', StringSplitOptions.RemoveEmptyEntries))
            {
                if (LocaleNames.FromPosix(entry) is { } language && !preferred.Contains(language, StringComparer.Ordinal))
                {
                    preferred.Add(language);
                }
            }

            if (!preferred.Contains(messageCulture, StringComparer.Ordinal))
            {
                preferred.Add(messageCulture);
            }
        }

        return new SystemLocale(preferred, LocaleNames.FromPosix(formats), ClockPreference.System);
    }

    private static string? FirstSet(Func<string, string?> variable, params ReadOnlySpan<string> names)
    {
        foreach (var name in names)
        {
            if (variable(name) is { Length: > 0 } value)
            {
                return value;
            }
        }

        return null;
    }
}
