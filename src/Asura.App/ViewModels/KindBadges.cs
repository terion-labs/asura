using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// The badge text for a kind, in the interface's own register: sentence case,
/// with real acronyms kept as acronyms. Every view that labels a connection,
/// panel, or file provider reads from here, so a kind is never spelled two
/// ways — which is exactly what uppercasing enum names at each call site did.
/// </summary>
internal static class KindBadges
{
    public static string Connection(ConnectionKind kind) => kind switch
    {
        ConnectionKind.Local => ShellText.KindBadgeLocal,
        ConnectionKind.Ssh => "SSH",
        ConnectionKind.Docker => "Docker",
        ConnectionKind.Wsl => "WSL",
        _ => kind.ToString(),
    };

    /// <summary>
    /// A profile whose preferred panel is Git reads as a Git connection —
    /// matching the "Git · …" group it was created under — rather than as
    /// the terminal endpoint it happens to run on.
    /// </summary>
    public static string Connection(ConnectionProfile profile) =>
        profile.PreferredPanel == PanelKind.Git
            ? profile.ConnectionKind == ConnectionKind.Ssh ? "Git · SSH" : "Git"
            : Connection(profile.ConnectionKind);

    /// <summary>A panel type reads as the noun every other screen uses.</summary>
    public static string Panel(PanelKind kind) => kind == PanelKind.Placeholder
        ? ShellText.KindBadgeNewPanel
        : PanelTypes.Name(kind);

    public static string Panel(ScreenPanelKind kind) => PanelTypes.Name(kind);

    public static string FileProvider(FileProviderKind kind) => kind switch
    {
        FileProviderKind.Local => ShellText.KindBadgeLocal,
        FileProviderKind.S3 => "S3",
        FileProviderKind.Sftp => "SFTP",
        FileProviderKind.Ftp => "FTP/FTPS",
        FileProviderKind.Smb => "SMB",
        FileProviderKind.WebDav => "WebDAV",
        _ => kind.ToString(),
    };
}
