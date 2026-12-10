using Asura.Core.Vocabulary;

namespace Asura.App;

public sealed record DefinitionBundleExportReceipt(
    string Path,
    int DefinitionCount,
    DateTimeOffset ExportedAt,
    int ReconnectRequiredDatabasePanelCount = 0)
{
    public string? Warning => ReconnectRequiredDatabasePanelCount == 0 ? null
        : ShellText.DefinitionExportReconnectWarning(ReconnectRequiredDatabasePanelCount);
}
