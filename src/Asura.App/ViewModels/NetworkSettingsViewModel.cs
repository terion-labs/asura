using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Text;
using Asura.App.Controls;
using Asura.Application;
using Asura.Core;

namespace Asura.App.ViewModels;

public sealed record NetworkConnectionProfileItemViewModel(
    NetworkConnectionId Id,
    long Revision,
    string Name,
    NetworkConnectionKind Kind,
    string Summary,
    string Usage = "")
{
    /// <summary>
    /// What the route is and who sends traffic through it: the line under its
    /// name in the list.
    /// </summary>
    public string Detail => Usage.Length == 0 ? Summary : $"{Summary} · {Usage}";

    public string KindLabel => NetworkConnectionPresentation.KindLabel(Kind);

    public FluentIcons.Common.Symbol KindSymbol => NetworkConnectionPresentation.KindSymbol(Kind);
}

/// <summary>
/// Owns the saved routes and the application default policy. A route is
/// shared by every workspace or belongs to one; the page lists the shared
/// ones, and a workspace's Network settings reach its own through the same
/// editor. Runtime connection state belongs to the workspace network
/// coordinator, not this editor.
/// </summary>
public sealed class NetworkSettingsViewModel : ObservableObject, IDisposable
{
    private readonly IDefinitionCatalog _catalog;
    private readonly ISecretVault _secretVault;
    private readonly IWorkspaceNetworkRuntime? _workspaceNetworkRuntime;
    private readonly Dictionary<NetworkCredentialTarget, PendingNetworkCredential>
        _pendingCredentials = [];
    private NetworkConnectionProfileEditorViewModel? _profileEditor;
    private WorkspaceId? _newProfileOwner;
    private NetworkPolicyEditorViewModel _policy;
    private long? _policyRevision;
    private string _applicationSettingsName;
    private string _profileCatalogIdentity = string.Empty;
    private string? _operationStatus;
    private bool _hasError;
    private bool _isTestingProfile;
    private string _profileTestStatus = "Not tested";
    private string _profileTestDetail =
        "Tests the current draft without saving it.";
    private bool _profileTestHasError;
    private bool _profileTestHasResult;
    private CancellationTokenSource? _profileTestCancellation;
    private Task<bool>? _profileTestTask;
    private bool _policyApplyRunning;
    private bool _policyApplyPending;
    private bool _disposed;

