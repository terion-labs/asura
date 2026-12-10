using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;
using FluentIcons.Common;

namespace Asura.App.ViewModels;

public sealed record ScreenConnectionOption(
    ConnectionId Id,
    string Name,
    string Kind,
    bool IsAvailable,
    ConnectionKind? ConnectionKind = null)
{
    public string DisplayName => IsAvailable ? $"{Name} · {Kind}" : WorkspacesText.MissingOption(Name);
}

public sealed record ScreenFileProviderOption(
    FileProviderProfileId Id,
    string Name,
    string Kind,
    bool IsAvailable)
{
    public string DisplayName => IsAvailable ? $"{Name} · {Kind}" : WorkspacesText.MissingOption(Name);
}

public sealed record SavedScreenLayoutOption(
    LayoutId Id,
    string Name,
    bool IsAvailable,
    LayoutDefinition? Definition)
{
    public int SlotCount => Definition?.Slots.Count ?? 0;

    /// <summary>
    /// The layout by its name. Its grid and panel count are read under the
    /// picker, once, rather than repeated in every row of it — a name such as
    /// "Split · three panels" already says the count.
    /// </summary>
    public string DisplayName => IsAvailable && Definition is not null
        ? Name
        : WorkspacesText.MissingOption(Name);
}

public sealed record ScreenPanelKindOption(ScreenPanelKind Kind, string DisplayName);

public sealed class StartupCommandDeliveryFailurePolicyOption
{
    public static StartupCommandDeliveryFailurePolicyOption RetryWhileLive { get; } =
        new(
            StartupCommandDeliveryFailurePolicy.RetryWhileLive,
            WorkspacesText.DeliveryFailureRetryWhileLive);

    public static StartupCommandDeliveryFailurePolicyOption
        StopAfterFirstDeliveryFailure
    { get; } =
        new(
            StartupCommandDeliveryFailurePolicy.StopAfterFirstDeliveryFailure,
            WorkspacesText.DeliveryFailureStopAfterFirst);

    public static IReadOnlyList<StartupCommandDeliveryFailurePolicyOption> All { get; } =
        Array.AsReadOnly(
        [
            RetryWhileLive,
            StopAfterFirstDeliveryFailure,
        ]);

    private StartupCommandDeliveryFailurePolicyOption(
        StartupCommandDeliveryFailurePolicy policy,
        string displayName)
    {
        Policy = policy;
        DisplayName = displayName;
    }

    public StartupCommandDeliveryFailurePolicy Policy { get; }

    public string DisplayName { get; }

    public static StartupCommandDeliveryFailurePolicyOption FromPolicy(
        StartupCommandDeliveryFailurePolicy policy) => policy switch
        {
            StartupCommandDeliveryFailurePolicy.RetryWhileLive => RetryWhileLive,
            StartupCommandDeliveryFailurePolicy.StopAfterFirstDeliveryFailure =>
                StopAfterFirstDeliveryFailure,
            _ => throw new ArgumentOutOfRangeException(nameof(policy)),
        };
}

public sealed record SavedScreenEditorSaveRequest(
    ScreenDefinition Definition,
    long? ExpectedRevision);

public delegate ValueTask<DefinitionStoreResult<StoredDefinition<ScreenDefinition>>>
    SavedScreenPersistenceOperation(
        SavedScreenEditorSaveRequest request,
        CancellationToken cancellationToken);

public enum SavedScreenEditorCancelDisposition
{
    Close,
    ConfirmDiscard,
}

/// <summary>
/// Owns an isolated saved-screen draft. Layout changes reconcile panels by durable
/// slot identity, so an unchanged slot retains both its panel ID and unsaved edits.
/// </summary>
public sealed class SavedScreenEditorViewModel : ObservableObject, IDisposable
{
    private static readonly FileProviderProfileId BuiltInHomeId = BuiltInFileProviders.HomeId;
    private readonly ScreenDefinition _original;
    private readonly ObservableCollection<SavedScreenPanelEditorViewModel> _panels = [];
    private readonly ReadOnlyObservableCollection<SavedScreenPanelEditorViewModel> _readOnlyPanels;
    private readonly Dictionary<LayoutId, IReadOnlyList<SavedScreenPanelEditorViewModel>>
        _layoutDrafts = [];
    private readonly HashSet<SavedScreenPanelEditorViewModel> _subscribedPanels = [];
    private readonly SavedScreenAgentPolicyEditorViewModel _agentPolicy;
    private string _name;
    private string _description;
    private SavedScreenLayoutOption _selectedLayout;
    private DefinitionStoreError? _persistenceError;
    private bool _isDirty;
    private bool _isSaving;
    private bool _disposed;

