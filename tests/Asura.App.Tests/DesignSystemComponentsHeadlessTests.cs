using Asura.App.Controls;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

namespace Asura.App.Tests;

/// <summary>
/// The shared components under the real application styles: what a rail tile
/// says to a screen reader, what Reduce Motion leaves still, how selection,
/// switches and segments are drawn, and how the new search field and
/// segmented control behave.
/// </summary>
[Collection(AvaloniaUiCollection.Name)]
public sealed class DesignSystemComponentsHeadlessTests
{
    [Fact]
    public Task Rail_tile_actions_carry_the_workspace_name_and_its_state() =>
        RunHeadlessAsync(window =>
        {
            var tile = new WorkspaceRailTile
            {
                Accent = "#2B62C4",
                IsRunning = true,
                IsCurrent = true,
                HasAttention = true,
                CanClose = true,
                CanSave = true,
            };
            AutomationProperties.SetName(tile, "Billing");
            Show(window, tile);

            var open = Part<Button>(tile, "PART_Open");
            Assert.Equal("Open Billing", ControlAutomationPeer.CreatePeerForElement(open).GetName());
            Assert.Equal("Current, Running, Needs attention", AutomationProperties.GetItemStatus(open));
            Assert.Equal("Terminate Billing", AutomationProperties.GetName(Part<Button>(tile, "PART_Close")));
            Assert.Equal("Save the layout of Billing", AutomationProperties.GetName(Part<Button>(tile, "PART_Save")));

            tile.HasAttention = false;
            Assert.Equal("Current, Running", AutomationProperties.GetItemStatus(open));
            AutomationProperties.SetName(tile, "Payments");
            Assert.Equal("Open Payments", AutomationProperties.GetName(open));
        });

    /// <summary>
    /// The close and save actions are focusable whenever they exist; the tile
    /// has to open to show them when the keyboard arrives, not only the pointer.
    /// </summary>
    [Fact]
    public Task Rail_tile_opens_when_the_keyboard_reaches_its_actions() =>
        RunHeadlessAsync(window =>
        {
            window.Classes.Add("motion-disabled");
            var tile = new WorkspaceRailTile { Accent = "#2B62C4", IsRunning = true, CanClose = true };
            Show(window, tile);

            var surface = Part<Border>(tile, "PART_Surface");
            var resting = surface.Bounds.Width;
            var close = Part<Button>(tile, "PART_Close");

            Assert.True(close.Focus(NavigationMethod.Tab));
            window.UpdateLayout();

            Assert.True(surface.Bounds.Width > resting, "Focusing the close action left it clipped out of sight.");
            Assert.True(close.IsHitTestVisible);
            Assert.Equal(new Thickness(2), Part<Border>(close, "PART_Surface").BorderThickness);
            Assert.Equal(1, Part<ContentPresenter>(Part<Button>(tile, "PART_Open"), "PART_Mark").Opacity);
        });

    /// <summary>
    /// A click focuses the Open button as well, and switching workspace does
    /// not move focus away. A tile that opened on that focus stayed widened
    /// over the canvas, Terminate live, after the pointer had left.
    /// </summary>
    [Fact]
    public Task Rail_tile_stays_closed_when_a_click_focuses_it() =>
        RunHeadlessAsync(window =>
        {
            window.Classes.Add("motion-disabled");
            var tile = new WorkspaceRailTile { Accent = "#2B62C4", IsRunning = true, CanClose = true, CanSave = true };
            var elsewhere = new Button { Content = "Canvas" };
            Show(window, new StackPanel { Children = { tile, elsewhere } });

            var surface = Part<Border>(tile, "PART_Surface");
            var resting = surface.Bounds.Width;
            var open = Part<Button>(tile, "PART_Open");
            var close = Part<Button>(tile, "PART_Close");

            Assert.True(open.Focus(NavigationMethod.Pointer));
            window.UpdateLayout();
            Assert.Equal(resting, surface.Bounds.Width);
            Assert.False(close.IsHitTestVisible);
            Assert.Equal(0, surface.BoxShadow.Count);

            // The keyboard opens it, and walking between its actions keeps it
            // open; leaving it closes it again.
            Assert.True(open.Focus(NavigationMethod.Tab));
            Assert.True(close.Focus(NavigationMethod.Tab));
            window.UpdateLayout();
            Assert.True(surface.Bounds.Width > resting);
            Assert.True(close.IsHitTestVisible);

            Assert.True(elsewhere.Focus(NavigationMethod.Tab));
            window.UpdateLayout();
            Assert.Equal(resting, surface.Bounds.Width);
        });

