using System.Globalization;
using Asura.Application;
using Asura.Core.Vocabulary;

namespace Asura.App.ViewModels;

public enum DiagnosticsExportStatus
{
    Idle,
    ChoosingDestination,
    Collecting,
    Exporting,
    Success,
    Cancelled,
    Error,
}

public sealed record DiagnosticsRedactionOption(
    DiagnosticsRedactionLevel Level,
    string Name,
    string Description);

/// <summary>
/// Runs the user-owned diagnostics export workflow without knowing about native dialogs, host file
/// managers, or concrete artifact collectors. Every external boundary is injected and failures are
/// mapped to sanitized presentation state.
/// </summary>
public sealed class DiagnosticsExportViewModel : ObservableObject
{
    private readonly IDiagnosticsBundleExporter _exporter;
    private readonly IDiagnosticsBundleRequestSource _requestSource;
    private readonly IDiagnosticsBundleDestinationPicker _destinationPicker;
    private readonly IDiagnosticsArtifactPresenter _artifactPresenter;
    private readonly TimeProvider _timeProvider;
    private readonly object _exportSync = new();
    private DiagnosticsRedactionOption _selectedRedactionOption;
    private CancellationTokenSource? _activeExport;
    private DiagnosticsExportStatus _status;
    private string _statusMessage = string.Empty;
    private DiagnosticsBundleReceipt? _receipt;
    private DiagnosticsGeneratedArtifact? _lastArtifact;
    private bool _isExporting;
    private bool _isArtifactActionInProgress;

    public DiagnosticsExportViewModel(
        IDiagnosticsBundleExporter exporter,
        IDiagnosticsBundleRequestSource requestSource,
        IDiagnosticsBundleDestinationPicker destinationPicker,
        IDiagnosticsArtifactPresenter artifactPresenter,
        TimeProvider? timeProvider = null)
    {
        _exporter = exporter ?? throw new ArgumentNullException(nameof(exporter));
        _requestSource = requestSource ?? throw new ArgumentNullException(nameof(requestSource));
        _destinationPicker = destinationPicker
            ?? throw new ArgumentNullException(nameof(destinationPicker));
        _artifactPresenter = artifactPresenter
            ?? throw new ArgumentNullException(nameof(artifactPresenter));
        _timeProvider = timeProvider ?? TimeProvider.System;

        var supported = requestSource.SupportedRedactionLevels
            ?? throw new ArgumentException(
                "The diagnostics source didn't declare supported redaction levels.",
                nameof(requestSource));
        var supportedSet = supported
            .Where(Enum.IsDefined)
            .ToHashSet();
        if (!supportedSet.Contains(DiagnosticsRedactionLevel.Safe))
        {
            throw new ArgumentException(
                "Diagnostics export must support the safe redaction level.",
                nameof(requestSource));
        }

        var options = new List<DiagnosticsRedactionOption>
        {
            new(
                DiagnosticsRedactionLevel.Safe,
                SettingsText.DiagnosticsSafeSummaryOption,
                SettingsText.DiagnosticsSafeSummaryDescription),
        };
        if (supportedSet.Contains(DiagnosticsRedactionLevel.Full))
        {
            options.Add(new DiagnosticsRedactionOption(
                DiagnosticsRedactionLevel.Full,
                SettingsText.DiagnosticsFullOption,
                SettingsText.DiagnosticsFullDescription));
        }

        RedactionOptions = options.AsReadOnly();
        _selectedRedactionOption = RedactionOptions[0];
    }

    public IReadOnlyList<DiagnosticsRedactionOption> RedactionOptions { get; }

    public DiagnosticsRedactionOption SelectedRedactionOption
    {
        get => _selectedRedactionOption;
        set
        {
            ArgumentNullException.ThrowIfNull(value);
            if (!RedactionOptions.Contains(value))
            {
                throw new ArgumentException(
                    "The selected diagnostics redaction level isn't supported.",
                    nameof(value));
            }

            if (SetProperty(ref _selectedRedactionOption, value))
            {
                OnPropertyChanged(nameof(SelectedRedactionDescription));
            }
        }
    }

    public string SelectedRedactionDescription => SelectedRedactionOption.Description;

    public bool CanChooseRedactionLevel => RedactionOptions.Count > 1 && !IsExporting;

    public string RedactionAvailabilityMessage => RedactionOptions.Count > 1
        ? SettingsText.DiagnosticsChooseDetailMessage
        : SettingsText.DiagnosticsSafeOnlyMessage;

    public DiagnosticsExportStatus Status => _status;

    public string StatusLabel => Status switch
    {
        DiagnosticsExportStatus.ChoosingDestination => SettingsText.DiagnosticsStatusChoosing,
        DiagnosticsExportStatus.Collecting => SettingsText.DiagnosticsStatusCollecting,
        DiagnosticsExportStatus.Exporting => SettingsText.DiagnosticsStatusExporting,
        DiagnosticsExportStatus.Success => SettingsText.DiagnosticsStatusCreated,
        DiagnosticsExportStatus.Cancelled => SettingsText.DiagnosticsStatusCanceled,
        DiagnosticsExportStatus.Error => SettingsText.DiagnosticsStatusError,
        _ => string.Empty,
    };

