using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using Asura.Application.Localization;

namespace Asura.Desktop;

/// <summary>
/// The ordered preferred languages (<c>AppleLanguages</c>), the current
/// locale identifier, and the separate 12- or 24-hour switch, from the
/// person's defaults. .NET reads none of the three.
/// </summary>
[SupportedOSPlatform("macos")]
internal static class MacOsSystemLocale
{
    private const string ObjectiveCLibrary = "/usr/lib/libobjc.A.dylib";
    private const string FoundationLibrary = "/System/Library/Frameworks/Foundation.framework/Foundation";
    private const int MaximumLanguages = 32;

    public static SystemLocale? TryRead()
    {
        try
        {
            if (!NativeLibrary.TryLoad(FoundationLibrary, out _))
            {
                return null;
            }

            var pool = SendId(objc_getClass("NSAutoreleasePool"), Selector("new"));
            if (pool == 0)
            {
                return null;
            }

            try
            {
                var defaults = SendId(objc_getClass("NSUserDefaults"), Selector("standardUserDefaults"));
                var locale = SendId(objc_getClass("NSLocale"), Selector("currentLocale"));
                if (defaults == 0 || locale == 0)
                {
                    return null;
                }

                var clock = ReadBoolean(defaults, "AppleICUForce24HourTime") == true ? ClockPreference.TwentyFourHour
                    : ReadBoolean(defaults, "AppleICUForce12HourTime") == true ? ClockPreference.TwelveHour
                    : ClockPreference.System;
                return new SystemLocale(
                    ReadLanguages(defaults),
                    LocaleNames.FromApple(ReadString(SendId(locale, Selector("localeIdentifier")))),
                    clock);
            }
            finally
            {
                SendVoid(pool, Selector("drain"));
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException
            or EntryPointNotFoundException
            or MarshalDirectiveException
            or InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>
    /// Makes <paramref name="language"/> the first language AppKit and the
    /// other system frameworks answer in for the rest of this process, or
    /// with null leaves the choice to the system again. Asura draws its own
    /// text from the language chosen in Settings; without this the Open panel
    /// and the menu items macOS adds stayed in the system's.
    ///
    /// The choice goes in the defaults' argument domain, where a
    /// <c>-AppleLanguages</c> launch argument would put it: it outranks every
    /// saved value and is never written to disk, so System Settings' own
    /// per-app language and <see cref="TryRead"/> in the next process are
    /// left as they were. It has to be made before anything asks the main
    /// bundle for its localization, which is decided once per process.
    /// </summary>
    public static bool PreferLanguage(string? language)
    {
        try
        {
            if (!NativeLibrary.TryLoad(FoundationLibrary, out _))
            {
                return false;
            }

            var pool = SendId(objc_getClass("NSAutoreleasePool"), Selector("new"));
            if (pool == 0)
            {
                return false;
            }

            try
            {
                var defaults = SendId(objc_getClass("NSUserDefaults"), Selector("standardUserDefaults"));
                if (defaults == 0)
                {
                    return false;
                }

                var domain = NSString("NSArgumentDomain");
                var key = NSString("AppleLanguages");
                var arguments = SendIdArgument(
                    objc_getClass("NSMutableDictionary"),
                    Selector("dictionaryWithDictionary:"),
                    SendIdArgument(defaults, Selector("volatileDomainForName:"), domain));
                if (language is null)
                {
                    SendVoidArgument(arguments, Selector("removeObjectForKey:"), key);
                }
                else
                {
                    var languages = SendIdArgument(objc_getClass("NSArray"), Selector("arrayWithObject:"), NSString(language));
                    SendVoidArguments(arguments, Selector("setObject:forKey:"), languages, key);
                }

                // A volatile domain cannot be replaced while it is set.
                SendVoidArgument(defaults, Selector("removeVolatileDomainForName:"), domain);
                SendVoidArguments(defaults, Selector("setVolatileDomain:forName:"), arguments, domain);
                return true;
            }
            finally
            {
                SendVoid(pool, Selector("drain"));
            }
        }
        catch (Exception exception) when (exception is DllNotFoundException
            or EntryPointNotFoundException
            or MarshalDirectiveException
            or InvalidOperationException)
        {
            return false;
        }
    }

    private static List<string> ReadLanguages(nint defaults)
    {
        var languages = new List<string>();
        var array = SendIdArgument(defaults, Selector("objectForKey:"), NSString("AppleLanguages"));
        if (array == 0 || !SendBooleanArgument(array, Selector("isKindOfClass:"), objc_getClass("NSArray")))
        {
            return languages;
        }

        var count = Math.Min(SendUnsigned(array, Selector("count")), MaximumLanguages);
        for (nuint index = 0; index < count; index++)
        {
            if (ReadString(SendIdIndex(array, Selector("objectAtIndex:"), index)) is { Length: > 0 } language)
            {
                languages.Add(language);
            }
        }

        return languages;
    }

    /// <summary>A key's value as a boolean, or null when the person never set it.</summary>
    private static bool? ReadBoolean(nint defaults, string key)
    {
        var name = NSString(key);
        return SendIdArgument(defaults, Selector("objectForKey:"), name) == 0
            ? null
            : SendBooleanArgument(defaults, Selector("boolForKey:"), name);
    }

    private static string? ReadString(nint value)
    {
        if (value == 0 || !SendBooleanArgument(value, Selector("isKindOfClass:"), objc_getClass("NSString")))
        {
            return null;
        }

        var text = SendId(value, Selector("UTF8String"));
        return text == 0 ? null : Marshal.PtrToStringUTF8(text);
    }

    private static nint NSString(string value) =>
        SendIdString(objc_getClass("NSString"), Selector("stringWithUTF8String:"), value);

    private static nint Selector(string name) => sel_registerName(name);

    [DllImport(ObjectiveCLibrary)]
    private static extern nint objc_getClass([MarshalAs(UnmanagedType.LPStr)] string name);

    [DllImport(ObjectiveCLibrary)]
    private static extern nint sel_registerName([MarshalAs(UnmanagedType.LPStr)] string name);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern nint SendId(nint receiver, nint selector);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern nint SendIdArgument(nint receiver, nint selector, nint argument);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern nint SendIdIndex(nint receiver, nint selector, nuint index);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern nint SendIdString(
        nint receiver,
        nint selector,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string argument);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern nuint SendUnsigned(nint receiver, nint selector);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    [return: MarshalAs(UnmanagedType.I1)]
    private static extern bool SendBooleanArgument(nint receiver, nint selector, nint argument);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern void SendVoid(nint receiver, nint selector);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern void SendVoidArgument(nint receiver, nint selector, nint argument);

    [DllImport(ObjectiveCLibrary, EntryPoint = "objc_msgSend")]
    private static extern void SendVoidArguments(nint receiver, nint selector, nint first, nint second);
}
