using Asura.App.Controls;
using Asura.Application;
using Avalonia.Data.Converters;

namespace Asura.App.Views;

/// <summary>
/// The transfer card's state chips. A chip that was always green said
/// "done" about a transfer that had failed or not started; the tone now
/// follows the state. It reads the state itself, not the chip's words, which
/// follow the language.
/// </summary>
public sealed partial class WorkspaceView
{
    public static IValueConverter TransferStateTone { get; } =
        new FuncValueConverter<FilePanelTransferState, SurfaceTone>(state => state switch
        {
            FilePanelTransferState.Completed => SurfaceTone.Success,
            FilePanelTransferState.Failed => SurfaceTone.Danger,
            _ => SurfaceTone.Default,
        });
}
