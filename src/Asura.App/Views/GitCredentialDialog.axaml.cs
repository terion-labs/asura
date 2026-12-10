using Asura.App.Controls;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Interactivity;

namespace Asura.App.Views;

public sealed partial class GitCredentialDialog : DialogWindow
{
    public GitCredentialDialog() => InitializeComponent();

    public GitCredentialDialog(Uri remote, bool canSave, bool rejected) : this()
    {
        Shell.Subtitle = rejected
            ? GitText.CredentialRejectedSubtitle($"{remote.Scheme}://{remote.Authority}")
            : GitText.CredentialSubtitle($"{remote.Scheme}://{remote.Authority}");
        UsernameInput.Text = Uri.UnescapeDataString(remote.UserInfo);
        SaveCredentials.IsVisible = canSave;
        Opened += (_, _) => (string.IsNullOrEmpty(UsernameInput.Text) ? UsernameInput : PasswordInput).Focus();
        Closed += (_, _) => { UsernameInput.Text = null; PasswordInput.Text = null; };
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e) => Close(null);

    private void OnSignInClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            var credentials = GitCredentials.Create(UsernameInput.Text ?? "", PasswordInput.Text ?? "",
                SaveCredentials.IsVisible && SaveCredentials.IsChecked == true);
            Close(credentials);
        }
        catch (ArgumentException)
        {
            // Say which field to fix, under that field, and keep both values.
            FieldValidation.Clear(Shell);
            if (Problem(UsernameInput.Text, GitText.CredentialUsernameEmpty, GitText.CredentialUsernameLineBreak) is { } username)
            {
                FieldValidation.Show(Shell, "Username", username);
            }
            else if (Problem(PasswordInput.Text, GitText.CredentialPasswordEmpty, GitText.CredentialPasswordLineBreak) is { } password)
            {
                FieldValidation.Show(Shell, "Password", password);
            }
        }
    }

    private static string? Problem(string? value, string empty, string lineBreak) =>
        string.IsNullOrWhiteSpace(value)
            ? empty
            : value.IndexOfAny(['\r', '\n', '\0']) >= 0
                ? lineBreak
                : null;
}
