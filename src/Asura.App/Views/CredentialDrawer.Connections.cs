using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class CredentialDrawer
{
    private sealed record ConnectionChoice(CredentialConnectionLink Profile)
    {
        public override string ToString() => Profile.Name;
    }

    private CredentialConnectionLink? _pendingLink;
    private bool _unlinking;

    private CredentialConnectionLink? CandidateFor(WorkspaceCredential entry) =>
        _links.Any(link => string.Equals(link.Destination.Profile, entry.Registration.Destination.Profile, StringComparison.Ordinal))
            ? null : _stores?.LinkCandidate(_request?.Owner, entry);

    private void OnConnections(object? sender, RoutedEventArgs args)
    {
        var choices = _entries.Where(entry => entry.Registration.Destination.Profile is not null)
            .Select(entry => LinkFor(entry) ?? CandidateFor(entry))
            .OfType<CredentialConnectionLink>()
            .DistinctBy(link => link.Destination.Profile, StringComparer.Ordinal)
            .OrderBy(link => link.Name, StringComparer.CurrentCultureIgnoreCase)
            .Select(link => new ConnectionChoice(link)).ToArray();
        ClearDetail();
        ConnectionReview.IsVisible = true;
        ConnectionHeading.Text = WorkspacesText.CredentialDatabase;
        Breadcrumb.Text = WorkspacesText.CredentialConnections;
        ConnectionHint.Text = choices.Length == 0 ? WorkspacesText.CredentialNoConnections : WorkspacesText.CredentialLinkHint;
        ConfirmLink.IsVisible = false;
        ConnectionTarget.IsVisible = Profiles.IsVisible = choices.Length > 0;
        Profiles.ItemsSource = choices;
        Profiles.SelectedIndex = choices.Length > 0 ? 0 : -1;
        ArrangePanes();
        Profiles.Focus();
    }

    private void OnChooseProfile(object? sender, SelectionChangedEventArgs args)
    {
        if (!ConnectionReview.IsVisible || Profiles.SelectedItem is not ConnectionChoice choice)
        {
            return;
        }

        var destination = choice.Profile.Destination;
        Endpoint.Text = Describe(destination);
        LinkTitle.Text = WorkspacesText.EditorCredentialsHeading;
        LinkChoices.Children.Clear();
        foreach (var entry in _entries.Where(entry => entry.Registration.Destination == destination))
        {
            var linked = LinkFor(entry) is not null;
            if (!linked && CandidateFor(entry) is null)
            {
                continue;
            }

            var label = string.Join(" · ", entry.Registration.Label, StoreFor(entry)?.Name, linked
                ? WorkspacesText.CredentialUnlink : WorkspacesText.CredentialLink);
            var button = new Button { Content = new TextBlock { Text = label, TextWrapping = Avalonia.Media.TextWrapping.Wrap } };
            button.Classes.Add("SecondaryButton");
            button.Classes.Add("action");
            button.Click += (_, _) => ReviewLink(entry, linked);
            LinkChoices.Children.Add(button);
        }
    }

    private void OnLink(object? sender, RoutedEventArgs args) => ReviewLink(_selected, false);
    private void OnUnlink(object? sender, RoutedEventArgs args) => ReviewLink(_selected, true);

    private void ReviewLink(WorkspaceCredential? entry, bool unlink)
    {
        if (entry is null || (unlink ? LinkFor(entry) : CandidateFor(entry)) is not { } link)
        {
            Message(WorkspacesText.CredentialFailed);
            return;
        }

        ClearDetail();
        _selected = entry;
        _pendingLink = link;
        _unlinking = unlink;
        Profiles.IsVisible = false;
        Breadcrumb.Text = link.Name;
        ConnectionHeading.Text = unlink ? WorkspacesText.CredentialUnlinkReview : WorkspacesText.CredentialLinkReview;
        ConnectionHint.Text = _workspace + " · " + WorkspacesText.CredentialLinkHint;
        Endpoint.Text = link.Name + Environment.NewLine + Describe(link.Destination);
        LinkTitle.Text = entry.Registration.Label + " · " + StoreFor(entry)?.Name;
        ConfirmLink.Content = CommonText.Confirm;
        ConnectionReview.IsVisible = ConnectionTarget.IsVisible = ConfirmLink.IsVisible = true;
        ArrangePanes();
        ConfirmLink.Focus();
    }

    private async void OnConfirmLink(object? sender, RoutedEventArgs args) => await RunAsync(async request =>
    {
        if (_pendingLink is not { } link || _selected is not { } entry || _stores is not { } stores)
        {
            return;
        }

        var success = _unlinking
            ? await stores.UnlinkAsync(request.Owner, entry, link, request.Token)
            : await stores.LinkAsync(request.Owner, entry, link, request.Token);
        if (success && request.IsCurrent)
        {
            await RefreshAsync(request);
            if (request.IsCurrent)
            {
                SelectEntry(entry.Id);
                Message(_unlinking ? CommonText.Saved : WorkspacesText.CredentialLinkSaved);
            }
        }
        else if (request.IsCurrent)
        {
            Message(WorkspacesText.CredentialFailed);
        }
    });
}
