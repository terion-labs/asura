using Asura.Application;

namespace Asura.Browser;

public sealed partial class BrowserSurface
{
    // A page can retain a value in script state, an inactive history entry, or a
    // form restored by Chromium. Keep this surface private to the person after
    // dispatch, including when acknowledgement is lost. Closing it retires it.
    private bool _containsCredentialInput;

    public async Task<IBrowserCredentialField?> PrepareCredentialAsync(
        Uri storedUri,
        CredentialFieldKind kind,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(storedUri);
        if (!_dispatcher.CheckAccess() || cancellationToken.IsCancellationRequested
            || !storedUri.IsAbsoluteUri || !storedUri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.Ordinal)
            || !BrowserAddress.TryParse(storedUri.OriginalString, out var storedAddress)
            || !BrowserNavigationOrigin.FromAddress(storedAddress).Allows(State.Address)
            || kind is not (CredentialFieldKind.Password or CredentialFieldKind.OneTimeCode)
            || Volatile.Read(ref _physicalInputGate) is not { } gate)
        {
            return null;
        }

        var view = _nativeView;
        var document = BrowserDocumentBinding.FromState(State);
        var epoch = State.InputEpoch;
        bool Current() =>
            _dispatcher.CheckAccess() && !_disposed && !_isAgentActive
            && !_interactionRecoveryFailed && !_rendererReplacementFailed
            && !HasPendingElementInteraction && !HasGovernedNavigationActivity
            && _pendingDocumentSnapshot is null && State.LoadState == BrowserLoadState.Ready
            && State.InputEpoch == epoch && document.Matches(State)
            && ReferenceEquals(_nativeView, view)
            && ReferenceEquals(Volatile.Read(ref _physicalInputGate), gate)
            && !cancellationToken.IsCancellationRequested;

        bool Authorize()
        {
            if (!Current() || !AdmitPhysicalInput(NativeRendererPhysicalInputKind.Paste))
            {
                return false;
            }

            // Input admission advances the epoch and notifies the host.
            epoch++;
            if (!Current())
            {
                return false;
            }

            _containsCredentialInput = true;
            InvalidateElementReferences();
            return true;
        }

        if (!Current())
        {
            return null;
        }

        var field = await view.PrepareCredentialAsync(document.Address, kind, Authorize, cancellationToken)
            .ConfigureAwait(true);
        if (field is null || Current())
        {
            return field;
        }

        await field.DisposeAsync().ConfigureAwait(true);
        return null;
    }
}