    [Fact]
    public Task Reduce_motion_leaves_the_agent_glow_as_a_still_outline() =>
        RunHeadlessAsync(window =>
        {
            window.Classes.Add("motion-disabled");
            var panel = new PanelChrome { Title = "Terminal", IsAgentActive = true, Content = new Border() };
            Show(window, panel);

            var glow = panel.GetVisualDescendants().OfType<Border>().Single(border => border.Classes.Contains("PanelAgentGlow"));
            Assert.True(glow.IsEffectivelyVisible);
            Assert.Equal(Brushes.Transparent, glow.Background);
            Assert.Equal(0, glow.BoxShadow.Count);
            Assert.Equal(new Thickness(2), glow.BorderThickness);
            Assert.Equal(1, glow.Opacity);
        });

    /// <summary>The Quick Terminal draws the glow over a window, not a panel.</summary>
    [Fact]
    public Task Reduce_motion_leaves_the_window_glow_as_a_still_outline() =>
        RunHeadlessAsync(window =>
        {
            var glow = new Border { Classes = { "PanelAgentGlow", "WindowGlow" }, Background = Brushes.Transparent };
            Show(window, glow);
            Assert.True(glow.BoxShadow.Count > 0);
            Assert.Equal(new Thickness(1), glow.BorderThickness);

            window.Classes.Add("motion-disabled");
            window.UpdateLayout();
            Assert.Equal(0, glow.BoxShadow.Count);
            Assert.Equal(new Thickness(2), glow.BorderThickness);
        });

    [Fact]
    public Task Reduce_motion_removes_the_rail_tile_transitions() =>
        RunHeadlessAsync(window =>
        {
            var tile = new WorkspaceRailTile { Accent = "#2B62C4" };
            Show(window, tile);
            // The state a tile opens in arrives without a transition; its
            // movements start once it has settled after loading.
            Dispatcher.UIThread.RunJobs();
            Assert.NotNull(Part<Border>(tile, "PART_Surface").Transitions);

            window.Classes.Add("motion-disabled");
            window.UpdateLayout();

            foreach (var name in new[] { "PART_Surface", "PART_Wash", "PART_Ring" })
            {
                Assert.True(
                    Part<Border>(tile, name).Transitions is null or { Count: 0 },
                    $"{name} still animates with Reduce Motion on.");
            }
        });

    [Fact]
    public Task Selection_is_the_accent_while_the_list_has_focus_and_gray_otherwise() =>
        RunHeadlessAsync(window =>
        {
            // Distinct from the text colour, so the text visibly has to change.
            window.Resources["ShellAccentForegroundBrush"] = new SolidColorBrush(Colors.Magenta);
            var list = new ListBox { ItemsSource = new[] { "One", "Two" }, SelectedIndex = 0 };
            var other = new Button { Content = "Elsewhere" };
            Show(window, new StackPanel { Children = { list, other } });

            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            var presenter = Part<ContentPresenter>(row, "PART_ContentPresenter");
            var accent = Brush(window, "ShellAccentFillBrush");
            var gray = Brush(window, "ShellUnemphasizedSelectionBrush");

            Assert.True(other.Focus());
            window.UpdateLayout();
            Assert.Equal(gray, Color(presenter.Background));

            Assert.True(row.Focus(NavigationMethod.Tab));
            window.UpdateLayout();
            Assert.Equal(accent, Color(presenter.Background));
            var text = row.GetVisualDescendants().OfType<TextBlock>().First();
            Assert.Equal(Brush(window, "ShellAccentForegroundBrush"), Color(text.Foreground));
        });

