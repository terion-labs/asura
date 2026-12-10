using System.Runtime.CompilerServices;
using System.Text;
using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public sealed record AiProviderProfileSaveRequest(
    AiProviderProfile Profile,
    long? ExpectedRevision);

public sealed record AiProviderSecretOption(
    SecretRef? Reference,
    string Label,
    string Kind,
    bool IsAvailable)
{
    public string DisplayName => Reference is null
        ? Label
        : IsAvailable
            ? $"{Label} · {Kind}"
            : AgentText.ProviderCredentialMissing(Reference.Value.Value);
}

public sealed record AiProviderIdentityOption(
    AiProviderKind Kind,
    string DisplayName,
    string Category,
    bool IsRuntimeSupported)
{
    public string Availability => IsRuntimeSupported
        ? Category
        : AgentText.ProviderComingSoon(Category);

    public string Summary => $"{DisplayName} · {Availability}";
}

public enum AiProviderEditorAuthenticationMode
{
    ApiKey,
    NoAuthentication,
    OAuthBrowser,
    OAuthDevice,
    AwsCredentialChain,
}

public sealed record AiProviderAuthenticationOption(
    AiProviderEditorAuthenticationMode Mode,
    string Label,
    string Detail);

public sealed record AiProviderAuthenticationLaunch(
    Uri AuthorizationUri,
    Task Completion);

public sealed class AiProviderProfileEditorViewModel : ObservableObject
{
    private readonly IAiProviderProfileRuntime _runtime;
    private readonly IAiProviderAuthenticationRuntime? _authenticationRuntime;
    private readonly AiProviderProfileId _id;
    private readonly SecretRef _pendingSecretReference = SecretRef.New();
    private readonly int _schemaVersion;
    private string _name = string.Empty;
    private AiProviderKind _kind = AiProviderKind.OpenAi;
    private string _endpoint = AiProviderProfile
        .DefaultEndpoint(AiProviderKind.OpenAi)
        .AbsoluteUri;
    private string _defaultModel = string.Empty;
    private int _order;
    private bool _isEnabled = true;
    private AiProviderSecretOption? _selectedCredential;
    private IReadOnlyList<AiProviderAuthenticationOption> _authenticationOptions = [];
    private AiProviderAuthenticationOption? _selectedAuthentication;
    private SecretRef? _oauthSessionReference;
    private CancellationTokenSource? _authenticationAttempt;
    private bool _isAuthenticating;
    private string _authenticationStatus = AgentText.ProviderAuthenticationPrompt;
    private string _deviceCode = string.Empty;
    private string _authenticationUri = string.Empty;
    private bool _isTesting;
    private string _testStatus = CommonText.NotTested;
    private string _testDetail = AgentText.ProviderTestDetailInitial;
    private IReadOnlyList<AiProviderModelDescriptor> _models = [];
    private AiProviderProfile? _modelCatalogProfile;
    private readonly Func<CreateSecretRequest, SecretMaterial, CancellationToken, ValueTask<SecretVaultResult<SecretMetadata>>>? _storeCredential;
    private string _apiKeyValue = string.Empty;
    private string _credentialStatus = string.Empty;
    private bool _isStoringCredential;