    public static SavedScreenEditorViewModel CreateNew(
        string name,
        IReadOnlyList<LayoutDefinition> layouts,
        IReadOnlyList<ConnectionProfile> connections,
        IReadOnlyList<FileProviderProfile>? fileProviders = null,
        IReadOnlyList<AiProviderProfileDescriptor>? aiProviders = null,
        IReadOnlyList<KubernetesConnectionProfile>? kubernetesConnections = null)
    {
        ArgumentNullException.ThrowIfNull(layouts);
        ArgumentNullException.ThrowIfNull(connections);
        var layout = layouts
            .OrderBy(candidate => candidate.Name, DisplayOrder.Instance)
            .ThenBy(candidate => candidate.Id.Value, StringComparer.Ordinal)
            .FirstOrDefault()
            ?? throw FailureReason.Readable(new InvalidOperationException(
                WorkspacesText.ScreenNeedsLayout));
        var connectionId = connections
            .OrderBy(candidate => candidate.Name, DisplayOrder.Instance)
            .Select(candidate => (ConnectionId?)candidate.Id)
            .FirstOrDefault();
        var panels = layout.Slots
            .Select(slot => new ScreenPanelDefinition(
                ScreenPanelId.New(),
                slot.Id,
                ScreenPanelKind.Terminal,
                PanelTypeNames.Name(ScreenPanelKind.Terminal),
                connectionId,
                PanelStartupBehavior.None))
            .ToArray();
        var screen = new ScreenDefinition(
            ScreenId.New(),
            ScreenDefinition.CurrentSchemaVersion,
            string.IsNullOrWhiteSpace(name) ? WorkspacesText.NewScreenName : name.Trim(),
            WorkspacesText.NewScreenDescription,
            layout.Id,
            panels);
        return new SavedScreenEditorViewModel(
            screen,
            expectedRevision: null,
            connections,
            fileProviders ?? [],
            layouts,
            aiProviders,
            kubernetesConnections);
    }

    public SavedScreenEditorViewModel(
        ScreenDefinition screen,
        long? expectedRevision,
        IReadOnlyList<ConnectionProfile> connections,
        IReadOnlyList<FileProviderProfile> fileProviders,
        IReadOnlyList<LayoutDefinition> layouts,
        IReadOnlyList<AiProviderProfileDescriptor>? aiProviders = null,
        IReadOnlyList<KubernetesConnectionProfile>? kubernetesConnections = null)
    {
        _original = screen ?? throw new ArgumentNullException(nameof(screen));
        ArgumentNullException.ThrowIfNull(connections);
        ArgumentNullException.ThrowIfNull(fileProviders);
        ArgumentNullException.ThrowIfNull(layouts);
        ExpectedRevision = expectedRevision;
        _name = screen.Name;
        _description = screen.Description ?? string.Empty;
        _agentPolicy = new SavedScreenAgentPolicyEditorViewModel(
            screen.AgentPolicyOverride,
            aiProviders);
        _agentPolicy.Changed += OnAgentPolicyChanged;
        _readOnlyPanels = new(_panels);

        LayoutOptions = BuildLayoutOptions(screen, layouts);
        _selectedLayout = LayoutOptions.Single(option => option.Id == screen.LayoutId);
        ConnectionOptions = BuildConnectionOptions(screen, connections);
        FileProviderOptions = BuildFileProviderOptions(screen, fileProviders);
        KubernetesOptions = ScreenKubernetesOption.Build(kubernetesConnections ?? [], screen.Panels);
        foreach (var panel in screen.Panels)
        {
            AddPanel(new SavedScreenPanelEditorViewModel(
                panel,
                ConnectionOptions,
                FileProviderOptions,
                KubernetesOptions));
        }

        _layoutDrafts[_selectedLayout.Id] = [.. _panels];
        PlacePanels();
    }

    public IReadOnlyList<ScreenKubernetesOption> KubernetesOptions { get; }

    public long? ExpectedRevision { get; }

    public bool IsNew => ExpectedRevision is null;

    public string EditorTitle => IsNew ? WorkspacesText.ScreenEditorNewTitle : WorkspacesText.ScreenEditorEditTitle;

    public string PrimaryActionLabel => IsNew ? WorkspacesText.ScreenEditorCreateButton : WorkspacesText.ScreenEditorSaveButton;

    public bool CanDuplicate => !IsNew;

    public IReadOnlyList<SavedScreenLayoutOption> LayoutOptions { get; }

    public IReadOnlyList<ScreenConnectionOption> ConnectionOptions { get; }

    public IReadOnlyList<ScreenFileProviderOption> FileProviderOptions { get; }

    public ReadOnlyObservableCollection<SavedScreenPanelEditorViewModel> Panels => _readOnlyPanels;

    public SavedScreenAgentPolicyEditorViewModel AgentPolicy => _agentPolicy;