    /// <summary>
    /// A list that draws its own selected row — diff lines, log lines — gets
    /// neither the accent fill nor the accent's text colour. Text measured
    /// against an accent the row never shows was white on a near-white diff
    /// tint.
    /// </summary>
    [Fact]
    public Task A_list_that_draws_its_own_selection_keeps_its_text_colour() =>
        RunHeadlessAsync(window =>
        {
            // A foreground no text in the window draws otherwise, so a row that
            // took it cannot pass for one that kept its own colour.
            window.Resources["ShellAccentForegroundBrush"] = new SolidColorBrush(Colors.Magenta);
            var list = new ListBox { Classes = { "OwnSelection" }, ItemsSource = new[] { "+ added", "- removed" } };
            Show(window, list);

            var row = Assert.IsType<ListBoxItem>(list.ContainerFromIndex(0));
            var text = row.GetVisualDescendants().OfType<TextBlock>().First();
            var resting = Color(text.Foreground);

            list.SelectedIndex = 0;
            Assert.True(row.Focus(NavigationMethod.Tab));
            window.UpdateLayout();

            Assert.Equal(resting, Color(text.Foreground));
            Assert.NotEqual(Colors.Magenta, Color(text.Foreground));
            Assert.NotEqual(
                Brush(window, "ShellAccentBrush"),
                Color(Part<ContentPresenter>(row, "PART_ContentPresenter").Background));
        });

    [Fact]
    public Task A_tree_selection_is_a_gray_step_apart_from_the_pointer_wash() =>
        RunHeadlessAsync(window =>
        {
            var tree = new TreeView { ItemsSource = new[] { "main", "release" }, SelectedItem = "main" };
            Show(window, tree);

            var row = Assert.IsType<TreeViewItem>(tree.ContainerFromIndex(0));
            var root = Part<Border>(row, "PART_LayoutRoot");
            Assert.Equal(Brush(window, "ShellSurfaceHoverBrush"), Color(root.Background));
            Assert.NotEqual(Brush(window, "ShellSidebarSelectionBrush"), Color(root.Background));
        });

    /// <summary>
    /// A Mac table: no ruled grid, alternate rows banded, and the selection
    /// drawn as a list's is — the unemphasized gray until the table has focus,
    /// then the platform's selected-content colour.
    /// </summary>
    [Fact]
    public Task A_data_table_bands_its_rows_and_selects_like_a_list() =>
        RunHeadlessAsync(window =>
        {
            window.Resources["ShellSelectedContentForegroundBrush"] = new SolidColorBrush(Colors.Magenta);
            var grid = new DataGrid
            {
                Classes = { "DatabaseGrid" },
                AutoGenerateColumns = true,
                Height = 300,
                ItemsSource = new[]
                {
                    new TableRow("alpha"), new TableRow("beta"), new TableRow("gamma"), new TableRow("delta"),
                },
            };
            var other = new Button { Content = "Elsewhere" };
            Show(window, new StackPanel { Children = { other, grid } });

            Assert.Equal(DataGridGridLinesVisibility.None, grid.GridLinesVisibility);
            var rows = grid.GetVisualDescendants().OfType<DataGridRow>().OrderBy(row => row.Index).ToArray();
            Assert.True(rows.Length >= 4, $"Only {rows.Length} rows were realised.");
            var band = Brush(window, "ShellSidebarSelectionBrush");
            Assert.NotEqual(band, Color(rows[0].Background));
            Assert.Equal(band, Color(rows[1].Background));
            Assert.NotEqual(band, Color(rows[2].Background));
            Assert.Equal(band, Color(rows[3].Background));

            grid.SelectedIndex = 0;
            Assert.True(other.Focus());
            window.UpdateLayout();
            var selection = rows[0].GetVisualDescendants()
                .OfType<Avalonia.Controls.Shapes.Rectangle>()
                .First(rectangle => rectangle.Name == "BackgroundRectangle");
            Assert.Equal(Brush(window, "ShellGridSelectionBrush"), Color(selection.Fill));

            Assert.True(grid.Focus(NavigationMethod.Tab));
            window.UpdateLayout();
            Assert.Equal(Brush(window, "ShellSelectedContentBrush"), Color(selection.Fill));
            Assert.All(
                rows[0].GetVisualDescendants().OfType<TextBlock>(),
                text => Assert.Equal(Brush(window, "ShellSelectedContentForegroundBrush"), Color(text.Foreground)));
        });

    [Fact]
    public Task The_current_settings_page_is_drawn_apart_from_the_pointer() =>
        RunHeadlessAsync(window =>
        {
            Show(window, new Button { Content = "General", Classes = { "NavButton", "active" } });
            Assert.NotEqual(
                Brush(window, "ShellSidebarSelectionBrush"),
                Color(((Button)window.Content!).Background));
            Assert.Equal(
                Brush(window, "ShellSurfaceHoverBrush"),
                Color(((Button)window.Content!).Background));
        });

