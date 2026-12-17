using Asura.App.ViewModels;
using Asura.Core.Vocabulary;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Threading;
using FluentIcons.Common;

namespace Asura.App.Controls;

/// <summary>
/// One workspace in the shell's rail.
///
/// The rail has to answer three different questions at a glance — which
/// workspace am I in, which others are running, and which is asking for me —
/// and it used to answer them with one background colour and two identical grey
/// outlines. Every tile looked equally lit, so the only way to tell where you
/// were was to read the canvas.
///
/// So the tile says it in colour instead. The one you are in wears its own
/// colour whole; the others are strongly desaturated and come back to full
/// colour under the pointer, which makes hovering the rail a way of reading it.
/// A workspace that is running but not in front is outlined in its own accent,
/// so "alive" and "in front" are two different marks rather than two shades of
/// the same one. The colours are the workspace's own, computed here, because a
/// desaturated variant of an arbitrary accent is not something a style sheet
/// can express and not something a view model should be inventing.
/// </summary>
internal sealed class WorkspaceRailTile : TemplatedControl
{
    public static readonly StyledProperty<string?> AccentProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, string?>(nameof(Accent));

    public static readonly StyledProperty<Symbol> IconProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, Symbol>(nameof(Icon), Symbol.Window);

    public static readonly StyledProperty<bool> IsRunningProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(IsRunning));

    public static readonly StyledProperty<bool> IsCurrentProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(IsCurrent));

    public static readonly StyledProperty<bool> IsIsolatedProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(IsIsolated));

    public static readonly StyledProperty<ActivitySummary> LiveActivityProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, ActivitySummary>(nameof(LiveActivity));

    public static readonly StyledProperty<bool> HasAttentionProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(HasAttention));

    public static readonly StyledProperty<bool> HasAgentActivityProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(HasAgentActivity));

    /// <summary>
    /// Whether this tile offers to end the workspace. False for the one that
    /// always exists — it has nowhere to go — and false for anything not
    /// running, which has nothing to end.
    /// </summary>
    public static readonly StyledProperty<bool> CanCloseProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(CanClose));

    public static readonly StyledProperty<bool> CanSaveProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(CanSave));

    public bool CanSave
    {
        get => GetValue(CanSaveProperty);
        set => SetValue(CanSaveProperty, value);
    }

    public event EventHandler<RoutedEventArgs>? SaveRequested;

    /// <summary>
    /// Which way the tile grows when it opens its close action. It overflows the
    /// rail rather than widening it, so it has to grow away from the window
    /// edge the rail is docked against.
    /// </summary>
    public static readonly StyledProperty<bool> ExpandsLeftProperty =
        AvaloniaProperty.Register<WorkspaceRailTile, bool>(nameof(ExpandsLeft));

    public static readonly DirectProperty<WorkspaceRailTile, IBrush?> AccentBrushProperty =
        AvaloniaProperty.RegisterDirect<WorkspaceRailTile, IBrush?>(
            nameof(AccentBrush),
            tile => tile.AccentBrush);

    public static readonly DirectProperty<WorkspaceRailTile, IBrush?> RestingBrushProperty =
        AvaloniaProperty.RegisterDirect<WorkspaceRailTile, IBrush?>(
            nameof(RestingBrush),
            tile => tile.RestingBrush);

    public static readonly DirectProperty<WorkspaceRailTile, IBrush?> MarkBrushProperty =
        AvaloniaProperty.RegisterDirect<WorkspaceRailTile, IBrush?>(
            nameof(MarkBrush),
            tile => tile.MarkBrush);

    private IBrush? _accentBrush;
    private IBrush? _restingBrush;
    private IBrush? _markBrush;
    private Button? _open;
    private Button? _close;
    private Button? _save;

    static WorkspaceRailTile()
    {
        AccentProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshBrushes());
        IsRunningProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshStateClasses());
        IsCurrentProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshStateClasses());
        LiveActivityProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshAutomation());
        HasAttentionProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshStateClasses());
        HasAgentActivityProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshAutomation());
        IsIsolatedProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshAutomation());
        // Both use sites name the tile after its workspace, and that is the
        // name every action inside it has to carry as well.
        AutomationProperties.NameProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshAutomation());
        CanCloseProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshStateClasses());
        CanSaveProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshStateClasses());
        ExpandsLeftProperty.Changed.AddClassHandler<WorkspaceRailTile>(
            (tile, _) => tile.RefreshStateClasses());
    }

    public WorkspaceRailTile()
    {
        RefreshBrushes();
        RefreshStateClasses();
        AddHandler(GotFocusEvent, OnActionGotFocus);
        AddHandler(LostFocusEvent, OnActionLostFocus);
    }

    /// <summary>Asked for when the tile is clicked.</summary>
    public event EventHandler<RoutedEventArgs>? OpenRequested;

    /// <summary>Asked for when the tile's close action is clicked.</summary>
    public event EventHandler<RoutedEventArgs>? CloseRequested;

    /// <summary>The workspace's own colour, as the hex the definition stores.</summary>
    public string? Accent
    {
        get => GetValue(AccentProperty);
        set => SetValue(AccentProperty, value);
    }

    public Symbol Icon
    {
        get => GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    public bool IsRunning
    {
        get => GetValue(IsRunningProperty);
        set => SetValue(IsRunningProperty, value);
    }

    public bool IsCurrent
    {
        get => GetValue(IsCurrentProperty);
        set => SetValue(IsCurrentProperty, value);
    }

    public bool IsIsolated
    {
        get => GetValue(IsIsolatedProperty);
        set => SetValue(IsIsolatedProperty, value);
    }

    public bool HasAgentActivity
    {
        get => GetValue(HasAgentActivityProperty);
        set => SetValue(HasAgentActivityProperty, value);
    }

    public ActivitySummary LiveActivity
    {
        get => GetValue(LiveActivityProperty);
        set => SetValue(LiveActivityProperty, value);
    }

    public bool HasAttention
    {
        get => GetValue(HasAttentionProperty);
        set => SetValue(HasAttentionProperty, value);
    }

    public bool CanClose
    {
        get => GetValue(CanCloseProperty);
        set => SetValue(CanCloseProperty, value);
    }

    public bool ExpandsLeft
    {
        get => GetValue(ExpandsLeftProperty);
        set => SetValue(ExpandsLeftProperty, value);
    }

    /// <summary>The workspace's colour at full strength.</summary>
    public IBrush? AccentBrush
    {
        get => _accentBrush;
        private set => SetAndRaise(AccentBrushProperty, ref _accentBrush, value);
    }

    /// <summary>The same colour with most of the saturation taken out of it.</summary>
    public IBrush? RestingBrush
    {
        get => _restingBrush;
        private set => SetAndRaise(RestingBrushProperty, ref _restingBrush, value);
    }

    /// <summary>
    /// What the icon is drawn in. Measured against the workspace's own colour
    /// rather than taken from the shell's accent pair: the tile is filled with a
    /// colour the theme knows nothing about, so only the tile can say whether
    /// ink or paper reads on it.
    /// </summary>
    public IBrush? MarkBrush
    {
        get => _markBrush;
        private set => SetAndRaise(MarkBrushProperty, ref _markBrush, value);
    }

    /// <summary>
    /// The tile's state in words: what its colour, ring and dot draw. A screen
    /// reader hears this where a sighted user reads saturation.
    /// </summary>
    public string StatusDescription
    {
        get
        {
            var parts = new List<string>(5);
            if (IsCurrent)
            {
                parts.Add(WorkspacesText.RailStatusCurrent);
            }

            if (IsRunning)
            {
                parts.Add(WorkspacesText.RailStatusRunning);
            }

            if (HasAttention)
            {
                parts.Add(CommonText.NeedsAttention);
            }

            if (HasAgentActivity)
            {
                parts.Add(WorkspacesText.RailStatusAgentWorking);
            }

            if (IsIsolated)
            {
                parts.Add(WorkspacesText.RailStatusIsolated);
            }

            if (LiveActivity.Mark != ActivityMark.None)
            {
                parts.Add(LiveActivity.Description);
            }

            return ListText.Join(parts);
        }
    }

    /// <summary>
    /// The tile's state changes are drawn as movements, but the state it
    /// opens in is not a change: a rail that faded its current tile in every
    /// time a window opened showed, for the first moments, no current tile at
    /// all — which is what a capture taken then recorded. The transitions
    /// apply only once the tile has settled.
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        Dispatcher.UIThread.Post(
            () => PseudoClasses.Set(":settled", true),
            DispatcherPriority.Background);
    }

    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        PseudoClasses.Set(":settled", false);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _open?.Click -= OnOpenClick;
        _close?.Click -= OnCloseClick;
        _save?.Click -= OnSaveClick;

        _open = e.NameScope.Find<Button>("PART_Open");
        _close = e.NameScope.Find<Button>("PART_Close");
        _save = e.NameScope.Find<Button>("PART_Save");

        _open?.Click += OnOpenClick;
        _close?.Click += OnCloseClick;
        _save?.Click += OnSaveClick;
        RefreshAutomation();
    }

    /// <summary>
    /// How much of the colour survives in a resting tile. Enough that a red
    /// workspace and a green one are still told apart in the rail, far too
    /// little to compete with the one you are actually in.
    /// </summary>
    private const double SurvivingSaturation = 0.22;

    /// <summary>How far a resting tile is dimmed toward the rail behind it.</summary>
    private const double RestingBrightness = 0.66;

    /// <summary>
    /// Opens the tile for the keyboard and not for the pointer. A click focuses
    /// the button it lands on as well, and the workspace switch it starts does
    /// not take focus anywhere else, so a tile that opened on any focus inside
    /// it stayed open over the canvas — shadow, Terminate and all — after the
    /// pointer had left.
    /// </summary>
    private void OnActionGotFocus(object? sender, FocusChangedEventArgs e)
    {
        _ = sender;
        PseudoClasses.Set(
            ":keyboard-focus-within",
            e.NavigationMethod is NavigationMethod.Tab or NavigationMethod.Directional);
    }

    private void OnActionLostFocus(object? sender, FocusChangedEventArgs e)
    {
        _ = sender;
        // Focus moving from one action to the next arrives here first and
        // then as a fresh GotFocus, which sets the class again.
        PseudoClasses.Set(":keyboard-focus-within", false);
    }

    /// <summary>
    /// Shift+F10 and the Menu key open the tile's menu from the keyboard, as
    /// a right-click does with the pointer.
    /// </summary>
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (!e.Handled
            && ContextMenu is { } menu
            && IsContextMenuGesture(e.Key, e.KeyModifiers))
        {
            e.Handled = true;
            menu.Open(this);
            return;
        }

        base.OnKeyDown(e);
    }

    internal static bool IsContextMenuGesture(Key key, KeyModifiers modifiers) =>
        key == Key.Apps
        || (key == Key.F10 && modifiers == KeyModifiers.Shift);

    private void OnOpenClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        e.Handled = true;
        OpenRequested?.Invoke(this, e);
    }

    private void OnCloseClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        e.Handled = true;
        CloseRequested?.Invoke(this, e);
    }

    private void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        _ = sender;
        e.Handled = true;
        SaveRequested?.Invoke(this, e);
    }

    private void RefreshBrushes()
    {
        if (!Color.TryParse(Accent, out var accent))
        {
            AccentBrush = null;
            RestingBrush = null;
            MarkBrush = null;
            return;
        }

        // One ink for both fills, so the icon does not change colour when the
        // tile lights up under the pointer — and measured against both. The
        // resting fill is darker than the full colour, so dark ink that read on
        // a bright tile could sink into the same tile at rest; the resting fill
        // is lifted just enough to keep it.
        var (rest, ink) = RestAndInk(accent);
        AccentBrush = new SolidColorBrush(accent);
        RestingBrush = new SolidColorBrush(rest);
        MarkBrush = new SolidColorBrush(ink);
    }

    /// <summary>The contrast a non-text mark needs against what it sits on.</summary>
    internal const double MarkContrast = 3;

    /// <summary>
    /// The resting fill for a workspace colour and the one ink that reads on
    /// it and on the full colour alike. The ink is whichever of white and
    /// near-black reads better on the full colour, which always clears the
    /// mark standard there; the resting fill then moves away from that ink —
    /// brighter under dark ink, darker under white — until it clears it too.
    /// </summary>
    internal static (Color Resting, Color Ink) RestAndInk(Color accent)
    {
        var ink = Ink(accent);
        var brightness = RestingBrightness;
        var rest = Rest(accent, brightness);
        var step = ink == Colors.White ? -0.02 : 0.02;
        while (EffectiveAppearanceResourceMapper.ContrastRatio(rest, ink) < MarkContrast
               && brightness is > 0.02 and < 1.48)
        {
            brightness += step;
            rest = Rest(accent, brightness);
        }

        return (rest, ink);
    }

    /// <summary>The dark ink a light fill takes.</summary>
    internal static readonly Color DarkInk = Color.FromRgb(0x11, 0x11, 0x11);

    /// <summary>
    /// Ink or paper, whichever has the higher measured contrast with the fill.
    /// A brightness threshold put white on mid-greens and teals, where it
    /// reached barely 2.5:1; measuring keeps every mark above the 3:1 a
    /// non-text element needs.
    /// </summary>
    internal static Color Ink(Color fill) =>
        EffectiveAppearanceResourceMapper.ContrastRatio(fill, Colors.White)
            >= EffectiveAppearanceResourceMapper.ContrastRatio(fill, DarkInk)
            ? Colors.White
            : DarkInk;

    /// <summary>
    /// Pulls a colour toward the grey of its own brightness, then dims it.
    ///
    /// Rec. 709 luma rather than a channel average, so a yellow tile and a blue
    /// one do not both come out as the same middle grey — the point of leaving
    /// any colour at all is that the rail stays readable at rest.
    /// </summary>
    internal static Color Rest(Color accent, double brightness = RestingBrightness)
    {
        var luma = 0.2126 * accent.R + 0.7152 * accent.G + 0.0722 * accent.B;
        return Color.FromRgb(
            Muted(accent.R, luma, brightness),
            Muted(accent.G, luma, brightness),
            Muted(accent.B, luma, brightness));
    }

    private static byte Muted(byte channel, double luma, double brightness) =>
        (byte)Math.Clamp(
            (luma + ((channel - luma) * SurvivingSaturation)) * brightness,
            0,
            255);

    private void RefreshStateClasses()
    {
        PseudoClasses.Set(":running", IsRunning);
        PseudoClasses.Set(":current", IsCurrent);
        PseudoClasses.Set(":attention", HasAttention);
        PseudoClasses.Set(":closable", CanClose);
        PseudoClasses.Set(":saveable", CanSave);
        PseudoClasses.Set(":expandsleft", ExpandsLeft);
        RefreshAutomation();
    }

    /// <summary>
    /// Names each action after the workspace it acts on, and states the tile's
    /// state on the action a screen reader lands on. "Terminate this
    /// workspace", heard out of context in a rail of six, did not say which.
    /// </summary>
    private void RefreshAutomation()
    {
        var name = AutomationProperties.GetName(this);
        var unnamed = string.IsNullOrWhiteSpace(name);
        var status = StatusDescription;
        AutomationProperties.SetItemStatus(this, status);
        if (_open is not null)
        {
            AutomationProperties.SetName(_open, unnamed ? WorkspacesText.RailOpenThisWorkspace : WorkspacesText.RailOpenWorkspace(name!));
            AutomationProperties.SetItemStatus(_open, status);
            ToolTip.SetTip(_open, unnamed ? null : LiveActivity.Describe(name!));
        }

        if (_close is not null)
        {
            AutomationProperties.SetName(_close, unnamed ? WorkspacesText.RailTerminateThisWorkspace : WorkspacesText.RailTerminateWorkspace(name!));
        }

        if (_save is not null)
        {
            AutomationProperties.SetName(_save, unnamed ? WorkspacesText.RailSaveThisWorkspaceLayout : WorkspacesText.RailSaveWorkspaceLayout(name!));
        }
    }
}