    public SavedScreenLayoutOption SelectedLayout
    {
        get => _selectedLayout;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            _layoutDrafts[_selectedLayout.Id] = [.. _panels];
            if (!SetProperty(ref _selectedLayout, value))
            {
                return;
            }

            RestoreLayoutDraft(value);

            Changed();
            OnPropertyChanged(nameof(LayoutSummary));
            OnPropertyChanged(nameof(HasMissingLayout));
        }
    }

    public string LayoutSummary => SelectedLayout.Definition is { } layout
        ? WorkspacesText.LayoutGridSummary(
            layout.Grid.Columns.ToString(CultureInfo.CurrentCulture),
            layout.Grid.Rows.ToString(CultureInfo.CurrentCulture),
            layout.Slots.Count)
        : WorkspacesText.SelectedLayoutGone;

    public bool HasMissingLayout => !SelectedLayout.IsAvailable;

    public string Name
    {
        get => _name;
        set
        {
            if (SetProperty(ref _name, value))
            {
                Changed();
            }
        }
    }

    public string Description
    {
        get => _description;
        set
        {
            if (SetProperty(ref _description, value))
            {
                Changed();
            }
        }
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (SetProperty(ref _isDirty, value))
            {
                OnPropertyChanged(nameof(DirtyStatus));
            }
        }
    }

    public bool IsSaving => _isSaving;

    public bool CanEdit => !IsSaving;

    public string DirtyStatus => IsSaving
        ? WorkspacesText.DirtyStatusSaving
        : IsNew
        ? WorkspacesText.DirtyStatusNewScreen
        : IsDirty
            ? WorkspacesText.DirtyStatusUnsaved
            : CommonText.Saved;

    public int MissingConnectionCount => _panels.Count(panel => panel.HasMissingConnection);

    public bool HasMissingConnections => MissingConnectionCount > 0;

    public int MissingDefinitionCount => _panels.Count(panel => panel.HasMissingDefinition);

    public bool HasMissingDefinitions => MissingDefinitionCount > 0;

    public int InvalidBrowserAddressCount =>
        _panels.Count(panel => panel.HasInvalidBrowserAddress);

    public bool HasInvalidBrowserAddresses => InvalidBrowserAddressCount > 0;

    public bool CanSave =>
        !IsSaving
        && !string.IsNullOrWhiteSpace(Name)
        && !HasMissingLayout
        && !HasMissingDefinitions
        && !HasInvalidBrowserAddresses
        && AgentPolicy.IsValid;

    public DefinitionStoreError? PersistenceError
    {
        get => _persistenceError;
        private set
        {
            if (SetProperty(ref _persistenceError, value))
            {
                ReportError(value?.Message);
                OnPropertyChanged(nameof(HasPersistenceError));
                OnPropertyChanged(nameof(PersistenceErrorLabel));
            }
        }
    }

    public bool HasPersistenceError => PersistenceError is not null;

    public string PersistenceErrorLabel => PersistenceError?.Code switch
    {
        DefinitionStoreErrorCode.RevisionConflict => WorkspacesText.SaveErrorRevisionConflict,
        DefinitionStoreErrorCode.DependencyConflict => WorkspacesText.SaveErrorMissingDependency,
        DefinitionStoreErrorCode.Cancelled => WorkspacesText.SaveErrorCanceled,
        DefinitionStoreErrorCode.StorageUnavailable => WorkspacesText.SaveErrorStorageUnavailable,
        DefinitionStoreErrorCode.StorageFailure => WorkspacesText.SaveErrorStorageFailure,
        null => string.Empty,
        _ => WorkspacesText.SaveErrorFailed,
    };

    public IReadOnlyList<LauncherScreenPanelPreviewViewModel> PreviewPanels
    {
        get
        {
            if (SelectedLayout.Definition is not { } layout)
            {
                return [];
            }

            var slots = layout.Slots.ToDictionary(slot => slot.Id);
            return [.. _panels
                .Select((panel, index) => (panel, index))
                .Where(item => slots.ContainsKey(item.panel.SlotId))
                .Select(item =>
                {
                    var bounds = slots[item.panel.SlotId].Bounds;
                    return new LauncherScreenPanelPreviewViewModel(
                        layout.Grid.Columns,
                        layout.Grid.Rows,
                        bounds.Column,
                        bounds.Row,
                        bounds.ColumnSpan,
                        bounds.RowSpan,
                        item.index == 0);
                })];
        }
    }

    public SavedScreenEditorCancelDisposition RequestCancel() => IsNew || IsDirty
        ? SavedScreenEditorCancelDisposition.ConfirmDiscard
        : SavedScreenEditorCancelDisposition.Close;

    public SavedScreenEditorSaveRequest CreateSaveRequest()
    {
        return CreateSaveRequest(_original.Id, Name, ExpectedRevision);
    }

    public SavedScreenEditorSaveRequest CreateDuplicateRequest()
    {
        var duplicateName = string.IsNullOrWhiteSpace(Name)
            ? WorkspacesText.DuplicateScreenName
            : WorkspacesText.DuplicateName(Name.Trim());
        return CreateSaveRequest(ScreenId.New(), duplicateName, null);
    }

    public ValueTask<bool> SaveAsync(
        SavedScreenPersistenceOperation persist,
        CancellationToken cancellationToken) =>
        PersistAsync(CreateSaveRequest, persist, cancellationToken);

    public ValueTask<bool> DuplicateAsync(
        SavedScreenPersistenceOperation persist,
        CancellationToken cancellationToken) =>
        PersistAsync(CreateDuplicateRequest, persist, cancellationToken);

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        foreach (var panel in _subscribedPanels)
        {
            panel.PropertyChanged -= OnPanelChanged;
        }

        _agentPolicy.Changed -= OnAgentPolicyChanged;
        _agentPolicy.Dispose();
        _disposed = true;
    }

    private SavedScreenEditorSaveRequest CreateSaveRequest(
        ScreenId id,
        string name,
        long? expectedRevision)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw InvalidField.Exception(nameof(Name), WorkspacesText.ScreenNameRequired);
        }

        if (SelectedLayout.Definition is not { } layout)
        {
            throw InvalidField.Exception(nameof(SelectedLayout), WorkspacesText.ScreenLayoutRequired);
        }

        if (HasInvalidBrowserAddresses)
        {
            throw FailureReason.Readable(new ArgumentException(
                WorkspacesText.ScreenInvalidBrowserAddress));
        }

        var missing = _panels.Where(panel => panel.HasMissingDefinition).ToArray();
        if (missing.Length > 0)
        {
            throw FailureReason.Readable(new ArgumentException(MissingSetupMessage(missing)));
        }

        Asura.Core.AgentPolicy? agentPolicy;
        try
        {
            agentPolicy = AgentPolicy.Build();
        }
        catch (ArgumentException exception)
        {
            // The policy editor's own refusal names its storage rules.
            throw FailureReason.Readable(new ArgumentException(
                WorkspacesText.ScreenInvalidAgentPolicy,
                exception));
        }

        var definition = new ScreenDefinition(
            id,
            _original.SchemaVersion,
            name.Trim(),
            Description,
            layout.Id,
            [.. _panels.Select(panel => panel.Build())],
            _original.Tags,
            agentPolicy);
        var validation = ScreenValidator.Validate(definition, layout);
        if (!validation.IsValid)
        {
            throw FailureReason.Readable(new ArgumentException(string.Join(
                " ",
                validation.Issues.Select(issue => issue.Message).Distinct(StringComparer.Ordinal))));
        }

        return new SavedScreenEditorSaveRequest(definition, expectedRevision);
    }

    private async ValueTask<bool> PersistAsync(
        Func<SavedScreenEditorSaveRequest> createRequest,
        SavedScreenPersistenceOperation persist,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(persist);
        if (IsSaving)
        {
            return false;
        }

        var request = createRequest();
        PersistenceError = null;
        SetSaving(true);
        try
        {
            var result = await persist(request, cancellationToken);
            if (result.IsSuccess)
            {
                return true;
            }

            PersistenceError = result.Error ?? new DefinitionStoreError(
                DefinitionStoreErrorCode.StorageFailure,
                WorkspacesText.ScreenSaveFailed);
            return false;
        }
        catch (OperationCanceledException)
        {
            PersistenceError = new DefinitionStoreError(
                DefinitionStoreErrorCode.Cancelled,
                WorkspacesText.SaveCanceledDraftOpen);
            return false;
        }
        finally
        {
            SetSaving(false);
        }
    }

    private void RestoreLayoutDraft(SavedScreenLayoutOption option)
    {
        if (_layoutDrafts.TryGetValue(option.Id, out var cached))
        {
            ReplacePanels(cached);
            return;
        }

        if (option.Definition is { } layout)
        {
            ReconcilePanels(layout);
        }
    }

    private void ReconcilePanels(LayoutDefinition layout)
    {
        var existingPanels = _panels.ToArray();
        var panelsBySlot = existingPanels.ToDictionary(panel => panel.SlotId);
        var reconciled = new List<SavedScreenPanelEditorViewModel>(layout.Slots.Count);
        foreach (var slot in layout.Slots)
        {
            if (panelsBySlot.Remove(slot.Id, out var existing))
            {
                reconciled.Add(existing);
                continue;
            }

            var connectionId = ConnectionOptions
                .FirstOrDefault(option => option.IsAvailable)
                ?.Id;
            reconciled.Add(new SavedScreenPanelEditorViewModel(
                new ScreenPanelDefinition(
                    ScreenPanelId.New(),
                    slot.Id,
                    ScreenPanelKind.Terminal,
                    PanelTypeNames.Name(ScreenPanelKind.Terminal),
                    connectionId,
                    PanelStartupBehavior.None),
                ConnectionOptions,
                FileProviderOptions,
                KubernetesOptions));
        }

        _layoutDrafts[layout.Id] = reconciled;
        ReplacePanels(reconciled);
    }

    private void ReplacePanels(IReadOnlyList<SavedScreenPanelEditorViewModel> panels)
    {
        _panels.Clear();
        foreach (var panel in panels)
        {
            AddPanel(panel);
        }

        PlacePanels();
        OnPropertyChanged(nameof(Panels));
        OnPropertyChanged(nameof(PreviewPanels));
    }

    /// <summary>
    /// Tells each panel where it sits in the selected layout, so its heading
    /// reads "Terminal · Top left" rather than the slot's stored identifier.
    /// </summary>
    private void PlacePanels()
    {
        if (SelectedLayout.Definition is not { } layout)
        {
            return;
        }

        var bounds = layout.Slots.ToDictionary(slot => slot.Id, slot => slot.Bounds);
        var positions = _panels
            .Select(panel => bounds.TryGetValue(panel.SlotId, out var slot)
                ? LayoutPosition.Describe(layout.Grid, slot)
                : null)
            .ToArray();
        for (var index = 0; index < _panels.Count; index++)
        {
            var position = positions[index];
            if (position is not null
                && positions.Count(other => string.Equals(other, position, StringComparison.Ordinal)) > 1)
            {
                var ordinal = positions.Take(index + 1)
                    .Count(other => string.Equals(other, position, StringComparison.Ordinal));
                position = string.Create(CultureInfo.InvariantCulture, $"{position} {ordinal}");
            }

            _panels[index].Position = position;
        }
    }

    private void AddPanel(SavedScreenPanelEditorViewModel panel)
    {
        if (_subscribedPanels.Add(panel))
        {
            panel.PropertyChanged += OnPanelChanged;
        }

        _panels.Add(panel);
    }

    private void OnPanelChanged(object? sender, PropertyChangedEventArgs e)
    {
        _ = sender;

        // Where a panel sits is read from the layout, not edited, so placing
        // it doesn't make the draft dirty.
        if (e.PropertyName is nameof(SavedScreenPanelEditorViewModel.Position)
            or nameof(SavedScreenPanelEditorViewModel.PanelLabel))
        {
            return;
        }

        Changed();
    }

    private void OnAgentPolicyChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        Changed();
    }

    private void Changed()
    {
        if (!IsSaving)
        {
            PersistenceError = null;
        }

        IsDirty = true;
        OnPropertyChanged(nameof(MissingConnectionCount));
        OnPropertyChanged(nameof(HasMissingConnections));
        OnPropertyChanged(nameof(MissingDefinitionCount));
        OnPropertyChanged(nameof(HasMissingDefinitions));
        OnPropertyChanged(nameof(InvalidBrowserAddressCount));
        OnPropertyChanged(nameof(HasInvalidBrowserAddresses));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(PreviewPanels));
    }

    private void SetSaving(bool value)
    {
        if (!SetProperty(ref _isSaving, value, nameof(IsSaving)))
        {
            return;
        }

        OnPropertyChanged(nameof(CanEdit));
        OnPropertyChanged(nameof(CanSave));
        OnPropertyChanged(nameof(DirtyStatus));
    }

    private static IReadOnlyList<SavedScreenLayoutOption> BuildLayoutOptions(
        ScreenDefinition screen,
        IReadOnlyList<LayoutDefinition> layouts)
    {
        var options = layouts
            .OrderBy(layout => layout.Name, DisplayOrder.Instance)
            .ThenBy(layout => layout.Id.Value, StringComparer.Ordinal)
            .Select(layout => new SavedScreenLayoutOption(
                layout.Id,
                layout.Name,
                true,
                layout))
            .ToList();
        if (options.All(option => option.Id != screen.LayoutId))
        {
            options.Add(new SavedScreenLayoutOption(
                screen.LayoutId,
                screen.LayoutId.Value,
                false,
                null));
        }

        return options.AsReadOnly();
    }

    private static IReadOnlyList<ScreenConnectionOption> BuildConnectionOptions(
        ScreenDefinition screen,
        IReadOnlyList<ConnectionProfile> connections)
    {
        var options = connections
            .OrderBy(connection => connection.Name, DisplayOrder.Instance)
            .Select(connection => new ScreenConnectionOption(
                connection.Id,
                connection.Name,
                KindBadges.Connection(connection.ConnectionKind),
                true,
                connection.ConnectionKind))
            .ToList();
        foreach (var missingId in screen.Panels
            .Select(panel => panel.ConnectionId)
            .OfType<ConnectionId>()
            .Where(id => options.All(option => option.Id != id))
            .Distinct())
        {
            options.Add(new ScreenConnectionOption(
                missingId,
                missingId.Value,
                CommonText.Unavailable,
                false));
        }

        return options.AsReadOnly();
    }

    private static IReadOnlyList<ScreenFileProviderOption> BuildFileProviderOptions(
        ScreenDefinition screen,
        IReadOnlyList<FileProviderProfile> fileProviders)
    {
        var options = new List<ScreenFileProviderOption>
        {
            new(BuiltInHomeId, CommonText.Home, WorkspacesText.HomeProviderBadge, true),
        };
        options.AddRange(fileProviders
            .Where(profile => profile.Id != BuiltInHomeId)
            .OrderBy(profile => profile.Name, DisplayOrder.Instance)
            .Select(profile => new ScreenFileProviderOption(
                profile.Id,
                profile.Name,
                KindBadges.FileProvider(profile.ProviderKind),
                true)));
        foreach (var missingId in screen.Panels
            .Select(panel => panel.FileProviderProfileId)
            .OfType<FileProviderProfileId>()
            .Where(id => options.All(option => option.Id != id))
            .Distinct())
        {
            options.Add(new ScreenFileProviderOption(
                missingId,
                missingId.Value,
                CommonText.Unavailable,
                false));
        }

        return options.AsReadOnly();
    }

    // Names what each panel is missing, so a Files panel asks for a file
    // provider rather than a connection.
    private static string MissingSetupMessage(IReadOnlyList<SavedScreenPanelEditorViewModel> missing)
    {
        var choices = missing
            .Select(panel => panel.HasMissingKubernetes
                ? WorkspacesText.MissingChoiceKubernetes
                : panel.HasMissingFileProvider
                    ? WorkspacesText.MissingChoiceFileProvider
                    : WorkspacesText.MissingChoiceConnection)
            .Distinct(StringComparer.Ordinal)
            .Reverse()
            .Aggregate((rest, first) => WorkspacesText.MissingChoicesOr(first, rest));
        return WorkspacesText.MissingSetup(missing.Count, choices);
    }
}

