using Asura.App.Controls;
using Asura.Application;
using Asura.Core.Vocabulary;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;

namespace Asura.App.Views;

internal sealed record SshHostKeyReviewPrompt(SshHostKeyReview Review)
{
    public string Title => Review.RequiresExplicitReplacement
        ? ConnectionsText.HostKeyChangedDialogTitle
        : ConnectionsText.TrustHostKeyDialogTitle;

    public string Explanation => Review.RequiresExplicitReplacement
        ? ConnectionsText.HostKeyChangedExplanation
        : ConnectionsText.HostKeyFirstSeenExplanation;

    public string ConfirmLabel => Review.RequiresExplicitReplacement
        ? ConnectionsText.ReplaceTrustedKeyConfirm
        : ConnectionsText.TrustHostKeyConfirm;

    /// <summary>
    /// Replacing a trusted key is the possible-interception case: it is styled
    /// as destructive and never answers Return.
    /// </summary>
    public bool IsReplacement => Review.RequiresExplicitReplacement;
}

public sealed partial class SshHostKeyReviewDialog : DialogWindow
{
    public SshHostKeyReviewDialog()
    {
        InitializeComponent();
    }

    public SshHostKeyReviewDialog(SshHostKeyReview review)
    {
        ArgumentNullException.ThrowIfNull(review);
        InitializeComponent();
        var prompt = new SshHostKeyReviewPrompt(review);
        DataContext = prompt;
        var confirm = this.FindControl<Button>("ConfirmButton")!;
        if (prompt.IsReplacement)
        {
            confirm.Classes.Add("DestructiveButton");
        }
        else
        {
            confirm.Classes.Add("PrimaryButton");
            confirm.IsDefault = true;
        }
    }

    private void OnCancelClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(false);
    }

    private void OnConfirmClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        _ = e;
        Close(true);
    }

    private void InitializeComponent() => AvaloniaXamlLoader.Load(this);

}
