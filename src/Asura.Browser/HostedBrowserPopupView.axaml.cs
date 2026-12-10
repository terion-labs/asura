using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;

namespace Asura.Browser;

internal sealed partial class HostedBrowserPopupView : UserControl
{
    public HostedBrowserPopupView(Control browserContent)
    {
        InitializeComponent();
        OriginText.Text = BrowserText.PopupOrigin("about:blank");
        BrowserContent.Content = browserContent;
        CloseButton.Click += (_, _) => CloseRequested?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? CloseRequested;

    public void SetAddress(string url)
    {
        var address = BrowserAddress.TryParse(url, out var parsed) ? parsed : BrowserAddress.Blank;
        OriginText.Text = BrowserText.PopupOrigin(address == BrowserAddress.Blank
            ? "about:blank"
            : address.Value.GetLeftPart(UriPartial.Authority));
        ToolTip.SetTip(OriginText, address.Value.AbsoluteUri);
    }
}