    public AiProviderProfileEditorViewModel(
        IAiProviderProfileRuntime runtime,
        IReadOnlyList<SecretMetadataViewModel> secrets,
        AiProviderProfile? existing = null,
        long? expectedRevision = null,
        int suggestedOrder = 0,
        IAiProviderAuthenticationRuntime? authenticationRuntime = null,
        Func<CreateSecretRequest, SecretMaterial, CancellationToken, ValueTask<SecretVaultResult<SecretMetadata>>>? storeCredential = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _authenticationRuntime = authenticationRuntime;
        ArgumentNullException.ThrowIfNull(secrets);
        ExpectedRevision = expectedRevision;
        _storeCredential = storeCredential;
        _id = existing?.Id ?? AiProviderProfileId.New();
        _schemaVersion = existing?.SchemaVersion ?? AiProviderProfile.CurrentSchemaVersion;
        ProviderKinds = Enum.GetValues<AiProviderKind>();
        ProviderOptions = [.. AiProviderCatalog.Definitions
            .Select(definition => new AiProviderIdentityOption(
                definition.Identity,
                definition.DisplayName,
                CategoryName(definition.Category),
                definition.IsRuntimeSupported))];
        SecretOptions = BuildSecretOptions(secrets, existing);
        _selectedCredential = SecretOptions[0];
        _order = suggestedOrder;

        if (existing is null)
        {
            RebuildAuthenticationOptions(DefaultAuthenticationMode(_kind));
            return;
        }

        _name = existing.Name;
        _kind = existing.ProviderKind;
        _endpoint = existing.Endpoint.AbsoluteUri;
        _defaultModel = existing.DefaultModel;
        _order = existing.Order;
        _isEnabled = existing.IsEnabled;
        _modelCatalogProfile = existing;
        _models = [.. existing.DiscoveredModelIds
            .Select(id =>
            {
                var metadata = existing.DiscoveredModels.SingleOrDefault(model => string.Equals(model.Id, id, StringComparison.Ordinal));
                return new AiProviderModelDescriptor(id, metadata?.DisplayName ?? id,
                    metadata?.ReasoningEfforts is { Count: > 0 } efforts
                        ? [AgentReasoningEffort.Automatic, .. efforts]
                        : null,
                    contextWindowTokens: metadata?.ContextWindowTokens);
            })];
        var existingMode = existing.Authentication switch
        {
            AiProviderAuthentication.None =>
                AiProviderEditorAuthenticationMode.NoAuthentication,
            AiProviderAuthentication.ApiKey =>
                AiProviderEditorAuthenticationMode.ApiKey,
            AiProviderAuthentication.OAuth { Flow: AiProviderOAuthFlow.Browser } =>
                AiProviderEditorAuthenticationMode.OAuthBrowser,
            AiProviderAuthentication.OAuth =>
                AiProviderEditorAuthenticationMode.OAuthDevice,
            AiProviderAuthentication.AwsCredentialChain =>
                AiProviderEditorAuthenticationMode.AwsCredentialChain,
            _ => throw new ArgumentOutOfRangeException(nameof(existing)),
        };
        if (existing.Authentication is AiProviderAuthentication.ApiKey apiKey)
        {
            _selectedCredential = SecretOptions.First(option =>
                option.Reference == apiKey.Secret);
        }

        if (existing.Authentication is AiProviderAuthentication.OAuth oauth)
        {
            _oauthSessionReference = oauth.Session;
            _authenticationStatus = AgentText.ProviderOAuthSessionStored(PlatformTerms.SecretStore);
        }

        RebuildAuthenticationOptions(existingMode);
    }

    public long? ExpectedRevision { get; }

    public bool IsEditing => ExpectedRevision is not null;

    public string EditorTitle => IsEditing ? AgentText.ProviderEditTitle : AgentText.ProviderNewTitle;

    public string ProfileId => _id.Value;

    public IReadOnlyList<AiProviderKind> ProviderKinds { get; }

    public IReadOnlyList<AiProviderIdentityOption> ProviderOptions { get; }

    public IReadOnlyList<AiProviderSecretOption> SecretOptions { get; private set; }

    public bool HasSingleCredentialOption => SecretOptions.Count == 1;

    public bool HasMultipleCredentialOptions => SecretOptions.Count > 1;

    public string Name
    {
        get => _name;
        set => SetProperty(ref _name, value);
    }

    public AiProviderKind Kind
    {
        get => _kind;
        set
        {
            if (!SetProperty(ref _kind, value))
            {
                return;
            }

            Endpoint = AiProviderProfile.DefaultEndpoint(value).AbsoluteUri;
            DefaultModel = string.Empty;
            _oauthSessionReference = null;
            RebuildAuthenticationOptions(DefaultAuthenticationMode(value));
            OnPropertyChanged(nameof(CanDisableAuthentication));
            OnPropertyChanged(nameof(SelectedProvider));
            OnPropertyChanged(nameof(ProviderProtocol));
            OnPropertyChanged(nameof(ProviderCategory));
            OnPropertyChanged(nameof(IsProviderRuntimeSupported));
            OnPropertyChanged(nameof(ProviderAvailability));
            OnPropertyChanged(nameof(CanTest));
            OnPropertyChanged(nameof(IsInteractiveAuthenticationAvailable));
            OnPropertyChanged(nameof(CanAuthenticate));
        }
    }

    public AiProviderIdentityOption SelectedProvider
    {
        get => ProviderOptions.Single(option => option.Kind == Kind);
        set => Kind = value.Kind;
    }

    /// <summary>
    /// The API this provider is reached through, by the name its vendor gives
    /// it, as one sentence under the Provider choice. Several providers speak
    /// the same API, which is what makes the line worth showing.
    /// </summary>
    public string ProviderProtocol =>
        AgentText.ProviderUsesProtocol(ProtocolDisplayName(AiProviderCatalog.Get(Kind).Protocol));

    public string ProviderCategory => AiProviderCatalog.Get(Kind).Category.ToString();

    public bool IsProviderRuntimeSupported => AiProviderCatalog.Get(Kind).IsRuntimeSupported;

    public string ProviderAvailability => IsProviderRuntimeSupported
        ? AgentText.ProviderAvailable
        : AgentText.ProviderNotSupported;

    public string Endpoint
    {
        get => _endpoint;
        set => SetProperty(ref _endpoint, value);
    }

