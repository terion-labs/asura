using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Globalization;
using Asura.App.Controls;
using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public sealed record AgentChatMessageViewModel(
    AgentChatMessageRole Role,
    string Content,
    string? ReasoningSummary = null,
    AgentChatUsage? Usage = null,
    IReadOnlyList<AgentChatImage>? Images = null,
    AgentReasoningEffort? RequestedReasoningEffort = null,
    AgentConversationForkPoint? ForkPoint = null,
    AgentChatMessageKind Kind = AgentChatMessageKind.Message,
    IReadOnlyList<string>? Files = null,
    IReadOnlyList<ChatHiddenReference>? HiddenReferences = null,
    IAgentChatSecretRuntime? SecretRuntime = null,
    int DisclosedHiddenCount = 0,
    string? DisclosureDestination = null,
    string? ChatMessageId = null) : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;
    private bool _exposeSecretsOnNextRequest;
    private string _nextDisclosureDestination = string.Empty;

    // UI subscriptions and the next-request lock state do not change a
    // committed message. Fresh snapshot lists must not recreate its controls.
    internal bool HasSamePresentation(AgentChatMessage other, string? disclosureDestination) =>
        Role == other.Role && string.Equals(Content, other.Content, StringComparison.Ordinal)
        && string.Equals(ReasoningSummary, other.ReasoningSummary, StringComparison.Ordinal) && Usage == other.Usage
        && RequestedReasoningEffort == other.RequestedReasoningEffort
        && ForkPoint == other.ForkPoint && Kind == other.Kind
        && string.Equals(ChatMessageId, other.ChatMessageId, StringComparison.Ordinal)
        && DisclosedHiddenCount == other.DisclosedHiddenCount
        && string.Equals(DisclosureDestination, disclosureDestination, StringComparison.Ordinal)
        && (Files ?? []).SequenceEqual(other.Files ?? [], StringComparer.Ordinal)
        && (HiddenReferences ?? []).SequenceEqual(other.HiddenReferences ?? [])
        && SameImages(Images ?? [], other.Images ?? []);

    private static bool SameImages(IReadOnlyList<AgentChatImage> first, IReadOnlyList<AgentChatImage> second)
    {
        if (first.Count != second.Count)
        {
            return false;
        }
        for (var index = 0; index < first.Count; index++)
        {
            var left = first[index];
            var right = second[index];
            if (!string.Equals(left.FileName, right.FileName, StringComparison.Ordinal)
                || !string.Equals(left.MediaType, right.MediaType, StringComparison.Ordinal)
                || left.ByteLength != right.ByteLength)
            {
                return false;
            }
            if (!ReferenceEquals(left.Attachment, right.Attachment)
                && (left.Attachment is null || right.Attachment is null
                    || !left.Attachment.Content.SequenceEqual(right.Attachment.Content)))
            {
                return false;
            }
        }
        return true;
    }

    public string NextDisclosureDestination
    {
        get => _nextDisclosureDestination;
        set
        {
            if (string.Equals(_nextDisclosureDestination, value, StringComparison.Ordinal))
            {
                return;
            }
            _nextDisclosureDestination = value;
            PropertyChanged?.Invoke(this, new(nameof(NextDisclosureDestination)));
            PropertyChanged?.Invoke(this, new(nameof(SecretDisclosureExplanation)));
        }
    }

    public bool HasHiddenSecrets => HiddenReferences is { Count: > 0 } && ChatMessageId is not null;

    public bool ExposeSecretsOnNextRequest
    {
        get => _exposeSecretsOnNextRequest;
        set
        {
            if (_exposeSecretsOnNextRequest == value)
            {
                return;
            }
            _exposeSecretsOnNextRequest = value;
            PropertyChanged?.Invoke(this, new(nameof(ExposeSecretsOnNextRequest)));
            PropertyChanged?.Invoke(this, new(nameof(SecretDisclosureExplanation)));
        }
    }

    public string SecretDisclosureExplanation => (ExposeSecretsOnNextRequest
        ? AgentText.SecretsWillBeSent(NextDisclosureDestination)
        : AgentText.SecretsWillStayHidden)
        + (HasDisclosureReceipt ? " " + AgentText.SecretsPreviouslySent(DisclosureDestination ?? string.Empty) : string.Empty);

    public bool IsUser => Role == AgentChatMessageRole.User;

    public bool HasDisclosureReceipt => HasHiddenSecrets && DisclosedHiddenCount > 0;

    public bool IsAssistant => Role == AgentChatMessageRole.Assistant;

    public bool IsUserMessage => IsUser && Kind == AgentChatMessageKind.Message;

    public bool IsAssistantMessage => IsAssistant && Kind == AgentChatMessageKind.Message;

    public bool IsQuestionOrAnswer => Kind is AgentChatMessageKind.Question or AgentChatMessageKind.Answer;

    public string QuestionAnswerLabel => Kind == AgentChatMessageKind.Question ? AgentText.QuestionLabel : AgentText.YourAnswerLabel;

    public string QuestionAnswerCopyName => Kind == AgentChatMessageKind.Question ? AgentText.CopyQuestionName : AgentText.CopyYourAnswerName;

    public string Author => IsUser ? AgentText.AuthorYou : "Asura";

    public bool HasReasoningSummary =>
        IsAssistant && !string.IsNullOrWhiteSpace(ReasoningSummary);

    public string ReasoningSummaryDisplay =>
        AgentReasoningSummaryPresentation.Format(ReasoningSummary);

    public bool HasUsage => IsAssistant && Usage is not null;

    public bool HasMessageText => !string.IsNullOrWhiteSpace(Content);

    public bool CanFork => IsAssistant && HasMessageText && ForkPoint is not null;

    // Every count on a message's usage line, total included, in the
    // reader's own digit grouping: "1,204" or "1 204", never a mix.
    private static string Tokens(long count) =>
        count.ToString("N0", CultureInfo.CurrentCulture);

    public bool HasReasoningRequest =>
        IsAssistant
        && (RequestedReasoningEffort is not null and not AgentReasoningEffort.Automatic
            || Usage?.ReasoningTokens > 0);

    public bool HasFiles => IsUser && Files is { Count: > 0 };

    public string FilesLabel => Files is null ? string.Empty : AgentText.MessageFiles(ListText.Join(Files));

    public bool HasImages => IsUser && Images is { Count: > 0 };

    public string UsageLabel => Usage is not { } usage
        ? string.Empty
        : AgentText.UsageTotals(AgentText.TokenCount(usage.TotalTokens), Tokens(usage.InputTokens), Tokens(usage.OutputTokens))
            + (usage.CachedInputTokens > 0
                ? " · " + AgentText.UsageCached(Tokens(usage.CachedInputTokens))
                : string.Empty)
            + (usage.ReasoningTokens > 0
                ? " · " + AgentText.UsageReasoning(Tokens(usage.ReasoningTokens))
                : string.Empty);

    public string ReasoningRequestLabel
    {
        get
        {
            if (RequestedReasoningEffort == AgentReasoningEffort.Off)
            {
                return AgentText.ReasoningOff;
            }

            var effort = RequestedReasoningEffort ?? AgentReasoningEffort.Automatic;
            var key = effort switch
            {
                AgentReasoningEffort.Automatic => "automatic",
                AgentReasoningEffort.Minimal => "minimal",
                AgentReasoningEffort.Low => "low",
                AgentReasoningEffort.Medium => "medium",
                AgentReasoningEffort.High => "high",
                AgentReasoningEffort.ExtraHigh => "extraHigh",
                AgentReasoningEffort.Max => "max",
                _ => "other",
            };
            if (Usage is not { } usage)
            {
                return AgentText.ReasoningRequested(key);
            }

            return AgentText.ReasoningRequestedReported(key, Tokens(usage.ReasoningTokens));
        }
    }

    public string ReasoningTitle => Usage?.ReasoningTokens > 0
        ? AgentText.ReasonedTokens(Tokens(Usage.ReasoningTokens))
        : RequestedReasoningEffort is { } effort
            && effort is not AgentReasoningEffort.Automatic
            ? AgentText.ReasonedEffort(ReasoningEffortLabel(effort))
            : AgentText.ReasoningTitle;

    private static string ReasoningEffortLabel(AgentReasoningEffort effort) => effort switch
    {
        AgentReasoningEffort.Off => CommonText.Off,
        AgentReasoningEffort.Automatic => AgentText.ReasoningEffortAutomatic,
        AgentReasoningEffort.Minimal => AgentText.ReasoningEffortMinimal,
        AgentReasoningEffort.Low => AgentText.ReasoningEffortLow,
        AgentReasoningEffort.Medium => AgentText.ReasoningEffortMedium,
        AgentReasoningEffort.High => AgentText.ReasoningEffortHigh,
        AgentReasoningEffort.ExtraHigh => AgentText.ReasoningEffortExtraHigh,
        AgentReasoningEffort.Max => AgentText.ReasoningEffortMax,
        _ => AgentText.ReasoningTitle,
    };
}

public sealed record AgentReasoningEffortOption(
    AgentReasoningEffort Value,
    string Label);

public sealed record AgentServiceTierOption(
    AgentServiceTier Value,
    string Label);

/// <summary>
/// One row of the model menu. <see cref="IsCurrent"/> is the model the agent
/// uses now, the row the menu checks; the list's own selection is only where
/// the keyboard is until Return or a click chooses it.
/// </summary>
public sealed record AgentModelPickerItemViewModel(
    AiProviderModelDescriptor Model,
    string ProviderName,
    bool IsFavorite,
    bool IsCurrent = false)
{
    public string Id => Model.Id;

    public string DisplayName => Model.DisplayName;

    /// <summary>
    /// What VoiceOver reads for the row. The check mark is only drawn, so the
    /// name and the item status both say which model is in use.
    /// </summary>
    public string AccessibleName => IsCurrent
        ? AgentText.ModelRowCurrentName(DisplayName, ProviderName)
        : $"{DisplayName}, {ProviderName}";

    public string AccessibleStatus => IsCurrent ? AgentText.CurrentModelStatus : string.Empty;

    public string FavoriteAccessibleName => IsFavorite
        ? AgentText.FavoriteRemoveName(DisplayName)
        : AgentText.FavoriteAddName(DisplayName);
}

public sealed record AgentConversationItemViewModel(
    AgentRunId RunId,
    string Title,
    string Model,
    string UpdatedAt,
    bool IsCurrent,
    GovernedAgentConversationAvailability Availability)
{
    public bool IsAvailable =>
        Availability is GovernedAgentConversationAvailability.Available
            or GovernedAgentConversationAvailability.Partial;

    public string Details => Availability switch
    {
        GovernedAgentConversationAvailability.Available => $"{Model} · {UpdatedAt}",
        GovernedAgentConversationAvailability.Partial =>
            AgentText.ConversationPartial(UpdatedAt),
        GovernedAgentConversationAvailability.Corrupt =>
            AgentText.ConversationDamaged(UpdatedAt),
        GovernedAgentConversationAvailability.Unavailable =>
            AgentText.ConversationTemporarilyUnavailable(UpdatedAt),
        _ => AgentText.ConversationUnavailable(UpdatedAt),
    };

    /// <summary>
    /// What the row does when pressed. A row that can't be opened is named
    /// with its state; it is in the list only to be deleted.
    /// </summary>
    public string AccessibleName => IsAvailable
        ? AgentText.OpenConversationName(Title)
        : $"{Title}, {Details}";
}

public sealed record AgentHistoryRetentionOption(
    string DisplayName,
    int MaximumRuns,
    TimeSpan MaximumAge)
{
    public string Description =>
        AgentText.HistoryRetentionDescription(MaximumRuns, WholeDays(MaximumAge));

    internal static long WholeDays(TimeSpan age) =>
        (long)Math.Round(age.TotalDays, MidpointRounding.AwayFromZero);
}

public sealed record AgentApprovalArgumentViewModel(
    string Name,
    string DisplayValue,
    bool IsSensitive)
{
    public string DisplayName => Name switch
    {
        "address" => AgentText.ApprovalArgumentDestination,
        "session_id" => AgentText.ApprovalArgumentSession,
        "window_id" => AgentText.ApprovalArgumentWindow,
        "workspace_id" => CommonText.Workspace,
        "tab_id" => AgentText.ApprovalArgumentTab,
        "panel_id" => AgentText.ApprovalArgumentPanel,
        "kind" => CommonText.Type,
        "operation_detail" => CommonText.Description,
        "orientation" => AgentText.ApprovalArgumentSplit,
        "offset" => AgentText.ApprovalArgumentStartingAt,
        "reviewed_json" => AgentText.ApprovalArgumentReviewedJson,
        "url_pattern" => AgentText.ApprovalArgumentUrlPattern,
        "resource" => AgentText.ApprovalArgumentResource,
        "change" => AgentText.ApprovalArgumentChange,
        "preview" => AgentText.ApprovalArgumentPreview,
        _ => Humanize(Name),
    };

    /// <summary>
    /// Values that identify or bind an action rather than describe it: the
    /// panel, tab, and session it routes to, the tool that runs it, opaque
    /// references, and revision stamps. The card's heading already says what
    /// runs and where, so these stay in Details.
    /// </summary>
    public bool IsRoutingIdentifier =>
        Name is "session_id" or "window_id" or "workspace_id" or "tab_id"
            or "panel_id" or "operation" or "reference" or "uid"
            or "resource_version"
        || Name.EndsWith("_ref", StringComparison.Ordinal)
        || Name.EndsWith("_id", StringComparison.Ordinal)
        || Name.EndsWith("_identity", StringComparison.Ordinal)
        || Name.EndsWith("_revision", StringComparison.Ordinal)
        || Name.EndsWith("_epoch", StringComparison.Ordinal);

    // "maximum_matches" → "Maximum matches", "timeout_ms" → "Timeout (ms)".
    private static string Humanize(string name)
    {
        var words = name.Split('_', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => word switch
            {
                "url" => "URL",
                "uid" => "UID",
                "id" => "ID",
                "json" => "JSON",
                "http" => "HTTP",
                "ms" => "(ms)",
                { Length: 1 } => word.ToUpperInvariant(),
                _ => word,
            })
            .ToArray();
        if (words.Length == 0)
        {
            return name;
        }

        words[0] = char.ToUpperInvariant(words[0][0]) + words[0][1..];
        return string.Join(' ', words);
    }
}

/// <summary>One labelled fact in an approval's Details: a label over its value.</summary>
public sealed record AgentApprovalFactViewModel(string Label, string Value);

public sealed record AgentApprovalCardViewModel(
    AgentApprovalId Id,
    string ToolName,
    string ToolTitle,
    AgentActionRisk RiskLevel,
    string Permission,
    string TargetTitle,
    string ExactTarget,
    string Host,
    string WorkingDirectory,
    IReadOnlyList<AgentApprovalArgumentViewModel> Arguments,
    string ExpiresAt,
    bool TemporarilyYieldsTerminalInput)
{
    public bool HasArguments => Arguments.Count > 0;

    public string Risk => AgentPolicyPresentation.RiskName(RiskLevel);

    /// <summary>The place the action runs, without identifiers or jargon.</summary>
    public string TargetDisplayTitle { get; init; } = AgentTargetPresentation.HumanTitle(TargetTitle);

    /// <summary>
    /// Where the action runs, level by level and by title, for Details. Set
    /// from the exact target and the run's context; on its own it is the one
    /// human title.
    /// </summary>
    public IReadOnlyList<AgentApprovalFactViewModel> TargetPlace { get; init; } = [];

    public IReadOnlyList<AgentApprovalFactViewModel> TargetFacts =>
        TargetPlace.Count > 0 ? TargetPlace : [new(AgentText.ApprovalTargetFact, TargetDisplayTitle)];

    public string? WorkspaceName { get; init; }

    public string ApprovalDestination => string.IsNullOrEmpty(WorkspaceName)
        || string.Equals(TargetDisplayTitle, WorkspaceName, StringComparison.Ordinal)
        ? TargetDisplayTitle
        : $"{TargetDisplayTitle} · {CommonText.Workspace} · {WorkspaceName}";

    public string AccessibleName =>
        AgentText.ApprovalCardName(ToolTitle, ApprovalDestination, Risk);

    public IReadOnlyList<AgentApprovalArgumentViewModel> ActionArguments =>
        [.. Arguments.Where(argument => !argument.IsRoutingIdentifier)];

    /// <summary>
    /// The identifiers that bind the decision — panel, session, revision —
    /// kept for Technical Details, never for the card itself.
    /// </summary>
    public IReadOnlyList<AgentApprovalArgumentViewModel> RoutingArguments =>
        [.. Arguments.Where(argument => argument.IsRoutingIdentifier)];

    public bool HasRoutingArguments => Arguments.Any(argument => argument.IsRoutingIdentifier);

    public bool HasActionArguments => Arguments.Any(argument => !argument.IsRoutingIdentifier);

    public bool HasHost => !string.Equals(Host, AgentText.NotReported, StringComparison.Ordinal);

    public bool HasWorkingDirectory => !string.Equals(WorkingDirectory, AgentText.NotReported, StringComparison.Ordinal);

    public bool IsHighRisk => RiskLevel is AgentActionRisk.Destructive or AgentActionRisk.Privileged;

    public string InputYieldWarning =>
        AgentText.InputYieldWarning;
}

public sealed record AgentToolActivityViewModel(
    string ToolName,
    string ToolTitle,
    AgentActionRisk RiskLevel,
    string TargetTitle,
    bool CancellationRequested,
    PanelInstanceId? PanelId)
{
    public string Risk => AgentPolicyPresentation.RiskName(RiskLevel);

    /// <summary>The place the action runs, without identifiers or jargon.</summary>
    public string TargetDisplayTitle { get; init; } = AgentTargetPresentation.HumanTitle(TargetTitle);
}

/// <summary>
/// Immutable presentation copy of one bounded, run-local progress report.
/// The message remains untrusted display text and is never promoted to chat
/// history or durable audit evidence.
/// </summary>
public sealed record AgentProgressViewModel
{
    public AgentProgressViewModel(GovernedAgentProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        Message = string.Concat(progress.Message);
        Percent = progress.Percent;
        ContentOrigin = progress.ContentOrigin;
    }

    public string Message { get; }

    public int? Percent { get; }

    public string ContentOrigin { get; }

    public bool HasPercent => Percent.HasValue;

    public bool IsIndeterminate => !HasPercent;

    public double ProgressValue => Percent.GetValueOrDefault();

    public string PercentLabel => Percent is { } percent
        ? PercentText.Format(percent)
        : string.Empty;

    public string AccessibleName => Percent is { } percent
        ? AgentText.ProgressNamePercent(Message, PercentText.Spoken(percent))
        : AgentText.ProgressNameInProgress(Message);
}

/// <summary>
/// Presentation-only copy of a bounded model clarification. It never
/// participates in approval or authority.
/// </summary>
public sealed record AgentQuestionCardViewModel
{
    public AgentQuestionCardViewModel(GovernedAgentQuestion question)
    {
        ArgumentNullException.ThrowIfNull(question);
        Id = question.Id;
        Question = string.Concat(question.Question);
        ExpiresAt = DateText.Format(question.ExpiresAtUtc);
        ContentOrigin = question.ContentOrigin;
    }

    public AgentQuestionId Id { get; }

    public string Question { get; }

    public string ExpiresAt { get; }

    public string ContentOrigin { get; }

    public string AccessibleName =>
        AgentText.QuestionCardName(Question, ExpiresAt);
}

