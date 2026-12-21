using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

namespace Asura.App.Views;

/// <summary>The profile must be chosen before any of the ordinary application services start.</summary>
public sealed class LinuxProfileChoiceWindow : Window
{
    public LinuxProfileChoiceWindow(Action<bool> choose)
    {
        ArgumentNullException.ThrowIfNull(choose);
        Title = ShellText.StartupLinuxProfileTitle;
        Width = 480;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        CanMaximize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        var failure = new TextBlock
        {
            Text = ShellText.StartupRecoveryLaunchFailed,
            TextWrapping = TextWrapping.Wrap,
            IsVisible = false,
        };
        var cancel = new Button
        {
            Content = ShellText.ConfirmQuitButton,
            IsCancel = true,
            HorizontalAlignment = HorizontalAlignment.Right,
        };
        cancel.Click += (_, _) => Close();
        Content = new StackPanel
        {
            Margin = new Thickness(24),
            Spacing = 12,
            Children =
            {
                new TextBlock
                {
                    Text = ShellText.StartupLinuxProfileDetail,
                    TextWrapping = TextWrapping.Wrap,
                },
                Choice(ShellText.StartupLinuxProfileLegacy, legacy: true),
                Choice(ShellText.StartupLinuxProfileStandard, legacy: false),
                failure,
                cancel,
            },
        };

        Button Choice(string text, bool legacy)
        {
            var button = new Button
            {
                Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap },
                HorizontalAlignment = HorizontalAlignment.Stretch,
            };
            AutomationProperties.SetName(button, text);
            button.Click += (_, _) =>
            {
                try
                {
                    choose(legacy);
                    Close();
                }
                catch (Exception error) when (error is not OutOfMemoryException)
                {
                    Asura.Application.SecretSafeDiagnosticProjection.WriteStandardError(
                        "desktop.linux-profile-selection.failed", error);
                    failure.IsVisible = true;
                }
            };
            return button;
        }
    }
}