    public string DefaultModel
    {
        get => _defaultModel;
        set => SetProperty(ref _defaultModel, value);
    }

    public int Order
    {
        get => _order;
        set => SetProperty(ref _order, value);
    }

    public bool IsEnabled
    {
        get => _isEnabled;
        set => SetProperty(ref _isEnabled, value);
    }

    public bool UseNoAuthentication
    {
        get => SelectedAuthentication?.Mode
            == AiProviderEditorAuthenticationMode.NoAuthentication;
        set => SelectAuthenticationMode(
            value
                ? AiProviderEditorAuthenticationMode.NoAuthentication
                : AiProviderEditorAuthenticationMode.ApiKey);
    }

    public bool CanDisableAuthentication => AiProviderCatalog.Get(Kind)
        .AuthenticationMethods
        .HasFlag(AiProviderAuthenticationMethod.NoAuthentication);

    public bool UsesCredential => SelectedAuthentication?.Mode
        == AiProviderEditorAuthenticationMode.ApiKey;

    public IReadOnlyList<AiProviderAuthenticationOption> AuthenticationOptions
    {
        get => _authenticationOptions;
        private set
        {
            if (SetProperty(ref _authenticationOptions, value))
            {
                OnPropertyChanged(nameof(HasSingleAuthenticationOption));
                OnPropertyChanged(nameof(HasMultipleAuthenticationOptions));
            }
        }
    }

    public bool HasSingleAuthenticationOption => AuthenticationOptions.Count == 1;

    public bool HasMultipleAuthenticationOptions => AuthenticationOptions.Count > 1;

    public AiProviderAuthenticationOption? SelectedAuthentication
    {
        get => _selectedAuthentication;
        set
        {
            if (!SetProperty(ref _selectedAuthentication, value))
            {
                return;
            }

            CancelAuthenticationAttempt();
            if (UsesInteractiveAuthentication)
            {
                Endpoint = AiProviderProfile.DefaultEndpoint(Kind).AbsoluteUri;
            }

            OnPropertyChanged(nameof(UseNoAuthentication));
            OnPropertyChanged(nameof(UsesCredential));
            OnPropertyChanged(nameof(UsesInteractiveAuthentication));
            OnPropertyChanged(nameof(IsEndpointEditable));
            OnPropertyChanged(nameof(EndpointPolicy));
            OnPropertyChanged(nameof(IsInteractiveAuthenticationAvailable));
            OnPropertyChanged(nameof(CanAuthenticate));
            OnPropertyChanged(nameof(AuthenticationButtonLabel));
            RefreshAuthenticationAvailability();
        }
    }

    public bool UsesInteractiveAuthentication => SelectedAuthentication?.Mode
        is AiProviderEditorAuthenticationMode.OAuthBrowser
        or AiProviderEditorAuthenticationMode.OAuthDevice;

    public bool IsEndpointEditable => !UsesInteractiveAuthentication;

    public string EndpointPolicy => UsesInteractiveAuthentication
        ? AgentText.ProviderEndpointPolicyOAuth
        : AgentText.ProviderEndpointPolicy;

    public bool IsInteractiveAuthenticationAvailable =>
        UsesInteractiveAuthentication
        && ResolveAuthenticationAvailability().IsAvailable;

    public bool CanAuthenticate => UsesInteractiveAuthentication
        && IsProviderRuntimeSupported
        && _authenticationRuntime is not null
        && IsInteractiveAuthenticationAvailable
        && !IsAuthenticating;

    public string AuthenticationButtonLabel => SelectedAuthentication?.Mode
        == AiProviderEditorAuthenticationMode.OAuthBrowser
            ? AgentText.ProviderConnectInBrowser
            : AgentText.ProviderConnectWithDeviceCode;

    public bool IsAuthenticating
    {
        get => _isAuthenticating;
        private set
        {
            if (SetProperty(ref _isAuthenticating, value))
            {
                OnPropertyChanged(nameof(CanAuthenticate));
            }
        }
    }

    public string AuthenticationStatus
    {
        get => _authenticationStatus;
        private set => SetProperty(ref _authenticationStatus, value);
    }

    public string DeviceCode
    {
        get => _deviceCode;
        private set
        {
            if (SetProperty(ref _deviceCode, value))
            {
                OnPropertyChanged(nameof(HasDeviceCode));
            }
        }
    }

    public bool HasDeviceCode => DeviceCode.Length > 0;

    public string AuthenticationUri
    {
        get => _authenticationUri;
        private set => SetProperty(ref _authenticationUri, value);
    }

    public AiProviderSecretOption? SelectedCredential
    {
        get => _selectedCredential;
        set
        {
            // Rebuilding the picker briefly writes null through its two-way binding.
            if (value is not null)
            {
                SetProperty(ref _selectedCredential, value);
            }
        }
    }