/// <summary>
/// Presentation-only copy of one authenticated request to change a single
/// run-local capability from Off to Ask. Every visible value originates from
/// trusted runtime metadata; model prose is deliberately absent.
/// </summary>
public sealed record AgentCapabilityRequestCardViewModel(
    AgentCapabilityRequestId Id,
    string DisplayTitle,
    string CapabilityToken,
    string TargetTitle,
    string ExactTarget,
    IReadOnlyList<string> AffectedToolTitles,
    string ExpiresAt)
{
    public string GrantWarning =>
        AgentText.CapabilityGrantWarning;

    public string AccessibleName =>
        AgentText.CapabilityRequestName(DisplayTitle, TargetTitle, ExpiresAt);
}

/// <summary>
/// A desktop tool call waiting for the system to let Asura operate other
/// applications (ADR 0061). Everything shown is Asura's own text: the
/// request carries nothing the model wrote.
/// </summary>
/// <param name="Id">The runtime's id for this wait.</param>
/// <param name="SettingsList">What this computer's settings call the list Asura is turned on in.</param>
/// <param name="OffersSystemSettings">Whether Asura can open that list itself, which only a Mac can.</param>
public sealed record AgentDesktopAccessCardViewModel(
    Guid Id,
    string SettingsList,
    bool OffersSystemSettings)
{
    public string Heading => AgentText.DesktopAccessTitle;

    public string Instructions => OffersSystemSettings
        ? AgentText.DesktopAccessInstructionsMac(SettingsList)
        : AgentText.DesktopAccessInstructionsOther;

    public string Reassurance =>
        AgentText.DesktopAccessReassurance;

    public string OpenSystemSettingsName => AgentText.DesktopAccessOpenListName(SettingsList);

    public string AccessibleName => $"{Heading}. {Instructions}";
}

/// <summary>
/// One recorded action or permission change. Every visible value is in words;
/// <see cref="Details"/> holds the identifiers that bind the record to one
/// exact action, shown only when asked for.
/// </summary>
public sealed record AgentAuditEntryViewModel(
    string Kind,
    string Title,
    string Outcome,
    string Summary,
    string Timeline,
    string Result,
    string OccurredAt,
    IReadOnlyList<AgentApprovalFactViewModel> Details)
{
    public bool HasSummary => Summary.Length > 0;

    public bool HasTimeline => Timeline.Length > 0;

    public bool HasResult => Result.Length > 0;

    public bool HasDetails => Details.Count > 0;

    public string AccessibleName => string.Join(
        "; ",
        new[] { Title, Outcome, Summary, Timeline, Result, OccurredAt }
            .Where(part => part.Length > 0));
}

public sealed record AgentContextItemViewModel(
    PanelKind Kind,
    string Title,
    string TabTitle,
    string ExactIdentity,
    string Context,
    string State,
    string Operations,
    string AccessibleName);

public sealed record AgentPolicyCapabilityViewModel(
    string Capability,
    string Permission)
{
    public string AccessibleName => $"{Capability} · {Permission}";
}

public sealed record AgentPolicyComparisonViewModel(
    string Capability,
    string Baseline,
    string Run,
    string Effective)
{
    public bool HasDifference =>
        !string.Equals(Baseline, Run, StringComparison.Ordinal)
        || !string.Equals(Run, Effective, StringComparison.Ordinal);

    public string AccessibleName =>
        AgentText.PolicyComparisonName(Capability, Baseline, Run, Effective);
}

public sealed record AgentYoloAuthorityViewModel(
    string Scope,
    string Duration,
    string ExpiresAt)
{
    public string Warning =>
        AgentText.YoloWarning;
}

public sealed partial class AgentChatViewModel : ObservableObject, IDisposable
{
    internal static string AskForApprovalModeTitle => AgentText.ApprovalModeAskMenu;

    internal static string FullAccessModeTitle => AgentText.ApprovalModeFullAccessMenu;

    private static readonly TimeSpan MinimumStreamingRefreshInterval =
        TimeSpan.FromMilliseconds(33);
    private static string PendingCapabilityNotice => AgentText.PendingCapabilityNotice;
    private static readonly IReadOnlyList<AgentReasoningEffortOption>
        AllReasoningEffortOptions = Array.AsReadOnly<AgentReasoningEffortOption>(
        [
            new(AgentReasoningEffort.Automatic, CommonText.Auto),
            new(AgentReasoningEffort.Off, CommonText.Off),
            new(AgentReasoningEffort.Minimal, AgentText.ReasoningEffortMinimal),
            new(AgentReasoningEffort.Low, AgentText.ReasoningEffortLow),
            new(AgentReasoningEffort.Medium, AgentText.ReasoningEffortMedium),
            new(AgentReasoningEffort.High, AgentText.ReasoningEffortHigh),
            new(AgentReasoningEffort.ExtraHigh, AgentText.ReasoningEffortOptionExtraHigh),
            new(AgentReasoningEffort.Max, AgentText.ReasoningEffortMax),
        ]);
    private static readonly IReadOnlyList<AgentServiceTierOption>
        AllServiceTierOptions = Array.AsReadOnly<AgentServiceTierOption>(
        [
            new(AgentServiceTier.Automatic, CommonText.Auto),
            new(AgentServiceTier.Default, AgentText.ServiceTierStandard),
            new(AgentServiceTier.Flex, AgentText.ServiceTierFlex),
            new(AgentServiceTier.Priority, AgentText.ServiceTierPriority),
        ]);
    /// <summary>The selector option, with its name, for one effort level.</summary>
    internal static AgentReasoningEffortOption ReasoningEffortOption(AgentReasoningEffort effort) =>
        AllReasoningEffortOptions.First(option => option.Value == effort);

    private static readonly IReadOnlyList<AgentHistoryRetentionOption>
        AllHistoryRetentionOptions = Array.AsReadOnly<AgentHistoryRetentionOption>(
        [
            new(AgentText.HistoryRetentionCompact, 10, TimeSpan.FromDays(30)),
            new(AgentText.HistoryRetentionBalanced, 50, TimeSpan.FromDays(90)),
            new(AgentText.HistoryRetentionExtended, 200, TimeSpan.FromDays(365)),
        ]);

    private readonly IGovernedAgentRuntime _runtime;
    private readonly IAiProviderProfileRuntime _profiles;
    private readonly IUiThreadDispatcher _dispatcher;
    private readonly IAgentRunAuditReader? _auditReader;
    private readonly IAgentModelFavoriteStore? _favoriteStore;

    // The name of a file provider profile by its ID, as the Files panel shows
    // it, or null when the profile no longer exists.
    private readonly Func<string, string?>? _fileProviderName;
    private readonly CancellationTokenSource _lifetime = new();
    private readonly HashSet<AiProviderProfileId> _metadataDiscoveryStarted = [];
    private readonly object _sendGate = new();
    private Task _activeSend = Task.CompletedTask;
    private AiProviderProfileDescriptor? _selectedProvider;
    private AiProviderModelDescriptor? _selectedModel;
    private bool _modelSelectionExplicit;
    private IReadOnlyList<AiProviderModelDescriptor> _models = [];
    private string _modelSearch = string.Empty;
    private string _conversationSearch = string.Empty;
    private bool _isDiscoveringModels;
    private string _modelDiscoveryStatus = string.Empty;
    private long? _contextTokensUsed;
    private readonly HashSet<AgentModelFavorite> _favoriteModels = [];
    private IReadOnlyList<AgentReasoningEffortOption> _reasoningEfforts =
        Array.AsReadOnly([AllReasoningEffortOptions[0]]);
    private AgentReasoningEffortOption _selectedReasoningEffort =
        AllReasoningEffortOptions[0];
    private IReadOnlyList<AgentServiceTierOption> _serviceTiers = [];
    private AgentServiceTierOption _selectedServiceTier = AllServiceTierOptions[0];
    private string _prompt = string.Empty;
    private string _status = string.Empty;
    private string _announcement = string.Empty;
    private string _provisionalAssistantText = string.Empty;
    private string _provisionalReasoningSummary = string.Empty;
    private string _questionResponseDraft = string.Empty;
    private string _targetTitle = AgentText.NoPanelSelected;
    private string _exactTarget = string.Empty;
    private string _connectionBoundary = string.Empty;
    private string _workingDirectory = string.Empty;
    private string _capabilityNotice = PendingCapabilityNotice;
    private string _effectivePolicyProvider;
    private string _effectivePolicyModel;
    private long _policyGeneration = 1;
    private GovernedAgentState _state;
    private AgentApprovalCardViewModel? _pendingApproval;
    private AgentQuestionCardViewModel? _pendingQuestion;
    private AgentCapabilityRequestCardViewModel? _pendingCapabilityRequest;
    private AgentDesktopAccessCardViewModel? _pendingDesktopAccess;
    private readonly Func<Uri, Task<bool>>? _openMacSystemSettings;
    private readonly string _macSystemSettingsList;
    private bool _systemSettingsDidNotOpen;
    private AgentToolActivityViewModel? _activeTool;
    private AgentToolActivityViewModel? _panelActivity;
    private AgentProgressViewModel? _currentProgress;
    private AgentYoloAuthorityViewModel? _yoloAuthority;
    private bool _fullAccessSelected;
    private long _approvalRevision;
    private bool _approvalModeChangePending;
    private AgentRunId? _runId;
    private AgentRunId? _auditRunId;
    private AgentRunAuditCursor? _nextAuditCursor;
    private CancellationTokenSource? _auditCancellation;
    private string _auditStatus = AgentText.AuditExpandToLoad;
    private AgentPermission _terminalMutationPermission = AgentPermission.Ask;
    private bool _terminalMutationAvailable;
    private bool _runtimeCanSend = true;
    private bool _runtimeCanCompact;
    private bool _compactInFlight;
    private string _compactionStatus = string.Empty;
    private bool _runtimeCanQueueFollowUp;
    private int _queuedFollowUpCount;
    private bool _runtimeCanStop;
    private bool _isRunBound;
    private bool _runHasTerminal;
    private bool _isContextInspectorExpanded;
    private bool _isAuditExpanded;
    private bool _isAuditLoading;
    private bool _hasActionActivity;
    private bool _actionCancellationInFlight;
    private bool _decisionInFlight;
    private bool _questionResponseInFlight;
    private bool _capabilityDecisionInFlight;
    private bool _policyChangeInFlight;
    private bool _stopInFlight;
    private bool _clearInFlight;
    private bool _disposed;
    private int _refreshPending;
    private int _refreshLoopRunning;
    private AgentPolicy _effectivePolicy;
    private AgentRunHistoryRetention? _historyRetention;
    private AgentHistoryRetentionOption _selectedHistoryRetentionOption =
        AllHistoryRetentionOptions[1];
    private bool _isHistoryRetentionLoading;
    private bool _isHistoryRetentionSaving;
    private bool _isHistoryExporting;
    private string _agentHistoryStatus = AgentText.AgentHistoryLoading;

    /// <summary>
    /// Raised once when an active turn reaches a terminal presentation state.
    /// The event carries no provider or transcript data; workspace owners use
    /// it only to surface completion while their workspace is in the background.
    /// </summary>
    public event EventHandler? RunFinished;

    public AgentChatViewModel(
        IGovernedAgentRuntime runtime,
        IAiProviderProfileRuntime profiles,
        IUiThreadDispatcher dispatcher,
        IAgentRunAuditReader? auditReader = null,
        IAgentModelFavoriteStore? favoriteStore = null,
        Func<Uri, Task<bool>>? openMacSystemSettings = null,
        string? macSystemSettingsList = null,
        Func<string, string?>? fileProviderName = null)
    {
        _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
        _fileProviderName = fileProviderName;
        _openMacSystemSettings = openMacSystemSettings;
        _macSystemSettingsList = macSystemSettingsList
            ?? AgentDesktopAccessSettingsViewModel.MacAccessibilityList;
        _profiles = profiles ?? throw new ArgumentNullException(nameof(profiles));
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _auditReader = auditReader;
        _favoriteStore = favoriteStore;
        _effectivePolicy = runtime.Snapshot.EffectivePolicy;
        _effectivePolicyProvider = _effectivePolicy.Provider;
        _effectivePolicyModel = _effectivePolicy.Model;
        CompactCommand = new AsyncActionCommand(() => CompactAsync(_lifetime.Token), () => CanCompact);
        _runtime.Changed += OnRuntimeChanged;
        _profiles.ProfilesChanged += OnProfilesChanged;
        if (_favoriteStore is not null)
        {
            _favoriteStore.Changed += OnFavoriteModelsChanged;
            _ = LoadFavoriteModelsAsync(_lifetime.Token);
        }

        _autoRuntime = runtime as IAgentAutoRouteRuntime;
        WatchAutoRoute();

        Refresh();
        _ = RestoreLatestConversationAsync(_lifetime.Token);
        _ = LoadHistoryRetentionAsync(_lifetime.Token);
    }

