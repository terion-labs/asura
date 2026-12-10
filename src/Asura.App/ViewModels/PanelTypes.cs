using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

/// <summary>
/// One noun and one sentence per panel type, used wherever a type is offered.
///
/// The launcher said "New terminal", "File Viewer" and "Process monitor" in
/// one grid; the Add Panel chooser said "Terminal", "Files" and "Processes";
/// the palette grouped "Create · files" beside "Create · Docker"; Settings
/// offered "File viewer". Each screen had written its own copy. The launcher,
/// the chooser, the palette and Settings read them from here instead. The
/// words come from the vocabulary; <see cref="PanelTypeNames"/> keeps the
/// English nouns the agent runtime uses.
/// </summary>
public static class PanelTypes
{
    public static string Terminal => ShellText.PanelTypeTerminal;
    public static string TerminalDescription => ShellText.PanelTypeTerminalDescription;

    public static string Browser => ShellText.PanelTypeBrowser;
    public static string BrowserDescription => ShellText.PanelTypeBrowserDescription;

    public static string Files => ShellText.PanelTypeFiles;
    public static string FilesDescription => ShellText.PanelTypeFilesDescription;

    public static string Processes => ShellText.PanelTypeProcesses;
    public static string ProcessesDescription => ShellText.PanelTypeProcessesDescription;

    public static string Statistics => ShellText.PanelTypeStatistics;
    public static string StatisticsDescription => ShellText.PanelTypeStatisticsDescription;

    public static string Database => ShellText.PanelTypeDatabase;
    public static string DatabaseDescription => ShellText.PanelTypeDatabaseDescription;

    public const string Docker = PanelTypeNames.Docker;
    public static string DockerDescription => ShellText.PanelTypeDockerDescription;

    public const string Kubernetes = PanelTypeNames.Kubernetes;
    public static string KubernetesDescription => ShellText.PanelTypeKubernetesDescription;

    public const string Git = PanelTypeNames.Git;
    public static string GitDescription => ShellText.PanelTypeGitDescription;

    /// <summary>The noun for a panel type, as every screen names it.</summary>
    public static string Name(PanelKind kind) => kind switch
    {
        PanelKind.Terminal => Terminal,
        PanelKind.Browser => Browser,
        PanelKind.FileViewer => Files,
        PanelKind.Statistics => Statistics,
        PanelKind.ProcessMonitor => Processes,
        PanelKind.DatabaseViewer => Database,
        PanelKind.Docker => Docker,
        PanelKind.Kubernetes => Kubernetes,
        PanelKind.Git => Git,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Name(ScreenPanelKind kind) => kind switch
    {
        ScreenPanelKind.Terminal => Terminal,
        ScreenPanelKind.Browser => Browser,
        ScreenPanelKind.FileViewer => Files,
        ScreenPanelKind.Statistics => Statistics,
        ScreenPanelKind.ProcessMonitor => Processes,
        ScreenPanelKind.DatabaseViewer => Database,
        ScreenPanelKind.Docker => Docker,
        ScreenPanelKind.Kubernetes => Kubernetes,
        ScreenPanelKind.Git => Git,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Description(PanelKind kind) => kind switch
    {
        PanelKind.Terminal => TerminalDescription,
        PanelKind.Browser => BrowserDescription,
        PanelKind.FileViewer => FilesDescription,
        PanelKind.Statistics => StatisticsDescription,
        PanelKind.ProcessMonitor => ProcessesDescription,
        PanelKind.DatabaseViewer => DatabaseDescription,
        PanelKind.Docker => DockerDescription,
        PanelKind.Kubernetes => KubernetesDescription,
        PanelKind.Git => GitDescription,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static Symbol Icon(PanelKind kind) => kind switch
    {
        PanelKind.Terminal => Symbol.WindowConsole,
        PanelKind.Browser => Symbol.Globe,
        PanelKind.FileViewer => Symbol.Folder,
        PanelKind.Statistics => Symbol.PulseSquare,
        PanelKind.ProcessMonitor => Symbol.Gauge,
        PanelKind.DatabaseViewer => Symbol.Database,
        PanelKind.Docker => Symbol.Box,
        PanelKind.Kubernetes => Symbol.Grid,
        PanelKind.Git => Symbol.BranchFork,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static Symbol Icon(ScreenPanelKind kind) => kind switch
    {
        ScreenPanelKind.Terminal => Icon(PanelKind.Terminal),
        ScreenPanelKind.Browser => Icon(PanelKind.Browser),
        ScreenPanelKind.FileViewer => Icon(PanelKind.FileViewer),
        ScreenPanelKind.Statistics => Icon(PanelKind.Statistics),
        ScreenPanelKind.ProcessMonitor => Icon(PanelKind.ProcessMonitor),
        ScreenPanelKind.DatabaseViewer => Icon(PanelKind.DatabaseViewer),
        ScreenPanelKind.Docker => Icon(PanelKind.Docker),
        ScreenPanelKind.Kubernetes => Icon(PanelKind.Kubernetes),
        ScreenPanelKind.Git => Icon(PanelKind.Git),
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };
}
