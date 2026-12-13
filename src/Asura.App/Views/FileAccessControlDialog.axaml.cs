using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;

namespace Asura.App.Views;

/// <summary>
/// Who can read or change one item. Closes with the change to send, or with
/// nothing — closing without changing anything is not a write.
/// </summary>
public sealed partial class FileAccessControlDialog : DialogWindow
{
    private readonly string? _itemName;

    public FileAccessControlDialog()
    {
        InitializeComponent();
    }

    public FileAccessControlDialog(FileAccessControlEditorViewModel editor)
        : this()
    {
        ArgumentNullException.ThrowIfNull(editor);
        DataContext = editor;
        // The header names what is being changed; the window is titled with
        // the same words.
        var shell = this.FindControl<DialogShell>("Shell")!;
        _itemName = editor.ItemName;
        shell.Title = FilesText.PermissionsTitle(editor.ItemName);
        shell.TemplateApplied += OnShellTemplateApplied;
    }

    // The title is the sentence and the item's name. A long name in a
    // language whose words around it are longer ran the title off the
    // window, so it is the name that gives way, losing its middle the way
    // Finder shortens a file name, and the words stay whole. The full
    // title is the header's tooltip and stays the window's title.
    private void OnShellTemplateApplied(object? sender, TemplateAppliedEventArgs e)
    {
        _ = sender;
        if (e.NameScope.Find<TextBlock>("PART_Title") is { Parent: Control band } title)
        {
            band.SizeChanged += (_, args) => FitTitle(title, args.NewSize.Width);
        }
    }

    private void FitTitle(TextBlock title, double available)
    {
        if (_itemName is not { Length: > 1 } name || available <= 0)
        {
            return;
        }

        var full = FilesText.PermissionsTitle(name);
        var typeface = new Avalonia.Media.Typeface(title.FontFamily, title.FontStyle, title.FontWeight, title.FontStretch);
        var fitted = full;
        if (NaturalWidth(full) > available)
        {
            // The most of the name that still fits, found by halving.
            var (low, high) = (0, name.Length - 1);
            while (low < high)
            {
                var kept = (low + high + 1) / 2;
                if (NaturalWidth(Shortened(kept)) <= available)
                {
                    low = kept;
                }
                else
                {
                    high = kept - 1;
                }
            }

            fitted = Shortened(low);
        }

        title.SetCurrentValue(TextBlock.TextProperty, fitted);
        ToolTip.SetTip(title, string.Equals(fitted, full, StringComparison.Ordinal) ? null : full);

        string Shortened(int kept)
        {
            var head = (kept + 1) / 2;
            return FilesText.PermissionsTitle(string.Concat(name.AsSpan(0, head), "…", name.AsSpan(name.Length - (kept - head))));
        }

        double NaturalWidth(string text)
        {
            using var layout = new Avalonia.Media.TextFormatting.TextLayout(
                text,
                typeface,
                title.FontSize,
                title.Foreground,
                textWrapping: Avalonia.Media.TextWrapping.NoWrap);
            return layout.WidthIncludingTrailingWhitespace;
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(null);
    }

    private void OnApplyClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close((DataContext as FileAccessControlEditorViewModel)?.BuildRequest());
    }
}