    private async Task RestoreLatestConversationAsync(CancellationToken cancellationToken)
    {
        try
        {
            await _runtime.RestoreLatestConversationAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    public ObservableCollection<AiProviderProfileDescriptor> Providers { get; } = [];

    public ObservableCollection<AgentChatMessageViewModel> Messages { get; } = [];

    private bool _sendRawSecrets;
    public bool SendRawSecrets
    {
        get => _sendRawSecrets;
        set
        {
            if (SetProperty(ref _sendRawSecrets, value))
            {
                OnPropertyChanged(nameof(SendRawSecretsHelp));
            }
        }
    }

    public string SendRawSecretsExplanation =>
        AgentText.SendRawSecretsExplanation(SelectedProvider?.Name ?? AgentText.SelectedProviderFallback, SelectedModelName);

    /// <summary>
    /// The tooltip reflects the current choice. The checkbox's help text
    /// keeps the full rules available to assistive technology.
    /// </summary>
    public string SendRawSecretsHelp => SendRawSecrets
        ? AgentText.SendRawSecretsHelpOn(SelectedProvider?.Name ?? AgentText.SelectedProviderFallback, SelectedModelName)
        : AgentText.SendRawSecretsHelpOff;

    private string? DisclosureDestinationLabel(string? destination)
    {
        if (destination is null)
        {
            return null;
        }
        var provider = Providers.FirstOrDefault(candidate => destination.StartsWith(candidate.Id.Value + "/", StringComparison.Ordinal));
        return provider is null ? destination : provider.Name + " / " + destination[(provider.Id.Value.Length + 1)..];
    }

    internal void ResetHiddenDisclosure()
    {
        SendRawSecrets = false;
        foreach (var message in Messages)
        {
            message.ExposeSecretsOnNextRequest = false;
            message.NextDisclosureDestination = $"{SelectedProvider?.Name ?? AgentText.SelectedProviderFallback} / {SelectedModelName}";
        }
        OnPropertyChanged(nameof(SendRawSecretsExplanation));
        OnPropertyChanged(nameof(SendRawSecretsHelp));
    }

    private System.Collections.Immutable.ImmutableArray<ChatHiddenReference> RawSecretReferences(string prompt)
    {
        var draft = SendRawSecrets ? (_runtime as IAgentChatSecretRuntime)?.ProtectDraft(prompt) : null;
        return [.. Messages.Where(message => message.ExposeSecretsOnNextRequest)
            .SelectMany(message => message.HiddenReferences ?? [])
            .Concat(draft?.References ?? []).Distinct()];
    }

    public void ToggleMessageSecrets(AgentChatMessageViewModel message)
    {
        if (Messages.Contains(message) && message.HasHiddenSecrets && CanEnterPrompt)
        {
            message.ExposeSecretsOnNextRequest = !message.ExposeSecretsOnNextRequest;
        }
    }

    public ObservableCollection<AgentQueuedFollowUpViewModel> QueuedFollowUps { get; } = [];

    public ObservableCollection<AgentConversationItemViewModel> Conversations { get; } = [];

    public ObservableCollection<AgentConversationItemViewModel> FilteredConversations { get; } = [];

    public ObservableCollection<AgentModelPickerItemViewModel> FilteredModels { get; } = [];

    public bool HasNoModelMatches => FilteredModels.Count == 0;

    public string ConversationSearch
    {
        get => _conversationSearch;
        set
        {
            if (SetProperty(ref _conversationSearch, value ?? string.Empty))
            {
                RefreshFilteredConversations();
            }
        }
    }

    public ObservableCollection<AgentContextItemViewModel> ContextItems { get; } = [];

    public ObservableCollection<AgentPolicyCapabilityViewModel> EffectivePolicyCapabilities
    { get; } = [];

    public ObservableCollection<AgentPolicyComparisonViewModel> PolicyComparison
    { get; } = [];

    public ObservableCollection<AgentAuditEntryViewModel> AuditEntries { get; } = [];

    public ObservableCollection<AgentImageAttachment> PendingImages { get; } = [];

    public ObservableCollection<AgentFileAttachment> PendingFiles { get; } = [];

    public bool HasPendingFiles => PendingFiles.Count > 0;

    public bool CanAttachFiles => SelectedProvider is not null
        && State is GovernedAgentState.Ready or GovernedAgentState.Cancelled
        && !_clearInFlight
        && !_autoRouteInFlight;

    public ValueTask<AgentFileAttachment> ImportFileAsync(string name, ReadOnlyMemory<byte> bytes, CancellationToken token)
    {
        if (!CanAttachFiles || _runtime is not IAgentAttachmentRuntime { SupportsFileAttachments: true } attachments)
        {
            throw FailureReason.Readable(new InvalidOperationException(AgentText.FileAttachmentsUnavailable));
        }
        return attachments.ImportAttachmentAsync(name, bytes, token);
    }

    public void AddPendingFiles(IEnumerable<AgentFileAttachment> files)
    {
        var batch = AgentFileAttachment.CopyBatch(PendingFiles.Concat(files));
        if (batch.Length + PendingImages.Count > AgentFileAttachment.MaximumPerMessage)
        {
            throw FailureReason.Readable(new InvalidOperationException(AgentText.AttachmentLimit));
        }
        PendingFiles.Clear();
        foreach (var file in batch)
        {
            PendingFiles.Add(file);
        }
        AttachmentError = string.Empty;
        NotifyPendingFilesChanged();
    }

    public void RemovePendingFile(AgentFileAttachment file)
    {
        PendingFiles.Remove(file);
        NotifyPendingFilesChanged();
    }

    private void ClearPendingFiles()
    {
        PendingFiles.Clear();
        NotifyPendingFilesChanged();
    }

    private void NotifyPendingFilesChanged()
    {
        OnPropertyChanged(nameof(HasPendingFiles));
        OnPropertyChanged(nameof(CanSend));
    }

    public IReadOnlyList<AgentHistoryRetentionOption> HistoryRetentionOptions =>
        AllHistoryRetentionOptions;

    public AgentHistoryRetentionOption SelectedHistoryRetentionOption
    {
        get => _selectedHistoryRetentionOption;
        set
        {
            if (SetProperty(ref _selectedHistoryRetentionOption, value))
            {
                OnPropertyChanged(nameof(CanApplyHistoryRetention));
                OnPropertyChanged(nameof(HistoryRetentionEffect));
            }
        }
    }

    public string HistoryRetentionEffect =>
        AgentText.HistoryRetentionEffect(
            SelectedHistoryRetentionOption.MaximumRuns,
            AgentHistoryRetentionOption.WholeDays(SelectedHistoryRetentionOption.MaximumAge));

    public string AgentHistoryStatus
    {
        get => _agentHistoryStatus;
        private set => SetProperty(ref _agentHistoryStatus, value);
    }

    public bool IsHistoryRetentionLoading
    {
        get => _isHistoryRetentionLoading;
        private set
        {
            if (SetProperty(ref _isHistoryRetentionLoading, value))
            {
                NotifyHistoryAvailabilityChanged();
            }
        }
    }

    public bool IsHistoryRetentionSaving
    {
        get => _isHistoryRetentionSaving;
        private set
        {
            if (SetProperty(ref _isHistoryRetentionSaving, value))
            {
                NotifyHistoryAvailabilityChanged();
            }
        }
    }

    public bool IsHistoryExporting
    {
        get => _isHistoryExporting;
        private set
        {
            if (SetProperty(ref _isHistoryExporting, value))
            {
                NotifyHistoryAvailabilityChanged();
            }
        }
    }

    public bool CanApplyHistoryRetention =>
        _historyRetention is not null
        && !IsHistoryRetentionLoading
        && !IsHistoryRetentionSaving
        && !IsHistoryExporting
        && (_historyRetention.MaximumRuns != SelectedHistoryRetentionOption.MaximumRuns
            || _historyRetention.MaximumAge != SelectedHistoryRetentionOption.MaximumAge);

    public bool CanExportHistory =>
        !IsHistoryRetentionLoading
        && !IsHistoryRetentionSaving
        && !IsHistoryExporting;

    public IReadOnlyList<AiProviderModelDescriptor> Models
    {
        get => _models;
        private set
        {
            if (SetProperty(ref _models, value))
            {
                OnPropertyChanged(nameof(HasMultipleModels));
                OnPropertyChanged(nameof(CanChangeModel));
            }
        }
    }

    public AiProviderModelDescriptor? SelectedModel
    {
        get => _selectedModel;
        set
        {
            if (value is not null && !Models.Contains(value))
            {
                throw new ArgumentException(
                    "The model must come from the selected provider's available models.",
                    nameof(value));
            }

            if (SetProperty(ref _selectedModel, value))
            {
                ResetHiddenDisclosure();
                OnPropertyChanged(nameof(SelectedModelName));
                NotifyContextWindowChanged();
                UpdateModelCapabilities(value);
                RefreshFilteredModels();
            }
        }
    }

    public string SelectedModelName => IsAutoSelected
        ? AutoModelName
        : SelectedModel?.DisplayName ?? AgentText.NoModel;

    public bool HasContextWindow => SelectedModel is not null;

    public AsyncActionCommand CompactCommand { get; }

    public bool CanCompact => _runtimeCanCompact && !_compactInFlight && !IsBusy && !_clearInFlight;

    public bool IsCompacting => _compactInFlight;

    public string CompactLabel => IsCompacting ? AgentText.CompactingLabel : AgentText.CompactNowLabel;

    public string CompactionStatus
    {
        get => _compactionStatus;
        private set
        {
            if (SetProperty(ref _compactionStatus, value))
            {
                OnPropertyChanged(nameof(HasCompactionStatus));
            }
        }
    }

    public bool HasCompactionStatus => !string.IsNullOrEmpty(CompactionStatus);

    public async Task CompactAsync(CancellationToken cancellationToken)
    {
        if (!CanCompact)
        {
            return;
        }

        _compactInFlight = true;
        OnPropertyChanged(nameof(IsCompacting));
        OnPropertyChanged(nameof(CompactLabel));
        NotifyAvailabilityChanged();
        CompactionStatus = AgentText.CompactionSummarizing;
        try
        {
            var result = await _runtime.CompactAsync(cancellationToken);
            CompactionStatus = result.Message;
            Refresh();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            CompactionStatus = AgentText.CompactionCanceled;
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            CompactionStatus = AgentText.CompactionFailed;
        }
        finally
        {
            _compactInFlight = false;
            OnPropertyChanged(nameof(IsCompacting));
            OnPropertyChanged(nameof(CompactLabel));
            NotifyAvailabilityChanged();
        }
    }

    public long ContextUsedTokens => _contextTokensUsed ?? Messages
        .LastOrDefault(message => message.IsAssistant && message.Usage is not null)
        ?.Usage?.TotalTokens ?? 0;

    public int ContextEffectiveLimit => HasContextWindow
        ? AgentContextWindowPolicy.EffectiveLimit(SelectedModel?.ContextWindowTokens
            ?? AgentContextWindowPolicy.FallbackContextWindowTokens)
        : 0;

    public double ContextWindowPercent => ContextEffectiveLimit == 0
        ? 0
        : Math.Clamp(
            ContextUsedTokens * 100d / ContextEffectiveLimit,
            0,
            100);

    public string ContextWindowPercentLabel =>
        PercentText.Format(ContextWindowPercent);

    /// <summary>The context ring's name: "Context: 12% used".</summary>
    public string ContextWindowAccessibleName => AgentText.ContextWindowName(ContextWindowPercentLabel);

    /// <summary>
    /// Why Compact Now is dimmed, when it is: a disabled button that does not
    /// say why reads as broken.
    /// </summary>
    public string CompactUnavailableReason =>
        CanCompact || IsCompacting
            ? string.Empty
            : IsBusy
                ? AgentText.CompactUnavailableBusy
                : AgentText.CompactUnavailableTooShort;

    public bool HasCompactUnavailableReason => CompactUnavailableReason.Length > 0;

    public string ContextWindowUsageLabel => !HasContextWindow
        ? string.Empty
        : ContextUsedTokens > ContextEffectiveLimit
            ? AgentText.ContextOverBudget(FormatTokenCount(ContextUsedTokens), FormatTokenCount(ContextEffectiveLimit))
            : SelectedModel?.ContextWindowTokens is null
                ? AgentText.ContextUsageLocalBudget(FormatTokenCount(ContextUsedTokens), FormatTokenCount(ContextEffectiveLimit))
                : AgentText.ContextUsage(FormatTokenCount(ContextUsedTokens), FormatTokenCount(ContextEffectiveLimit));

    public string ModelSearch
    {
        get => _modelSearch;
        set
        {
            if (SetProperty(ref _modelSearch, value))
            {
                RefreshFilteredModels();
            }
        }
    }

    public bool IsDiscoveringModels
    {
        get => _isDiscoveringModels;
        private set => SetProperty(ref _isDiscoveringModels, value);
    }

    public string ModelDiscoveryStatus
    {
        get => _modelDiscoveryStatus;
        private set
        {
            if (SetProperty(ref _modelDiscoveryStatus, value))
            {
                OnPropertyChanged(nameof(HasModelDiscoveryStatus));
            }
        }
    }

    public bool HasModelDiscoveryStatus => ModelDiscoveryStatus.Length > 0;

    public bool HasConversationHistory => Conversations.Count > 0;

    public bool HasNoConversationMatches =>
        HasConversationHistory && FilteredConversations.Count == 0;

    public bool HasMultipleModels => Models.Count > 1;

    public IReadOnlyList<AgentReasoningEffortOption> ReasoningEfforts
    {
        get => _reasoningEfforts;
        private set
        {
            if (SetProperty(ref _reasoningEfforts, value))
            {
                OnPropertyChanged(nameof(HasMultipleReasoningEfforts));
            }
        }
    }

    public bool HasMultipleReasoningEfforts => ReasoningEfforts.Count > 1;

    public AgentReasoningEffortOption SelectedReasoningEffort
    {
        get => _selectedReasoningEffort;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!ReasoningEfforts.Contains(value))
            {
                throw new ArgumentException(
                    "The reasoning effort must come from the supported selector options.",
                    nameof(value));
            }

            SetProperty(ref _selectedReasoningEffort, value);
        }
    }

    public IReadOnlyList<AgentServiceTierOption> ServiceTiers
    {
        get => _serviceTiers;
        private set
        {
            if (SetProperty(ref _serviceTiers, value))
            {
                OnPropertyChanged(nameof(HasServiceTiers));
                OnPropertyChanged(nameof(CanSelectServiceTier));
            }
        }
    }

    public bool HasServiceTiers => ServiceTiers.Count > 0;

    public AgentServiceTierOption SelectedServiceTier
    {
        get => _selectedServiceTier;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!ServiceTiers.Contains(value))
            {
                throw new ArgumentException(
                    "The service tier must come from the selected model's supported options.",
                    nameof(value));
            }

            SetProperty(ref _selectedServiceTier, value);
        }
    }

    public bool HasPendingImages => PendingImages.Count > 0;

    public bool CanAttachImages =>
        SelectedProvider?.SupportsImageInput == true
        && State is GovernedAgentState.Ready or GovernedAgentState.Cancelled
        && !_clearInFlight
        && !_autoRouteInFlight
        && PendingImages.Count < AgentImageAttachment.MaximumPerMessage;

    public string PendingImagesLabel => PendingImages.Count == 1
        ? PendingImages[0].FileName
        : AgentText.PendingImagesCount(PendingImages.Count);

    public void AddPendingImage(AgentImageAttachment image)
    {
        ArgumentNullException.ThrowIfNull(image);
        AddPendingImages([image]);
    }

    public void AddPendingImages(IReadOnlyList<AgentImageAttachment> images)
    {
        ArgumentNullException.ThrowIfNull(images);
        if (PendingImages.Count + images.Count > AgentImageAttachment.MaximumPerMessage)
        {
            throw FailureReason.Readable(new InvalidOperationException(AgentText.ImageLimit));
        }

        if (PendingFiles.Count + PendingImages.Count + images.Count > AgentFileAttachment.MaximumPerMessage)
        {
            throw FailureReason.Readable(new InvalidOperationException(AgentText.AttachmentLimit));
        }

        var totalBytes = PendingImages.Sum(item => (long)item.Content.Length)
            + images.Sum(image => (long)image.Content.Length);
        if (totalBytes > AgentImageAttachment.MaximumTotalBytesPerMessage)
        {
            throw FailureReason.Readable(new InvalidOperationException(AgentText.ImageSizeLimit));
        }

        foreach (var image in images)
        {
            PendingImages.Add(image);
        }
        AttachmentError = string.Empty;
        NotifyPendingImagesChanged();
    }

    private string _attachmentError = string.Empty;

    public string AttachmentError
    {
        get => _attachmentError;
        set
        {
            if (SetProperty(ref _attachmentError, value))
            {
                OnPropertyChanged(nameof(HasAttachmentError));
            }
        }
    }

    public bool HasAttachmentError => AttachmentError.Length > 0;

    public void RemovePendingImage(AgentImageAttachment image)
    {
        if (PendingImages.Remove(image))
        {
            AttachmentError = string.Empty;
            NotifyPendingImagesChanged();
        }
    }

    public void ClearPendingImages()
    {
        if (PendingImages.Count == 0)
        {
            return;
        }

        PendingImages.Clear();
        NotifyPendingImagesChanged();
    }

    public AiProviderProfileDescriptor? SelectedProvider
    {
        get => _selectedProvider;
        set
        {
            if (value is null || !CanChangeProvider || !Providers.Contains(value)
                || value.Id == _selectedProvider?.Id)
            {
                return;
            }

            var providerWasMissing = _selectedProvider is null;
            _modelSelectionExplicit = true;
            IsAutoSelected = false;
            SetSelectedProvider(value);
            if (providerWasMissing)
            {
                Status = _runtime.Snapshot.Status;
            }
        }
    }

    private void SetSelectedProvider(AiProviderProfileDescriptor? value)
    {
        var previousId = _selectedProvider?.Id;
        if (!SetProperty(ref _selectedProvider, value, nameof(SelectedProvider)))
        {
            return;
        }

        ResetHiddenDisclosure();
        UpdateModels(value, previousId == value?.Id ? SelectedModel?.Id : value?.DefaultModel);

        // Model discovery can trigger ProfilesChanged. Start it once per profile.
        if (value is not null && _metadataDiscoveryStarted.Add(value.Id))
        {
            _ = DiscoverModelsAsync(value.Id, _lifetime.Token);
        }

        OnPropertyChanged(nameof(ShowProviderPicker));
        NotifyAvailabilityChanged();
    }

    public string Prompt
    {
        get => _prompt;
        set
        {
            if (SetProperty(ref _prompt, value))
            {
                OnPropertyChanged(nameof(CanSend));
                OnPropertyChanged(nameof(CanQueueFollowUp));
                OnPropertyChanged(nameof(CanSubmitPrompt));
                OnPropertyChanged(nameof(ShowPrimaryAction));
                OnPropertyChanged(nameof(ShowStopAction));
            }
        }
    }

    public string Status
    {
        get => _status;
        private set
        {
            if (SetProperty(ref _status, value))
            {
                OnPropertyChanged(nameof(ShowFooterStatus));
                OnPropertyChanged(nameof(WorkingStatus));
            }
        }
    }

    /// <summary>
    /// The latest discrete event a screen reader should hear: a decision the
    /// agent is waiting for, or how a run ended. Never the response stream,
    /// which would talk over the person reading it. Empty while a run is
    /// starting, so the same outcome twice in a row is still announced.
    /// </summary>
    public string Announcement
    {
        get => _announcement;
        private set => SetProperty(ref _announcement, value);
    }

    public string ProvisionalAssistantText
    {
        get => _provisionalAssistantText;
        private set
        {
            if (SetProperty(ref _provisionalAssistantText, value))
            {
                OnPropertyChanged(nameof(HasProvisionalAgentContent));
                OnPropertyChanged(nameof(ShowProvisionalReasoningLoader));
                OnPropertyChanged(nameof(ExpandProvisionalReasoning));
                OnPropertyChanged(nameof(ProvisionalReasoningTitle));
                OnPropertyChanged(nameof(ShowWorkingIndicator));
                NotifyContentChanged();
            }
        }
    }

    public string ProvisionalReasoningSummary
    {
        get => _provisionalReasoningSummary;
        private set
        {
            if (SetProperty(ref _provisionalReasoningSummary, value))
            {
                OnPropertyChanged(nameof(HasProvisionalReasoningSummary));
                OnPropertyChanged(nameof(ProvisionalReasoningSummaryDisplay));
                OnPropertyChanged(nameof(HasProvisionalAgentContent));
                OnPropertyChanged(nameof(ShowProvisionalReasoningLoader));
                OnPropertyChanged(nameof(ShowWorkingIndicator));
                NotifyContentChanged();
            }
        }
    }

    public string ProvisionalReasoningSummaryDisplay =>
        AgentReasoningSummaryPresentation.Format(ProvisionalReasoningSummary);

    public bool HasProvisionalReasoningSummary =>
        ProvisionalReasoningSummary.Length > 0;

    public bool ShowProvisionalReasoningLoader =>
        State == GovernedAgentState.StreamingProvider
        && HasProvisionalReasoningSummary
        && !HasProvisionalAssistantText;

    /// <summary>
    /// Reasoning reads as it streams, the way other chat apps show thinking,
    /// and folds away once the answer starts so the answer leads.
    /// </summary>
    public bool ExpandProvisionalReasoning => !HasProvisionalAssistantText;

    public string ProvisionalReasoningTitle => HasProvisionalAssistantText
        ? AgentText.ProvisionalThought
        : AgentText.ThinkingEllipsis;

    /// <summary>
    /// Between sending and the first streamed word the transcript says what
    /// the run is doing, where the reply will appear, instead of a footer
    /// line under the composer.
    /// </summary>
    public bool ShowWorkingIndicator =>
        State == GovernedAgentState.StreamingProvider
        && !HasProvisionalAgentContent;

    public string WorkingStatus => Status.Length > 0 ? Status : AgentText.ThinkingEllipsis;

    public bool HasProvisionalAgentContent =>
        HasProvisionalAssistantText || HasProvisionalReasoningSummary;

    public GovernedAgentState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(StateLabel));
                OnPropertyChanged(nameof(IsBusy));
                OnPropertyChanged(nameof(IsStreaming));
                OnPropertyChanged(nameof(ShowProvisionalReasoningLoader));
                OnPropertyChanged(nameof(CanCancelActiveAction));
                OnPropertyChanged(nameof(ShowFooterStatus));
                OnPropertyChanged(nameof(ShowWorkingIndicator));
                NotifyQuestionAvailabilityChanged();
                NotifyCapabilityRequestAvailabilityChanged();
            }
        }
    }

    public string StateLabel => State switch
    {
        GovernedAgentState.Ready => CommonText.Ready,
        GovernedAgentState.StreamingProvider => AgentText.StateThinking,
        GovernedAgentState.AwaitingUserInput => AgentText.StateInputNeeded,
        GovernedAgentState.AwaitingCapabilityDecision => AgentText.StateCapabilityRequest,
        GovernedAgentState.AwaitingApproval => AgentText.StateApproval,
        GovernedAgentState.RunningTool => AgentText.StateToolActive,
        GovernedAgentState.Cancelling => AgentText.StateStopping,
        GovernedAgentState.Failed => AgentText.StateFailed,
        GovernedAgentState.Cancelled => AgentText.StateStopped,
        _ => CommonText.Unknown,
    };

    public bool IsBusy => State is
        GovernedAgentState.StreamingProvider
        or GovernedAgentState.AwaitingUserInput
        or GovernedAgentState.AwaitingCapabilityDecision
        or GovernedAgentState.AwaitingApproval
        or GovernedAgentState.RunningTool
        or GovernedAgentState.Cancelling;

    // Preserved for the existing send-button binding name.
    public bool IsStreaming => IsBusy;

    public string TargetTitle
    {
        get => _targetTitle;
        private set
        {
            if (SetProperty(ref _targetTitle, value))
            {
                OnPropertyChanged(nameof(ScopeLabel));
            }
        }
    }

    public string ExactTarget
    {
        get => _exactTarget;
        private set
        {
            if (SetProperty(ref _exactTarget, value))
            {
                OnPropertyChanged(nameof(HasExactTarget));
                OnPropertyChanged(nameof(ScopeLabel));
            }
        }
    }

    public bool HasExactTarget => ExactTarget.Length > 0;

    public string ScopeLabel => HasExactTarget
        ? AgentText.ScopeActingIn(TargetTitle)
        : AgentText.ScopeSelectPanel;

    public string ConnectionBoundary
    {
        get => _connectionBoundary;
        private set
        {
            if (SetProperty(ref _connectionBoundary, value))
            {
                OnPropertyChanged(nameof(HasTargetContext));
                OnPropertyChanged(nameof(TargetContextLabel));
            }
        }
    }

    public string WorkingDirectory
    {
        get => _workingDirectory;
        private set
        {
            if (SetProperty(ref _workingDirectory, value))
            {
                OnPropertyChanged(nameof(HasTargetContext));
                OnPropertyChanged(nameof(TargetContextLabel));
            }
        }
    }

    public bool HasTargetContext =>
        ConnectionBoundary.Length > 0 || WorkingDirectory.Length > 0;

    public string TargetContextLabel =>
        (ConnectionBoundary.Length > 0, WorkingDirectory.Length > 0) switch
        {
            (true, true) => $"{ConnectionBoundary} · {WorkingDirectory}",
            (true, false) => ConnectionBoundary,
            (false, true) => WorkingDirectory,
            _ => string.Empty,
        };

    public bool HasContextItems => ContextItems.Count > 0;

    /// <summary>
    /// The run's panels counted by the noun every screen uses for their type:
    /// "2 Terminal panels" when they are all one type, "3 panels" otherwise.
    /// </summary>
    public string ContextInspectorSummary =>
        PanelTypeNames.DisplayCount([.. ContextItems.Select(item => item.Kind)]);

    public string ContextInspectorAccessibleName =>
        AgentText.ContextInspectorName(ContextInspectorSummary);

    public bool IsContextInspectorExpanded
    {
        get => _isContextInspectorExpanded;
        set => SetProperty(ref _isContextInspectorExpanded, value);
    }

    public bool IsAuditExpanded
    {
        get => _isAuditExpanded;
        set
        {
            if (!SetProperty(ref _isAuditExpanded, value))
            {
                return;
            }

            OnPropertyChanged(nameof(CanRefreshAudit));
            if (value && CanShowAudit && AuditEntries.Count == 0)
            {
                _ = RefreshAuditAsync(_lifetime.Token);
            }
        }
    }

    public bool CanShowAudit =>
        AuditEvidenceUiEnabled
        && _auditReader is not null
        && _auditRunId is not null;

    internal static bool AuditEvidenceUiEnabled =>
