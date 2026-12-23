using Asura.App.Controls;
using Asura.Core;
using Asura.Core.Vocabulary;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Interactivity;

namespace Asura.App.Views;

/// <summary>
/// Asks for the password of a saved connection stored without one. Closes
/// with the typed value and the user's explicit persistence choice, or null
/// on cancel.
/// </summary>
public sealed partial class DatabasePasswordPromptDialog : DialogWindow
{
    public DatabasePasswordPromptDialog()
    {
        InitializeComponent();
    }

    public DatabasePasswordPromptDialog(
        string connectionName,
        bool canSavePassword = false,
        string? passwordStoreLabel = null,
        string? description = null,
        bool canTestCredential = false)
        : this()
    {
        Shell.Title = DatabaseText.PasswordPromptTitleFor(connectionName);
        AutomationProperties.SetName(PasswordInput, DatabaseText.PasswordPromptFieldNameFor(connectionName));
        if (canSavePassword)
        {
            PromptDescription.Text =
                DatabaseText.PasswordPromptSaveBody;
            SavePasswordCheckBox.Content = passwordStoreLabel ?? PlatformTerms.SaveInSecretStore;
            SavePasswordCheckBox.IsVisible = true;
        }

        if (description is not null)
        {
            PromptDescription.Text = description;
        }

        CredentialsButton.IsVisible = canTestCredential;
        Opened += (_, _) => PasswordInput.Focus();
    }

    private void OnPasswordTextChanged(object? sender, TextChangedEventArgs e)
    {
        _ = sender;
        _ = e;
        SavePasswordCheckBox.IsEnabled = !string.IsNullOrEmpty(PasswordInput.Text);
        if (!SavePasswordCheckBox.IsEnabled)
        {
            SavePasswordCheckBox.IsChecked = false;
        }
    }

    public bool CredentialsRequested { get; private set; }

    private void OnCredentialsClick(object? sender, RoutedEventArgs e)
    {
        CredentialsRequested = true;
        Close(null);
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(null);
    }

    private void OnConnectClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(new DatabasePasswordPromptResult(
            PasswordInput.Text ?? string.Empty,
            SavePasswordCheckBox.IsVisible && SavePasswordCheckBox.IsChecked == true));
    }
}
