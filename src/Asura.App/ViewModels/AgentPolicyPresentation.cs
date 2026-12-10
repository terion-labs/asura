using Asura.Application;
using Asura.Core;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

/// <summary>
/// The agent's policy vocabulary in the words of the person reading it. The
/// policy engine's enum names ("Cancelled", "HumanApproval",
/// "TargetOutsideRunScope") are identifiers; the agent panel shows these
/// instead and keeps the identifiers for Details.
/// </summary>
internal static class AgentPolicyPresentation
{
    public static string CapabilityName(AgentCapability capability) =>
        capability switch
        {
            AgentCapability.TerminalRead => AgentText.CapabilityTerminalRead,
            AgentCapability.RunCommands => AgentText.CapabilityRunCommands,
            AgentCapability.EditFiles => AgentText.CapabilityEditFiles,
            AgentCapability.ReadFiles => AgentText.CapabilityReadFiles,
            AgentCapability.Search => AgentText.CapabilitySearch,
            AgentCapability.GitData => AgentText.CapabilityGitData,
            AgentCapability.Git => "Git",
            AgentCapability.WebFetch => AgentText.CapabilityWebFetch,
            AgentCapability.Docker => "Docker",
            AgentCapability.DestructiveTerminalActions => AgentText.CapabilityDestructiveTerminalActions,
            AgentCapability.BrowserNavigation => AgentText.CapabilityBrowserNavigation,
            AgentCapability.BrowserData => AgentText.CapabilityBrowserData,
            AgentCapability.ProcessControl => AgentText.CapabilityProcessControl,
            AgentCapability.McpTools => AgentText.CapabilityMcpTools,
            AgentCapability.SecretUse => AgentText.CapabilitySecretUse,
            AgentCapability.BrowserInteraction => AgentText.CapabilityBrowserInteraction,
            AgentCapability.BrowserScripting => AgentText.CapabilityBrowserScripting,
            AgentCapability.BrowserDiagnostics => AgentText.CapabilityBrowserDiagnostics,
            AgentCapability.DatabaseRead => AgentText.CapabilityDatabaseRead,
            AgentCapability.DatabaseWrite => AgentText.CapabilityDatabaseWrite,
            AgentCapability.DockerData => AgentText.CapabilityDockerData,
            AgentCapability.KubernetesData => AgentText.CapabilityKubernetesData,
            AgentCapability.KubernetesExec => AgentText.CapabilityKubernetesExec,
            AgentCapability.KubernetesControl => AgentText.CapabilityKubernetesControl,
            AgentCapability.SystemData => AgentText.CapabilitySystemData,
            AgentCapability.ProcessData => AgentText.CapabilityProcessData,
            AgentCapability.ArtifactTransfer => AgentText.CapabilityArtifactTransfer,
            AgentCapability.WorkspaceLayout => AgentText.CapabilityWorkspaceLayout,
            AgentCapability.DesktopData => AgentText.CapabilityDesktopData,
            AgentCapability.DesktopInteraction => AgentText.CapabilityDesktopInteraction,
            AgentCapability.DesktopControl => AgentText.CapabilityDesktopControl,
            _ => throw new ArgumentOutOfRangeException(nameof(capability)),
        };

    public static string PermissionName(AgentPermission permission) =>
        permission switch
        {
            AgentPermission.Off => AgentText.PermissionOff,
            AgentPermission.Ask => AgentText.PermissionAsk,
            AgentPermission.Auto => AgentText.PermissionAuto,
            AgentPermission.Yolo => AgentText.PolicyModeFullAccess,
            _ => throw new ArgumentOutOfRangeException(nameof(permission)),
        };

    /// <summary>
    /// Whether a policy editor offers Auto for a capability. Auto authorizes
    /// no desktop app interaction or control (ADR 0061): the broker asks for
    /// every such action and the session host accepts only your approval or
    /// confirmed full access. Offering Auto there would promise what Ask
    /// already does, so the editor leaves it out.
    /// </summary>
    public static bool OffersAuto(AgentCapability capability) =>
        capability is not (AgentCapability.DesktopInteraction or AgentCapability.DesktopControl);

