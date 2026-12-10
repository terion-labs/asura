using System.Collections.ObjectModel;
using Asura.App.Controls;
using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

public sealed class NetworkPolicyConnectionOptionViewModel : ObservableObject
{
    private bool _isAvailable;

    public NetworkPolicyConnectionOptionViewModel(
        NetworkConnectionId id,
        string name,
        NetworkConnectionKind? kind,
        string summary,
        bool isAvailable,
        bool isOwn = false)
    {
        Id = id;
        Name = name;
        Kind = kind;
        Summary = summary;
        _isAvailable = isAvailable;
        IsOwn = isOwn;
    }

    public event EventHandler? Changed;

    public NetworkConnectionId Id { get; }

    public string Name { get; }

    public NetworkConnectionKind? Kind { get; }

    public string Summary { get; }

    /// <summary>
    /// Whether the route belongs to the workspace being edited: only it can
    /// offer the route, and its settings are where the route is changed.
    /// </summary>
    public bool IsOwn { get; }

    public bool IsMissing => Kind is null;

    public string KindLabel => Kind is { } kind
        ? NetworkConnectionPresentation.KindLabel(kind)
        : ShellText.RouteKindMissing;

    public Symbol KindSymbol => Kind is { } kind
        ? NetworkConnectionPresentation.KindSymbol(kind)
        : Symbol.LinkDismiss;

    public bool IsAvailable
    {
        get => _isAvailable;
        set
        {
            if (SetProperty(ref _isAvailable, value))
            {
                Changed?.Invoke(this, EventArgs.Empty);
            }
        }
    }
}

/// <summary>
/// One entry of the Route picker: connecting directly, or one of the routes
/// the policy offers.
/// </summary>
public sealed class NetworkRouteChoiceViewModel
{
    public NetworkRouteChoiceViewModel(NetworkPolicyConnectionOptionViewModel? connection) =>
        Connection = connection;

    /// <summary>Null for the direct choice.</summary>
    public NetworkPolicyConnectionOptionViewModel? Connection { get; }

    public bool IsDirect => Connection is null;

    public string Name => Connection?.Name ?? ShellText.RouteDirect;

    public string KindLabel => Connection?.KindLabel ?? string.Empty;
}

/// <summary>
/// Edits one complete network policy. Availability and selection stay together so an
/// enabled policy cannot point outside its allowed route set.
/// </summary>
public sealed class NetworkPolicyEditorViewModel : ObservableObject, IDisposable
{
    private readonly ObservableCollection<NetworkPolicyConnectionOptionViewModel> _connections;
    private readonly ObservableCollection<NetworkPolicyConnectionOptionViewModel>
        _availableConnections = [];
    private readonly ReadOnlyObservableCollection<NetworkPolicyConnectionOptionViewModel>
        _readOnlyAvailableConnections;
    private readonly ObservableCollection<NetworkRouteChoiceViewModel> _routeChoices = [];
    private readonly NetworkRouteChoiceViewModel _direct = new(null);
    private NetworkPolicyConnectionOptionViewModel? _selectedConnection;
    private bool _isEnabled;
    private bool _killSwitchEnabled;
    private bool _isDirty;
    private bool _disposed;

    /// <param name="workspace">
    /// The workspace whose settings these are, so its own routes can be told
    /// from the shared ones; null for the default every workspace follows.
    /// </param>
    public NetworkPolicyEditorViewModel(
        IReadOnlyList<NetworkConnectionProfile> profiles,
        NetworkPolicy policy,
        bool isDirty = false,
        WorkspaceId? workspace = null)
    {
        ArgumentNullException.ThrowIfNull(profiles);
        ArgumentNullException.ThrowIfNull(policy);
        var profilesById = profiles.ToDictionary(profile => profile.Id);
        var options = profiles
            .OrderBy(profile => profile.Name, DisplayOrder.Instance)
            .Select(profile => new NetworkPolicyConnectionOptionViewModel(
                profile.Id,
                profile.Name,
                profile.ConnectionKind,
                NetworkConnectionPresentation.Summary(profile.Configuration),
                policy.Connections.Contains(profile.Id),
                isOwn: workspace is not null && profile.OwnerWorkspaceId == workspace))
            .ToList();
        foreach (var missingId in policy.Connections.Where(id => !profilesById.ContainsKey(id)))
        {
            options.Add(new(
                missingId,
                ShellText.RouteMissingName(missingId.Value),
                null,
                ShellText.RouteMissingDetail,
                isAvailable: true));
        }

        _connections = new(options);
        Connections = new(_connections);
        _readOnlyAvailableConnections = new(_availableConnections);
        RouteChoices = new(_routeChoices);
        foreach (var option in _connections)
        {
            option.Changed += OnConnectionAvailabilityChanged;
        }

        _isEnabled = policy.IsEnabled;
        _killSwitchEnabled = policy.KillSwitchEnabled;
        _isDirty = isDirty;
        RefreshAvailableConnections(policy.SelectedConnectionId);
    }