public sealed class SavedScreenPanelEditorViewModel : ObservableObject
{
    private static readonly IReadOnlyList<ScreenPanelKindOption> SupportedKinds =
    [
        KindOption(ScreenPanelKind.Terminal),
        KindOption(ScreenPanelKind.Browser),
        KindOption(ScreenPanelKind.FileViewer),
        KindOption(ScreenPanelKind.Statistics),
        KindOption(ScreenPanelKind.ProcessMonitor),
        KindOption(ScreenPanelKind.DatabaseViewer),
        KindOption(ScreenPanelKind.Docker),
        KindOption(ScreenPanelKind.Git),
        KindOption(ScreenPanelKind.Kubernetes),
    ];

    /// <summary>Settings offers each type by the name the launcher and chooser use.</summary>
    private static ScreenPanelKindOption KindOption(ScreenPanelKind kind) =>
        new(kind, PanelTypes.Name(kind));

    private readonly ScreenPanelDefinition _original;
    private string? _position;
    private ScreenPanelKindOption _selectedKind;
    private string _title;
    private ScreenConnectionOption? _selectedConnection;
    private ScreenFileProviderOption? _selectedFileProvider;
    private ScreenKubernetesOption? _selectedKubernetes;
    private string _kubernetesNamespace;
    private string _startupLocation;
    private string _startupCommands;
    private StartupCommandDeliveryFailurePolicyOption _selectedDeliveryFailurePolicy;

