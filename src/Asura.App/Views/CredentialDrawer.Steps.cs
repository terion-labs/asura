using Asura.App.Controls;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.LogicalTree;
using Avalonia.VisualTree;

namespace Asura.App.Views;

/// <summary>One step back, the question a step may ask first, and what Return does.</summary>
public sealed partial class CredentialDrawer
{
    private sealed record Found(CredentialStoreRow Source, string Query, IReadOnlyList<CredentialCandidate> Results, bool Manage);

    private Action? _confirmed;
    private Control? _confirmRow;
    private Control? _asker;
    private string[] _draft = [];
    private Found? _found;
    private bool _enterDown;

    private string[] Draft => Editor.IsVisible
        ? [LabelInput.Text ?? "", Username.Text ?? "", Address.Text ?? "", Notes.Text ?? ""]
        : StoreEditor.IsVisible ? [StoreName.Text ?? "", SourceInput.Text ?? "", LoginEmail.Text ?? ""] : [];

    private bool HasDraft => (Editor.IsVisible || StoreEditor.IsVisible)
        && (!_draft.SequenceEqual(Draft, StringComparer.Ordinal) || RemoveCode.IsChecked == true
            || new[] { NewPassword, SetupKey, Master }.Any(secret => !string.IsNullOrEmpty(secret.Text)));

    /// <summary>
    /// Asks a question in place of the row of buttons it came from. Only one
    /// question is open at a time, and nothing happens until its own button.
    /// </summary>
    private void Ask(Control asker, string question, string action, Action confirmed, string? keep = null)
    {
        CloseConfirmation();
        // A menu button stands above the content it asks about. Any other button gives its row to the question.
        var row = asker as ActionRow ?? asker.FindLogicalAncestorOfType<ActionRow>();
        var panel = ReferenceEquals(asker, ViewerMore) ? DetailContent : ReferenceEquals(asker, CompactMore) ? ListContent : row?.Parent as Panel;
        if (panel is null)
        {
            return;
        }

        (Confirmation.Parent as Panel)?.Children.Remove(Confirmation);
        panel.Children.Insert(row is null ? 0 : panel.Children.IndexOf(row) + 1, Confirmation);
        Message(string.Empty);
        _asker = asker;
        _confirmRow = row;
        _confirmed = confirmed;
        row?.IsVisible = false;
        ConfirmText.Text = question;
        ConfirmAction.Content = action;
        ConfirmCancel.Content = keep ?? CommonText.Cancel;
        Confirmation.IsVisible = true;
        UpdateLayout();
        Confirmation.BringIntoView();
        ConfirmCancel.Focus(_navigation);
    }

    private bool CloseConfirmation()
    {
        if (_confirmed is null)
        {
            return false;
        }

        _confirmed = null;
        Confirmation.IsVisible = false;
        ConfirmText.Text = string.Empty;
        _confirmRow?.IsVisible = true;
        _confirmRow = null;
        return true;
    }

    private void OnConfirmCancel(object? sender, RoutedEventArgs args)
    {
        if (CloseConfirmation())
        {
            UpdateLayout();
            if (_asker?.Focus(_navigation) != true)
            {
                FocusView();
            }
        }
    }

    private void OnConfirmAction(object? sender, RoutedEventArgs args)
    {
        var confirmed = _confirmed;
        CloseConfirmation();
        confirmed?.Invoke();
    }

    private void OnBack(object? sender, RoutedEventArgs args)
    {
        if (CodePending && _challenge is { } challenge)
        {
            _cancelCode = challenge.TrySetResult(null);
            DetailContent.IsEnabled = false;
            return;
        }

        if (CloseConfirmation())
        {
            FocusView();
            return;
        }

        if (HasDraft)
        {
            var row = (Editor.IsVisible ? Save : SaveStore).FindLogicalAncestorOfType<ActionRow>()!;
            Ask(row, WorkspacesText.CredentialDiscardQuestion, WorkspacesText.CredentialDiscard, StepBack,
                WorkspacesText.CredentialKeepEditing);
            return;
        }

        StepBack();
    }