    public string StatusMessage => _statusMessage;

    public string StatusAutomationName => string.IsNullOrEmpty(StatusMessage)
        ? SettingsText.DiagnosticsStatusAccessibleName
        : SettingsText.DiagnosticsStatusWithMessageAccessibleName(StatusMessage);

    public bool HasStatus => Status != DiagnosticsExportStatus.Idle;

    public bool IsExporting => _isExporting;

    public bool IsError => Status == DiagnosticsExportStatus.Error;

    public bool IsSuccess => Status == DiagnosticsExportStatus.Success;

    public bool IsWarning => Status is DiagnosticsExportStatus.Error
        or DiagnosticsExportStatus.Cancelled;

    public bool CanExport => !IsExporting && !_isArtifactActionInProgress;

    public bool CanCancel
    {
        get
        {
            lock (_exportSync)
            {
                return _activeExport is not null;
            }
        }
    }

    public DiagnosticsBundleReceipt? Receipt => _receipt;

    public DiagnosticsGeneratedArtifact? LastArtifact => _lastArtifact;

    public bool HasArtifact => LastArtifact is not null;

    public string ArtifactDisplayName => LastArtifact?.DisplayName ?? string.Empty;

    public string ReceiptSummary => Receipt is null
        ? string.Empty
        : SettingsText.DiagnosticsReceiptSummary(
            SettingsText.ArtifactCount(Receipt.ArtifactCount),
            ByteSize.Format(Receipt.ArchiveBytes));

    public string DigestSummary => Receipt is null ? string.Empty : $"SHA-256 {Receipt.Sha256}";

    public bool CanOpenArtifact => CanPresent(DiagnosticsArtifactPresentationCapabilities.Open);

    public bool CanRevealArtifact => CanPresent(DiagnosticsArtifactPresentationCapabilities.Reveal);

    public async Task ExportAsync(CancellationToken cancellationToken = default)
    {
        using var operation = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        lock (_exportSync)
        {
            if (_isExporting)
            {
                return;
            }

            _isExporting = true;
        }

        PublishAvailability();
        try
        {
            SetStatus(
                DiagnosticsExportStatus.ChoosingDestination,
                SettingsText.DiagnosticsCompleteSaveDialog);
            operation.Token.ThrowIfCancellationRequested();
            var destination = await _destinationPicker.PickAsync(CreateSuggestedFileName());
            if (destination is null)
            {
                SetStatus(DiagnosticsExportStatus.Cancelled, SettingsText.DiagnosticsExportCanceled);
                return;
            }

            await using (destination.ConfigureAwait(false))
            {
                operation.Token.ThrowIfCancellationRequested();
                lock (_exportSync)
                {
                    _activeExport = operation;
                }

                SetStatus(
                    DiagnosticsExportStatus.Collecting,
                    SettingsText.DiagnosticsCollecting);
                var request = await _requestSource.CreateRequestAsync(
                    SelectedRedactionOption.Level,
                    operation.Token);

                SetStatus(
                    DiagnosticsExportStatus.Exporting,
                    SettingsText.DiagnosticsWritingBundle);
                var result = await _exporter.ExportAsync(
                    request,
                    destination.Content,
                    operation.Token);
                if (!result.IsSuccess)
                {
                    ApplyExportFailure(result.Error!);
                    return;
                }

                await destination.CompleteAsync(operation.Token);
                SetReceipt(result.Value!, destination.Artifact);
                SetStatus(
                    DiagnosticsExportStatus.Success,
                    SettingsText.DiagnosticsBundleCreated(destination.Artifact.DisplayName));
            }
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            SetStatus(DiagnosticsExportStatus.Cancelled, SettingsText.DiagnosticsExportCanceled);
        }
        catch (Exception)
        {
            SetStatus(
                DiagnosticsExportStatus.Error,
                SettingsText.DiagnosticsCreateFailedNothingShared);
        }
        finally
        {
            lock (_exportSync)
            {
                _activeExport = null;
                _isExporting = false;
            }

            PublishAvailability();
        }
    }

    public bool TryCancelExport()
    {
        lock (_exportSync)
        {
            if (_activeExport is null)
            {
                return false;
            }

            _activeExport.Cancel();
            return true;
        }
    }

    public Task OpenArtifactAsync(CancellationToken cancellationToken = default) =>
        PresentArtifactAsync(DiagnosticsArtifactPresentationAction.Open, cancellationToken);

    public Task RevealArtifactAsync(CancellationToken cancellationToken = default) =>
        PresentArtifactAsync(DiagnosticsArtifactPresentationAction.Reveal, cancellationToken);

