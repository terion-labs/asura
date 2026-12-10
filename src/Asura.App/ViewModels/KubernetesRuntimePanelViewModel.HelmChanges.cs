using System.Globalization;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public sealed partial class KubernetesRuntimePanelViewModel
{
    private KubernetesHelmChangeReview? _helmReview;
    private KubernetesHelmChangeKind _helmChangeKind;
    private string _chartReference = string.Empty;
    private string _chartVersion = string.Empty;
    private string _valuesYaml = string.Empty;
    private string _rollbackRevision = string.Empty;
    private bool _allowHooks;
    private bool _reuseValues = true;
    private string _helmChangeStatus = "Review the exact release change before confirming.";
    private int _helmEditGeneration;
    /// <summary>The Change pop-up's items, named in words rather than enum values.</summary>
    public IReadOnlyList<KubernetesHelmChangeKindOption> HelmChangeKindOptions { get; } =
        [.. new[] { KubernetesHelmChangeKind.Upgrade, KubernetesHelmChangeKind.Rollback, KubernetesHelmChangeKind.Uninstall }
            .Select(kind => new KubernetesHelmChangeKindOption(kind, KubernetesHelmChangeText.Kind(kind)))];
    public KubernetesHelmChangeKindOption SelectedHelmChangeKindOption
    {
        get => HelmChangeKindOptions.First(option => option.Value == HelmChangeKind);
        set { ArgumentNullException.ThrowIfNull(value); HelmChangeKind = value.Value; }
    }
    public bool HasHelmChanges => _session?.Features.HasFlag(KubernetesSessionFeatures.HelmChanges) == true && SelectedRelease is not null;
    public KubernetesHelmChangeKind HelmChangeKind { get => _helmChangeKind; set { if (SetProperty(ref _helmChangeKind, value)) { ClearHelmReview(); OnPropertyChanged(nameof(SelectedHelmChangeKindOption)); OnPropertyChanged(nameof(IsHelmUpgrade)); OnPropertyChanged(nameof(IsHelmRollback)); } } }
    public bool IsHelmUpgrade => HelmChangeKind == KubernetesHelmChangeKind.Upgrade;
    public bool IsHelmRollback => HelmChangeKind == KubernetesHelmChangeKind.Rollback;
    public string ChartReference { get => _chartReference; set { if (SetProperty(ref _chartReference, value)) { ClearHelmReview(); } } }
    public string ChartVersion { get => _chartVersion; set { if (SetProperty(ref _chartVersion, value)) { ClearHelmReview(); } } }
    public string ValuesYaml { get => _valuesYaml; set { if (SetProperty(ref _valuesYaml, value)) { ClearHelmReview(); } } }
    public string RollbackRevision { get => _rollbackRevision; set { if (SetProperty(ref _rollbackRevision, value)) { ClearHelmReview(); } } }
    public bool AllowHooks { get => _allowHooks; set { if (SetProperty(ref _allowHooks, value)) { ClearHelmReview(); } } }
    public bool ReuseValues { get => _reuseValues; set { if (SetProperty(ref _reuseValues, value)) { ClearHelmReview(); } } }
    public string HelmChangeStatus { get => _helmChangeStatus; private set => SetProperty(ref _helmChangeStatus, value); }
    public bool CanConfirmHelm => !IsBusy && _helmReview is { } review && review.ExpiresAt > DateTimeOffset.UtcNow && SelectedRelease is { } release
        && string.Equals(review.Release, release.Name, StringComparison.Ordinal) && string.Equals(review.Namespace, release.Namespace, StringComparison.Ordinal) && review.ExpectedRevision == release.Revision;
    public async Task ReviewHelmChangeAsync()
    {
        if (!HasHelmChanges || _session is null || SelectedRelease is not { } release || IsBusy) { return; }
        int? revision = null;
        if (IsHelmRollback)
        {
            if (!int.TryParse(RollbackRevision, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < 1)
            { Issue = "Enter a positive rollback revision from this release history."; return; }
            revision = number;
        }
        ClearHelmReview();
        var generation = _helmEditGeneration;
        var request = new KubernetesHelmChangeRequest(HelmChangeKind, release.Namespace, release.Name, release.Revision,
            IsHelmUpgrade ? ChartReference.Trim() : null, IsHelmUpgrade ? ChartVersion.Trim() : null,
            IsHelmUpgrade && !string.IsNullOrWhiteSpace(ValuesYaml) ? ValuesYaml : null, revision, AllowHooks, ReuseValues);
        IsBusy = true;
        Issue = null;
        try
        {
            var review = await _session.ReviewHelmChangeAsync(request, _lifetime.Token);
            if (_disposed || generation != _helmEditGeneration || SelectedRelease != release) { return; }
            _helmReview = review;
            HelmChangeStatus = KubernetesHelmChangeText.Review(review, ContextName);
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (KubernetesRequestException exception) { PresentError(exception, KubernetesActivity.HelmChange); }
        finally { if (!_disposed) { IsBusy = false; } }
    }
    public async Task ConfirmHelmChangeAsync()
    {
        if (!CanConfirmHelm || _session is null || _helmReview is not { } review) { return; }
        ClearHelmReview();
        IsBusy = true;
        try
        {
            var result = await _session.ExecuteHelmChangeAsync(review.ReviewToken, _lifetime.Token);
            HelmChangeStatus = KubernetesHelmChangeText.Outcome(result.Outcome);
            if (result.Outcome == KubernetesMutationOutcome.Applied) { ValuesYaml = string.Empty; }
        }
        catch (OperationCanceledException) when (_lifetime.IsCancellationRequested) { }
        catch (KubernetesRequestException exception) { PresentError(exception, KubernetesActivity.HelmChange); }
        finally { if (!_disposed) { IsBusy = false; } }
    }
    private void ClearHelmReview()
    {
        _helmReview = null; _helmEditGeneration++;
        OnPropertyChanged(nameof(CanConfirmHelm)); OnPropertyChanged(nameof(HasHelmChanges));
    }
}

public sealed record KubernetesHelmChangeKindOption(KubernetesHelmChangeKind Value, string Label);

/// <summary>A Helm change review and its result in words, not enum or Boolean values.</summary>
internal static class KubernetesHelmChangeText
{
    /// <summary>The change as a pop-up item and review heading, in title case: "Roll Back", not "Rollback".</summary>
    public static string Kind(KubernetesHelmChangeKind kind) => kind switch
    {
        KubernetesHelmChangeKind.Upgrade => "Upgrade",
        KubernetesHelmChangeKind.Rollback => "Roll Back",
        KubernetesHelmChangeKind.Uninstall => "Uninstall",
        _ => "Helm change",
    };

    public static string Review(KubernetesHelmChangeReview review, string contextName)
    {
        ArgumentNullException.ThrowIfNull(review);
        var rollback = review.RollbackRevision is { } target
            ? $" · Roll back to revision {target.ToString(CultureInfo.InvariantCulture)}"
            : string.Empty;
        var hooks = review.AllowHooks ? "Hooks run" : "Hooks skipped";
        var values = review.ReuseValues ? "Current values kept" : "Current values replaced";
        return $"{Kind(review.Kind)}: {contextName} · {review.Namespace}/{review.Release} · revision {review.ExpectedRevision.ToString(CultureInfo.InvariantCulture)}.\n"
            + $"Chart: {review.PinnedChartReference ?? "unchanged"} · version {review.ChartVersion ?? "unchanged"}{rollback}\n"
            + $"Values SHA256: {review.ValuesSha256 ?? "none"}\n"
            + $"{hooks} · {values} · Expires {DateText.FormatTime(review.ExpiresAt)}. Helm checks the revision before dispatch; concurrent release changes can still race.";
    }

    public static string Outcome(KubernetesMutationOutcome outcome) => outcome switch
    {
        KubernetesMutationOutcome.Applied => "The Helm change was applied. Reload releases to inspect the result.",
        KubernetesMutationOutcome.NotDispatched => "The Helm change wasn’t sent to the cluster. Review it again to retry.",
        KubernetesMutationOutcome.OutcomeUnknown => "Helm outcome unknown. Reload release history before any retry.",
        _ => "The Helm change was checked but not applied. Review it again to apply it.",
    };
}
