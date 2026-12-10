using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Data.Converters;

namespace Asura.App.Converters;

/// <summary>Git panel text that puts a bound value into a vocabulary message.</summary>
public static class GitTextConverters
{
    /// <summary>"Connection · production-api" in the Git panel footer.</summary>
    public static IValueConverter ConnectionFooter { get; } =
        new FuncValueConverter<string?, string?>(name => name is null ? null : GitText.PanelFooterConnection(name));

    /// <summary>"· git as deploy" in the Git panel footer.</summary>
    public static IValueConverter GitUserFooter { get; } =
        new FuncValueConverter<string?, string?>(user => user is null ? null : GitText.PanelFooterGitUser(user));

    /// <summary>Subtitle of the hosting accounts dialog, naming where credentials are kept.</summary>
    public static string HostingSubtitle => GitText.HostingSubtitle(PlatformTerms.SecretStore);
}
