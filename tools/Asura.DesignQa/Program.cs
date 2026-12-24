using System.Reflection;
using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views;
using Asura.App.Views.Components;
using Asura.Application;
using Asura.Application.Previews;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Controls.Templates;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.DesignQa;

/// <summary>
/// Presentation-only capture harness. It renders the product's real
/// <see cref="MainWindow"/>, styles, and view models against a deterministic
/// in-memory fixture and writes one PNG per route. Rendering happens in-process
/// through <see cref="RenderTargetBitmap"/>, so it needs no screen-recording
/// permission and never captures unrelated windows.
/// </summary>
internal static class Program
{
    private const string FixtureTimeZone = "Europe/Kyiv";

    public static string OutputDirectory { get; private set; } = string.Empty;

    /// <summary>
    /// A real SQLite database written beside the captures, so the database
    /// preview is exercised against an actual file rather than a mock.
    /// </summary>
    public static string SqliteProbePath { get; private set; } = string.Empty;

    /// <summary>A real TIFF, so the image decoder is exercised on a real file.</summary>
    public static string TiffProbePath { get; private set; } = string.Empty;

    /// <summary>A real two-page PDF, so the renderer is exercised on a document.</summary>
    public static string PdfProbePath { get; private set; } = string.Empty;

    /// <summary>
    /// A JPEG far larger than the bounded preview read, so the whole-file image
    /// path is exercised on a photograph rather than a thumbnail.
    /// </summary>
    public static string JpegProbePath { get; private set; } = string.Empty;

    public static string[] RequestedRoutes { get; private set; } = [];

    public static bool IsWebsiteExport { get; private set; }

    /// <summary>
    /// Whether text is drawn in SF Pro, the face the app gets from macOS, and
    /// not in Skia's own default. Text is measured in the face it is drawn in,
    /// so a check of what fits needs the real one.
    /// </summary>
    public static bool UsesProductFont { get; private set; }

    public static bool IsTerminalFontVerification { get; private set; }

    public static DesignQaBaselineMode BaselineMode { get; private set; }

    public static string BaselinePath { get; private set; } = string.Empty;

    private static readonly string[] GateRoutes =
    [
        "workspace",
        "workspace-minimum",
        "workspace-agent",
        "workspace-file-viewer",
        "workspace-browser",
        "workspace-statistics",
        "workspace-process-monitor",
        "workspace-docker",
        "workspace-git",
        "workspace-database",
        "workspace-redis",
        "settings-appearance",
        "settings-language-region",
        "settings-workspaces",
        "settings-networking",
        "settings-networking-editor",
        "settings-workspace-editor-isolated",
        "settings-workspace-editor-networking",
        "settings-workspace-editor-connections",
        "settings-workspace-editor-ai",
        "settings-terminal",
        "settings-terminal-light",
        "settings-terminal-high-contrast",
        "settings-terminal-scale-200",
        "settings-appearance-scale-250",
        "settings-quick-terminal",
        "settings-keybindings",
        "settings-files",
        "settings-browser",
        "settings-agent",
        "settings-mcp",
        "settings-secrets",
        "settings-secrets-full",
        "settings-diagnostics",
        "settings-about",
        "overlay-command-palette",
        "overlay-new-panel",
        "overlay-layout-designer",
        "settings-appearance-focused",
        "settings-appearance-override",
        "design-system",
        "design-system-light",
        "design-system-high-contrast",
        "design-system-scale-200",
        "design-system-scale-250",
    ];

    [STAThread]
    public static void Main(string[] args)
    {
        // File metadata is intentionally presented in the reader's local
        // time. Pin that environment input before any view model formats a
        // timestamp so captures mean the same thing on developer and hosted
        // machines.
        Environment.SetEnvironmentVariable("TZ", FixtureTimeZone);
        TimeZoneInfo.ClearCachedData();

        // Captures must not depend on the machine's language and region:
        // both cultures are en-US unless --culture asks for another
        // language, such as the pseudo-language (--culture qps-Ploc), whose
        // text then shows what is not in the vocabulary and what clips.
        args = ApplyLeadingOptions(args);

        if (args is ["--compare", var sourcePath, var implementationPath, var outputPath])
        {
            WriteSideBySideComparison(sourcePath, implementationPath, outputPath);
            return;
        }

        if (args is ["--verify-terminal-font"])
        {
            IsTerminalFontVerification = true;
            BuildAvaloniaApp().SetupWithoutStarting();
            VerifyTerminalFont();
            return;
        }

        if (args.FirstOrDefault() is "--gate" or "--approve-baseline")
        {
            BaselineMode = string.Equals(
                args[0],
                "--gate",
                StringComparison.Ordinal)
                ? DesignQaBaselineMode.Verify
                : DesignQaBaselineMode.Approve;
            OutputDirectory = Path.GetFullPath(
                args.ElementAtOrDefault(1)
                ?? Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "artifacts",
                    "design-qa",
                    "gate"));
            BaselinePath = Path.GetFullPath(
                args.ElementAtOrDefault(2)
                ?? Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "tools",
                    "Asura.DesignQa",
                    "design-qa-baseline.json"));
            RequestedRoutes = GateRoutes;
        }

        else if (string.Equals(args.FirstOrDefault(), "--website", StringComparison.Ordinal))
        {
            IsWebsiteExport = true;
            OutputDirectory = Path.GetFullPath(
                args.ElementAtOrDefault(1)
                ?? Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "artifacts",
                    "design-qa",
                    "website"));
            RequestedRoutes = [.. args.Skip(2)];
        }
        else
        {
            OutputDirectory = Path.GetFullPath(
                args.FirstOrDefault()
                ?? Path.Combine(
                    Directory.GetCurrentDirectory(),
                    "artifacts",
                    "design-qa",
                    "current"));
            RequestedRoutes = [.. args.Skip(1)];
        }

        SqliteProbePath = Path.Combine(OutputDirectory, "probe.sqlite");
        TiffProbePath = Path.Combine(OutputDirectory, "probe.tiff");
        PdfProbePath = Path.Combine(OutputDirectory, "probe.pdf");
        JpegProbePath = Path.Combine(OutputDirectory, "probe.jpg");
        BuildAvaloniaApp().StartWithClassicDesktopLifetime(args, ShutdownMode.OnExplicitShutdown);
    }

    /// <summary>
    /// Reads the options that may come before a mode or an output directory:
    /// <c>--culture &lt;name&gt;</c> and <c>--product-font</c>, in either order.
    /// </summary>
    private static string[] ApplyLeadingOptions(string[] args)
    {
        var language = System.Globalization.CultureInfo.GetCultureInfo("en-US");
        while (true)
        {
            if (args is ["--culture", var name, .. var afterCulture])
            {
                language = System.Globalization.CultureInfo.GetCultureInfo(name);
                args = afterCulture;
            }
            else if (args is ["--product-font", .. var afterFont])
            {
                UsesProductFont = true;
                args = afterFont;
            }
            else
            {
                break;
            }
        }

        // Formats stay en-US for a language without a region of its own.
        var formats = language.IsNeutralCulture || Asura.Core.Vocabulary.PseudoLocalization.IsPseudo(language)
            ? System.Globalization.CultureInfo.GetCultureInfo("en-US")
            : language;
        System.Globalization.CultureInfo.DefaultThreadCurrentUICulture = language;
        System.Globalization.CultureInfo.DefaultThreadCurrentCulture = formats;
        System.Globalization.CultureInfo.CurrentUICulture = language;
        System.Globalization.CultureInfo.CurrentCulture = formats;
        return args;
    }

    private static void WriteSideBySideComparison(
        string sourcePath,
        string implementationPath,
        string outputPath)
    {
        const uint columnWidth = 920;
        const uint gutter = 8;
        using var source = new ImageMagick.MagickImage(sourcePath);
        using var implementation = new ImageMagick.MagickImage(implementationPath);
        source.Resize(new ImageMagick.MagickGeometry(columnWidth, 0));
        implementation.Resize(new ImageMagick.MagickGeometry(columnWidth, 0));
        var height = Math.Max(source.Height, implementation.Height);
        using var comparison = new ImageMagick.MagickImage(
            new ImageMagick.MagickColor("#111111"),
            (columnWidth * 2) + gutter,
            height);
        comparison.Composite(
            source,
            0,
            (int)(height - source.Height) / 2,
            ImageMagick.CompositeOperator.Over);
        comparison.Composite(
            implementation,
            (int)(columnWidth + gutter),
            (int)(height - implementation.Height) / 2,
            ImageMagick.CompositeOperator.Over);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(outputPath))!);
        comparison.Format = ImageMagick.MagickFormat.Png;
        comparison.Write(outputPath);
        Console.WriteLine(
            $"COMPARE {sourcePath} + {implementationPath} -> {outputPath} "
            + $"({comparison.Width}x{comparison.Height})");
    }

    private static AppBuilder BuildAvaloniaApp()
    {
        var builder = AppBuilder.Configure<QaApplication>()
            // Headless with real Skia drawing: every capture already renders
            // offscreen through RenderTargetBitmap, so the on-screen windows
            // only ever existed to pump layout — and stole focus doing it.
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions
            {
                UseHeadlessDrawing = false,
            });
        if (IsWebsiteExport || UsesProductFont)
        {
            // Headless Skia defaults to Helvetica on macOS. Layout checks
            // can use the OS font directly. Artwork keeps its explicit OTFs.
            var systemFont = !IsWebsiteExport && OperatingSystem.IsMacOS();
            builder = builder
                .With(new FontManagerOptions
                {
                    DefaultFamilyName = WebsiteUiFontCollection.FamilyReference(systemFont),
                })
                .ConfigureFonts(fontManager =>
                    fontManager.AddFontCollection(new WebsiteUiFontCollection(systemFont)));
        }
        else
        {
            builder = builder.WithInterFont();
        }

        return builder
            .ConfigureFonts(fontManager =>
                fontManager.AddFontCollection(new AsuraTerminalFontCollection()))
            .LogToTrace();
    }

    private static void VerifyTerminalFont()
    {
        var faces = new[]
        {
            (File: "JetBrainsMono-Regular.ttf", Style: FontStyle.Normal, Weight: FontWeight.Normal),
            (File: "JetBrainsMono-Bold.ttf", Style: FontStyle.Normal, Weight: FontWeight.Bold),
            (File: "JetBrainsMono-Italic.ttf", Style: FontStyle.Italic, Weight: FontWeight.Normal),
            (File: "JetBrainsMono-BoldItalic.ttf", Style: FontStyle.Italic, Weight: FontWeight.Bold),
        };

        foreach (var face in faces)
        {
            var assetUri = new Uri(
                $"avares://Asura.App/Assets/Fonts/JetBrainsMono/{face.File}",
                UriKind.Absolute);
            using var asset = AssetLoader.Open(assetUri);
            if (asset.Length == 0)
            {
                throw new InvalidOperationException($"Embedded terminal font is empty: {face.File}.");
            }

            var typeface = new Typeface(
                AsuraTerminalFontCollection.Family,
                face.Style,
                face.Weight);
            if (!FontManager.Current.TryGetGlyphTypeface(typeface, out var glyphTypeface)
                || !string.Equals(glyphTypeface.FamilyName, AsuraTerminalFontCollection.FamilyName
, StringComparison.Ordinal) || glyphTypeface.Style != face.Style
                || glyphTypeface.Weight != face.Weight
                || glyphTypeface.Stretch != FontStretch.Normal
                || glyphTypeface.FontSimulations != FontSimulations.None
                || !glyphTypeface.Metrics.IsFixedPitch)
            {
                throw new InvalidOperationException(
                    $"Embedded terminal font did not resolve to its exact fixed-pitch face: {face.File}.");
            }
        }

        Console.WriteLine(
            $"Verified embedded {AsuraTerminalFontCollection.FamilyName}: "
            + "regular, bold, italic, and bold italic are fixed-pitch native faces.");
    }
}

internal sealed record RouteCapture(
    string Name,
    Action<MainWindowViewModel> Apply,
    string? FocusFirst = null,
    int Width = 1440,
    int Height = 900,
    ThemePreference? Theme = null,
    string? ClickFirst = null,
    Action<MainWindow>? PrepareCapture = null,
    Func<MainWindowViewModel, Window>? Dialog = null,
    bool HighContrast = false);

internal sealed class QaApplication : Avalonia.Application
{
    private static readonly QaAiProfileRuntime AgentProfiles = new();

    private static readonly QaOfflineAgentRuntime AgentRuntime = new();

    private static readonly EmptyFileClients Files = new();

    private static readonly QaDockerEngineClient Docker = new();
    private static readonly QaGitRepositoryClient Git = new();
    private static readonly QaCredentialLibrary CredentialLibrary = new();

    /// <summary>The Settings window's size when a route does not ask for more.</summary>
    private const int SettingsCaptureWidth = 1100;
    private const int SettingsCaptureHeight = 820;
    private const int DefaultCaptureHeight = 900;

    private static readonly ThemePreference s_light = new(
        ThemePreference.Default.Id, ThemePreference.Default.Name, AppearanceMode.Light,
        PlatformProfile.Automatic, AccentPreference.FollowHost);

    private static readonly ThemePreference s_largeText = new(
        ThemePreference.Default.Id, ThemePreference.Default.Name, AppearanceMode.Dark,
        PlatformProfile.Automatic, AccentPreference.FollowHost, 2);

