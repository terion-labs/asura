using System.ComponentModel;
using Asura.Application;
using Asura.Core;

namespace Asura.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    internal WorkspaceCredentials? Credentials { get; }
    internal IPostgresCredentialTest? PostgresTest { get; }

    internal bool CanShowCredentials => IsWorkspaceCanvasVisible && !ApplicationSecurityEditor.IsLocked
        && !HasRunningAgent && AgentChat?.IsBusy != true && ActivePanel?.IsAgentActive != true;

    internal bool HasDirectCredentialRoute =>
        RuntimeWorkspace is { IsolationBinding: null } workspace && !WorkspaceUsesIsolation(workspace.Id)
        && WorkspaceNetwork.IsDirect && WorkspaceRuntimeServicesFor(workspace.Id) is { } services
        && services.NetworkRoute == WorkspaceNetworkRoute.Direct && services.NetworkEgress == WorkspaceNetworkEgress.Direct;

    public bool CanTestCredential(DatabaseRuntimePanelViewModel panel) => CredentialTestTarget(panel) is not null;

    internal PostgresCredentialTarget? CredentialTestTarget(DatabaseRuntimePanelViewModel panel) =>
        CanShowCredentials && ReferenceEquals(ActivePanel, panel) && HasDirectCredentialRoute
        && PostgresTest is { } test && panel.GetCredentialTarget(test) is { } target
        && (target.Profile.OwnerWorkspaceId is null || target.Profile.OwnerWorkspaceId == FrontWorkspaceDefinitionId)
        && DatabaseConnectionOptions.Contains(target.Profile) ? target : null;

    internal WorkspaceId? CredentialWorkspace => FrontWorkspaceDefinitionId;
}

/// <summary>
/// One opening of the drawer. A change of authority invalidates it permanently, including
/// when a user switches away and back while the operating system is asking for permission.
/// </summary>
internal sealed class CredentialPanelRequest : IDisposable
{
    private readonly MainWindowViewModel _host;
    private readonly RuntimeWorkspaceViewModel? _workspace;
    private readonly RuntimeTabViewModel? _tab;
    private readonly RuntimePanelViewModel? _panel;
    private readonly IBrowserCredentialTarget? _browser;
    private readonly PostgresCredentialTarget? _database;
    private readonly WorkspaceNetworkControlViewModel _network;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly List<INotifyPropertyChanged> _sources = [];
    private bool _disposed;

    public CredentialPanelRequest(MainWindowViewModel host)
    {
        _host = host;
        _workspace = host.RuntimeWorkspace;
        _tab = _workspace?.ActiveTab;
        _panel = host.ActivePanel;
        _network = host.WorkspaceNetwork;
        Owner = host.CredentialWorkspace;
        Token = _lifetime.Token;
        if (_panel is BrowserRuntimePanelViewModel { HasRouteError: false, IsLocalCredentialTarget: true } browser
            && host.HasDirectCredentialRoute)
        {
            Destination = CredentialDestination.Website(browser.CurrentAddress.Value.AbsoluteUri);
            _browser = browser.RendererView?.Renderer as IBrowserCredentialTarget;
        }
        else if (_panel is DatabaseRuntimePanelViewModel db && host.CredentialTestTarget(db) is { } target)
        {
            _database = target;
            Destination = new(FormattableString.Invariant($"{target.Host}:{target.Port}"), target.Profile.Id.Value,
                target.Database, target.Username);
        }

        Watch(host);
        Watch(host.AgentChat);
        Watch(host.ApplicationSecurityEditor);
        Watch(_workspace);
        Watch(_tab);
        Watch(_panel);
        Watch(_network);
    }

    public event EventHandler? Invalidated;