    /// <summary>One step of a recorded action, as its timeline reads.</summary>
    public static string OutcomeName(AuditOutcome outcome) =>
        outcome switch
        {
            AuditOutcome.Requested => AgentText.AuditOutcomeRequested,
            AuditOutcome.Approved => AgentText.AuditOutcomeApproved,
            AuditOutcome.Started => AgentText.AuditOutcomeStarted,
            AuditOutcome.Succeeded => AgentText.AuditOutcomeSucceeded,
            AuditOutcome.Denied => AgentText.AuditOutcomeDenied,
            AuditOutcome.Failed => AgentText.AuditOutcomeFailed,
            AuditOutcome.Cancelled => CommonText.Canceled,
            _ => throw new ArgumentOutOfRangeException(nameof(outcome)),
        };

    /// <summary>Who let a recorded action run.</summary>
    public static string AuthorizationSourceName(AgentAuthorizationSource source) =>
        source switch
        {
            AgentAuthorizationSource.AutoPolicy => AgentText.AuthorizedByAutoPolicy,
            AgentAuthorizationSource.YoloPolicy => AgentText.AuthorizedByYoloPolicy,
            AgentAuthorizationSource.HumanApproval => AgentText.AuthorizedByHumanApproval,
            _ => throw new ArgumentOutOfRangeException(nameof(source)),
        };

    /// <summary>
    /// Why a recorded action didn't run or didn't finish, as a fragment that
    /// follows "Not run ·" in its result line.
    /// </summary>
    public static string ErrorName(AgentAuthorizationErrorCode code) =>
        code switch
        {
            AgentAuthorizationErrorCode.InvalidRequest => AgentText.AuthorizationErrorInvalidRequest,
            AgentAuthorizationErrorCode.RunNotFound => AgentText.AuthorizationErrorRunNotFound,
            AgentAuthorizationErrorCode.RunAlreadyRegistered => AgentText.AuthorizationErrorRunAlreadyRegistered,
            AgentAuthorizationErrorCode.RunCancelled => AgentText.AuthorizationErrorRunCancelled,
            AgentAuthorizationErrorCode.RunSuspended => AgentText.AuthorizationErrorRunSuspended,
            AgentAuthorizationErrorCode.RunActorMismatch => AgentText.AuthorizationErrorRunActorMismatch,
            AgentAuthorizationErrorCode.TargetOutsideRunScope => AgentText.AuthorizationErrorTargetOutsideRunScope,
            AgentAuthorizationErrorCode.YoloConfirmationRequired => AgentText.AuthorizationErrorYoloConfirmationRequired,
            AgentAuthorizationErrorCode.CapacityExceeded => AgentText.AuthorizationErrorCapacityExceeded,
            AgentAuthorizationErrorCode.DuplicateAction => AgentText.AuthorizationErrorDuplicateAction,
            AgentAuthorizationErrorCode.UnknownTool => AgentText.AuthorizationErrorUnknownTool,
            AgentAuthorizationErrorCode.PolicyDenied => AgentText.AuthorizationErrorPolicyDenied,
            AgentAuthorizationErrorCode.ApprovalDenied => AgentText.AuthorizationErrorApprovalDenied,
            AgentAuthorizationErrorCode.ApprovalActorMismatch => AgentText.AuthorizationErrorApprovalActorMismatch,
            AgentAuthorizationErrorCode.ApprovalNotFound => AgentText.AuthorizationErrorApprovalNotFound,
            AgentAuthorizationErrorCode.ApprovalExpired => AgentText.AuthorizationErrorApprovalExpired,
            AgentAuthorizationErrorCode.AuthorizationNotFound => AgentText.AuthorizationErrorAuthorizationNotFound,
            AgentAuthorizationErrorCode.AuthorizationExpired => AgentText.AuthorizationErrorAuthorizationExpired,
            AgentAuthorizationErrorCode.AuthorizationMismatch => AgentText.AuthorizationErrorAuthorizationMismatch,
            AgentAuthorizationErrorCode.PolicyChanged => AgentText.AuthorizationErrorPolicyChanged,
            AgentAuthorizationErrorCode.AuditUnavailable => AgentText.AuthorizationErrorAuditUnavailable,
            AgentAuthorizationErrorCode.AlreadyCompleted => AgentText.AuthorizationErrorAlreadyCompleted,
            AgentAuthorizationErrorCode.Cancelled => AgentText.AuthorizationErrorCancelled,
            _ => throw new ArgumentOutOfRangeException(nameof(code)),
        };