    [Fact]
    public Task An_off_switch_has_an_edge_and_a_gray_track() =>
        RunHeadlessAsync(window =>
        {
            var toggle = new ToggleSwitch { IsChecked = false };
            Show(window, toggle);

            var track = Part<Border>(toggle, "SwitchTrack");
            Assert.Equal(new Thickness(1), track.BorderThickness);
            Assert.Equal(Brush(window, "ShellSurfaceHoverBrush"), Color(track.Background));
            Assert.NotEqual(Brush(window, "ShellControlSurfaceBrush"), Color(track.Background));
            Assert.True(Part<Border>(toggle, "SwitchKnob").BoxShadow.Count > 0);
        });

    [Fact]
    public Task Segment_corners_are_concentric_with_the_track() =>
        RunHeadlessAsync(window =>
        {
            var segmented = new SegmentedControl
            {
                Items = { new RadioButton { Content = "Data" }, new RadioButton { Content = "Structure" } },
                SelectedIndex = 0,
            };
            Show(window, segmented);
            window.UpdateLayout();

            var track = segmented.GetVisualDescendants().OfType<Border>().First();
            var segment = Part<Border>(Assert.IsType<RadioButton>(segmented.ContainerFromIndex(0)), "SegmentRoot");
            var inset = track.Padding.Top + track.BorderThickness.Top;
            Assert.Equal(track.CornerRadius.TopLeft - inset, segment.CornerRadius.TopLeft, 3);
        });

    /// <summary>
    /// A value picker's segments are declared before its data arrives, and the
    /// control chooses its first segment on its own meanwhile. Bound by index,
    /// the stored value still wins, and a chosen segment writes it back.
    /// </summary>
    [Fact]
    public Task A_bound_permission_picker_shows_the_stored_value_and_writes_the_chosen_one() =>
        RunHeadlessAsync(window =>
        {
            var capability = new Asura.App.ViewModels.SavedScreenAgentPolicyEditorViewModel.CapabilityEditorViewModel(
                Asura.Core.AgentCapability.TerminalRead,
                Asura.Core.AgentPermission.Auto,
                [
                    new(Asura.Core.AgentPermission.Off),
                    new(Asura.Core.AgentPermission.Ask),
                    new(Asura.Core.AgentPermission.Auto),
                ]);
            var off = new RadioButton { Content = "Off" };
            var segmented = new SegmentedControl
            {
                Items = { off, new RadioButton { Content = "Ask" }, new RadioButton { Content = "Auto" } },
                [!SelectingItemsControl.SelectedIndexProperty] = new Avalonia.Data.Binding(nameof(capability.SelectedOptionIndex))
                {
                    Mode = Avalonia.Data.BindingMode.TwoWay,
                },
            };
            Show(window, segmented);
            segmented.DataContext = capability;

            Assert.Equal(2, segmented.SelectedIndex);
            Assert.Equal(Asura.Core.AgentPermission.Auto, capability.SelectedPermission);

            off.IsChecked = true;
            Assert.Equal(Asura.Core.AgentPermission.Off, capability.SelectedPermission);
        });

    /// <summary>
    /// A two-segment choice bound to a flag: the second segment is true, and
    /// a selection that is neither segment leaves the flag alone.
    /// </summary>
    [Fact]
    public void A_flag_maps_to_the_second_segment()
    {
        var converter = SegmentedControl.SecondWhenTrue;
        var culture = System.Globalization.CultureInfo.InvariantCulture;

        Assert.Equal(1, converter.Convert(true, typeof(int), null, culture));
        Assert.Equal(0, converter.Convert(false, typeof(int), null, culture));
        Assert.Equal(true, converter.ConvertBack(1, typeof(bool), null, culture));
        Assert.Equal(false, converter.ConvertBack(0, typeof(bool), null, culture));
        Assert.Same(Avalonia.Data.BindingOperations.DoNothing, converter.ConvertBack(-1, typeof(bool), null, culture));
    }