#if ASURA_PRODUCTION
        false;
#else
        true;
#endif

    public bool HasAuditActivity => CanShowAudit;

    public bool HasAuditEntries => AuditEntries.Count > 0;

    public bool IsAuditLoading
    {
        get => _isAuditLoading;
        private set
        {
            if (SetProperty(ref _isAuditLoading, value))
            {
                OnPropertyChanged(nameof(CanRefreshAudit));
                OnPropertyChanged(nameof(CanLoadOlderAudit));
                OnPropertyChanged(nameof(AuditSummary));
            }
        }
    }

    public string AuditStatus
    {
        get => _auditStatus;
        private set => SetProperty(ref _auditStatus, value);
    }

    public string AuditSummary => IsAuditLoading
        ? CommonText.Loading
        : AgentText.AuditEntryCount(AuditEntries.Count);

    public bool CanRefreshAudit =>
        CanShowAudit && IsAuditExpanded && !IsAuditLoading;

    public bool CanLoadOlderAudit =>
        CanRefreshAudit && _nextAuditCursor is not null;

    public string CapabilityNotice
    {
        get => _capabilityNotice;
        private set
        {
            if (SetProperty(ref _capabilityNotice, value))
            {
                OnPropertyChanged(nameof(HasCapabilityNotice));
                OnPropertyChanged(nameof(HasStandingCapabilityNotice));
            }
        }
    }

    /// <summary>
    /// The capability card describes what a run would be allowed to do. With no
    /// provider configured there is no run to describe, and the card only competed
    /// with the empty state that explains how to get one.
    /// </summary>
    public bool HasCapabilityNotice => HasProvider && CapabilityNotice.Length > 0;

    public bool HasStandingCapabilityNotice =>
        HasCapabilityNotice && TerminalMutationAvailable;

    public bool TerminalMutationAvailable
    {
        get => _terminalMutationAvailable;
        private set
        {
            if (SetProperty(ref _terminalMutationAvailable, value))
            {
                OnPropertyChanged(nameof(CapabilityLabel));
                OnPropertyChanged(nameof(HasStandingCapabilityNotice));
            }
        }
    }

    public string CapabilityLabel => TerminalMutationAvailable
        ? AgentText.CapabilityTerminalAccess
        : AgentText.CapabilityCheck;

    public string EffectivePolicyProvider
    {
        get => _effectivePolicyProvider;
        private set
        {
            if (SetProperty(ref _effectivePolicyProvider, value))
            {
                OnPropertyChanged(nameof(EffectivePolicySummary));
            }
        }
    }

    public string EffectivePolicyModel
    {
        get => _effectivePolicyModel;
        private set
        {
            if (SetProperty(ref _effectivePolicyModel, value))
            {
                OnPropertyChanged(nameof(EffectivePolicySummary));
            }
        }
    }

    public string EffectivePolicySummary =>
        $"{EffectivePolicyProvider} · {EffectivePolicyModel}";

    public long PolicyGeneration
    {
        get => _policyGeneration;
        private set
        {
            if (SetProperty(ref _policyGeneration, value))
            {
                OnPropertyChanged(nameof(PolicyComparisonSummary));
            }
        }
    }

    public string PolicyComparisonSummary =>
        AgentText.PolicyComparisonSummary(PolicyGeneration.ToString(CultureInfo.InvariantCulture));

    public AgentApprovalCardViewModel? PendingApproval
    {
        get => _pendingApproval;
        private set
        {
            if (SetProperty(ref _pendingApproval, value))
            {
                OnPropertyChanged(nameof(HasPendingApproval));
                OnPropertyChanged(nameof(CanDecideApproval));
                NotifyContentChanged();
            }
        }
    }

    public bool HasPendingApproval => PendingApproval is not null;

    public bool CanDecideApproval =>
        PendingApproval is not null
        && State == GovernedAgentState.AwaitingApproval
        && !_decisionInFlight;

    public AgentQuestionCardViewModel? PendingQuestion
    {
        get => _pendingQuestion;
        private set
        {
            if (SetProperty(ref _pendingQuestion, value))
            {
                OnPropertyChanged(nameof(HasPendingQuestion));
                NotifyQuestionAvailabilityChanged();
                NotifyContentChanged();
            }
        }
    }

    public bool HasPendingQuestion => PendingQuestion is not null;

    public string QuestionResponseDraft
    {
        get => _questionResponseDraft;
        set
        {
            if (SetProperty(ref _questionResponseDraft, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(CanSubmitQuestionResponse));
            }
        }
    }

    public bool CanRespondToQuestion =>
        PendingQuestion is not null
        && State == GovernedAgentState.AwaitingUserInput
        && !_questionResponseInFlight;

    public bool CanSubmitQuestionResponse =>
        CanRespondToQuestion
        && !string.IsNullOrWhiteSpace(QuestionResponseDraft);

    public bool CanDeclineQuestion => CanRespondToQuestion;

    public AgentCapabilityRequestCardViewModel? PendingCapabilityRequest
    {
        get => _pendingCapabilityRequest;
        private set
        {
            if (SetProperty(ref _pendingCapabilityRequest, value))
            {
                OnPropertyChanged(nameof(HasPendingCapabilityRequest));
                NotifyCapabilityRequestAvailabilityChanged();
                NotifyContentChanged();
            }
        }
    }

    public bool HasPendingCapabilityRequest =>
        PendingCapabilityRequest is not null;

    /// <summary>The desktop tool call waiting for the system's grant, if any.</summary>
    public AgentDesktopAccessCardViewModel? PendingDesktopAccess
    {
        get => _pendingDesktopAccess;
        private set
        {
            var previous = _pendingDesktopAccess?.Id;
            if (SetProperty(ref _pendingDesktopAccess, value))
            {
                if (previous != value?.Id)
                {
                    SystemSettingsDidNotOpen = false;
                }

                OnPropertyChanged(nameof(HasPendingDesktopAccess));
                NotifyContentChanged();
            }
        }
    }

    public bool HasPendingDesktopAccess => PendingDesktopAccess is not null;

    /// <summary>
    /// Set when Asura asked to open System Settings and it didn't open, so
    /// the card tells the person to go there themselves.
    /// </summary>
    public bool SystemSettingsDidNotOpen
    {
        get => _systemSettingsDidNotOpen;
        private set => SetProperty(ref _systemSettingsDidNotOpen, value);
    }

    /// <summary>
    /// The request the run is waiting on, in the order the panel shows them.
    /// Identity is the request's own id, so the same request republished by a
    /// later refresh is not treated as new.
    /// </summary>
    public object? PendingDecisionId =>
        (object?)PendingApproval?.Id
        ?? (object?)PendingQuestion?.Id
        ?? (object?)PendingCapabilityRequest?.Id
        ?? PendingDesktopAccess?.Id;

    public bool CanDecideCapabilityRequest =>
        PendingCapabilityRequest is not null
        && State == GovernedAgentState.AwaitingCapabilityDecision
        && !_capabilityDecisionInFlight;

    public AgentToolActivityViewModel? ActiveTool
    {
        get => _activeTool;
        private set
        {
            if (SetProperty(ref _activeTool, value))
            {
                OnPropertyChanged(nameof(HasActiveTool));
                OnPropertyChanged(nameof(CanCancelActiveAction));
                OnPropertyChanged(nameof(ActiveActionCancellationLabel));
                NotifyContentChanged();
            }
        }
    }

    public bool HasActiveTool => ActiveTool is not null;

    /// <summary>
    /// The last concrete panel used by the active provider turn. Unlike
    /// <see cref="ActiveTool"/>, this remains present while the provider reasons
    /// between panel actions so the panel does not flicker between tool calls.
    /// </summary>
    public AgentToolActivityViewModel? PanelActivity
    {
        get => _panelActivity;
        private set => SetProperty(ref _panelActivity, value);
    }

    public AgentProgressViewModel? CurrentProgress
    {
        get => _currentProgress;
        private set
        {
            if (SetProperty(ref _currentProgress, value))
            {
                OnPropertyChanged(nameof(HasCurrentProgress));
                NotifyContentChanged();
            }
        }
    }

    public bool HasCurrentProgress => CurrentProgress is not null;

    public bool CanCancelActiveAction =>
        State == GovernedAgentState.RunningTool
        && ActiveTool is { CancellationRequested: false }
        && !_actionCancellationInFlight;

    public string ActiveActionCancellationLabel =>
        _actionCancellationInFlight
        || ActiveTool is { CancellationRequested: true }
            ? AgentText.CancelingAction
            : AgentText.CancelAction;

    public AgentYoloAuthorityViewModel? YoloAuthority
    {
        get => _yoloAuthority;
        private set
        {
            if (SetProperty(ref _yoloAuthority, value))
            {
                OnPropertyChanged(nameof(HasYoloAuthority));
                OnPropertyChanged(nameof(CanOfferYolo));
                OnPropertyChanged(nameof(CanEnableYolo));
                OnPropertyChanged(nameof(CanDisableYolo));
                OnPropertyChanged(nameof(PolicyModeLabel));
                OnPropertyChanged(nameof(AccessModeLabel));
                OnPropertyChanged(nameof(IsFullAccessSelected));
                OnPropertyChanged(nameof(IsAskForApprovalSelected));
                NotifyContentChanged();
            }
        }
    }

    public bool HasYoloAuthority => YoloAuthority is not null;

    public bool CanOfferYolo => !_fullAccessSelected;

    public bool CanEnableYolo => !_fullAccessSelected;

    public bool CanDisableYolo => _fullAccessSelected;

    public string PolicyModeLabel => _fullAccessSelected
        ? AgentText.PolicyModeFullAccess
        : AgentPolicyPresentation.PermissionName(_terminalMutationPermission);

    /// <summary>
    /// The approval pop-up's title, which is always the title of the mode
    /// checked in its menu.
    /// </summary>
    public string AccessModeLabel => _fullAccessSelected
        ? FullAccessModeTitle
        : AskForApprovalModeTitle;

    public string AccessModeHelp => AccessModeLabel + " · " + (_fullAccessSelected
        ? AgentText.ApprovalModeFullAccessTooltip
        : AgentText.ApprovalModeAskTooltip);

    public bool IsFullAccessSelected => _fullAccessSelected;

    public bool IsAskForApprovalSelected => !_fullAccessSelected;

    public bool HasProvider => Providers.Count > 0;

    public bool HasMultipleProviders => Providers.Count > 1;

    public bool ShowProviderPicker => HasMultipleProviders || (HasProvider && SelectedProvider is null);

    public bool HasNoProvider => !HasProvider;

    public string ProviderSetupHeading => _profiles.Profiles.Count == 0
        ? AgentText.ConnectProviderHeading
        : AgentText.ProviderUnavailableName;

    public string ProviderSetupBody => _profiles.Profiles.Count == 0
        ? AgentText.ConnectProviderBody
        : string.Join(Environment.NewLine, _profiles.Profiles.Select(profile => AgentText.PolicyProviderDisabled(profile.Name)));

    public bool HasConversation => Messages.Count > 0 || HasProvisionalAgentContent;

    public bool HasAgentContent =>
        HasConversation
        || HasPendingQuestion
        || HasPendingCapabilityRequest
        || HasPendingApproval
        || HasActiveTool
        || HasCurrentProgress
        || HasAuditActivity
        || ShowWorkingIndicator;

    public bool HasNoConversation => !HasAgentContent;

    public bool HasFailedTurn =>
        State == GovernedAgentState.Failed && !HasConversation;

    public bool ShowFooterStatus =>
        Status.Length > 0
        && !HasFailedTurn
        && State != GovernedAgentState.StreamingProvider;

    public string FailureHeading => SelectedModel is null
        ? AgentText.FailureHeadingGeneric
        : AgentText.FailureHeadingModel(SelectedModel.DisplayName);

    public bool CanStartConversation =>
        SelectedProvider is not null
        && State == GovernedAgentState.Ready
        && HasNoConversation
        && !_isRunBound;

    public bool HasProvisionalAssistantText => ProvisionalAssistantText.Length > 0;

    public bool CanSend =>
        SelectedProvider is not null
        && ((_runtimeCanSend && State == GovernedAgentState.Ready)
            || State == GovernedAgentState.Cancelled)
        && !_clearInFlight
        && !_autoRouteInFlight
        && (!HasPendingImages || SelectedProvider.SupportsImageInput)
        && (!string.IsNullOrWhiteSpace(Prompt) || HasPendingImages || HasPendingFiles);

    public bool CanOfferFollowUpQueue =>
        SelectedProvider is not null
        && _runtimeCanQueueFollowUp
        && !_clearInFlight;

    public bool CanQueueFollowUp =>
        CanOfferFollowUpQueue
        && !string.IsNullOrWhiteSpace(Prompt);

    public int QueuedFollowUpCount => _queuedFollowUpCount;

    public string QueuedFollowUpLabel => AgentText.QueuedFollowUps(QueuedFollowUpCount);

    public bool HasQueuedFollowUps => QueuedFollowUpCount > 0;

    public bool CanSubmitPrompt => CanSend || CanQueueFollowUp;

    public bool CanShowPrimaryAction => HasProvider;

    public bool ShowComposer => HasProvider || CanStop;

    public bool ShowPrimaryAction =>
        CanShowPrimaryAction && !HasFailedTurn && (!IsBusy || CanSubmitPrompt);

    public bool ShowStopAction => CanStop;

    public string PrimaryActionLabel => CanOfferFollowUpQueue
        ? AgentText.QueueMessageButton
        : AgentText.SendButton;

    public string PrimaryActionAccessibleName =>
        CanOfferFollowUpQueue
            ? AgentText.QueueMessageName
            : AgentText.SendPromptName;

    /// <summary>
    /// After a failed first turn the field stays in place, dimmed, and says
    /// what unlocks it, rather than leaving an empty frame under the error.
    /// </summary>
    public string PromptPlaceholder => HasFailedTurn
        ? AgentText.PromptPlaceholderFailed
        : AgentText.PromptPlaceholder;

    // Preserved as an alias for callers that still use the old chat naming.
    public bool CanCancel => CanStop;

    public bool CanStop => IsBusy;

    public bool CanRequestStop =>
        CanStop && !_stopInFlight && State != GovernedAgentState.Cancelling;

    /// <summary>
    /// The saved conversation that <see cref="ClearAsync"/> would delete, or
    /// null when clearing discards only an unsaved run. Hosts confirm before
    /// a clear that deletes a transcript someone could still open.
    /// </summary>
    public AgentConversationItemViewModel? ConversationDeletedByClear =>
        Conversations.FirstOrDefault(item => item.IsCurrent);

    /// <summary>
    /// What the failed-run recovery button removes, in its own label: only
    /// the failed run, or the whole saved conversation it belongs to. The
    /// ellipsis marks the confirmation that a deletion asks for first.
    /// </summary>
    /// <summary>
    /// Whether clearing the failed run also deletes a saved conversation. The
    /// failed-run state then offers a destructive Delete Conversation… in
    /// place of the routine Clear Failed Run.
    /// </summary>
    public bool ClearDeletesConversation => ConversationDeletedByClear is not null;

    public string ClearFailedRunAccessibleName => ConversationDeletedByClear is { } saved
        ? AgentText.DeleteConversationWithFailedRunName(saved.Title)
        : AgentText.ClearFailedRunName;

    public bool CanClear =>
        !IsBusy
        && !_clearInFlight
        && (HasConversation
            || _isRunBound
            || State is GovernedAgentState.Failed or GovernedAgentState.Cancelled);

    public bool CanChangeProvider =>
        State is GovernedAgentState.Ready or GovernedAgentState.Cancelled
        && !_clearInFlight
        && !_autoRouteInFlight;

    public bool CanChangeTarget =>
        State == GovernedAgentState.Ready
        && !_isRunBound
        && !HasConversation
        && !_clearInFlight;

    public bool CanBrowseModels =>
        HasProvider
        && !IsBusy
        && !_clearInFlight;

    public bool CanChangeModel => HasMultipleModels && CanBrowseModels;

    /// <summary>
    /// Whether the composer's options (the approval mode, the model, and
    /// Send raw secrets with its explanation) can be used. They dim together
    /// with the composer when a run failed or is being cleared, instead of
    /// some going gray while the rest stay bright beside a dimmed prompt.
    /// </summary>
    public bool CanUseComposerOptions =>
        SelectedProvider is not null
        && !_clearInFlight
        && !_autoRouteInFlight
        && State is not (GovernedAgentState.Failed or GovernedAgentState.Cancelling);

    /// <summary>The model picker: a composer option that also waits for a run to end.</summary>
    public bool CanUseModelPicker => HasProvider && CanChangeProvider;

    public bool CanSelectReasoningEffort =>
        ReasoningEfforts.Count > 1
        && State == GovernedAgentState.Ready
        && !_clearInFlight;

    public bool CanSelectServiceTier =>
        ServiceTiers.Count > 1
        && State == GovernedAgentState.Ready
        && !_clearInFlight;

    public bool CanEnterPrompt =>
        SelectedProvider is not null
        && !_clearInFlight
        && !_autoRouteInFlight
        && ((_runtimeCanSend && State == GovernedAgentState.Ready)
            || State == GovernedAgentState.Cancelled
            || CanOfferFollowUpQueue);

    public bool NeedsProviderAttention =>
        SelectedProvider is null
        || State is GovernedAgentState.Failed
            or GovernedAgentState.AwaitingUserInput
            or GovernedAgentState.AwaitingCapabilityDecision
            or GovernedAgentState.AwaitingApproval;

    public string ConnectionStatus => SelectedProvider is null
        ? HasProvider
            ? AgentText.ChooseProviderStatus
            : CommonText.NotConnected
        : StateLabel;

    public Task QueueFollowUpAsync(CancellationToken cancellationToken) =>
        QueueFollowUpAsync(
            GovernedAgentFollowUpDelivery.FollowUp,
            cancellationToken);

    public Task QueueSteeringAsync(CancellationToken cancellationToken) =>
        QueueFollowUpAsync(
            GovernedAgentFollowUpDelivery.Steering,
            cancellationToken);

    private async Task QueueFollowUpAsync(
        GovernedAgentFollowUpDelivery delivery,
        CancellationToken cancellationToken)
    {
        if (!CanQueueFollowUp)
        {
            return;
        }

        if (SendRawSecrets || Messages.Any(message => message.ExposeSecretsOnNextRequest))
        {
            ReportTargetUnavailable(AgentText.QueueBlockedBySecrets);
            return;
        }

        var followUp = Prompt;
        Prompt = string.Empty;
        try
        {
            var result = await _runtime.QueueFollowUpAsync(
                new GovernedAgentFollowUp(
                    followUp,
                    SelectedReasoningEffort.Value,
                    delivery),
                cancellationToken);
            if (!result.IsAccepted)
            {
                if (string.IsNullOrEmpty(Prompt))
                {
                    Prompt = followUp;
                }

                Status = result.Message;
            }
        }
        catch
        {
            if (string.IsNullOrEmpty(Prompt))
            {
                Prompt = followUp;
            }

            throw;
        }
    }

    private async Task<bool> UpdateQueuedFollowUpAsync(
        AgentQueuedFollowUpViewModel item,
        string message)
    {
        var result = await _runtime.UpdateQueuedFollowUpAsync(
            item.Id,
            new GovernedAgentFollowUp(
                message,
                item.ReasoningEffort,
                item.Delivery),
            _lifetime.Token);
        if (!result.IsAccepted)
        {
            Status = result.Message;
            return false;
        }

        return true;
    }

    private async Task RemoveQueuedFollowUpAsync(
        AgentQueuedFollowUpViewModel item)
    {
        var result = await _runtime.RemoveQueuedFollowUpAsync(
            item.Id,
            _lifetime.Token);
        if (!result.IsAccepted)
        {
            Status = result.Message;
        }
    }

    public async Task MoveQueuedFollowUpAsync(
        AgentQueuedFollowUpViewModel item,
        int destinationIndex)
    {
        var index = QueuedFollowUps.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        var result = await _runtime.MoveQueuedFollowUpAsync(
            item.Id,
            destinationIndex,
            _lifetime.Token);
        if (!result.IsAccepted)
        {
            Status = result.Message;
        }
    }

    private async Task SteerQueuedFollowUpAsync(
        AgentQueuedFollowUpViewModel item)
    {
        var result = await _runtime.SteerQueuedFollowUpAsync(
            item.Id,
            _lifetime.Token);
        if (!result.IsAccepted)
        {
            Status = result.Message;
        }
    }

    public Task SendAsync(
        AgentTarget target,
        AgentPolicy policy,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(policy);
        return SendWithPolicyAsync(target, policy, cancellationToken);
    }

    private Task SendWithPolicyAsync(
        AgentTarget target,
        AgentPolicy policy,
        CancellationToken cancellationToken,
        bool routed = false)
    {
        ArgumentNullException.ThrowIfNull(target);
        var startsRun = !_isRunBound || State == GovernedAgentState.Cancelled;
        if ((!_runtimeCanSend && State != GovernedAgentState.Cancelled)
            || State is not (GovernedAgentState.Ready or GovernedAgentState.Cancelled)
            || _clearInFlight
            || _autoRouteInFlight
            || (string.IsNullOrWhiteSpace(Prompt) && !HasPendingImages && !HasPendingFiles))
        {
            return Task.CompletedTask;
        }

        if (_fullAccessSelected && !IsApprovalScopeCurrent())
        {
            // A restore may have finished before its UI notification. Let
            // the user review that conversation before sending their draft.
            Refresh();
            return Task.CompletedTask;
        }

        if (!routed
            && IsAutoSelected
            && _autoRoute is { } route
            && _autoRuntime is { } router
            && CanChangeProvider)
        {
            return SendRoutedAsync(route, router, target, policy, cancellationToken);
        }

        var useConversationRoute = _modelSelectionExplicit || _isRunBound || HasConversation;
        var provider = useConversationRoute
            ? SelectedProvider
            : Providers.SingleOrDefault(candidate =>
                string.Equals(
                    candidate.Id.Value,
                    policy.Provider,
                    StringComparison.Ordinal));
        if (provider is null)
        {
            ReportTargetUnavailable(
                AgentText.ProviderUnavailableSend);
            return Task.CompletedTask;
        }

        if (!useConversationRoute)
        {
            SetSelectedProvider(provider);
            UpdateModels(provider, policy.Model);
        }

        if (HasPendingImages && !provider.SupportsImageInput)
        {
            ReportTargetUnavailable(
                AgentText.ProviderNoImageInput);
            return Task.CompletedTask;
        }

        var prompt = Prompt;
        var images = PendingImages.ToArray();
        var files = PendingFiles.ToArray();
        var selectedModel = SelectedModel?.Id ?? policy.Model;
        var requestedPolicy = policy.SelectPrimaryModel(
            provider.Id.Value,
            selectedModel);
        var request = new GovernedAgentPrompt(
            provider.Id,
            prompt,
            target,
            images,
            SelectedReasoningEffort.Value,
            SelectedServiceTier.Value,
            requestedPolicy,
            _fullAccessSelected
                ? AgentApprovalMode.FullAccess
                : AgentApprovalMode.Ask,
            files)
        {
            DiscloseHiddenReferences = RawSecretReferences(prompt),
            DiscloseHiddenMessageIds = [.. Messages.Where(message => message.ExposeSecretsOnNextRequest)
                .Select(message => message.ChatMessageId!)],
            DiscloseDraftSecrets = SendRawSecrets,
        };

        ResetHiddenDisclosure();

        Prompt = string.Empty;
        ClearPendingImages();
        ClearPendingFiles();
        lock (_sendGate)
        {
            if (!_activeSend.IsCompleted)
            {
                Prompt = prompt;
                AddPendingFiles(files);
                foreach (var image in images)
                {
                    AddPendingImage(image);
                }
                return Task.CompletedTask;
            }

            var embedsApprovalMode = startsRun;
            if (embedsApprovalMode)
            {
                _approvalModeChangePending = false;
            }

            _activeSend = SendCoreAsync(
                request,
                prompt,
                embedsApprovalMode,
                cancellationToken);
            return _activeSend;
        }
    }

    public async Task DecideAsync(bool approved, CancellationToken cancellationToken)
    {
        if (!CanDecideApproval || PendingApproval is not { } approval)
        {
            return;
        }

        _decisionInFlight = true;
        OnPropertyChanged(nameof(CanDecideApproval));
        try
        {
            var result = await _runtime
                .DecideAsync(approval.Id, approved, cancellationToken);
            if (!result.IsAccepted)
            {
                Status = result.Message;
            }
        }
        finally
        {
            _decisionInFlight = false;
            OnPropertyChanged(nameof(CanDecideApproval));
        }
    }

    public Task SubmitQuestionResponseAsync(
        CancellationToken cancellationToken)
    {
        if (!CanSubmitQuestionResponse || PendingQuestion is not { } question)
        {
            return Task.CompletedTask;
        }

        GovernedAgentQuestionResponse.Submitted response;
        try
        {
            response = new GovernedAgentQuestionResponse.Submitted(
                QuestionResponseDraft);
        }
        catch (ArgumentException)
        {
            Status = AgentText.QuestionAnswerInvalid;
            return Task.CompletedTask;
        }

        return RespondToQuestionAsync(question, response, cancellationToken);
    }

    public Task DeclineQuestionAsync(CancellationToken cancellationToken)
    {
        if (!CanDeclineQuestion || PendingQuestion is not { } question)
        {
            return Task.CompletedTask;
        }

        return RespondToQuestionAsync(
            question,
            new GovernedAgentQuestionResponse.Declined(),
            cancellationToken);
    }

    public Task EnableCapabilityAskAsync(CancellationToken cancellationToken)
    {
        if (!CanDecideCapabilityRequest
            || PendingCapabilityRequest is not { } request)
        {
            return Task.CompletedTask;
        }

        return DecideCapabilityRequestAsync(
            request,
            new GovernedAgentCapabilityDecision.AllowAsk(),
            cancellationToken);
    }

    public Task KeepCapabilityOffAsync(CancellationToken cancellationToken)
    {
        if (!CanDecideCapabilityRequest
            || PendingCapabilityRequest is not { } request)
        {
            return Task.CompletedTask;
        }

        return DecideCapabilityRequestAsync(
            request,
            new GovernedAgentCapabilityDecision.KeepOff(),
            cancellationToken);
    }

    /// <summary>
    /// Opens the list in System Settings where Asura is turned on. Asura
    /// changes nothing there; the waiting call notices the grant by itself.
    /// </summary>
    public async Task OpenDesktopAccessSettingsAsync()
    {
        if (PendingDesktopAccess is not { OffersSystemSettings: true } || _openMacSystemSettings is not { } open)
        {
            return;
        }

        var opened = await open(AgentDesktopAccessSettingsViewModel.MacAccessibilitySettings);
        await _dispatcher.InvokeAsync(() => SystemSettingsDidNotOpen = !opened, CancellationToken.None);
    }

    /// <summary>Stops waiting for the grant; the agent hears that access wasn't granted.</summary>
    public async Task DismissDesktopAccessAsync(CancellationToken cancellationToken)
    {
        if (PendingDesktopAccess is not { } request)
        {
            return;
        }

        _ = await _runtime.DismissDesktopAccessRequestAsync(request.Id, cancellationToken);
    }

    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (!CanStop || _stopInFlight)
        {
            return;
        }

        _stopInFlight = true;
        OnPropertyChanged(nameof(CanRequestStop));
        try
        {
            var result = await _runtime.StopAsync(cancellationToken);
            if (!result.WasRunning)
            {
                Status = result.Message;
            }
        }
        finally
        {
            _stopInFlight = false;
            OnPropertyChanged(nameof(CanRequestStop));
        }
    }

    public async Task CancelActiveActionAsync(
        CancellationToken cancellationToken)
    {
        if (!CanCancelActiveAction)
        {
            return;
        }

        _actionCancellationInFlight = true;
        NotifyActionCancellationChanged();
        try
        {
            var result = await _runtime
                .CancelActiveActionAsync(cancellationToken);
            if (!result.WasRequested)
            {
                Status = result.Message;
            }
        }
        finally
        {
            _actionCancellationInFlight = false;
            NotifyActionCancellationChanged();
        }
    }

    public async Task EnableYoloAsync(
        TimeSpan lifetime,
        CancellationToken cancellationToken) =>
        await SelectApprovalModeAsync(
            fullAccess: true,
            cancellationToken);

    public Task SelectFullAccessAsync(CancellationToken cancellationToken) =>
        SelectApprovalModeAsync(fullAccess: true, cancellationToken);

    public Task SelectAskApprovalAsync(CancellationToken cancellationToken) =>
        SelectApprovalModeAsync(fullAccess: false, cancellationToken);

    public Task DisableYoloAsync(CancellationToken cancellationToken) =>
        SelectAskApprovalAsync(cancellationToken);

    private bool IsApprovalScopeCurrent()
    {
        var snapshot = _runtime.Snapshot;
        return _runId == snapshot.RunId
            && _auditRunId == (snapshot.SelectedConversationRunId ?? snapshot.RunId)
            && (snapshot.State != GovernedAgentState.Cancelled || State == snapshot.State);
    }

    private async Task SelectApprovalModeAsync(
        bool fullAccess,
        CancellationToken cancellationToken)
    {
        if (_clearInFlight || _disposed)
        {
            return;
        }

        if (!IsApprovalScopeCurrent())
        {
            Refresh();
            return;
        }

        _approvalRevision++;
        _fullAccessSelected = fullAccess;
        _approvalModeChangePending = true;
        NotifyPolicyAvailabilityChanged();
        await ApplySelectedApprovalModeAsync(cancellationToken);
    }

    private async Task ApplySelectedApprovalModeAsync(
        CancellationToken cancellationToken)
    {
        if (!_approvalModeChangePending
            || _policyChangeInFlight
            || _clearInFlight
            || State is GovernedAgentState.Cancelling or GovernedAgentState.Cancelled
            || !_isRunBound)
        {
            return;
        }

        var revision = _approvalRevision;
        var fullAccess = _fullAccessSelected;
        _approvalModeChangePending = false;
        _policyChangeInFlight = true;
        NotifyPolicyAvailabilityChanged();
        try
        {
            var result = fullAccess
                ? await _runtime.EnableFullAccessAsync(cancellationToken)
                : await _runtime.DisableYoloAsync(cancellationToken);
            if (_disposed || revision != _approvalRevision)
            {
                return;
            }

            if (!result.IsAccepted)
            {
                if (result.Code is "agent_run_not_bound" or "agent_busy")
                {
                    _approvalModeChangePending = true;
                    Status = result.Message;
                    return;
                }

                _fullAccessSelected = HasYoloAuthority;
                Status = result.Message;
            }
        }
        finally
        {
            _policyChangeInFlight = false;
            NotifyPolicyAvailabilityChanged();
            if (!_disposed && revision != _approvalRevision && _approvalModeChangePending)
            {
                await ApplySelectedApprovalModeAsync(_lifetime.Token);
            }
        }
    }

    public Task ClearAsync(CancellationToken cancellationToken) =>
        CanClear
            ? ChangeConversationAsync(_runtime.ClearAsync, AgentText.ClearWhileWorking, cancellationToken)
            : Task.CompletedTask;

    public Task StartNewConversationAsync(CancellationToken cancellationToken) =>
        ChangeConversationAsync(
            _runtime.StartNewConversationAsync,
            AgentText.NewConversationWhileWorking,
            cancellationToken);

    public Task OpenConversationAsync(AgentRunId runId, CancellationToken cancellationToken) =>
        ChangeConversationAsync(
            token => _runtime.OpenConversationAsync(runId, token),
            AgentText.OpenConversationFailed,
            cancellationToken);

    public Task ForkConversationAsync(AgentConversationForkPoint forkPoint, CancellationToken cancellationToken) =>
        ChangeConversationAsync(
            token => _runtime.ForkConversationAsync(forkPoint, token),
            AgentText.CopyConversationFailed,
            cancellationToken);

    private async Task ChangeConversationAsync(
        Func<CancellationToken, ValueTask<bool>> change,
        string failure,
        CancellationToken cancellationToken)
    {
        if (IsBusy || _clearInFlight)
        {
            return;
        }

        _clearInFlight = true;
        NotifyAvailabilityChanged();
        try
        {
            if (!await change(cancellationToken))
            {
                Status = failure;
            }
            else if (!_disposed)
            {
                // A new draft has no run ID, just like the preceding draft.
                // Apply the new snapshot before re-enabling the composer,
                // even when the runtime notification is still queued.
                Refresh(conversationChanged: true);
            }
        }
        finally
        {
            _clearInFlight = false;
            NotifyAvailabilityChanged();
        }
    }

    public Task SelectModelAsync(
        AiProviderModelDescriptor model,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(model);
        cancellationToken.ThrowIfCancellationRequested();
        if (!Models.Contains(model) || !CanBrowseModels)
        {
            return Task.CompletedTask;
        }

        SelectedModel = model;
        _modelSelectionExplicit = true;
        IsAutoSelected = false;
        return Task.CompletedTask;
    }

    public async Task ToggleFavoriteModelAsync(
        AgentModelPickerItemViewModel item,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(item);
        if (SelectedProvider is not { } provider
            || Models.All(model => !string.Equals(
                model.Id,
                item.Id,
                StringComparison.Ordinal)))
        {
            return;
        }

        var favorite = new AgentModelFavorite(provider.Id, item.Id);
        var shouldFavorite = !item.IsFavorite;
        SetFavorite(favorite, shouldFavorite);
        RefreshFilteredModels();
        if (_favoriteStore is null)
        {
            return;
        }

        var result = await _favoriteStore.SetAsync(
            favorite,
            shouldFavorite,
            cancellationToken);
        if (result.IsSuccess)
        {
            return;
        }

        SetFavorite(favorite, !shouldFavorite);
        RefreshFilteredModels();
        if (result.Error?.Code == ApplicationRunErrorCode.Cancelled)
        {
            return;
        }

        ModelDiscoveryStatus = shouldFavorite
            && _favoriteModels.Count >= AgentModelFavorite.MaximumCount
                ? AgentText.FavoriteLimitReached(AgentModelFavorite.MaximumCount)
                : AgentText.FavoriteSaveFailed;
    }

    public async Task DeleteConversationAsync(
        AgentRunId runId,
        CancellationToken cancellationToken)
    {
        if (IsBusy || _clearInFlight)
        {
            return;
        }

        _clearInFlight = true;
        NotifyAvailabilityChanged();
        try
        {
            if (!await _runtime.DeleteConversationAsync(runId, cancellationToken))
            {
                Status = AgentText.DeleteConversationFailed;
            }
            else if (!_disposed)
            {
                Refresh(conversationChanged: runId == _auditRunId);
                Status = AgentText.ConversationDeleted;
            }
        }
        finally
        {
            _clearInFlight = false;
            NotifyAvailabilityChanged();
        }
    }

    public async Task LoadHistoryRetentionAsync(CancellationToken cancellationToken)
    {
        if (IsHistoryRetentionLoading)
        {
            return;
        }

        IsHistoryRetentionLoading = true;
        try
        {
            var result = await _runtime.GetHistoryRetentionAsync(cancellationToken);
            if (!result.IsSuccess || result.Value is not { } retention)
            {
                AgentHistoryStatus = result.Error?.Code
                    == AgentSessionCheckpointStoreErrorCode.CorruptData
                        ? AgentText.HistoryControlsCorrupt
                        : AgentText.HistoryControlsUnavailable;
                return;
            }

            _historyRetention = retention;
            SelectedHistoryRetentionOption = AllHistoryRetentionOptions
                .FirstOrDefault(option =>
                    option.MaximumRuns == retention.MaximumRuns
                    && option.MaximumAge == retention.MaximumAge)
                ?? new AgentHistoryRetentionOption(
                    CommonText.Custom,
                    retention.MaximumRuns,
                    retention.MaximumAge);
            AgentHistoryStatus = AgentText.HistoryRetentionKeeping(
                retention.MaximumRuns,
                AgentHistoryRetentionOption.WholeDays(retention.MaximumAge));
        }
        finally
        {
            IsHistoryRetentionLoading = false;
        }
    }

    public async Task ApplyHistoryRetentionAsync(CancellationToken cancellationToken)
    {
        if (!CanApplyHistoryRetention || _historyRetention is not { } current)
        {
            return;
        }

        IsHistoryRetentionSaving = true;
        try
        {
            var option = SelectedHistoryRetentionOption;
            var result = await _runtime.UpdateHistoryRetentionAsync(
                current,
                option.MaximumRuns,
                option.MaximumAge,
                cancellationToken);
            if (!result.IsSuccess || result.Value is not { } updated)
            {
                AgentHistoryStatus = result.Error?.Code switch
                {
                    AgentSessionCheckpointStoreErrorCode.RevisionConflict =>
                        AgentText.HistoryRetentionConflict,
                    AgentSessionCheckpointStoreErrorCode.CorruptData =>
                        AgentText.HistoryRetentionCorrupt,
                    _ => AgentText.HistoryRetentionFailed,
                };
                return;
            }

            _historyRetention = updated;
            AgentHistoryStatus = AgentText.HistoryRetentionApplied;
        }
        finally
        {
            IsHistoryRetentionSaving = false;
        }
    }

    public async ValueTask<AgentSessionCheckpointStoreResult<AgentRunHistoryExportReceipt>>
        ExportHistoryAsync(Stream destination, CancellationToken cancellationToken)
    {
        if (!CanExportHistory)
        {
            return AgentSessionCheckpointStoreResult<AgentRunHistoryExportReceipt>.Failure(
                new AgentSessionCheckpointStoreError(
                    AgentSessionCheckpointStoreErrorCode.StorageUnavailable,
                    AgentText.HistoryOperationActive));
        }

        IsHistoryExporting = true;
        try
        {
            var result = await _runtime.ExportHistoryAsync(destination, cancellationToken);
            AgentHistoryStatus = result.IsSuccess && result.Value is { } receipt
                ? AgentText.HistoryExported(receipt.RunCount)
                : result.Error?.Code == AgentSessionCheckpointStoreErrorCode.CorruptData
                    ? AgentText.HistoryExportStoppedCorrupt
                    : AgentText.HistoryExportFailedNoFile;
            return result;
        }
        finally
        {
            IsHistoryExporting = false;
        }
    }

    public void ReportHistoryExportPublicationFailure(bool cleanupUncertain = false)
    {
        AgentHistoryStatus = cleanupUncertain
            ? AgentText.HistoryExportCleanupFailed
            : AgentText.HistoryExportFailedPreserved;
    }

    public async Task RefreshModelsAsync(CancellationToken cancellationToken)
    {
        if (SelectedProvider is { } provider)
        {
            await DiscoverModelsAsync(provider.Id, cancellationToken);
        }
    }

    public Task RefreshAuditAsync(CancellationToken cancellationToken) =>
        LoadAuditAsync(replace: true, cancellationToken);

    public Task LoadOlderAuditAsync(CancellationToken cancellationToken) =>
        LoadAuditAsync(replace: false, cancellationToken);

    public async Task QuiesceAsync(CancellationToken cancellationToken)
    {
        ResetHiddenDisclosure();
        if (CanStop)
        {
            await StopAsync(cancellationToken);
        }

        Task activeSend;
        lock (_sendGate)
        {
            activeSend = _activeSend;
        }

        try
        {
            await activeSend.WaitAsync(cancellationToken);
        }
        catch (Exception) when (activeSend.IsFaulted || activeSend.IsCanceled)
        {
            // Quiescence waits for the send to end, not for it to succeed.
            // A send that had failed earlier rethrew here and aborted every
            // update restart: "Asura couldn't restart to finish the update".
        }
    }

    public void Cancel()
    {
        if (!_disposed && CanStop)
        {
            _ = StopForDisposalAsync();
        }
    }

    internal void ReportTargetUnavailable(string message)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        Status = message;
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _runtime.Changed -= OnRuntimeChanged;
        _profiles.ProfilesChanged -= OnProfilesChanged;
        _favoriteStore?.Changed -= OnFavoriteModelsChanged;
        UnwatchAutoRoute();
        _auditCancellation?.Cancel();
        _auditCancellation?.Dispose();
        _auditCancellation = null;
        _lifetime.Cancel();
        _lifetime.Dispose();
    }

    private async Task SendCoreAsync(
        GovernedAgentPrompt request,
        string prompt,
        bool embedsApprovalMode,
        CancellationToken cancellationToken)
    {
        string? failureStatus = null;
        try
        {
            GovernedAgentSendResult result;
            try
            {
                result = await _runtime.SendAsync(request, cancellationToken);
            }
            catch (Exception exception)
                when (exception is not (OperationCanceledException or OutOfMemoryException))
            {
                // A send that threw had already emptied the composer, so the
                // message vanished with no word of why. It is kept instead.
                SecretSafeDiagnosticProjection.WriteStandardError("desktop.agent.send-failed", exception);
                result = new GovernedAgentSendResult(
                    false,
                    "agent_send_failed",
                    AgentText.SendFailed);
            }

            if (!result.IsSuccess)
            {
                var recoverableDrafts = new List<string>();
                if (!result.InitialPromptCommitted && prompt.Length > 0)
                {
                    recoverableDrafts.Add(prompt);
                }

                if (result.RecoverableFollowUps is { Count: > 0 } followUps)
                {
                    recoverableDrafts.AddRange(
                        followUps.Select(followUp => followUp.Message));
                }

                if (recoverableDrafts.Count > 0)
                {
                    var recovered = string.Join(
                        Environment.NewLine + Environment.NewLine,
                        recoverableDrafts);
                    Prompt = string.IsNullOrEmpty(Prompt)
                        ? recovered
                        : Prompt + Environment.NewLine + Environment.NewLine + recovered;
                }

                if (!result.InitialPromptCommitted && PendingFiles.Count == 0)
                {
                    AddPendingFiles(request.Files);
                }

                if (!result.InitialPromptCommitted && PendingImages.Count == 0)
                {
                    foreach (var image in request.Images)
                    {
                        AddPendingImage(image);
                    }
                }

                failureStatus = result.Message;
            }
        }
        finally
        {
            if (embedsApprovalMode)
            {
                QueueRefresh();
            }
        }

        if (failureStatus is not null)
        {
            Status = failureStatus;
        }
    }

    private async Task RespondToQuestionAsync(
        AgentQuestionCardViewModel question,
        GovernedAgentQuestionResponse response,
        CancellationToken cancellationToken)
    {
        _questionResponseInFlight = true;
        NotifyQuestionAvailabilityChanged();
        try
        {
            var result = await _runtime.RespondToQuestionAsync(
                question.Id,
                response,
                cancellationToken);
            if (result.IsAccepted || IsStaleQuestionResponse(result.Code))
            {
                ClearQuestionIfCurrent(question.Id);
                QuestionResponseDraft = string.Empty;
            }

            if (!result.IsAccepted)
            {
                Status = result.Message;
            }
        }
        finally
        {
            _questionResponseInFlight = false;
            NotifyQuestionAvailabilityChanged();
        }
    }

    private async Task DecideCapabilityRequestAsync(
        AgentCapabilityRequestCardViewModel request,
        GovernedAgentCapabilityDecision decision,
        CancellationToken cancellationToken)
    {
        _capabilityDecisionInFlight = true;
        NotifyCapabilityRequestAvailabilityChanged();
        try
        {
            var result = await _runtime.DecideCapabilityRequestAsync(
                request.Id,
                decision,
                cancellationToken);
            if (result.IsAccepted
                || IsStaleCapabilityDecision(result.Code))
            {
                ClearCapabilityRequestIfCurrent(request.Id);
            }

            if (!result.IsAccepted)
            {
                Status = result.Message;
            }
        }
        finally
        {
            _capabilityDecisionInFlight = false;
            NotifyCapabilityRequestAvailabilityChanged();
        }
    }

    private async Task StopForDisposalAsync()
    {
        try
        {
            await _runtime.StopAsync(CancellationToken.None);
        }
        catch (ObjectDisposedException)
        {
        }
    }

    private void OnRuntimeChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        QueueRefresh();
    }

    private void OnProfilesChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        QueueRefresh();
    }

    private void OnFavoriteModelsChanged(object? sender, EventArgs e)
    {
        _ = sender;
        _ = e;
        _ = LoadFavoriteModelsAsync(_lifetime.Token);
    }

    private void QueueRefresh()
    {
        Interlocked.Exchange(ref _refreshPending, 1);
        if (Interlocked.CompareExchange(ref _refreshLoopRunning, 1, 0) == 0)
        {
            _ = DrainRefreshesAsync();
        }
    }

    private async Task DrainRefreshesAsync()
    {
        try
        {
            while (Interlocked.Exchange(ref _refreshPending, 0) == 1)
            {
                await _dispatcher.InvokeAsync(Refresh, _lifetime.Token);
                if (_dispatcher.RequiresFramePacing)
                {
                    await Task.Delay(
                        MinimumStreamingRefreshInterval,
                        _lifetime.Token);
                }
            }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested)
        {
        }
        finally
        {
            Interlocked.Exchange(ref _refreshLoopRunning, 0);
            if (!_disposed && Volatile.Read(ref _refreshPending) == 1)
            {
                QueueRefresh();
            }
        }
    }

    private void SynchronizeMessages(IReadOnlyList<AgentChatMessage> messages)
    {
        // Streaming ticks normally change only provisional text. Compare the
        // protected snapshot directly before allocating any row or replacing
        // its control. A changed secret occurrence needs a fresh disclosure.
        var destination = $"{SelectedProvider?.Name ?? AgentText.SelectedProviderFallback} / {SelectedModelName}";
        for (var index = 0; index < messages.Count; index++)
        {
            var message = messages[index];
            var disclosedTo = DisclosureDestinationLabel(message.DisclosureDestination);
            var existing = index < Messages.Count ? Messages[index] : null;
            if (existing is not null && existing.HasSamePresentation(message, disclosedTo))
            {
                existing.NextDisclosureDestination = destination;
                continue;
            }

            var projected = new AgentChatMessageViewModel(
                message.Role,
                message.Content,
                message.ReasoningSummary,
                message.Usage,
                message.Images,
                message.RequestedReasoningEffort,
                message.ForkPoint,
                message.Kind,
                message.Files,
                message.HiddenReferences,
                _runtime as IAgentChatSecretRuntime,
                message.DisclosedHiddenCount,
                disclosedTo,
                message.ChatMessageId)
            {
                NextDisclosureDestination = destination,
            };
            if (existing is null)
            {
                Messages.Add(projected);
            }
            else
            {
                Messages[index] = projected;
            }
        }

        while (Messages.Count > messages.Count)
        {
            Messages.RemoveAt(Messages.Count - 1);
        }
    }

    private void Refresh() => Refresh(conversationChanged: false);

    private void Refresh(bool conversationChanged)
    {
        var snapshot = _runtime.Snapshot;
        var previousState = State;
        var previousQuestionId = PendingQuestion?.Id;
        var previousApprovalId = PendingApproval?.Id;
        var previousCapabilityRequestId = PendingCapabilityRequest?.Id;
        if (_auditRunId != (snapshot.SelectedConversationRunId ?? snapshot.RunId))
        {
            _modelSelectionExplicit = false;
        }
        var selectedId = _modelSelectionExplicit ? SelectedProvider?.Id : snapshot.ProviderId ?? SelectedProvider?.Id;
        var selectedModelId = _modelSelectionExplicit ? SelectedModel?.Id : snapshot.ProviderId is not null
            && snapshot.ProviderId == selectedId
                ? snapshot.Model ?? snapshot.EffectivePolicy?.Model
                : selectedId == SelectedProvider?.Id
                    ? SelectedModel?.Id
                    : null;
        var hadProvider = HasProvider;
        Replace(
            Providers,
            _profiles.Profiles
                .Where(profile => profile.IsEnabled)
                .OrderBy(profile => profile.Order)
                .ThenBy(profile => profile.Name, DisplayOrder.Instance));
        if (hadProvider != HasProvider)
        {
            OnPropertyChanged(nameof(HasProvider));
            OnPropertyChanged(nameof(HasNoProvider));
        }
        if (HasNoProvider)
        {
            OnPropertyChanged(nameof(ProviderSetupHeading));
            OnPropertyChanged(nameof(ProviderSetupBody));
        }
        OnPropertyChanged(nameof(HasMultipleProviders));
        OnPropertyChanged(nameof(ShowProviderPicker));

        var selectedProvider = Providers.FirstOrDefault(profile => profile.Id == selectedId);
        // A restored transcript has messages and a provider, but no live broker run.
        // Keep approval-mode selection pending until the next prompt creates that run.
        var isRunBound = snapshot.RunId is not null;
        // Let the user choose a destination for retained history when its provider is gone.
        var boundProviderMissing = snapshot.ProviderId is not null
            && selectedProvider is null;
        SetSelectedProvider(selectedProvider
            ?? (boundProviderMissing ? null : Providers.FirstOrDefault()));
        UpdateModels(SelectedProvider, selectedModelId);

        _contextTokensUsed = snapshot.ContextTokensUsed;

        SynchronizeMessages(snapshot.Messages);
        if (_auditRunId != (snapshot.SelectedConversationRunId ?? snapshot.RunId))
        {
            ResetHiddenDisclosure();
        }
        NotifyContextWindowChanged();
        Replace(
            Conversations,
            (snapshot.Conversations.IsDefault
                    ? []
                    : snapshot.Conversations)
                .Select(item => new AgentConversationItemViewModel(
                    item.RunId,
                    item.Title,
                    item.Model ?? AgentText.ModelUnavailable,
                    DateText.Format(item.UpdatedAt),
                    item.RunId == (snapshot.SelectedConversationRunId
                        ?? snapshot.RunId)
                        || item.RunId == _runId && snapshot.HasMessages,
                    item.Availability)));
        RefreshFilteredConversations();
        OnPropertyChanged(nameof(HasConversationHistory));
        OnPropertyChanged(nameof(ConversationDeletedByClear));
        OnPropertyChanged(nameof(ClearDeletesConversation));
        OnPropertyChanged(nameof(ClearFailedRunAccessibleName));
        Replace(
            ContextItems,
            snapshot.ContextItems.Select(item => CreateContextItem(item, _fileProviderName)));
        OnPropertyChanged(nameof(HasContextItems));
        OnPropertyChanged(nameof(ContextInspectorSummary));
        OnPropertyChanged(nameof(ContextInspectorAccessibleName));
        if (!HasContextItems)
        {
            IsContextInspectorExpanded = false;
        }

        ProvisionalAssistantText = snapshot.ProvisionalAssistantText;
        ProvisionalReasoningSummary = snapshot.ProvisionalReasoningSummary;
        CurrentProgress = snapshot.CurrentProgress is { } progress
            ? new AgentProgressViewModel(progress)
            : null;
        State = snapshot.State;
        if (!_questionResponseInFlight
            && previousQuestionId != snapshot.PendingQuestion?.Id)
        {
            QuestionResponseDraft = string.Empty;
        }

        PendingQuestion = snapshot.PendingQuestion is { } question
            ? new AgentQuestionCardViewModel(question)
            : null;
        PendingCapabilityRequest = CreateCapabilityRequest(
            snapshot.PendingCapabilityRequest);
        PendingDesktopAccess = snapshot.PendingDesktopAccess is { } access
            ? PendingDesktopAccess?.Id == access.Id
                ? PendingDesktopAccess
                : new AgentDesktopAccessCardViewModel(
                    access.Id,
                    _macSystemSettingsList,
                    _openMacSystemSettings is not null)
            : null;
        var selectedConversationRunId = snapshot.SelectedConversationRunId
            ?? snapshot.RunId;
        var auditRunChanged = _auditRunId != selectedConversationRunId;
        if (auditRunChanged)
        {
            _hasActionActivity = false;
            ResetAudit(selectedConversationRunId);
        }

        TargetTitle = snapshot.TargetTitle;
        ExactTarget = FormatTarget(snapshot.Target);
        ConnectionBoundary = snapshot.ConnectionBoundary ?? string.Empty;
        WorkingDirectory = snapshot.WorkingDirectory ?? string.Empty;
        var effectivePolicy = snapshot.EffectivePolicy;
        ArgumentNullException.ThrowIfNull(effectivePolicy);
        _effectivePolicy = effectivePolicy;
        EffectivePolicyProvider = effectivePolicy.Provider;
        EffectivePolicyModel = effectivePolicy.Model;
        Replace(
            EffectivePolicyCapabilities,
            AgentPolicy.Capabilities.Select(capability =>
                new AgentPolicyCapabilityViewModel(
                    AgentPolicyPresentation.CapabilityName(capability),
                    AgentPolicyPresentation.PermissionName(
                        effectivePolicy.GetPermission(capability)))));
        var baselinePolicy = snapshot.BaselinePolicy ?? effectivePolicy;
        var runPolicy = snapshot.RunPolicy ?? baselinePolicy;
        Replace(
            PolicyComparison,
            AgentPolicy.Capabilities.Select(capability =>
                new AgentPolicyComparisonViewModel(
                    AgentPolicyPresentation.CapabilityName(capability),
                    AgentPolicyPresentation.PermissionName(
                        baselinePolicy.GetPermission(capability)),
                    AgentPolicyPresentation.PermissionName(
                        runPolicy.GetPermission(capability)),
                    AgentPolicyPresentation.PermissionName(
                        effectivePolicy.GetPermission(capability)))));
        PolicyGeneration = snapshot.PolicyGeneration;
        TerminalMutationAvailable = snapshot.TerminalMutationAvailable;
        _runHasTerminal = snapshot.ContextItems.Length == 0
            || snapshot.ContextItems.Any(item => item.Kind == PanelKind.Terminal);
        CapabilityNotice = ResolveCapabilityNotice(snapshot);
        PendingApproval = CreateApproval(snapshot.PendingApproval, snapshot.ContextItems);
        ActiveTool = snapshot.ActiveTool is null
            ? null
            : CreateToolActivity(snapshot.ActiveTool, snapshot.ContextItems);
        PanelActivity = IsActiveRunState(snapshot.State)
            && snapshot.PanelActivity is not null
                ? CreateToolActivity(snapshot.PanelActivity, snapshot.ContextItems)
                : null;
        _terminalMutationPermission = snapshot.TerminalMutationPermission;
        // Restored history has a selected conversation but no live run.
        // A stopped run can also retain its ID after authority was revoked.
        var approvalScopeChanged = conversationChanged || auditRunChanged || _runId != snapshot.RunId
            || (snapshot.State == GovernedAgentState.Cancelled && previousState != snapshot.State);
        if (approvalScopeChanged)
        {
            _approvalRevision++;
            _approvalModeChangePending = false;
        }

        if (approvalScopeChanged || (!_approvalModeChangePending && !_policyChangeInFlight))
        {
            _fullAccessSelected = snapshot.YoloAuthority is not null;
        }

        YoloAuthority = CreateYoloAuthority(snapshot.YoloAuthority);
        if (!_hasActionActivity
            && (snapshot.ActiveTool is not null || snapshot.PendingApproval is not null))
        {
            _hasActionActivity = true;
            OnPropertyChanged(nameof(HasAuditActivity));
        }

        _runId = snapshot.RunId;
        _runtimeCanSend = snapshot.CanSend;
        _runtimeCanCompact = snapshot.CanCompact;
        _runtimeCanQueueFollowUp = snapshot.CanQueueFollowUp;
        if (_queuedFollowUpCount != snapshot.QueuedFollowUpCount)
        {
            _queuedFollowUpCount = snapshot.QueuedFollowUpCount;
            OnPropertyChanged(nameof(QueuedFollowUpCount));
            OnPropertyChanged(nameof(QueuedFollowUpLabel));
            OnPropertyChanged(nameof(HasQueuedFollowUps));
        }
        SynchronizeQueuedFollowUps(
            snapshot.QueuedFollowUps.IsDefault
                ? Array.Empty<GovernedAgentQueuedFollowUp>()
                : snapshot.QueuedFollowUps);
        _runtimeCanStop = snapshot.CanStop;
        _isRunBound = isRunBound;
        Status = boundProviderMissing
            ? AgentText.ConversationProviderDisabled
            : snapshot.Status;
        ReportError(snapshot.PersistenceError, snapshot.HiddenContentNotSaved
            ? AgentText.PersistenceHiddenNotSaved : AgentText.PersistenceConversationNotSaved);
        NotifyAvailabilityChanged();
        NotifyContentChanged();
        Announce(
            previousState,
            previousApprovalId,
            previousQuestionId,
            previousCapabilityRequestId);
        if (_approvalModeChangePending
            && _isRunBound)
        {
            _ = ApplySelectedApprovalModeAsync(_lifetime.Token);
        }

        if (IsAuditExpanded
            && CanShowAudit
            && (auditRunChanged
                || (previousState != snapshot.State
                    && snapshot.State is
                        GovernedAgentState.Ready
                        or GovernedAgentState.Failed
                        or GovernedAgentState.Cancelled)))
        {
            _ = RefreshAuditAsync(_lifetime.Token);
        }

        if (IsActiveRunState(previousState)
            && snapshot.State is
                GovernedAgentState.Ready
                or GovernedAgentState.Failed
                or GovernedAgentState.Cancelled)
        {
            RunFinished?.Invoke(this, EventArgs.Empty);
        }
    }

    private void Announce(
        GovernedAgentState previousState,
        AgentApprovalId? previousApprovalId,
        AgentQuestionId? previousQuestionId,
        AgentCapabilityRequestId? previousCapabilityRequestId)
    {
        if (PendingApproval is { } approval && approval.Id != previousApprovalId)
        {
            AnnounceDecision(
                AgentText.AnnounceApproval(approval.ToolTitle, approval.TargetDisplayTitle));
        }
        else if (PendingQuestion is { } question && question.Id != previousQuestionId)
        {
            AnnounceDecision(AgentText.AnnounceQuestion(question.Question));
        }
        else if (PendingCapabilityRequest is { } request
            && request.Id != previousCapabilityRequestId)
        {
            AnnounceDecision(AgentText.AnnouncePermission(request.DisplayTitle));
        }
        else if (_compactInFlight)
        {
            // Compacting streams from the provider too, but it is not a run:
            // its start and finish are not announced as one. The compaction
            // status says how it went.
        }
        else if (State != previousState
            && IsActiveRunState(previousState)
            && State is GovernedAgentState.Ready
                or GovernedAgentState.Failed
                or GovernedAgentState.Cancelled)
        {
            Announcement = State switch
            {
                GovernedAgentState.Ready => AgentText.AnnounceResponseComplete,
                GovernedAgentState.Failed => Status.Length > 0
                    ? $"{FailureHeading}. {Status}"
                    : FailureHeading,
                _ => AgentText.AnnounceRunStopped,
            };
        }
        else if (State != previousState
            && IsActiveRunState(State)
            && !IsActiveRunState(previousState)
            && _hasAnnouncedState)
        {
            // A run that starts out of sight, from a queued follow-up or with
            // the panel hidden, is heard; so is the next outcome, because the
            // region's text changes in between.
            AnnounceDecision(RunStartedAnnouncement);
        }
        else if ((previousApprovalId is not null && PendingApproval is null)
            || (previousQuestionId is not null && PendingQuestion is null)
            || (previousCapabilityRequestId is not null && PendingCapabilityRequest is null))
        {
            // An answered decision is no longer news: clearing it means the
            // next request, even a word-for-word repeat such as a second
            // command in the same terminal, is a change the live region
            // announces.
            Announcement = string.Empty;
        }

        // A run already under way when the panel first binds did not just
        // start; only later starts are news.
        _hasAnnouncedState = true;
    }

    internal static string RunStartedAnnouncement => AgentText.AnnounceRunStarted;

    private bool _hasAnnouncedState;

    // A live region speaks only when its text changes, so a request that
    // repeats the previous one word for word is first cleared.
    private void AnnounceDecision(string text)
    {
        if (string.Equals(Announcement, text, StringComparison.Ordinal))
        {
            Announcement = string.Empty;
        }

        Announcement = text;
    }

    private static bool IsActiveRunState(GovernedAgentState state) => state is
        GovernedAgentState.StreamingProvider
        or GovernedAgentState.AwaitingUserInput
        or GovernedAgentState.AwaitingCapabilityDecision
        or GovernedAgentState.AwaitingApproval
        or GovernedAgentState.RunningTool
        or GovernedAgentState.Cancelling;

    private async Task LoadAuditAsync(
        bool replace,
        CancellationToken cancellationToken)
    {
        if (!AuditEvidenceUiEnabled
            || _auditReader is null
            || _auditRunId is not { } runId
            || IsAuditLoading
            || !IsAuditExpanded
            || (!replace && _nextAuditCursor is null))
        {
            return;
        }

        _auditCancellation?.Dispose();
        _auditCancellation = CancellationTokenSource.CreateLinkedTokenSource(
            cancellationToken,
            _lifetime.Token);
        var operationCancellation = _auditCancellation;
        var cursor = replace ? null : _nextAuditCursor;
        IsAuditLoading = true;
        AuditStatus = replace
            ? AgentText.AuditLoading
            : AgentText.AuditLoadingOlder;

        AuditStoreResult<AgentRunAuditPage>? result = null;
        try
        {
            result = await _auditReader.ReadAsync(
                new AgentRunAuditQuery(runId, cursor),
                operationCancellation.Token);
        }
        catch (OperationCanceledException)
            when (operationCancellation.IsCancellationRequested)
        {
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            _ = exception;
            if (_auditRunId == runId)
            {
                AuditStatus = AgentText.AuditUnavailable;
            }
        }
        finally
        {
            if (ReferenceEquals(_auditCancellation, operationCancellation))
            {
                _auditCancellation = null;
                operationCancellation.Dispose();
                IsAuditLoading = false;
            }
        }

        if (result is null || _auditRunId != runId)
        {
            return;
        }

        if (!result.IsSuccess)
        {
            AuditStatus = AuditFailureStatus(result.Error!.Code);
            return;
        }

        var page = result.Value!;
        if (replace)
        {
            Replace(
                AuditEntries,
                page.Entries.Select(CreateAuditEntry));
        }
        else
        {
            foreach (var entry in page.Entries)
            {
                AuditEntries.Add(CreateAuditEntry(entry));
            }
        }

        _nextAuditCursor = page.Next;
        NotifyAuditContentChanged();
        AuditStatus = AuditEntries.Count == 0
            ? AgentText.AuditEmpty
            : _nextAuditCursor is null
                ? AgentText.AuditShowingAll
                : AgentText.AuditShowingNewest;
    }

    private void ResetAudit(AgentRunId? runId)
    {
        _auditCancellation?.Cancel();
        _auditCancellation?.Dispose();
        _auditCancellation = null;
        _auditRunId = runId;
        _nextAuditCursor = null;
        AuditEntries.Clear();
        IsAuditLoading = false;
        if (runId is null)
        {
            IsAuditExpanded = false;
        }

        AuditStatus = runId is null
            ? AgentText.AuditSendToRecord
            : AgentText.AuditExpandToLoad;
        OnPropertyChanged(nameof(CanShowAudit));
        OnPropertyChanged(nameof(HasAuditActivity));
        NotifyAuditContentChanged();
        NotifyContentChanged();
    }

    private static AgentAuditEntryViewModel CreateAuditEntry(
        AgentRunAuditEntry entry) =>
        entry switch
        {
            AgentRunAuditActionEntry action => CreateActionAuditEntry(action),
            AgentRunAuditPolicyEntry policy => CreatePolicyAuditEntry(policy),
            _ => throw new ArgumentOutOfRangeException(
                nameof(entry),
                entry.GetType(),
                "The agent audit entry kind is unsupported."),
        };

    /// <summary>
    /// A recorded action as a person reads it: what ran, how it ended, and
    /// who let it run, in words. The identifiers that bind the record to one
    /// exact action (the tool ID, the policy generation, the target digest,
    /// and the result or error code) are for checking, not reading, so they
    /// sit in Details.
    /// </summary>
    internal static AgentAuditEntryViewModel CreateActionAuditEntry(
        AgentRunAuditActionEntry action)
    {
        var title = BuiltInAgentTools.Catalog.TryGet(
                action.ToolName,
                out var descriptor)
            ? descriptor!.Title
            : action.ToolName;
        var summary = new List<string>(3)
        {
            AgentPolicyPresentation.CapabilityName(action.Capability),
            AgentPolicyPresentation.RiskName(action.Risk),
        };
        if (action.AuthorizationSource is { } source)
        {
            summary.Add(AgentPolicyPresentation.AuthorizationSourceName(source));
        }

        var details = new List<AgentApprovalFactViewModel>(6)
        {
            new(AgentText.ApprovalToolIdLabel, action.ToolName),
            new(AgentText.ApprovalPermissionLabel, AgentPolicyPresentation.PermissionName(action.Permission)),
        };
        if (action.PolicyGeneration is { } generation)
        {
            details.Add(new(
                AgentText.AuditPolicyGeneration,
                generation.ToString(CultureInfo.InvariantCulture)));
        }

        details.Add(new(AgentText.AuditVerifiedTarget, ShortDigest(action.TargetIdentity)));
        if (action.ResultCode is { } resultCode)
        {
            details.Add(new(AgentText.AuditResultCode, resultCode));
        }

        if (action.ErrorCode is { } errorCode)
        {
            details.Add(new(AgentText.AuditErrorCode, errorCode.ToString()));
        }

        return new AgentAuditEntryViewModel(
            AgentText.AuditKindAction,
            title,
            AgentPolicyPresentation.OutcomeName(action.LatestOutcome),
            string.Join(" · ", summary),
            string.Join(
                " → ",
                action.Phases.Select(phase => AgentPolicyPresentation.OutcomeName(phase.Outcome))),
            AuditActionResult(action),
            DateText.FormatWithSeconds(action.OccurredAtUtc),
            details);
    }

    internal static AgentAuditEntryViewModel CreatePolicyAuditEntry(
        AgentRunAuditPolicyEntry policy)
    {
        var result = policy.YoloExpiresAtUtc is { } expiry
            ? AgentText.AuditAccessEnds(DateText.Format(expiry))
            : string.Empty;
        return new AgentAuditEntryViewModel(
            AgentText.AuditKindPermissions,
            AgentPolicyPresentation.PolicyTransitionName(policy.Transition),
            AgentPolicyPresentation.OutcomeName(AuditOutcome.Succeeded),
            string.Empty,
            string.Empty,
            result,
            DateText.FormatWithSeconds(policy.OccurredAtUtc),
            [
                new(
                    AgentText.AuditPolicyGeneration,
                    policy.PolicyGeneration.ToString(CultureInfo.InvariantCulture)),
                new(AgentText.AuditVerifiedTarget, ShortDigest(policy.TargetIdentity)),
            ]);
    }

    // "Took 25 ms · 1 result", or why it didn't run: "Not run · You denied it".
    private static string AuditActionResult(AgentRunAuditActionEntry action)
    {
        // The broker records an error code only for an action that never
        // dispatched: denied, expired, or revoked after its start was
        // recorded but before the tool ran (that case also carries a result
        // code and a zero duration, which would read as "Took 0 ms").
        if (action.ErrorCode is { } errorCode)
        {
            return AgentText.AuditNotRun(AgentPolicyPresentation.ErrorName(errorCode));
        }

        // Recovery closes an action left open when Asura stopped; its
        // duration spans the restart, so it says nothing about the action.
        if (string.Equals(
                action.ResultCode,
                AgentAuditRecovery.RecoveryResultCode,
                StringComparison.Ordinal))
        {
            return AgentText.AuditResultUnknown;
        }

        var values = new List<string>(2);
        if (action.ExecutionDurationMilliseconds is { } duration)
        {
            values.Add(AgentText.AuditTook(DurationText.Elapsed(duration)));
        }

        if (action.ResultCount is { } count)
        {
            values.Add(AgentText.ResultCount(count));
        }

        return string.Join(" · ", values);
    }

    private static string ShortDigest(AgentActionDigest digest) =>
        $"{digest.Value[..12]}…";

    private static string AuditFailureStatus(AuditStoreErrorCode code) =>
        code switch
        {
            AuditStoreErrorCode.Cancelled =>
                AgentText.AuditLoadCanceled,
            AuditStoreErrorCode.InvalidQuery =>
                AgentText.AuditChanged,
            AuditStoreErrorCode.StorageFailure =>
                AgentText.AuditReadFailed,
            _ => AgentText.AuditUnavailable,
        };

    private static bool IsStaleQuestionResponse(string code) =>
        code is
            "question_not_found"
            or "question_expired"
            or "question_cancelled"
            or "target_changed";

    private static bool IsStaleCapabilityDecision(string code) =>
        code is
            "capability_request_not_found"
            or "capability_request_expired"
            or "capability_request_cancelled"
            or "capability_request_unavailable"
            or "policy_changed"
            or "target_changed";

    private void ClearQuestionIfCurrent(AgentQuestionId questionId)
    {
        if (PendingQuestion?.Id == questionId)
        {
            PendingQuestion = null;
        }
    }

    private void ClearCapabilityRequestIfCurrent(
        AgentCapabilityRequestId requestId)
    {
        if (PendingCapabilityRequest?.Id == requestId)
        {
            PendingCapabilityRequest = null;
        }
    }

    private void NotifyAuditContentChanged()
    {
        OnPropertyChanged(nameof(HasAuditEntries));
        OnPropertyChanged(nameof(AuditSummary));
        OnPropertyChanged(nameof(CanLoadOlderAudit));
        OnPropertyChanged(nameof(CanRefreshAudit));
    }

    private static AgentContextItemViewModel CreateContextItem(
        GovernedAgentContextItem item,
        Func<string, string?>? fileProviderName)
    {
        ArgumentNullException.ThrowIfNull(item);
        var panelKind = PanelTypeNames.Name(item.Kind);
        var title = item.PanelTitle ?? AgentText.UntitledPanel(panelKind);
        var tabTitle = item.TabTitle ?? AgentText.UntitledTab;
        var exactIdentity =
            $"{panelKind} · window/{item.WindowId.Value} · "
            + $"workspace/{item.WorkspaceId.Value} · "
            + $"tab/{item.TabId.Value} · panel/{item.PanelId.Value} · "
            + $"session/{item.SessionId.Value}";
        var context = item.Kind switch
        {
            PanelKind.Browser =>
                AgentText.ContextBrowserAvailable,
            PanelKind.FileViewer
                when item.FileProviderProfileId is { } providerProfile
                     && item.FileRootDisplay is { } trustedRoot =>
                AgentText.ContextFilesRoot(
                    fileProviderName?.Invoke(providerProfile) ?? providerProfile,
                    trustedRoot),
            PanelKind.FileViewer =>
                AgentText.ContextNoFiles,
            PanelKind.Statistics =>
                AgentText.ContextStatisticsAvailable,
            PanelKind.ProcessMonitor =>
                AgentText.ContextProcessesAvailable,
            _ => (item.ConnectionBoundary, item.WorkingDirectory) switch
            {
                (not null, not null) =>
                    $"{item.ConnectionBoundary} · {item.WorkingDirectory}",
                (not null, null) => item.ConnectionBoundary,
                (null, not null) => item.WorkingDirectory,
                _ => AgentText.ContextNotReported,
            },
        };
        var presence = item.IsFocused
            ? AgentText.PresenceFocused
            : item.IsVisible
                ? AgentText.PresenceVisible
                : AgentText.PresenceBackground;
        var activeWork = item.HasActiveWork ? " · " + AgentText.ContextActiveWork : string.Empty;
        var state =
            $"{presence} · {SessionLifecycleName(item.Lifecycle)} · "
            + $"{SessionHealthName(item.Health)}{activeWork}";
        var operations = item.SupportedOperations.Length == 0
            ? AgentText.ContextNoOperations(panelKind)
            : string.Join(" · ", item.SupportedOperations);

        return new AgentContextItemViewModel(
            item.Kind,
            title,
            tabTitle,
            exactIdentity,
            context,
            state,
            operations,
            AgentText.ContextItemName(title, tabTitle, state, exactIdentity, context, operations));
    }

    private static string ResolveCapabilityNotice(GovernedAgentSnapshot snapshot)
    {
        var hasTerminal = snapshot.ContextItems.Any(
                item => item.Kind == PanelKind.Terminal)
            || snapshot.ContextItems.Length == 0
            && snapshot.Target is not null;
        var hasBrowser = snapshot.ContextItems.Any(
            item => item.Kind == PanelKind.Browser);
        var hasFiles = snapshot.ContextItems.Any(
            item => item.Kind == PanelKind.FileViewer);
        var hasStatistics = snapshot.ContextItems.Any(
            item => item.Kind == PanelKind.Statistics);
        var hasProcesses = snapshot.ContextItems.Any(
            item => item.Kind == PanelKind.ProcessMonitor);
        var statisticsNotice =
            snapshot.EffectivePolicy.GetPermission(
                AgentCapability.SystemData) == AgentPermission.Off
                ? AgentText.StatisticsDisabledNotice
                : AgentText.StatisticsAvailableNotice;
        var processNotice =
            snapshot.EffectivePolicy.GetPermission(
                AgentCapability.ProcessData) == AgentPermission.Off
                ? AgentText.ProcessDisabledNotice
                : AgentText.ProcessAvailableNotice;
        var capabilityNotice = !string.IsNullOrWhiteSpace(snapshot.CapabilityNotice)
            ? snapshot.CapabilityNotice
            : hasTerminal && snapshot.TerminalMutationAvailable
                ? AgentText.TerminalToolsAvailableNotice
                : hasTerminal
                    ? PendingCapabilityNotice
                    : hasBrowser
                        ? AgentText.BrowserToolsAvailableNotice
                        : hasFiles
                            ? AgentText.FileToolsScopeNotice
                            : hasStatistics
                                ? statisticsNotice
                                : hasProcesses
                                    ? processNotice
                                    : PendingCapabilityNotice;
        if (hasBrowser && hasTerminal)
        {
            capabilityNotice += " " + AgentText.BrowserToolsAvailableNotice;
        }

        if (hasFiles && (hasTerminal || hasBrowser))
        {
            capabilityNotice += " " + AgentText.FileToolsScopeNotice;
        }

        if (hasStatistics && (hasTerminal || hasBrowser || hasFiles))
        {
            capabilityNotice += $" {statisticsNotice}";
        }

        if (hasProcesses
            && (hasTerminal || hasBrowser || hasFiles || hasStatistics))
        {
            capabilityNotice += $" {processNotice}";
        }

        return capabilityNotice;
    }

    private static AgentApprovalCardViewModel? CreateApproval(
        GovernedAgentApproval? approval,
        IReadOnlyCollection<GovernedAgentContextItem> context)
    {
        if (approval is null)
        {
            return null;
        }

        var displayTitle = AgentTargetPresentation.HumanTitle(
            approval.Presentation.TargetTitle,
            approval.Target,
            context: context);
        var workspace = approval.Target switch
        {
            AgentTarget.Panel panel => panel.WorkspaceId,
            AgentTarget.OpenTab tab => tab.WorkspaceId,
            AgentTarget.SelectedPanels panels => panels.Panels[0].WorkspaceId,
            AgentTarget.ConnectionSession session =>
                context.FirstOrDefault(item => item.SessionId == session.SessionId)?.WorkspaceId,
            _ => null,
        };
        return new AgentApprovalCardViewModel(
            approval.Id,
            approval.ToolName,
            approval.ToolTitle,
            approval.Risk,
            AgentPolicyPresentation.PermissionName(approval.Permission),
            approval.Presentation.TargetTitle,
            FormatTarget(approval.Target),
            approval.Presentation.Host ?? AgentText.NotReported,
            approval.Presentation.WorkingDirectory ?? AgentText.NotReported,
            [.. approval.Presentation.Arguments
                .Select(argument => new AgentApprovalArgumentViewModel(
                    argument.Name,
                    argument.DisplayValue,
                    argument.IsSensitive))],
            DateText.Format(approval.ExpiresAtUtc),
            approval.TemporarilyYieldsTerminalInput)
        {
            TargetDisplayTitle = displayTitle,
            TargetPlace = AgentTargetPresentation.Place(displayTitle, approval.Target, context),
            WorkspaceName = workspace is { } id
                ? context.FirstOrDefault(item => item.WorkspaceId == id)?.WorkspaceTitle
                : null,
        };
    }

    private static AgentCapabilityRequestCardViewModel? CreateCapabilityRequest(
        GovernedAgentCapabilityRequest? request)
    {
        if (request is null)
        {
            return null;
        }

        return new AgentCapabilityRequestCardViewModel(
            request.Id,
            request.DisplayTitle,
            request.CapabilityToken,
            request.TargetTitle,
            FormatTarget(request.Target),
            [.. request.AffectedToolTitles],
            DateText.Format(request.ExpiresAtUtc));
    }

    private static AgentYoloAuthorityViewModel? CreateYoloAuthority(
        GovernedAgentYoloAuthority? authority)
    {
        if (authority is null)
        {
            return null;
        }

        if (authority.ExpiresAtUtc == AgentYoloConfirmation.RunLifetimeExpiry)
        {
            return new AgentYoloAuthorityViewModel(
                FormatTarget(authority.Target),
                AgentText.YoloUntilChanged,
                string.Empty);
        }

        var duration = authority.ExpiresAtUtc - authority.ConfirmedAtUtc;
        return new AgentYoloAuthorityViewModel(
            FormatTarget(authority.Target),
            AgentText.YoloMinutesWindow(duration.TotalMinutes.ToString("0", CultureInfo.CurrentCulture)),
            DateText.Format(authority.ExpiresAtUtc));
    }

    private static string FormatTarget(AgentTarget? target) =>
        target switch
        {
            null => string.Empty,
            AgentTarget.Panel panel =>
                $"window/{panel.WindowId.Value} · workspace/{panel.WorkspaceId.Value} · "
                + $"tab/{panel.TabId.Value} · panel/{panel.PanelId.Value}",
            AgentTarget.ConnectionSession session =>
                $"session/{session.SessionId.Value}",
            AgentTarget.OpenTab tab =>
                $"window/{tab.WindowId.Value} · workspace/{tab.WorkspaceId.Value} · "
                + $"tab/{tab.TabId.Value}",
            AgentTarget.Workspace workspace =>
                $"window/{workspace.WindowId.Value} · workspace/{workspace.WorkspaceId.Value}",
            AgentTarget.SelectedPanels selected =>
                $"window/{selected.Panels[0].WindowId.Value} · "
                + $"workspace/{selected.Panels[0].WorkspaceId.Value} · panels ["
                + string.Join(
                    ", ",
                    selected.Panels.Select(panel =>
                        $"{panel.TabId.Value}/{panel.PanelId.Value}"))
                + "]",
            _ => throw new ArgumentOutOfRangeException(
                nameof(target),
                target.GetType(),
                "The agent target kind isn't supported."),
        };

    private static string SessionLifecycleName(SessionLifecycle lifecycle) =>
        lifecycle switch
        {
            SessionLifecycle.Starting => AgentText.SessionStarting,
            SessionLifecycle.Active => AgentText.SessionRunning,
            SessionLifecycle.Closing => AgentText.SessionClosing,
            SessionLifecycle.Closed => AgentText.SessionClosed,
            SessionLifecycle.Failed => AgentText.SessionFailed,
            _ => throw new ArgumentOutOfRangeException(nameof(lifecycle)),
        };

    private static string SessionHealthName(SessionHealth health) =>
        health switch
        {
            SessionHealth.Starting => AgentText.SessionConnecting,
            SessionHealth.Healthy => AgentText.SessionHealthy,
            SessionHealth.Degraded => AgentText.SessionDegraded,
            SessionHealth.Unavailable => CommonText.Unavailable,
            SessionHealth.Failed => AgentText.SessionNotResponding,
            SessionHealth.Ended => AgentText.SessionEnded,
            _ => throw new ArgumentOutOfRangeException(nameof(health)),
        };

    private static string FormatTokenCount(long value)
    {
        if (value < 1_000)
        {
            return value.ToString("N0", CultureInfo.CurrentCulture);
        }

        var divisor = value >= 1_000_000 ? 1_000_000d : 1_000d;
        var suffix = value >= 1_000_000 ? "m" : "k";
        var scaled = value / divisor;
        var format = scaled >= 100 ? "0" : "0.#";
        return scaled.ToString(format, CultureInfo.CurrentCulture) + suffix;
    }

    private void NotifyContextWindowChanged()
    {
        OnPropertyChanged(nameof(HasContextWindow));
        OnPropertyChanged(nameof(ContextUsedTokens));
        OnPropertyChanged(nameof(ContextEffectiveLimit));
        OnPropertyChanged(nameof(ContextWindowPercent));
        OnPropertyChanged(nameof(ContextWindowPercentLabel));
        OnPropertyChanged(nameof(ContextWindowAccessibleName));
        OnPropertyChanged(nameof(ContextWindowUsageLabel));
    }

    private void NotifyAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanCompact));
        OnPropertyChanged(nameof(CompactUnavailableReason));
        OnPropertyChanged(nameof(HasCompactUnavailableReason));
        CompactCommand.RaiseCanExecuteChanged();
        OnPropertyChanged(nameof(CanSend));
        OnPropertyChanged(nameof(CanOfferFollowUpQueue));
        OnPropertyChanged(nameof(CanQueueFollowUp));
        OnPropertyChanged(nameof(CanSubmitPrompt));
        OnPropertyChanged(nameof(CanShowPrimaryAction));
        OnPropertyChanged(nameof(ShowPrimaryAction));
        OnPropertyChanged(nameof(ShowStopAction));
        OnPropertyChanged(nameof(ShowComposer));
        OnPropertyChanged(nameof(PrimaryActionLabel));
        OnPropertyChanged(nameof(PrimaryActionAccessibleName));
        OnPropertyChanged(nameof(PromptPlaceholder));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanStop));
        OnPropertyChanged(nameof(CanRequestStop));
        OnPropertyChanged(nameof(CanClear));
        OnPropertyChanged(nameof(CanChangeProvider));
        OnPropertyChanged(nameof(CanChangeTarget));
        OnPropertyChanged(nameof(CanBrowseModels));
        OnPropertyChanged(nameof(CanChangeModel));
        OnPropertyChanged(nameof(CanSelectReasoningEffort));
        OnPropertyChanged(nameof(CanSelectServiceTier));
        OnPropertyChanged(nameof(CanAttachImages));
        OnPropertyChanged(nameof(CanAttachFiles));
        OnPropertyChanged(nameof(CanEnterPrompt));
        OnPropertyChanged(nameof(CanUseComposerOptions));
        OnPropertyChanged(nameof(CanUseModelPicker));
        OnPropertyChanged(nameof(CanStartConversation));
        OnPropertyChanged(nameof(ConnectionStatus));
        OnPropertyChanged(nameof(NeedsProviderAttention));
        OnPropertyChanged(nameof(HasCapabilityNotice));
        OnPropertyChanged(nameof(HasStandingCapabilityNotice));
        NotifyPolicyAvailabilityChanged();
        NotifyQuestionAvailabilityChanged();
        NotifyCapabilityRequestAvailabilityChanged();
    }

    private void NotifyHistoryAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanApplyHistoryRetention));
        OnPropertyChanged(nameof(CanExportHistory));
    }

    private static AgentToolActivityViewModel CreateToolActivity(
        GovernedAgentToolActivity activity,
        IReadOnlyCollection<GovernedAgentContextItem> context) =>
        new(
            activity.ToolName,
            activity.ToolTitle,
            activity.Risk,
            activity.TargetTitle,
            activity.CancellationRequested,
            activity.PanelId)
        {
            TargetDisplayTitle = AgentTargetPresentation.HumanTitle(
                activity.TargetTitle,
                panelId: activity.PanelId,
                context: context),
        };

    private void SynchronizeQueuedFollowUps(
        IReadOnlyList<GovernedAgentQueuedFollowUp> queued)
    {
        GovernedAgentQueuedFollowUp[] desired = queued.Count == 0
            ? []
            : [.. queued];
        var desiredIds = desired.Select(item => item.Id).ToHashSet();
        for (var index = QueuedFollowUps.Count - 1; index >= 0; index--)
        {
            if (!desiredIds.Contains(QueuedFollowUps[index].Id))
            {
                QueuedFollowUps.RemoveAt(index);
            }
        }

        for (var index = 0; index < desired.Length; index++)
        {
            var snapshot = desired[index];
            var existing = QueuedFollowUps.FirstOrDefault(item => item.Id == snapshot.Id);
            if (existing is null)
            {
                existing = new AgentQueuedFollowUpViewModel(
                    snapshot,
                    UpdateQueuedFollowUpAsync,
                    RemoveQueuedFollowUpAsync,
                    SteerQueuedFollowUpAsync);
                QueuedFollowUps.Insert(index, existing);
            }
            else
            {
                existing.Apply(snapshot);
                var currentIndex = QueuedFollowUps.IndexOf(existing);
                if (currentIndex != index)
                {
                    QueuedFollowUps.Move(currentIndex, index);
                }
            }
        }

    }

    private void UpdateModelCapabilities(AiProviderModelDescriptor? model)
    {
        var supported = model?.SupportedReasoningEfforts
            ?? [AgentReasoningEffort.Automatic];
        ReasoningEfforts = Array.AsReadOnly(
            AllReasoningEffortOptions
                .Where(option => supported.Contains(option.Value))
                .ToArray());
        if (ReasoningEfforts.Any(option => option.Value == SelectedReasoningEffort.Value))
        {
            UpdateServiceTiers(model);
            return;
        }

        SelectedReasoningEffort = ReasoningEfforts[0];
        UpdateServiceTiers(model);
    }

    private void UpdateServiceTiers(AiProviderModelDescriptor? model)
    {
        var supported = model?.SupportedServiceTiers ?? [];
        ServiceTiers = Array.AsReadOnly(
            AllServiceTierOptions
                .Where(option => supported.Contains(option.Value))
                .ToArray());
        if (ServiceTiers.Any(option => option.Value == SelectedServiceTier.Value))
        {
            return;
        }

        _selectedServiceTier = ServiceTiers.FirstOrDefault()
            ?? AllServiceTierOptions[0];
        OnPropertyChanged(nameof(SelectedServiceTier));
    }

    private void UpdateModels(
        AiProviderProfileDescriptor? provider,
        string? preferredModelId)
    {
        if (provider is null)
        {
            Models = [];
            SelectedModel = null;
            return;
        }

        var models = provider.Models;
        if (!string.IsNullOrWhiteSpace(preferredModelId)
            && models.All(model => !string.Equals(
                model.Id,
                preferredModelId,
                StringComparison.Ordinal)))
        {
            models = models.Insert(
                0,
                new AiProviderModelDescriptor(preferredModelId, preferredModelId));
        }

        Models = models;
        SelectedModel = models.FirstOrDefault(model => string.Equals(
                model.Id,
                preferredModelId ?? provider.DefaultModel,
                StringComparison.Ordinal))
            ?? models[0];
        RefreshFilteredModels();
    }

    private async Task DiscoverModelsAsync(
        AiProviderProfileId profileId,
        CancellationToken cancellationToken)
    {
        IsDiscoveringModels = true;
        ModelDiscoveryStatus = string.Empty;
        try
        {
            var result = await _profiles.DiscoverModelsAsync(profileId, cancellationToken);
            if (!result.IsSuccess)
            {
                ModelDiscoveryStatus = result.Message;
            }
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
        finally
        {
            IsDiscoveringModels = false;
        }
    }

    private void RefreshFilteredModels()
    {
        var query = ModelSearch.Trim();
        var provider = SelectedProvider;
        var providerName = provider?.Name ?? AgentText.ProviderUnavailableName;
        Replace(
            FilteredModels,
            Models
                .Select(model => new AgentModelPickerItemViewModel(
                    model,
                    providerName,
                    provider is not null && _favoriteModels.Contains(
                        new AgentModelFavorite(provider.Id, model.Id)),
                    IsCurrent: string.Equals(model.Id, SelectedModel?.Id, StringComparison.Ordinal)))
                .Where(item => query.Length == 0
                    || item.DisplayName.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || item.Id.Contains(query, StringComparison.OrdinalIgnoreCase)
                    || item.ProviderName.Contains(query, StringComparison.OrdinalIgnoreCase))
                .OrderByDescending(item => item.IsFavorite));
        OnPropertyChanged(nameof(HasNoModelMatches));
    }

    private void RefreshFilteredConversations()
    {
        var query = ConversationSearch.Trim();
        Replace(
            FilteredConversations,
            Conversations.Where(item => query.Length == 0
                || item.Title.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.Model.Contains(query, StringComparison.OrdinalIgnoreCase)
                || item.UpdatedAt.Contains(query, StringComparison.OrdinalIgnoreCase)));
        OnPropertyChanged(nameof(HasNoConversationMatches));
    }

    private async Task LoadFavoriteModelsAsync(CancellationToken cancellationToken)
    {
        if (_favoriteStore is null)
        {
            return;
        }

        try
        {
            var result = await _favoriteStore.ListAsync(cancellationToken);
            if (!result.IsSuccess || result.Value is null)
            {
                return;
            }

            await _dispatcher.InvokeAsync(
                () =>
                {
                    _favoriteModels.Clear();
                    foreach (var favorite in result.Value)
                    {
                        _favoriteModels.Add(favorite);
                    }

                    RefreshFilteredModels();
                },
                cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
        }
    }

    private void SetFavorite(AgentModelFavorite favorite, bool isFavorite)
    {
        if (isFavorite)
        {
            _favoriteModels.Add(favorite);
        }
        else
        {
            _favoriteModels.Remove(favorite);
        }
    }

    private void NotifyPendingImagesChanged()
    {
        OnPropertyChanged(nameof(HasPendingImages));
        OnPropertyChanged(nameof(PendingImagesLabel));
        OnPropertyChanged(nameof(CanAttachImages));
        OnPropertyChanged(nameof(CanAttachFiles));
        OnPropertyChanged(nameof(CanSend));
        OnPropertyChanged(nameof(CanSubmitPrompt));
    }

    private void NotifyActionCancellationChanged()
    {
        OnPropertyChanged(nameof(CanCancelActiveAction));
        OnPropertyChanged(nameof(ActiveActionCancellationLabel));
    }

    private void NotifyPolicyAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanOfferYolo));
        OnPropertyChanged(nameof(CanEnableYolo));
        OnPropertyChanged(nameof(CanDisableYolo));
        OnPropertyChanged(nameof(PolicyModeLabel));
        OnPropertyChanged(nameof(AccessModeLabel));
        OnPropertyChanged(nameof(AccessModeHelp));
        OnPropertyChanged(nameof(IsFullAccessSelected));
        OnPropertyChanged(nameof(IsAskForApprovalSelected));
    }

    private void NotifyQuestionAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanRespondToQuestion));
        OnPropertyChanged(nameof(CanSubmitQuestionResponse));
        OnPropertyChanged(nameof(CanDeclineQuestion));
    }

    private void NotifyCapabilityRequestAvailabilityChanged()
    {
        OnPropertyChanged(nameof(CanDecideCapabilityRequest));
    }

    private void NotifyContentChanged()
    {
        OnPropertyChanged(nameof(HasConversation));
        OnPropertyChanged(nameof(HasAgentContent));
        OnPropertyChanged(nameof(HasNoConversation));
        OnPropertyChanged(nameof(CanStartConversation));
        OnPropertyChanged(nameof(HasFailedTurn));
        OnPropertyChanged(nameof(PromptPlaceholder));
        OnPropertyChanged(nameof(ShowPrimaryAction));
        OnPropertyChanged(nameof(ShowFooterStatus));
        OnPropertyChanged(nameof(FailureHeading));
        OnPropertyChanged(nameof(CanClear));
        OnPropertyChanged(nameof(HasProvisionalAssistantText));
    }

    private static void Replace<T>(
        ObservableCollection<T> destination,
        IEnumerable<T> source)
    {
        var replacement = source as IReadOnlyList<T> ?? [.. source];
        var sharedPrefixLength = 0;
        var maximumSharedPrefixLength = Math.Min(
            destination.Count,
            replacement.Count);
        while (sharedPrefixLength < maximumSharedPrefixLength
            && EqualityComparer<T>.Default.Equals(
                destination[sharedPrefixLength],
                replacement[sharedPrefixLength]))
        {
            sharedPrefixLength++;
        }

        for (var index = destination.Count - 1;
             index >= sharedPrefixLength;
             index--)
        {
            destination.RemoveAt(index);
        }

        for (var index = sharedPrefixLength;
             index < replacement.Count;
             index++)
        {
            destination.Add(replacement[index]);
        }
    }
}