    public NetworkSettingsViewModel(
        IDefinitionCatalog catalog,
        ISecretVault secretVault,
        IWorkspaceNetworkRuntime? workspaceNetworkRuntime = null)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        _secretVault = secretVault ?? throw new ArgumentNullException(nameof(secretVault));
        _workspaceNetworkRuntime = workspaceNetworkRuntime;
        _policy = new([], NetworkPolicy.Direct);
        _policy.Changed += OnPolicyChanged;
        _applicationSettingsName = ApplicationNetworkSettings.Default.Name;
        ApplyCatalog(_catalog.Snapshot);
    }

    /// <summary>The routes every workspace can be offered.</summary>
    public ObservableCollection<NetworkConnectionProfileItemViewModel> Profiles { get; } = [];

    /// <summary>
    /// The workspaces that have routes of their own, which the list above
    /// leaves out. Each leads to that workspace's Network settings.
    /// </summary>
    public IReadOnlyList<WorkspaceSettingsLink> WorkspacesWithOwnRoutes
    {
        get;
        private set
        {
            if (!field.SequenceEqual(value))
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasWorkspacesWithOwnRoutes));
            }
        }
    } = [];

    public bool HasWorkspacesWithOwnRoutes => WorkspacesWithOwnRoutes.Count > 0;

    /// <summary>The workspaces a shared route can be moved to, in name order.</summary>
    public IReadOnlyList<WorkspaceSettingsLink> MoveTargets { get; private set; } = [];

    /// <summary>
    /// The workspaces that keep network settings of their own, so the
    /// default's group can say which ones it does not reach.
    /// </summary>
    public IReadOnlyList<WorkspaceSettingsLink> WorkspacesWithOwnSettings
    {
        get;
        private set
        {
            if (!field.SequenceEqual(value))
            {
                field = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(HasWorkspacesWithOwnSettings));
            }
        }
    } = [];

    public bool HasWorkspacesWithOwnSettings => WorkspacesWithOwnSettings.Count > 0;

    public bool HasProfiles => Profiles.Count > 0;

    public bool HasNoProfiles => !HasProfiles;

    public NetworkConnectionProfileEditorViewModel? ProfileEditor
    {
        get => _profileEditor;
        private set
        {
            var previous = _profileEditor;
            if (SetProperty(ref _profileEditor, value))
            {
                previous?.PropertyChanged -= OnProfileEditorPropertyChanged;
                value?.PropertyChanged += OnProfileEditorPropertyChanged;

                OnPropertyChanged(nameof(HasProfileEditor));
                OnPropertyChanged(nameof(CanTestProfile));
                ResetProfileTestPresentation();
            }
        }
    }

    public bool HasProfileEditor => ProfileEditor is not null;

    public bool IsTestingProfile
    {
        get => _isTestingProfile;
        private set
        {
            if (SetProperty(ref _isTestingProfile, value))
            {
                OnPropertyChanged(nameof(ProfileTestActionLabel));
                OnPropertyChanged(nameof(CanTestProfile));
                PublishProfileTestResult();
            }
        }
    }

    public string ProfileTestActionLabel =>
        IsTestingProfile ? "Cancel Test" : "Test Route";

    /// <summary>Whether a test has said anything yet; before it has, the dialog says nothing.</summary>
    public bool HasProfileTestResult => IsTestingProfile || _profileTestHasResult;

    public bool ProfileTestSucceeded => _profileTestHasResult && !ProfileTestHasError && !IsTestingProfile;

    public bool CanTestProfile => IsTestingProfile
        || (_workspaceNetworkRuntime is not null && ProfileEditor?.IsValid == true);

    public string ProfileTestStatus
    {
        get => _profileTestStatus;
        private set => SetProperty(ref _profileTestStatus, value);
    }

    public string ProfileTestDetail
    {
        get => _profileTestDetail;
        private set => SetProperty(ref _profileTestDetail, value);
    }

    public bool ProfileTestHasError
    {
        get => _profileTestHasError;
        private set => SetProperty(ref _profileTestHasError, value);
    }

    public bool CanStoreCredentials =>
        _secretVault.Availability.CanPersist
        && (_secretVault.Availability.Capabilities & SecretVaultCapabilities.Create) != 0;

    public string CredentialVaultStatus => _secretVault.Availability.Message;

    public NetworkPolicyEditorViewModel Policy
    {
        get => _policy;
        private set
        {
            if (ReferenceEquals(_policy, value))
            {
                return;
            }

            var previous = _policy;
            if (SetProperty(ref _policy, value))
            {
                previous.Changed -= OnPolicyChanged;
                previous.Dispose();
                value.Changed += OnPolicyChanged;
                OnPropertyChanged(nameof(PolicyValidationMessage));
                OnPropertyChanged(nameof(HasPolicyValidationMessage));
            }
        }
    }

    /// <summary>
    /// What stops the application route from being applied, said under the
    /// route itself, or null when it applies.
    /// </summary>
    public string? PolicyValidationMessage => Policy.IsValid
        ? null
        : Policy.HasMissingConnections
            ? "The default route was deleted. Choose another route, or choose Direct."
            : "Choose a route, or choose Direct.";

    public bool HasPolicyValidationMessage => PolicyValidationMessage is not null;

    /// <summary>
    /// The application route applies as it changes, like every other setting:
    /// the switch, the connection and the kill switch are saved the moment
    /// they are set. A route that can't apply yet says why under it and is
    /// saved once it can.
    /// </summary>
    private void OnPolicyChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        OnPropertyChanged(nameof(PolicyValidationMessage));
        OnPropertyChanged(nameof(HasPolicyValidationMessage));
        if (!_disposed && Policy.IsValid)
        {
            _ = ApplyPolicyAsync(CancellationToken.None);
        }
    }

    /// <summary>
    /// Saves the route as it now stands. A change made while a save is in
    /// flight is saved after it, so the last choice is the one that stays.
    /// </summary>
    public async Task ApplyPolicyAsync(CancellationToken cancellationToken)
    {
        if (_policyApplyRunning)
        {
            _policyApplyPending = true;
            return;
        }

        _policyApplyRunning = true;
        try
        {
            do
            {
                _policyApplyPending = false;
                if (!Policy.IsValid || !await SavePolicyCoreAsync(cancellationToken))
                {
                    break;
                }
            }
            while (_policyApplyPending && !_disposed);
        }
        finally
        {
            _policyApplyRunning = false;
        }

        // Saved, with nothing newer waiting: the editor is the stored route.
        if (!_disposed && !_policyApplyPending && Policy.IsDirty && Policy.IsValid)
        {
            DiscardPolicyDraft();
        }
    }

    public string? OperationStatus
    {
        get => _operationStatus;
        private set
        {
            if (SetProperty(ref _operationStatus, value))
            {
                OnPropertyChanged(nameof(HasOperationStatus));
            }
        }
    }

    public bool HasOperationStatus => OperationStatus is not null;

    public bool HasError
    {
        get => _hasError;
        private set => SetProperty(ref _hasError, value);
    }

    /// <summary>
    /// Opens a draft for a new route. With an <paramref name="owner"/> the
    /// route is saved for that workspace only; without one it is shared.
    /// </summary>
    public void BeginCreateProfile(WorkspaceId? owner = null)
    {
        ThrowIfDisposed();
        if (IsTestingProfile)
        {
            Fail("Cancel the test before adding another route.");
            return;
        }

        if (ProfileEditor is not null)
        {
            Fail("Save or cancel the open route before adding another one.");
            return;
        }

        _newProfileOwner = owner;
        ProfileEditor = new();
        ClearStatus();
    }

    /// <summary>
    /// A saved route by id, shared or a workspace's own, as the list rows
    /// describe one. Edit, delete and move take this.
    /// </summary>
    public NetworkConnectionProfileItemViewModel? Find(NetworkConnectionId id) =>
        _catalog.Snapshot.NetworkConnections.FirstOrDefault(item => item.Value.Id == id) is { } stored
            ? Describe(stored, usage: string.Empty)
            : null;

    /// <summary>
    /// Gives a route to one workspace, or back to all of them when
    /// <paramref name="owner"/> is null.
    /// </summary>
    public async ValueTask<bool> MoveProfileAsync(
        NetworkConnectionProfileItemViewModel item,
        WorkspaceId? owner,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(item);
        var error = await _catalog.SetConnectionOwnerAsync(
            new DefinitionKey(NetworkConnectionProfile.Kind, item.Id.Value),
            owner,
            cancellationToken);
        if (error is not null)
        {
            return Fail(error.Message);
        }

        ApplyCatalog(_catalog.Snapshot);
        Succeed(MoveTargets.FirstOrDefault(target => target.Id == owner) is { } workspace
            ? $"“{item.Name}” now belongs to the “{workspace.Name}” workspace."
            : $"“{item.Name}” is now shared by all workspaces.");
        return true;
    }

    public async ValueTask BeginEditProfileAsync(
        NetworkConnectionProfileItemViewModel item,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(item);
        if (IsTestingProfile)
        {
            Fail("Cancel the test before editing another route.");
            return;
        }

        if (ProfileEditor is not null)
        {
            Fail("Save or cancel the open route before editing another one.");
            return;
        }

        var stored = _catalog.Snapshot.NetworkConnections
            .SingleOrDefault(candidate => candidate.Value.Id == item.Id);
        if (stored is null)
        {
            Fail("That route no longer exists.");
            return;
        }

        var editor = new NetworkConnectionProfileEditorViewModel(
            stored.Value,
            stored.Revision);
        editor.BeginCredentialMetadataLoad();
        ProfileEditor = editor;
        ClearStatus();

        SecretVaultResult<IReadOnlyList<SecretMetadata>> result;
        try
        {
            result = await _secretVault.ListMetadataAsync(
                new ListSecretMetadataRequest(
                    NetworkCredentialScope(item.Id),
                    new SecretUsePurpose(
                        SecretUseKind.UserManagement,
                        item.Id.Value)),
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            editor.MarkCredentialMetadataUnavailable();
            return;
        }
        catch (Exception)
        {
            editor.MarkCredentialMetadataUnavailable();
            Warn($"{PlatformTerms.SecretStore} couldn't provide the credential details for this route.");
            return;
        }

        if (!ReferenceEquals(ProfileEditor, editor))
        {
            return;
        }

        if (result is SecretVaultResult<IReadOnlyList<SecretMetadata>>.Failure failure)
        {
            editor.MarkCredentialMetadataUnavailable();
            Warn(failure.Error.Message);
            return;
        }

        var metadata =
            ((SecretVaultResult<IReadOnlyList<SecretMetadata>>.Success)result).Value;
        editor.ApplyCredentialMetadata(metadata);
    }

    public async ValueTask CancelProfileEditAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (IsTestingProfile)
        {
            await CancelProfileTestAsync();
        }

        var cleanupFailures = await DiscardPendingCredentialsAsync(cancellationToken);
        ProfileEditor = null;
        if (cleanupFailures == 0)
        {
            ClearStatus();
        }
        else
        {
            Warn($"The route draft was discarded, but an unused credential couldn't be removed from {PlatformTerms.SecretStore}. Delete it in Settings › Security & Secrets.");
        }
    }

    public async ValueTask<bool> SaveProfileAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (IsTestingProfile)
        {
            return Fail("Cancel the test before saving the route.");
        }

        if (ProfileEditor is null)
        {
            return Fail("Open a route before saving it.");
        }

        NetworkConnectionProfileSaveRequest request;
        try
        {
            request = ProfileEditor.CreateSaveRequest();
        }
        catch (InvalidOperationException exception)
        {
            return Fail(FailureReason.Refusal(
                "network.connection.save.refused",
                exception,
                "Asura can’t save the route with these settings. Check each value, then save again."));
        }

        // Only a new route takes an owner from here; the catalog keeps the
        // one an existing route is stored with.
        if (ProfileEditor.IsNew && _newProfileOwner is { } owner)
        {
            request = request with { Profile = request.Profile with { OwnerWorkspaceId = owner } };
        }

        var original = _catalog.Snapshot.NetworkConnections
            .SingleOrDefault(item => item.Value.Id == request.Profile.Id)?.Value;
        DefinitionStoreResult<StoredDefinition<NetworkConnectionProfile>> result;
        try
        {
            var credentialError = await StorePendingCredentialsAsync(
                request.Profile,
                cancellationToken);
            if (credentialError is not null)
            {
                return Fail(credentialError);
            }

            result = await _catalog.SaveNetworkConnectionAsync(
                request.Profile,
                request.ExpectedRevision,
                cancellationToken);
        }
        catch
        {
            _ = await ResetStoredPendingCredentialsAsync(CancellationToken.None);
            throw;
        }

        if (!result.IsSuccess)
        {
            var cleanupFailures = await ResetStoredPendingCredentialsAsync(
                CancellationToken.None);
            var message = result.Error?.Message ?? "Asura couldn't save the route. Try again.";
            return Fail(cleanupFailures == 0
                ? message
                : message + $" An unused credential couldn't be removed from {PlatformTerms.SecretStore}.");
        }

        var finalReferences = CredentialReferences(request.Profile.Configuration);
        var detachedReferences = original is null
            ? []
            : CredentialReferences(original.Configuration)
                .Except(finalReferences)
                .ToArray();
        var unusedPendingReferences = _pendingCredentials.Values
            .Where(item => item.IsStored && !finalReferences.Contains(item.Reference))
            .Select(item => item.Reference);
        var cleanupFailuresAfterSave = await DeleteCredentialsAsync(
            detachedReferences.Concat(unusedPendingReferences).Distinct(),
            request.Profile.Id,
            CancellationToken.None);
        DisposePendingCredentials();
        ProfileEditor = null;
        ApplyCatalog(_catalog.Snapshot);
        if (cleanupFailuresAfterSave == 0)
        {
            Succeed($"Saved {request.Profile.Name}.");
        }
        else
        {
            Warn($"Saved “{request.Profile.Name}”, but an old credential couldn't be removed from {PlatformTerms.SecretStore}. Delete it in Settings › Security & Secrets.");
        }

        return true;
    }

    public async ValueTask<bool> StoreCredentialAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (IsTestingProfile)
        {
            return Fail("Cancel the test before changing credentials.");
        }

        if (ProfileEditor is not { Credential.SelectedTarget: { } target } editor
            || !editor.Credential.CanStore)
        {
            return Fail("Choose a credential type, label it, and enter its value.");
        }

        if (!CanStoreCredentials)
        {
            return Fail(CredentialVaultStatus);
        }

        if (_pendingCredentials.Remove(target.Target, out var previous))
        {
            if (previous.IsStored
                && await DeleteCredentialAsync(
                    previous.Reference,
                    editor.Id,
                    cancellationToken) is false)
            {
                _pendingCredentials.Add(target.Target, previous);
                return Fail($"The previous credential couldn't be replaced because {PlatformTerms.SecretStore} didn't remove it. Try again.");
            }

            previous.Dispose();
        }

        var reference = SecretRef.New();
        var material = SecretMaterial.TakeOwnership(
            Encoding.UTF8.GetBytes(editor.Credential.Value));
        _pendingCredentials.Add(
            target.Target,
            new PendingNetworkCredential(
                reference,
                editor.Credential.Label,
                target.Kind,
                material));
        editor.ApplyCredential(
            target.Target,
            reference,
            editor.Credential.Label,
            target.Kind);
        editor.Credential.ClearValue();
        editor.CloseCredentialDraft();
        Succeed($"{target.DisplayName} is ready. Save the route to store it in {PlatformTerms.SecretStore}.");
        return true;
    }

    public async ValueTask<bool> TestProfileAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        if (_profileTestTask is { } running)
        {
            _profileTestCancellation?.Cancel();
            _ = await running;
            return false;
        }

        if (_workspaceNetworkRuntime is null)
        {
            SetProfileTestFailure(
                "Test unavailable",
                "Testing a route isn’t available in this version of Asura.");
            return false;
        }

        if (ProfileEditor is not { } editor)
        {
            SetProfileTestFailure(
                "Test unavailable",
                "Open a route before testing it.");
            return false;
        }

        NetworkConnectionProfile profile;
        try
        {
            profile = editor.CreateSaveRequest().Profile;
        }
        catch (InvalidOperationException exception)
        {
            SetProfileTestFailure(
                "Settings need attention",
                FailureReason.Refusal(
                    "network.connection.test.refused",
                    exception,
                    "Asura can’t test the route with these settings. Check each value, then test again."));
            return false;
        }

        if (editor.Credential.CanStore)
        {
            SetProfileTestFailure(
                "Credential not added",
                "Add the entered credential to the route draft before testing.");
            return false;
        }

        var operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _profileTestCancellation = operation;
        IsTestingProfile = true;
        ProfileTestHasError = false;
        ProfileTestStatus = "Testing route";
        ProfileTestDetail = "Preparing credentials…";
        var task = RunProfileTestAsync(editor, profile, operation.Token);
        _profileTestTask = task;
        try
        {
            return await task;
        }
        finally
        {
            if (ReferenceEquals(_profileTestTask, task))
            {
                _profileTestTask = null;
                _profileTestCancellation = null;
                IsTestingProfile = false;
            }

            operation.Dispose();
        }
    }

    public async ValueTask<bool> DeleteProfileAsync(
        NetworkConnectionProfileItemViewModel item,
        CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(item);
        if (IsTestingProfile)
        {
            return Fail("Cancel the test before deleting a route.");
        }

        var stored = _catalog.Snapshot.NetworkConnections
            .SingleOrDefault(candidate => candidate.Value.Id == item.Id);
        if (stored is null)
        {
            return Fail("That route no longer exists.");
        }

        var result = await _catalog.DeleteAsync(
            new DefinitionKey(NetworkConnectionProfile.Kind, item.Id.Value),
            item.Revision,
            cancellationToken);
        if (!result.IsSuccess)
        {
            return Fail(result.Error?.Message ?? "Asura couldn't delete the route. Try again.");
        }

        var cleanupFailures = await DeleteCredentialsAsync(
            CredentialReferences(stored.Value.Configuration),
            item.Id,
            CancellationToken.None);
        if (ProfileEditor?.Id == item.Id)
        {
            cleanupFailures += await DiscardPendingCredentialsAsync(CancellationToken.None);
            ProfileEditor = null;
        }

        ApplyCatalog(_catalog.Snapshot);
        if (cleanupFailures == 0)
        {
            Succeed($"Deleted {item.Name}.");
        }
        else
        {
            Warn($"Deleted “{item.Name}”, but a credential couldn't be removed from {PlatformTerms.SecretStore}. Delete it in Settings › Security & Secrets.");
        }

        return true;
    }

    public async ValueTask<bool> SavePolicyAsync(CancellationToken cancellationToken)
    {
        var saved = await SavePolicyCoreAsync(cancellationToken);
        if (saved)
        {
            Succeed("Saved the default route.");
        }

        return saved;
    }

    private async ValueTask<bool> SavePolicyCoreAsync(CancellationToken cancellationToken)
    {
        ThrowIfDisposed();
        NetworkPolicy policy;
        try
        {
            policy = NetworkPolicyResolver.ResolveApplication(
                Policy.CreatePolicy(),
                _catalog.Snapshot.RoutesIn(workspace: null));
        }
        catch (InvalidOperationException exception)
        {
            return Fail(FailureReason.Refusal(
                "network.policy.save.refused",
                exception,
                "Asura can’t save the network settings yet. Choose an available route, then try again."));
        }

        var settings = new ApplicationNetworkSettings(
            ApplicationNetworkSettings.DefaultId,
            ApplicationNetworkSettings.CurrentSchemaVersion,
            _applicationSettingsName,
            policy);
        var result = await _catalog.SaveApplicationNetworkSettingsAsync(
            settings,
            _policyRevision,
            cancellationToken);
        if (!result.IsSuccess)
        {
            return Fail(result.Error?.Message ?? "Asura couldn't save the network settings. Try again.");
        }

        ApplyCatalog(_catalog.Snapshot);
        if (HasError)
        {
            ClearStatus();
        }

        return true;
    }

    /// <summary>
    /// Throws away unsaved changes to the application route and shows the
    /// stored one again.
    /// </summary>
    public void DiscardPolicyDraft()
    {
        ThrowIfDisposed();
        if (!Policy.IsDirty)
        {
            return;
        }

        var snapshot = _catalog.Snapshot;
        var settings = snapshot.ApplicationNetworkSettings.SingleOrDefault(item =>
            item.Value.Id == ApplicationNetworkSettings.DefaultId)?.Value
            ?? ApplicationNetworkSettings.Default;
        var connections = snapshot.RoutesIn(workspace: null);
        Policy = new(
            connections,
            NetworkPolicyResolver.ResolveApplication(settings.Policy, connections),
            isDirty: false);
    }

    public void ApplyCatalog(DefinitionCatalogSnapshot snapshot)
    {
        ThrowIfDisposed();
        ArgumentNullException.ThrowIfNull(snapshot);
        var storedSettings = snapshot.ApplicationNetworkSettings.SingleOrDefault(item =>
            item.Value.Id == ApplicationNetworkSettings.DefaultId);
        var settings = storedSettings?.Value ?? ApplicationNetworkSettings.Default;
        var profileIdentity = string.Join(
            '|',
            snapshot.NetworkConnections
                .OrderBy(item => item.Value.Id.Value, StringComparer.Ordinal)
                .Select(item => $"{item.Value.Id.Value}:{item.Revision}"));
        var policyRevisionChanged = _policyRevision != storedSettings?.Revision;
        var profilesChanged = !string.Equals(
            _profileCatalogIdentity,
            profileIdentity,
            StringComparison.Ordinal);

        var workspaces = snapshot.Workspaces.Select(item => item.Value).ToArray();

        // The default chooses among the shared routes, and the page lists
        // those; a workspace's own are reached from its Network settings.
        var shared = snapshot.RoutesIn(workspace: null);
        ReplaceProfiles(snapshot.VisibleIn(workspace: null).NetworkConnections, settings.Policy, workspaces);
        WorkspacesWithOwnSettings = WorkspaceSettingsLink.For(
            workspaces,
            WorkspaceSettingsSection.Network,
            workspace => workspace.NetworkOverride is not null);
        var owners = snapshot.NetworkConnections
            .Select(item => snapshot.OwnerOf(item.Value))
            .OfType<WorkspaceId>()
            .ToHashSet();
        WorkspacesWithOwnRoutes = WorkspaceSettingsLink.For(
            workspaces,
            WorkspaceSettingsSection.Network,
            workspace => owners.Contains(workspace.Id));
        MoveTargets = WorkspaceSettingsLink.For(
            workspaces,
            WorkspaceSettingsSection.Network,
            static _ => true);
        if (policyRevisionChanged || profilesChanged)
        {
            // A route being saved as it changes keeps whatever was chosen
            // while the save was in flight; the save that follows stores it.
            var preserveDraft = (!policyRevisionChanged || _policyApplyRunning)
                && Policy.IsDirty
                && Policy.IsValid;
            var policy = NetworkPolicyResolver.ResolveApplication(
                preserveDraft ? Policy.CreatePolicy() : settings.Policy,
                shared);
            Policy = new(
                shared,
                policy,
                isDirty: preserveDraft);
        }

        _policyRevision = storedSettings?.Revision;
        _applicationSettingsName = settings.Name;
        _profileCatalogIdentity = profileIdentity;
    }

    public void ClearStatus()
    {
        HasError = false;
        OperationStatus = null;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _profileTestCancellation?.Cancel();
        DisposePendingCredentials();
        ProfileEditor = null;
        Policy.Changed -= OnPolicyChanged;
        Policy.Dispose();
    }

    private async Task<bool> RunProfileTestAsync(
        NetworkConnectionProfileEditorViewModel editor,
        NetworkConnectionProfile profile,
        CancellationToken cancellationToken)
    {
        IWorkspaceNetworkSession? session = null;
        var succeeded = false;
        var progressGate = new object();
        var acceptsProgress = true;
        try
        {
            cancellationToken.ThrowIfCancellationRequested();
            // A fresh test workspace would register another Tailscale device. Inspect
            // the matching live route instead, without owning or disposing its session.
            var activeSnapshot = profile.ConnectionKind == NetworkConnectionKind.Tailscale
                ? _workspaceNetworkRuntime!.FindConnected(profile)
                : null;
            if (activeSnapshot is null
                && profile.Configuration is NetworkConnectionConfiguration.Tailscale { AuthKeySecret: null })
            {
                SetProfileTestFailure(
                    "Connect in a workspace first",
                    "No workspace is connected through a route with these settings. Save the route and connect from a workspace to sign in, then test here. Testing won't create another Tailscale device.");
                return false;
            }

            var credentialError = await StorePendingCredentialsAsync(
                profile,
                cancellationToken);
            if (credentialError is not null)
            {
                SetProfileTestFailure("Credential unavailable", credentialError);
                return false;
            }

            var policy = new NetworkPolicy(
                [profile.Id],
                profile.Id,
                isEnabled: true,
                killSwitchEnabled: false);
            var update = new WorkspaceNetworkPolicyUpdate(policy, [profile]);
            var progress = new Progress<NetworkConnectionProgress>(item =>
            {
                lock (progressGate)
                {
                    if (acceptsProgress
                        && ReferenceEquals(ProfileEditor, editor)
                        && IsTestingProfile)
                    {
                        ProfileTestStatus = "Testing route";
                        ProfileTestDetail = item.Status;
                    }
                }
            });
            session = activeSnapshot is not null ? null : await _workspaceNetworkRuntime!.OpenAsync(
                new WorkspaceNetworkOpenRequest(
                    WorkspaceInstanceId.New(),
                    update,
                    WorkspaceNetworkPlacement.Host),
                progress,
                cancellationToken);
            lock (progressGate)
            {
                acceptsProgress = false;
                var snapshot = activeSnapshot ?? session!.Snapshot;
                if (snapshot.State == WorkspaceNetworkState.Connected)
                {
                    ProfileTestHasError = false;
                    _profileTestHasResult = true;
                    ProfileTestStatus = activeSnapshot is not null
                        ? "Route already connected"
                        : "Host provider ready";
                    ProfileTestDetail = activeSnapshot is not null
                        ? "A workspace is connected with these Tailscale settings. Its authenticated session is active; no additional sign-in is needed."
                        : profile.ConnectionKind == NetworkConnectionKind.Proxy
                        ? "The proxy passed its check on this computer. Isolated workspace attachment is verified when the route is selected in a workspace."
                        : "The host VPN session is ready. Isolated workspace attachment is verified when the route is selected in a workspace.";
                    succeeded = true;
                }
                else
                {
                    SetProfileTestFailure(
                        "Test failed",
                        snapshot.Error?.Message
                        ?? "Asura couldn't connect. Check the route's settings, then try again.");
                }
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            lock (progressGate)
            {
                acceptsProgress = false;
                SetProfileTestFailure(
                    "Test canceled",
                    "The test was canceled and its temporary connection was closed.");
            }
        }
        catch (Exception)
        {
            lock (progressGate)
            {
                acceptsProgress = false;
                SetProfileTestFailure(
                    "Test failed",
                    "Asura couldn't finish testing the route. Try again.");
            }
        }
        finally
        {
            lock (progressGate)
            {
                acceptsProgress = false;
            }
            if (session is not null)
            {
                try
                {
                    await session.DisposeAsync();
                }
                catch (Exception)
                {
                    succeeded = false;
                    SetProfileTestFailure(
                        "Cleanup failed",
                        "Asura couldn't fully close the test connection. Restart Asura before using this route.");
                }
            }

            var cleanupFailures = await ResetStoredPendingCredentialsAsync(
                CancellationToken.None);
            if (cleanupFailures > 0)
            {
                succeeded = false;
                SetProfileTestFailure(
                    "Credential cleanup failed",
                    $"A temporary test credential couldn't be removed from {PlatformTerms.SecretStore}. Cancel the draft to try again.");
            }
        }

        return succeeded;
    }

    private async Task CancelProfileTestAsync()
    {
        var task = _profileTestTask;
        _profileTestCancellation?.Cancel();
        if (task is not null)
        {
            _ = await task;
        }
    }

    private void OnProfileEditorPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        OnPropertyChanged(nameof(CanTestProfile));
    }

    private void ResetProfileTestPresentation()
    {
        ProfileTestHasError = false;
        ProfileTestStatus = "Not tested";
        ProfileTestDetail =
            "Tests the current draft without saving it.";
        _profileTestHasResult = false;
        PublishProfileTestResult();
    }

    private void SetProfileTestFailure(string status, string detail)
    {
        ReportError(detail, status);
        ProfileTestHasError = true;
        ProfileTestStatus = status;
        ProfileTestDetail = detail;
        _profileTestHasResult = true;
        PublishProfileTestResult();
    }

    private void PublishProfileTestResult()
    {
        OnPropertyChanged(nameof(HasProfileTestResult));
        OnPropertyChanged(nameof(ProfileTestSucceeded));
    }

    private void ReplaceProfiles(
        IReadOnlyList<StoredDefinition<NetworkConnectionProfile>> profiles,
        NetworkPolicy defaultPolicy,
        IReadOnlyList<WorkspaceDefinition> workspaces)
    {
        var projected = profiles
            .OrderBy(item => item.Value.Name, StringComparer.OrdinalIgnoreCase)
            .Select(item => Describe(item, RouteUsage(item.Value.Id, defaultPolicy, workspaces)))
            .ToArray();
        if (Profiles.SequenceEqual(projected))
        {
            return;
        }

        Profiles.Clear();
        foreach (var item in projected)
        {
            Profiles.Add(item);
        }

        OnPropertyChanged(nameof(HasProfiles));
        OnPropertyChanged(nameof(HasNoProfiles));
    }

    private static NetworkConnectionProfileItemViewModel Describe(
        StoredDefinition<NetworkConnectionProfile> stored,
        string usage) =>
        new(
            stored.Value.Id,
            stored.Revision,
            stored.Value.Name,
            stored.Value.ConnectionKind,
            NetworkConnectionPresentation.Summary(stored.Value.Configuration),
            usage);

    /// <summary>
    /// Who sends traffic through a route: the default every workspace follows,
    /// and each workspace whose own settings choose it. A route that is only
    /// offered, or chosen but switched to Direct, carries no traffic and is
    /// not listed.
    /// </summary>
    private static string RouteUsage(
        NetworkConnectionId id,
        NetworkPolicy defaultPolicy,
        IReadOnlyList<WorkspaceDefinition> workspaces)
    {
        static bool Uses(NetworkPolicy policy, NetworkConnectionId id) =>
            policy.IsEnabled && policy.SelectedConnectionId == id;

        var users = workspaces
            .Where(workspace => workspace.NetworkOverride is { } policy && Uses(policy, id))
            .Select(workspace => workspace.Name)
            .Order(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        string?[] parts =
        [
            Uses(defaultPolicy, id) ? "Default route" : null,
            users.Length == 0 ? null : $"Used by {string.Join(", ", users)}",
        ];
        return string.Join(" · ", parts.Where(part => part is not null));
    }

    private bool Fail(string message)
    {
        ReportError(message);
        HasError = true;
        OperationStatus = message;
        return false;
    }

    private void Succeed(string message)
    {
        HasError = false;
        OperationStatus = message;
    }

    private void Warn(string message)
    {
        ReportError(message);
        HasError = true;
        OperationStatus = message;
    }

    private async ValueTask<string?> StorePendingCredentialsAsync(
        NetworkConnectionProfile profile,
        CancellationToken cancellationToken)
    {
        var references = CredentialReferences(profile.Configuration);
        foreach (var pending in _pendingCredentials.Values.Where(item =>
                     references.Contains(item.Reference) && !item.IsStored))
        {
            using var material = pending.Material.Clone();
            var result = await _secretVault.CreateAsync(
                new CreateSecretRequest(
                    pending.Reference,
                    pending.Label,
                    pending.Kind,
                    NetworkCredentialScope(profile.Id),
                    new SecretUsePurpose(
                        SecretUseKind.NetworkConnectionAuthentication,
                        profile.Id.Value)),
                material,
                cancellationToken);
            if (result is SecretVaultResult<SecretMetadata>.Failure failure)
            {
                _ = await ResetStoredPendingCredentialsAsync(CancellationToken.None);
                return failure.Error.Message;
            }

            pending.IsStored = true;
        }

        return null;
    }

    private async ValueTask<int> ResetStoredPendingCredentialsAsync(
        CancellationToken cancellationToken)
    {
        if (ProfileEditor is not { } editor)
        {
            return 0;
        }

        var failures = 0;
        foreach (var pending in _pendingCredentials.Values.Where(item => item.IsStored))
        {
            if (await DeleteCredentialAsync(
                pending.Reference,
                editor.Id,
                cancellationToken))
            {
                pending.IsStored = false;
            }
            else
            {
                failures++;
            }
        }

        return failures;
    }

    private async ValueTask<int> DiscardPendingCredentialsAsync(
        CancellationToken cancellationToken)
    {
        var failures = await ResetStoredPendingCredentialsAsync(cancellationToken);
        DisposePendingCredentials();
        return failures;
    }

    private async ValueTask<int> DeleteCredentialsAsync(
        IEnumerable<SecretRef> references,
        NetworkConnectionId ownerId,
        CancellationToken cancellationToken)
    {
        var failures = 0;
        foreach (var reference in references)
        {
            if (!await DeleteCredentialAsync(reference, ownerId, cancellationToken))
            {
                failures++;
            }
        }

        return failures;
    }

    private async ValueTask<bool> DeleteCredentialAsync(
        SecretRef reference,
        NetworkConnectionId ownerId,
        CancellationToken cancellationToken)
    {
        var result = await _secretVault.DeleteAsync(
            new DeleteSecretRequest(
                reference,
                NetworkCredentialScope(ownerId),
                new SecretUsePurpose(SecretUseKind.UserManagement, ownerId.Value)),
            cancellationToken);
        return result is SecretVaultResult<Unit>.Success;
    }

    private void DisposePendingCredentials()
    {
        foreach (var pending in _pendingCredentials.Values)
        {
            pending.Dispose();
        }

        _pendingCredentials.Clear();
    }

    private static HashSet<SecretRef> CredentialReferences(
        NetworkConnectionConfiguration configuration) => configuration switch
        {
            NetworkConnectionConfiguration.Proxy proxy => Set(proxy.PasswordSecret),
            NetworkConnectionConfiguration.WireGuard wireGuard =>
                [wireGuard.ConfigurationSecret],
            NetworkConnectionConfiguration.OpenVpn openVpn =>
                Set(openVpn.ConfigurationSecret, openVpn.PasswordSecret),
            NetworkConnectionConfiguration.AnyConnect anyConnect =>
                Set(anyConnect.PasswordSecret, anyConnect.ClientCertificateSecret),
            NetworkConnectionConfiguration.Tailscale tailscale => Set(tailscale.AuthKeySecret),
            _ => throw new ArgumentOutOfRangeException(nameof(configuration)),
        };

    private static HashSet<SecretRef> Set(params SecretRef?[] references) =>
        [.. references.OfType<SecretRef>()];

    private static SecretScope NetworkCredentialScope(NetworkConnectionId ownerId) =>
        new(SecretScopeKind.NetworkConnection, ownerId.Value);

    private sealed class PendingNetworkCredential(
        SecretRef reference,
        string label,
        SecretKind kind,
        SecretMaterial material) : IDisposable
    {
        public SecretRef Reference { get; } = reference;

        public string Label { get; } = label;

        public SecretKind Kind { get; } = kind;

        public SecretMaterial Material { get; } = material;

        public bool IsStored { get; set; }

        public void Dispose() => Material.Dispose();
    }

    private void ThrowIfDisposed() => ObjectDisposedException.ThrowIf(_disposed, this);
}
