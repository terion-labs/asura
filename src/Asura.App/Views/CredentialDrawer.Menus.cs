using Asura.App.Controls;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views;

/// <summary>The two “…” menus: other ways to sign in, and what can be done with one password manager.</summary>
public sealed partial class CredentialDrawer
{
    private static MenuItem Item(string text, Action action)
    {
        var item = new MenuItem { Header = text };
        item.Click += (_, _) => action();
        return item;
    }

    private void OnMoreMenuOpening(object? sender, EventArgs args)
    {
        if (sender is not DynamicMenuFlyout menu || _request is not { IsCurrent: true } request)
        {
            return;
        }

        RestartTimer();
        var items = new List<Control>();
        if (request.CanUse)
        {
            items.Add(Item(WorkspacesText.CredentialManualAsk, () => StartReview(null)));
        }
        if (request.Destination is { Profile: null })
        {
            items.Add(Item(WorkspacesText.CredentialPasskey, () => StartReview(null, passkey: true)));
        }
        if (items.Count > 0)
        {
            items.Add(new Separator());
        }
        items.Add(Item(WorkspacesText.CredentialAddStore, () => OnAddStore(More, new RoutedEventArgs())));
        menu.ReplaceItems(items);
    }

    private void OnStoreMenuOpening(object? sender, EventArgs args)
    {
        if (sender is not DynamicMenuFlyout menu || _request is not { IsCurrent: true } || _stores is not { } stores)
        {
            return;
        }

        RestartTimer();
        var items = new List<Control>();
        if (!_wide && Review.IsVisible)
        {
            if (_selected is { } entry)
            {
                items.Add(Item(FavoriteAction(entry.Registration), () => OnFavorite(CompactMore, new RoutedEventArgs())));
            }
        }
        else if (!_about && _filter is { Store: { } store } row)
        {
            AddStoreItems(items, stores, store, row);
        }

        if (!_wide)
        {
            // The sidebar of a wide window has these in view.
            if (items.Count > 0)
            {
                items.Add(new Separator());
            }
            items.Add(Item(WorkspacesText.CredentialConnections, () => OnConnections(CompactMore, new RoutedEventArgs())));
            items.Add(Item(WorkspacesText.CredentialLockAll, () => stores.Lock()));
            items[^1].IsEnabled = _sources.Length > 0;
            if (!Review.IsVisible)
            {
                items.Add(Item(WorkspacesText.CredentialAddStore, () => OnAddStore(CompactMore, new RoutedEventArgs())));
            }
        }
        menu.ReplaceItems(items);
    }

    private void AddStoreItems(List<Control> items, WorkspaceCredentials stores, CredentialStore store, CredentialStoreRow row)
    {
        var asker = _wide ? ViewerMore : CompactMore;
        items.Add(Item(WorkspacesText.CredentialDetails, ShowDetails));
        if (CanLock(row))
        {
            items.Add(Item(WorkspacesText.CredentialLockAction, () => _ = RunAsync(request => LockSourceAsync(request, stores, store))));
        }
        if (row is { Bitwarden: true, Locked: false })
        {
            if (stores.SupportsPersistentBiometrics && MethodFor(store) == QuickUnlockMethod.Biometric)
            {
                items.Add(Item(WorkspacesText.CredentialDisableTouch, () => _ = DisableTouchAsync()));
            }
            if (!SignedOut(store))
            {
                items.Add(Item(WorkspacesText.CredentialSignOutAsk, () => AskSignOut(asker, store)));
            }
        }
        if (!store.IsImplicit)
        {
            var remove = Item(WorkspacesText.CredentialRemoveAsk, () => AskRemoveStore(asker));
            remove.IsEnabled = CanRemove(row);
            if (!remove.IsEnabled)
            {
                ToolTip.SetShowOnDisabled(remove, true);
                ToolTip.SetTip(remove, WhyKept(row));
                Avalonia.Automation.AutomationProperties.SetHelpText(remove, WhyKept(row));
            }
            items.Add(new Separator());
            items.Add(remove);
        }
    }

    private void ShowDetails()
    {
        if (_busy || _filter?.Store is null)
        {
            return;
        }

        ClearDetail();
        _about = true;
        Entries.SelectedIndex = -1;
        ArrangePanes();
        SetTitle(_filter.Name);
        ShowStoreInfo();
        if (!_wide)
        {
            Back.Focus(_navigation);
        }
    }
}
