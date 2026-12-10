using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Exclr8Cef;

namespace Asura.Browser;

internal sealed partial class CefBrowserView
{
    private void OnContextMenu(object? sender, ContextMenuEventArgs args)
    {
        if (_disposed || _contentPolicy != CefBrowserContentPolicy.Ordinary)
        {
            return;
        }

        if (BrowserAddress.TryParse(args.LinkUrl, out var link))
        {
            args.InsertCommand(1, BrowserText.ContextOpenLinkInNewPanel, () =>
            {
                RequestNewTab(link.Value.AbsoluteUri, true, BrowserOpenTarget.NewPanel);
                return Task.CompletedTask;
            });
            args.InsertCommand(2, BrowserText.ContextCopyLinkAddress, () => CopyAddressAsync(args.LinkUrl));
        }

        if (BrowserAddress.TryParse(args.SourceUrl, out var image))
        {
            args.InsertCommand(0, BrowserText.ContextOpenImageInNewTab, () =>
            {
                RequestNewTab(image.Value.AbsoluteUri, true);
                return Task.CompletedTask;
            });
            args.InsertCommand(1, BrowserText.ContextCopyImageAddress, () => CopyAddressAsync(args.SourceUrl));
        }

        args.InsertCommand(args.Items.Count, BrowserText.ContextDeveloperTools, () =>
        {
            if (!_disposed)
            {
                _ = OpenDeveloperTools();
            }
            return Task.CompletedTask;
        });
    }

    private async Task CopyAddressAsync(string address)
    {
        if (!_disposed && TopLevel.GetTopLevel(_view)?.Clipboard is { } clipboard)
        {
            await clipboard.SetTextAsync(address);
        }
    }
}
