using Asura.Core.Vocabulary;

namespace Asura.Core;

public static class ScreenValidator
{
    public static DefinitionValidationResult Validate(
        ScreenDefinition definition,
        LayoutDefinition layout)
    {
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(layout);
        List<DefinitionValidationIssue> issues = [];

        ValidateHeader(definition, issues);
        var layoutValidation = LayoutValidator.Validate(layout);
        issues.AddRange(layoutValidation.Issues);

        if (definition.LayoutId != layout.Id)
        {
            issues.Add(new(
                DefinitionValidationCode.LayoutMismatch,
                WorkspacesText.ScreenValidationLayoutMismatch,
                definition.LayoutId.Value));
        }

        AddDuplicateIssues(
            definition.Panels.Select(panel => panel.Id.Value),
            WorkspacesText.ScreenValidationPanelIdsUnique,
            issues);
        AddDuplicateIssues(
            definition.Panels.Select(panel => panel.SlotId.Value),
            WorkspacesText.ScreenValidationSlotMappedOnce,
            issues);

        var knownSlots = layout.Slots
            .Select(slot => slot.Id)
            .ToHashSet();
        var mappedSlots = new HashSet<LayoutSlotId>();
        foreach (var panel in definition.Panels)
        {
            ValidatePanel(panel, issues);
            if (!knownSlots.Contains(panel.SlotId))
            {
                issues.Add(new(
                    DefinitionValidationCode.UnknownSlot,
                    WorkspacesText.ScreenValidationSlotNotInLayout,
                    panel.SlotId.Value));
                continue;
            }

            mappedSlots.Add(panel.SlotId);
        }

        foreach (var missingSlot in knownSlots.Except(mappedSlots))
        {
            issues.Add(new(
                DefinitionValidationCode.MissingSlot,
                WorkspacesText.ScreenValidationSlotUnmapped,
                missingSlot.Value));
        }

        return new(issues);
    }

    internal static void ValidatePanel(
        ScreenPanelDefinition panel,
        ICollection<DefinitionValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(panel.Id.Value)
            || string.IsNullOrWhiteSpace(panel.SlotId.Value))
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationPanelIdentity,
                panel.Id.Value));
        }

        if (!Enum.IsDefined(panel.Kind))
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationPanelKindUnknown,
                panel.Id.Value));
        }

        if (panel.ConnectionId is { } connectionId
            && string.IsNullOrWhiteSpace(connectionId.Value))
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationConnectionEmpty,
                panel.Id.Value));
        }

        if (panel.FileProviderProfileId is { } fileProviderProfileId
            && string.IsNullOrWhiteSpace(fileProviderProfileId.Value))
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationFileProviderEmpty,
                panel.Id.Value));
        }

        if (panel.FileProviderProfileId is not null
            && panel.Kind != ScreenPanelKind.FileViewer)
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationFileProviderKind,
                panel.Id.Value));
        }

        if (panel.Kind == ScreenPanelKind.Kubernetes
            ? panel.KubernetesTarget is not { IsValid: true } || panel.ConnectionId is not null
            : panel.KubernetesTarget is not null)
        {
            issues.Add(new(DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationKubernetesTarget,
                panel.Id.Value));
        }

        if (panel.Startup is null)
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationStartupRequired,
                panel.Id.Value));
            return;
        }

        if (panel.Startup.Commands.Any(string.IsNullOrWhiteSpace))
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationStartupCommandsEmpty,
                panel.Id.Value));
        }

        var supportsCommands = panel.Kind == ScreenPanelKind.Terminal;
        if (!supportsCommands && panel.Startup.Commands.Count > 0)
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationStartupCommandsKind,
                panel.Id.Value));
        }

        if (!supportsCommands
            && panel.Startup.DeliveryFailurePolicy
                != StartupCommandDeliveryFailurePolicy.RetryWhileLive)
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationDeliveryPolicyKind,
                panel.Id.Value));
        }

        // A database viewer's location is its saved target: "driverId:connection
        // string". A Git panel's location is the repository path to open.
        var supportsLocation = panel.Kind is ScreenPanelKind.Terminal
            or ScreenPanelKind.Browser
            or ScreenPanelKind.FileViewer
            or ScreenPanelKind.DatabaseViewer
            or ScreenPanelKind.Git;
        if (!supportsLocation && panel.Startup.Location is not null)
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidPanel,
                WorkspacesText.ScreenValidationStartupLocationKind,
                panel.Id.Value));
        }
    }

    private static void ValidateHeader(
        ScreenDefinition definition,
        ICollection<DefinitionValidationIssue> issues)
    {
        if (string.IsNullOrWhiteSpace(definition.Id.Value))
        {
            issues.Add(new(DefinitionValidationCode.Required, WorkspacesText.ScreenValidationIdRequired));
        }

        if (definition.SchemaVersion < 1)
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidSchemaVersion,
                WorkspacesText.ScreenValidationSchemaVersion,
                definition.Id.Value));
        }

        if (string.IsNullOrWhiteSpace(definition.Name))
        {
            issues.Add(new(
                DefinitionValidationCode.Required,
                WorkspacesText.ScreenValidationNameRequired,
                definition.Id.Value));
        }

        if (string.IsNullOrWhiteSpace(definition.LayoutId.Value))
        {
            issues.Add(new(
                DefinitionValidationCode.MissingDependency,
                WorkspacesText.ScreenValidationLayoutRequired,
                definition.Id.Value));
        }

        if (definition.Tags.Any(string.IsNullOrWhiteSpace)
            || definition.Tags.Distinct(StringComparer.OrdinalIgnoreCase).Count() != definition.Tags.Count)
        {
            issues.Add(new(
                DefinitionValidationCode.Required,
                WorkspacesText.ScreenValidationTagsUnique,
                definition.Id.Value));
        }

        if (definition.AgentPolicyOverride is { } policy
            && !policy.IsValidForDurableStorage())
        {
            issues.Add(new(
                DefinitionValidationCode.InvalidAgentPolicy,
                WorkspacesText.ScreenValidationAgentPolicy,
                definition.Id.Value));
        }
    }

    private static void AddDuplicateIssues(
        IEnumerable<string> values,
        string message,
        ICollection<DefinitionValidationIssue> issues)
    {
        foreach (var duplicate in values
                     .GroupBy(value => value, StringComparer.Ordinal)
                     .Where(group => string.IsNullOrWhiteSpace(group.Key) || group.Count() > 1))
        {
            issues.Add(new(DefinitionValidationCode.DuplicateId, message, duplicate.Key));
        }
    }
}
