using Asura.App.Controls;
using Asura.App.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.VisualTree;
using FluentIcons.Avalonia;

namespace Asura.App.Tests;

[Collection(AvaloniaUiCollection.Name)]
public sealed class PanelAgentActivityHeadlessTests
{
    [Fact]
    public Task Workspace_activity_and_attention_share_a_baseline_and_mirrored_insets() =>
        RunHeadlessAsync(() =>
        {
            var tile = new WorkspaceRailTile { HasAttention = true, LiveActivity = new ActivitySummary(Completed: 1) };
            var window = new Window { Width = 200, Height = 100, Content = tile };
            window.Show();
            window.UpdateLayout();
            var activity = Assert.Single(tile.GetVisualDescendants().OfType<ActivityIndicator>());
            var signal = Assert.Single(tile.GetVisualDescendants().OfType<SignalDot>());
            Assert.True(activity.IsEffectivelyVisible);
            Assert.True(signal.IsEffectivelyVisible);
            var left = Assert.NotNull(activity.TranslatePoint(new Point(activity.Bounds.Width / 2, activity.Bounds.Height / 2), tile));
            var right = Assert.NotNull(signal.TranslatePoint(new Point(signal.Bounds.Width / 2, signal.Bounds.Height / 2), tile));
            Assert.Equal(left.Y, right.Y);
            Assert.Equal(left.X, tile.Bounds.Width - right.X);
            tile.LiveActivity = default;
            window.UpdateLayout();
            Assert.False(activity.IsEffectivelyVisible);
            Assert.True(signal.IsEffectivelyVisible);
            window.Close();
            return Task.CompletedTask;
        });

    [Fact]
    public Task Live_work_has_a_fixed_accessible_slot_and_is_independent_of_attention() =>
        RunHeadlessAsync(() =>
        {
            var chrome = new PanelChrome { Title = "Build", HasAttention = true };
            var tile = new WorkspaceRailTile { IsRunning = true };
            var window = new Window
            {
                Width = 500,
                Height = 300,
                Content = new StackPanel { Children = { chrome, tile } },
                Classes = { "motion-disabled" },
            };
            window.Show();
            window.UpdateLayout();

            var slot = Assert.Single(chrome.GetVisualDescendants().OfType<ActivityIndicator>());
            var size = slot.Bounds.Size;
            Assert.Empty(slot.Children);
            chrome.LiveActivity = new ActivitySummary(Running: 1, Progress: 23);
            window.UpdateLayout();
            Assert.Equal(23, Assert.Single(slot.Children.OfType<ContextWindowDonut>()).Percentage);
            Assert.Equal(chrome.LiveActivity.Description, AutomationProperties.GetName(slot));
            Assert.Equal(chrome.LiveActivity.Description, ToolTip.GetTip(slot));
            Assert.Equal(size, slot.Bounds.Size);
            Assert.True(Assert.Single(chrome.GetVisualDescendants().OfType<SignalDot>()).IsVisible);

            chrome.LiveActivity = new ActivitySummary(Blocked: 1, Running: 1);
            tile.LiveActivity = chrome.LiveActivity;
            window.UpdateLayout();
            Assert.Equal(FluentIcons.Common.Symbol.QuestionCircle, Assert.Single(slot.Children.OfType<SymbolIcon>()).Symbol);
            Assert.Contains(chrome.LiveActivity.Description, tile.StatusDescription, StringComparison.Ordinal);
            Assert.Equal(size, slot.Bounds.Size);
            chrome.LiveActivity = default;
            Assert.Empty(slot.Children);
            Assert.True(chrome.HasAttention);
            window.Close();
            return Task.CompletedTask;
        });

    [Fact]
    public Task Only_the_exact_leased_panel_shows_the_activity_glow() =>
        RunHeadlessAsync(() =>
        {
            var leasedPanel = new PanelChrome
            {
                Title = "Leased",
                IsAgentActive = true,
                Content = new Border(),
            };
            var idlePanel = new PanelChrome
            {
                Title = "Idle",
                IsAgentActive = false,
                Content = new Border(),
            };
            var window = new Window
            {
                Width = 800,
                Height = 500,
                Content = new Grid
                {
                    ColumnDefinitions = ColumnDefinitions.Parse("*,*"),
                    Children =
                    {
                        leasedPanel,
                        idlePanel,
                    },
                },
            };
            Grid.SetColumn(idlePanel, 1);

            window.Show();
            window.UpdateLayout();

            var leasedGlow = FindGlow(leasedPanel);
            var idleGlow = FindGlow(idlePanel);
            var leasedSurface = Assert.Single(
                leasedPanel.GetVisualDescendants().OfType<SurfaceCard>());
            Assert.True(leasedGlow.IsEffectivelyVisible);
            Assert.False(idleGlow.IsEffectivelyVisible);
            Assert.Equal(leasedSurface.CornerRadius, leasedGlow.CornerRadius);
            Assert.Equal(new Thickness(0), leasedGlow.Margin);
            Assert.NotNull(leasedGlow.Background);
            Assert.Equal(4, leasedGlow.BoxShadow.Count);
            Assert.Equal(224, leasedGlow.BoxShadow[0].Blur);
            Assert.Equal(112, leasedGlow.BoxShadow[1].Blur);
            Assert.Equal(51.2, leasedGlow.BoxShadow[2].Blur);
            Assert.Equal(17.6, leasedGlow.BoxShadow[3].Blur);
            Assert.DoesNotContain(
                leasedPanel.GetVisualDescendants().OfType<SymbolIcon>(),
                icon => string.Equals(icon.Symbol.ToString(), "Bot", StringComparison.Ordinal));
            Assert.DoesNotContain(
                idlePanel.GetVisualDescendants().OfType<SymbolIcon>(),
                icon => string.Equals(icon.Symbol.ToString(), "Bot", StringComparison.Ordinal));

            window.Close();
            return Task.CompletedTask;
        });

    private static Border FindGlow(PanelChrome chrome) =>
        Assert.Single(
            chrome.GetVisualDescendants()
                .OfType<Border>(),
            border => border.Classes.Contains("PanelAgentGlow"));

    private static async Task RunHeadlessAsync(Func<Task> assertion)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var session = HeadlessSessions.StartNew(typeof(SqlEditorHeadlessApplication));
        try
        {
            var completed = await session.Dispatch(
                async () =>
                {
                    await assertion();
                    return true;
                },
                timeout.Token);
            Assert.True(completed);
        }
        finally
        {
            await session.DisposeAsync();
        }
    }
}