    [Fact]
    public Task A_segmented_control_is_one_choice_of_radio_segments() =>
        RunHeadlessAsync(window =>
        {
            var segmented = new SegmentedControl { ItemsSource = new[] { "Logs", "Inspect", "Files" } };
            AutomationProperties.SetName(segmented, "Container view");
            Show(window, segmented);

            var segments = Enumerable.Range(0, 3)
                .Select(index => Assert.IsType<RadioButton>(segmented.ContainerFromIndex(index)))
                .ToArray();
            Assert.All(segments, segment => Assert.Contains("Segment", segment.Classes, StringComparer.Ordinal));
            Assert.Equal(0, segmented.SelectedIndex);
            Assert.True(segments[0].IsChecked);

            segments[2].IsChecked = true;
            Assert.Equal(2, segmented.SelectedIndex);
            Assert.False(segments[0].IsChecked);

            segmented.SelectedIndex = 1;
            Assert.True(segments[1].IsChecked);
            Assert.False(segments[2].IsChecked);

            var peer = ControlAutomationPeer.CreatePeerForElement(segmented);
            Assert.Equal(AutomationControlType.Group, peer.GetAutomationControlType());
            Assert.Equal("Container view", peer.GetName());
            Assert.Equal(AutomationControlType.RadioButton, ControlAutomationPeer.CreatePeerForElement(segments[1]).GetAutomationControlType());
        });

    /// <summary>
    /// A page that holds a segmented control opens at its top: choosing a
    /// segment does not bring the strip into view in the page's scroller.
    /// </summary>
    [Fact]
    public Task A_selection_does_not_scroll_the_page_that_holds_the_strip() =>
        RunHeadlessAsync(window =>
        {
            var segmented = new SegmentedControl
            {
                Items = { new RadioButton { Content = "Compact" }, new RadioButton { Content = "Normal" } },
                SelectedIndex = 1,
            };
            var page = new ScrollViewer
            {
                Height = 200,
                Content = new StackPanel { Children = { new Border { Height = 1000 }, segmented } },
            };
            Show(window, page);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(0, page.Offset.Y);
        });

    /// <summary>
    /// Equal shares while the widest segment fits in one; short of that, each
    /// segment keeps its own label and only the rest is shared.
    /// </summary>
    [Fact]
    public void Segments_share_the_width_evenly_only_when_every_label_fits()
    {
        Assert.Equal([150d, 150d], SegmentStripPanel.SegmentWidths([100, 140], 300));
        Assert.Equal([110d, 170d], SegmentStripPanel.SegmentWidths([100, 170], 280));
        Assert.Equal([50d, 100d], SegmentStripPanel.SegmentWidths([100, 200], 150));
    }

    /// <summary>
    /// Short of room for every label at its comfortable padding, the segments
    /// give up the padding they can spare, equally, and only past that their
    /// labels' width, in proportion.
    /// </summary>
    [Fact]
    public void Squeezed_segments_give_up_padding_before_their_labels()
    {
        Assert.Equal([90d, 190d], SegmentStripPanel.SegmentWidths([100, 200], 280, [16, 16]));
        Assert.Equal([50d, 100d], SegmentStripPanel.SegmentWidths([116, 216], 150, [16, 16]));
    }

    /// <summary>
    /// Five tabs in a strip narrower than their padded widths keep their
    /// whole labels while the padding can pay for the difference.
    /// </summary>
    [Fact]
    public Task A_squeezed_strip_keeps_every_label_whole_while_its_padding_can_give() =>
        RunHeadlessAsync(window =>
        {
            var segmented = new SegmentedControl
            {
                ItemsSource = new[] { "Overview", "Manifest", "Logs", "Ports", "Actions" },
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            };
            Show(window, segmented);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            // With room to spare the strip is five equal shares; its natural
            // width is the five segments' own, inside the track.
            var strip = segmented.GetVisualDescendants().OfType<SegmentStripPanel>().Single();
            var natural = strip.Children.Sum(segment => segment.DesiredSize.Width)
                + segmented.Bounds.Width - strip.Bounds.Width;
            var labels = segmented.GetVisualDescendants().OfType<TextBlock>().ToArray();
            Assert.Equal(5, labels.Length);
            var wanted = labels.Select(label => label.DesiredSize.Width).ToArray();
            // The room a label is given is its presenter's, inside the padding.
            double[] Room() => [.. labels.Select(label => Assert.IsAssignableFrom<Visual>(label.GetVisualParent()).Bounds.Width)];

            // Each of the five can spare its padding down to the minimum on both sides.
            var spare = segmented.GetVisualDescendants().OfType<YieldingInset>()
                .Sum(inset => YieldingInset.Slack(inset.Padding));
            Assert.True(spare > 0);
            segmented.Width = natural - spare;
            window.UpdateLayout();

            Assert.All(Room().Zip(wanted), pair => Assert.True(pair.First >= pair.Second - 0.01));

            segmented.Width = natural - spare - 40;
            window.UpdateLayout();

            Assert.All(Room().Zip(wanted), pair => Assert.True(pair.First < pair.Second));
        });