    public SavedScreenPanelEditorViewModel(
        ScreenPanelDefinition panel,
        IReadOnlyList<ScreenConnectionOption> connectionOptions,
        IReadOnlyList<ScreenFileProviderOption> fileProviderOptions,
        IReadOnlyList<ScreenKubernetesOption>? kubernetesOptions = null)
    {
        _original = panel ?? throw new ArgumentNullException(nameof(panel));
        ConnectionOptions = connectionOptions ?? throw new ArgumentNullException(nameof(connectionOptions));
        FileProviderOptions = fileProviderOptions
            ?? throw new ArgumentNullException(nameof(fileProviderOptions));
        KubernetesOptions = kubernetesOptions ?? [];
        _selectedKubernetes = KubernetesOptions.SingleOrDefault(option => option.Id == panel.KubernetesTarget?.ProfileId);
        _kubernetesNamespace = panel.KubernetesTarget?.NamespaceName ?? string.Empty;
        _selectedKind = KindOptions.Single(option => option.Kind == panel.Kind);
        _title = panel.Title ?? panel.Kind.ToString();
        _selectedConnection = SupportsConnection
            && panel.ConnectionId is { } connectionId
            ? ConnectionOptions.SingleOrDefault(option => option.Id == connectionId)
            : panel.Kind == ScreenPanelKind.Browser
                ? ConnectionOptions.FirstOrDefault(option =>
                    option.IsAvailable && option.ConnectionKind == ConnectionKind.Local)
                : null;
        FileProviderProfileId? fileProviderId = panel.Kind == ScreenPanelKind.FileViewer
            ? panel.FileProviderProfileId ?? BuiltInFileProviders.HomeId
            : null;
        _selectedFileProvider = fileProviderId is { } selectedFileProviderId
            ? FileProviderOptions.SingleOrDefault(option => option.Id == selectedFileProviderId)
            : null;
        var startup = panel.Startup ?? PanelStartupBehavior.None;
        _startupLocation = SupportsLocation ? startup.Location ?? string.Empty : string.Empty;
        _startupCommands = IsTerminal
            ? string.Join(Environment.NewLine, startup.Commands)
            : string.Empty;
        _selectedDeliveryFailurePolicy = StartupCommandDeliveryFailurePolicyOption.FromPolicy(
            IsTerminal
                ? startup.DeliveryFailurePolicy
                : StartupCommandDeliveryFailurePolicy.RetryWhileLive);
    }

