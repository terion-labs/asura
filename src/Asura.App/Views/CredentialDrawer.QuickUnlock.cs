using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    // Whether the last unlock used a PIN or a sensor. Its refusal is not about the master password.
    private bool _usedQuick;

    private async Task<CredentialDiscovery?> UnlockBitwardenAsync(CredentialPanelRequest request,
        CredentialStore store, CredentialSearch search, BitwardenUnlockOptions options, TextBox field, Action<string>? feedback = null)
    {
        if (_stores is not { } stores || !request.IsCurrent)
        {
            return null;
        }

        feedback ??= text => Message(text);
        _usedQuick = false;
        Wait(NameOf(store));
        using var cached = AccessFor(store)?.Clone();
        if (cached is not null)
        {
            return await stores.DiscoverAsync(request.Owner, store, search, null, null, cached, Work);
        }

        var active = options.Active;
        var method = options.Selection;
        if (active == QuickUnlockMethod.Off && string.IsNullOrEmpty(field.Text))
        {
            Refuse(field, WorkspacesText.CredentialNeedMaster);
            return null;
        }
        if (!options.TryTakePin(out var digits))
        {
            return null;
        }
        using var pin = digits;
        if (active != QuickUnlockMethod.Off)
        {
            _usedQuick = true;
            var resumed = await stores.ResumeBitwardenAsync(request.Owner, store, search, active, pin, Work);
            if (request.IsCurrent && resumed.Status == CredentialDiscoveryStatus.UnlockFailed
                && stores.QuickMethod(request.Owner, store) == active)
            {
                resumed.Dispose();
                feedback(active == QuickUnlockMethod.Pin ? WorkspacesText.CredentialPinRefused : WorkspacesText.CredentialStillLocked);
                return null;
            }
            return resumed;
        }

        using var password = TakeSecret(field);
        var result = await stores.DiscoverAsync(request.Owner, store, search, password, null, null, Work);
        try
        {
            if (request.IsCurrent && method != QuickUnlockMethod.Off && result.Status == CredentialDiscoveryStatus.Success)
            {
                if (!await stores.EnableQuickUnlockAsync(request.Owner, store, result, method, pin, Work))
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

    /// <summary>Says under the field itself what is missing, or beside the form when no field can. The message clears when the value changes.</summary>
    private void Refuse(Control field, string message)
    {
        if (field.FindLogicalAncestorOfType<LabeledField>() is not { } row || FieldValidation.GetFor(row) is not { } name
            || !FieldValidation.Show(row.GetLogicalParent() as Control ?? this, name, message))
        {
            Message(message);
        }
    }
}
