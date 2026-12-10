using System.Collections.Immutable;
using Asura.Core.Vocabulary;

namespace Asura.Core;

public enum KeymapIssueSeverity
{
    Warning,
    Error,
}

public enum KeymapIssueKind
{
    UnknownCommand,
    TerminalSequence,
    UnsupportedTerminalKey,
    ExactBinding,
    PrefixCollision,
    OverlappingContexts,
    ShadowedBinding,
    SystemShortcut,
    MenuShortcut,
}

public sealed record KeymapValidationIssue(
    KeymapIssueSeverity Severity,
    KeymapIssueKind Kind,
    int BindingIndex,
    int? OtherBindingIndex,
    string Message);

public static class KeymapConflictValidator
{
    public static ImmutableArray<KeymapValidationIssue> Validate(
        KeymapProfile profile,
        CommandRegistry registry) =>
        Validate(profile, registry, HostPlatform.Current);

    /// <summary>
    /// Checks a profile against itself and, on macOS, against the shortcuts
    /// the system and the menu bar answer before any keymap sees the key.
    /// Those two never block saving: the binding is kept, but it is reported
    /// because it will not fire.
    /// </summary>
    public static ImmutableArray<KeymapValidationIssue> Validate(
        KeymapProfile profile,
        CommandRegistry registry,
        HostOperatingSystem host)
    {
        ArgumentNullException.ThrowIfNull(profile);
        ArgumentNullException.ThrowIfNull(registry);

        var issues = ImmutableArray.CreateBuilder<KeymapValidationIssue>();
        for (var index = 0; index < profile.Bindings.Count; index++)
        {
            var binding = profile.Bindings[index];
            if (!registry.Contains(binding.CommandId))
            {
                issues.Add(new KeymapValidationIssue(
                    KeymapIssueSeverity.Warning,
                    KeymapIssueKind.UnknownCommand,
                    index,
                    null,
                    SettingsText.KeymapIssueUnknownCommand(binding.CommandId.ToString())));
            }

            if (profile.Layer == KeymapLayer.Terminal && binding.Sequence.Count != 1)
            {
                issues.Add(new KeymapValidationIssue(
                    KeymapIssueSeverity.Error,
                    KeymapIssueKind.TerminalSequence,
                    index,
                    null,
                    SettingsText.KeymapIssueTerminalSequence(Format(binding.Sequence, host))));
            }
            else if (profile.Layer == KeymapLayer.Terminal
                && !TerminalKeyBindingRules.IsSupported(binding.Sequence[0]))
            {
                issues.Add(new KeymapValidationIssue(
                    KeymapIssueSeverity.Error,
                    KeymapIssueKind.UnsupportedTerminalKey,
                    index,
                    null,
                    SettingsText.KeymapIssueUnsupportedTerminalKey(Format(KeySequence.Of(new KeyStroke(binding.Sequence[0].Key)), host))));
            }

            if (host == HostOperatingSystem.MacOS)
            {
                AddReservedShortcutIssue(binding, index, host, issues);
            }
        }

        for (var leftIndex = 0; leftIndex < profile.Bindings.Count; leftIndex++)
        {
            for (var rightIndex = leftIndex + 1; rightIndex < profile.Bindings.Count; rightIndex++)
            {
                ValidatePair(profile.Bindings, leftIndex, rightIndex, host, issues);
            }
        }

        return issues.ToImmutable();
    }

    /// <summary>
    /// A sequence starts with its first stroke, so a reserved first stroke
    /// keeps the whole sequence from ever starting.
    /// </summary>
    private static void AddReservedShortcutIssue(
        CommandBinding binding,
        int index,
        HostOperatingSystem host,
        ImmutableArray<KeymapValidationIssue>.Builder issues)
    {
        var first = binding.Sequence[0];
        if (MacOsStandardShortcuts.TryFindSystem(first, out var system)
            && system.CommandId != binding.CommandId)
        {
            issues.Add(new KeymapValidationIssue(
                KeymapIssueSeverity.Warning,
                KeymapIssueKind.SystemShortcut,
                index,
                null,
                SettingsText.KeymapIssueSystemShortcut(Format(KeySequence.Of(first), host), system.Owner)));
            return;
        }

        if (MacOsStandardShortcuts.TryFindMenu(first, out var menu)
            && menu.CommandId != binding.CommandId)
        {
            issues.Add(new KeymapValidationIssue(
                KeymapIssueSeverity.Warning,
                KeymapIssueKind.MenuShortcut,
                index,
                null,
                SettingsText.KeymapIssueMenuShortcut(Format(KeySequence.Of(first), host), menu.Owner)));
        }
    }