    public IReadOnlyList<ScreenKubernetesOption> KubernetesOptions { get; }
    public bool IsKubernetes => Kind == ScreenPanelKind.Kubernetes;
    public bool HasMissingKubernetes => IsKubernetes && SelectedKubernetes?.IsAvailable != true;
    public ScreenKubernetesOption? SelectedKubernetes
    {
        get => _selectedKubernetes;
        set
        {
            if (SetProperty(ref _selectedKubernetes, value))
            {
                PublishReferenceState();
            }
        }
    }
    public string KubernetesNamespace
    {
        get => _kubernetesNamespace;
        set => SetProperty(ref _kubernetesNamespace, value);
    }

    public ScreenPanelId Id => _original.Id;

    public LayoutSlotId SlotId => _original.SlotId;

    public IReadOnlyList<ScreenPanelKindOption> KindOptions => SupportedKinds;

    public ScreenPanelKindOption SelectedKind
    {
        get => _selectedKind;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!SetProperty(ref _selectedKind, value))
            {
                return;
            }

            NormalizeKindSpecificState();
            PublishKindState();
        }
    }

    public ScreenPanelKind Kind
    {
        get => SelectedKind.Kind;
        set => SelectedKind = KindOptions.Single(option => option.Kind == value);
    }

    /// <summary>Where the panel sits in the layout, in words; set by the screen editor.</summary>
    public string? Position
    {
        get => _position;
        internal set
        {
            if (SetProperty(ref _position, value))
            {
                OnPropertyChanged(nameof(PanelLabel));
            }
        }
    }

    /// <summary>The panel's type and where it sits: "Terminal · Top left".</summary>
    public string PanelLabel => Position is { } position
        ? $"{KindBadges.Panel(Kind)} · {position}"
        : KindBadges.Panel(Kind);

    /// <summary>The panel type's own icon, the one the launcher and chooser show.</summary>
    public Symbol Icon => PanelTypes.Icon(Kind);

    public IReadOnlyList<ScreenConnectionOption> ConnectionOptions { get; }

    public IReadOnlyList<ScreenConnectionOption> ApplicableConnectionOptions =>
        Kind == ScreenPanelKind.Browser
            ? [.. ConnectionOptions
                .Where(option => option.ConnectionKind is ConnectionKind.Local or ConnectionKind.Ssh
                    || !option.IsAvailable && option.Id == _original.ConnectionId)]
            : ConnectionOptions;

    public IReadOnlyList<ScreenFileProviderOption> FileProviderOptions { get; }

    public string Title
    {
        get => _title;
        set => SetProperty(ref _title, value);
    }

    public ScreenConnectionOption? SelectedConnection
    {
        get => _selectedConnection;
        set
        {
            var compatible = SupportsConnection && IsApplicableConnection(value)
                ? value
                : null;
            if (SetProperty(ref _selectedConnection, compatible))
            {
                PublishReferenceState();
            }
        }
    }

    public ScreenFileProviderOption? SelectedFileProvider
    {
        get => _selectedFileProvider;
        set
        {
            var compatible = IsFileViewer ? value : null;
            if (SetProperty(ref _selectedFileProvider, compatible))
            {
                PublishReferenceState();
            }
        }
    }

    public string StartupLocation
    {
        get => _startupLocation;
        set
        {
            if (SetProperty(
                    ref _startupLocation,
                    SupportsLocation ? value : string.Empty))
            {
                OnPropertyChanged(nameof(HasInvalidBrowserAddress));
            }
        }
    }

    public string StartupCommands
    {
        get => _startupCommands;
        set => SetProperty(ref _startupCommands, IsTerminal ? value : string.Empty);
    }

    public IReadOnlyList<StartupCommandDeliveryFailurePolicyOption>
        DeliveryFailurePolicyOptions => StartupCommandDeliveryFailurePolicyOption.All;

    public StartupCommandDeliveryFailurePolicyOption SelectedDeliveryFailurePolicy
    {
        get => _selectedDeliveryFailurePolicy;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            SetProperty(
                ref _selectedDeliveryFailurePolicy,
                IsTerminal
                    ? value
                    : StartupCommandDeliveryFailurePolicyOption.RetryWhileLive);
        }
    }

    public bool HasMissingConnection => SupportsConnection
        && (SelectedConnection?.IsAvailable != true
            || !IsApplicableConnection(SelectedConnection));

    public bool HasMissingFileProvider => IsFileViewer && SelectedFileProvider?.IsAvailable != true;

    public bool HasMissingDefinition => HasMissingConnection || HasMissingFileProvider || HasMissingKubernetes;

    public bool HasInvalidBrowserAddress =>
        Kind == ScreenPanelKind.Browser
        && !string.IsNullOrWhiteSpace(StartupLocation)
        && !BrowserAddress.TryParse(StartupLocation, out _);

    public bool IsTerminal => Kind == ScreenPanelKind.Terminal;

    public bool IsFileViewer => Kind == ScreenPanelKind.FileViewer;

    public bool SupportsConnection => Kind is ScreenPanelKind.Terminal
        or ScreenPanelKind.Browser
        or ScreenPanelKind.Docker
        or ScreenPanelKind.Git;

    public bool SupportsLocation => Kind is ScreenPanelKind.Terminal
        or ScreenPanelKind.Browser
        or ScreenPanelKind.FileViewer
        or ScreenPanelKind.DatabaseViewer
        or ScreenPanelKind.Git;

    public ScreenPanelDefinition Build()
    {
        var commands = IsTerminal
            ? StartupCommands
                .Split('\n', StringSplitOptions.None)
                .Select(command => command.TrimEnd('\r'))
                .Where(command => !string.IsNullOrWhiteSpace(command))
                .ToArray()
            : [];
        return new ScreenPanelDefinition(
            Id,
            SlotId,
            Kind,
            string.IsNullOrWhiteSpace(Title) ? null : Title.Trim(),
            SupportsConnection ? SelectedConnection?.Id : null,
            new PanelStartupBehavior(
                SupportsLocation ? StartupLocation : null,
                commands,
                IsTerminal
                    ? SelectedDeliveryFailurePolicy.Policy
                    : StartupCommandDeliveryFailurePolicy.RetryWhileLive),
            IsFileViewer ? SelectedFileProvider?.Id : null,
            IsKubernetes && SelectedKubernetes is { } kubernetes
                ? (_original.KubernetesTarget ?? new KubernetesPanelTarget(kubernetes.Id)) with
                { ProfileId = kubernetes.Id, NamespaceName = string.IsNullOrWhiteSpace(KubernetesNamespace) ? null : KubernetesNamespace.Trim() }
                : null);
    }

    private void NormalizeKindSpecificState()
    {
        if (IsKubernetes && _selectedKubernetes is null)
        {
            _selectedKubernetes = KubernetesOptions.FirstOrDefault(option => option.IsAvailable);
            OnPropertyChanged(nameof(SelectedKubernetes));
        }
        if (SupportsConnection)
        {
            if (_selectedConnection?.IsAvailable != true
                || !IsApplicableConnection(_selectedConnection))
            {
                _selectedConnection = ApplicableConnectionOptions.FirstOrDefault(option =>
                    option.IsAvailable);
                OnPropertyChanged(nameof(SelectedConnection));
            }
        }
        else if (_selectedConnection is not null)
        {
            _selectedConnection = null;
            OnPropertyChanged(nameof(SelectedConnection));
        }

        if (IsFileViewer)
        {
            if (_selectedFileProvider?.IsAvailable != true)
            {
                _selectedFileProvider = FileProviderOptions.FirstOrDefault(option =>
                    option.IsAvailable && option.Id == BuiltInFileProviders.HomeId)
                    ?? FileProviderOptions.FirstOrDefault(option => option.IsAvailable);
                OnPropertyChanged(nameof(SelectedFileProvider));
            }
        }
        else if (_selectedFileProvider is not null)
        {
            _selectedFileProvider = null;
            OnPropertyChanged(nameof(SelectedFileProvider));
        }

        if (!IsTerminal && _startupCommands.Length > 0)
        {
            _startupCommands = string.Empty;
            OnPropertyChanged(nameof(StartupCommands));
        }

        if (!IsTerminal
            && _selectedDeliveryFailurePolicy.Policy
                != StartupCommandDeliveryFailurePolicy.RetryWhileLive)
        {
            _selectedDeliveryFailurePolicy =
                StartupCommandDeliveryFailurePolicyOption.RetryWhileLive;
            OnPropertyChanged(nameof(SelectedDeliveryFailurePolicy));
        }

        if (!SupportsLocation && _startupLocation.Length > 0)
        {
            _startupLocation = string.Empty;
            OnPropertyChanged(nameof(StartupLocation));
        }
    }

    private void PublishKindState()
    {
        OnPropertyChanged(nameof(Kind));
        OnPropertyChanged(nameof(PanelLabel));
        OnPropertyChanged(nameof(Icon));
        OnPropertyChanged(nameof(IsTerminal));
        OnPropertyChanged(nameof(IsFileViewer));
        OnPropertyChanged(nameof(IsKubernetes));
        OnPropertyChanged(nameof(SupportsConnection));
        OnPropertyChanged(nameof(ApplicableConnectionOptions));
        OnPropertyChanged(nameof(SupportsLocation));
        OnPropertyChanged(nameof(HasInvalidBrowserAddress));
        PublishReferenceState();
    }

    private void PublishReferenceState()
    {
        OnPropertyChanged(nameof(HasMissingConnection));
        OnPropertyChanged(nameof(HasMissingFileProvider));
        OnPropertyChanged(nameof(HasMissingKubernetes));
        OnPropertyChanged(nameof(HasMissingDefinition));
    }

    private bool IsApplicableConnection(ScreenConnectionOption? option) =>
        option is null
        || Kind is not (ScreenPanelKind.Browser or ScreenPanelKind.Docker or ScreenPanelKind.Git)
        || option.ConnectionKind is ConnectionKind.Local or ConnectionKind.Ssh
        || !option.IsAvailable && option.Id == _original.ConnectionId;
}
