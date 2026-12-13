using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using Asura.Application;
using Avalonia;
using Avalonia.Threading;
using Exclr8Cef;
using Exclr8Cef.WebView;

namespace Asura.Browser;

/// <summary>
/// Owns the one process-wide CEF runtime used by all browser surfaces.
/// </summary>
public static class BrowserEngineRuntime
{
    private const string ExpectedCefVersion = "150.0.9";
    private const string ExpectedChromiumVersion = "150.0.7871.46";
    private const string ExpectedShimVersion = "0.8.0-asura.11";
    // In the pinned Chromium build this gate forces the normal OSCrypt cache
    // implementation without enterprise policy enrollment. It does not select
    // test keys or weaken encryption. Key failure disables the disk backend.
    internal const string RequiredChromiumFeatures = "EnableCacheEncryption,EnableCacheEncryptionForTesting";
    internal const string DisabledChromiumFeatures =
        "OptimizationGuideOnDeviceModel,LogOnDeviceMetricsOnStartup";
    internal const string DisableChromeLoginPromptSwitch =
        "disable-chrome-login-prompt";
    private static readonly object StateGate = new();
    private static bool _initialized;
    private static bool _shutdown;
    private static BrowserRendererExitLog? _rendererExitLog;

    internal static void RecordRendererExit(int browserId, int status, int exitCode, bool navigating) =>
        _rendererExitLog?.Record(browserId, status, exitCode, navigating);

    /// <summary>
    /// Lets CEF claim renderer/GPU/utility subprocess invocations before any
    /// Asura single-instance, storage, or UI initialization occurs.
    /// </summary>
    public static int ExecuteSubprocess() => Cef.ExecuteProcess();

    /// <summary>The native CEF subprocess entry point beside the Linux executable.</summary>
    internal const string LinuxHelperFileName = "asura-cef-helper";

    /// <summary>
    /// macOS and Linux run CEF's subprocesses from a native helper. On
    /// Linux the host itself cannot be the zygote: Chromium's sandboxes
    /// demand a single-threaded process and the .NET runtime never is one.
    /// </summary>
    internal static bool RequiresSubprocessHelper =>
        OperatingSystem.IsMacOS() || OperatingSystem.IsLinux();

    /// <summary>
    /// The subprocess executable CEF launches, or null where there is none
    /// to find: the helper is missing, or the platform re-executes the host.
    /// </summary>
    internal static string? LocateSubprocessHelper()
    {
        if (OperatingSystem.IsMacOS())
        {
            return AvaloniaSetup.LocateMacHelper("Asura Helper");
        }

        if (OperatingSystem.IsLinux())
        {
            var path = Path.Combine(AppContext.BaseDirectory, LinuxHelperFileName);
            return File.Exists(path) ? path : null;
        }

        return null;
    }

    /// <summary>
    /// Adds CEF's external message pump to the Avalonia application builder.
    /// </summary>
    public static AppBuilder Configure(AppBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        return builder.AfterSetup(_ =>
        {
            var timer = new DispatcherTimer(TimeSpan.FromMilliseconds(16), DispatcherPriority.Background,
                (_, _) => PumpIfRunning());
            timer.Start();
        });
    }

    internal static void PumpIfRunning()
    {
        lock (StateGate)
        {
            // The desktop remains usable when CEF is missing or failed to
            // initialize. Never enter native code in those states.
            if (_initialized && !_shutdown)
            {
                Cef.DoMessageLoopWork();
            }
        }
    }