    public string ApiKeyValue
    {
        get => _apiKeyValue;
        set
        {
            if (SetProperty(ref _apiKeyValue, value))
            {
                OnPropertyChanged(nameof(CanStoreCredential));
            }
        }
    }

    public string CredentialStatus
    {
        get => _credentialStatus;
        private set => SetProperty(ref _credentialStatus, value);
    }

    public bool IsStoringCredential
    {
        get => _isStoringCredential;
        private set
        {
            if (SetProperty(ref _isStoringCredential, value))
            {
                OnPropertyChanged(nameof(CanTest));
                OnPropertyChanged(nameof(CanStoreCredential));
            }
        }
    }

    public bool CanStoreCredential => _storeCredential is not null
        && !IsStoringCredential && !IsTesting && ApiKeyValue.Length > 0;

    public async Task<bool> StoreApiKeyAsync(CancellationToken cancellationToken)
    {
        if (!UsesCredential || !CanStoreCredential)
        {
            CredentialStatus = AgentText.ProviderEnterApiKeyFirst;
            return false;
        }

        IsStoringCredential = true;
        try
        {
            var request = new CreateSecretRequest(SecretRef.New(), $"{Required(Name, AgentText.ProviderNameRequired)} API key",
                SecretKind.ApiKey, new SecretScope(SecretScopeKind.AiProvider, _id.Value),
                new SecretUsePurpose(SecretUseKind.UserManagement, _id.Value));
            using var material = SecretMaterial.TakeOwnership(Encoding.UTF8.GetBytes(ApiKeyValue));
            ApiKeyValue = string.Empty;
            var result = await _storeCredential!(request, material, cancellationToken);
            if (result is not SecretVaultResult<SecretMetadata>.Success success)
            {
                CredentialStatus = AgentText.ProviderStoreKeyFailedLocked(PlatformTerms.SecretStore);
                ReportError(CredentialStatus);
                return false;
            }

            // Create a fresh entry, never overwrite a key another saved profile may still use.
            var option = new AiProviderSecretOption(success.Value.Reference, success.Value.Label, AgentText.ProviderSecretKindApiKey, true);
            SecretOptions = [.. SecretOptions, option];
            _selectedCredential = option;
            OnPropertyChanged(nameof(SecretOptions));
            OnPropertyChanged(nameof(SelectedCredential));
            OnPropertyChanged(nameof(HasSingleCredentialOption));
            OnPropertyChanged(nameof(HasMultipleCredentialOptions));
            CredentialStatus = AgentText.ProviderKeyStored(PlatformTerms.SecretStore);
            return true;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            CredentialStatus = AgentText.ProviderStoreKeyCanceled;
            return false;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            CredentialStatus = AgentText.ProviderStoreKeyFailed;
            ReportError(CredentialStatus);
            return false;
        }
        finally
        {
            ApiKeyValue = string.Empty;
            IsStoringCredential = false;
        }
    }

    public bool IsTesting
    {
        get => _isTesting;
        private set
        {
            if (SetProperty(ref _isTesting, value))
            {
                OnPropertyChanged(nameof(CanTest));
                OnPropertyChanged(nameof(CanStoreCredential));
            }
        }
    }

    public bool CanTest => IsProviderRuntimeSupported && !IsTesting && !IsStoringCredential;

    public string TestStatus
    {
        get => _testStatus;
        private set => SetProperty(ref _testStatus, value);
    }

    public string TestDetail
    {
        get => _testDetail;
        private set => SetProperty(ref _testDetail, value);
    }

    public IReadOnlyList<AiProviderModelDescriptor> Models
    {
        get => _models;
        private set
        {
            if (SetProperty(ref _models, value))
            {
                OnPropertyChanged(nameof(HasModels));
            }
        }
    }

    public bool HasModels => Models.Count > 0;

    public AiProviderProfileSaveRequest CreateSaveRequest()
    {
        if (UsesCredential && ApiKeyValue.Length > 0)
        {
            throw InvalidField.Exception(
                nameof(ApiKeyValue),
                AgentText.ProviderStoreKeyBeforeSaving);
        }

        return new(BuildProfile(), ExpectedRevision);
    }

    public async Task<AiProviderProfileSaveRequest?> PrepareSaveAsync(CancellationToken cancellationToken)
    {
        if (IsTesting || IsStoringCredential
            || (UsesCredential && ApiKeyValue.Length > 0 && !await StoreApiKeyAsync(cancellationToken)))
        {
            return null;
        }

        return CreateSaveRequest();
    }