    private static string Format(KeySequence sequence, HostOperatingSystem host) =>
        ShortcutText.Format(sequence, host);

    private static void ValidatePair(
        IReadOnlyList<CommandBinding> bindings,
        int leftIndex,
        int rightIndex,
        HostOperatingSystem host,
        ImmutableArray<KeymapValidationIssue>.Builder issues)
    {
        var left = bindings[leftIndex];
        var right = bindings[rightIndex];
        var relationship = GetContextRelationship(left.Contexts, right.Contexts);
        if (relationship == ContextRelationship.Disjoint)
        {
            return;
        }

        if (left.Sequence.Equals(right.Sequence))
        {
            AddExactSequenceIssue(left, right, leftIndex, rightIndex, relationship, host, issues);
            return;
        }

        if (left.Sequence.IsPrefixOf(right.Sequence) || right.Sequence.IsPrefixOf(left.Sequence))
        {
            issues.Add(new KeymapValidationIssue(
                KeymapIssueSeverity.Error,
                KeymapIssueKind.PrefixCollision,
                leftIndex,
                rightIndex,
                SettingsText.KeymapIssuePrefixCollision(Format(left.Sequence, host), Format(right.Sequence, host))));
        }
    }

    private static void AddExactSequenceIssue(
        CommandBinding left,
        CommandBinding right,
        int leftIndex,
        int rightIndex,
        ContextRelationship relationship,
        HostOperatingSystem host,
        ImmutableArray<KeymapValidationIssue>.Builder issues)
    {
        if (left.Contexts == right.Contexts)
        {
            issues.Add(new KeymapValidationIssue(
                KeymapIssueSeverity.Error,
                KeymapIssueKind.ExactBinding,
                leftIndex,
                rightIndex,
                SettingsText.KeymapIssueExactBinding(Format(left.Sequence, host), CommandContextText.Describe(left.Contexts))));
            return;
        }

        if (relationship == ContextRelationship.SamePriorityOverlap)
        {
            issues.Add(new KeymapValidationIssue(
                KeymapIssueSeverity.Error,
                KeymapIssueKind.OverlappingContexts,
                leftIndex,
                rightIndex,
                SettingsText.KeymapIssueOverlappingContexts(Format(left.Sequence, host))));
            return;
        }

        issues.Add(new KeymapValidationIssue(
            KeymapIssueSeverity.Warning,
            KeymapIssueKind.ShadowedBinding,
            leftIndex,
            rightIndex,
            SettingsText.KeymapIssueShadowedBinding(Format(left.Sequence, host))));
    }

    private static ContextRelationship GetContextRelationship(CommandContext left, CommandContext right)
    {
        var hasOverlap = false;
        foreach (var leftContext in CommandContextRules.Enumerate(left))
        {
            foreach (var rightContext in CommandContextRules.Enumerate(right))
            {
                if (!CommandContextRules.CanBeActiveTogether(leftContext, rightContext))
                {
                    continue;
                }

                hasOverlap = true;
                if (CommandContextRules.ResolutionPriority(leftContext)
                    == CommandContextRules.ResolutionPriority(rightContext))
                {
                    return ContextRelationship.SamePriorityOverlap;
                }
            }
        }

        return hasOverlap ? ContextRelationship.PriorityOverlap : ContextRelationship.Disjoint;
    }

    private enum ContextRelationship
    {
        Disjoint,
        PriorityOverlap,
        SamePriorityOverlap,
    }
}