    /// <summary>
    /// Initializes CEF after Avalonia setup. On macOS this ordering is required
    /// so Avalonia's Objective-C classes exist before the CEF framework loads.
    /// </summary>
    public static void Initialize(BrowserEngineRuntimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        lock (StateGate)
        {
            if (_initialized)
            {
                return;
            }

            if (_shutdown)
            {
                throw new InvalidOperationException(
                    "CEF cannot be initialized again after shutdown.");
            }

            // Chromium aborts the process when it finds no sandbox to run
            // in; ask first, before anything of CEF is touched, so a refusal
            // is a message in the browser panel and a retry asks again.
            if (OperatingSystem.IsLinux())
            {
                LinuxChromiumSandbox.Require();
            }

            PrepareProfileLayout(options.ProfileDirectory);
            PreparePrivateDirectory(
                Path.GetDirectoryName(options.LogFilePath)
                ?? throw new ArgumentException(
                    "The CEF log path must have a parent directory.",
                    nameof(options)));

            var helperPath = LocateSubprocessHelper();
            if (RequiresSubprocessHelper && helperPath is null)
            {
                throw new FileNotFoundException(
                    "The Asura CEF helper is missing from the application. "
                    + "Build or package a complete CEF runtime payload.");
            }

            var versions = Cef.GetVersions();
            ValidateVersions(versions);
            var settings = CreateSettings(options);
            _rendererExitLog = new BrowserRendererExitLog(
                Path.Combine(Path.GetDirectoryName(options.LogFilePath)!, "renderer-exits.log"));
            // Chromium 150 can launch its unused on-device model service
            // through either of these feature gates. Disable both so its
            // startup metrics path cannot request a GPU adapter independently
            // of browser rendering.
            Cef.AddCommandLineSwitch("enable-features", RequiredChromiumFeatures);
            Cef.AddCommandLineSwitch(
                "disable-features",
                DisabledChromiumFeatures);
            // Chrome runtime otherwise owns HTTP authentication and shows its
            // login dialog instead of invoking CEF's GetAuthCredentials hook.
            // Asura answers that hook only for an authenticated workspace
            // proxy at the exact configured loopback endpoint.
            Cef.AddCommandLineSwitch(DisableChromeLoginPromptSwitch);
            // DevTools updates Chrome's last-used profile. Never let engine
            // startup open a retained Asura context before its lazy restore.
            // The unused global profile may initialize normally.
            Cef.AddCommandLineSwitch("profile-directory", "Default");
            // Use Chromium's real platform cookie encryption. The stock macOS
            // framework is packaged with an Asura-owned Keychain service name.
            // Development bundles have a separate service so ad-hoc builds never
            // request access to release keys. The native host disables Keychain
            // interaction; our encrypted snapshot also protects non-cookie state.

            Cef.SetInitSettings(settings);

            // Environment.GetCommandLineArgs includes argv[0]. This matters on
            // Linux, where --type=renderer must not accidentally become argv[0].
            Cef.InitializeForOsr(
                Environment.GetCommandLineArgs(),
                helperPath,
                _ => { });
            _initialized = true;
        }
    }

    /// <summary>
    /// Closes every browser and continues pumping on the main thread until CEF
    /// confirms OnBeforeClose for each one, then performs process shutdown.
    /// </summary>
    /// <returns>False when browser close confirmation timed out.</returns>
    public static bool Shutdown(
        CefBrowserProfileStore? profileStore = null,
        TimeSpan? timeout = null)
    {
        lock (StateGate)
        {
            if (!_initialized || _shutdown)
            {
                return true;
            }

            var closeTimeout = timeout ?? TimeSpan.FromSeconds(10);
            if (closeTimeout <= TimeSpan.Zero)
            {
                throw new ArgumentOutOfRangeException(nameof(timeout));
            }

            foreach (var browser in Cef.Browsers.ToArray())
            {
                browser.Close(force: true);
            }

            var elapsed = Stopwatch.StartNew();
            while (Cef.Browsers.Any() && elapsed.Elapsed < closeTimeout)
            {
                Cef.DoMessageLoopWork();
                Thread.Sleep(TimeSpan.FromMilliseconds(5));
            }

            if (Cef.Browsers.Any())
            {
                SecretSafeDiagnosticProjection.WriteStandardError(
                    "browser.shutdown.close-timeout",
                    SecretSafeDiagnosticKind.Timeout);
                return false;
            }

            var succeeded = true;
            try
            {
                profileStore?.ReleaseContextsForEngineShutdown();
            }
            catch (Exception exception)
                when (exception is IOException
                    or InvalidDataException
                    or InvalidOperationException)
            {
                SecretSafeDiagnosticProjection.WriteStandardError(
                    "browser.shutdown.context-release-failed",
                    exception);
                succeeded = false;
            }

            try
            {
                Cef.Shutdown();
            }
            finally
            {
                _shutdown = true;
                _initialized = false;
            }

            return succeeded;
        }
    }

    public static async Task<bool> ShutdownAsync(CefBrowserProfileStore profileStore)
    {
        await profileStore.PrepareForShutdownAsync().ConfigureAwait(true);
        foreach (var browser in Cef.Browsers.ToArray()) { browser.Close(force: true); }
        var elapsed = Stopwatch.StartNew();
        while (Cef.Browsers.Any() && elapsed.Elapsed < TimeSpan.FromSeconds(10))
        {
            // Avalonia continues pumping CEF and showing closing progress.
            await Task.Delay(TimeSpan.FromMilliseconds(16)).ConfigureAwait(true);
        }
        return Shutdown(profileStore, TimeSpan.FromMilliseconds(1));
    }