    public WorkspaceId? Owner { get; }
    public CredentialDestination? Destination { get; }
    public CancellationToken Token { get; }
    public bool CanUse => Destination is not null && (_browser is not null || _database is not null);
    public bool IsCurrent => !Token.IsCancellationRequested && _host.CanShowCredentials
        && ReferenceEquals(_host.RuntimeWorkspace, _workspace) && ReferenceEquals(_workspace?.ActiveTab, _tab)
        && ReferenceEquals(_host.ActivePanel, _panel) && _host.CredentialWorkspace == Owner
        && ReferenceEquals(_host.WorkspaceNetwork, _network)
        && (Destination is null || _host.HasDirectCredentialRoute
            && _panel is { IsVisibleInLayout: true, IsCollapsed: false } && TargetMatches());

    public bool FormUnavailable { get; private set; }

    /// <summary>The page already holds another username, so nothing was filled.</summary>
    public bool AccountMismatch { get; private set; }

    public Task<BrowserCredentialActions?> InspectAsync() =>
        IsCurrent && _browser is not null && Destination is not null
            ? _browser.InspectCredentialFormAsync(new Uri(Destination.Authority), Token)
            : Task.FromResult<BrowserCredentialActions?>(null);

    public async Task<bool> DispatchAsync(WorkspaceCredential? selected, CredentialFieldKind kind, SecretMaterial? input,
        string? manualUsername = null, CancellationToken cancel = default)
    {
        FormUnavailable = AccountMismatch = false;
        if (!IsCurrent || Destination is null || !CanUse || selected is not null && selected.Registration.Destination != Destination
            || _database is not null && kind != CredentialFieldKind.Password)
        {
            return false;
        }

        await using var field = _browser is null ? null : await _browser.PrepareCredentialAsync(
            new Uri(Destination.Authority), kind, Token);
        FormUnavailable = _browser is not null && field is null;
        if (!IsCurrent || FormUnavailable)
        {
            return false;
        }

        // Canceling stops the wait for the password manager. It never interrupts a fill.
        using var reading = CancellationTokenSource.CreateLinkedTokenSource(Token, cancel);
        using var value = selected is null ? input?.Clone()
            : _host.Credentials is { } stores ? await stores.ReadAsync(Owner, selected, Destination, kind, input, reading.Token) : null;
        if (value is null || !IsCurrent || cancel.IsCancellationRequested)
        {
            return false;
        }

        if (field is not null)
        {
            var username = kind != CredentialFieldKind.Password ? null
                : selected is null ? manualUsername : selected.Registration.Username;
            var filled = string.IsNullOrEmpty(username)
                ? await field.FillAsync(value, Token)
                : await field.FillAsync(value, username, Token);
            AccountMismatch = field.AccountMismatch;
            return filled;
        }

        return _database is not null && _panel is DatabaseRuntimePanelViewModel db && _host.PostgresTest is { } test
            && await db.TestCredentialAsync(test, _database, value, () => IsCurrent, Token);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var source in _sources)
        {
            source.PropertyChanged -= OnChanged;
        }

        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private bool TargetMatches() => _panel switch
    {
        BrowserRuntimePanelViewModel { HasRouteError: false, IsLocalCredentialTarget: true } browser =>
            ReferenceEquals(_browser, browser.RendererView?.Renderer as IBrowserCredentialTarget)
            && Destination == CredentialDestination.Website(browser.CurrentAddress.Value.AbsoluteUri),
        DatabaseRuntimePanelViewModel db => _database == _host.CredentialTestTarget(db),
        _ => false,
    };

    private void Watch(INotifyPropertyChanged? source)
    {
        if (source is not null)
        {
            _sources.Add(source);
            source.PropertyChanged += OnChanged;
        }
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (!_disposed && (!IsCurrent || sender == _network && args.PropertyName is nameof(_network.IsDirect)
            || sender == _panel && args.PropertyName is nameof(BrowserRuntimePanelViewModel.CurrentAddress)))
        {
            Dispose();
            Invalidated?.Invoke(this, EventArgs.Empty);
        }
    }
}