    /// <summary>
    /// In a settings row a strip whose labels are wider than the row stands
    /// its segments one under another, each label whole, and goes back to one
    /// line when the row has the width again.
    /// </summary>
    [Fact]
    public Task A_strip_in_a_settings_row_stacks_when_its_labels_do_not_fit() =>
        RunHeadlessAsync(window =>
        {
            var segmented = new SegmentedControl
            {
                ItemsSource = new[] { "Kompakt", "Normal", "Geräumig" },
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            };
            Show(window, new SettingRow { Label = "Density", Content = segmented });
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();
            var strip = segmented.GetVisualDescendants().OfType<SegmentStripPanel>().Single();
            Assert.True(strip.StacksWhenShort);
            var segments = strip.Children.ToArray();
            Assert.All(segments, segment => Assert.Equal(segments[0].Bounds.Y, segment.Bounds.Y));
            var labels = segmented.GetVisualDescendants().OfType<TextBlock>().ToArray();

            // Narrower than the three labels at their least padding.
            segmented.Width = labels.Sum(label => label.DesiredSize.Width);
            window.UpdateLayout();

            Assert.True(segments[1].Bounds.Y >= segments[0].Bounds.Bottom);
            Assert.True(segments[2].Bounds.Y >= segments[1].Bounds.Bottom);
            Assert.All(labels, label => Assert.DoesNotContain(label.TextLayout.TextLines, line => line.HasCollapsed));

            segmented.Width = double.NaN;
            window.UpdateLayout();

            Assert.All(segments, segment => Assert.Equal(segments[0].Bounds.Y, segment.Bounds.Y));
        });

    /// <summary>
    /// A heading keeps its links at the trailing end of its line while both
    /// fit, and puts them on the next line from the leading edge when they
    /// do not.
    /// </summary>
    [Fact]
    public Task A_heading_puts_its_links_on_the_next_line_when_the_row_is_too_short() =>
        RunHeadlessAsync(window =>
        {
            var heading = new TextBlock { Text = "Saved connections" };
            var links = new TextBlock { Text = "Manage Connections…" };
            var row = new SplitRow { Spacing = 12, LineSpacing = 4, Children = { heading, links } };
            var host = new Border
            {
                Width = 600,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                Child = row,
            };
            Show(window, host);
            Dispatcher.UIThread.RunJobs();
            window.UpdateLayout();

            Assert.Equal(0, links.Bounds.Y);
            Assert.Equal(600, links.Bounds.Right, 3);

            host.Width = heading.DesiredSize.Width + links.DesiredSize.Width;
            window.UpdateLayout();

            Assert.Equal(0, links.Bounds.X);
            Assert.Equal(heading.Bounds.Bottom + 4, links.Bounds.Y, 3);
            Assert.Equal(heading.DesiredSize.Height + 4 + links.DesiredSize.Height, row.Bounds.Height, 3);
        });

    /// <summary>
    /// Text that may wrap keeps its button beside it while it has the room it
    /// asked for, and gives up the line only below that.
    /// </summary>
    [Fact]
    public Task Text_with_room_to_wrap_keeps_its_button_beside_it() =>
        RunHeadlessAsync(window =>
        {
            var text = new TextBlock { Text = "KeePassXC file, unlocks when used", TextWrapping = TextWrapping.Wrap };
            var button = new Border { Width = 80, Height = 20 };
            var row = new SplitRow { Spacing = 10, LineSpacing = 4, LeadingRoom = 100, Children = { text, button } };
            var host = new Border
            {
                Width = 190,
                HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
                VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
                Child = row,
            };
            Show(window, host);
            window.UpdateLayout();

            Assert.Equal(new Rect(0, 0, 100, row.Bounds.Height), text.Bounds);
            Assert.Equal(190, button.Bounds.Right, 3);
            Assert.True(text.DesiredSize.Height > text.FontSize * 2, "The text wraps beside the button.");

            host.Width = 189;
            window.UpdateLayout();

            Assert.Equal(0, button.Bounds.X);
            Assert.Equal(text.Bounds.Bottom + 4, button.Bounds.Y, 3);
        });