    public event EventHandler? Changed;

    public ReadOnlyObservableCollection<NetworkPolicyConnectionOptionViewModel> Connections { get; }

    public ReadOnlyObservableCollection<NetworkPolicyConnectionOptionViewModel>
        AvailableConnections => _readOnlyAvailableConnections;

    /// <summary>
    /// What the Route picker lists: Direct, then each offered route. Choosing
    /// Direct turns the policy off and keeps the route it last used, so the
    /// title bar's Connect goes back to it.
    /// </summary>
    public ReadOnlyObservableCollection<NetworkRouteChoiceViewModel> RouteChoices { get; }

    public NetworkRouteChoiceViewModel? SelectedRoute
    {
        get => IsEnabled && SelectedConnection is { } selected
            ? _routeChoices.FirstOrDefault(choice => ReferenceEquals(choice.Connection, selected))
                ?? _direct
            : _direct;
        set
        {
            // A list being rebuilt clears the picker's selection for a
            // moment; that is not a choice.
            if (value is null)
            {
                return;
            }

            if (value.Connection is { } connection)
            {
                ChooseRoute(connection);
            }
            else
            {
                IsEnabled = false;
            }

            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Takes a route and turns the policy on as one change. The app default
    /// saves on every change and may replace this editor when it has, so a
    /// route set first and switched on second could be saved as Direct.
    /// </summary>
    private void ChooseRoute(NetworkPolicyConnectionOptionViewModel connection)
    {
        if (!_availableConnections.Contains(connection))
        {
            return;
        }

        var routeChanged = !ReferenceEquals(_selectedConnection, connection);
        var enabled = CanEnable;
        var enabledChanged = _isEnabled != enabled;
        if (!routeChanged && !enabledChanged)
        {
            return;
        }

        _selectedConnection = connection;
        _isEnabled = enabled;
        if (routeChanged)
        {
            OnPropertyChanged(nameof(SelectedConnection));
        }

        if (enabledChanged)
        {
            OnPropertyChanged(nameof(IsEnabled));
        }

        MarkChanged();
    }

    public bool HasConnections => Connections.Count > 0;

    public bool HasNoConnections => !HasConnections;

    public bool HasAvailableConnections => AvailableConnections.Count > 0;

    public bool HasMissingConnections => Connections.Any(option =>
        option is { IsAvailable: true, IsMissing: true });

    public bool CanEnable => HasAvailableConnections && !HasMissingConnections;

    public NetworkPolicyConnectionOptionViewModel? SelectedConnection
    {
        get => _selectedConnection;
        set
        {
            if (value is not null && !_availableConnections.Contains(value))
            {
                return;
            }

            if (SetProperty(ref _selectedConnection, value))
            {
                if (value is null && _isEnabled)
                {
                    _isEnabled = false;
                    OnPropertyChanged(nameof(IsEnabled));
                }

                MarkChanged();
            }
        }
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set
        {
            if (value && SelectedConnection is null && _availableConnections.Count > 0)
            {
                _selectedConnection = _availableConnections[0];
                OnPropertyChanged(nameof(SelectedConnection));
            }

            var normalized = value && CanEnable;
            if (SetProperty(ref _isEnabled, normalized))
            {
                MarkChanged();
            }
        }
    }

    public bool KillSwitchEnabled
    {
        get => _killSwitchEnabled;
        set
        {
            if (SetProperty(ref _killSwitchEnabled, value))
            {
                MarkChanged();
            }
        }
    }

    public bool IsDirty => _isDirty;

    public bool IsValid => !HasMissingConnections && (!IsEnabled || SelectedConnection is not null);

    public bool CanSave => IsDirty && IsValid;

    public string Summary => IsEnabled && SelectedConnection is { } selected
        ? ShellText.RouteSummaryUses(selected.Name)
        : ShellText.RouteSummaryDirect;

    public NetworkPolicy CreatePolicy()
    {
        if (!IsValid)
        {
            throw FailureReason.Readable(new InvalidOperationException(
                ShellText.RouteRemoveMissingFirst));
        }

        return new(
            [.. _connections.Where(option => option.IsAvailable).Select(option => option.Id)],
            SelectedConnection?.Id,
            IsEnabled,
            KillSwitchEnabled);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        foreach (var option in _connections)
        {
            option.Changed -= OnConnectionAvailabilityChanged;
        }
    }

    private void OnConnectionAvailabilityChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        var selectedId = SelectedConnection?.Id;
        RefreshAvailableConnections(selectedId);
        if (SelectedConnection is null && _availableConnections.Count > 0)
        {
            _selectedConnection = _availableConnections[0];
            OnPropertyChanged(nameof(SelectedConnection));
        }

        if (!CanEnable && _isEnabled)
        {
            _isEnabled = false;
            OnPropertyChanged(nameof(IsEnabled));
        }

        MarkChanged();
    }

    private void RefreshAvailableConnections(NetworkConnectionId? selectedId)
    {
        var previousSelection = _selectedConnection;
        _availableConnections.Clear();
        foreach (var option in _connections.Where(option => option.IsAvailable))
        {
            _availableConnections.Add(option);
        }

        _selectedConnection = selectedId is { } id
            ? _availableConnections.SingleOrDefault(option => option.Id == id)
            : null;
        if (!ReferenceEquals(previousSelection, _selectedConnection))
        {
            OnPropertyChanged(nameof(SelectedConnection));
        }

        _routeChoices.Clear();
        _routeChoices.Add(_direct);
        foreach (var option in _availableConnections)
        {
            _routeChoices.Add(new(option));
        }

        OnPropertyChanged(nameof(AvailableConnections));
        PublishState();
    }

    private void MarkChanged()
    {
        if (!_isDirty)
        {
            _isDirty = true;
            OnPropertyChanged(nameof(IsDirty));
        }

        PublishState();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void PublishState()
    {
        OnPropertyChanged(nameof(HasConnections));
        OnPropertyChanged(nameof(HasNoConnections));
        OnPropertyChanged(nameof(HasAvailableConnections));
        OnPropertyChanged(nameof(HasMissingConnections));
        OnPropertyChanged(nameof(CanEnable));
        OnPropertyChanged(nameof(IsValid));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(Summary));
        OnPropertyChanged(nameof(SelectedRoute));
    }
}

public static class NetworkConnectionPresentation
{
    /// <summary>
    /// The mark a route carries in a list: a proxy relays, a VPN shields,
    /// and a tailnet is a globe of peers.
    /// </summary>
    public static Symbol KindSymbol(NetworkConnectionKind kind) => kind switch
    {
        NetworkConnectionKind.Proxy => Symbol.ArrowRouting,
        NetworkConnectionKind.WireGuard => Symbol.ShieldLock,
        NetworkConnectionKind.OpenVpn => Symbol.ShieldLock,
        NetworkConnectionKind.AnyConnect => Symbol.ShieldLock,
        NetworkConnectionKind.Tailscale => Symbol.Globe,
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string KindLabel(NetworkConnectionKind kind) => kind switch
    {
        NetworkConnectionKind.Proxy => ShellText.RouteKindProxy,
        NetworkConnectionKind.WireGuard => "WireGuard",
        NetworkConnectionKind.OpenVpn => "OpenVPN",
        NetworkConnectionKind.AnyConnect => "AnyConnect",
        NetworkConnectionKind.Tailscale => "Tailscale",
        _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, null),
    };

    public static string Summary(NetworkConnectionConfiguration configuration) => configuration switch
    {
        NetworkConnectionConfiguration.Proxy proxy => proxy.Endpoint.AbsoluteUri,
        NetworkConnectionConfiguration.WireGuard => ShellText.RouteWireGuardSummary(PlatformTerms.SecretStore),
        NetworkConnectionConfiguration.OpenVpn => ShellText.RouteOpenVpnSummary(PlatformTerms.SecretStore),
        NetworkConnectionConfiguration.AnyConnect anyConnect => anyConnect.Gateway.AbsoluteUri,
        NetworkConnectionConfiguration.Tailscale tailscale => ShellText.RouteTailscaleSummary(tailscale.ExitNode),
        _ => throw new ArgumentOutOfRangeException(nameof(configuration)),
    };
}
