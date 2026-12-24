using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private async Task<CredentialDiscovery?> UnlockBitwardenAsync(CredentialPanelRequest request,
        CredentialStore store, CredentialSearch search, BitwardenUnlockOptions options, TextBox field, Action<string>? feedback = null)
    {
        if (_stores is not { } stores || !request.IsCurrent)
        {
            return null;
        }

        feedback ??= Message;
        using var cached = AccessFor(store)?.Clone();
        if (cached is not null)
        {
            return await stores.DiscoverAsync(request.Owner, store, search, null, null, cached, request.Token);
        }

        var active = options.Active;
        var method = options.Selection;
        if (active == QuickUnlockMethod.Off && string.IsNullOrEmpty(field.Text))
        {
            feedback(ConnectionsText.CredentialDraftIncomplete);
            return null;
        }
        if (!options.TryTakePin(feedback, out var digits))
        {
            return null;
        }
        using var pin = digits;
        if (active != QuickUnlockMethod.Off)
        {
            var resumed = await stores.ResumeBitwardenAsync(request.Owner, store, search, active, pin, request.Token);
            if (request.IsCurrent && resumed.Status == CredentialDiscoveryStatus.UnlockFailed
                && stores.QuickMethod(request.Owner, store) == active)
            {
                resumed.Dispose();
                feedback(active == QuickUnlockMethod.Pin ? ShellText.LockPinRefused : WorkspacesText.CredentialUnlockFailed);
                return null;
            }
            return resumed;
        }

        using var password = TakeSecret(field);
        var result = await stores.DiscoverAsync(request.Owner, store, search, password, null, null, request.Token);
        try
        {
            if (request.IsCurrent && method != QuickUnlockMethod.Off && result.Status == CredentialDiscoveryStatus.Success)
            {
                if (!await stores.EnableQuickUnlockAsync(request.Owner, store, result, method, pin, request.Token))
                {
                    result.Dispose();
                    if (request.IsCurrent)
                    {
                        feedback(WorkspacesText.CredentialQuickSaveFailed);
                    }
                    return null;
                }
            }
            return result;
        }
        catch
        {
            result.Dispose();
            throw;
        }
    }
}