    [Fact]
    public Task Arrow_keys_move_the_segment_and_skip_disabled_ones() =>
        RunHeadlessAsync(window =>
        {
            var segmented = new SegmentedControl
            {
                Items =
                {
                    new RadioButton { Content = "One" },
                    new RadioButton { Content = "Two", IsEnabled = false },
                    new RadioButton { Content = "Three" },
                },
                SelectedIndex = 0,
            };
            Show(window, segmented);
            var first = Assert.IsType<RadioButton>(segmented.ContainerFromIndex(0));
            Assert.True(first.Focus(NavigationMethod.Tab));

            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            Assert.Equal(2, segmented.SelectedIndex);
            Assert.True(segmented.ContainerFromIndex(2)!.IsFocused);

            window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
            Assert.Equal(0, segmented.SelectedIndex);
        });

    [Fact]
    public Task A_search_field_clears_with_its_button_or_escape() =>
        RunHeadlessAsync(window =>
        {
            var search = new SearchField { PlaceholderText = "Filter connections" };
            Show(window, search);
            var clear = search.GetVisualDescendants().OfType<Button>().Single(button => button.Classes.Contains("SearchFieldClear"));
            Assert.False(clear.IsVisible);
            Assert.Contains(search.GetVisualDescendants(), visual => visual.Classes.Contains("SearchFieldGlyph"));
            Assert.Equal("Filter connections", ControlAutomationPeer.CreatePeerForElement(search).GetName());

            search.Text = "prod";
            Assert.True(clear.IsVisible);
            Assert.False(clear.IsTabStop);
            clear.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
            Assert.True(string.IsNullOrEmpty(search.Text));

            search.Text = "stage";
            Assert.True(search.Focus());
            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.True(string.IsNullOrEmpty(search.Text));
        });

    [Fact]
    public Task An_empty_search_field_lets_escape_through() =>
        RunHeadlessAsync(window =>
        {
            var search = new SearchField();
            var escapes = 0;
            window.KeyDown += (_, args) =>
            {
                if (args.Key == Key.Escape)
                {
                    escapes++;
                }
            };
            Show(window, search);
            Assert.True(search.Focus());

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Equal(1, escapes);
        });

    /// <summary>
    /// A dialog cancels on a tunnelled Escape, which reaches the window before
    /// the field. Asking the field first lets the first Escape clear the search
    /// and the second close the sheet.
    /// </summary>
    [Fact]
    public Task A_dialog_leaves_the_first_escape_to_a_search_field_with_text() =>
        RunHeadlessAsync(window =>
        {
            var search = new SearchField { Text = "stage" };
            var cancels = 0;
            window.AddHandler(
                InputElement.KeyDownEvent,
                (_, args) =>
                {
                    if (args.Key == Key.Escape && !SearchField.ClaimsEscape(args))
                    {
                        cancels++;
                        args.Handled = true;
                    }
                },
                Avalonia.Interactivity.RoutingStrategies.Tunnel);
            Show(window, search);
            Assert.True(search.Focus());

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.True(string.IsNullOrEmpty(search.Text));
            Assert.Equal(0, cancels);

            window.KeyPressQwerty(PhysicalKey.Escape, RawInputModifiers.None);
            Assert.Equal(1, cancels);
        });

    private sealed record TableRow(string Name);

    private static T Part<T>(Visual owner, string name)
        where T : Control =>
        owner.GetVisualDescendants().OfType<T>().First(control => control.Name == name);

    private static Color Brush(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out var value), $"{key} is not published.");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }

    private static Color? Color(IBrush? brush) => (brush as ISolidColorBrush)?.Color;

    private static void Show(Window window, Control content)
    {
        window.Content = content;
        window.Show();
        window.UpdateLayout();
    }

    private static async Task RunHeadlessAsync(Action<Window> assertion)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var session = HeadlessSessions.StartNew(typeof(SqlEditorHeadlessApplication));
        try
        {
            var completed = await session.Dispatch(
                () =>
                {
                    var window = new Window { Width = 600, Height = 400 };
                    try
                    {
                        assertion(window);
                    }
                    finally
                    {
                        window.Close();
                    }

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
