using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.App.Views.Components;
using Asura.Application;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Asura.App.Views.RuntimePanels;

public sealed partial class BrowserRuntimePanelView : UserControl
{
    private const string BlankAddressPlaceholder = "about:blank";
    private BrowserRuntimePanelViewModel? _historyPanel;
    private readonly StackPanel _overflowActions = new() { Orientation = Avalonia.Layout.Orientation.Horizontal };

    public BrowserRuntimePanelView()
    {
        InitializeComponent();
        AddHandler(
            KeyDownEvent,
            OnPanelKeyDown,
            RoutingStrategies.Tunnel,
            handledEventsToo: true);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        DismissHistory();
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        _historyPanel?.HideHistory();
        _historyPanel?.PropertyChanged -= OnPanelPropertyChanged;

        _historyPanel = DataContext as BrowserRuntimePanelViewModel;
        _historyPanel?.PropertyChanged += OnPanelPropertyChanged;

        ShowRouteState();
        base.OnDataContextChanged(e);
    }

    private void OnPanelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        _ = sender;
        if (e.PropertyName is null or nameof(BrowserRuntimePanelViewModel.HasRouteError))
        {
            ShowRouteState();
        }
    }

    /// <summary>
    /// A browser that couldn't start is "Unavailable" in the footer and the
    /// status mark, not "Waiting" for a start that won't come.
    /// </summary>
    private void ShowRouteState()
    {
        if (_historyPanel is { HasRouteError: true })
        {
            RuntimeBrowser.ShowUnavailable();
        }
    }

    public event EventHandler<KeyEventArgs>? AddressKeyDown;

    public event EventHandler<RoutedEventArgs>? BackRequested;

    public event EventHandler<BrowserStateChangedEventArgs>? BrowserStateChanged;

    public event EventHandler<RoutedEventArgs>? CloseRequested;

    public event EventHandler<PanelConnectionSelectedEventArgs>? ConnectionSelected;

    public event EventHandler<RoutedEventArgs>? DeveloperToolsRequested;

    public event EventHandler<RoutedEventArgs>? OpenInSystemBrowserRequested;

    public event EventHandler<RoutedEventArgs>? NewConnectionRequested;

    /// <summary>
    /// Splitting places an empty panel beside this one; what it becomes is chosen
    /// there rather than in a modal over the window.
    /// </summary>
    public event EventHandler<PanelSplitOrientation>? SplitRequested;

    public event EventHandler<RoutedEventArgs>? ForwardRequested;

    public event EventHandler<RoutedEventArgs>? ReloadRequested;

    public event EventHandler<RoutedEventArgs>? StopRequested;

    private void OnBrowserHeaderSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // Move the original controls, keeping their live bindings and handlers.
        var compact = e.NewSize.Width < 392;
        BrowserHeader.Classes.Set("compact", compact);
        foreach (var button in new[] { BrowserBackButton, BrowserForwardButton, BrowserCredentialsButton, BrowserFindButton, BrowserExternalButton, BrowserToolsButton })
        {
            var destination = compact ? (Panel)_overflowActions : BrowserHeader;
            if (button.Parent is Panel current && current != destination)
            {
                current.Children.Remove(button);
                var index = compact
                    ? destination.Children.Count
                    : destination.Children.Count(child => Grid.GetColumn(child) < Grid.GetColumn(button));
                destination.Children.Insert(index, button);
            }
        }

        BrowserChrome.HeaderOverflowContent = compact ? _overflowActions : null;
        BrowserOverflowButton.IsVisible = compact && !BrowserChrome.IsHeaderCondensed;
    }

    private void OnBrowserOverflowClick(object? sender, RoutedEventArgs e)
    {
        BrowserChrome.ToggleHeaderOverflow(BrowserOverflowButton);
        e.Handled = true;
    }

    /// <summary>
    /// Browser actions are raised with the presentation host as the sender.
    ///
    /// They used to be resolved from the row's data context, which meant the row
    /// had to point at the host — and that broke Close, which the shell resolves
    /// from the same context but needs to be the panel. One context cannot answer
    /// two questions; naming the host is how the view says which it means.
    /// </summary>
    private void OnAddressKeyDown(object? sender, KeyEventArgs e)
    {
        _ = sender;
        if (e.Key is Key.Down or Key.Up && HistoryPopup.IsOpen)
        {
            var count = HistoryList.ItemCount;
            if (count > 0)
            {
                HistoryList.SelectedIndex = Math.Clamp(
                    HistoryList.SelectedIndex + (e.Key == Key.Down ? 1 : -1), 0, count - 1);
                HistoryList.ScrollIntoView(HistoryList.SelectedItem!);
            }
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Escape)
        {
            DismissHistory();
            e.Handled = true;
            return;
        }
        if (e.Key == Key.Enter)
        {
            if (HistoryPopup.IsOpen && HistoryList.SelectedItem is BrowserHistorySuggestion entry)
            {
                RuntimeBrowser.AddressText = entry.Address;
            }
            DismissHistory();
        }
        AddressKeyDown?.Invoke(RuntimeBrowser, e);
    }

    private void OnAddressGotFocus(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is TextBox addressBox)
        {
            addressBox.PlaceholderText = null;
            _historyPanel?.ShowHistory(string.Empty);
        }
    }

    private void OnAddressLostFocus(object? sender, RoutedEventArgs e)
    {
        _ = e;
        if (sender is TextBox addressBox)
        {
            addressBox.PlaceholderText = BlankAddressPlaceholder;
            _historyPanel?.CancelHistorySearch();
        }
    }

    private void OnAddressTextChanged(object? sender, TextChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        if (AddressBox.IsFocused)
        {
            _historyPanel?.ShowHistory(AddressBox.Text ?? string.Empty);
        }
    }

    private void DismissHistory()
    {
        _historyPanel?.HideHistory();
        HistoryPopup.IsOpen = false;
        HistoryList.SelectedIndex = -1;
    }

    private void OnHistoryEntryTapped(object? sender, TappedEventArgs e)
    {
        _ = e;
        if (sender is Control { DataContext: BrowserHistorySuggestion entry })
        {
            RuntimeBrowser.AddressText = entry.Address;
            DismissHistory();
            AddressKeyDown?.Invoke(RuntimeBrowser, new KeyEventArgs { Key = Key.Enter });
        }
    }

    private void OnHistoryPopupOpened(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        HistorySurface.Width = Math.Min(
            Math.Clamp(AddressBox.Bounds.Width, 360, 560),
            Math.Max(0, Bounds.Width - 16));
    }

    private void OnClearHistoryClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        DismissHistory();
        if (DataContext is BrowserRuntimePanelViewModel panel)
        {
            _ = panel.ClearHistoryAsync(CancellationToken.None);
        }
    }

    private void OnBackClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        BackRequested?.Invoke(RuntimeBrowser, e);
    }

    private void OnBrowserStateChanged(
        object? sender,
        BrowserStateChangedEventArgs e) =>
        BrowserStateChanged?.Invoke(sender, e);

    private void OnCloseClick(object? sender, RoutedEventArgs e) =>
        CloseRequested?.Invoke(sender, e);

    private void OnConnectionSelected(
        object? sender,
        PanelConnectionSelectedEventArgs e) =>
        ConnectionSelected?.Invoke(this, e);

    private void OnNewConnectionRequested(object? sender, RoutedEventArgs e) =>
        NewConnectionRequested?.Invoke(this, e);

    private void OnSplitRequested(object? sender, PanelSplitOrientation orientation) =>
        SplitRequested?.Invoke(sender, orientation);

    private void OnForwardClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        ForwardRequested?.Invoke(RuntimeBrowser, e);
    }

    private void OnCredentialsClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        e.Handled = true;
        WorkspaceView.RequestCredentials(this, BrowserCredentialsButton);
    }

    private void OnDeveloperToolsClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        DeveloperToolsRequested?.Invoke(RuntimeBrowser, e);
    }

    private void OnOpenInSystemBrowserClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        OpenInSystemBrowserRequested?.Invoke(RuntimeBrowser, e);
    }

    private void OnReloadClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        // A browser that couldn't start has no page to reload: Reload is
        // how it tries again.
        if (DataContext is BrowserRuntimePanelViewModel { HasRouteError: true })
        {
            OnRetryBrowserClick(sender, e);
            return;
        }

        ReloadRequested?.Invoke(RuntimeBrowser, e);
    }

    private void OnRetryBrowserClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        e.Handled = true;
        (DataContext as BrowserRuntimePanelViewModel)?.TryAgain();
    }

    private void OnStopClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        StopRequested?.Invoke(RuntimeBrowser, e);
    }

    private void OnPanelKeyDown(object? sender, KeyEventArgs e)
    {
        _ = sender;
        var findModifier = OperatingSystem.IsMacOS()
            ? KeyModifiers.Meta
            : KeyModifiers.Control;
        if (e.Key == Key.F && e.KeyModifiers.HasFlag(findModifier))
        {
            OpenFind();
            e.Handled = true;
        }
        else if (!OperatingSystem.IsMacOS()
            && ((e.Key == Key.R && e.KeyModifiers == KeyModifiers.Control)
                || (e.Key == Key.F5 && e.KeyModifiers == KeyModifiers.None)))
        {
            // On macOS the menu bar's Reload Page takes Command-R; elsewhere
            // the panel answers a browser's own keys.
            OnReloadClick(this, new RoutedEventArgs());
            e.Handled = true;
        }
        else if (e.Key == Key.Escape
            && RuntimeBrowser.IsFindVisible
            && !SearchField.ClaimsEscape(e))
        {
            // A query in the find field is cleared by the field first; the
            // next Escape closes the bar.
            RuntimeBrowser.CloseFind();
            e.Handled = true;
        }
    }

    private void OnFindClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        OpenFind();
    }

    private void OpenFind()
    {
        RuntimeBrowser.OpenFind();
        FindBox.Focus();
        FindBox.SelectAll();
    }

    private void OnFindTextChanged(object? sender, TextChangedEventArgs e)
    {
        _ = e;
        if (sender is TextBox textBox)
        {
            RuntimeBrowser.UpdateFind(textBox.Text);
        }
    }

    private void OnFindBoxKeyDown(object? sender, KeyEventArgs e)
    {
        _ = sender;
        if (e.Key == Key.Enter)
        {
            RuntimeBrowser.FindNext(
                e.KeyModifiers.HasFlag(KeyModifiers.Shift)
                    ? BrowserFindDirection.Previous
                    : BrowserFindDirection.Next);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            RuntimeBrowser.CloseFind();
            e.Handled = true;
        }
    }

    private void OnFindPreviousClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        RuntimeBrowser.FindNext(BrowserFindDirection.Previous);
    }

    private void OnFindNextClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        RuntimeBrowser.FindNext(BrowserFindDirection.Next);
    }

    private void OnCloseFindClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        RuntimeBrowser.CloseFind();
    }

    private void OnDismissProductNoticeClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        RuntimeBrowser.DismissProductNotice();
    }

    private void OnProductActionClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        _ = RuntimeBrowser.PerformProductActionAsync().AsTask();
    }
}