    private void StepBack()
    {
        if (_about)
        {
            ShowLibrary();
            return;
        }

        if (StoreEditor.IsVisible && _enrolling is null && !Choosing)
        {
            Provider.SelectedIndex = -1;
            FocusView();
            return;
        }

        if (StoreEditor.IsVisible && _enrollFor is { } reviewed)
        {
            StartReview(reviewed);
            return;
        }

        if (_found is { } found && (Review.IsVisible || Editor.IsVisible) && _sources.Contains(found.Source))
        {
            _manage = found.Manage;
            _returnToViewer = false;
            ShowDirectory(found.Source, found.Results);
            DirectoryQuery.Text = found.Query;
            return;
        }

        if (_returnToViewer && Review.IsVisible)
        {
            _returnToViewer = false;
            _manage = true;
            SelectEntry(_selected);
            return;
        }

        if (DirectoryPanel.IsVisible || StoreEditor.IsVisible)
        {
            _returnToViewer = false;
            ShowLibrary();
            return;
        }

        if (ConnectionReview.IsVisible)
        {
            SelectEntry(_selected);
            return;
        }

        if (_editing && _selected is { } selected)
        {
            StartReview(selected);
            return;
        }

        if (!Editor.IsVisible && (!Review.IsVisible || _wide))
        {
            _manage = false;
            _filter = null;
            _folder = null;
            _favorites = _inUse = false;
            Search.Clear();
        }

        ShowLibrary();
        if (!_manage && NeedsLookup)
        {
            _ = RunAsync(LoadOpenStoresAsync);
        }
    }

    /// <summary>
    /// Escape undoes the innermost thing first, and closes the drawer only
    /// when nothing is left to undo.
    /// </summary>
    private void StepOut(object? sender, RoutedEventArgs args)
    {
        if (CodePending || _confirmed is not null)
        {
            OnBack(sender, args);
        }
        else if (_busy)
        {
            if (!CancelWork())
            {
                Dismiss();
            }
        }
        else if (_request is null)
        {
            Dismiss();
        }
        else if (_about || Editor.IsVisible || StoreEditor.IsVisible || DirectoryPanel.IsVisible || ConnectionReview.IsVisible
            || Review.IsVisible && !_wide)
        {
            OnBack(sender, args);
        }
        else if (Cards.Any(card => card.Expanded))
        {
            CollapsePickerForms();
            RenderPickerSources();
            FocusView();
        }
        else if (!string.IsNullOrEmpty(Search.Text))
        {
            Search.Clear();
            Search.Focus(_navigation);
        }
        else if (_manage)
        {
            OnBack(sender, args);
        }
        else
        {
            Dismiss();
        }
    }

    private void OnDrawerKey(object? sender, KeyEventArgs args)
    {
        // An open list or menu lives outside this view. It closes itself first.
        if (args.Source is Visual source && !this.IsVisualAncestorOf(source)
            || this.GetLogicalDescendants().OfType<ComboBox>().Any(box => box.IsDropDownOpen))
        {
            RestartTimer();
            return;
        }

        // A push button shows its focus ring only for keyboard navigation, so
        // focus set from code says which of the two the person is using.
        _navigation = NavigationMethod.Tab;
        RestartTimer();
        if (args.Key == Key.Enter)
        {
            // Return that opened a login must not also approve it. A held key
            // repeats, and the repeats would land on the button focused next.
            var repeated = _enterDown;
            _enterDown = true;
            if (repeated && args.Source is Button || Settling)
            {
                args.Handled = true;
                return;
            }
        }

        if (args.Key == Key.Escape)
        {
            args.Handled = true;
            StepOut(sender, args);
        }
        else if (_busy)
        {
            return;
        }
        else if (args.Key == Key.Enter && StoreList.IsKeyboardFocusWithin && args.Source is ListBoxItem)
        {
            args.Handled = true;
            FocusView();
        }
        else if (DirectoryPanel.IsVisible)
        {
            if (args.Key == Key.Down && DirectoryQuery.IsKeyboardFocusWithin && Matches.IsVisible)
            {
                args.Handled = true;
                FocusRow(Matches);
            }
            else if (args.Key == Key.Enter && Matches.IsKeyboardFocusWithin && RowAt(args.Source) is CredentialMatch match)
            {
                args.Handled = true;
                OpenMatch(match);
            }
        }
        else if (Library.IsEffectivelyVisible && Library.IsEffectivelyEnabled)
        {
            if (args.Key == Key.F && args.KeyModifiers == (OperatingSystem.IsMacOS() ? KeyModifiers.Meta : KeyModifiers.Control)
                && SearchBar.IsVisible)
            {
                args.Handled = true;
                Search.Focus(_navigation);
                Search.SelectAll();
                return;
            }

            if (Search.IsKeyboardFocusWithin && args.Key is Key.Down or Key.Enter && Entries.ItemCount > 0)
            {
                args.Handled = true;
                Entries.SelectedIndex = 0;
                FocusRow(Entries);
                if (args.Key == Key.Enter && Entries.SelectedItem is CredentialListItem first)
                {
                    InspectRow(first);
                }
            }
            else if (args.Key == Key.Enter && Entries.IsKeyboardFocusWithin
                && (RowAt(args.Source) ?? Entries.SelectedItem) is CredentialListItem row)
            {
                args.Handled = true;
                InspectRow(row);
            }
        }
    }

