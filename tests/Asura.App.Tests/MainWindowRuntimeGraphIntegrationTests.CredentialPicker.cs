using Asura.App.Views;
using Asura.Application;
using Asura.Core;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    [Fact]
    public Task Browser_picker_reopens_a_store_matches_the_exact_site_and_fills_an_unlinked_login() =>
        RunOnPresentationThreadAsync(async () =>
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(18));
            var reader = new PickerProvider();
            using var credentials = new WorkspaceCredentials(new DatabaseRecoveryStateTests.TestVault(), reader);
            var store = await credentials.AddStoreAsync(null, true, "Team", CredentialFieldProvider.Bitwarden, PickerProvider.Account, timeout.Token);
            Assert.NotNull(store);
            Assert.NotNull(await credentials.AddStoreAsync(null, true, "Local", null, string.Empty, timeout.Token));
            using var host = CreateCredentialBrowserHost(credentials);
            var (panel, renderer) = await OpenCredentialBrowserAsync(host);
            panel.ApplyBrowserState(BrowserSessionState.Initial(new BrowserAddress(new Uri("https://github.com/login"))));
            renderer.Actions = new(true, true, false);
            var view = new WorkspaceView { DataContext = host };
            var window = new Window { Width = 1440, Height = 900, Content = view, DataContext = host };
            window.Show();
            try
            {
                window.UpdateLayout();
                var drawer = view.FindControl<CredentialDrawer>("CredentialsDrawer")!;
                var entries = drawer.FindControl<ListBox>("Entries")!;
                var sources = drawer.FindControl<StackPanel>("SourceCards")!;
                CredentialPickerSource Card() => Assert.IsType<CredentialPickerSource>(Assert.Single(sources.Children));
                async Task ClickAsync(string name, Control? parent = null)
                {
                    var button = (parent ?? drawer).FindControl<Button>(name)!;
                    Assert.True(button.IsEffectivelyVisible && button.IsEffectivelyEnabled, name);
                    button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                    Dispatcher.UIThread.RunJobs();
                    while (drawer.IsVisible && !drawer.FindControl<Button>("Back")!.IsEnabled)
                    {
                        await Task.Delay(5, timeout.Token);
                    }
                    window.UpdateLayout();
                }

                await ClickAsync("WorkspaceCredentialsButton", view);
                Assert.Equal(store, Card().Store);
                Assert.False(drawer.FindControl<StackPanel>("Empty")!.IsEffectivelyVisible);
                Assert.Empty(entries.Items);
                Assert.Equal(0, reader.Queries);
                await ClickAsync("Toggle", Card());
                Assert.True(Card().Secret.IsEffectivelyVisible);
                Card().Secret.Text = "synthetic";
                Card().Options.FindControl<ComboBox>("Method")!.SelectedIndex = 2;
                await ClickAsync("Submit", Card());
                Assert.False(Card().Expanded);
                Assert.True(string.IsNullOrEmpty(Card().Secret.Text));
                Assert.True(credentials.IsSiteMatch(Assert.IsType<CredentialRow>(Assert.Single(entries.Items)).Entry));
                Assert.Equal(1, reader.Queries);
                Assert.Empty((await credentials.ListAsync(null, timeout.Token))!);
                drawer.Dismiss();
                Assert.Empty(entries.Items);
                Assert.Empty(sources.Children);

                await ClickAsync("WorkspaceCredentialsButton", view);
                Assert.Single(entries.Items);
                Assert.Equal(2, reader.Queries);
                Assert.Equal(1, reader.Passwords);
                await ClickAsync("FindRemote");
                Assert.False(drawer.FindControl<TextBox>("DirectoryPassword")!.IsEffectivelyVisible);
                var matches = drawer.FindControl<ListBox>("Matches")!;
                Assert.Single(matches.Items);
                window.UpdateLayout();
                Assert.True(matches.ContainerFromIndex(0)!.Focus());
                window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                window.KeyRelease(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, null);
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                Assert.True(drawer.FindControl<Button>("KeepLink")!.IsEffectivelyVisible);
                Assert.False(drawer.FindControl<TextBox>("Unlock")!.IsEffectivelyVisible);
                Assert.False(renderer.Filled);
                await ClickAsync("Use");
                Assert.True(renderer.Filled);
                Assert.Equal("saved@example.test", renderer.PairedUsername);
                Assert.False(drawer.IsVisible);
                Assert.Equal(1, reader.Passwords);

                await ClickAsync("WorkspaceCredentialsButton", view);
                await ClickAsync("Toggle", Card());
                Assert.True(credentials.IsStoreLocked(store.Id));
                Assert.Empty(entries.Items);
                Assert.Equal(QuickUnlockMethod.Off, credentials.QuickMethod(null, store));
                await ClickAsync("Toggle", Card());
                Assert.True(Card().Secret.IsEffectivelyVisible);
                Card().Secret.Text = "typed but canceled";
                await ClickAsync("Toggle", Card());
                Assert.False(Card().Expanded);
                Assert.True(string.IsNullOrEmpty(Card().Secret.Text));
            }
            finally
            {
                window.Close();
            }
        });

    private sealed class PickerProvider : ICredentialDirectory, ICredentialFieldReader
    {
        public const string Account = "https://vault.bitwarden.com/11111111-1111-4111-8111-111111111111";
        public int Queries { get; private set; }
        public int Passwords { get; private set; }
        public bool CanRead(CredentialFieldRequest request) => true;
        public bool IsInstalled(CredentialFieldProvider provider) => true;
        public bool IsAvailable(CredentialFieldProvider provider) => true;
        public Task<IReadOnlyList<CredentialAccount>> ListAccountsAsync(CancellationToken token) => throw new NotSupportedException();

        public Task<CredentialDiscovery> DiscoverAsync(CredentialSearch search, SecretMaterial? unlock, SecretMaterial? code,
            SecretMaterial? session, CancellationToken token)
        {
            Assert.True(search.ByUrl && !search.Browse);
            Assert.Equal("https://github.com", search.Query);
            Queries++;
            if (unlock is not null)
            {
                Passwords++;
            }
            else
            {
                Assert.NotNull(session);
                Assert.True(search.Refresh);
            }
            return Task.FromResult(new CredentialDiscovery(CredentialDiscoveryStatus.Success,
            [
                new("22222222-2222-4222-8222-222222222222", "GitHub", "saved@example.test", search.Query),
                new("22222222-2222-4222-8222-222222222222", "Duplicate", "saved@example.test", search.Query),
                new("33333333-3333-4333-8333-333333333333", "Wrong site", "other", "https://other.github.com"),
            ], search.Source, SecretMaterial.CopyFrom("synthetic-session"u8)));
        }

        public ValueTask<SecretMaterial?> ReadAsync(CredentialFieldRequest request, SecretMaterial? unlock, CancellationToken cancellationToken)
        {
            Assert.Equal("https://github.com", request.Origin);
            Assert.Equal(CredentialFieldKind.Password, request.Field);
            Assert.NotNull(unlock);
            return ValueTask.FromResult<SecretMaterial?>(SecretMaterial.CopyFrom("saved-password"u8));
        }
    }
}