    /// <summary>A change to a run's permissions, as its recorded title.</summary>
    public static string PolicyTransitionName(AgentRunPolicyTransition transition) =>
        transition switch
        {
            AgentRunPolicyTransition.YoloEnabled => AgentText.PolicyTransitionYoloEnabled,
            AgentRunPolicyTransition.YoloDisabled => AgentText.PolicyTransitionYoloDisabled,
            AgentRunPolicyTransition.YoloExpired => AgentText.PolicyTransitionYoloExpired,
            AgentRunPolicyTransition.Updated => AgentText.PolicyTransitionUpdated,
            _ => throw new ArgumentOutOfRangeException(nameof(transition)),
        };

    /// <summary>
    /// What an action can do, in the words of the person deciding on it. The
    /// policy engine's own risk names ("Mutation", "Observation") describe its
    /// classification, not the consequence someone is approving.
    /// </summary>
    public static string RiskName(AgentActionRisk risk) =>
        risk switch
        {
            AgentActionRisk.Observation => AgentText.RiskObservation,
            AgentActionRisk.Routine => AgentText.RiskRoutine,
            AgentActionRisk.Mutation => AgentText.RiskMutation,
            AgentActionRisk.Destructive => AgentText.RiskDestructive,
            AgentActionRisk.Privileged => AgentText.RiskPrivileged,
            _ => throw new ArgumentOutOfRangeException(nameof(risk)),
        };

    public static string CapabilityDescription(AgentCapability capability) =>
        capability switch
        {
            AgentCapability.TerminalRead => AgentText.CapabilityDescriptionTerminalRead,
            AgentCapability.RunCommands => AgentText.CapabilityDescriptionRunCommands,
            AgentCapability.EditFiles => AgentText.CapabilityDescriptionEditFiles,
            AgentCapability.ReadFiles => AgentText.CapabilityDescriptionReadFiles,
            AgentCapability.Search => AgentText.CapabilityDescriptionSearch,
            AgentCapability.GitData => AgentText.CapabilityDescriptionGitData,
            AgentCapability.Git => AgentText.CapabilityDescriptionGit,
            AgentCapability.WebFetch => AgentText.CapabilityDescriptionWebFetch,
            AgentCapability.Docker => AgentText.CapabilityDescriptionDocker,
            AgentCapability.DestructiveTerminalActions =>
                AgentText.CapabilityDescriptionDestructiveTerminalActions,
            AgentCapability.BrowserNavigation => AgentText.CapabilityDescriptionBrowserNavigation,
            AgentCapability.BrowserData => AgentText.CapabilityDescriptionBrowserData,
            AgentCapability.BrowserInteraction => AgentText.CapabilityDescriptionBrowserInteraction,
            AgentCapability.ProcessControl =>
                AgentText.CapabilityDescriptionProcessControl,
            AgentCapability.McpTools => AgentText.CapabilityDescriptionMcpTools,
            AgentCapability.SecretUse => AgentText.CapabilityDescriptionSecretUse,
            AgentCapability.BrowserScripting =>
                AgentText.CapabilityDescriptionBrowserScripting,
            AgentCapability.BrowserDiagnostics =>
                AgentText.CapabilityDescriptionBrowserDiagnostics,
            AgentCapability.DatabaseRead =>
                AgentText.CapabilityDescriptionDatabaseRead,
            AgentCapability.DatabaseWrite =>
                AgentText.CapabilityDescriptionDatabaseWrite,
            AgentCapability.KubernetesControl => AgentText.CapabilityDescriptionKubernetesControl,
            AgentCapability.KubernetesExec => AgentText.CapabilityDescriptionKubernetesExec,
            AgentCapability.KubernetesData => AgentText.CapabilityDescriptionKubernetesData,
            AgentCapability.DockerData =>
                AgentText.CapabilityDescriptionDockerData,
            AgentCapability.SystemData =>
                AgentText.CapabilityDescriptionSystemData,
            AgentCapability.ProcessData =>
                AgentText.CapabilityDescriptionProcessData,
            AgentCapability.ArtifactTransfer =>
                AgentText.CapabilityDescriptionArtifactTransfer,
            AgentCapability.WorkspaceLayout =>
                AgentText.CapabilityDescriptionWorkspaceLayout,
            AgentCapability.DesktopData =>
                AgentText.CapabilityDescriptionDesktopData,
            AgentCapability.DesktopInteraction =>
                AgentText.CapabilityDescriptionDesktopInteraction,
            AgentCapability.DesktopControl =>
                AgentText.CapabilityDescriptionDesktopControl,
            _ => throw new ArgumentOutOfRangeException(nameof(capability)),
        };
}