    private void OnWindowKey(object? sender, KeyEventArgs args) => _enterDown |= IsVisible && args.Key == Key.Enter;

    private void OnKeyReleased(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Enter)
        {
            _enterDown = false;
        }
    }

    /// <summary>Return in a field does what the form's main button does. Notes keep it as a new line.</summary>
    private void OnSubmitKey(object? sender, KeyEventArgs args)
    {
        if (args.Handled || args.Key != Key.Enter || args.KeyModifiers != KeyModifiers.None || args.Source is not TextBox { AcceptsReturn: false } field)
        {
            return;
        }

        var submit = StoreEditor.IsVisible ? SaveStore : Editor.IsVisible ? Save : DirectoryPanel.IsVisible ? FindItems
            : ReferenceEquals(field, VaultPassword) ? BrowseVault : Review.IsVisible ? Use : null;
        if (submit is { IsEffectivelyVisible: true, IsEffectivelyEnabled: true })
        {
            args.Handled = true;
            submit.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
    }

    private static object? RowAt(object? source) =>
        (source as Visual)?.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext;

    // The list itself takes no focus. Its rows do.
    private void FocusRow(ListBox list)
    {
        list.UpdateLayout();
        var index = Math.Max(0, list.SelectedIndex);
        list.ScrollIntoView(index);
        list.ContainerFromIndex(index)?.Focus(_navigation);
    }

    private void FocusView()
    {
        if (_challenge is not null)
        {
            Verification.Focus(_navigation);
        }
        else if (Confirmation.IsVisible)
        {
            ConfirmCancel.Focus(_navigation);
        }
        else if (Editor.IsVisible)
        {
            LabelInput.Focus(_navigation);
        }
        else if (StoreEditor.IsVisible)
        {
            FocusEnrollment();
        }
        else if (DirectoryPanel.IsVisible)
        {
            FocusDirectory();
        }
        else if (_request is null)
        {
            CloseDrawer.Focus(_navigation);
        }
        else if (ConnectionReview.IsVisible)
        {
            FocusConnection();
        }
        else if (Review.IsVisible && !_wide)
        {
            FocusReview();
        }
        else if (!_manage && Cards.FirstOrDefault(card => card.Expanded) is { } expanded)
        {
            expanded.FocusInput(_navigation);
        }
        else if (VaultQuick.IsEffectivelyVisible && VaultQuick.Active != QuickUnlockMethod.Off)
        {
            VaultQuick.FocusUnlock(BrowseVault, _navigation);
        }
        else if (VaultPassword.IsEffectivelyVisible)
        {
            VaultPassword.Focus(_navigation);
        }
        else if (SearchBar.IsVisible && SearchBar.IsEnabled)
        {
            Search.Focus(_navigation);
        }
        else if (Entries.IsVisible)
        {
            FocusRow(Entries);
        }
        else if (PickerSources.IsVisible)
        {
            FocusPickerAction();
        }
        else if (UnlockStores.IsVisible)
        {
            UnlockStores.Focus(_navigation);
        }
        else if (Add.IsVisible)
        {
            Add.Focus(_navigation);
        }
        else
        {
            BrowseVault.Focus(_navigation);
        }
    }

    // What is on screen. Work that leaves it as it was also leaves focus there.
    private (Control?, bool, CredentialStore?, WorkspaceCredential?) CurrentView =>
        (new Control[] { Editor, StoreEditor, DirectoryPanel, ConnectionReview, Review }.FirstOrDefault(view => view.IsVisible),
            _manage, _filter?.Store, _selected);
}