public sealed class AgentQueuedFollowUpViewModel : ObservableObject
{
    private readonly Func<AgentQueuedFollowUpViewModel, string, Task<bool>> _update;
    private string _message;
    private string _editDraft;
    private AgentReasoningEffort _reasoningEffort;
    private GovernedAgentFollowUpDelivery _delivery;
    private bool _isEditing;

    public AgentQueuedFollowUpViewModel(
        GovernedAgentQueuedFollowUp item,
        Func<AgentQueuedFollowUpViewModel, string, Task<bool>> update,
        Func<AgentQueuedFollowUpViewModel, Task> remove,
        Func<AgentQueuedFollowUpViewModel, Task> steer)
    {
        ArgumentNullException.ThrowIfNull(item);
        Id = item.Id;
        _message = item.Message;
        _editDraft = item.Message;
        _reasoningEffort = item.ReasoningEffort;
        _delivery = item.Delivery;
        _update = update ?? throw new ArgumentNullException(nameof(update));
        DeleteCommand = new AsyncActionCommand(
            () => remove(this),
            () => true);
        SteerCommand = new AsyncActionCommand(
            () => steer(this),
            () => !IsSteering);
        BeginEditCommand = new AsyncActionCommand(
            BeginEditAsync,
            () => !IsEditing);
        SaveEditCommand = new AsyncActionCommand(
            SaveEditAsync,
            () => IsEditing && !string.IsNullOrWhiteSpace(EditDraft));
        CancelEditCommand = new AsyncActionCommand(
            CancelEditAsync,
            () => IsEditing);
    }