    private async Task PresentArtifactAsync(
        DiagnosticsArtifactPresentationAction action,
        CancellationToken cancellationToken)
    {
        var requiredCapability = action == DiagnosticsArtifactPresentationAction.Open
            ? DiagnosticsArtifactPresentationCapabilities.Open
            : DiagnosticsArtifactPresentationCapabilities.Reveal;
        if (!CanPresent(requiredCapability) || LastArtifact is not { } artifact)
        {
            return;
        }

        _isArtifactActionInProgress = true;
        PublishAvailability();
        try
        {
            var result = await _artifactPresenter.PresentAsync(
                artifact,
                action,
                cancellationToken);
            SetStatus(result switch
            {
                DiagnosticsArtifactPresentationResult.Presented =>
                    DiagnosticsExportStatus.Success,
                DiagnosticsArtifactPresentationResult.Unsupported or
                    DiagnosticsArtifactPresentationResult.Failed =>
                    DiagnosticsExportStatus.Error,
                _ => DiagnosticsExportStatus.Error,
            }, result switch
            {
                DiagnosticsArtifactPresentationResult.Presented when
                    action == DiagnosticsArtifactPresentationAction.Open =>
                    SettingsText.DiagnosticsOpenedBundle,
                DiagnosticsArtifactPresentationResult.Presented =>
                    SettingsText.DiagnosticsRevealedBundle,
                DiagnosticsArtifactPresentationResult.Unsupported =>
                    SettingsText.DiagnosticsActionUnavailable,
                _ => SettingsText.DiagnosticsShowFailed,
            });
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            SetStatus(DiagnosticsExportStatus.Cancelled, SettingsText.DiagnosticsBundleActionCanceled);
        }
        catch (Exception)
        {
            SetStatus(DiagnosticsExportStatus.Error, SettingsText.DiagnosticsShowFailed);
        }
        finally
        {
            _isArtifactActionInProgress = false;
            PublishAvailability();
        }
    }

    private void ApplyExportFailure(DiagnosticsBundleError error)
    {
        if (error.Code == DiagnosticsBundleErrorCode.Cancelled)
        {
            SetStatus(DiagnosticsExportStatus.Cancelled, SettingsText.DiagnosticsExportCanceled);
            return;
        }

        var message = error.Code switch
        {
            DiagnosticsBundleErrorCode.UnsafeContent =>
                SettingsText.DiagnosticsUnsafeContent,
            DiagnosticsBundleErrorCode.DestinationUnavailable =>
                SettingsText.DiagnosticsDestinationUnavailable,
            DiagnosticsBundleErrorCode.ArtifactTooLarge or
                DiagnosticsBundleErrorCode.BundleTooLarge or
                DiagnosticsBundleErrorCode.TooManyArtifacts =>
                SettingsText.DiagnosticsTooLarge,
            DiagnosticsBundleErrorCode.InvalidRequest or
                DiagnosticsBundleErrorCode.InvalidPath or
                DiagnosticsBundleErrorCode.DuplicatePath =>
                SettingsText.DiagnosticsInvalidRequest,
            _ => SettingsText.DiagnosticsCreateFailed,
        };
        SetStatus(DiagnosticsExportStatus.Error, message);
    }

    private bool CanPresent(DiagnosticsArtifactPresentationCapabilities capability) =>
        LastArtifact is not null
        && !IsExporting
        && !_isArtifactActionInProgress
        && (_artifactPresenter.Capabilities & capability) == capability;

    private void SetReceipt(
        DiagnosticsBundleReceipt receipt,
        DiagnosticsGeneratedArtifact artifact)
    {
        _receipt = receipt;
        _lastArtifact = artifact;
        OnPropertyChanged(nameof(Receipt));
        OnPropertyChanged(nameof(LastArtifact));
        OnPropertyChanged(nameof(HasArtifact));
        OnPropertyChanged(nameof(ArtifactDisplayName));
        OnPropertyChanged(nameof(ReceiptSummary));
        OnPropertyChanged(nameof(DigestSummary));
        OnPropertyChanged(nameof(CanOpenArtifact));
        OnPropertyChanged(nameof(CanRevealArtifact));
    }

    private void SetStatus(DiagnosticsExportStatus status, string message)
    {
        _status = status;
        _statusMessage = message;
        OnPropertyChanged(nameof(Status));
        OnPropertyChanged(nameof(StatusLabel));
        OnPropertyChanged(nameof(StatusMessage));
        OnPropertyChanged(nameof(StatusAutomationName));
        OnPropertyChanged(nameof(HasStatus));
        OnPropertyChanged(nameof(IsExporting));
        OnPropertyChanged(nameof(IsError));
        OnPropertyChanged(nameof(IsSuccess));
        OnPropertyChanged(nameof(IsWarning));
        PublishAvailability();
    }

    private void PublishAvailability()
    {
        OnPropertyChanged(nameof(IsExporting));
        OnPropertyChanged(nameof(CanChooseRedactionLevel));
        OnPropertyChanged(nameof(CanExport));
        OnPropertyChanged(nameof(CanCancel));
        OnPropertyChanged(nameof(CanOpenArtifact));
        OnPropertyChanged(nameof(CanRevealArtifact));
    }

    private string CreateSuggestedFileName() =>
        string.Create(CultureInfo.InvariantCulture, $"asura-diagnostics-{_timeProvider.GetUtcNow():yyyyMMdd-HHmmss}.zip");
}