    private static readonly RouteCapture[] Routes =
    [
        new("settings-security", vm => vm.ShowSettings(SettingsPage.Secrets)),
        new("settings-appearance", vm => vm.ShowSettings(SettingsPage.Appearance)),
        new("settings-workspaces", vm => vm.ShowSettings(SettingsPage.Workspaces)),
        new("settings-networking", vm => vm.ShowSettings(SettingsPage.Networking)),
        // The connection editor is a dialog, opened on the saved proxy so the
        // account and credential slots render filled rather than blank.
        new(
            "settings-networking-editor",
            vm => vm.ShowSettings(SettingsPage.Networking),
            Dialog: OpenNetworkConnectionEditor),
        new("settings-terminal", vm => vm.ShowSettings(SettingsPage.Terminal)),
        new("settings-quick-terminal", vm => vm.ShowSettings(SettingsPage.QuickTerminal)),
        new("settings-keybindings", vm => vm.ShowSettings(SettingsPage.Keybindings)),
        new("settings-connections", vm => vm.ShowSettings(SettingsPage.Connections)),
        // An editor asked over Settings takes the page's place.
        new(
            "settings-connection-editor",
            vm => vm.ShowSettings(SettingsPage.Connections),
            PrepareCapture: static window => OpenSheet(
                new ConnectionEditorDialog(((MainWindowViewModel)window.DataContext!).CreateUnifiedConnectionEditor()),
                SettingsWindow.Current!)),
        new("settings-files", vm => vm.ShowSettings(SettingsPage.Files)),
        new("settings-browser", vm => vm.ShowSettings(SettingsPage.Browser)),
        new("settings-agent", vm => vm.ShowSettings(SettingsPage.Agent)),
        // A dialog over a window is a sheet inside it: the window washes
        // back and the dialog stands on it. A large editor gives way to the
        // window; a small dialog keeps its own size.
        new(
            "settings-sheet-ai-provider",
            vm => vm.ShowSettings(SettingsPage.Agent),
            PrepareCapture: static _ => OpenSheet(
                new AiProviderProfileEditorDialog(new AiProviderProfileEditorViewModel(new QaAiProfileRuntime(), [])),
                SettingsWindow.Current!)),
        new(
            "settings-sheet-shortcut-recorder",
            vm => vm.ShowSettings(SettingsPage.Keybindings),
            PrepareCapture: static _ => OpenSheet(new ShortcutRecorderDialog(), SettingsWindow.Current!)),
        new(
            "main-sheet-confirmation",
            vm => vm.ShowWorkspace(),
            PrepareCapture: static window => OpenSheet(Confirmations.DiscardChanges(), window)),
        new(
            "settings-mcp",
            vm => vm.ShowSettings(SettingsPage.Mcp),
            PrepareCapture: ScrollSettingsToMcp),
        new("settings-secrets", vm => vm.ShowSettings(SettingsPage.Secrets)),
        // The whole page: the shared credentials under the forms, and the
        // workspaces that keep credentials of their own.
        new("settings-secrets-full", vm => vm.ShowSettings(SettingsPage.Secrets), Height: 1420),
        // With the page's own sections bound, as the product binds them: the
        // cache and logs, the crash-recovery runs, and the bundle.
        new(
            "settings-diagnostics",
            vm => vm.ShowSettings(SettingsPage.Diagnostics),
            PrepareCapture: QaDiagnostics.BindSettingsPage),
        new(
            "settings-diagnostics-full",
            vm => vm.ShowSettings(SettingsPage.Diagnostics),
            Height: 1500,
            PrepareCapture: QaDiagnostics.BindSettingsPage),
        // The grouped form in the appearances it has to survive: light, the
        // high-contrast plates that gain an edge, and the largest text sizes,
        // where the sidebar widens and rows grow with their text.
        new(
            "settings-terminal-light",
            vm => vm.ShowSettings(SettingsPage.Terminal),
            Theme: new ThemePreference(
                ThemePreference.Default.Id,
                ThemePreference.Default.Name,
                AppearanceMode.Light,
                PlatformProfile.Automatic,
                AccentPreference.FollowHost)),
        new(
            "settings-terminal-high-contrast",
            vm => vm.ShowSettings(SettingsPage.Terminal),
            HighContrast: true),
        new(
            "settings-terminal-scale-200",
            vm => vm.ShowSettings(SettingsPage.Terminal),
            Theme: AppearanceScale(2)),
        new(
            "settings-appearance-scale-250",
            vm => vm.ShowSettings(SettingsPage.Appearance),
            Theme: AppearanceScale(2.5)),
        new("settings-about", vm => vm.ShowSettings(SettingsPage.About)),
        new("linux-profile-choice", vm => vm.ShowWorkspace(),
            Dialog: static _ => new LinuxProfileChoiceWindow(_ => { })),
        new("settings-notifications", vm => vm.ShowSettings(SettingsPage.Notifications)),
        new("settings-git", vm => vm.ShowSettings(SettingsPage.Git)),
        // About Asura is a small window of its own, opened from the
        // application menu over the active main window's view model.
        new(
            "about-window",
            vm => vm.ShowWorkspace(),
            Dialog: static vm => new AboutWindow { DataContext = vm }),
        new("overlay-command-palette", vm =>
        {
            vm.ShowWorkspace();
            vm.ShowOverlay(ShellOverlay.CommandPalette);
        }),
        // Add Panel is a menu on the title band's "+" now, opened the way
        // the menu command opens it.
        new(
            "overlay-new-panel",
            vm => vm.ShowWorkspace(),
            PrepareCapture: OpenAddPanelMenu),
        // Opened on a real layout: an empty designer hides every defect the
        // populated one would show.
        new("overlay-layout-designer", vm =>
        {
            vm.ShowWorkspace();
            vm.BeginEditLayout(new LayoutId("grid-four"));
        }),
        new("workspace", vm => vm.ShowWorkspace()),
        new("workspace-credentials", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentials),
        new("workspace-credential-editor", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialEditor),
        new("workspace-credential-library", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialLibrary),
        new("workspace-credential-store", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialStore),
        new("workspace-credential-single", vm => vm.ShowWorkspace(), PrepareCapture: OpenSingleCredential),
        new("workspace-credential-sources", vm => vm.ShowWorkspace(), PrepareCapture: window => OpenSourcePicker(window, "locked")),
        new("workspace-credential-inline", vm => vm.ShowWorkspace(), PrepareCapture: window => OpenSourcePicker(window, "inline")),
        new("workspace-credential-matched", vm => vm.ShowWorkspace(), PrepareCapture: window => OpenSourcePicker(window, "matched")),
        new("workspace-credential-group", vm => vm.ShowWorkspace(), PrepareCapture: window => OpenSourcePicker(window, "group")),
        new("workspace-credential-picker", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialPicker),
        new("workspace-credential-review", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialReview),
        new("workspace-credential-bitwarden", vm => vm.ShowWorkspace(), PrepareCapture: OpenBitwardenSetup),
        new("workspace-credential-code", vm => vm.ShowWorkspace(), PrepareCapture: OpenBitwardenCode),
        new("workspace-credential-locked", vm => vm.ShowWorkspace(), PrepareCapture: OpenLockedBitwarden),
        new("workspace-credential-quick", vm => vm.ShowWorkspace(), PrepareCapture: OpenQuickSetup),
        new("workspace-credential-pin", vm => vm.ShowWorkspace(), PrepareCapture: window => OpenQuickBitwarden(window, "Pin")),
        new("workspace-credential-touch", vm => vm.ShowWorkspace(), PrepareCapture: window => OpenQuickBitwarden(window, "VaultSensor")),
        new("workspace-credential-vault", vm => vm.ShowWorkspace(), PrepareCapture: OpenBitwardenVault),
        new("workspace-credential-find", vm => vm.ShowWorkspace(), PrepareCapture: FindBitwardenLogins),
        new("workspace-credential-delete", vm => vm.ShowWorkspace(), PrepareCapture: ConfirmCredentialDelete),
        new("workspace-credential-discard", vm => vm.ShowWorkspace(), PrepareCapture: DiscardCredentialForm),
        new("workspace-credential-invalid", vm => vm.ShowWorkspace(), PrepareCapture: RefuseCredentialForm),
        new("workspace-credential-idle", vm => vm.ShowWorkspace(), PrepareCapture: WarnBeforeCredentialsClose),
        new("workspace-credential-blocked", vm => vm.ShowWorkspace(), PrepareCapture: OpenBlockedCredentials),
        new("workspace-credentials-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480,
            PrepareCapture: OpenCredentials),
        new("workspace-credential-first", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentials),
        new("workspace-credential-chooser", vm => vm.ShowWorkspace(), PrepareCapture: OpenManagerChooser),
        new("workspace-credential-details", vm => vm.ShowWorkspace(), PrepareCapture: OpenManagerDetails),
        new("workspace-credentials-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: OpenCredentials),
        new("workspace-credential-chooser-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: OpenManagerChooser),
        new("workspace-credential-chooser-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: OpenManagerChooser),
        new("workspace-credential-chooser-large", vm => vm.ShowWorkspace(), Theme: s_largeText, PrepareCapture: OpenManagerChooser),
        new("workspace-credential-details-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: OpenManagerDetails),
        new("workspace-credential-connections", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialConnections),
        new("workspace-credential-menu-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: OpenCredentialMenu),
        new("workspace-credential-filled", vm => vm.ShowWorkspace(), PrepareCapture: ShowCredentialFilled),
        new("workspace-credential-filled-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: ShowCredentialFilled),
        new("workspace-credential-locked-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: OpenLockedBitwarden),
        new("workspace-credential-picker-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: OpenCredentialPicker),
        new("workspace-credential-inline-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: window => OpenSourcePicker(window, "inline")),
        new("workspace-credential-review-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: OpenCredentialReview),
        new("workspace-credential-library-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: OpenCredentialLibrary),
        new("workspace-credential-locked-light", vm => vm.ShowWorkspace(), Theme: s_light, PrepareCapture: OpenLockedBitwarden),
        new("workspace-credential-library-contrast", vm => vm.ShowWorkspace(), PrepareCapture: OpenCredentialLibrary, HighContrast: true),
        new("workspace-credential-picker-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: OpenCredentialPicker),
        new("workspace-credential-review-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480, PrepareCapture: OpenCredentialReview),
        new("workspace-credential-picker-large", vm => vm.ShowWorkspace(), Theme: s_largeText, PrepareCapture: OpenCredentialPicker),
        new("workspace-credential-inline-large", vm => vm.ShowWorkspace(), Theme: s_largeText, PrepareCapture: window => OpenSourcePicker(window, "inline")),
        new("workspace-credential-review-large", vm => vm.ShowWorkspace(), Theme: s_largeText, PrepareCapture: OpenCredentialReview),
        new("workspace-credential-library-large", vm => vm.ShowWorkspace(), Width: 1960, Height: 1100, Theme: s_largeText, PrepareCapture: OpenCredentialLibrary),
        // The window's own minimum, 640 × 480: the size Split View and tiling
        // can give it, and the one the layout has to hold together at.
        new("workspace-minimum", vm => vm.ShowWorkspace(), Width: 640, Height: 480),
        // Every mark at once: a panel that asked, the tab and workspace that
        // inherit it, and the rail showing which workspaces are running.
        new(
            "workspace-attention",
            vm =>
            {
                vm.ShowWorkspace();
                MarkBackgroundTabForAttention(vm);
            }),
        // The rail tile opened for closing, in the rail itself: the expansion
        // has to overflow the sidebar and draw over the canvas, which a probe
        // window cannot show.
        new(
            "workspace-rail-close",
            vm =>
            {
                vm.ShowWorkspace();
                MarkBackgroundTabForAttention(vm);
            },
            PrepareCapture: ShowRailTileCloseAction),
        new(
            "workspace-drag-ghost",
            vm => vm.ShowWorkspace(),
            PrepareCapture: ShowSampleDragGhost),
        new(
            "workspace-transfers",
            vm =>
            {
                vm.ShowWorkspace();
                Files.PublishSampleTransfer();
            },
            ClickFirst: WorkspacesText.ViewOpenTransfers,
            PrepareCapture: CloseTransferManagerAfterRoute),
        new("workspace-cli-agents", ShowCliAgents),
        new("workspace-cli-completed", vm =>
        {
            ShowCliAgents(vm, completed: true);
            ApplyTabPlacement(vm, TabStripPlacement.Top);
        }),
        new("workspace-cli-stacked", vm => ShowCliList(vm, TabStripPlacement.Left)),
        new("workspace-cli-stacked-right", vm => ShowCliList(vm, TabStripPlacement.Right)),
        new("workspace-cli-list", vm => ShowCliList(vm, TabStripPlacement.Top)),
        new("workspace-cli-list-light", vm => ShowCliList(vm, TabStripPlacement.Top), Theme: new ThemePreference(
            ThemePreference.Default.Id, ThemePreference.Default.Name, AppearanceMode.Light,
            PlatformProfile.Automatic, AccentPreference.FollowHost)),
        new("workspace-cli-agents-minimum", ShowCliAgents, Width: 640, Height: 480),
        new(
            "workspace-cli-launch",
            vm => ShowCliList(vm, TabStripPlacement.Top),
            ClickFirst: ShellText.CliNewAgent,
            PrepareCapture: window => PrepareCliLaunch(window, advanced: false)),
        new(
            "workspace-cli-advanced",
            vm => ShowCliList(vm, TabStripPlacement.Top),
            ClickFirst: ShellText.CliNewAgent,
            PrepareCapture: window => PrepareCliLaunch(window, advanced: true)),
        // The agent panel's conversation layout is otherwise unreviewable: the
        // harness has no provider and reaches no endpoint, so every other route
        // can only render the panel's empty state.
        new("workspace-agent", vm =>
        {
            vm.ShowWorkspace();
            // Floating is the default, so the panel is summoned the way a
            // person summons it — this capture reviews the flyout state.
            vm.ToggleAgentPanel();
            MarkTerminalPanelForAgentActivity(vm);
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleConversation();
        }),
        new("workspace-agent-reasoning", vm =>
        {
            vm.ShowWorkspace();
            vm.ToggleAgentPanel();
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleReasoningConversation();
        }, PrepareCapture: ShowReasoningStart),
        new("workspace-agent-context", vm =>
        {
            vm.ShowWorkspace();
            vm.ToggleAgentPanel();
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleReasoningConversation();
        }, PrepareCapture: window =>
        {
            var context = window.GetVisualDescendants().OfType<Button>()
                .Single(button => button.Content is ContextWindowDonut);
            context.Flyout!.ShowAt(context);
        }),
        // The same panel pinned: the layout holds a slot for it and the canvas
        // moves aside instead of being covered.
        new("workspace-agent-docked", vm =>
        {
            vm.ShowWorkspace();
            _ = vm.ToggleAgentPanelPinAsync(CancellationToken.None);
            MarkTerminalPanelForAgentActivity(vm);
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleConversation();
        }),
        new("workspace-agent-failed", vm =>
        {
            vm.ShowWorkspace();
            _ = vm.ToggleAgentPanelPinAsync(CancellationToken.None);
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleFailure();
        }),
        // Approval cards at the docked panel width, with their disclosure open
        // and closed. The fixture never performs the requested action.
        new("workspace-agent-approval", vm =>
        {
            vm.ShowWorkspace();
            vm.ToggleAgentPanel();
            if (!vm.IsAgentPanelDocked)
            {
                _ = vm.ToggleAgentPanelPinAsync(CancellationToken.None);
            }
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleApproval();
        }),
        new("workspace-agent-approval-details", vm =>
        {
            vm.ShowWorkspace();
            vm.ToggleAgentPanel();
            if (!vm.IsAgentPanelDocked)
            {
                _ = vm.ToggleAgentPanelPinAsync(CancellationToken.None);
            }
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleApproval();
        }, PrepareCapture: window =>
        {
            var approval = window.GetVisualDescendants().OfType<AgentApprovalCardView>().Single();
            ApprovalDetails(approval).IsExpanded = true;
        }),
        new("workspace-agent-approval-light", vm =>
        {
            vm.ShowWorkspace();
            vm.ToggleAgentPanel();
            if (!vm.IsAgentPanelDocked)
            {
                _ = vm.ToggleAgentPanelPinAsync(CancellationToken.None);
            }
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleApproval();
        }, Width: 1080, Height: 680, Theme: new ThemePreference(
            ThemePreference.Default.Id, ThemePreference.Default.Name, AppearanceMode.Light,
            PlatformProfile.Automatic, AccentPreference.FollowHost), PrepareCapture: window =>
        {
            var approval = window.GetVisualDescendants().OfType<AgentApprovalCardView>().Single();
            ApprovalDetails(approval).IsExpanded = false;
        }),
        new("workspace-agent-capability", vm =>
        {
            vm.ShowWorkspace();
            vm.ToggleAgentPanel();
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleCapabilityRequest();
        }),
        // The local utility panels against deterministic data. These are full
        // workspace routes rather than component probes so the website receives
        // the tab strip, rail, panel chrome, and product content together.
        new("workspace-file-viewer", vm =>
        {
            vm.ShowWorkspace();
            AddSampleFilePanel(vm);
        }, PrepareCapture: SelectFileViewerPreview),
        new("workspace-statistics", vm =>
        {
            vm.ShowWorkspace();
            AddSampleStatisticsPanel(vm);
        }),
        new("workspace-process-monitor", vm =>
        {
            vm.ShowWorkspace();
            AddSampleProcessMonitorPanel(vm);
        }),
        // Four terminals in a grid, one per host kind: what the site shows for
        // the Terminal panel. Website-only content; elsewhere the tab holds
        // the same unavailable panels as the default workspace.
        new("workspace-terminals", vm =>
        {
            vm.ShowWorkspace();
            AddSampleTerminalGrid(vm);
        }),
        new("workspace-browser", vm =>
        {
            vm.ShowWorkspace();
            AddSampleBrowserPanel(vm);
        }),
        // The browser bound to an SSH connection, on that host's own
        // localhost: the page the site's remote-localhost argument shows.
        // Outside website mode it is the same unavailable panel as above.
        new("workspace-browser-remote", vm =>
        {
            vm.ShowWorkspace();
            AddSampleBrowserPanel(vm, WebsiteDummyPanelContent.RemoteDevServer);
        }),
        new("workspace-browser-narrow", vm => vm.ShowWorkspace(),
            PrepareCapture: window => PrepareBrowserHeader(window, 470, open: false)),
        new("workspace-browser-overflow", vm => vm.ShowWorkspace(),
            PrepareCapture: window => PrepareBrowserHeader(window, 470, open: true)),
        new("workspace-browser-overflow-small", vm => vm.ShowWorkspace(),
            PrepareCapture: window => PrepareBrowserHeader(window, 280, open: true)),
        new("workspace-browser-overflow-scroll", vm => vm.ShowWorkspace(),
            PrepareCapture: window => PrepareBrowserHeader(window, 200, open: true)),
        new("workspace-browser-wide", vm => vm.ShowWorkspace(),
            PrepareCapture: window => PrepareBrowserHeader(window, 1000, open: false)),
        new("workspace-kubernetes", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false);
        }, Width: 1840, Height: 1196),
        // The agent docked beside the cluster with a reviewed mutation waiting
        // for approval: the site's "decide what it may change" argument.
        new("workspace-kubernetes-agent", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false);
            vm.ToggleAgentPanel();
            if (!vm.IsAgentPanelDocked)
            {
                _ = vm.ToggleAgentPanelPinAsync(CancellationToken.None);
            }
            AgentProfiles.PublishSampleProfile();
            AgentRuntime.PublishSampleKubernetesApproval();
        }),
        new("workspace-kubernetes-detail", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false, selected: true);
        }, Width: 1840, Height: 1196),
        new("workspace-kubernetes-manifest", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false, selected: true);
        }, Width: 1840, Height: 1196, PrepareCapture: window => SelectKubernetesInspectorTab(window, KubernetesText.ManifestTab)),
        new("workspace-kubernetes-namespaces", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false);
        }, Width: 1840, Height: 1196, PrepareCapture: OpenKubernetesNamespaceSelector),
        new("workspace-kubernetes-nodes", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false, nodes: true);
        }, Width: 1840, Height: 1196),
        new("workspace-kubernetes-node-maintenance", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleKubernetesPanel(vm, narrow: false, selected: true, nodes: true);
            panel.ReviewNodeDrainAsync().GetAwaiter().GetResult();
        }, Width: 1840, Height: 1196, PrepareCapture: window => SelectKubernetesInspectorTab(window, KubernetesText.ActionsTab)),
        new("workspace-kubernetes-actions", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleKubernetesPanel(vm, narrow: false, selected: true, resource: "deployments");
            panel.Replicas = "5";
            panel.ReviewScaleAsync().GetAwaiter().GetResult();
        }, Width: 1840, Height: 1196, PrepareCapture: window => SelectKubernetesInspectorTab(window, KubernetesText.ActionsTab)),
        new("workspace-kubernetes-ports", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleKubernetesPanel(vm, narrow: false, selected: true);
            panel.ForwardPort = "8080";
            panel.StartForwardAsync().GetAwaiter().GetResult();
        }, Width: 1840, Height: 1196, PrepareCapture: window => SelectKubernetesInspectorTab(window, KubernetesText.PortsTab)),
        new("workspace-kubernetes-shell", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: false, selected: true);
        }, Width: 1840, Height: 1196, PrepareCapture: window => SelectKubernetesInspectorTab(window, KubernetesText.ActionsTab)),
        new("workspace-kubernetes-logs", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleKubernetesPanel(vm, narrow: false, selected: true);
            panel.LoadLogsAsync().GetAwaiter().GetResult();
        }, Width: 1840, Height: 1196, PrepareCapture: window => SelectKubernetesInspectorTab(window, KubernetesText.LogsTab)),
        new("workspace-kubernetes-helm", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleKubernetesPanel(vm, narrow: false);
            panel.LoadHelmAsync().GetAwaiter().GetResult();
            panel.SelectedRelease = panel.Releases[3];
        }, Width: 1840, Height: 1196, PrepareCapture: ShowKubernetesHelm),
        new("workspace-kubernetes-helm-change", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleKubernetesPanel(vm, narrow: false);
            panel.LoadHelmAsync().GetAwaiter().GetResult();
            panel.SelectedRelease = panel.Releases[3];
        }, Width: 1840, Height: 1196, PrepareCapture: ShowKubernetesHelmChange),
        new("workspace-kubernetes-narrow", vm =>
        {
            vm.ShowWorkspace();
            AddSampleKubernetesPanel(vm, narrow: true);
        }, Width: 1080, Height: 680),
        // The Docker browser with realistic engine data: navigation, selected
        // container, lifecycle affordances, inspection rows, and live metrics.
        new("workspace-docker", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm);
        }),
        // A volume's Info: its own fields, not a container's.
        new("workspace-docker-volume-info", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleDockerPanel(vm);
            panel.SelectSection(DockerPanelSection.Volumes);
            panel.SelectedResource = panel.Resources[0];
            panel.SelectDetail(DockerPanelDetail.Info);
        }),
        new("workspace-docker-logs", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectDetail(DockerPanelDetail.Logs);
        }),
        new("workspace-docker-log-search", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleDockerPanel(vm);
            panel.SelectDetail(DockerPanelDetail.Logs);
            panel.LogSearchText = "warn";
            panel.LogSearchContext = 2;
            panel.SearchLogsAsync().GetAwaiter().GetResult();
        }),
        new("workspace-docker-json", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectDetail(DockerPanelDetail.Json);
        }),
        new("workspace-docker-shell", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectDetail(DockerPanelDetail.Shell);
        }),
        new("workspace-docker-files", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectDetail(DockerPanelDetail.Files);
        }, PrepareCapture: SelectDockerReadmePreview),
        new("workspace-docker-images", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectSection(DockerPanelSection.Images);
        }),
        new("workspace-docker-volumes", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectSection(DockerPanelSection.Volumes);
        }),
        new("workspace-docker-networks", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectSection(DockerPanelSection.Networks);
        }),
        new("workspace-docker-narrow", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDockerPanel(vm).SelectSection(DockerPanelSection.Containers);
        }, Width: 1080),
        // The Git panel over a stub repository: working set, staged set, the
        // commit composer, and the structured diff with semantic line bands.
        new("workspace-git", vm =>
        {
            vm.ShowWorkspace();
            AddSampleGitPanel(vm);
        }),
        new("workspace-git-history", vm =>
        {
            vm.ShowWorkspace();
            // The stub client answers synchronously, so the history detail
            // and its diff are already loaded when the capture happens.
            var panel = AddSampleGitPanel(vm);
            panel.Section = GitPanelSection.AllCommits;
            panel.DetailTab = GitCommitDetailTab.Changes;
        }),
        new("workspace-git-commit-tab", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleGitPanel(vm);
            panel.Section = GitPanelSection.AllCommits;
            panel.DetailTab = GitCommitDetailTab.Commit;
        }),
        new("workspace-git-file-tree", vm =>
        {
            vm.ShowWorkspace();
            var panel = AddSampleGitPanel(vm);
            panel.Section = GitPanelSection.AllCommits;
            panel.DetailTab = GitCommitDetailTab.FileTree;
            panel.SelectedTreeNode = panel.CommitTreeRoots
                .FirstOrDefault(node => !node.IsDirectory);
        }),
        new("workspace-git-narrow", vm =>
        {
            vm.ShowWorkspace();
            AddSampleGitPanel(vm);
        }, Width: 1080),
        new("workspace-git-open", vm =>
        {
            vm.ShowWorkspace();
            AddSampleGitPanel(vm, repositoryPath: null);
        }),
        new(
            "git-repository-picker",
            vm =>
            {
                vm.ShowWorkspace();
                AddSampleGitPanel(vm, repositoryPath: null);
            },
            Dialog: vm =>
            {
                var panel = AddSampleGitPanel(vm, repositoryPath: null);
                return new GitRepositoryPickerDialog(panel.CreateRepositoryPicker());
            }),
        // The database viewer with a connected stub: table list, query editor,
        // and a populated result grid. Last workspace route, because the added
        // panel stays in the shared fixture.
        new("workspace-database", vm =>
        {
            vm.ShowWorkspace();
            AddSampleDatabasePanel(vm);
        }),
        // The Redis panel's three perspectives, each against a connected stub:
        // key browser with a value selected, a search index with results, and a
        // subscription that has already received messages.
        new("workspace-redis", vm =>
        {
            vm.ShowWorkspace();
            AddSampleRedisPanel(vm, RedisWorkspacePerspective.Browser);
        }),
        // The create-key sheet is only reachable through its toolbar action, so
        // it needs a route of its own or it is never looked at again.
        new("workspace-redis-new-key", vm =>
        {
            vm.ShowWorkspace();
            AddSampleRedisPanel(vm, RedisWorkspacePerspective.Browser);
        }, PrepareCapture: OpenRedisNewKeySheet),
        // A document is edited as a document: the highlighted editor is only
        // reachable on a JSON key, so it gets a route of its own.
        new("workspace-redis-json", vm =>
        {
            vm.ShowWorkspace();
            AddSampleRedisPanel(vm, RedisWorkspacePerspective.Browser, selectedKeyType: "json");
        }),
        new("workspace-redis-search", vm =>
        {
            vm.ShowWorkspace();
            AddSampleRedisPanel(vm, RedisWorkspacePerspective.Search);
        }),
        new("workspace-redis-pubsub", vm =>
        {
            vm.ShowWorkspace();
            AddSampleRedisPanel(vm, RedisWorkspacePerspective.PubSub);
        }),
        new("settings-workspace-editor", vm =>
        {
            vm.ShowSettings(SettingsPage.Workspaces);
            vm.BeginEditWorkspace(new WorkspaceId("operations"));
        }, Height: 1200),
        // The isolated workspace's General tab: host mounts and the runtime
        // image, which the plain editor never shows.
        new("settings-workspace-editor-isolated", vm =>
        {
            vm.ShowSettings(SettingsPage.Workspaces);
            vm.BeginEditWorkspace(new WorkspaceId("field"));
        }, Height: 1500, PrepareCapture: ScrollWorkspaceEditorToIsolation),
        // The Tabs tab: the workspace's tabs and the selected tab's settings.
        new("settings-workspace-editor-tabs", vm =>
        {
            vm.ShowSettings(SettingsPage.Workspaces);
            vm.BeginEditWorkspace(new WorkspaceId("operations"));
            vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Tabs;
        }, Height: 1200),
        // The Connections tab of a workspace with connections of its own,
        // and of one with none.
        new(
            "settings-workspace-editor-connections",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("field"));
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Connections;
            },
            Height: 1200),
        new(
            "settings-workspace-editor-connections-empty",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Connections;
            },
            Height: 1200),
        // The Network tab of a workspace with network settings of its own:
        // its route, kill switch, and the routes it offers.
        new(
            "settings-workspace-editor-networking",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("field"));
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Network;
            },
            Height: 1200),
        // The same tab of a workspace that follows the app default.
        new(
            "settings-workspace-editor-networking-default",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Network;
            },
            Height: 1200),
        // The AI tab with the workspace's own configuration on: the rows it
        // shows, with the capabilities' Off, Ask, and Auto.
        new(
            "settings-workspace-editor-ai",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
                vm.WorkspaceEditor!.AgentPolicy.IsEnabled = true;
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Ai;
            },
            Height: 1500),
        // The same tab of a workspace that follows the app default.
        new(
            "settings-workspace-editor-ai-default",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Ai;
            },
            Height: 1200),
        // The two interactions a still capture cannot otherwise reach. Both
        // drive the real controls — the flyout is opened as a click opens it,
        // and the reorder is a genuine press-move-release on the drag handle —
        // so these captures are evidence that they work, not that they render.
        new(
            "settings-workspace-editor-add",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
            },
            Height: 1200,
            Dialog: OpenAddTabDialog),
        // The same dialog with the workspace-only screen chosen, because the
        // name and layout it then asks for are the part a static list cannot
        // show.
        new(
            "settings-workspace-editor-add-new-screen",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
            },
            Height: 1200,
            Dialog: viewModel =>
            {
                var dialog = OpenAddTabDialog(viewModel);
                dialog.FindControl<ListBox>("SourceList")!.SelectedIndex = 0;
                return dialog;
            }),
        new(
            "settings-workspace-editor-reorder",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
                vm.WorkspaceEditor!.SelectedSection = WorkspaceSettingsSection.Tabs;
            },
            Height: 1200,
            PrepareCapture: DragLastTabToTop),
        new(
            "settings-workspace-editor-switch",
            vm =>
            {
                vm.ShowSettings(SettingsPage.Workspaces);
                vm.BeginEditWorkspace(new WorkspaceId("operations"));
                // Dirty on purpose: asking for another workspace's settings
                // has to save the edit in progress before the editor moves.
                vm.WorkspaceEditor!.Name = "Operations (renamed)";
            },
            Height: 1200,
            PrepareCapture: SwitchTheEditorToData),
        // Keyboard focus has its own visuals; capturing it keeps the focus ring
        // reviewable instead of only reachable by hand.
        new("settings-appearance-focused", vm => vm.ShowSettings(SettingsPage.Appearance), FocusFirst: SettingsText.NavSearchSettingsAccessibleName),
        // The whole settings-apply-immediately loop, end to end: the click
        // commits the theme, the catalog change re-publishes the resources, and
        // the capture must visibly loosen against plain settings-appearance.
        // Spacious, because the macOS profile the harness runs under already
        // arrives compact, and choosing the density on show changed nothing.
        new(
            "settings-appearance-density-spacious",
            vm => vm.ShowSettings(SettingsPage.Appearance),
            ClickFirst: SettingsText.AppearanceSpaciousDensityAccessibleName),
        // Long settings pages are also captured whole, so a section below the
        // fold is reviewable without scrolling by hand.
        new("settings-appearance-full", vm => vm.ShowSettings(SettingsPage.Appearance), Height: 2100),
        // The appearance override open, as a row of the Theme plate: what it
        // opens on stands unframed under its header.
        new(
            "settings-appearance-override",
            vm => vm.ShowSettings(SettingsPage.Appearance),
            ClickFirst: SettingsText.AppearanceOverrideSystemAppearanceAccessibleName),
        new("settings-terminal-full", vm => vm.ShowSettings(SettingsPage.Terminal), Height: 1500),
        // The corner and density settings are only worth having if they visibly
        // reshape the interface. Capturing both extremes makes a regression that
        // silently disconnects them show up as two identical images.
        new(
            "appearance-corners-tight",
            vm => vm.ShowWorkspace(),
            Theme: AppearanceExtreme(InterfaceDensity.Compact)),
        new(
            "appearance-corners-round",
            vm => vm.ShowWorkspace(),
            Theme: AppearanceExtreme(InterfaceDensity.Comfortable)),
        // The tab strip on the side, over the fixture's first tab. The side
        // strip is a separate tree from the top strip — vertical orientation,
        // its own icon-picker placement, its own concentric metrics — and
        // the window reads the placement from the appearance it publishes,
        // not from the route's resources, so the route publishes it there.
        new(
            "workspace-tabs-side",
            ShowWorkspaceWithSideTabs),
        // The component gallery at every accessibility-relevant appearance
        // variant. These routes use the product appearance mapper rather than
        // maintaining a harness-only palette or font scale.
        new(
            "design-system-high-contrast",
            vm => vm.ShowWorkspace(),
            Dialog: static _ => new DesignSystemGalleryWindow(),
            HighContrast: true),
        new(
            "design-system-scale-200",
            vm => vm.ShowWorkspace(),
            Theme: AppearanceScale(2),
            Dialog: static _ => new DesignSystemGalleryWindow()),
        new(
            "design-system-scale-250",
            vm => vm.ShowWorkspace(),
            Theme: AppearanceScale(2.5),
            Dialog: static _ => new DesignSystemGalleryWindow()),
        // Language & region is the page's last group, below every other
        // capture of it, so it is brought to the top of its own frame.
        // Settings keeps its scroll position between routes, so this one runs
        // last and leaves no other capture scrolled.
        new(
            "settings-language-region",
            vm => vm.ShowSettings(SettingsPage.Appearance),
            PrepareCapture: window => ScrollSettingsToGroup(window, SettingsText.LanguageRegionHeading)),
    ];

    /// <summary>
    /// A theme that differs from the default only in corner radius and density,
    /// so a comparison between the two captures isolates those two settings.
    /// </summary>
    private static ThemePreference AppearanceExtreme(
        InterfaceDensity density) =>
        new(
            ThemePreference.Default.Id,
            ThemePreference.Default.Name,
            AppearanceMode.Dark,
            PlatformProfile.Automatic,
            AccentPreference.FollowHost,
            density: density);

    private static ThemePreference AppearanceScale(double scale) =>
        new(
            ThemePreference.Default.Id,
            ThemePreference.Default.Name,
            AppearanceMode.Dark,
            PlatformProfile.Automatic,
            AccentPreference.FollowHost,
            textScaleOverride: scale);

    /// <summary>
    /// What a route changed outside the view model's own reset — the main
    /// window's content, attention marks — is put back before the next
    /// route, or every later route captures the leftover instead of its own
    /// surface.
    /// </summary>
    private static readonly List<Action> s_undoAfterRoute = [];

    /// <summary>The fixture catalog the window was built over.</summary>
    private static QaDefinitionCatalog s_catalog = null!;

    private static void ShowWorkspaceWithSideTabs(MainWindowViewModel viewModel)
    {
        viewModel.ShowWorkspace();
        if (viewModel.RuntimeWorkspace is { Tabs: [var first, ..] } workspace)
        {
            ActivateTab(workspace, first);
        }

        ApplyTabPlacement(viewModel, TabStripPlacement.Left);
    }

    private static void ApplyTabPlacement(MainWindowViewModel viewModel, TabStripPlacement placement)
    {
        // Published to the window's appearance only, never saved: a saved
        // theme would be re-applied over every later route's own appearance.
        var appearance = viewModel.AppearanceSettings;
        var current = appearance.ActiveTheme;
        var theme = new ThemePreference(
            current.Id,
            current.Name,
            current.Appearance,
            current.PlatformProfile,
            current.Accent,
            current.TextScaleOverride,
            current.Density,
            current.ShowTabBar,
            current.ShowWorkspacesPanel,
            placement,
            current.WorkspacePanelPlacement,
            current.IsTranslucent,
            current.BackdropOpacityPercent,
            current.HasGlassPanels,
            current.OverridesBackdropOpacity,
            current.HasTranslucentTerminal);
        var snapshot = s_catalog.Snapshot;
        appearance.ApplyCatalog(snapshot with
        {
            Themes =
            [
                .. snapshot.Themes.Where(item => item.Value.Id != theme.Id),
                new StoredDefinition<ThemePreference>(theme, 1, QaData.Now, QaData.Now),
            ],
        });
        s_undoAfterRoute.Add(() => appearance.ApplyCatalog(s_catalog.Snapshot));
    }

    private static void UndoRouteSideEffects()
    {
        for (var index = s_undoAfterRoute.Count - 1; index >= 0; index--)
        {
            s_undoAfterRoute[index]();
        }

        s_undoAfterRoute.Clear();
        Dispatcher.UIThread.RunJobs();
    }

    private static void PrepareBrowserHeader(Window window, double width, bool open)
    {
        var content = window.Content;
        s_undoAfterRoute.Add(() =>
        {
            window.Content = content;
            window.UpdateLayout();
        });
        // Exercise the real controls without starting a renderer or visiting a site.
        var browser = new Asura.App.Views.RuntimePanels.BrowserRuntimePanelView
        {
            DataContext = null,
            Width = width,
            Height = 300,
        };
        browser.FindControl<BrowserPresentationHost>("RuntimeBrowser")!.AddressText = "https://example.test/current-page";
        window.Content = browser;
        window.UpdateLayout();
        if (open)
        {
            browser.GetVisualDescendants().OfType<Button>().Single(button => string.Equals(button.Name, "PART_Overflow", StringComparison.Ordinal))
                .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        }
    }

    /// <summary>
    /// The transfer manager is a card the button shows in the workspace, not
    /// a flyout the route sweep closes, so the route that opened it closes it.
    /// </summary>
    private static void CloseTransferManagerAfterRoute(MainWindow window)
    {
        var manager = window.GetVisualDescendants()
            .OfType<Control>()
            .FirstOrDefault(control => string.Equals(control.Name, "FileTransferManager", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("The transfer manager is not in the workspace.");
        if (!manager.IsVisible)
        {
            throw new InvalidOperationException("The transfer manager did not open.");
        }

        s_undoAfterRoute.Add(() => manager.IsVisible = false);
    }

    /// <summary>Takes the pointer off the window, so no capture shows a hover fill nothing asked for.</summary>
    private static void ParkPointer(MainWindow window)
    {
        window.MouseMove(new Point(-1, -1));
        Dispatcher.UIThread.RunJobs();
    }

    private static void OpenCredentials(MainWindow window)
    {
        ParkPointer(window);
        window.GetVisualDescendants().OfType<Button>().Single(button =>
            string.Equals(button.Name, "WorkspaceCredentialsButton", StringComparison.Ordinal))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        if (!drawer.IsVisible)
        {
            throw new InvalidOperationException("The credentials drawer did not open.");
        }

        s_undoAfterRoute.Add(() => drawer.Dismiss(restoreFocus: false));
    }

    private static void OpenCredentialEditor(MainWindow window)
    {
        OpenCredentials(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<Button>("Add")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        if (!drawer.FindControl<StackPanel>("Editor")!.IsVisible)
        {
            throw new InvalidOperationException("The credential editor did not open.");
        }
    }

    private static CredentialDrawer OpenCredentialManager(MainWindow window)
    {
        OpenCredentials(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<Button>("Manage")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        return drawer;
    }

    private static void OpenSingleCredential(MainWindow window)
    {
        var drawer = OpenCredentialManager(window);
        var store = drawer.FindControl<ListBox>("StoreList")!.Items.OfType<CredentialStoreRow>().Single();
        var row = drawer.FindControl<ListBox>("Entries")!.Items.OfType<CredentialRow>().Single();
        if (store.Store is not { IsImplicit: true, Owner: null, Provider: null }
            || row.Entry is not { Owner: null, Registration: { Label: "test", Username: "", Destination.Authority: QaCredentialLibrary.SingleOrigin } }
            || !drawer.FindControl<Button>("PreviewUse")!.IsEffectivelyVisible
            || !drawer.FindControl<Button>("AddUsername")!.IsEffectivelyVisible
            || !string.Equals(drawer.FindControl<TextBlock>("ReviewLabel")!.Text, "test", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The global login without a username was not selected for the browser.");
        }
    }

    private static void OpenSourcePicker(MainWindow window, string state)
    {
        OpenCredentials(window);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        var sources = drawer.GetVisualDescendants().OfType<CredentialPickerSource>().ToArray();
        if (sources.Length != (state is "group" ? 2 : 1) || !sources[0].IsEffectivelyVisible
            || drawer.FindControl<StackPanel>("Empty")!.IsEffectivelyVisible
            || drawer.FindControl<Button>("UnlockTogether")!.IsEffectivelyVisible != (state is "group"))
        {
            throw new InvalidOperationException("The picker did not show the connected sources.");
        }
        if (state is "inline" or "matched")
        {
            var card = sources[0];
            card.FindControl<Button>("Toggle")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            window.UpdateLayout();
            if (!card.Secret.IsEffectivelyVisible)
            {
                throw new InvalidOperationException("Expected inline password prompt.");
            }
            if (state is "matched")
            {
                card.Secret.Text = "synthetic";
                card.FindControl<Button>("Submit")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                if (drawer.FindControl<ListBox>("Entries")!.ItemCount != 1 || card.Secret.IsEffectivelyVisible)
                {
                    throw new InvalidOperationException("Expected one unlinked site suggestion.");
                }
            }
            else
            {
                card.Options.FindControl<ComboBox>("Method")!.SelectedIndex = 2;
                window.UpdateLayout();
                if (!string.Equals(card.Options.FindControl<TextBlock>("Hint")!.Text, WorkspacesText.CredentialTouchHint,
                    StringComparison.Ordinal))
                {
                    throw new InvalidOperationException("Expected persistent Touch ID enrollment.");
                }
            }
        }
    }

    private static void OpenCredentialPicker(MainWindow window)
    {
        OpenCredentials(window);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        var entries = drawer.FindControl<ListBox>("Entries")!;
        if (!entries.IsEffectivelyVisible || entries.ItemCount != 3
            || entries.Items.OfType<CredentialRow>().Count(row => row.Entry.Owner.HasValue) != 2
            || !string.Equals(drawer.FindControl<TextBlock>("Target")!.Text, QaCredentialLibrary.DispatchOrigin, StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The browser picker did not filter both scopes to the active site.");
        }
    }

    private static void OpenCredentialReview(MainWindow window)
    {
        OpenCredentialPicker(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        var row = drawer.FindControl<ListBox>("Entries")!.GetVisualDescendants().OfType<ListBoxItem>()
            .Single(item => item.DataContext is CredentialRow { Entry.Owner: null });
        // Large text can put the row below the fold.
        row.BringIntoView();
        window.UpdateLayout();
        var point = CenterInWindow(row, window);
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        ParkPointer(window);
        window.UpdateLayout();
        var use = drawer.FindControl<Button>("Use")!;
        if (!use.IsEffectivelyVisible || !string.Equals(use.Content as string, WorkspacesText.CredentialFillCode, StringComparison.Ordinal)
            || !string.Equals(drawer.FindControl<TextBlock>("SummaryLabel")!.Text, "Dispatch", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The code-only browser form did not offer a code review.");
        }
    }

    private static void OpenCredentialConnections(MainWindow window)
    {
        var drawer = OpenCredentialManager(window);
        Click(window, drawer, "Connections");
        if (drawer.FindControl<Button>("CancelLink") is not { IsEffectivelyVisible: true })
        {
            throw new InvalidOperationException("Connections did not open with a way back.");
        }
    }

    /// <summary>A narrow window has no sidebar, so an open login's menu carries what the sidebar would.</summary>
    private static void OpenCredentialMenu(MainWindow window)
    {
        var drawer = OpenCredentialManager(window);
        var entries = drawer.FindControl<ListBox>("Entries")!;
        entries.ContainerFromIndex(0)!.Focus();
        window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        RequireVisible(drawer, "Review");
        RequireVisible(drawer, "CompactMore");
        var more = drawer.FindControl<Button>("CompactMore")!;
        more.Flyout!.ShowAt(more);
        Dispatcher.UIThread.RunJobs();
        if (((MenuFlyout)more.Flyout).Items.OfType<MenuItem>().Count() != 3)
        {
            throw new InvalidOperationException("The menu of an open login lacks the star, Connections or Lock All.");
        }

        s_undoAfterRoute.Add(more.Flyout.Hide);
    }

    private static void ShowCredentialFilled(MainWindow window)
    {
        ParkPointer(window);
        var panel = (window.DataContext as MainWindowViewModel)?.ActivePanel as BrowserRuntimePanelViewModel
            ?? throw new InvalidOperationException("The active panel isn't a browser.");
        panel.CredentialNotice = WorkspacesText.CredentialLoginFilled;
        s_undoAfterRoute.Add(() => panel.CredentialNotice = string.Empty);
        window.UpdateLayout();
    }

    private static void OpenCredentialLibrary(MainWindow window)
    {
        var drawer = OpenCredentialManager(window);
        var stores = drawer.FindControl<ListBox>("StoreList")!;
        var entries = drawer.FindControl<ListBox>("Entries")!;
        if (!stores.IsEffectivelyVisible || stores.ItemCount != 4 || entries.ItemCount != 9)
        {
            throw new InvalidOperationException("The credential library did not load both scopes.");
        }

        entries.SelectedIndex = -1;
        stores.SelectedItem = stores.Items.OfType<CredentialStoreRow>().Single(row => row.Store?.Provider == CredentialFieldProvider.KeePassXc);
        // Let the store selection finish clearing the search before selecting a result.
        Dispatcher.UIThread.RunJobs();
        entries.SelectedIndex = 0;
        window.UpdateLayout();
        if (entries.ItemCount != 4 || !drawer.FindControl<StackPanel>("Review")!.IsEffectivelyVisible
            || !string.Equals(drawer.FindControl<TextBlock>("ReviewLabel")!.Text, "Orders reader", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The filtered credential library did not show the selected login.");
        }
    }

    private static void OpenCredentialStore(MainWindow window)
    {
        OpenCredentialLibrary(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<Button>("SidebarAddStore")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        drawer.FindControl<ComboBox>("Provider")!.SelectedIndex = 1;
        drawer.FindControl<TextBox>("StoreName")!.Text = "Staging";
        window.UpdateLayout();
        if (!drawer.FindControl<StackPanel>("StoreEditor")!.IsEffectivelyVisible
            || !drawer.FindControl<TextBox>("SourceInput")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("The KeePassXC store setup did not open.");
        }
    }

    private static void Click(MainWindow window, CredentialDrawer drawer, string button)
    {
        drawer.FindControl<Button>(button)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
    }

    private static void RequireVisible(CredentialDrawer drawer, string control)
    {
        if (!drawer.FindControl<Control>(control)!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException($"The credentials drawer did not show {control}.");
        }
    }

    private static void OpenManagerChooser(MainWindow window)
    {
        OpenCredentials(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        RequireVisible(drawer, "AddStore");
        Click(window, drawer, "AddStore");
        if (drawer.FindControl<ItemsControl>("Managers") is not { IsEffectivelyVisible: true, ItemCount: 5 }
            || drawer.FindControl<StackPanel>("EnrollmentFields")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("Connecting a password manager did not start with the list of them.");
        }
    }

    private static void OpenManagerDetails(MainWindow window)
    {
        var drawer = OpenCredentialManager(window);
        drawer.FindControl<ComboBox>("Filter")!.SelectedIndex = -1;
        var row = drawer.FindControl<ListBox>("StoreList")!.Items.OfType<CredentialStoreRow>()
            .Single(item => item.Store?.Provider == CredentialFieldProvider.OnePassword);
        drawer.FindControl<ListBox>("StoreList")!.SelectedItem = row;
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var more = new[] { "ViewerMore", "CompactMore" }.Select(name => drawer.FindControl<Button>(name)!).Single(button => button.IsEffectivelyVisible);
        more.Flyout!.ShowAt(more);
        Dispatcher.UIThread.RunJobs();
        var items = ((MenuFlyout)more.Flyout).Items.OfType<MenuItem>().ToArray();
        // A password manager with logins in Asura says why it can't be removed.
        if (items is not [{ } details, ..] || ToolTip.GetTip(items.Single(item => !item.IsEnabled)) is null)
        {
            throw new InvalidOperationException("The password manager menu did not explain what it can't do yet.");
        }

        details.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        more.Flyout.Hide();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        RequireVisible(drawer, "RemoveReason");
    }

    private static void ConfirmCredentialDelete(MainWindow window)
    {
        OpenCredentialLibrary(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        Click(window, drawer, "Remove");
        RequireVisible(drawer, "ConfirmAction");
    }

    private static void DiscardCredentialForm(MainWindow window)
    {
        OpenCredentialEditor(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<TextBox>("LabelInput")!.Text = "Dispatch operations";
        Click(window, drawer, "Back");
        RequireVisible(drawer, "ConfirmAction");
    }

    private static void RefuseCredentialForm(MainWindow window)
    {
        OpenCredentialEditor(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<TextBox>("LabelInput")!.Text = "Dispatch operations";
        drawer.FindControl<TextBox>("Address")!.Text = "dispatch.demo.test";
        Click(window, drawer, "Save");
        if (!drawer.FindControl<LabeledField>("AddressRow")!.HasError)
        {
            throw new InvalidOperationException("The credential editor accepted an address without HTTPS.");
        }
    }

    private static void WarnBeforeCredentialsClose(MainWindow window)
    {
        OpenCredentialPicker(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.Time = new LaterTime(TimeSpan.FromSeconds(155));
        s_undoAfterRoute.Add(() => drawer.Time = TimeProvider.System);
        drawer.CheckIdle();
        window.UpdateLayout();
        RequireVisible(drawer, "IdleStay");
    }

    private static void OpenBlockedCredentials(MainWindow window)
    {
        var panel = (window.DataContext as MainWindowViewModel)!.ActivePanel!;
        panel.SetAgentActivity("Working");
        s_undoAfterRoute.Add(() => panel.SetAgentActivity(string.Empty));
        OpenCredentials(window);
        window.UpdateLayout();
        RequireVisible(window.GetVisualDescendants().OfType<CredentialDrawer>().Single(), "Blocked");
    }

    private sealed class LaterTime(TimeSpan offset) : TimeProvider
    {
        public override long GetTimestamp() => System.GetTimestamp() + (long)(offset.TotalSeconds * TimestampFrequency);
    }

    private static void OpenBitwardenSetup(MainWindow window)
    {
        OpenCredentials(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        var add = drawer.FindControl<Button>("AddStore")!;
        if (!add.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("The empty browser picker did not offer store setup.");
        }

        add.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        drawer.FindControl<ComboBox>("Provider")!.SelectedIndex = 3;
        drawer.FindControl<TextBox>("StoreName")!.Text = "Dispatch team";
        drawer.FindControl<TextBox>("LoginEmail")!.Text = "sam@demo.test";
        window.UpdateLayout();
        // Check the label the person sees. A reused combo box can still
        // present the previous workspace with the correct index selected.
        if (!drawer.FindControl<ComboBox>("StoreScope")!.GetVisualDescendants().OfType<TextBlock>()
            .Any(label => label.IsEffectivelyVisible && string.Equals(label.Text, "Finance", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException("The store setup did not show the active Finance workspace.");
        }

        if (!drawer.FindControl<ComboBox>("Server")!.IsEffectivelyVisible
            || !drawer.FindControl<TextBox>("LoginEmail")!.IsEffectivelyVisible
            || drawer.FindControl<TextBox>("Master") is not { IsEffectivelyVisible: true, PasswordChar: not '\0' })
        {
            throw new InvalidOperationException("Bitwarden setup did not offer the account and protected password fields.");
        }
    }

    private static void OpenBitwardenCode(MainWindow window)
    {
        OpenBitwardenSetup(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<TextBox>("Master")!.Text = "synthetic";
        drawer.FindControl<Button>("SaveStore")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        if (!drawer.FindControl<TextBox>("Verification")!.IsEffectivelyVisible
            || drawer.FindControl<StackPanel>("EnrollmentFields")!.IsEffectivelyVisible
            || drawer.FindControl<TextBlock>("Status")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("Expected a dedicated verification step.");
        }
    }

    private static void OpenLockedBitwarden(MainWindow window)
    {
        var drawer = OpenCredentialManager(window);
        if (!drawer.FindControl<TextBox>("VaultPassword")!.IsEffectivelyVisible
            || drawer.FindControl<StackPanel>("Empty")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("A connected store must prompt for unlock.");
        }
    }

    private static void OpenQuickSetup(MainWindow window)
    {
        OpenLockedBitwarden(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        var quick = drawer.FindControl<BitwardenUnlockOptions>("VaultQuick")!;
        quick.FindControl<ComboBox>("Method")!.SelectedIndex = 1;
        window.UpdateLayout();
        if (!quick.FindControl<TextBox>("Repeat")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("Expected PIN confirmation.");
        }
    }

    private static void OpenQuickBitwarden(MainWindow window, string control)
    {
        var drawer = OpenCredentialManager(window);
        var quick = drawer.FindControl<BitwardenUnlockOptions>("VaultQuick")!;
        if (!(quick.FindControl<Control>(control) ?? drawer.FindControl<Control>(control))!.IsEffectivelyVisible
            || drawer.FindControl<TextBox>("VaultPassword")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("Expected quick unlock.");
        }
    }

    private static void OpenBitwardenVault(MainWindow window)
    {
        OpenLockedBitwarden(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        drawer.FindControl<TextBox>("VaultPassword")!.Text = "synthetic";
        drawer.FindControl<Button>("BrowseVault")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        if (drawer.FindControl<ListBox>("Entries") is not { ItemCount: 4, IsEffectivelyVisible: true }
            || !drawer.FindControl<Button>("LinkVaultLogin")!.IsEffectivelyVisible
            || drawer.FindControl<Button>("Remove")!.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("Expected a browsable vault with an unlinked login preview.");
        }
    }

    private static void FindBitwardenLogins(MainWindow window)
    {
        OpenCredentialPicker(window);
        var drawer = window.GetVisualDescendants().OfType<CredentialDrawer>().Single();
        var find = drawer.FindControl<Button>("FindRemote")!;
        if (!find.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("The browser picker did not offer to find more logins.");
        }

        find.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        var stores = drawer.FindControl<ComboBox>("DirectoryStore")!;
        stores.SelectedItem = stores.Items.OfType<CredentialStoreRow>().Single(row => row.Store?.Provider == CredentialFieldProvider.Bitwarden);
        var password = drawer.FindControl<TextBox>("DirectoryPassword")!;
        var query = drawer.FindControl<TextBox>("DirectoryQuery")!;
        if (!password.IsEffectivelyVisible || password.PasswordChar == '\0' || !query.IsEffectivelyVisible)
        {
            throw new InvalidOperationException("The Bitwarden directory did not offer a protected unlock and search.");
        }

        password.Text = "synthetic";
        query.Text = "Dispatch";
        drawer.FindControl<Button>("FindItems")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        if (!string.IsNullOrEmpty(password.Text)
            || drawer.FindControl<ListBox>("Matches") is not { IsEffectivelyVisible: true, ItemCount: 2 })
        {
            throw new InvalidOperationException("The directory did not clear the unlock field and show both matching logins.");
        }
    }

    private static void OpenAddPanelMenu(MainWindow window)
    {
        _ = window.ShowAddPanelMenuAsync();
        Dispatcher.UIThread.RunJobs();
        if (window.AddPanelMenu is not { IsOpen: true } menu)
        {
            throw new InvalidOperationException("The Add Panel menu did not open.");
        }

        s_undoAfterRoute.Add(menu.Hide);
    }

    private static void ShowSampleDragGhost(MainWindow window)
    {
        var payloadType = typeof(MainWindow).Assembly.GetType(
            "Asura.App.Views.Components.DragGhostPayload",
            throwOnError: true)!;
        var constructor = AssertSingle(payloadType.GetConstructors());
        var parameters = constructor.GetParameters();
        var symbolType = parameters[0].ParameterType;
        object?[] arguments =
        [
            Enum.Parse(symbolType, "Document"),
            "Archive.zip",
            "Copy from dev.terion.pro",
        ];

        // Reflection does not supply optional arguments, so trailing optional
        // parameters (such as the system file icon) take their declared defaults.
        var payload = constructor.Invoke(
            [.. arguments, .. parameters.Skip(arguments.Length).Select(parameter => parameter.DefaultValue)]);
        var show = typeof(MainWindow).GetMethod(
            "ShowDragGhost",
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(
                "The main window no longer exposes its internal drag-ghost presentation seam.");
        _ = show.Invoke(window, [payload, new Point(760, 420)]);
    }

    private static void ShowReasoningStart(MainWindow window)
    {
        var transcript = window.GetVisualDescendants()
            .OfType<ScrollViewer>()
            .SingleOrDefault(candidate => string.Equals(candidate.Name, "AgentChatTranscript", StringComparison.Ordinal))
            ?? throw new InvalidOperationException(
                "The reasoning capture requires the agent transcript.");
        transcript.Offset = new Vector(0, 0);
    }

    /// <summary>
    /// The dialog the tab list opens, built from the same options the editor
    /// hands it.
    /// </summary>
    private static void ScrollSettingsToMcp(MainWindow window)
    {
        Window root = (Window?)SettingsWindow.Current ?? window;
        var section = root.GetVisualDescendants()
            .OfType<Control>()
            .First(control => string.Equals(control.Name, "McpSettingsSection", StringComparison.Ordinal));
        var scroll = section.GetVisualAncestors().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, section.TranslatePoint(new Point(0, 0), scroll)!.Value.Y + scroll.Offset.Y);
    }

    /// <summary>
    /// Brings the Isolation group to the top of the editor for the site's
    /// frame, which is the Settings window's own height: the group this
    /// route exists to show sits below it otherwise. The QA capture is tall
    /// enough to hold the whole tab and is left as it is.
    /// </summary>
    private static void ScrollWorkspaceEditorToIsolation(MainWindow window)
    {
        if (!Program.IsWebsiteExport)
        {
            return;
        }

        var isolation = WorkspaceEditorWindowOf(window).GetVisualDescendants()
            .OfType<SettingsGroup>()
            .First(group => string.Equals(group.Heading, "Isolation", StringComparison.Ordinal));
        var scroll = isolation.GetVisualAncestors().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, isolation.TranslatePoint(new Point(0, 0), scroll)!.Value.Y + scroll.Offset.Y);
    }

    /// <summary>Brings the Settings group headed <paramref name="heading"/> to the top of its page.</summary>
    private static void ScrollSettingsToGroup(MainWindow window, string heading)
    {
        Window settings = SettingsWindow.Current is { } current ? current : window;
        var group = settings.GetVisualDescendants()
            .OfType<SettingsGroup>()
            .First(candidate => string.Equals(candidate.Heading, heading, StringComparison.Ordinal));
        var scroll = group.GetVisualAncestors().OfType<ScrollViewer>().First();
        scroll.Offset = new Vector(0, group.TranslatePoint(new Point(0, 0), scroll)!.Value.Y + scroll.Offset.Y);
    }

    /// <summary>The Settings window showing the workspace editor, where its controls are.</summary>
    private static Window WorkspaceEditorWindowOf(MainWindow window) =>
        window.IsWorkspaceEditorShown && SettingsWindow.Current is { } settings
            ? settings
            : throw new InvalidOperationException("The route wanted the workspace editor, which is not shown in Settings.");

    private static Window OpenNetworkConnectionEditor(MainWindowViewModel viewModel)
    {
        var settings = viewModel.NetworkSettings;
        var proxy = settings.Profiles.Single(profile =>
            string.Equals(profile.Name, "Corp proxy", StringComparison.Ordinal));
        // The draft is created before the vault is consulted, so the dialog
        // has an editor to show as soon as this returns.
        _ = settings.BeginEditProfileAsync(proxy, CancellationToken.None).AsTask();
        return new NetworkConnectionEditorDialog(settings);
    }

    /// <summary>
    /// Shows <paramref name="dialog"/> as the product does, over
    /// <paramref name="owner"/>, and leaves it up for the capture.
    /// </summary>
    /// <summary>
    /// Shows a sheet for the route that asked for it, and closes it before
    /// the next route. Left open, a sheet on the main window covers every
    /// workspace capture after it, and an editor sheet in Settings keeps
    /// every later Settings page behind its own header.
    /// </summary>
    private static void OpenSheet(DialogWindow dialog, Window owner)
    {
        _ = dialog.ShowDialog(owner);
        s_undoAfterRoute.Add(dialog.Close);
    }

    private static Window OpenAddTabDialog(MainWindowViewModel viewModel)
    {
        var editor = viewModel.WorkspaceEditor
            ?? throw new InvalidOperationException(
                "The route wanted the workspace editor's add-tab dialog with no editor open.");
        return new AddWorkspaceTabDialog(
            editor.ConnectionOptions,
            editor.ScreenOptions,
            editor.LayoutOptions);
    }

    /// <summary>
    /// Drags the last tab row to the top with real pointer events, so the
    /// capture shows the result of the reorder rather than a list that merely
    /// draws a handle.
    /// </summary>
    private static void DragLastTabToTop(MainWindow mainWindow)
    {
        var window = WorkspaceEditorWindowOf(mainWindow);
        // The tab list virtualizes its rows, so a row below the fold has no
        // handle yet. Scrolling the list into view realizes them all; it is
        // below the fold whenever the editor is narrower or shorter than the
        // route's 1200-pixel review frame, as it is in website artwork.
        var entries = window.GetVisualDescendants()
            .OfType<ListBox>()
            .FirstOrDefault(list => string.Equals(list.Name, "EntryList", StringComparison.Ordinal))
            ?? throw new InvalidOperationException("The workspace editor has no tab list.");
        entries.BringIntoView();
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        var handles = window.GetVisualDescendants()
            .OfType<Control>()
            .Where(control => string.Equals(
                AutomationProperties.GetName(control),
                WorkspacesText.EditorReorderTabAccessibleName,
                StringComparison.Ordinal))
            .ToArray();
        if (handles.Length < 2)
        {
            throw new InvalidOperationException(
                $"The workspace editor offered {handles.Length} drag handles; the reorder "
                + "capture needs at least two rows to move between.");
        }

        var from = CenterInWindow(handles[^1], window);
        var to = CenterInWindow(handles[0], window);
        window.MouseDown(from, MouseButton.Left);
        // Two moves: the first crosses the intervening rows, the second lands on
        // the target. A single jump would still work, but a drag that only ever
        // arrives is not the gesture a hand makes.
        window.MouseMove(new Point(from.X, (from.Y + to.Y) / 2));
        Dispatcher.UIThread.RunJobs();
        window.MouseMove(to);
        Dispatcher.UIThread.RunJobs();
        window.MouseUp(to, MouseButton.Left);
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>
    /// Asks for another workspace's settings while one is being edited, the
    /// way Workspace Settings… on that workspace does. The editor may move
    /// only once the edit in progress is saved, so the route fails when the
    /// editor did not move or the rename it left behind is gone.
    /// </summary>
    private static void SwitchTheEditorToData(MainWindow window)
    {
        var viewModel = (MainWindowViewModel)window.DataContext!;
        var data = new WorkspaceId("data");
        _ = window.EditWorkspaceAsync(data);
        Dispatcher.UIThread.RunJobs();
        if (!window.IsWorkspaceEditorShown || viewModel.WorkspaceEditor?.Id != data)
        {
            throw new InvalidOperationException(
                "The workspace editor did not move to the Data workspace.");
        }

        if (!viewModel.Workspaces.Any(workspace =>
                string.Equals(workspace.Name, "Operations (renamed)", StringComparison.Ordinal)))
        {
            throw new InvalidOperationException(
                "Moving the editor to another workspace lost the edit that was in progress.");
        }
    }

    private static Point CenterInWindow(Control control, Window window) =>
        control.TranslatePoint(
            new Point(control.Bounds.Width / 2, control.Bounds.Height / 2),
            window)
        ?? throw new InvalidOperationException(
            "A control in the workspace editor is not positioned relative to the window.");

    private static T NamedControl<T>(MainWindow window, string automationName)
        where T : Control =>
        window.GetVisualDescendants()
            .OfType<T>()
            .FirstOrDefault(candidate => string.Equals(
                AutomationProperties.GetName(candidate),
                automationName,
                StringComparison.Ordinal))
        ?? throw new InvalidOperationException(
            $"The route wanted '{automationName}', which is not in the tree.");

    /// <summary>
    /// Marks a tab other than the one in front, which is the case the marks
    /// exist for — a notification you can see the result of is not one you
    /// needed telling about.
    /// </summary>
    private static void MarkBackgroundTabForAttention(MainWindowViewModel viewModel)
    {
        var workspace = viewModel.RuntimeWorkspace
            ?? throw new InvalidOperationException(
                "The attention route needs a runtime workspace.");
        // Two marks, both real: the panel on screen was marked while the window
        // was in the background (a case the notification centre has a test
        // for), and a tab behind it is holding one of its own. One capture then
        // shows the panel header, the tab strip, and the rail together.
        var visiblePanel = workspace.Tabs
            .SelectMany(candidate => candidate.Panels)
            .FirstOrDefault()
            ?? throw new InvalidOperationException(
                "The attention route needs a panel to mark.");
        var panelAttention = visiblePanel.HasAttention;
        var tabAttention = workspace.Tabs.Select(tab => (tab, tab.HasAttention)).ToArray();
        var workspaceAttention = workspace.HasAttention;
        var railState = viewModel.Workspaces
            .Select(item => (item, item.HasAttention, item.IsOpen, item.IsInFront))
            .ToArray();
        s_undoAfterRoute.Add(() =>
        {
            visiblePanel.HasAttention = panelAttention;
            foreach (var (tab, attention) in tabAttention)
            {
                tab.HasAttention = attention;
            }

            workspace.HasAttention = workspaceAttention;
            foreach (var (item, attention, isOpen, isInFront) in railState)
            {
                item.HasAttention = attention;
                item.IsOpen = isOpen;
                item.IsInFront = isInFront;
            }
        });
        visiblePanel.HasAttention = true;
        foreach (var candidate in workspace.Tabs)
        {
            candidate.HasAttention = candidate.Panels.Contains(visiblePanel)
                || !candidate.IsActive;
        }

        workspace.HasAttention = true;
        foreach (var item in viewModel.Workspaces)
        {
            item.HasAttention = true;
            item.IsOpen = true;
            item.IsInFront = item.Id == QaRuntimeWorkspaceDefinition.Id;
        }
    }

    /// <summary>
    /// The approval card's Details disclosure. Technical Details is a second
    /// disclosure inside it, so the card holds more than one once Details has
    /// been opened.
    /// </summary>
    private static Expander ApprovalDetails(AgentApprovalCardView approval) =>
        approval.GetVisualDescendants()
            .OfType<Expander>()
            .Single(expander => Equals(expander.Header, CommonText.Details));

    /// <summary>
    /// Opens the close action on the first rail tile that offers one.
    /// </summary>
    private static void ShowRailTileCloseAction(MainWindow window)
    {
        var tile = window.GetVisualDescendants()
            .OfType<Asura.App.Controls.WorkspaceRailTile>()
            .FirstOrDefault(candidate => candidate.CanClose)
            ?? throw new InvalidOperationException(
                "No rail tile offers a close action, so there is nothing to capture.");
        ForcePointerOver(tile);
        // And the close itself, because a pointer resting on it is where the
        // tile has to still look like one block rather than two.
        window.ApplyTemplate();
        tile.ApplyTemplate();
        if (tile.GetVisualDescendants().OfType<Button>()
                .FirstOrDefault(button => string.Equals(button.Name, "PART_Close", StringComparison.Ordinal)) is { } close)
        {
            ForcePointerOver(close);
        }
    }

    private static async Task ResetWebsiteRouteStateAsync(
        MainWindowViewModel viewModel,
        MainWindow window)
    {
        window.HideDragGhost();
        viewModel.IsAgentPanelVisible = false;
        if (viewModel.IsAgentPanelDocked)
        {
            await viewModel.ToggleAgentPanelPinAsync(CancellationToken.None);
            viewModel.IsAgentPanelVisible = false;
        }

        if (window.GetVisualDescendants()
                .OfType<Control>()
                .FirstOrDefault(control => string.Equals(
                    control.Name,
                    "FileTransferManager",
                    StringComparison.Ordinal)) is { } transferManager)
        {
            transferManager.IsVisible = false;
        }

        foreach (var element in window.GetVisualDescendants().OfType<StyledElement>())
        {
            var pseudoClasses = typeof(StyledElement).GetProperty(
                    "PseudoClasses",
                    BindingFlags.Instance | BindingFlags.NonPublic)
                ?.GetValue(element) as IPseudoClasses;
            pseudoClasses?.Remove(":pointerover");
        }

        if (viewModel.RuntimeWorkspace is { } workspace)
        {
            foreach (var sampleTab in workspace.Tabs
                         .Where(tab => tab.Id.Value is
                             "qa-tab-browser" or "qa-tab-terminals" or "qa-tab-database" or "qa-tab-docker" or "qa-tab-file-viewer"
                             or "qa-tab-git" or "qa-tab-process-monitor" or "qa-tab-statistics"
                             || tab.Id.Value.StartsWith("qa-tab-redis-", StringComparison.Ordinal))
                         .ToArray())
            {
                sampleTab.DisposePanels();
                workspace.Tabs.Remove(sampleTab);
            }

            if (workspace.Tabs.FirstOrDefault() is { } activeTab)
            {
                foreach (var tab in workspace.Tabs)
                {
                    tab.IsActive = ReferenceEquals(tab, activeTab);
                    tab.HasAttention = false;
                    foreach (var panel in tab.Panels)
                    {
                        panel.HasAttention = false;
                    }
                }

                typeof(RuntimeWorkspaceViewModel)
                    .GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
                    .GetSetMethod(nonPublic: true)!
                    .Invoke(workspace, [activeTab]);
            }

            workspace.HasAttention = false;
        }

        foreach (var item in viewModel.Workspaces)
        {
            var isRuntimeWorkspace = item.Id == QaRuntimeWorkspaceDefinition.Id;
            item.HasAttention = false;
            item.IsOpen = isRuntimeWorkspace;
            item.IsInFront = isRuntimeWorkspace;
        }
    }

    private static void ClearWorkspaceAgentActivity(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is { } workspace)
        {
            foreach (var tab in workspace.Tabs)
            {
                foreach (var panel in tab.Panels)
                {
                    panel.SetAgentActivity(null);
                }

                tab.SetAgentActivity(null);
            }

            workspace.HasAgentActivity = false;
        }

        foreach (var workspaceItem in viewModel.Workspaces)
        {
            workspaceItem.HasAgentActivity = false;
        }
    }

    private static void PrepareCliLaunch(MainWindow window, bool advanced)
    {
        // This host has no shell. Render representative results without probing the machine.
        var controls = window.GetVisualDescendants().OfType<Control>().ToList();
        controls.OfType<ItemsControl>().Single(item => item.Name is "AgentChoices").ItemsSource =
            CliAgentChoice.Filter(CliAgentRegistry.BuiltIns,
                new HashSet<string>(StringComparer.Ordinal) { "codex", "claude", "opencode" }, string.Empty);
        controls.Single(item => item.Name is "LaunchNotice").IsVisible = false;
        controls.Single(item => item.Name is "NoAgents").IsVisible = false;
        if (advanced)
        {
            controls.OfType<Button>().Single(item => item.Name is "AdvancedButton")
                .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }

        var button = NamedControl<Button>(window, ShellText.CliNewAgent);
        s_undoAfterRoute.Add(() => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)));
    }

    private static void ShowCliList(MainWindowViewModel viewModel, TabStripPlacement placement)
    {
        ShowCliAgents(viewModel);
        viewModel.CliAgents[0].Expanded = false;
        ApplyTabPlacement(viewModel, placement);
        if (viewModel.Workspaces.FirstOrDefault(item => item.IsInFront) is { } tile)
        {
            var attention = tile.HasAttention;
            tile.HasAttention = true;
            s_undoAfterRoute.Add(() => tile.HasAttention = attention);
        }
    }

    // Two real terminal view models, both offscreen. The fixture presents
    // activity records without opening a PTY or invoking either CLI.
    private static void ShowCliAgents(MainWindowViewModel viewModel) => ShowCliAgents(viewModel, completed: false);

    private static void ShowCliAgents(MainWindowViewModel viewModel, bool completed)
    {
        viewModel.ShowWorkspace();
        var workspace = viewModel.RuntimeWorkspace
            ?? throw new InvalidOperationException("The CLI agent capture needs a workspace.");
        var build = workspace.Tabs[0].Panels[0];
        var before = build.LiveActivity;
        build.LiveActivity = new ActivitySummary(Running: 1, Progress: 64);
        var waiting = completed ? AddAgent("done", BuiltInConnections.Local.Name,
        [
            new("", TerminalActivityState.Done, TerminalActivitySource.Program,
                1, QaData.Now.AddMinutes(-1), App: "codex"),
        ]) : AddAgent("review", "Review migration",
        [
            new("", TerminalActivityState.Working, TerminalActivitySource.Program,
                1, QaData.Now.AddMinutes(-4), 75, "codex", "Review"),
            new("auth", TerminalActivityState.Blocked, TerminalActivitySource.Program,
                2, QaData.Now.AddSeconds(-42), App: "codex", Kind: "permission"),
        ]);
        var running = AddAgent("build", "Integration tests",
        [
            new("", TerminalActivityState.Working, TerminalActivitySource.Program,
                1, QaData.Now.AddMinutes(-2), 36, "claude-code"),
        ]);
        var parent = new CliParticipant(workspace.Id, SessionId.New(), waiting.Title);
        ((TerminalRuntimePanelViewModel)waiting.Panels[0]).TerminalActivity.SetParticipant(parent);
        ((TerminalRuntimePanelViewModel)running.Panels[0]).TerminalActivity.SetParticipant(
            new CliParticipant(workspace.Id, SessionId.New(), running.Title, parent));
        s_undoAfterRoute.Add(() =>
        {
            viewModel.ShowCliAgents = false;
            build.LiveActivity = before;
            workspace.Tabs.Remove(waiting);
            workspace.Tabs.Remove(running);
            waiting.DisposePanels();
            running.DisposePanels();
            viewModel.RefreshActivity();
        });

        viewModel.ShowCliAgents = true;
        viewModel.RefreshActivity();
        viewModel.RefreshCliAgents();
        viewModel.CliAgents[0].Expanded = true;

        RuntimeTabViewModel AddAgent(string id, string title, IReadOnlyList<TerminalActivityRecord> records)
        {
            var tab = new RuntimeTabViewModel(new TabInstanceId($"qa-cli-{id}"), title, "local");
            var panelId = new PanelInstanceId($"qa-cli-{id}");
            var terminal = new TerminalRuntimePanelViewModel(
                panelId, title, new UnusedConnectionRuntime(offline: true), BuiltInConnections.Local,
                new SessionOwner(HostMode.Desktop, viewModel.WindowId, workspace.Id, tab.Id, panelId),
                PanelStartupBehavior.None, null, viewModel.SessionClient, viewModel.ClientId,
                new TerminalStartupCommandDispatcher(new MemoryOnlyAuditStore(), new QaTimeProvider()),
                cliEnvironment: (_, _, _) => new Dictionary<string, string>(StringComparer.Ordinal));
            terminal.TerminalActivity.Apply(new TerminalActivitySnapshot(records.Count, records, IsInitial: true));
            tab.AddPanel(terminal);
            workspace.Tabs.Add(tab);
            return tab;
        }
    }

    private static void MarkTerminalPanelForAgentActivity(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace
            || workspace.ActiveTab is not { } tab
            || tab.Panels.FirstOrDefault(panel => panel.Kind == PanelKind.Terminal) is not { } terminal)
        {
            throw new InvalidOperationException(
                "The agent terminal capture needs an active terminal panel.");
        }

        terminal.SetAgentActivity("AI agent working in this panel");
        tab.SetAgentActivity(terminal.AgentActivity);
        workspace.HasAgentActivity = true;
        if (viewModel.Workspaces.FirstOrDefault(item => item.IsInFront) is { } workspaceItem)
        {
            workspaceItem.HasAgentActivity = true;
        }
    }

    private static void ForcePointerOver(StyledElement element)
    {
        var pseudoClasses = typeof(StyledElement).GetProperty(
                "PseudoClasses",
                BindingFlags.Instance | BindingFlags.NonPublic)
            ?.GetValue(element) as IPseudoClasses
            ?? throw new InvalidOperationException(
                "Avalonia no longer exposes the protected pseudo-class collection used by QA.");

        pseudoClasses.Add(":pointerover");
        s_undoAfterRoute.Add(() => pseudoClasses.Remove(":pointerover"));
    }

    private static T AssertSingle<T>(IReadOnlyList<T> values) =>
        values.Count == 1
            ? values[0]
            : throw new InvalidOperationException(
                $"Expected one value but found {values.Count}.");

    /// <summary>
    /// The rail's own tile in each of its resting states: idle, running in the
    /// background, in front, and asking to be noticed.
    ///
    /// The real component rather than a replica of it. A hand-built copy could
    /// only ever show what the copy does — and the states are the whole point,
    /// because the rail's job is to be readable at a glance.
    ///
    /// The opened state is deliberately not here. It overflows its own tile,
    /// and a bare window sized to the resting tiles renders it as an empty
    /// block; `workspace-rail-close` captures it inside the real rail, which is
    /// the only place its overflow means anything anyway.
    /// </summary>
    private static Window CreateRailTileProbe()
    {
        var stack = new StackPanel
        {
            Margin = new Thickness(8),
            Spacing = 8,
        };
        foreach (var (accent, symbol, running, current, attention, closable, hovered) in
                 new (string, FluentIcons.Common.Symbol, bool, bool, bool, bool, bool)[]
                 {
                     ("#C77828", FluentIcons.Common.Symbol.Window, false, false, false, false, false),
                     ("#3FB950", FluentIcons.Common.Symbol.Code, true, false, false, true, false),
                     ("#4A90D9", FluentIcons.Common.Symbol.Database, true, true, false, true, false),
                     ("#C4322B", FluentIcons.Common.Symbol.Rocket, true, false, true, true, false),
                 })
        {
            var tile = new Asura.App.Controls.WorkspaceRailTile
            {
                Accent = accent,
                Icon = symbol,
                IsRunning = running,
                IsCurrent = current,
                HasAttention = attention,
                CanClose = closable,
            };
            if (hovered)
            {
                ForcePointerOver(tile);
            }

            stack.Children.Add(tile);
        }

        return new Window
        {
            SizeToContent = SizeToContent.WidthAndHeight,
            CanResize = false,
            Content = stack,
        };
    }

    /// <summary>
    /// The unified editor with all three families available, matching the shell's
    /// launcher composition. An existing terminal connection pins the editor to
    /// the terminal family, like editing from the launcher does.
    /// </summary>
    private static UnifiedConnectionEditorViewModel CreateQaConnectionEditor(
        bool existingTerminal = false,
        SavedConnectionFamily initialFamily = SavedConnectionFamily.Terminal)
    {
        var terminal = existingTerminal
            ? new ConnectionEditorViewModel(
                new UnusedConnectionRuntime(),
                QaData.Connections[0].Value,
                QaData.Connections[0].Revision)
            : new ConnectionEditorViewModel(new UnusedConnectionRuntime());
        var connections = QaData.Connections.Select(item => item.Value).ToArray();
        return new UnifiedConnectionEditorViewModel(
            terminal,
            new FileProviderProfileEditorViewModel(
                new QaFileProviderRuntime(),
                connections,
                []),
            new DatabaseConnectionEditorViewModel(
                new QaDatabasePanelClient(),
                connections),
            lockedFamily: existingTerminal ? SavedConnectionFamily.Terminal : null,
            initialFamily: initialFamily);
    }

    /// <summary>
    /// The unified editor on the Git · SSH type: SSH endpoint fields plus the
    /// repository path that the saved connection opens into.
    /// </summary>
    private static UnifiedConnectionEditorViewModel CreateQaGitConnectionEditor()
    {
        var terminal = new ConnectionEditorViewModel(
            new UnusedConnectionRuntime(),
            gitClient: new QaGitRepositoryClient(),
            savedConnections: [.. QaData.Connections.Select(item => item.Value)]);
        var editor = new UnifiedConnectionEditorViewModel(
            terminal,
            files: null,
            database: null,
            lockedFamily: SavedConnectionFamily.Terminal);
        editor.SelectedType = editor.TypeOptions.Single(option =>
            string.Equals(option.DisplayName, "Git · SSH", StringComparison.Ordinal));
        editor.Name = "Asura repo";
        editor.Terminal.Host = "bastion.example";
        editor.Terminal.Username = "ops";
        editor.Terminal.RepositoryPath = "/srv/asura";
        return editor;
    }

    /// <summary>
    /// Modal editors and confirmations are their own windows, so they are
    /// captured directly rather than through a shell route.
    /// </summary>
    private static readonly (string Name, Func<Window> Create, ThemePreference? Theme)[] Dialogs =
    [
        ("git-workflow", () => new GitWorkflowDialog(new GitWorkflowForm("Push Branch", "Review the source and destination branches.",
            new GitWorkflowAction("Push"),
            [new("remote", "Remote", "origin"), new("source", "Source branch", "feature/parity"), new("destination", "Destination branch", "feature/parity"),
                GitWorkflowField.CheckBox("tags", "Push tags too", false)])), null),
        ("git-conflict", () => new GitConflictDialog(new Asura.Git.GitConflictContent("src/service.cs", "return original;\n", "return current;\n", "return incoming;\n", false)), null),
        ("git-rebase", () => new GitRebaseDialog("main", [new("1111111111111111111111111111111111111111", "Add workflow", Asura.Git.GitRebaseAction.Pick, "Add workflow\n\nRetain a detailed message."),
            new("2222222222222222222222222222222222222222", "Polish workflow", Asura.Git.GitRebaseAction.Fixup)]), null),
        ("git-statistics", () => new GitStatisticsDialog(new Asura.Git.GitRepositoryStatistics([new("src", 12000, 8), new("tests", 7000, 5), new("docs", 1000, 2)], "9 Alice\n4 Bob")), null),
        ("git-lfs", () => new GitLfsDialog(new GitRuntimePanelViewModel(PanelInstanceId.New(), "Git", Git, BuiltInConnections.Local, "/srv/asura")), null),
        ("git-submodule", () => new GitSubmoduleDialog(new GitRuntimePanelViewModel(PanelInstanceId.New(), "Git", Git, BuiltInConnections.Local, "/srv/asura"),
            new Asura.Git.GitSubmoduleItem("vendor/parser", "1111111111111111111111111111111111111111", "Changed")
            { ExpectedRevision = "1111111111111111111111111111111111111111", CheckedOutRevision = "2222222222222222222222222222222222222222", IsInitialized = true, IsDirty = true }), null),
        ("git-hosting", () => new GitHostingDialog(new GitHostingBrowserViewModel(Git, Asura.Core.BuiltInConnections.Local)), null),
        ("git-file-history", () => new GitFileHistoryDialog(new GitFileInvestigationViewModel(Git, new Asura.Git.GitRepositoryHandle(Asura.Core.BuiltInConnections.Local, "/srv/asura"), "src/service.cs")), null),
        // The workspaces-rail tiles at Retina density: every icon the rail can
        // draw, so glyph centering is measurable at the scale users run at.
        ("rail-tiles-2x", CreateRailTileProbe, null),
        // The lock screen as a person meets it: the veil, the PIN box, and a
        // refusal message, over a stub gate that is locked and metering.
        // A wrong PIN is tried before the capture, so the refusal it promises
        // is on screen; the window's tag is that attempt.
        ("shell-locked", () =>
        {
            var security = new Asura.App.ViewModels.ApplicationSecurityEditorViewModel(
                encryption: null,
                protection: new QaStartupProtection(locked: true),
                biometrics: new QaBiometrics())
            {
                UnlockPin = "0000",
            };
            return new Window
            {
                Width = 900,
                Height = 620,
                CanResize = false,
                ShowInTaskbar = false,
                Content = new Asura.App.Views.Components.ShellLockView { DataContext = security },
                Tag = security.TryUnlockAsync(),
            };
        }, null),
        // The statistics panel at a split-panel width, so the stat-card wrap is
        // reviewable at the size that used to clip every value.
        ("stats-narrow", () => MonitorWindow(QaMonitorPanels.Statistics(), 330, 940), null),
        // Space must reach the panel even though a ListBox treats it as a
        // selection key. The route raises a real tunneled key event through a
        // real control tree and captures what the panel did with it.
        ("preview-space-shortcut", CreateSpaceShortcutProbe, null),
        // A real PDF rendered by PDFium and drawn by the panel, with the page
        // indicator the preview shows.
        ("pdf-preview", CreatePdfProbeWindow, null),
        // Markdown rendered as native controls, so headings, emphasis, lists,
        // quotes, tables, and a highlighted fence are reviewable together.
        ("markdown-preview", () => new Window
        {
            Width = 560,
            Height = 720,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                // The inset every other preview route gives its content.
                Padding = new Thickness(12),
                Child = new Asura.App.Views.Components.MarkdownPreviewView
                {
                    Text = QaData.SampleMarkdown,
                },
            },
        }, null),
        // A TIFF decoded through the image decoder and drawn by the panel, so
        // the format the drawing stack cannot open is proven end to end.
        // A large JPEG read from disk exactly as the panel reads one: scaled
        // down while decoding, never from the bounded preview head.
        ("image-preview-photo", () =>
        {
            using var file = File.OpenRead(Program.JpegProbePath);
            var bitmap = Avalonia.Media.Imaging.Bitmap.DecodeToWidth(file, 2400);
            return new Window
            {
                Width = 420,
                Height = 320,
                CanResize = false,
                ShowInTaskbar = false,
                Content = new Border
                {
                    Classes = { "FloatingSidebar" },
                    Child = new Image
                    {
                        Margin = new Thickness(12),
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        Stretch = Stretch.Uniform,
                        StretchDirection = StretchDirection.DownOnly,
                        Source = bitmap,
                    },
                },
            };
        }, null),
        // The picture viewer as the panel shows it: fitted on open, with the
        // zoom and rotation controls to hand.
        ("image-preview-zoom", () => CreateZoomableImageProbe(_ => { }), null),
        // And after three zoom steps and a quarter turn clockwise, so the
        // transform is proven by what it draws rather than by its arithmetic.
        ("image-preview-zoomed", () => CreateZoomableImageProbe(view =>
        {
            view.RotateRight();
            view.ZoomIn();
            view.ZoomIn();
            view.ZoomIn();
        }), null),
        ("image-preview-fit", () =>
        {
            var decoder = new Asura.Previews.MagickImagePreviewDecoder();
            var decoded = decoder
                .DecodeAsync(Asura.Application.FilePreviewContent.FromLocalFile(Program.TiffProbePath), 8_000_000, CancellationToken.None)
                .AsTask()
                .GetAwaiter()
                .GetResult()
                ?? throw new InvalidOperationException("The TIFF probe did not decode.");
            using var stream = new MemoryStream(decoded.PngBytes.ToArray(), writable: false);
            // A zone narrower than the image: the picture must fit inside it
            // rather than overflow and demand scrolling.
            return new Window
            {
                Width = 220,
                Height = 260,
                CanResize = false,
                ShowInTaskbar = false,
                Content = new Border
                {
                    Classes = { "FloatingSidebar" },
                    Child = new Image
                    {
                        Margin = new Thickness(12),
                        HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                        VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
                        Stretch = Stretch.Uniform,
                        StretchDirection = StretchDirection.DownOnly,
                        Source = new Avalonia.Media.Imaging.Bitmap(stream),
                    },
                },
            };
        }, null),
        ("image-preview-tiff", () =>
        {
            var decoder = new Asura.Previews.MagickImagePreviewDecoder();
            var decoded = decoder
                .DecodeAsync(Asura.Application.FilePreviewContent.FromLocalFile(Program.TiffProbePath), 8_000_000, CancellationToken.None)
                .AsTask()
                .GetAwaiter()
                .GetResult()
                ?? throw new InvalidOperationException("The TIFF probe did not decode.");
            using var stream = new MemoryStream(decoded.PngBytes.ToArray(), writable: false);
            return new Window
            {
                Width = 420,
                Height = 320,
                CanResize = false,
                ShowInTaskbar = false,
                Content = new Border
                {
                    Classes = { "FloatingSidebar" },
                    Padding = new Thickness(12),
                    Child = new StackPanel
                    {
                        Spacing = 8,
                        Children =
                        {
                            new TextBlock
                            {
                                Text = $"{decoded.FormatName} · {decoded.Width}×{decoded.Height}",
                            },
                            // Shrunk to fit, never enlarged: the preview shows
                            // a small image at its own size, as the panel does.
                            new Image
                            {
                                Source = new Avalonia.Media.Imaging.Bitmap(stream),
                                Stretch = Stretch.Uniform,
                                StretchDirection = StretchDirection.DownOnly,
                                MaxHeight = 220,
                                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                            },
                        },
                    },
                },
            };
        }, null),
        // The database viewer opened on a real SQLite file through the shared
        // workspace component — the same one the file preview embeds.
        ("database-preview", () => CreateSqliteProbeWindow(820, 460), null),
        // And narrow, where the objects list folds into a picker beside the
        // statement editor rather than squeezing the results.
        ("database-preview-narrow", () => CreateSqliteProbeWindow(340, 460), null),
        // The real database grid context menu, opened over a real SQLite value
        // and rendered at Retina density so its item rhythm and nested-menu
        // affordances can be compared to the supplied reference without a
        // desktop screenshot permission.
        ("database-context-menu-2x", CreateDatabaseContextMenuProbe, null),
        // The same real database grid in the three states fixed by the latest
        // interaction pass: a compact cell editor, an explicit descending
        // server sort, and a context menu opened after running an edited raw
        // query whose complete base-table provenance keeps mutations safe.
        ("database-cell-editor-compact-2x", CreateDatabaseCellEditorCompactProbe, null),
        // The narrowest editor the product allows: a 720-point panel beside
        // the row inspector, where the actions stack at the editor's width.
        ("database-cell-editor-stacked-2x", CreateDatabaseCellEditorStackedProbe, null),
        // Editing a prose-sized cell grows the expanded editor beside it; the
        // probe proves the popup opens on the real edit path and holds focus.
        ("database-cell-expand-editor-2x", CreateDatabaseCellExpandProbe, null),
        // A row-inspector field mid-edit: draft box open, apply/revert where
        // the type label sits, the neighbours still read-only.
        ("database-inspector-edit-2x", CreateDatabaseInspectorEditProbe, null),
        ("database-sort-descending-2x", CreateDatabaseSortDescendingProbe, null),
        ("database-raw-query-context-menu-2x", CreateDatabaseRawQueryContextMenuProbe, null),
        ("database-copy-insert-2x", CreateDatabaseCopyInsertProbe, null),
        ("database-pagination-count-2x", CreateDatabasePaginationCountProbe, null),
        // The file preview's syntax highlighting over a C# sample, so token
        // colouring is reviewable rather than assumed from the grammar name.
        // A source file in a narrow panel: long lines wrap rather than run off
        // the side of a preview nobody can scroll sideways.
        // The panel resized after its first layout, which is what the file
        // panel does as the splitter and window settle. A fence measured once
        // keeps the height of a width it no longer has.
        ("markdown-preview-resized", () =>
        {
            var view = new Asura.App.Views.Components.MarkdownPreviewView
            {
                Text = QaData.MarkdownWithLongFence,
            };
            var host = new Border
            {
                Classes = { "FloatingSidebar" },
                Padding = new Thickness(12),
                Width = 700,
                Child = view,
            };
            var narrowed = false;
            view.LayoutUpdated += (_, _) =>
            {
                if (narrowed || view.Bounds.Width < 1)
                {
                    return;
                }

                narrowed = true;
                host.Width = 430;
            };
            return new Window
            {
                Width = 720,
                Height = 700,
                CanResize = false,
                ShowInTaskbar = false,
                Content = host,
            };
        }, null),
        // The real file panel over a real local provider: what a reader sees,
        // including the switches the claiming previewer offers.
        // A format the shell cannot show: named and given a symbol, with the
        // bytes one switch away rather than dumped unasked.
        ("file-preview-binary", () => CreateFilePanelProbe("libasura.dylib"), null),
        ("file-preview-binary-hex", () => CreateFilePanelProbe("libasura.dylib", "hex"), null),
        ("file-preview-markdown", () => CreateFilePanelProbe("notes.md"), null),
        // The same file read as its source: the two readings are the identical
        // string, which is exactly why switching between them once failed.
        ("file-preview-markdown-raw", () => CreateFilePanelProbe("notes.md", "raw"), null),
        ("file-preview-csv", () => CreateFilePanelProbe("deployments.csv"), null),
        ("file-preview-archive", () => CreateFilePanelProbe("release.zip"), null),
        ("file-preview-json", () => CreateFilePanelProbe("settings.json"), null),
        ("file-toolbar-narrow", () => CreateFilePanelProbe("notes.md", width: 560), null),
        // A right-click on a file, and one on the space below the last of them.
        // The two menus are different lists — what can be done to what is
        // picked out, and what can be done to the folder holding it — and both
        // are drawn from what the connection says it can do.
        // The two shapes the permissions dialog takes. Neither is a mock of the
        // other: a filesystem has nine bits and no named accounts, an object
        // store has named accounts and no group.
        ("file-permissions-posix", () => new FileAccessControlDialog(
            new FileAccessControlEditorViewModel(
                "deploy.sh",
                "staging-web",
                new FilePanelAccessControl(
                    QaFileLocation("deploy.sh"),
                    new FilePanelPosixMode(0b111_101_101)),
                canEdit: true)), null),
        ("file-permissions-acl", () => new FileAccessControlDialog(
            new FileAccessControlEditorViewModel(
                "2020-12-18T212401+0000_start.png",
                "artifacts-bucket",
                new FilePanelAccessControl(
                    QaFileLocation("2020-12-18T212401+0000_start.png"),
                    grants:
                    [
                        new FilePanelAccessGrant(
                            new FilePanelGrantee(FilePanelGranteeKind.Everyone),
                            FilePanelAccessRight.Read),
                        new FilePanelAccessGrant(
                            new FilePanelGrantee(
                                FilePanelGranteeKind.Owner,
                                "8a1f…c0d4",
                                "Owner"),
                            FilePanelAccessRight.FullControl),
                        new FilePanelAccessGrant(
                            new FilePanelGrantee(FilePanelGranteeKind.User, "p3179430"),
                            FilePanelAccessRight.FullControl),
                    ]),
                canEdit: true)), null),
        ("file-context-menu-entry", () => CreateFileContextMenuProbe(onEntry: true), null),
        ("file-context-menu-folder", () => CreateFileContextMenuProbe(onEntry: false), null),
        // The overflow menu, which is the whole action list. Narrow, because
        // that is where it stops being a convenience and becomes the only way
        // to reach any of it.
        ("file-actions-menu", () =>
        {
            var window = CreateFilePanelProbe("notes.md", width: 560);
            window.Opened += (_, _) =>
            {
                var button = window.GetVisualDescendants()
                    .OfType<Button>()
                    .First(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        FilesText.OpenMoreActionsName,
                        StringComparison.Ordinal));
                button.Flyout?.ShowAt(button);
            };
            return window;
        }, null),
        // A closed preview, and then the view built again over the same panel:
        // floating it, adding one beside it, any change to the arrangement.
        // The listing has to have taken the whole width back. A gap on the
        // right is the column the closing zeroed and the rebuilt view read
        // from the markup again.
        ("file-preview-closed-relayout", () =>
        {
            var window = CreateFilePanelProbe("notes.md");
            var view = (Asura.App.Views.RuntimePanels.FileRuntimePanelView)
                window.Content!;
            var panel = (FileRuntimePanelViewModel)view.DataContext!;
            panel.IsPreviewVisible = false;
            window.Content = new Asura.App.Views.RuntimePanels.FileRuntimePanelView
            {
                DataContext = panel,
            };
            return window;
        }, null),
        // Responsiveness, measured the way a person feels it: a beat posted at
        // input priority over and over, and the longest gap between two beats
        // while a preview lands. That gap is how long the panel could not have
        // answered a click.
        ("preview-responsiveness", () =>
        {
            var window = CreateFilePanelProbe("libasura.dylib");
            var panel = (FileRuntimePanelViewModel)
                ((Asura.App.Views.RuntimePanels.FileRuntimePanelView)window.Content!)
                .DataContext!;
            var measured = false;
            window.Opened += (_, _) =>
            {
                if (measured)
                {
                    return;
                }

                measured = true;
                Settle(panel.PreviewSelectedAsync());

                foreach (var (label, act) in new (string, Action)[]
                         {
                             ("show-bytes", () => panel.PreviewToggles.Single().IsOn = true),
                             ("hide-bytes", () => panel.PreviewToggles.Single().IsOn = false),
                         })
                {
                    var watch = System.Diagnostics.Stopwatch.StartNew();
                    var last = 0L;
                    var longest = 0L;
                    var beating = true;
                    void Beat()
                    {
                        var now = watch.ElapsedMilliseconds;
                        longest = Math.Max(longest, now - last);
                        last = now;
                        // Bounded: a beat that reposts itself for ever is work
                        // the pump can never drain.
                        if (beating && now < 4_000)
                        {
                            Dispatcher.UIThread.Post(Beat, DispatcherPriority.Input);
                        }
                    }

                    Dispatcher.UIThread.Post(Beat, DispatcherPriority.Input);
                    act();
                    Settle(panel.PreviewPresentation);
                    beating = false;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Console.WriteLine($"TIMING {label} longest-unanswered={longest}ms");
                }
            };
            return window;
        }, null),
        // The same dump both ways, drawn for real: a text view has to measure
        // every line before it can show the first, a list only what is on
        // screen. This is the difference a headless timing never showed.
        ("preview-timing-hex-shapes", () =>
        {
            var size = int.TryParse(Environment.GetEnvironmentVariable("QA_HEX_BYTES"),
System.Globalization.CultureInfo.InvariantCulture, out var requested) ? requested
                : 64 * 1024;
            var bytes = Enumerable.Range(0, size)
                .Select(value => (byte)(value % 256))
                .ToArray();
            var window = new Window { Width = 700,
                Height = 500,
                CanResize = false,
                ShowInTaskbar = false,
            // The window is up and warm before either is timed, so the numbers
            // are the cost of showing the dump and nothing else.
            Content = new Border() };
            window.Show();
            window.UpdateLayout();
            using (var warm = new RenderTargetBitmap(new PixelSize(700, 500), new Vector(96, 96)))
            {
                warm.Render(window);
            }

            var text = Asura.Application.Previews.PreviewText.Hex(bytes, false);
            _ = text.Length;
            var rows = Asura.Application.Previews.PreviewText.HexRows(bytes, false);

            var editorWatch = System.Diagnostics.Stopwatch.StartNew();
            var editor = new Asura.App.Views.Components.CodePreviewView
            {
                FileName = "payload.bin",
                WordWrap = false,
                Text = text,
            };
            window.Content = editor;
            window.UpdateLayout();
            using (var bitmap = new RenderTargetBitmap(new PixelSize(700, 500), new Vector(96, 96)))
            {
                bitmap.Render(window);
            }

            Console.WriteLine(
                $"TIMING hex-in-text-view {editorWatch.ElapsedMilliseconds}ms "
                + $"({rows.Rows.Count} rows)");

            var listWatch = System.Diagnostics.Stopwatch.StartNew();
            // The view binds to the panel's hex view model, not to the
            // rendering: handed the rendering, every binding missed and the
            // final capture was blank. Its rows arrive a batch at a time; the
            // capture waits for the last of them.
            var hex = new PreviewHexViewModel(rows);
            window.Tag = hex.FillAsync(CancellationToken.None);
            var list = new Asura.App.Views.Components.HexPreviewView
            {
                DataContext = hex,
            };
            window.Content = list;
            window.UpdateLayout();
            using (var bitmap = new RenderTargetBitmap(new PixelSize(700, 500), new Vector(96, 96)))
            {
                bitmap.Render(window);
            }

            Console.WriteLine(
                $"TIMING hex-in-list {listWatch.ElapsedMilliseconds}ms "
                + $"({rows.Rows.Count} rows)");
            return window;
        }, null),
        // The hex reading of a real-sized binary, timed the same way.
        ("preview-timing-hex", () =>
        {
            var window = CreateFilePanelProbe("libasura.dylib");
            var panel = (FileRuntimePanelViewModel)
                ((Asura.App.Views.RuntimePanels.FileRuntimePanelView)window.Content!)
                .DataContext!;
            var timed = false;
            window.Opened += (_, _) =>
            {
                if (timed)
                {
                    return;
                }

                timed = true;
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var preview = panel.PreviewSelectedAsync();
                while (!preview.IsCompleted && watch.ElapsedMilliseconds < 10_000)
                {
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                    Thread.Sleep(1);
                }

                window.UpdateLayout();
                Console.WriteLine($"TIMING select-binary blocking={watch.ElapsedMilliseconds}ms");
                Dispatcher.UIThread.RunJobs();

                for (var round = 0; round < 3; round++)
                {
                    watch.Restart();
                    panel.PreviewToggles.Single().IsOn = true;
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                    window.UpdateLayout();
                    var blockingOn = watch.ElapsedMilliseconds;
                    watch.Restart();
                    Settle(panel.PreviewPresentation);
                    var prepared = watch.ElapsedMilliseconds;
                    // The part that lands on the UI thread whatever we do off
                    // it: handing the text to the view and laying it out.
                    watch.Restart();
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    using (var bitmap = new RenderTargetBitmap(
                               new PixelSize(900, 620),
                               new Vector(96, 96)))
                    {
                        bitmap.Render(window);
                    }

                    Console.WriteLine(
                        $"TIMING toggle-to-hex switch={blockingOn}ms "
                        + $"prepared={prepared}ms applied-on-ui={watch.ElapsedMilliseconds}ms");

                    watch.Restart();
                    panel.PreviewToggles.Single().IsOn = false;
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                    window.UpdateLayout();
                    Console.WriteLine($"TIMING toggle-from-hex blocking={watch.ElapsedMilliseconds}ms");
                    Dispatcher.UIThread.RunJobs();
                }
            };
            return window;
        }, null),
        // Not a picture: a stopwatch. Renders the preview path the way the panel
        // does and prints where the time goes.
        ("preview-timing", () =>
        {
            var text = File.ReadAllText(
                Path.Combine(Program.OutputDirectory, "preview-samples", "notes.md"));
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var options = new TextMateSharp.Grammars.RegistryOptions(
                TextMateSharp.Grammars.ThemeName.DarkPlus);
            Console.WriteLine($"TIMING registry-options {watch.ElapsedMilliseconds}ms");

            watch.Restart();
            var second = new TextMateSharp.Grammars.RegistryOptions(
                TextMateSharp.Grammars.ThemeName.DarkPlus);
            Console.WriteLine($"TIMING registry-options-again {watch.ElapsedMilliseconds}ms");
            _ = second;

            watch.Restart();
            var editor = new AvaloniaEdit.TextEditor();
            var installation = AvaloniaEdit.TextMate.TextMate.InstallTextMate(editor, options);
            Console.WriteLine($"TIMING install-textmate {watch.ElapsedMilliseconds}ms");

            watch.Restart();
            installation.SetGrammar(options.GetScopeByLanguageId(
                options.GetLanguageByExtension(".md")!.Id));
            Console.WriteLine($"TIMING set-grammar-markdown {watch.ElapsedMilliseconds}ms");

            watch.Restart();
            editor.Document.Text = text;
            Console.WriteLine($"TIMING set-document {watch.ElapsedMilliseconds}ms");

            watch.Restart();
            var blocks = Asura.App.MarkdownPreviewDocument.Parse(text);
            Console.WriteLine(
                $"TIMING markdown-parse {watch.ElapsedMilliseconds}ms ({blocks.Length} blocks)");

            watch.Restart();
            var view = new Asura.App.Views.Components.MarkdownPreviewView { Text = text };
            Console.WriteLine($"TIMING markdown-view-construct {watch.ElapsedMilliseconds}ms");

            return new Window
            {
                Width = 400,
                Height = 200,
                CanResize = false,
                ShowInTaskbar = false,
                Content = view,
            };
        }, null),
        // The whole path, timed as a person experiences it: select the file,
        // then flip the switch, on the real panel.
        ("preview-timing-panel", () =>
        {
            var window = CreateFilePanelProbe("notes.md");
            var panel = (FileRuntimePanelViewModel)
                ((Asura.App.Views.RuntimePanels.FileRuntimePanelView)window.Content!)
                .DataContext!;
            var timed = false;
            window.Opened += (_, _) =>
            {
                if (timed)
                {
                    return;
                }

                timed = true;
                // Split deliberately: what the reader waits for before the file
                // appears, and what arrives afterwards without holding them up.
                // Drained at Input priority first: that is everything the
                // reader waits on before the file is on screen. Whatever the
                // panel deferred below that priority runs afterwards, with
                // input processed in between.
                var watch = System.Diagnostics.Stopwatch.StartNew();
                var preview = panel.PreviewSelectedAsync();
                while (!preview.IsCompleted && watch.ElapsedMilliseconds < 10_000)
                {
                    Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                    Thread.Sleep(1);
                }

                Dispatcher.UIThread.RunJobs(DispatcherPriority.Input);
                window.UpdateLayout();
                var blocking = watch.ElapsedMilliseconds;

                watch.Restart();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Console.WriteLine(
                    $"TIMING select-markdown blocking={blocking}ms "
                    + $"deferred-afterwards={watch.ElapsedMilliseconds}ms");

                // Drawn, not just laid out: syntax colouring happens while the
                // text view renders, so a timing that never paints misses it.
                void Draw(string label, long elapsed)
                {
                    var paint = System.Diagnostics.Stopwatch.StartNew();
                    using var bitmap = new RenderTargetBitmap(
                        new PixelSize(900, 620),
                        new Vector(96, 96));
                    bitmap.Render(window);
                    Console.WriteLine(
                        $"TIMING {label} {elapsed}ms + paint {paint.ElapsedMilliseconds}ms");
                }

                for (var round = 0; round < 3; round++)
                {
                    watch.Restart();
                    panel.PreviewToggles.Single().IsOn = true;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Draw("toggle-to-raw", watch.ElapsedMilliseconds);

                    watch.Restart();
                    panel.PreviewToggles.Single().IsOn = false;
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    Draw("toggle-to-markdown", watch.ElapsedMilliseconds);
                }
            };
            return window;
        }, null),
        // A hex dump must not wrap: the rows are a fixed-width grid, and a
        // folded row stops lining up with the ones above it.
        // The Files panel's own hex view, its rows filled before the capture.
        ("hex-preview", () =>
        {
            var hex = new PreviewHexViewModel(
                Asura.Application.Previews.PreviewText.HexRows(
                    Enumerable.Range(0, 96).Select(value => (byte)value).ToArray(),
                    providerTruncated: false));
            return FilledPreviewWindow(
                new Asura.App.Views.Components.HexPreviewView { DataContext = hex },
                hex.FillAsync(CancellationToken.None),
                560,
                260,
                padding: 12);
        }, null),
        // A delimited file as the table it describes.
        ("csv-preview", () =>
        {
            var table = new PreviewTableViewModel(
                (TablePreviewRendering)new FilePreviewCatalog().Create(
                    new FilePreviewSource(
                        "deployments.csv",
                        FilePanelPreviewKind.Text,
                        "text/plain",
                        System.Text.Encoding.UTF8.GetBytes(QaData.SampleCsv),
                        IsTruncated: false)).Rendering);
            return FilledPreviewWindow(
                new Asura.App.Views.Components.PreviewTableView { DataContext = table },
                table.FillAsync(CancellationToken.None),
                620,
                320,
                padding: 8);
        }, null),
        // An archive listed rather than unpacked.
        ("archive-preview", () =>
        {
            var listing = CreateArchiveListing();
            return FilledPreviewWindow(
                new Asura.App.Views.Components.PreviewTreeView { DataContext = listing },
                listing.FillAsync(CancellationToken.None),
                460,
                380,
                padding: 8);
        }, null),
        ("code-preview-wrap", () => new Window
        {
            Width = 380,
            Height = 300,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                Padding = new Thickness(12),
                Child = new Asura.App.Views.Components.CodePreviewView
                {
                    FileName = "LaunchPlanner.cs",
                    Text = QaData.LongLinedCSharp,
                },
            },
        }, null),
        // A long fenced block inside Markdown: the fence is exactly as tall as
        // its code, with no dead space under it and nothing scrolled away.
        ("markdown-preview-long-fence", () => new Window
        {
            Width = 560,
            Height = 640,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                // The inset every other preview route gives its content.
                Padding = new Thickness(12),
                Child = new Asura.App.Views.Components.MarkdownPreviewView
                {
                    Text = QaData.MarkdownWithLongFence,
                },
            },
        }, null),
        ("code-preview", () => new Window
        {
            Width = 720,
            Height = 520,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                Padding = new Thickness(12),
                Child = new Asura.App.Views.Components.CodePreviewView
                {
                    FileName = "ConnectionStartup.cs",
                    Text = QaData.SampleCSharp,
                },
            },
        }, null),
        // The process monitor at both widths: wide proves the name column trims
        // instead of overlapping CPU, narrow proves the Started column folds.
        ("procs-wide", () => MonitorWindow(QaMonitorPanels.Processes(), 900, 620), null),
        ("procs-narrow", () => MonitorWindow(QaMonitorPanels.Processes(), 430, 620), null),
        // And wide, where the two-column cap keeps the cards sharing the full
        // width instead of packing at minimum width in a corner.
        ("stats-wide", () => MonitorWindow(QaMonitorPanels.Statistics(), 1100, 720), null),
        // The same chooser the placeholder panel embeds, at a split-panel width,
        // so the adaptive tile grid is reviewable at the size that used to crush
        // its labels to one letter.
        ("chooser-narrow", () => ChooserWindow(CreateViewModel(), 820), null),
        ("chooser-workspaces", () =>
        {
            var model = CreateViewModel();
            // The taller capture exposes both badges at the edge of the workspace strip.
            var first = model.Workspaces[0];
            first.LiveActivity = new ActivitySummary(Running: 1);
            first.HasAttention = true;
            return ChooserWindow(model, 1440);
        }, null),
        ("dialog-browser-reload", () => BrowserPresentationHost.CreateBeforeUnloadDialog(isReload: true), null),
        ("dialog-browser-leave", () => BrowserPresentationHost.CreateBeforeUnloadDialog(isReload: false), null),
        ("dialog-connection-ssh-config", () =>
        {
            var editor = CreateQaConnectionEditor();
            editor.SelectedType = editor.TypeOptions.Single(option =>
                option.TerminalKind == ConnectionKind.Ssh && !option.GitRepository);
            editor.Terminal.SshConfig.ShowPreview("/home/dev/.ssh/config", new SshConfigPreview(
                [new SshConfigAlias("staging", new ConnectionEndpoint.Ssh("api.example.test", 2222, "deploy"))],
                ["IdentityFile", "ProxyJump"], true));
            return new ConnectionEditorDialog(editor);
        }, null),
        ("dialog-connection-password", () =>
        {
            var editor = CreateQaConnectionEditor();
            editor.SelectedType = editor.TypeOptions.Single(option =>
                option.TerminalKind == ConnectionKind.Ssh && !option.GitRepository);
            editor.Name = "Production SSH";
            editor.Terminal.Authentication = ConnectionAuthenticationChoice.Password;
            return new ConnectionEditorDialog(editor);
        }, null),
        ("dialog-connection-editor", () => new ConnectionEditorDialog(
            CreateQaConnectionEditor()), null),
        ("dialog-connection-editor-existing", () => new ConnectionEditorDialog(
            CreateQaConnectionEditor(existingTerminal: true)), null),
        ("dialog-connection-editor-files", () => new ConnectionEditorDialog(
            CreateQaConnectionEditor(
                initialFamily: SavedConnectionFamily.Files)), null),
        ("dialog-connection-editor-database", () => new ConnectionEditorDialog(
            CreateQaConnectionEditor(
                initialFamily: SavedConnectionFamily.Database)), null),
        ("dialog-connection-editor-git", () => new ConnectionEditorDialog(
            CreateQaGitConnectionEditor()), null),
        // The same editor with a saved SSH connection chosen: the endpoint
        // fields fold behind the one-line summary.
        ("dialog-connection-editor-git-linked", () =>
        {
            var editor = CreateQaGitConnectionEditor();
            editor.Terminal.SelectedSavedSshSource = editor.Terminal.SavedSshSources[1];
            return new ConnectionEditorDialog(editor);
        }, null),
        ("dialog-ai-provider-editor", () => new AiProviderProfileEditorDialog(
            new AiProviderProfileEditorViewModel(new QaAiProfileRuntime(), [])), null),
        // The chrome glyphs at cell size and at proof size, side by side: if a
        // glyph is whole at 64 and cut at 12, the clip is measurement, not art.
        ("icon-probe", static () =>
        {
            var symbols = new[]
            {
                FluentIcons.Common.Symbol.WindowMultiple,
                FluentIcons.Common.Symbol.SplitVertical,
                FluentIcons.Common.Symbol.SplitHorizontal,
                FluentIcons.Common.Symbol.Dismiss,
            };
            var grid = new StackPanel { Spacing = 24, Margin = new Thickness(24) };
            foreach (var size in new[] { 12d, 24d, 64d })
            {
                var row = new StackPanel
                {
                    Orientation = Avalonia.Layout.Orientation.Horizontal,
                    Spacing = 24,
                };
                foreach (var symbol in symbols)
                {
                    row.Children.Add(new Border
                    {
                        BorderBrush = Avalonia.Media.Brushes.Gray,
                        BorderThickness = new Thickness(1),
                        Child = new FluentIcons.Avalonia.SymbolIcon
                        {
                            Symbol = symbol,
                            FontSize = size,
                        },
                    });
                }

                grid.Children.Add(row);
            }

            return new Window
            {
                Width = 560,
                Height = 420,
                CanResize = false,
                ShowInTaskbar = false,
                Content = grid,
            };
        }, null),
        ("dialog-mcp-server-editor", () => new McpServerProfileEditorDialog(
            new McpServerProfileEditorViewModel()), null),
        ("dialog-saved-screen-editor", () => new SavedScreenEditorDialog(
            new SavedScreenEditorViewModel(
                QaData.Screens[0].Value,
                QaData.Screens[0].Revision,
                [.. QaData.Connections.Select(item => item.Value)],
                [],
                [.. QaData.Layouts.Select(item => item.Value)]),
            // The harness never persists; capture is presentation only.
            static (_, _) => throw new NotSupportedException(
                "The design QA harness does not save definitions.")), null),
        // The shortcut recorder as it opens, and after a chord macOS keeps for
        // itself, so the reserved-shortcut warning is reviewable in place.
        ("dialog-shortcut-recorder", QaReviewDialogs.ShortcutRecorderIdle, null),
        ("dialog-shortcut-recorder-reserved", QaReviewDialogs.ShortcutRecorderReserved, null),
        // A first-seen host key answers Return with Trust; a changed key is
        // destructive and answers Return with nothing.
        ("dialog-ssh-host-key-first-seen", QaReviewDialogs.SshHostKeyFirstSeen, null),
        ("dialog-ssh-host-key-changed", QaReviewDialogs.SshHostKeyChanged, null),
        ("dialog-secret-editor-new", QaReviewDialogs.SecretEditorNew, null),
        ("dialog-secret-editor-existing", QaReviewDialogs.SecretEditorExisting, null),
        // The design system itself, so a changed radius, gap, or tone shows up as a
        // diff in one image rather than as drift discovered later in a screenshot.
        // The terminal's find bar mid-search and its copy-mode hint, drawn by
        // the real overlay over the real surface; only the session is absent.
        ("terminal-find-bar", static () => QaTerminalProbe.Create(async (surface, overlay) =>
        {
            if (!await surface.BeginFindAsync())
            {
                throw new InvalidOperationException("The terminal find bar did not open.");
            }

            // Typed into the field, as a person types, so the query shows
            // in it and the match count follows from the surface. Matches
            // are not highlighted here: see QaTerminalInputSink for why.
            overlay.FindField.Text = "error";
            await Task.Delay(120);
        }), null),
        ("terminal-copy-mode", static () => QaTerminalProbe.Create((surface, _) =>
        {
            surface.IsCopyMode = true;
            return Task.CompletedTask;
        }), null),
        ("design-system", static () => new DesignSystemGalleryWindow(), null),
        ("dialog-definition-delete", () => Confirmations.DefinitionDelete(
            DeletableDefinition.Credential,
            QaData.Connections[0].Value.Name), null),
        // The same gallery at the two density extremes. The spacing scale, the
        // radii, and the control metrics all derive from the settings, so if any
        // of them stops doing so these two become the same image — which is the
        // only way to notice that a token quietly went back to being a literal.
        ("design-system-compact",
            static () => new DesignSystemGalleryWindow(),
            AppearanceExtreme(InterfaceDensity.Compact)),
        ("design-system-comfortable",
            static () => new DesignSystemGalleryWindow(),
            AppearanceExtreme(InterfaceDensity.Comfortable)),
        // The light appearance, which otherwise only exists on user machines.
        ("design-system-light",
            static () => new DesignSystemGalleryWindow(),
            new ThemePreference(
                ThemePreference.Default.Id,
                ThemePreference.Default.Name,
                AppearanceMode.Light,
                PlatformProfile.Automatic,
                AccentPreference.FollowHost)),
    ];

    public override void Initialize()
    {
        // Load the product's compiled resources and styles rather than a
        // harness copy that could drift from the shipped application.
        var productApplication = new Asura.App.App();
        productApplication.Initialize();
        _productApplication = productApplication;

        // The shipped app publishes its ShellFontSize*/metric resources from the
        // appearance pipeline at composition time. The harness has no composition
        // root, so it runs that same private mapping here; without it every
        // DynamicResource size silently falls back and the capture misreports
        // the real typography.
        ApplyProductAppearanceResources(productApplication, ThemePreference.Default);

        ((IResourceProvider)productApplication.Resources).RemoveOwner(productApplication);
        Resources = productApplication.Resources;
        while (productApplication.Styles.Count > 0)
        {
            var style = productApplication.Styles[0];
            productApplication.Styles.RemoveAt(0);
            Styles.Add(style);
        }

        RequestedThemeVariant = ThemeVariant.Dark;
    }

    private static Asura.App.App? _productApplication;

    /// <summary>
    /// Re-publishes the application resources for <paramref name="theme"/>. The
    /// resource dictionary is shared with this harness application, so the live
    /// window picks the new metrics up exactly as it does in the product.
    /// </summary>
    private static void ApplyTheme(
        ThemePreference theme,
        bool highContrast = false)
    {
        if (_productApplication is { } productApplication)
        {
            var mapped = ApplyProductAppearanceResources(
                productApplication,
                theme,
                highContrast);
            // The theme dictionaries key off the requested variant, exactly as
            // the product's ApplyAppearance switches it; without this a light
            // theme capture would mix light published tokens with dark
            // dictionary fallbacks.
            if (Current is { } current
                && mapped?.GetType().GetProperty("ThemeVariant")?.GetValue(mapped)
                    is ThemeVariant variant)
            {
                current.RequestedThemeVariant = variant;
            }
        }
    }

    private static object? ApplyProductAppearanceResources(
        Asura.App.App productApplication,
        ThemePreference theme,
        bool highContrast = false)
    {
        // The reference frames were drawn with #FF8400 as the example host accent.
        // Supplying it here keeps captures directly comparable; the product's own
        // bronze fallback still applies whenever a host reports no accent.
        var host = new HostAppearance(
            HostOperatingSystem.MacOS,
            HostColorScheme.Dark,
            new RgbColor(0xFF, 0x84, 0x00),
            highContrast: highContrast,
            supportsAdvancedMaterials: true);
        var effectiveTheme = theme.Resolve(host);

        var appAssembly = typeof(Asura.App.App).Assembly;
        var mapper = appAssembly.GetType(
                "Asura.App.EffectiveAppearanceResourceMapper",
                throwOnError: true)!;
        // Named by its parameter: the mapper also has an overload that takes
        // the host's semantic colors, and a bare name is ambiguous.
        var mapped = mapper
            .GetMethod("Map", BindingFlags.Public | BindingFlags.Static, [effectiveTheme.GetType()])!
            .Invoke(null, [effectiveTheme]);

        typeof(Asura.App.App)
            .GetMethod(
                "ApplyApplicationResources",
                BindingFlags.NonPublic | BindingFlags.Instance)!
            .Invoke(productApplication, [mapped]);
        return mapped;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (Program.IsTerminalFontVerification)
        {
            base.OnFrameworkInitializationCompleted();
            return;
        }

        if (ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime desktop)
        {
            throw new InvalidOperationException("A desktop lifetime is required.");
        }

        var viewModel = CreateViewModel();
        var window = new MainWindow
        {
            DataContext = viewModel,
            Title = "Asura · design QA",
            Width = 1440,
            Height = 900,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.Manual,
            Position = new PixelPoint(40, 40),
        };
        if (Program.IsWebsiteExport)
        {
            WebsiteScreenshotExport.PrepareWindow(window);
        }

        desktop.MainWindow = window;
        window.Opened += async (_, _) => await CaptureAllAsync(desktop, window, viewModel);
        window.Show();

        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    /// The saved workspace the harness's one runtime workspace was opened
    /// from: Operations, whose title and colour it carries.
    /// </summary>
    private static WorkspaceDefinition QaRuntimeWorkspaceDefinition =>
        QaData.Workspaces
            .Select(stored => stored.Value)
            .Single(workspace => string.Equals(workspace.Id.Value, "operations", StringComparison.Ordinal));

    private static Window ChooserWindow(MainWindowViewModel model, int height) =>
        new()
        {
            Width = 480,
            Height = height,
            CanResize = false,
            ShowInTaskbar = false,
            // Hosted as the main window hosts it for an empty tab: in a
            // scroller, so the tiles a narrow window stands in five rows can
            // be reached. Without one this capture cut the last row off, in
            // English too, and reported a fault the app does not have.
            Content = new SurfaceCard
            {
                Tone = SurfaceTone.Panel,
                Padding = new Thickness(0),
                ClipsContent = true,
                Content = new ScrollViewer
                {
                    HorizontalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled,
                    VerticalScrollBarVisibility = Avalonia.Controls.Primitives.ScrollBarVisibility.Auto,
                    Content = new Asura.App.Views.Components.LauncherView
                    {
                        Margin = new Thickness(24),
                        ShowCloseAction = false,
                        DataContext = model,
                    },
                },
            },
        };

    private static MainWindowViewModel CreateViewModel()
    {
        var catalog = Program.IsWebsiteExport
            ? new QaDefinitionCatalog(
                WebsiteScreenshotExport.NormalizeSnapshot(QaData.Snapshot),
                WebsiteScreenshotExport.NormalizeTheme)
            : new QaDefinitionCatalog(QaData.Snapshot);
        s_catalog = catalog;
        // The product republishes the appearance whenever the catalog changes;
        // mirroring that here makes "settings apply immediately" capturable.
        catalog.Changed += (_, _) =>
        {
            if (catalog.SavedTheme is { } savedTheme)
            {
                ApplyTheme(Program.IsWebsiteExport
                    ? WebsiteScreenshotExport.NormalizeTheme(savedTheme)
                    : savedTheme);
            }
        };
        var sessionClient = DispatchProxy.Create<ISessionHostClient, UnusedProxy>();
        var viewModel = new MainWindowViewModel(
            sessionClient,
            catalog,
            new UnusedConnectionRuntime(),
            new MemoryOnlySecretVault(),
            Files,
            Files,
            new TerminalStartupCommandDispatcher(new MemoryOnlyAuditStore(), TimeProvider.System),
            uiThreadDispatcher: new ImmediateUiDispatcher(),
            recentSessionHistory: new Asura.App.RecentSessionHistory(
                new QaRecentSessionStore(),
                new QaTimeProvider(),
                retentionStore: Program.IsWebsiteExport ? new QaRetentionStore() : null),
            applicationEncryption: Program.IsWebsiteExport ? new QaApplicationEncryption() : null,
            startupProtection: Program.IsWebsiteExport ? new QaStartupProtection(locked: false) : null,
            fileProviderRuntime: new QaFileProviderRuntime(),
            timeProvider: new QaTimeProvider(),
            aiProviderRuntime: AgentProfiles,
            agentChatRuntime: AgentRuntime,
            databasePanelClient: new QaDatabasePanelClient(),
            dockerEngineClient: Docker,
            gitRepositoryClient: Git,
            workspaceCredentials: new WorkspaceCredentials(CredentialLibrary, CredentialLibrary, new QaBiometrics()));
        ((UnusedProxy)sessionClient).WorkspaceSnapshot = () =>
        {
            var runtime = viewModel.RuntimeWorkspace
                ?? throw new InvalidOperationException("The capture has no active workspace.");
            return new WorkspaceGraphSnapshot(viewModel.WindowId,
                RuntimeWorkspaceGraphProjection.Capture(runtime), runtime.HostRevision, runtime.HostSequence);
        };

        // Real connection pills, so the row that carries them is reviewable
        // rather than rendering empty.
        var workspace = new RuntimeWorkspaceViewModel(
            new WorkspaceInstanceId("qa-workspace"),
            "Operations",
            "Bronze",
            [.. viewModel.Connections.Take(2)]);
        // Real tabs so the tab strip is reviewable at every placement.
        foreach (var (id, title, source) in new[]
                 {
                     ("qa-tab-api", "production-api", "production-api"),
                     ("qa-tab-web", "staging-web", "staging-web"),
                     ("qa-tab-db", "postgres-primary", "postgres-primary"),
                 })
        {
            workspace.Tabs.Add(new RuntimeTabViewModel(new TabInstanceId(id), title, source));
        }

        // Real panels, so the panel card and its header are actually rendered. The
        // harness cannot run a PTY, but the chrome around one is Avalonia's and is
        // exactly where the rounded corner is either clipped or not.
        RuntimePanelViewModel[] panels = Program.IsWebsiteExport
            ?
            [
                new WebsiteDummyRuntimePanelViewModel(
                    new PanelInstanceId("qa-panel-terminal"),
                    PanelKind.Terminal,
                    "production-api",
                    "LOCAL",
                    WebsiteDummyPanelContent.Terminal),
                new WebsiteDummyRuntimePanelViewModel(
                    new PanelInstanceId("qa-panel-browser"),
                    PanelKind.Browser,
                    "Browser",
                    "BROWSER",
                    WebsiteDummyPanelContent.Browser),
            ]
            :
            [
                new UnavailableRuntimePanelViewModel(
                    new PanelInstanceId("qa-panel-terminal"),
                    PanelKind.Terminal,
                    "production-api",
                    "LOCAL",
                    "This harness renders panel chrome without a live session."),
                new UnavailableRuntimePanelViewModel(
                    new PanelInstanceId("qa-panel-browser"),
                    PanelKind.Browser,
                    "Browser",
                    "BROWSER",
                    "This harness renders panel chrome without a live session."),
            ];
        foreach (var panel in panels)
        {
            workspace.Tabs[0].AddPanel(panel);
        }

        _ = workspace.Tabs[0].ActivatePanel(panels[0].Id);
        workspace.Tabs[0].NotifyPanelLayoutChanged();
        // A tab always holds a panel in the product, and the host graph a
        // focus change sends refuses one that does not; the background tabs
        // hold the empty panel a new tab starts with.
        foreach (var background in workspace.Tabs.Skip(1))
        {
            background.AddPanel(new PanelPlaceholderViewModel(
                new PanelInstanceId($"{background.Id.Value}-placeholder")));
        }

        ActivateTab(workspace, workspace.Tabs[0]);
        InstallWorkspace(viewModel, workspace, QaRuntimeWorkspaceDefinition.Key);
        return viewModel;
    }

    private static async Task PrepareCredentialBrowserAsync(MainWindowViewModel viewModel, bool single, bool verification)
    {
        var previous = viewModel.RuntimeWorkspace
            ?? throw new InvalidOperationException("The browser capture needs an active workspace.");
        var workspace = new RuntimeWorkspaceViewModel(WorkspaceInstanceId.New(), single ? "Main" : "Finance", "Bronze", []);
        var tab = new RuntimeTabViewModel(new TabInstanceId("qa-credential-tab"), "Browser", "Local");
        var panel = await QaCredentialBrowser.CreatePanelAsync(viewModel, workspace, tab, single, verification);
        tab.AddPanel(panel);
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        workspace.Tabs.Add(tab);
        ActivateTab(workspace, tab);
        typeof(MainWindowViewModel)
            .GetMethod("RegisterWorkspaceConnectionRuntime", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(viewModel, [workspace]);
        InstallWorkspace(viewModel, workspace, new DefinitionKey(WorkspaceDefinition.Kind, single ? "main" : "finance"));
        s_undoAfterRoute.Add(() =>
        {
            SetCurrentWorkspace(viewModel, previous);
            viewModel.RemoveRuntimeWorkspace(workspace.Id);
        });
    }

    private static void InstallWorkspace(MainWindowViewModel viewModel, RuntimeWorkspaceViewModel workspace, DefinitionKey source)
    {
        // The canvas presents one control per open workspace, so a workspace
        // that is in front without being in the open set has nowhere to draw.
        // The product puts it there when it activates one; this harness assigns
        // the property directly, so it has to say the same thing itself.
        var openWorkspaces = (System.Collections.ObjectModel.ObservableCollection<RuntimeWorkspaceViewModel>)
            typeof(MainWindowViewModel)
                .GetField("_openWorkspaces", BindingFlags.Instance | BindingFlags.NonPublic)!
                .GetValue(viewModel)!;
        openWorkspaces.Add(workspace);
        // And the definition it was opened from, as the product records when
        // it opens one: the rail decides which tile is open and in front from
        // that record every time it refreshes, so without it the tile set by
        // hand went back to idle on the first refresh and no capture showed a
        // current workspace.
        var runtimeSources = (System.Collections.IDictionary)typeof(MainWindowViewModel)
            .GetField("_runtimeSources", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(viewModel)!;
        runtimeSources[workspace.Id] = new RuntimeHistorySource(source, workspace.Name);
        workspace.GetType()
            .GetProperty("IsCanvasShown")!
            .GetSetMethod(nonPublic: true)!
            .Invoke(workspace, [true]);

        SetCurrentWorkspace(viewModel, workspace);
    }

    private static void SetCurrentWorkspace(MainWindowViewModel viewModel, RuntimeWorkspaceViewModel workspace) =>
        typeof(MainWindowViewModel)
            .GetProperty(nameof(MainWindowViewModel.RuntimeWorkspace))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(viewModel, [workspace]);

    private static void AddSampleRedisPanel(
        MainWindowViewModel viewModel,
        RedisWorkspacePerspective perspective,
        string? selectedKeyType = null)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            return;
        }

        // The fixture is shared across routes, so the previous perspective's
        // tab goes before this one arrives; three "cache" tabs in a capture is
        // the harness talking about itself.
        foreach (var stale in workspace.Tabs
                     .Where(candidate => candidate.Panels.Any(panel => panel is RedisRuntimePanelViewModel))
                     .ToArray())
        {
            workspace.Tabs.Remove(stale);
        }

        var tab = new RuntimeTabViewModel(
            new TabInstanceId($"qa-tab-redis-{perspective}".ToLowerInvariant()),
            "cache",
            "Local");
        var panel = new RedisRuntimePanelViewModel(
            new PanelInstanceId($"qa-panel-redis-{perspective}".ToLowerInvariant()),
            "Redis",
            new QaRedisPanelSessionFactory(),
            new QaRedisConnectionCatalog(),
            connectionString: "cache.internal:6379",
            // The key rows count their TTLs down, so a capture only diffs
            // against the last one if its clock stands still.
            timeProvider: new QaTimeProvider());
        // The stub answers synchronously, so the capture shows a connected
        // server rather than the panel's own empty state.
        panel.Initialization.GetAwaiter().GetResult();
        panel.Perspective = perspective;

        switch (perspective)
        {
            case RedisWorkspacePerspective.Browser:
                panel.SelectedKey = selectedKeyType is null
                    ? panel.Keys.FirstOrDefault()
                    : panel.Keys.FirstOrDefault(key => string.Equals(key.Type, selectedKeyType, StringComparison.Ordinal));
                // Pointing at an entry is what the entry-level action acts on,
                // so the capture shows it live rather than disabled.
                panel.SelectedValueEntry = panel.ValueEntries.FirstOrDefault();
                break;
            case RedisWorkspacePerspective.Search:
                panel.RefreshIndexesCommand.Execute(null);
                panel.SearchIndex = "idx:catalog";
                panel.SearchCommand.Execute(null);
                break;
            case RedisWorkspacePerspective.PubSub:
                panel.SubscriptionName = "orders.*";
                panel.SubscriptionKind = RedisSubscriptionKind.Pattern;
                panel.SubscribeCommand.Execute(null);
                break;
        }

        tab.AddPanel(panel);
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);

        foreach (var candidate in workspace.Tabs)
        {
            candidate.IsActive = ReferenceEquals(candidate, tab);
        }

        typeof(RuntimeWorkspaceViewModel)
            .GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(workspace, [tab]);
    }

    private static void AddSampleDatabasePanel(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            return;
        }

        var tab = workspace.Tabs.FirstOrDefault(candidate =>
            candidate.Panels.Any(panel => panel is DatabaseRuntimePanelViewModel));
        if (tab is null)
        {
            tab = new RuntimeTabViewModel(
                new TabInstanceId("qa-tab-database"),
                "deployments-db",
                "Local");
            // A server engine, so the capture exercises the database selector
            // and the full session line in the status bar.
            var panel = new DatabaseRuntimePanelViewModel(
                new PanelInstanceId("qa-panel-database"),
                "Database",
                new QaDatabasePanelClient(),
                driverId: "postgres",
                connectionString: "Host=db.internal;Port=5432;Database=app;Username=ops");
            tab.AddPanel(panel);
            _ = tab.ActivatePanel(panel.Id);
            // The stub completes synchronously, so the capture shows real rows,
            // and a selected row exercises the field inspector.
            _ = panel.PreviewTableAsync(panel.Tables[0]);
            panel.SelectRow(panel.ResultRows[2]);
            tab.NotifyPanelLayoutChanged();
            workspace.Tabs.Add(tab);
        }

        foreach (var candidate in workspace.Tabs)
        {
            candidate.IsActive = ReferenceEquals(candidate, tab);
        }

        typeof(RuntimeWorkspaceViewModel)
            .GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(workspace, [tab]);
    }

    private static void AddSampleFilePanel(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The Files route needs a runtime workspace.");
        }

        var tab = new RuntimeTabViewModel(
            new TabInstanceId("qa-tab-file-viewer"),
            "Files",
            "Local");
        var panel = CreateSampleFilePanel();
        tab.AddPanel(panel);
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);

        ActivateTab(workspace, tab);
    }

    /// <summary>
    /// A tab of four terminals in a two-by-two grid: an SSH host, a second
    /// SSH host mid-deploy, the local shell, and a Docker container. Each is
    /// the same panel with a different host, which is the point of the shot.
    /// </summary>
    private static void AddSampleTerminalGrid(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The terminal grid route needs a runtime workspace.");
        }

        var tab = new RuntimeTabViewModel(
            new TabInstanceId("qa-tab-terminals"),
            "Terminals",
            "production-api");
        static RuntimePanelViewModel Terminal(string id, string title, string kindLabel, WebsiteDummyPanelContent content) =>
            Program.IsWebsiteExport
                ? new WebsiteDummyRuntimePanelViewModel(new PanelInstanceId(id), PanelKind.Terminal, title, kindLabel, content)
                : new UnavailableRuntimePanelViewModel(new PanelInstanceId(id), PanelKind.Terminal, title, kindLabel,
                    "This harness renders panel chrome without a live session.");
        var api = Terminal("qa-panel-terminal-api", "production-api", "SSH", WebsiteDummyPanelContent.Terminal);
        var web = Terminal("qa-panel-terminal-web", "staging-web", "SSH", WebsiteDummyPanelContent.TerminalDeploy);
        var local = Terminal("qa-panel-terminal-local", "local-dev", "LOCAL", WebsiteDummyPanelContent.TerminalLocal);
        var container = Terminal("qa-panel-terminal-container", "edge-proxy", "DOCKER", WebsiteDummyPanelContent.TerminalContainer);
        tab.AddPanel(api);
        _ = tab.SplitWithPanel(api.Id, PanelSplitOrientation.LeftRight, web);
        _ = tab.SplitWithPanel(api.Id, PanelSplitOrientation.TopBottom, local);
        _ = tab.SplitWithPanel(web.Id, PanelSplitOrientation.TopBottom, container);
        _ = tab.ActivatePanel(api.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);
        ActivateTab(workspace, tab);
    }

    private static void AddSampleBrowserPanel(
        MainWindowViewModel viewModel,
        WebsiteDummyPanelContent page = WebsiteDummyPanelContent.Browser)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The Browser route needs a runtime workspace.");
        }

        var tab = new RuntimeTabViewModel(
            new TabInstanceId("qa-tab-browser"),
            "Browser",
            "Local");
        RuntimePanelViewModel panel = Program.IsWebsiteExport
            ? new WebsiteDummyRuntimePanelViewModel(
                new PanelInstanceId("qa-panel-browser-full"),
                PanelKind.Browser,
                "Browser",
                "Browser",
                page)
            : new UnavailableRuntimePanelViewModel(
                new PanelInstanceId("qa-panel-browser-full"),
                PanelKind.Browser,
                "Browser",
                "Browser",
                "This harness renders the browser panel without a live session.");
        tab.AddPanel(panel);
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);
        ActivateTab(workspace, tab);
    }

    private static void AddSampleStatisticsPanel(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The Statistics route needs a runtime workspace.");
        }

        var tab = new RuntimeTabViewModel(
            new TabInstanceId("qa-tab-statistics"),
            "Statistics",
            "Local");
        var (panel, _) = QaMonitorPanels.Statistics(new PanelInstanceId("qa-panel-statistics"));
        tab.AddPanel(panel);
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);
        ActivateTab(workspace, tab);
    }

    private static void AddSampleProcessMonitorPanel(MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The Processes route needs a runtime workspace.");
        }

        var tab = new RuntimeTabViewModel(
            new TabInstanceId("qa-tab-process-monitor"),
            "Processes",
            "Local");
        var (panel, _) = QaMonitorPanels.Processes(new PanelInstanceId("qa-panel-process-monitor"));
        tab.AddPanel(panel);
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);
        ActivateTab(workspace, tab);
    }

    /// <summary>
    /// Adds a sample tab in place of the one an earlier route left under the
    /// same ID. The fixture workspace is shared across routes, and two tabs
    /// with one ID are a workspace the product refuses to describe: the first
    /// panel to take focus after that ended the whole run.
    /// </summary>
    private static void AddSampleTab(RuntimeWorkspaceViewModel workspace, RuntimeTabViewModel tab)
    {
        foreach (var stale in workspace.Tabs.Where(candidate => candidate.Id == tab.Id).ToArray())
        {
            stale.DisposePanels();
            workspace.Tabs.Remove(stale);
        }

        workspace.Tabs.Add(tab);
    }

    private static void ActivateTab(
        RuntimeWorkspaceViewModel workspace,
        RuntimeTabViewModel tab)
    {
        foreach (var candidate in workspace.Tabs)
        {
            candidate.IsActive = ReferenceEquals(candidate, tab);
        }

        typeof(RuntimeWorkspaceViewModel)
            .GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(workspace, [tab]);
    }

    private static KubernetesRuntimePanelViewModel AddSampleKubernetesPanel(MainWindowViewModel viewModel, bool narrow, bool selected = false, bool nodes = false, string? resource = null)
    {
        resource ??= nodes ? "nodes" : null;
        var workspace = viewModel.RuntimeWorkspace ?? throw new InvalidOperationException("Kubernetes capture needs a workspace.");
        foreach (var background in workspace.Tabs.Where(tab => tab.Panels.Count == 0))
        {
            background.AddPanel(new UnavailableRuntimePanelViewModel(new($"{background.Id.Value}-placeholder"),
                PanelKind.Terminal, background.Title, "DEMO", "Presentation fixture without a live session."));
        }
        foreach (var stale in workspace.Tabs.Where(tab => tab.Panels.Any(panel => panel is KubernetesRuntimePanelViewModel)).ToArray())
        { workspace.Tabs.Remove(stale); stale.DisposePanels(); }
        var tab = new RuntimeTabViewModel(new("qa-tab-kubernetes"), "Demo cluster", "Kubernetes");
        var profile = new KubernetesConnectionProfile(new("qa-kubernetes-profile"), 1, "Demo · EU", "/qa/kubeconfig", "demo-eu-west", "production");
        var panel = new KubernetesRuntimePanelViewModel(new("qa-panel-kubernetes"), "Kubernetes", profile,
            _ => ValueTask.FromResult<IKubernetesClientSession>(new QaKubernetesSession()))
        { ForwardState = new(new QaKubernetesSessionFactory()) };
        panel.Initialization.GetAwaiter().GetResult();
        panel.Namespace = string.Empty;
        panel.RefreshAsync().GetAwaiter().GetResult();
        if (resource is not null)
        {
            panel.SelectedKind = panel.Kinds.Single(item => string.Equals(item.Resource, resource, StringComparison.Ordinal));
            panel.SelectionLoading.GetAwaiter().GetResult();
        }
        panel.RefreshResourceUsageAsync().GetAwaiter().GetResult();
        if (selected || narrow)
        {
            panel.SelectedResource = panel.Resources[0];
            panel.SelectionLoading.GetAwaiter().GetResult();
            panel.LoadSelectedHistoryAsync().GetAwaiter().GetResult();
        }
        tab.AddPanel(panel);
        if (narrow)
        {
            var second = new KubernetesRuntimePanelViewModel(new("qa-panel-kubernetes-list"), "Workloads", profile,
                _ => ValueTask.FromResult<IKubernetesClientSession>(new QaKubernetesSession()));
            _ = tab.SplitWithPanel(panel.Id, PanelSplitOrientation.LeftRight, second);
        }
        _ = tab.ActivatePanel(panel.Id);
        tab.NotifyPanelLayoutChanged();
        AddSampleTab(workspace, tab);
        foreach (var candidate in workspace.Tabs) { candidate.IsActive = ReferenceEquals(candidate, tab); }
        typeof(RuntimeWorkspaceViewModel).GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
            .GetSetMethod(nonPublic: true)!.Invoke(workspace, [tab]);
        return panel;
    }

    private static DockerRuntimePanelViewModel AddSampleDockerPanel(
        MainWindowViewModel viewModel)
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The Docker route needs a runtime workspace.");
        }

        var tab = workspace.Tabs.FirstOrDefault(candidate =>
            candidate.Panels.Any(panel => panel is DockerRuntimePanelViewModel));
        if (tab is null)
        {
            tab = new RuntimeTabViewModel(
                new TabInstanceId("qa-tab-docker"),
                "Docker",
                "Local");
            var panel = new DockerRuntimePanelViewModel(
                new PanelInstanceId("qa-panel-docker"),
                "Docker",
                Docker,
                BuiltInConnections.Local);
            tab.AddPanel(panel);
            _ = tab.ActivatePanel(panel.Id);
            tab.NotifyPanelLayoutChanged();
            workspace.Tabs.Add(tab);
        }

        foreach (var candidate in workspace.Tabs)
        {
            candidate.IsActive = ReferenceEquals(candidate, tab);
        }

        typeof(RuntimeWorkspaceViewModel)
            .GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(workspace, [tab]);

        var docker = tab.ActivePanel as DockerRuntimePanelViewModel
            ?? throw new InvalidOperationException(
                "The Docker route did not activate its Docker panel.");

        // Routes share one panel, so each starts from the same place: the
        // first container's Info, whatever section the previous route left.
        docker.SelectSection(DockerPanelSection.Containers);
        docker.SelectedResource = docker.Resources.FirstOrDefault();
        docker.SelectDetail(DockerPanelDetail.Info);
        return docker;
    }

    private static GitRuntimePanelViewModel AddSampleGitPanel(
        MainWindowViewModel viewModel,
        string? repositoryPath = "/Users/qa/projects/asura")
    {
        if (viewModel.RuntimeWorkspace is not { } workspace)
        {
            throw new InvalidOperationException(
                "The Git route needs a runtime workspace.");
        }

        var tab = workspace.Tabs.FirstOrDefault(candidate =>
            candidate.Panels.Any(panel => panel is GitRuntimePanelViewModel));
        if (tab is null)
        {
            tab = new RuntimeTabViewModel(
                new TabInstanceId("qa-tab-git"),
                "Git",
                "Local");

            // The stub client resolves synchronously, so the constructor's
            // initial open completes before the capture.
            var panel = new GitRuntimePanelViewModel(
                new PanelInstanceId("qa-panel-git"),
                "Git",
                Git,
                BuiltInConnections.Local,
                repositoryPath);
            tab.AddPanel(panel);
            _ = tab.ActivatePanel(panel.Id);
            tab.NotifyPanelLayoutChanged();
            workspace.Tabs.Add(tab);
        }

        foreach (var candidate in workspace.Tabs)
        {
            candidate.IsActive = ReferenceEquals(candidate, tab);
        }

        typeof(RuntimeWorkspaceViewModel)
            .GetProperty(nameof(RuntimeWorkspaceViewModel.ActiveTab))!
            .GetSetMethod(nonPublic: true)!
            .Invoke(workspace, [tab]);

        return tab.ActivePanel as GitRuntimePanelViewModel
            ?? throw new InvalidOperationException(
                "The Git route did not activate its Git panel.");
    }

    private static void OpenRedisNewKeySheet(MainWindow window)
    {
        // A collection is the sheet's widest shape — rows, a remove per row and
        // the action that adds one — so that is what the capture shows.
        if (window.DataContext is MainWindowViewModel { RuntimeWorkspace: { } workspace }
            && workspace.Tabs
                .SelectMany(tab => tab.Panels)
                .OfType<RedisRuntimePanelViewModel>()
                .FirstOrDefault() is { } panel)
        {
            panel.NewKeyType = "hash";
            panel.NewKeyEntries[0].Field = "email";
            panel.NewKeyEntries[0].Value = "ops@asura.dev";
            panel.AddNewKeyEntry();
            panel.BeginCreateKey();
        }
    }

    // The inspector's views are a segmented control over a headless tab
    // host, so a capture chooses the segment, as a person would.
    private static void SelectKubernetesInspectorTab(MainWindow window, string view) =>
        SelectSegment(window, "InspectorSegments", view);

    private static void SelectSegment(MainWindow window, string controlName, string segment)
    {
        var segments = window.GetVisualDescendants().OfType<SegmentedControl>()
            .SingleOrDefault(control => string.Equals(control.Name, controlName, StringComparison.Ordinal))
            ?? throw new InvalidOperationException(
                $"The route wanted the '{controlName}' segmented control, which is not in the tree.");
        var index = segments.Items.OfType<RadioButton>().ToList()
            .FindIndex(item => string.Equals(AutomationProperties.GetName(item), segment, StringComparison.Ordinal));
        if (index < 0)
        {
            throw new InvalidOperationException(
                $"The '{controlName}' segmented control has no '{segment}' segment.");
        }

        segments.SelectedIndex = index;
    }

    private static void ShowKubernetesHelm(MainWindow window) =>
        window.GetVisualDescendants().OfType<Button>()
            .Single(button => string.Equals(AutomationProperties.GetName(button), KubernetesText.HelmReleasesTitle, StringComparison.Ordinal))
            .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    private static void ShowKubernetesHelmChange(MainWindow window)
    {
        ShowKubernetesHelm(window);
        Dispatcher.UIThread.RunJobs();
        SelectSegment(window, "HelmViewSegments", KubernetesText.ChangeReleaseTab);
    }

    private static void OpenKubernetesNamespaceSelector(MainWindow window)
    {
        var selector = window.GetVisualDescendants().OfType<Button>()
            .Single(control => string.Equals(control.Name, "NamespacePicker", StringComparison.Ordinal));
        if (selector.DataContext is not KubernetesRuntimePanelViewModel { NamespaceChoices.Count: >= 2 })
        {
            throw new InvalidOperationException("The Kubernetes namespace capture requires discovered fixture namespaces.");
        }

        selector.Flyout!.ShowAt(selector);
    }

    private static void SelectDockerReadmePreview(MainWindow window)
    {
        var files = window.GetVisualDescendants()
            .OfType<Asura.App.Views.RuntimePanels.FileRuntimePanelView>()
            .FirstOrDefault(view => view.IsEmbedded)
            ?.DataContext as FileRuntimePanelViewModel;
        if (files?.Entries.FirstOrDefault(entry => string.Equals(entry.Name, "README.md", StringComparison.Ordinal)) is { } readme)
        {
            files.SelectedEntry = readme;
            _ = files.PreviewSelectedAsync();
        }
    }

    private static void SelectFileViewerPreview(MainWindow window)
    {
        var panel = (window.DataContext as MainWindowViewModel)?
            .RuntimeWorkspace?
            .Tabs
            .SelectMany(tab => tab.Panels)
            .OfType<FileRuntimePanelViewModel>()
            .FirstOrDefault();
        if (panel?.Entries.FirstOrDefault(entry => string.Equals(
                entry.Name,
                "notes.md",
                StringComparison.Ordinal)) is not { } notes)
        {
            throw new InvalidOperationException(
                "The Files route could not select its sample document.");
        }

        panel.SelectedEntry = notes;
        Settle(panel.PreviewSelectedAsync());
    }

    /// <summary>
    /// Shows a modal editor off-screen, lets it settle, then renders it at its
    /// own arranged size so the capture reflects the dialog's real geometry.
    /// </summary>
    /// <summary>
    /// Writes a small real SQLite database by hand — the harness references no
    /// SQLite package of its own, and the file format's header plus a couple of
    /// tables is exactly what the viewer needs to be exercised honestly.
    /// </summary>
    private static void WriteSqliteProbe()
    {
        using var connection = new Microsoft.Data.Sqlite.SqliteConnection(
            $"Data Source={Program.SqliteProbePath}");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = """
            DROP TABLE IF EXISTS deployments;
            DROP TABLE IF EXISTS environments;
            CREATE TABLE deployments (
                id INTEGER PRIMARY KEY,
                service TEXT,
                region TEXT,
                status TEXT,
                deployed_at TEXT);
            INSERT INTO deployments VALUES
                (184, 'billing-api', 'eu-central-1', 'healthy', '2026-08-02T21:14:09Z'),
                (183, 'billing-api', 'us-east-1', 'healthy', '2026-08-02T21:12:44Z'),
                (182, 'checkout-web', 'eu-central-1', 'rolled-back', '2026-08-02T19:03:18Z'),
                (181, 'ledger-worker', 'eu-central-1', 'healthy', '2026-08-02T17:40:51Z');
            CREATE TABLE environments (name TEXT, tier TEXT);
            INSERT INTO environments VALUES ('production', 'tier-1'), ('staging', 'tier-2');
            CREATE VIEW IF NOT EXISTS recent_failures AS
                SELECT * FROM deployments WHERE status <> 'healthy';
            """;
        command.ExecuteNonQuery();
    }

    private static Window CreateDatabaseContextMenuProbe()
    {
        var viewer = new DatabaseRuntimePanelViewModel(
            PanelInstanceId.New(),
            "probe.db",
            new Asura.Databases.DatabasePanelClient(),
            "sqlite",
            Program.SqliteProbePath);
        var view = new Asura.App.Views.Components.DatabaseWorkspaceView
        {
            DataContext = viewer,
        };
        var prepared = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var window = new Window
        {
            Width = 920,
            Height = 620,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                Child = view,
            },
            Tag = prepared.Task,
        };
        window.Opened += async (_, _) =>
        {
            try
            {
                await viewer.ConnectAsync();
                var table = viewer.Tables.Single(item =>
                    string.Equals(
                        item.Descriptor.Name,
                        "deployments",
                        StringComparison.Ordinal));
                await viewer.PreviewTableAsync(table);
                window.UpdateLayout();

                var grid = window.GetVisualDescendants()
                    .OfType<DataGrid>()
                    .Single(control => string.Equals(
                        AutomationProperties.GetName(control),
                        DatabaseText.RowsGridName,
                        StringComparison.Ordinal));
                var row = viewer.ResultRows[0];
                var column = grid.Columns.Single(candidate =>
                    candidate.Tag is DatabaseResultColumnViewModel descriptor
                    && string.Equals(descriptor.Name, "service", StringComparison.Ordinal));
                grid.SelectedItem = row;
                grid.CurrentColumn = column;
                grid.ScrollIntoView(row, column);
                window.UpdateLayout();
                var cell = row.Cells[column.DisplayIndex];
                var cellContainer = grid.GetVisualDescendants()
                    .OfType<DataGridCell>()
                    .FirstOrDefault(candidate => candidate
                        .GetVisualDescendants()
                        .Any(descendant => ReferenceEquals(descendant.DataContext, cell)))
                    ?? throw new InvalidOperationException(
                        "The database context-menu probe did not realize its target cell.");
                cellContainer.RaiseEvent(new ContextRequestedEventArgs
                {
                    RoutedEvent = InputElement.ContextRequestedEvent,
                });
                window.UpdateLayout();
                if (grid.ContextMenu?.IsOpen != true)
                {
                    throw new InvalidOperationException(
                        "The database context-menu probe did not open the real grid menu.");
                }

                // The off-screen QA platform deliberately has no native save
                // picker, while a desktop app window does. Normalize that one
                // platform capability so the reference comparison captures the
                // ordinary enabled desktop state; export behavior is exercised
                // separately through the injected headless storage fixture.
                var export = grid.ContextMenu.Items
                    .OfType<MenuItem>()
                    .Single(item => string.Equals(
                        AutomationProperties.GetName(item),
                        DatabaseText.ExportPageName,
                        StringComparison.Ordinal));
                export.IsEnabled = true;

                prepared.SetResult();
            }
            catch (Exception exception)
            {
                prepared.SetException(exception);
            }
        };
        window.Closed += (_, _) => viewer.Dispose();
        return window;
    }

    private static Window CreateDatabaseInspectorEditProbe() =>
        CreatePreparedDatabaseProbe(
            width: 720,
            height: 560,
            async (window, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                viewer.SelectRow(viewer.ResultRows[0]);
                var field = viewer.SelectedRowFields.Single(candidate =>
                    string.Equals(candidate.Name, "service", StringComparison.Ordinal));
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                // Through the field's own Edit button, as a person starts it:
                // that is what hands the draft focus, and with it the ring
                // this capture is here to show.
                var edit = window.GetVisualDescendants()
                    .OfType<Button>()
                    .Single(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.InspectorEditFieldName("service"),
                        StringComparison.Ordinal));
                edit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                for (var attempt = 0; attempt < 50 && !field.IsEditing; attempt++)
                {
                    await Task.Delay(20);
                    Dispatcher.UIThread.RunJobs();
                }

                field.Draft = "checkout-web-eu — renamed through the inspector "
                    + "draft, applied with Cmd+Enter.";
                await Task.Delay(40);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var draft = window.GetVisualDescendants()
                    .OfType<Panel>()
                    .SingleOrDefault(candidate => candidate.Classes.Contains("InspectorDraft")
                        && candidate.IsEffectivelyVisible);
                if (!field.IsEditing
                    || draft is null
                    || TopLevel.GetTopLevel(window)?.FocusManager?.GetFocusedElement() is not Visual focused
                    || !focused.GetVisualAncestors().Contains(draft))
                {
                    throw new InvalidOperationException(
                        "The inspector field did not enter its editing state with its draft focused.");
                }
            });

    private static Window CreateDatabaseCellExpandProbe() =>
        CreatePreparedDatabaseProbe(
            width: 720,
            height: 560,
            async (window, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                var (grid, _, _) = SelectDatabaseProbeCell(window, viewer, "service");
                grid.BeginEdit();
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(80);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();

                // Focus lands inside the AvaloniaEdit text area; the expanded
                // editor is the CodeEditBox ancestor wearing the name.
                var focused = TopLevel.GetTopLevel(grid)?.FocusManager?.GetFocusedElement()
                    as Visual;
                var editor = (focused?.GetVisualAncestors()
                    .OfType<Asura.App.Views.Components.CodeEditBox>()
                    .FirstOrDefault(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.ExpandedCellEditorName,
                        StringComparison.Ordinal))) ?? throw new InvalidOperationException(
                        "Editing a text cell did not open and focus the expanded editor.");
                editor.Text = "How automakers are responding to the 25% car tariffs "
                    + "so far — a deliberately long value that wraps across the "
                    + "expanded editor's five-or-so lines.";
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            });

    // The editor is as wide as the grid it edits, up to its designed width.
    // At 920 points the grid beside the row inspector gives it the compact
    // width a narrow panel really has, under the designed width, with Cancel
    // and Apply on one line.
    private static Window CreateDatabaseCellEditorCompactProbe() =>
        CreateDatabaseCellEditorProbe(width: 920, stacked: false);

    // At 704 points the editor is narrower than the two English actions
    // even in SF Pro. Exercise the full-width stack with Apply first.
    private static Window CreateDatabaseCellEditorStackedProbe() =>
        CreateDatabaseCellEditorProbe(width: 704, stacked: true);

    private static Window CreateDatabaseCellEditorProbe(double width, bool stacked) =>
        CreatePreparedDatabaseProbe(
            width: width,
            height: 560,
            async (window, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                var (grid, row, column) = SelectDatabaseProbeCell(
                    window,
                    viewer,
                    "service");
                viewer.SetSelectedCellText(
                    column.DisplayIndex,
                    "How automakers are responding to the 25% car tariffs so far — "
                    + "a deliberately long value that wraps inside the compact editor.");
                OpenDatabaseProbeContextMenu(window, grid);
                var openCellEditor = grid.ContextMenu!.Items
                    .OfType<MenuItem>()
                    .Single(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.OpenCellEditorName,
                        StringComparison.Ordinal));
                grid.ContextMenu.Close();
                window.UpdateLayout();
                openCellEditor.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(80);
                Dispatcher.UIThread.RunJobs();

                if (TopLevel.GetTopLevel(grid)?.FocusManager?.GetFocusedElement() is not TextBox editor
                    || !string.Equals(
                        AutomationProperties.GetName(editor),
                        DatabaseText.CellEditorValueName("service"),
                        StringComparison.Ordinal))
                {
                    throw new InvalidOperationException(
                        "The compact database probe did not open the real cell editor.");
                }

                var popupHost = editor.GetVisualAncestors().Last();
                var presenter = popupHost.GetVisualDescendants()
                    .OfType<FlyoutPresenter>()
                    .Single();
                var dialog = popupHost.GetVisualDescendants()
                    .OfType<Grid>()
                    .Single(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.CellEditorDialogName,
                        StringComparison.Ordinal));
                var apply = presenter.GetVisualDescendants()
                    .OfType<Button>()
                    .Single(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.ApplyCellEditorName,
                        StringComparison.Ordinal));
                var cancel = presenter.GetVisualDescendants()
                    .OfType<Button>()
                    .Single(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.CloseCellEditorName,
                        StringComparison.Ordinal));
                if (!apply.IsEffectivelyVisible
                    || !cancel.IsEffectivelyVisible
                    || dialog.Bounds.Width > grid.Bounds.Width
                    || dialog.Bounds.Height > grid.Bounds.Height)
                {
                    throw new InvalidOperationException(
                        "The compact cell editor escaped the grid viewport or hid an action.");
                }

                // Centres, not tops: the default button's outset ring makes it
                // a point taller than Cancel beside it.
                var applyOrigin = apply.TranslatePoint(new Point(0, apply.Bounds.Height / 2), dialog);
                var cancelOrigin = cancel.TranslatePoint(new Point(0, cancel.Bounds.Height / 2), dialog);
                if (dialog.Bounds.Width >= 620
                    || applyOrigin is not { } applyAt
                    || cancelOrigin is not { } cancelAt)
                {
                    throw new InvalidOperationException(
                        "The compact cell editor is no longer compact "
                        + $"(editor {dialog.Bounds.Width:0} wide in a {grid.Bounds.Width:0}-point grid).");
                }

                // The narrow editor is sized for the English titles. Shorter
                // ones, as Korean's are, fit on one line there, and then one
                // line with neither title cut is the design.
                var onOneLine = Math.Abs(applyAt.Y - cancelAt.Y) <= 1;
                var uncut = apply.Bounds.Width >= apply.DesiredSize.Width - 1
                    && cancel.Bounds.Width >= cancel.DesiredSize.Width - 1
                    && cancelAt.X >= -1
                    && cancelAt.X + cancel.Bounds.Width <= applyAt.X + 1;
                var english = string.Equals(
                    System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
                    "en",
                    StringComparison.Ordinal);
                var laidOutAsDesigned = stacked
                    ? (applyAt.Y < cancelAt.Y - 1
                            && Math.Abs(apply.Bounds.Width - cancel.Bounds.Width) <= 1)
                        || (!english && onOneLine && uncut)
                    : onOneLine;
                if (!laidOutAsDesigned)
                {
                    throw new InvalidOperationException(
                        (stacked
                            ? "The narrow cell editor's actions did not stack at one width, Apply first "
                            : "The compact cell editor's actions left their one line ")
                        + $"(editor {dialog.Bounds.Width:0} wide in a {grid.Bounds.Width:0}-point grid; "
                        + $"Apply {apply.Bounds.Width:0} wide at {applyAt}, "
                        + $"Cancel {cancel.Bounds.Width:0} wide at {cancelAt}).");
                }
            });

    private static Window CreateDatabaseSortDescendingProbe() =>
        CreatePreparedDatabaseProbe(
            width: 920,
            height: 620,
            async (window, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                await viewer.ToggleTableSortAsync("service");
                await viewer.ToggleTableSortAsync("service");
                window.UpdateLayout();

                var grid = DatabaseProbeGrid(window);
                var descendingHeader = grid.GetVisualDescendants()
                    .OfType<Control>()
                    .SingleOrDefault(candidate => string.Equals(
                        AutomationProperties.GetName(candidate),
                        DatabaseText.SortHeaderName("descending", "service"),
                        StringComparison.Ordinal));
                if (descendingHeader is null
                    || viewer.ResultColumns.Single(column => string.Equals(column.Name, "service", StringComparison.Ordinal))
                        .SortDescending is not true)
                {
                    throw new InvalidOperationException(
                        "The database sort probe did not render the descending header state.");
                }
            });

    private static Window CreateDatabaseRawQueryContextMenuProbe() =>
        CreatePreparedDatabaseProbe(
            width: 920,
            height: 620,
            async (window, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                viewer.QueryText = """
                    SELECT id, service, region, status, deployed_at
                    FROM deployments
                    WHERE id >= 179
                    ORDER BY id DESC;
                    """;
                await viewer.RunQueryAsync();
                if (!viewer.CanMutateRows)
                {
                    throw new InvalidOperationException(
                        "The exact-provenance raw-query probe unexpectedly became read-only.");
                }

                var (grid, _, _) = SelectDatabaseProbeCell(window, viewer, "service");
                OpenDatabaseProbeContextMenu(window, grid);
                var mutationItems = new[]
                {
                    DatabaseText.PasteCellName,
                    DatabaseText.AddRowMenuName,
                    DatabaseText.DuplicateRowName,
                    DatabaseText.SetCellValueName,
                    DatabaseText.DeleteRowMenuName,
                };
                foreach (var automationName in mutationItems)
                {
                    var item = grid.ContextMenu!.Items
                        .OfType<MenuItem>()
                        .Single(candidate => string.Equals(
                            AutomationProperties.GetName(candidate),
                            automationName,
                            StringComparison.Ordinal));
                    if (!item.IsVisible || !item.IsEnabled)
                    {
                        throw new InvalidOperationException(
                            $"Raw-query action '{automationName}' was hidden or disabled.");
                    }
                }

                var export = grid.ContextMenu!.Items
                    .OfType<MenuItem>()
                    .Single(item => string.Equals(
                        AutomationProperties.GetName(item),
                        DatabaseText.ExportPageName,
                        StringComparison.Ordinal));
                export.IsEnabled = true;
            });

    private static Window CreateDatabaseCopyInsertProbe() =>
        CreatePreparedDatabaseProbe(
            width: 920,
            height: 620,
            async (_, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                viewer.SelectRow(viewer.ResultRows[0]);
                if (!viewer.CanCopySelectedRowAsInsert)
                {
                    throw new InvalidOperationException(
                        "The row inspector did not enable provider-aware INSERT copy.");
                }
            });

    private static Window CreateDatabasePaginationCountProbe() =>
        CreatePreparedDatabaseProbe(
            width: 920,
            height: 620,
            async (window, viewer, _) =>
            {
                await PreviewQaDeploymentTableAsync(viewer);
                window.UpdateLayout();
                var pageLimit = window.GetVisualDescendants()
                    .OfType<TextBox>()
                    .Single(control => string.Equals(
                        AutomationProperties.GetName(control),
                        DatabaseText.RowsPerPageName,
                        StringComparison.Ordinal));
                var total = window.GetVisualDescendants()
                    .OfType<TextBlock>()
                    .Single(control => string.Equals(
                        AutomationProperties.GetName(control),
                        DatabaseText.TotalRowsName,
                        StringComparison.Ordinal));
                var expectedTotal = viewer.TotalRowsText;
                if (!string.Equals(pageLimit.Text, "200"
, StringComparison.Ordinal) || !string.Equals(total.Text, expectedTotal
, StringComparison.Ordinal) || viewer.TotalRows <= 0)
                {
                    throw new InvalidOperationException(
                        $"The pager rendered '{pageLimit.Text} / {total.Text}' "
                        + $"instead of '200 / {expectedTotal}'.");
                }
            });

    private static Window CreatePreparedDatabaseProbe(
        double width,
        double height,
        Func<Window, DatabaseRuntimePanelViewModel,
            Asura.App.Views.Components.DatabaseWorkspaceView, Task> prepare)
    {
        var viewer = new DatabaseRuntimePanelViewModel(
            PanelInstanceId.New(),
            "deployments.db",
            new QaDatabasePanelClient(),
            "sqlite",
            "Data Source=:memory:");
        var view = new Asura.App.Views.Components.DatabaseWorkspaceView
        {
            DataContext = viewer,
        };
        var prepared = new TaskCompletionSource(
            TaskCreationOptions.RunContinuationsAsynchronously);
        var window = new Window
        {
            Width = width,
            Height = height,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                Child = view,
            },
            Tag = prepared.Task,
        };
        window.Opened += async (_, _) =>
        {
            try
            {
                await viewer.ConnectAsync();
                await prepare(window, viewer, view);
                window.UpdateLayout();
                prepared.SetResult();
            }
            catch (Exception exception)
            {
                prepared.SetException(exception);
            }
        };
        window.Closed += (_, _) => viewer.Dispose();
        return window;
    }

    /// <summary>
    /// The database workspace over the real SQLite probe, with its first
    /// table opened as a person opens one, so the sidebar shows which object
    /// the rows belong to. The window's tag is that opening.
    /// </summary>
    private static Window CreateSqliteProbeWindow(double width, double height)
    {
        var viewer = new DatabaseRuntimePanelViewModel(
            PanelInstanceId.New(),
            "probe.db",
            new Asura.Databases.DatabasePanelClient(),
            "sqlite",
            Program.SqliteProbePath);
        var prepared = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var window = new Window
        {
            Width = width,
            Height = height,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                Child = new Asura.App.Views.Components.DatabaseWorkspaceView { DataContext = viewer },
            },
            Tag = prepared.Task,
        };
        window.Opened += async (_, _) =>
        {
            try
            {
                await viewer.ConnectAsync();
                await viewer.PreviewTableAsync(viewer.Tables[0]);
                window.UpdateLayout();
                prepared.SetResult();
            }
            catch (Exception exception)
            {
                prepared.SetException(exception);
            }
        };
        window.Closed += (_, _) => viewer.Dispose();
        return window;
    }

    private static async Task PreviewQaDeploymentTableAsync(
        DatabaseRuntimePanelViewModel viewer)
    {
        var table = viewer.Tables.Single(item => string.Equals(
            item.Descriptor.Name,
            "deployments",
            StringComparison.Ordinal));
        await viewer.PreviewTableAsync(table);
    }

    private static DataGrid DatabaseProbeGrid(Window window) =>
        window.GetVisualDescendants()
            .OfType<DataGrid>()
            .Single(control => string.Equals(
                AutomationProperties.GetName(control),
                DatabaseText.RowsGridName,
                StringComparison.Ordinal));

    private static (DataGrid Grid, DatabaseResultRowViewModel Row, DataGridColumn Column)
        SelectDatabaseProbeCell(
            Window window,
            DatabaseRuntimePanelViewModel viewer,
            string columnName)
    {
        window.UpdateLayout();
        var grid = DatabaseProbeGrid(window);
        var row = viewer.ResultRows[0];
        var column = grid.Columns.Single(candidate =>
            candidate.Tag is DatabaseResultColumnViewModel descriptor
            && string.Equals(descriptor.Name, columnName, StringComparison.Ordinal));
        grid.SelectedItem = row;
        grid.CurrentColumn = column;
        grid.ScrollIntoView(row, column);
        Dispatcher.UIThread.RunJobs();
        if (!ReferenceEquals(viewer.SelectedRow, row))
        {
            viewer.SelectRow(row);
        }

        window.UpdateLayout();
        return (grid, row, column);
    }

    private static void OpenDatabaseProbeContextMenu(Window window, DataGrid grid)
    {
        grid.RaiseEvent(new ContextRequestedEventArgs
        {
            RoutedEvent = InputElement.ContextRequestedEvent,
        });
        window.UpdateLayout();
        if (grid.ContextMenu?.IsOpen != true)
        {
            throw new InvalidOperationException(
                "The database probe did not open the real grid context menu.");
        }
    }

    /// <summary>
    /// The zoomable picture viewer over the JPEG probe. The adjustment runs on
    /// the first real layout pass — before the view has bounds there is no
    /// "fitted" to zoom relative to.
    /// </summary>
    private static Window CreateZoomableImageProbe(
        Action<Asura.App.Views.Components.ZoomableImageView> adjust)
    {
        using var file = File.OpenRead(Program.JpegProbePath);
        var view = new Asura.App.Views.Components.ZoomableImageView
        {
            Margin = new Thickness(12),
            Source = Avalonia.Media.Imaging.Bitmap.DecodeToWidth(file, 2400),
        };

        var adjusted = false;
        view.LayoutUpdated += (_, _) =>
        {
            if (adjusted || view.Bounds.Width < 1)
            {
                return;
            }

            adjusted = true;
            adjust(view);
        };

        return new Window
        {
            Width = 460,
            Height = 340,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border { Classes = { "FloatingSidebar" }, Child = view },
        };
    }

    /// <summary>
    /// A real zip, written beside the captures and listed through the shipped
    /// reader — so the tree shown is one an archive actually produced.
    /// </summary>
    private static PreviewTreeViewModel CreateArchiveListing()
    {
        var path = Path.Combine(Program.OutputDirectory, "listing-probe.zip");
        using (var file = File.Create(path))
        using (var archive = new System.IO.Compression.ZipArchive(
                   file,
                   System.IO.Compression.ZipArchiveMode.Create))
        {
            foreach (var entry in new (string Name, string Content)[]
                     {
                         ("README.md", "# Release"),
                         ("bin/asura", new string('x', 4096)),
                         ("share/icons/app.png", new string('x', 12_288)),
                         ("share/locale/en.json", "{}"),
                     })
            {
                using var stream = archive.CreateEntry(entry.Name).Open();
                using var writer = new StreamWriter(stream);
                writer.Write(entry.Content);
            }
        }

        var entries = new Asura.Previews.ArchiveTableOfContents()
            .ReadAsync(
                Asura.Application.FilePreviewContent.FromLocalFile(path),
                Path.GetFileName(path),
                500,
                CancellationToken.None)
            .AsTask()
            .GetAwaiter()
            .GetResult()
            ?? throw new InvalidOperationException("The archive probe did not list.");
        return new PreviewTreeViewModel(
            PreviewTreeBuilder.FromPaths(entries),
            $"{entries.Count} files, "
                + ByteSize.Format(entries.Sum(entry => entry.Size ?? 0))
                + " unpacked");
    }

    /// <summary>
    /// Runs the dispatcher until a task the panel started on this thread has
    /// finished, so a capture can be set up from inside a route factory.
    /// </summary>
    private static void Settle(Task task)
    {
        var waited = TimeSpan.Zero;
        var step = TimeSpan.FromMilliseconds(5);
        while (!task.IsCompleted && waited < TimeSpan.FromSeconds(10))
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(step);
            waited += step;
        }

        Dispatcher.UIThread.RunJobs();
        if (task is { IsFaulted: true, Exception: { } failure })
        {
            throw failure;
        }
    }

    /// <summary>
    /// The shipped file panel, pointed at a directory of real sample files and
    /// asked to preview one of them. Nothing here is a mock: the provider reads
    /// the disk, the previewers claim by name, and the archive is listed by the
    /// same reader the product uses.
    /// </summary>
    private static FileRuntimePanelViewModel CreateSampleFilePanel()
    {
        var root = Path.Combine(Program.OutputDirectory, "preview-samples");
        Directory.CreateDirectory(root);
        // The real file when it is there: a synthetic sample proves nothing
        // about a document that behaves badly.
        var realNotes = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            "AGENTS.md");
        File.WriteAllText(
            Path.Combine(root, "notes.md"),
            File.Exists(realNotes) && string.Equals(Environment.GetEnvironmentVariable("QA_REAL_MARKDOWN"), "1"
, StringComparison.Ordinal) ? File.ReadAllText(realNotes)
                : QaData.MarkdownWithLongFence);
        File.WriteAllText(Path.Combine(root, "deployments.csv"), QaData.SampleCsv);
        File.WriteAllBytes(
            Path.Combine(root, "libasura.dylib"),
            [
                0xCF, 0xFA, 0xED, 0xFE,
                .. Enumerable.Range(0, 512 * 1024).Select(value => (byte)(value % 256)),
            ]);
        File.WriteAllText(
            Path.Combine(root, "settings.json"),
            """{"telemetry":{"enabled":false,"endpoint":"https://example.test"},"panels":[1,2,3]}""");
        var archivePath = Path.Combine(root, "release.zip");
        if (!File.Exists(archivePath))
        {
            using var file = File.Create(archivePath);
            using var archive = new System.IO.Compression.ZipArchive(
                file,
                System.IO.Compression.ZipArchiveMode.Create);
            foreach (var entry in new (string Name, string Content)[]
                     {
                         ("README.md", "# Release"),
                         ("bin/asura", new string('x', 4096)),
                         ("share/icons/app.png", new string('x', 12_288)),
                         ("share/locale/en.json", "{}"),
                     })
            {
                using var stream = archive.CreateEntry(entry.Name).Open();
                using var writer = new StreamWriter(stream);
                writer.Write(entry.Content);
            }
        }

        var sampleTimestamp = new DateTime(2026, 8, 20, 18, 15, 0, DateTimeKind.Utc);
        foreach (var samplePath in Directory.EnumerateFiles(root))
        {
            File.SetLastWriteTimeUtc(samplePath, sampleTimestamp);
        }

        var provider = Asura.Files.LocalFileProvider.CreateForCurrentPlatform(
            new Asura.Files.LocalFileProviderOptions(
                new Asura.Files.FileProviderProfileId("qa.files"),
                new Asura.Files.FileAuthority("local"),
                root));
        var client = new Asura.Files.FilePanelClient(
        [
            new Asura.Files.FileProviderRegistration(
                "Samples",
                FileProviderFamily.Posix,
                provider,
                new Asura.Files.FileLocation(
                    provider.ProfileId,
                    provider.Authority,
                    Asura.Files.FilePath.Root)),
        ]);

        var panel = new FileRuntimePanelViewModel(
            PanelInstanceId.New(),
            "Files",
            client,
            archiveReader: new Asura.Previews.ArchiveTableOfContents());
        // Pumped rather than blocked on: the panel finishes its work on this
        // very thread, so waiting on it here would wait forever.
        Settle(panel.Initialization);
        return panel;
    }

    private static Window CreateFilePanelProbe(
        string fileName,
        string? toggleId = null,
        double width = 900)
    {
        var panel = CreateSampleFilePanel();

        var view = new Asura.App.Views.RuntimePanels.FileRuntimePanelView
        {
            DataContext = panel,
        };

        // Selected after the view is bound and laid out, which is the order the
        // running app does it in. Selecting first hides a whole class of bug:
        // a binding that is only ever read once still looks right if the value
        // was already there when it was read.
        var selected = false;
        view.LayoutUpdated += (_, _) =>
        {
            if (selected || view.Bounds.Width < 1)
            {
                return;
            }

            selected = true;
            panel.SelectedEntry = panel.Entries.First(entry => string.Equals(entry.Name, fileName, StringComparison.Ordinal));
            Settle(panel.PreviewSelectedAsync());
            if (toggleId is not null)
            {
                panel.PreviewToggles.Single(toggle => string.Equals(toggle.Id, toggleId, StringComparison.Ordinal)).IsOn = true;
            }
        };

        return new Window
        {
            Width = width,
            Height = 620,
            CanResize = false,
            ShowInTaskbar = false,
            Content = view,
        };
    }

    /// <summary>
    /// The listing right-clicked for real: a right button pressed and released
    /// over a row, or over the space below the last one. Nothing here reaches
    /// into the view to open a menu — which menu opens is the panel's answer to
    /// where the press landed, and that is the part worth capturing.
    /// </summary>
    private static FilePanelLocation QaFileLocation(string name) => new(
        "qa.files",
        "local",
        new FilePanelAddress.Hierarchical(
            FilePanelPath.Root.Append(new FilePanelPathSegment(name))));

    private static Window CreateFileContextMenuProbe(bool onEntry)
    {
        var window = CreateFilePanelProbe("notes.md", width: 560);
        window.Opened += (_, _) => Dispatcher.UIThread.Post(
            () =>
            {
                var view = (Asura.App.Views.RuntimePanels.FileRuntimePanelView)
                    window.Content!;
                var target = onEntry
                    ? (Control)view.GetVisualDescendants()
                        .OfType<ListBoxItem>()
                        .First(item => item.DataContext is FileEntryViewModel
                        {
                            Name: "notes.md",
                        })
                    : view.GetVisualDescendants()
                        .OfType<ListBox>()
                        .First(list => list.IsVisible);
                // The space below the last row for the folder menu, the middle
                // of the row for the other.
                var inside = onEntry
                    ? new Point(target.Bounds.Width / 2, target.Bounds.Height / 2)
                    : new Point(target.Bounds.Width / 2, target.Bounds.Height - 40);
                var point = target.TranslatePoint(inside, window) ?? new Point(20, 20);
                Avalonia.Headless.HeadlessWindowExtensions.MouseDown(
                    window,
                    point,
                    MouseButton.Right);
                Avalonia.Headless.HeadlessWindowExtensions.MouseUp(
                    window,
                    point,
                    MouseButton.Right);
            },
            DispatcherPriority.Background);
        return window;
    }

    /// <summary>
    /// A file panel whose selected remote file is waiting to be downloaded,
    /// with Space raised on the file list exactly as the platform would deliver
    /// it. If the shortcut regresses to bubbling, the ListBox consumes the key
    /// and the capture still shows the waiting state.
    /// </summary>
    /// <summary>
    /// A monitor panel in a window of its own, with its real view model. The
    /// window's tag is the panel's start, which the capture waits for, so the
    /// charts and rows are on screen before the picture is taken.
    /// </summary>
    private static Window MonitorWindow<TPanel>((TPanel Panel, Task Started) monitor, double width, double height)
        where TPanel : RuntimePanelViewModel
    {
        Control view = monitor.Panel switch
        {
            StatisticsRuntimePanelViewModel => new Asura.App.Views.RuntimePanels.StatisticsRuntimePanelView(),
            ProcessMonitorRuntimePanelViewModel => new Asura.App.Views.RuntimePanels.ProcessMonitorRuntimePanelView(),
            _ => throw new ArgumentOutOfRangeException(nameof(monitor)),
        };
        view.DataContext = monitor.Panel;
        var window = new Window
        {
            Width = width,
            Height = height,
            CanResize = false,
            ShowInTaskbar = false,
            Content = view,
            Tag = monitor.Started,
        };
        window.Closed += (_, _) => monitor.Panel.Dispose();
        return window;
    }

    /// <summary>
    /// A preview in a window of its own. Its rows arrive a batch at a time,
    /// as they do in the panel; the window's tag is that fill, which the
    /// capture waits for, so the picture shows rows rather than an empty list.
    /// </summary>
    private static Window FilledPreviewWindow(Control preview, Task fill, double width, double height, double padding) => new()
    {
        Width = width,
        Height = height,
        CanResize = false,
        ShowInTaskbar = false,
        Tag = fill,
        Content = new Border
        {
            Classes = { "FloatingSidebar" },
            Padding = new Thickness(padding),
            Child = preview,
        },
    };

    private static Window CreateSpaceShortcutProbe()
    {
        // A row padded as the Files panel pads its rows, so the selection
        // plate the capture shows is the one a person sees.
        var list = new ListBox
        {
            ItemsSource = new[] { "payload.bin" },
            SelectedIndex = 0,
            Height = 90,
            Focusable = true,
            ItemTemplate = new FuncDataTemplate<string>(static (name, _) => new TextBlock
            {
                Margin = new Thickness(12, 6),
                Text = name,
            }),
        };
        var status = new TextBlock
        {
            Margin = new Thickness(12),
            Text = "waiting: space not delivered",
        };
        var panel = new Border
        {
            Classes = { "FloatingSidebar" },
            Child = new StackPanel { Children = { list, status } },
        };
        panel.AddHandler(
            InputElement.KeyDownEvent,
            (_, e) =>
            {
                if (e.Key == Key.Space && !e.Handled)
                {
                    e.Handled = true;
                    status.Text = "space reached the panel before the list";
                }
            },
            RoutingStrategies.Tunnel);

        var window = new Window
        {
            Width = 460,
            Height = 190,
            CanResize = false,
            ShowInTaskbar = false,
            Content = panel,
        };
        window.Opened += (_, _) =>
        {
            // The list has keyboard focus, as it does when a person presses
            // Space in it; a key raised at an unfocused list proves nothing.
            window.UpdateLayout();
            if (!list.Focus(NavigationMethod.Tab))
            {
                status.Text = "the list could not take focus";
                return;
            }

            list.RaiseEvent(new KeyEventArgs
            {
                RoutedEvent = InputElement.KeyDownEvent,
                Key = Key.Space,
                Source = list,
            });
        };
        return window;
    }

    /// <summary>
    /// Writes a small real TIFF: uncompressed RGB with a gradient, enough for
    /// the decoder to be exercised on an actual file of a format the drawing
    /// stack cannot open.
    /// </summary>
    private static void WriteTiffProbe()
    {
        using var image = new ImageMagick.MagickImage(
            new ImageMagick.MagickColor("#1A1A1A"),
            240,
            180);
        using var gradient = new ImageMagick.MagickImage(
            "gradient:#FF8400-#77D797",
            new ImageMagick.MagickReadSettings { Width = 240, Height = 180 });
        image.Composite(gradient, ImageMagick.CompositeOperator.Over);
        image.Format = ImageMagick.MagickFormat.Tiff;
        image.Write(Program.TiffProbePath);
    }

    /// <summary>
    /// Writes a real two-page PDF with visible text on each page, built by hand
    /// so the probe is exactly a PDF and nothing else.
    /// </summary>
    private static void WritePdfProbe()
    {
        const string firstPage =
            "BT /F1 26 Tf 60 700 Td (Asura preview) Tj ET\n"
            + "BT /F1 13 Tf 60 660 Td (Page one of two) Tj ET";
        const string secondPage = "BT /F1 26 Tf 60 700 Td (Second page) Tj ET";
        var objects = new List<string>
        {
            "<< /Type /Catalog /Pages 2 0 R >>",
            "<< /Type /Pages /Kids [3 0 R 4 0 R] /Count 2 >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] "
                + "/Resources << /Font << /F1 5 0 R >> >> /Contents 6 0 R >>",
            "<< /Type /Page /Parent 2 0 R /MediaBox [0 0 612 792] "
                + "/Resources << /Font << /F1 5 0 R >> >> /Contents 7 0 R >>",
            "<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica >>",
        };
        var builder = new System.Text.StringBuilder("%PDF-1.4\n");
        var offsets = new List<int>();
        for (var index = 0; index < objects.Count; index++)
        {
            offsets.Add(builder.Length);
            builder.Append(System.Globalization.CultureInfo.InvariantCulture, $"{index + 1} 0 obj\n{objects[index]}\nendobj\n");
        }

        foreach (var (number, content) in new[] { (6, firstPage), (7, secondPage) })
        {
            offsets.Add(builder.Length);
            builder.Append(System.Globalization.CultureInfo.InvariantCulture, $"{number} 0 obj\n<< /Length {content.Length} >>\nstream\n{content}\nendstream\nendobj\n");
        }

        var startXref = builder.Length;
        builder.Append(System.Globalization.CultureInfo.InvariantCulture, $"xref\n0 {offsets.Count + 1}\n0000000000 65535 f \n");
        foreach (var offset in offsets)
        {
            builder.Append(System.Globalization.CultureInfo.InvariantCulture, $"{offset:D10} 00000 n \n");
        }

        builder.Append(System.Globalization.CultureInfo.InvariantCulture, $"trailer\n<< /Size {offsets.Count + 1} /Root 1 0 R >>\nstartxref\n{startXref}\n%%EOF\n");
        File.WriteAllText(Program.PdfProbePath, builder.ToString());
    }

    /// <summary>
    /// The PDF probe rendered by PDFium, behind the same platform guard the
    /// composition uses: the route table is static, so the check has to live
    /// where the engine is actually touched.
    /// </summary>
    private static Window CreatePdfProbeWindow()
    {
        // The positive form is the shape the platform analyzer understands.
        if (OperatingSystem.IsWindows() || OperatingSystem.IsMacOS() || OperatingSystem.IsLinux())
        {
            return RenderPdfProbeWindow();
        }

        throw new PlatformNotSupportedException(
            "PDFium ships binaries for the desktop platforms only.");
    }

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    [System.Runtime.Versioning.SupportedOSPlatform("macOS")]
    [System.Runtime.Versioning.SupportedOSPlatform("linux")]
    private static Window RenderPdfProbeWindow()
    {
        var renderer = new Asura.Previews.PdfiumPreviewRenderer();
        var page = renderer
            .RenderPageAsync(
                Asura.Application.FilePreviewContent.FromLocalFile(Program.PdfProbePath),
                0,
                700,
                CancellationToken.None)
            .AsTask()
            .GetAwaiter()
            .GetResult()
            ?? throw new InvalidOperationException("The PDF probe did not render.");
        using var stream = new MemoryStream(page.PngBytes.ToArray(), writable: false);
        return new Window
        {
            Width = 480,
            Height = 640,
            CanResize = false,
            ShowInTaskbar = false,
            Content = new Border
            {
                Classes = { "FloatingSidebar" },
                Padding = new Thickness(10),
                Child = new StackPanel
                {
                    Spacing = 8,
                    Children =
                    {
                        // Through the same viewer the panel uses, so a page is
                        // fitted, zoomable and turnable like any other picture.
                        new Asura.App.Views.Components.ZoomableImageView
                        {
                            Source = new Avalonia.Media.Imaging.Bitmap(stream),
                            Height = 520,
                        },
                        new TextBlock
                        {
                            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
                            Text = $"Page {page.PageNumber} of {page.PageCount}",
                        },
                    },
                },
            },
        };
    }

    /// <summary>
    /// Writes a JPEG comfortably larger than the 256 KB bounded preview read,
    /// so the capture proves the panel reads the file rather than its head.
    /// </summary>
    private static void WriteJpegProbe()
    {
        using var image = new ImageMagick.MagickImage(
            "gradient:#FF8400-#1A1A1A",
            new ImageMagick.MagickReadSettings { Width = 2200, Height = 1500 });
        image.AddNoise(ImageMagick.NoiseType.Gaussian);
        image.Quality = 92;
        image.Format = ImageMagick.MagickFormat.Jpeg;
        image.Write(Program.JpegProbePath);
    }

    /// <summary>
    /// Renders a window's content at its whole height. At 200% and 250% text
    /// the gallery is taller than any screen, and the system holds a window
    /// to the screen, so a capture of the window was the top of the page
    /// only. The content is laid out at the window's width and its own
    /// height, over the window's background, and rendered whole.
    /// </summary>
    private static void RenderWholeHeight(Window window, string path)
    {
        if (window.Content is not Control content)
        {
            throw new InvalidOperationException("The window has no content to render.");
        }

        var width = window.Bounds.Width;
        window.Content = null;
        var page = new Border { Background = window.Background, Child = content };
        window.Content = page;
        window.UpdateLayout();
        page.Measure(new Size(width, double.PositiveInfinity));
        var height = Math.Ceiling(page.DesiredSize.Height);
        page.Arrange(new Rect(0, 0, width, height));
        using var bitmap = new RenderTargetBitmap(
            new PixelSize((int)Math.Ceiling(width), (int)height),
            new Vector(96, 96));
        bitmap.Render(page);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);
    }

    private static async Task CaptureDialogAsync(string name, Window dialog)
    {
        dialog.WindowStartupLocation = WindowStartupLocation.Manual;
        dialog.Position = new PixelPoint(-4000, -4000);
        dialog.ShowInTaskbar = false;
        dialog.Show();
        if (dialog.Tag is Task preparation)
        {
            await preparation.WaitAsync(TimeSpan.FromSeconds(10));
        }

        await Task.Delay(260);
        Dispatcher.UIThread.RunJobs();
        dialog.UpdateLayout();
        await Task.Delay(140);

        // A "-2x" suffix renders at Retina density, so glyph-placement issues
        // that only appear under fractional-scale pixel snapping are capturable.
        var scale = name.EndsWith("-2x", StringComparison.Ordinal)
                ? 2
                : 1;
        Control captureTarget = dialog;
        ContextMenu? contextMenu = null;
        if (name.StartsWith("database-context-menu", StringComparison.Ordinal))
        {
            var grid = dialog.GetVisualDescendants()
                .OfType<DataGrid>()
                .Single(control => string.Equals(
                    AutomationProperties.GetName(control),
                    DatabaseText.RowsGridName,
                    StringComparison.Ordinal));
            contextMenu = grid.ContextMenu
                ?? throw new InvalidOperationException("The database grid context menu is missing.");
            if (!contextMenu.IsOpen)
            {
                throw new InvalidOperationException("The database grid context menu did not open.");
            }

            captureTarget = contextMenu;
        }

        FreezeNondeterministicPresentation(captureTarget);
        var width = (int)Math.Ceiling(Math.Max(captureTarget.Bounds.Width, 1)) * scale;
        var height = (int)Math.Ceiling(Math.Max(captureTarget.Bounds.Height, 1)) * scale;
        var path = Path.Combine(Program.OutputDirectory, $"{name}.png");
        QaLayoutAudit.Record(name, captureTarget);
        using var bitmap = new RenderTargetBitmap(
            new PixelSize(width, height),
            new Vector(96 * scale, 96 * scale));
        bitmap.Render(captureTarget);
        bitmap.Save(path, PngBitmapEncoderOptions.Default);

        contextMenu?.Close();
        dialog.Close();
        Console.WriteLine($"CAPTURE {name} -> {path} ({width}x{height})");
    }

    private static async Task CaptureAllAsync(
        IClassicDesktopStyleApplicationLifetime desktop,
        MainWindow window,
        MainWindowViewModel viewModel)
    {
        var exitCode = 0;
        try
        {
            Directory.CreateDirectory(Program.OutputDirectory);
            if (Program.IsWebsiteExport)
            {
                WebsiteScreenshotExport.WriteChromeMask(Program.OutputDirectory);
            }
            if (!Program.IsWebsiteExport)
            {
                WriteSqliteProbe();
                WriteTiffProbe();
                WritePdfProbe();
                WriteJpegProbe();
            }
            await Task.Delay(800);

            var requested = Program.RequestedRoutes;
            var availableRoutes = Program.IsWebsiteExport
                ? [.. Routes.Where(route => WebsiteScreenshotExport.IncludesRoute(route.Name))]
                : Routes;
            var selected = requested.Length == 0
                ? availableRoutes
                : [.. availableRoutes.Where(route => requested.Contains(route.Name))];
            var selectedDialogs = Program.IsWebsiteExport
                ? []
                : requested.Length == 0
                    ? Dialogs
                    : [.. Dialogs.Where(dialog => requested.Contains(dialog.Name))];

            if (selected.Length == 0 && selectedDialogs.Length == 0)
            {
                var known = availableRoutes.Select(route => route.Name).Concat(
                    Program.IsWebsiteExport
                        ? []
                        : Dialogs.Select(dialog => dialog.Name));
                throw new InvalidOperationException(
                    $"No route matched. Known routes: {string.Join(", ", known)}");
            }

            var failures = new List<(string Name, Exception Error)>();
            foreach (var route in selected)
            {
                try
                {
                    await CaptureRouteAsync(route, window, viewModel);
                }
                catch (Exception ex)
                {
                    failures.Add((route.Name, ex));
                    Console.Error.WriteLine($"FAILED {route.Name}: {ex}");
                    CloseWindowsLeftOpen(desktop, window, viewModel);
                }
            }

            foreach (var dialog in selectedDialogs)
            {
                var dialogTheme = dialog.Theme ?? ThemePreference.Default;
                ApplyTheme(Program.IsWebsiteExport
                    ? WebsiteScreenshotExport.NormalizeTheme(dialogTheme)
                    : dialogTheme);
                try
                {
                    await CaptureDialogAsync(dialog.Name, dialog.Create());
                }
                catch (Exception ex)
                {
                    failures.Add((dialog.Name, ex));
                    Console.Error.WriteLine($"FAILED {dialog.Name}: {ex}");
                    CloseWindowsLeftOpen(desktop, window, viewModel);
                }
            }

            ApplyTheme(ThemePreference.Default);

            // One broken route is reported with the rest captured, rather than
            // costing every route after it. The run still fails, and a baseline
            // is neither verified nor approved over a matrix with holes in it.
            if (failures.Count > 0)
            {
                exitCode = 1;
                Console.Error.WriteLine(
                    $"FAILED {failures.Count} of {selected.Length + selectedDialogs.Length} routes:");
                foreach (var (name, error) in failures)
                {
                    Console.Error.WriteLine($"  {name}: {error.GetType().Name}: {error.Message}");
                }
            }
            else
            {
                QaLayoutAudit.Write(Program.OutputDirectory);
            }

            if (failures.Count == 0 && Program.BaselineMode != DesignQaBaselineMode.None)
            {
                DesignQaBaseline.Process(
                    Program.BaselineMode,
                    Program.OutputDirectory,
                    Program.BaselinePath,
                    Program.RequestedRoutes);
            }
        }
        catch (Exception ex)
        {
            exitCode = 1;
            Console.Error.WriteLine($"FAILED {ex}");
        }
        finally
        {
            viewModel.Dispose();
            viewModel.Credentials?.Dispose();
            desktop.Shutdown(exitCode);
        }
    }

    /// <summary>
    /// After a route failed partway: anything it opened beside the main window
    /// — a dialog, Settings, an editor window — goes, so the next route starts
    /// from the main window alone.
    /// </summary>
    private static void CloseWindowsLeftOpen(
        IClassicDesktopStyleApplicationLifetime desktop,
        MainWindow window,
        MainWindowViewModel viewModel)
    {
        try
        {
            UndoRouteSideEffects();
            viewModel.DismissWorkspaceEditor();
            viewModel.DismissLayoutDesigner();
            viewModel.CloseOverlay();
            SettingsWindow.Current?.CloseForHost();
            foreach (var open in desktop.Windows.Where(candidate => !ReferenceEquals(candidate, window)).ToArray())
            {
                open.Close();
            }

            Dispatcher.UIThread.RunJobs();
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"WARNING could not tidy up after a failed route: {ex.Message}");
        }
    }

    private static async Task CaptureRouteAsync(
        RouteCapture route,
        MainWindow window,
        MainWindowViewModel viewModel)
    {
        var routeTheme = route.Theme ?? ThemePreference.Default;
        ApplyTheme(
            Program.IsWebsiteExport
                ? WebsiteScreenshotExport.NormalizeTheme(routeTheme)
                : routeTheme,
            route.HighContrast);
        if (Program.IsWebsiteExport)
        {
            await ResetWebsiteRouteStateAsync(viewModel, window);
        }
        UndoRouteSideEffects();
        ClearWorkspaceAgentActivity(viewModel);
        // The sample agent conversation belongs to the one route that asks
        // for it. Resetting first keeps that route from leaking a connected
        // agent into whatever is captured after it, whatever the order.
        AgentProfiles.Reset();
        AgentRuntime.Reset();
        Files.Reset();
        // The sample drag ghost belongs to the one route that shows it;
        // without this it floats over every capture that follows.
        window.HideDragGhost();
        // Likewise flyouts a route clicked open — the transfer manager
        // otherwise floats over every capture after its own.
        foreach (var popup in window.GetVisualDescendants()
                     .OfType<Avalonia.Controls.Primitives.Popup>()
                     .Where(popup => popup.IsOpen))
        {
            popup.Close();
        }

        // A button's flyout hosts outside the window's visual tree, so
        // the sweep above never sees it. Left open, it light-dismisses
        // the next route's first click and that route silently captures
        // a screen nothing was done to.
        foreach (var button in window.GetVisualDescendants().OfType<Button>())
        {
            button.Flyout?.Hide();
        }

        // And an editor a route left with unsaved changes, which refuses
        // to be navigated away from — correctly, in the product, and
        // ruinously here: every later route would capture the one before
        // it and report nothing wrong.
        viewModel.DismissWorkspaceEditor();
        viewModel.DismissLayoutDesigner();
        viewModel.CloseOverlay();
        // Settings is a window of its own; one a route opened closes
        // before the next route, or every later capture would wear it.
        SettingsWindow.Current?.CloseForHost();
        Dispatcher.UIThread.RunJobs();
        if (viewModel.IsAgentPanelVisible)
        {
            viewModel.ToggleAgentPanel();
        }

        route.Apply(viewModel);
        // A light, large, minimum or high-contrast variant shows the same data as the route it varies.
        var credentials = route.Name;
        foreach (var variant in new[] { "-light", "-large", "-minimum", "-contrast" })
        {
            credentials = credentials.Replace(variant, string.Empty, StringComparison.Ordinal);
        }

        var single = credentials is "workspace-credential-single";
        var browser = single || credentials is "workspace-credential-picker" or "workspace-credential-review" or "workspace-credential-find" or "workspace-credential-idle";
        var quick = credentials is "workspace-credential-pin" or "workspace-credential-touch" or "workspace-credential-group";
        var vault = quick || credentials is "workspace-credential-vault" or "workspace-credential-locked" or "workspace-credential-quick"
            or "workspace-credential-sources" or "workspace-credential-inline" or "workspace-credential-matched";
        if (browser || vault || credentials is "workspace-credential-bitwarden" or "workspace-credential-code" or "workspace-credential-first" or "workspace-credential-filled")
        {
            await PrepareCredentialBrowserAsync(viewModel, single, credentials is "workspace-credential-review");
        }

        if (browser || vault || credentials is "workspace-credential-library" or "workspace-credential-store" or "workspace-credential-delete" or "workspace-credential-details" or "workspace-credential-menu")
        {
            s_undoAfterRoute.Add(CredentialLibrary.Reset);
            await QaCredentialLibrary.PopulateAsync(viewModel.Credentials!,
                viewModel.CredentialWorkspace ?? throw new InvalidOperationException("A saved workspace is required."), single, vault);
            if (quick)
            {
                var stores = viewModel.Credentials!;
                var workspace = viewModel.CredentialWorkspace;
                if (credentials is "workspace-credential-group")
                {
                    var team = (await stores.ListStoresAsync(workspace, CancellationToken.None))!.Single();
                    _ = await stores.AddStoreAsync(workspace, true, "Personal", team.Provider, team.Source, CancellationToken.None);
                }
                foreach (var store in (await stores.ListStoresAsync(workspace, CancellationToken.None))!)
                {
                    using var password = SecretMaterial.CopyFrom("synthetic"u8);
                    using var authentication = await stores.DiscoverAsync(workspace, store,
                        new(CredentialFieldProvider.Bitwarden, store.Source, string.Empty) { Browse = true },
                        password, null, null, CancellationToken.None);
                    using var pin = credentials is "workspace-credential-pin" ? SecretMaterial.CopyFrom("183976"u8) : null;
                    var method = pin is null ? QuickUnlockMethod.Biometric : QuickUnlockMethod.Pin;
                    if (!await stores.EnableQuickUnlockAsync(workspace, store, authentication, method, pin, CancellationToken.None))
                    {
                        throw new InvalidOperationException("Could not prepare quick unlock.");
                    }
                    s_undoAfterRoute.Add(() => stores.ForgetQuickUnlock(workspace, store));
                }
            }
        }

        MaterializeCurrentPresentation(window, viewModel);
        if (Program.IsWebsiteExport
            && route.Name.StartsWith("workspace-agent", StringComparison.Ordinal)
            && viewModel.IsAgentPanelVisible
            && !viewModel.IsAgentPanelDocked)
        {
            // Floating panels use a separate platform surface, which a
            // window-only bitmap cannot capture. Dock the same live
            // panel for website artwork so its actual state is visible.
            await viewModel.ToggleAgentPanelPinAsync(CancellationToken.None);
        }
        await Task.Delay(220);
        Dispatcher.UIThread.RunJobs();
        window.UpdateLayout();
        await Task.Delay(120);

        // A route captures the window its surface is shown in: the Settings
        // window for a settings route or an editor, which Settings shows,
        // else the main window.
        Window? SecondaryWindow() => route.Dialog is not null
            ? null
            : viewModel.IsSettingsVisible ? SettingsWindow.Current : null;
        var secondaryWindow = SecondaryWindow();
        Window captureRoot = secondaryWindow ?? window;
        // The product's App.ApplyToWindow marks every window it reaches with
        // the high-contrast class; republishing the resources here does not,
        // so a window of its own is marked as a dialog is below.
        void MarkHighContrast(Window? target)
        {
            if (route.HighContrast && target is not null && !target.Classes.Contains("high-contrast"))
            {
                target.Classes.Add("high-contrast");
            }
        }

        MarkHighContrast(secondaryWindow);

        if (route.FocusFirst is { } focusTarget)
        {
            var control = captureRoot.GetVisualDescendants()
                .OfType<Control>()
                .FirstOrDefault(candidate =>
                    string.Equals(candidate.Name, focusTarget, StringComparison.Ordinal)
                    || string.Equals(
                        AutomationProperties.GetName(candidate),
                        focusTarget,
                        StringComparison.Ordinal))
                ?? throw new InvalidOperationException(
                    $"The route wanted to focus '{focusTarget}', which is not in the tree.");
            if (!control.Focus(NavigationMethod.Tab))
            {
                throw new InvalidOperationException(
                    $"The route could not focus '{focusTarget}', so its focus "
                    + "indicator cannot be accepted.");
            }

            await Task.Delay(140);
            Dispatcher.UIThread.RunJobs();
            if (!control.IsFocused)
            {
                throw new InvalidOperationException(
                    $"The route lost focus from '{focusTarget}' before capture.");
            }
        }

        if (route.ClickFirst is { } clickTarget)
        {
            bool Named(Control candidate) =>
                string.Equals(AutomationProperties.GetName(candidate), clickTarget, StringComparison.Ordinal);

            // A disclosure is opened the way its header's click opens it.
            if (captureRoot.GetVisualDescendants().OfType<Expander>().FirstOrDefault(Named) is { } disclosure)
            {
                disclosure.IsExpanded = true;
            }
            else
            {
                var button = captureRoot.GetVisualDescendants().OfType<Button>().FirstOrDefault(Named)
                    ?? throw new InvalidOperationException(
                        $"The route wanted to click '{clickTarget}', which is not in the tree.");
                // A segment or a radio button is chosen by checking it: a raised
                // Click event alone never toggles one, which left a route that
                // "clicked" Compact density capturing the page unchanged.
                if (button is Avalonia.Controls.Primitives.ToggleButton toggle)
                {
                    toggle.IsChecked = toggle is RadioButton || toggle.IsChecked != true;
                }
                else
                {
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                }
            }

            // Long enough for debounced effects of the click — the
            // appearance page coalesces edits for 220 ms before the
            // theme commit re-publishes the resources.
            await Task.Delay(500);
            Dispatcher.UIThread.RunJobs();
            captureRoot.UpdateLayout();
        }

        // A secondary window is captured at its own size; a route that asks
        // for more height gets it, so a long page or editor is reviewable
        // whole.
        // Website artwork frames the main window at its one size and shows a
        // window of its own (Settings, an editor) floating over it at the size
        // a person would give it, which for Settings is wider than its default.
        int CaptureWidth() => Program.IsWebsiteExport
            ? secondaryWindow switch
            {
                SettingsWindow => WebsiteScreenshotExport.SettingsWidth,
                not null => (int)secondaryWindow.Width,
                null => WebsiteScreenshotExport.LogicalWidth,
            }
            : secondaryWindow is SettingsWindow
                ? SettingsCaptureWidth
                : secondaryWindow is not null
                    ? (int)secondaryWindow.Width
                    : route.Width;
        int CaptureHeight() => Program.IsWebsiteExport
            ? secondaryWindow switch
            {
                SettingsWindow => WebsiteScreenshotExport.SettingsHeight,
                not null when route.Height != DefaultCaptureHeight =>
                    Math.Min(route.Height, WebsiteScreenshotExport.MaxFloatingHeight),
                not null => (int)secondaryWindow.Height,
                null => WebsiteScreenshotExport.LogicalHeight,
            }
            : secondaryWindow is not null && route.Height == DefaultCaptureHeight
                ? secondaryWindow is SettingsWindow
                    ? SettingsCaptureHeight
                    : (int)secondaryWindow.Height
                : route.Height;
        var captureWidth = CaptureWidth();
        var captureHeight = CaptureHeight();
        async Task SizeCaptureRootAsync()
        {
            if (captureRoot is SettingsWindow settings)
            {
                // Settings keeps one frame, at most nine tenths of the screen.
                // A capture takes the frame the route asks for, so a long page
                // can be reviewed whole rather than cut at the headless
                // screen's edge.
                settings.SizeToContent = SizeToContent.Manual;
                settings.MaxHeight = double.PositiveInfinity;
            }

            if (captureRoot.Width != captureWidth || captureRoot.Height != captureHeight)
            {
                captureRoot.Width = captureWidth;
                captureRoot.Height = captureHeight;
                await Task.Delay(200);
                Dispatcher.UIThread.RunJobs();
                captureRoot.UpdateLayout();
                await Task.Delay(120);
            }
        }

        await SizeCaptureRootAsync();

        if (route.PrepareCapture is { } prepareCapture)
        {
            prepareCapture(window);
            // Long enough for what the preparation set moving to settle: the
            // rail tile's close action opens over 0.15 s and its hover wash
            // fades in over 0.12 s, and a 140 ms wait caught both mid-way.
            await Task.Delay(320);
            Dispatcher.UIThread.RunJobs();

            // What the route did may have replaced the window its surface is
            // in — switching the workspace being edited reopens the editor.
            if (SecondaryWindow() is { } replacement && !ReferenceEquals(replacement, secondaryWindow))
            {
                secondaryWindow = replacement;
                captureRoot = replacement;
                MarkHighContrast(replacement);
                captureWidth = CaptureWidth();
                captureHeight = CaptureHeight();
                await SizeCaptureRootAsync();
            }

            captureRoot.UpdateLayout();
        }

        // The main window always settles, since a dialog route's previews
        // live there; a surface in a window of its own settles as well.
        await SettleDeferredPresentationAsync(window);
        if (!ReferenceEquals(captureRoot, window))
        {
            await SettleDeferredPresentationAsync(captureRoot);
        }

        FreezeNondeterministicPresentation(captureRoot);

        var path = Path.Combine(Program.OutputDirectory, $"{route.Name}.png");

        // A dialog is a window of its own, so it is rendered as one. It
        // is shown rather than shown modally: ShowDialog does not return
        // until the dialog closes, and nothing here would close it.
        if (route.Dialog is { } openDialog)
        {
            var dialog = openDialog(viewModel);
            if (route.HighContrast)
            {
                dialog.Classes.Add("high-contrast");
            }

            dialog.Show(window);
            await Task.Delay(220);
            Dispatcher.UIThread.RunJobs();
            dialog.UpdateLayout();
            await Task.Delay(120);
            FreezeNondeterministicPresentation(dialog);
            QaLayoutAudit.Record(route.Name, dialog);
            if (Program.IsWebsiteExport)
            {
                WebsiteScreenshotExport.WriteDialogFrame(window, dialog, path);
            }
            else if (route.Name.StartsWith("design-system-scale", StringComparison.Ordinal))
            {
                RenderWholeHeight(dialog, path);
            }
            else
            {
                using var dialogBitmap = new RenderTargetBitmap(
                    new PixelSize((int)dialog.Width, (int)dialog.Height),
                    new Vector(96, 96));
                dialogBitmap.Render(dialog);
                dialogBitmap.Save(path, PngBitmapEncoderOptions.Default);
            }

            dialog.Close();
            Dispatcher.UIThread.RunJobs();
            Console.WriteLine($"CAPTURE {route.Name} -> {path}");
            return;
        }

        if (Program.IsWebsiteExport)
        {
            if (secondaryWindow is not null)
            {
                WebsiteScreenshotExport.WriteDialogFrame(window, secondaryWindow, path);
            }
            else
            {
                WebsiteScreenshotExport.WriteFrame(window, path);
            }

            Console.WriteLine($"CAPTURE {route.Name} -> {path}");
            return;
        }

        QaLayoutAudit.Record(route.Name, captureRoot);
        var bitmapSize = new PixelSize(captureWidth, captureHeight);
        var bitmapDpi = new Vector(96, 96);
        using (var bitmap = new RenderTargetBitmap(bitmapSize, bitmapDpi))
        {
            bitmap.Render(captureRoot);
            bitmap.Save(path, PngBitmapEncoderOptions.Default);
        }

        Console.WriteLine($"CAPTURE {route.Name} -> {path}");

        // The workspace route again at Retina density: the rail and panel
        // chrome are the surfaces users judge at 2x, so pixel snapping
        // there must be reviewable at the density they actually see.
        if (!Program.IsWebsiteExport
            && string.Equals(route.Name, "workspace", StringComparison.Ordinal))
        {
            var retinaPath = Path.Combine(Program.OutputDirectory, "workspace-2x.png");
            using var retina = new RenderTargetBitmap(
                new PixelSize(route.Width * 2, route.Height * 2),
                new Vector(192, 192));
            retina.Render(window);
            retina.Save(retinaPath, PngBitmapEncoderOptions.Default);
            Console.WriteLine($"CAPTURE workspace-2x -> {retinaPath}");
        }
    }

    private static void MaterializeCurrentPresentation(
        MainWindow window,
        MainWindowViewModel viewModel)
    {
        if (viewModel.IsSettingsVisible)
        {
            InvokeMaterializer(window, "EnsureSettingsRoute");
        }

        // The command palette is the one overlay left in the main window; the
        // workspace editor and the Layout Designer open in Settings, as they
        // do when a person opens them.
        if (viewModel.Overlay == ShellOverlay.CommandPalette)
        {
            InvokeMaterializer(window, "EnsureCommandPaletteOverlay");
        }

        if (viewModel.IsDefinitionEditorVisible)
        {
            InvokeMaterializer(window, "PresentWorkspaceEditorAsync");
        }

        if (viewModel.IsLayoutDesignerVisible)
        {
            InvokeMaterializer(window, "PresentLayoutDesignerAsync");
        }
    }

    private static void InvokeMaterializer(MainWindow window, string methodName)
    {
        var method = typeof(MainWindow).GetMethod(
            methodName,
            BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException(
                $"The extracted presentation resource has no '{methodName}' materializer.");
        _ = method.Invoke(window, null);
    }

    private static async Task SettleDeferredPresentationAsync(Window window)
    {
        const int maximumAttempts = 400;
        const int requiredStablePasses = 4;
        var stablePasses = 0;
        for (var attempt = 0; attempt < maximumAttempts; attempt++)
        {
            // Give background-priority collection synchronization and
            // renderer continuations a chance to materialize before deciding
            // that a route has no deferred work.
            await Task.Delay(25);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            var visibleMarkdown = window.GetVisualDescendants()
                .OfType<MarkdownPreviewView>()
                .Where(preview => preview.IsEffectivelyVisible
                    && !string.IsNullOrEmpty(preview.Text))
                .ToArray();
            var visibleCode = window.GetVisualDescendants()
                .OfType<CodePreviewView>()
                .Where(preview => preview.IsEffectivelyVisible)
                .ToArray();
            if (visibleMarkdown.All(preview => preview.IsPresentationReady)
                && visibleCode.All(preview => preview.IsPresentationReady))
            {
                stablePasses++;
                if (stablePasses >= requiredStablePasses)
                {
                    Dispatcher.UIThread.RunJobs();
                    window.UpdateLayout();
                    return;
                }
            }
            else
            {
                stablePasses = 0;
            }
        }

        throw new InvalidOperationException(
            "The design QA route did not finish and settle deferred presentation within 10 seconds.");
    }

    private static void FreezeNondeterministicPresentation(Visual root)
    {
        foreach (var progress in root.GetVisualDescendants().OfType<ProgressBar>())
        {
            if (!progress.IsIndeterminate)
            {
                continue;
            }

            progress.IsIndeterminate = false;
            progress.Value = 65;
        }

        foreach (var control in root.GetVisualDescendants().OfType<Control>())
        {
            if (control.Classes.Remove("PanelAgentGlow"))
            {
                control.Opacity = 1;
            }

            if (control.Classes.Contains("AgentActivityPulse")
                || control.Classes.Contains("AgentToolbarActivityPulse"))
            {
                control.Classes.Remove("running");
                control.Opacity = 1;
            }

            if (control.Classes.Remove("PanelAgentActivity"))
            {
                control.Opacity = 1;
            }

            if (control.Classes.Contains("PanelNotificationPulse"))
            {
                control.IsVisible = false;
            }
        }

        Dispatcher.UIThread.RunJobs();
        if (root is Control layoutRoot)
        {
            layoutRoot.UpdateLayout();
        }
    }
}