    /// <summary>
    /// Archives only after synchronous CEF shutdown has drained browser work.
    /// Snapshot preparation may await a bounded platform copy process without
    /// holding the CEF state lock or moving CEF shutdown off its owning thread.
    /// </summary>
    public static async Task<bool> SealStateAfterShutdownAsync(
        CefBrowserProfileStore profileStore,
        Func<string, string, CancellationToken, Task>? copyEngineSnapshot = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(profileStore);
        lock (StateGate)
        {
            if (!_shutdown || _initialized)
            {
                throw new InvalidOperationException("Browser state cannot be sealed before CEF shutdown.");
            }
        }

        try
        {
            if (!await profileStore.SealRuntimeStateAfterEngineShutdownAsync(copyEngineSnapshot, cancellationToken).ConfigureAwait(false))
            {
                SecretSafeDiagnosticProjection.WriteStandardError(
                    "browser.shutdown.state-seal-failed",
                    SecretSafeDiagnosticKind.Unexpected);
                return false;
            }
        }
        catch (Exception exception)
            when (exception is IOException
                or InvalidDataException
                or InvalidOperationException
                or OperationCanceledException)
        {
            SecretSafeDiagnosticProjection.WriteStandardError(
                "browser.shutdown.state-seal-failed",
                exception);
            return false;
        }

        return true;
    }

    internal static void ValidateVersions(CefVersions versions)
    {
        ArgumentNullException.ThrowIfNull(versions);
        if (!string.Equals(
                versions.Shim,
                ExpectedShimVersion,
                StringComparison.Ordinal)
            || !string.Equals(
                versions.Cef,
                ExpectedCefVersion,
                StringComparison.Ordinal)
            || !string.Equals(
                versions.Chromium,
                ExpectedChromiumVersion,
                StringComparison.Ordinal))
        {
            throw new InvalidOperationException(
                "The staged CEF runtime does not match the managed binding. "
                + $"Expected shim {ExpectedShimVersion} / CEF "
                + $"{ExpectedCefVersion} / Chromium "
                + $"{ExpectedChromiumVersion}, found CEF {versions.Cef} / "
                + $"Chromium {versions.Chromium} / shim {versions.Shim}.");
        }
    }

    internal static Cef.CefSettings CreateSettings(
        BrowserEngineRuntimeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return new Cef.CefSettings
        {
            // The global context remains unused. Durable user request contexts
            // receive child cache paths under this owner-private working root.
            CachePath = null,
            RootCachePath = options.ProfileDirectory,
            // The language is fixed for the life of the process, so the
            // browser takes the one the rest of the app is already in.
            Locale = BrowserEngineLocale.For(CultureInfo.CurrentUICulture),
            // Leave Chromium's user agent and client hints consistent. CEF's
            // UserAgentProduct replaces the Chrome/version token; it does not
            // append application branding to the default user agent.
            // The vendor callback cannot suppress Chromium's default console
            // emission. Disable native persistence and project warning/error
            // callbacks through CefConsoleMessagePolicy instead.
            LogFile = options.LogFilePath,
            LogSeverity = Cef.CefLogSeverity.Disable,
            PersistSessionCookies = true,
            RemoteDebuggingPort = 0,
        };
    }

    private static void PreparePrivateDirectory(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var fullPath = Path.GetFullPath(path);
        if (File.Exists(fullPath))
        {
            throw new InvalidDataException(
                "Asura couldn't prepare the browser's data folder because a file is in its place.");
        }

        Directory.CreateDirectory(fullPath);
        var info = new DirectoryInfo(fullPath);
        info.Refresh();
        if (info.LinkTarget is not null
            || info.Attributes.HasFlag(FileAttributes.ReparsePoint))
        {
            throw new IOException(
                "The browser runtime root is an unexpected filesystem link.");
        }

        if (!OperatingSystem.IsWindows())
        {
            File.SetUnixFileMode(
                fullPath,
                UnixFileMode.UserRead
                | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute);
        }
    }

    internal static void PrepareProfileLayout(string rootDirectory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(rootDirectory);
        var root = Path.GetFullPath(rootDirectory);

        PreparePrivateDirectory(root);
    }
}

public sealed record BrowserEngineRuntimeOptions
{
    public BrowserEngineRuntimeOptions(
        string profileDirectory,
        string logFilePath,
        string productVersion)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(profileDirectory);
        ArgumentException.ThrowIfNullOrWhiteSpace(logFilePath);
        ArgumentException.ThrowIfNullOrWhiteSpace(productVersion);
        ProfileDirectory = Path.GetFullPath(profileDirectory);
        LogFilePath = Path.GetFullPath(logFilePath);
        ProductVersion = productVersion;
    }

    public string ProfileDirectory { get; }

    public string LogFilePath { get; }

    public string ProductVersion { get; }

}