    public AgentQueuedFollowUpId Id { get; }

    public string Message
    {
        get => _message;
        private set => SetProperty(ref _message, value);
    }

    public string EditDraft
    {
        get => _editDraft;
        set
        {
            if (SetProperty(ref _editDraft, value ?? string.Empty))
            {
                SaveEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public AgentReasoningEffort ReasoningEffort
    {
        get => _reasoningEffort;
        private set => SetProperty(ref _reasoningEffort, value);
    }

    public GovernedAgentFollowUpDelivery Delivery
    {
        get => _delivery;
        private set
        {
            if (SetProperty(ref _delivery, value))
            {
                OnPropertyChanged(nameof(IsSteering));
                OnPropertyChanged(nameof(SteerLabel));
                SteerCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsSteering => Delivery == GovernedAgentFollowUpDelivery.Steering;

    public string SteerLabel => IsSteering ? AgentText.QueuedNextLabel : AgentText.QueuedSteerLabel;

    public bool IsEditing
    {
        get => _isEditing;
        private set
        {
            if (SetProperty(ref _isEditing, value))
            {
                OnPropertyChanged(nameof(IsReadOnly));
                BeginEditCommand.RaiseCanExecuteChanged();
                SaveEditCommand.RaiseCanExecuteChanged();
                CancelEditCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public bool IsReadOnly => !IsEditing;

    public AsyncActionCommand DeleteCommand { get; }

    public AsyncActionCommand SteerCommand { get; }

    public AsyncActionCommand BeginEditCommand { get; }

    public AsyncActionCommand SaveEditCommand { get; }

    public AsyncActionCommand CancelEditCommand { get; }

    public void Apply(GovernedAgentQueuedFollowUp item)
    {
        if (item.Id != Id)
        {
            throw new ArgumentException(
                "A queued-message presentation can't change identity.",
                nameof(item));
        }

        Message = item.Message;
        ReasoningEffort = item.ReasoningEffort;
        Delivery = item.Delivery;
        if (!IsEditing)
        {
            EditDraft = item.Message;
        }
    }

    private Task BeginEditAsync()
    {
        EditDraft = Message;
        IsEditing = true;
        return Task.CompletedTask;
    }

    private async Task SaveEditAsync()
    {
        var message = EditDraft.Trim();
        if (message.Length == 0)
        {
            return;
        }

        if (await _update(this, message))
        {
            IsEditing = false;
        }
    }

    private Task CancelEditAsync()
    {
        EditDraft = Message;
        IsEditing = false;
        return Task.CompletedTask;
    }
}