    public async ValueTask<AiProviderAuthenticationLaunch?> BeginAuthenticationAsync(
        CancellationToken cancellationToken)
    {
        if (_authenticationRuntime is null || !UsesInteractiveAuthentication)
        {
            throw new InvalidOperationException(
                "Interactive authentication is unavailable for this provider.");
        }

        var availability = ResolveAuthenticationAvailability();
        if (!availability.IsAvailable)
        {
            AuthenticationStatus = availability.Message;
            return null;
        }

        if (IsAuthenticating)
        {
            throw new InvalidOperationException("Authentication is already in progress.");
        }

        var attempt = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken);
        _authenticationAttempt = attempt;
        IsAuthenticating = true;
        DeviceCode = string.Empty;
        AuthenticationUri = string.Empty;
        AuthenticationStatus = AgentText.ProviderStartingAuthentication;
        try
        {
            if (SelectedAuthentication!.Mode
                == AiProviderEditorAuthenticationMode.OAuthBrowser)
            {
                var authorization = await _authenticationRuntime.StartBrowserAsync(
                    _id,
                    attempt.Token);
                if (!ReferenceEquals(_authenticationAttempt, attempt))
                {
                    CompleteAuthenticationAttempt(attempt, status: null);
                    return null;
                }

                AuthenticationUri = authorization.AuthorizationUri.AbsoluteUri;
                AuthenticationStatus = AgentText.ProviderCompleteInBrowser;
                return new AiProviderAuthenticationLaunch(
                    authorization.AuthorizationUri,
                    ObserveAuthenticationAsync(authorization.Completion, attempt));
            }

            var device = await _authenticationRuntime.StartDeviceAsync(
                _id,
                Kind,
                attempt.Token);
            if (!ReferenceEquals(_authenticationAttempt, attempt))
            {
                CompleteAuthenticationAttempt(attempt, status: null);
                return null;
            }

            DeviceCode = device.UserCode;
            AuthenticationUri = device.VerificationUri.AbsoluteUri;
            AuthenticationStatus =
                AgentText.ProviderEnterDeviceCode;
            return new AiProviderAuthenticationLaunch(
                device.VerificationUri,
                ObserveAuthenticationAsync(device.Completion, attempt));
        }
        catch (OperationCanceledException)
        {
            CompleteAuthenticationAttempt(
                attempt,
                AgentText.ProviderAuthenticationCanceled);
            return null;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            CompleteAuthenticationAttempt(
                attempt,
                AgentText.ProviderSignInStartFailed);
            ReportError(AuthenticationStatus);
            return null;
        }
    }

    public async Task TestAsync(CancellationToken cancellationToken)
    {
        if (IsTesting || IsStoringCredential)
        {
            return;
        }

        if (!IsProviderRuntimeSupported)
        {
            TestStatus = AgentText.ProviderUnavailableStatus;
            TestDetail = ProviderAvailability;
            return;
        }

        if (UsesCredential && ApiKeyValue.Length > 0 && !await StoreApiKeyAsync(cancellationToken))
        {
            return;
        }

        AiProviderProfile profile;
        try
        {
            // Discovery does not send a model ID. The temporary value satisfies
            // the durable profile invariant until the provider returns its list.
            profile = BuildProfile(string.IsNullOrWhiteSpace(DefaultModel) ? "discovery-only" : null);
        }
        catch (Exception exception) when (exception is ArgumentException or UriFormatException)
        {
            TestStatus = CommonText.ValidationFailed;
            TestDetail = DescribeRefusal(
                exception,
                AgentText.ProviderTestCannotStart);
            ReportError(TestDetail, TestStatus);
            return;
        }

        IsTesting = true;
        TestStatus = AgentText.ProviderTesting;
        TestDetail = AgentText.ProviderLoadingModels;
        try
        {
            var result = await _runtime.TestAsync(profile, cancellationToken);
            if (result.Models.Count > 0)
            {
                // Discovery can succeed even when the chosen default model is unavailable.
                _modelCatalogProfile = profile;
                Models = result.Models;
                if (string.IsNullOrWhiteSpace(DefaultModel)
                    && (result.IsSuccess || result.ErrorCode == AiProviderRuntimeErrorCode.ModelUnavailable))
                {
                    DefaultModel = result.Models[0].Id;
                    if (result.ErrorCode == AiProviderRuntimeErrorCode.ModelUnavailable)
                    {
                        result = result with
                        {
                            IsSuccess = true,
                            Code = "ai_provider_test_succeeded",
                            Message = AgentText.ProviderConnectedModels(Name, result.Models.Count),
                            ErrorCode = null,
                        };
                    }
                }
            }
            TestStatus = !result.IsSuccess
                ? AgentText.ProviderTestFailed
                : string.Equals(result.Code, "ai_provider_test_configuration_valid"
, StringComparison.Ordinal) ? AgentText.ProviderConfigurationValid
                    : AgentText.ProviderConnected;
            TestDetail = result.Message;
            if (!result.IsSuccess)
            {
                ReportError(TestDetail, TestStatus);
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            TestStatus = AgentText.ProviderTestCanceledStatus;
            TestDetail = AgentText.ProviderTestCanceledDetail;
        }
        catch (Exception)
        {
            TestStatus = AgentText.ProviderTestFailed;
            TestDetail = AgentText.ProviderTestUnfinished;
            ReportError(TestDetail, TestStatus);
        }
        finally
        {
            IsTesting = false;
        }
    }

    /// <summary>
    /// Why the form's values can't make a provider. The editor's own messages
    /// are shown as written; a profile rule's argument check is developer
    /// text, so it goes to diagnostics and <paramref name="fallback"/> is shown.
    /// </summary>
    internal static string DescribeRefusal(Exception exception, string fallback) =>
        FailureReason.Refusal("ai-provider.editor.refused", exception, fallback);

    private AiProviderProfile BuildProfile(string? discoveryModel = null)
    {
        if (!IsProviderRuntimeSupported)
        {
            throw FailureReason.Readable(new ArgumentException(ProviderAvailability));
        }

        if (!Uri.TryCreate(Required(Endpoint, AgentText.ProviderEndpointRequired), UriKind.Absolute, out var endpoint))
        {
            throw InvalidField.Exception(nameof(Endpoint), AgentText.ProviderEndpointInvalid);
        }

        if (UseNoAuthentication && !CanDisableAuthentication)
        {
            throw FailureReason.Readable(new ArgumentException(
                AgentText.ProviderNoAuthenticationNotAllowed));
        }

        var authentication = SelectedAuthentication?.Mode switch
        {
            AiProviderEditorAuthenticationMode.NoAuthentication =>
                (AiProviderAuthentication)new AiProviderAuthentication.None(),
            AiProviderEditorAuthenticationMode.ApiKey =>
                new AiProviderAuthentication.ApiKey(
                    SelectedCredential?.Reference ?? _pendingSecretReference),
            AiProviderEditorAuthenticationMode.OAuthBrowser =>
                new AiProviderAuthentication.OAuth(
                    RequireOAuthSession(),
                    AiProviderOAuthFlow.Browser),
            AiProviderEditorAuthenticationMode.OAuthDevice =>
                new AiProviderAuthentication.OAuth(
                    RequireOAuthSession(),
                    AiProviderOAuthFlow.Device),
            AiProviderEditorAuthenticationMode.AwsCredentialChain =>
                new AiProviderAuthentication.AwsCredentialChain(),
            _ => throw FailureReason.Readable(new ArgumentException(AgentText.ProviderChooseAuthentication)),
        };
        var keepModelMetadata = _modelCatalogProfile is { } tested
                && tested.ProviderKind == Kind
                && string.Equals(tested.Endpoint.AbsoluteUri,
                    endpoint.AbsoluteUri.EndsWith('/') ? endpoint.AbsoluteUri : endpoint.AbsoluteUri + "/",
                    StringComparison.Ordinal)
                && tested.Authentication == authentication;
        return new AiProviderProfile(
            _id,
            _schemaVersion,
            Required(Name, AgentText.ProviderNameRequired),
            Kind,
            endpoint,
            authentication,
            discoveryModel ?? Required(DefaultModel, AgentText.ProviderDefaultModelRequired),
            Order,
            IsEnabled,
            discoveredModelIds: keepModelMetadata ? Models.Select(model => model.Id).ToArray() : [],
            discoveredModels: keepModelMetadata
                ? Models.Select(model => new AiProviderModelMetadata(
                    model.Id, model.DisplayName, model.ContextWindowTokens,
                    model.SupportedReasoningEfforts.Length > 1
                        ? [.. model.SupportedReasoningEfforts.Where(effort => effort != AgentReasoningEffort.Automatic)]
                        : null)).ToArray()
                : []);
    }

    private async Task ObserveAuthenticationAsync(
        Task<AiProviderAuthenticationResult> completion,
        CancellationTokenSource attempt)
    {
        try
        {
            var result = await completion;
            if (!ReferenceEquals(_authenticationAttempt, attempt))
            {
                return;
            }

            if (result.Succeeded && result.Session is { } session)
            {
                _oauthSessionReference = session;
                AuthenticationStatus = AgentText.ProviderSignInSessionStored(PlatformTerms.SecretStore);
            }
            else
            {
                AuthenticationStatus = SafeAuthenticationMessage(result);
                ReportError(AuthenticationStatus);
            }
        }
        catch (OperationCanceledException)
        {
            if (ReferenceEquals(_authenticationAttempt, attempt))
            {
                AuthenticationStatus = AgentText.ProviderAuthenticationCanceled;
            }
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            if (ReferenceEquals(_authenticationAttempt, attempt))
            {
                AuthenticationStatus = AgentText.ProviderAuthenticationFailed;
                ReportError(AuthenticationStatus);
            }
        }
        finally
        {
            CompleteAuthenticationAttempt(attempt, status: null);
        }
    }

    private void CancelAuthenticationAttempt()
    {
        var attempt = _authenticationAttempt;
        if (attempt is null)
        {
            return;
        }

        _authenticationAttempt = null;
        attempt.Cancel();
        IsAuthenticating = false;
        DeviceCode = string.Empty;
        AuthenticationUri = string.Empty;
    }

    private void CompleteAuthenticationAttempt(
        CancellationTokenSource attempt,
        string? status)
    {
        if (ReferenceEquals(_authenticationAttempt, attempt))
        {
            _authenticationAttempt = null;
            if (status is not null)
            {
                AuthenticationStatus = status;
            }

            IsAuthenticating = false;
        }

        attempt.Dispose();
    }

    private static string SafeAuthenticationMessage(
        AiProviderAuthenticationResult result) => result.StableCode switch
        {
            "ai_provider_authentication_cancelled" => AgentText.ProviderAuthenticationCanceled,
            "ai_provider_authentication_denied" => AgentText.ProviderAuthenticationDenied,
            "ai_provider_device_code_expired" => AgentText.ProviderDeviceCodeExpired,
            "ai_provider_oauth_token_exchange_rejected" =>
                AgentText.ProviderOAuthExchangeRejected,
            "ai_provider_oauth_token_exchange_unavailable" =>
                AgentText.ProviderOAuthExchangeUnavailable,
            "ai_provider_oauth_token_exchange_invalid_response" =>
                AgentText.ProviderOAuthInvalidResponse,
            "ai_provider_oauth_token_response_missing_access_token" =>
                AgentText.ProviderOAuthMissingAccessToken,
            "ai_provider_oauth_token_response_missing_refresh_token" =>
                AgentText.ProviderOAuthMissingRefreshToken,
            "ai_provider_oauth_token_response_invalid_expiry" =>
                AgentText.ProviderOAuthInvalidExpiry,
            "ai_provider_oauth_session_store_failed" =>
                AgentText.ProviderOAuthStoreFailed(PlatformTerms.SecretStore),
            _ => AgentText.ProviderAuthenticationFailed,
        };

    private AiProviderAuthenticationAvailability ResolveAuthenticationAvailability()
    {
        if (!UsesInteractiveAuthentication)
        {
            return AiProviderAuthenticationAvailability.Available;
        }

        if (_authenticationRuntime is null)
        {
            return new AiProviderAuthenticationAvailability(
                false,
                "ai_provider_authentication_runtime_unavailable",
                AgentText.ProviderInteractiveUnavailableBuild);
        }

        var flow = SelectedAuthentication!.Mode
            == AiProviderEditorAuthenticationMode.OAuthBrowser
                ? AiProviderOAuthFlow.Browser
                : AiProviderOAuthFlow.Device;
        return _authenticationRuntime.GetAvailability(Kind, flow);
    }

    private void RefreshAuthenticationAvailability()
    {
        if (!UsesInteractiveAuthentication || _oauthSessionReference is not null)
        {
            return;
        }

        var availability = ResolveAuthenticationAvailability();
        AuthenticationStatus = availability.IsAvailable
            ? AgentText.ProviderReadyToAuthenticate
            : availability.Message;
    }

    private SecretRef RequireOAuthSession() =>
        _oauthSessionReference
        ?? throw FailureReason.Readable(new ArgumentException(
            AgentText.ProviderConnectBeforeSaving));

    private void RebuildAuthenticationOptions(
        AiProviderEditorAuthenticationMode preferred)
    {
        var methods = AiProviderCatalog.Get(Kind).AuthenticationMethods;
        var options = new List<AiProviderAuthenticationOption>();
        AddAuthenticationOption(
            options,
            methods,
            AiProviderAuthenticationMethod.ApiKey,
            AiProviderEditorAuthenticationMode.ApiKey,
            AgentText.ProviderAuthApiKey,
            AgentText.ProviderAuthApiKeyDetail(PlatformTerms.SecretStore));
        AddAuthenticationOption(
            options,
            methods,
            AiProviderAuthenticationMethod.OAuthBrowser,
            AiProviderEditorAuthenticationMode.OAuthBrowser,
            AgentText.ProviderAuthBrowser,
            AgentText.ProviderAuthBrowserDetail(PlatformTerms.SecretStore));
        AddAuthenticationOption(
            options,
            methods,
            AiProviderAuthenticationMethod.OAuthDevice,
            AiProviderEditorAuthenticationMode.OAuthDevice,
            AgentText.ProviderAuthDevice,
            AgentText.ProviderAuthDeviceDetail);
        AddAuthenticationOption(
            options,
            methods,
            AiProviderAuthenticationMethod.NoAuthentication,
            AiProviderEditorAuthenticationMode.NoAuthentication,
            AgentText.ProviderAuthNone,
            AgentText.ProviderAuthNoneDetail);
        AddAuthenticationOption(
            options,
            methods,
            AiProviderAuthenticationMethod.AwsCredentialChain,
            AiProviderEditorAuthenticationMode.AwsCredentialChain,
            AgentText.ProviderAuthAws,
            AgentText.ProviderAuthAwsDetail);
        AuthenticationOptions = options.AsReadOnly();
        SelectedAuthentication = options.FirstOrDefault(option => option.Mode == preferred)
            ?? options.FirstOrDefault();
    }

    private void SelectAuthenticationMode(AiProviderEditorAuthenticationMode mode)
    {
        var option = AuthenticationOptions.FirstOrDefault(item => item.Mode == mode);
        if (option is null)
        {
            if (mode == AiProviderEditorAuthenticationMode.ApiKey)
            {
                return;
            }

            throw new ArgumentException(
                "The selected provider doesn't support this authentication method.");
        }

        SelectedAuthentication = option;
    }

    private static void AddAuthenticationOption(
        ICollection<AiProviderAuthenticationOption> options,
        AiProviderAuthenticationMethod available,
        AiProviderAuthenticationMethod required,
        AiProviderEditorAuthenticationMode mode,
        string label,
        string detail)
    {
        if (available.HasFlag(required))
        {
            options.Add(new AiProviderAuthenticationOption(mode, label, detail));
        }
    }

    private static AiProviderEditorAuthenticationMode DefaultAuthenticationMode(
        AiProviderKind kind) => kind switch
        {
            AiProviderKind.GitHubCopilot =>
                AiProviderEditorAuthenticationMode.OAuthDevice,
            AiProviderKind.Bedrock =>
                AiProviderEditorAuthenticationMode.AwsCredentialChain,
            AiProviderKind.Ollama or AiProviderKind.OpenAiCompatible =>
                AiProviderEditorAuthenticationMode.NoAuthentication,
            _ => AiProviderEditorAuthenticationMode.ApiKey,
        };

    internal static string ProtocolDisplayName(AiProviderProtocol protocol) => protocol switch
    {
        AiProviderProtocol.AnthropicMessages => "Anthropic Messages API",
        AiProviderProtocol.OpenAiResponses => "OpenAI Responses API",
        AiProviderProtocol.OpenAiChatCompletions => "OpenAI Chat Completions API",
        AiProviderProtocol.GitHubCopilot => "GitHub Copilot API",
        AiProviderProtocol.GoogleGenerativeAi => "Gemini API",
        AiProviderProtocol.AmazonBedrockConverse => "Amazon Bedrock Converse API",
        _ => throw new ArgumentOutOfRangeException(nameof(protocol), protocol, null),
    };

    private IReadOnlyList<AiProviderSecretOption> BuildSecretOptions(
        IReadOnlyList<SecretMetadataViewModel> secrets,
        AiProviderProfile? existing)
    {
        var options = new List<AiProviderSecretOption>
        {
            new(
                null,
                existing is null
                    ? AgentText.ProviderAddApiKeyBelow
                    : AgentText.ProviderAddNewApiKeyBelow,
                AgentText.ProviderSecretKindApiKey,
                true),
        };
        options.AddRange(secrets
            .Where(item => item.SecretScope.Kind == SecretScopeKind.AiProvider
                && string.Equals(item.SecretScope.OwnerId, _id.Value, StringComparison.Ordinal))
            .OrderBy(item => item.Label, DisplayOrder.Instance)
            .Select(item => new AiProviderSecretOption(
                item.Reference,
                item.Label,
                item.Kind,
                true)));
        if (existing?.Authentication is AiProviderAuthentication.ApiKey apiKey
            && options.All(item => item.Reference != apiKey.Secret))
        {
            options.Add(new AiProviderSecretOption(
                apiKey.Secret,
                AgentText.ProviderMissingCredential,
                CommonText.Unavailable,
                false));
        }

        return options.AsReadOnly();
    }

    /// <summary>
    /// The trimmed value, or a failure naming the field it came from — the
    /// property passed in — so the editor can show it under that field.
    /// </summary>
    private static string Required(
        string value,
        string message,
        [CallerArgumentExpression(nameof(value))] string field = "")
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            throw InvalidField.Exception(field, message);
        }

        return value.Trim();
    }

    private static string CategoryName(AiProviderCategory category) => category switch
    {
        AiProviderCategory.Direct => AgentText.ProviderCategoryDirect,
        AiProviderCategory.Gateway => AgentText.ProviderCategoryGateway,
        AiProviderCategory.Local => AgentText.ProviderCategoryLocal,
        AiProviderCategory.Custom => CommonText.Custom,
        _ => category.ToString(),
    };
}
