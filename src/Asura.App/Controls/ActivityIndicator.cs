using Asura.App.ViewModels;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Shapes;
using Avalonia.Layout;
using Avalonia.Media;
using FluentIcons.Avalonia;
using FluentIcons.Common;

namespace Asura.App.Controls;

/// <summary>
/// A fixed slot for a single source or a rollup. The track and glyphs sit
/// on a small neutral disc so the mark remains legible on any workspace
/// colour. The enclosing button can carry the same description.
/// </summary>
internal sealed class ActivityIndicator : Panel
{
    public static readonly StyledProperty<ActivitySummary> ActivityProperty =
        AvaloniaProperty.Register<ActivityIndicator, ActivitySummary>(nameof(Activity));

    private ContextWindowDonut? _ring;
    private bool _inViewport;

    public ActivityIndicator()
    {
        Width = 16;
        Height = 16;
    }

    public ActivitySummary Activity
    {
        get => GetValue(ActivityProperty);
        set => SetValue(ActivityProperty, value);
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new ActivityPeer(this);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ActivityProperty)
        {
            return;
        }

        var activity = Activity;
        var description = activity.Description;
        AutomationProperties.SetName(this, description);
        ToolTip.SetTip(this, description.Length > 0 ? description : null);
        if (change.GetOldValue<ActivitySummary>().Mark != activity.Mark)
        {
            ShowMark(activity.Mark);
        }

        if (_ring is not null)
        {
            _ring.Percentage = activity.Progress ?? (activity.Animate ? 70 : 100);
            UpdateMotion();
        }
    }

    private void ShowMark(ActivityMark mark)
    {
        Children.Clear();
        _ring = null;
        if (mark == ActivityMark.None)
        {
            return;
        }

        var backing = new Ellipse();
        backing.Bind(Shape.FillProperty, backing.GetResourceObservable("ShellBackgroundBrush"));
        Children.Add(backing);

        if (mark == ActivityMark.Running)
        {
            _ring = new ContextWindowDonut
            {
                Margin = new Thickness(2),
                RenderTransform = new RotateTransform(),
            };
            // Style animations automatically pause on hidden ancestors.
            // A clipped tab is still visible to Avalonia, so pause it too.
            _inViewport = true;
            _ring.EffectiveViewportChanged += (_, args) =>
            {
                _inViewport = args.EffectiveViewport.Intersects(new Rect(Bounds.Size));
                UpdateMotion();
            };
            AutomationProperties.SetAccessibilityView(_ring, AccessibilityView.Raw);
            _ring.Bind(ContextWindowDonut.IndicatorBrushProperty, _ring.GetResourceObservable("ShellInfoBrush"));
            _ring.Bind(ContextWindowDonut.TrackBrushProperty, _ring.GetResourceObservable("ShellBorderBrush"));
            Children.Add(_ring);
            return;
        }

        var (symbol, brush) = mark switch
        {
            ActivityMark.NeedsInput => (Symbol.QuestionCircle, "ShellWarningBrush"),
            ActivityMark.Failed => (Symbol.ErrorCircle, "ShellDangerBrush"),
            ActivityMark.Completed => (Symbol.CheckmarkCircle, "ShellSuccessBrush"),
            ActivityMark.Paused => (Symbol.Pause, "ShellWarningBrush"),
            _ => (Symbol.Circle, "ShellMutedBrush"),
        };
        var glyph = new SymbolIcon
        {
            Symbol = symbol,
            IconVariant = IconVariant.Filled,
            FontSize = mark == ActivityMark.RecentOutput ? 7 : 15,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };
        AutomationProperties.SetAccessibilityView(glyph, AccessibilityView.Raw);
        glyph.Bind(SymbolIcon.ForegroundProperty, glyph.GetResourceObservable(brush));
        Children.Add(glyph);
    }

    private void UpdateMotion() =>
        _ring?.Classes.Set("LiveActivitySpin", _inViewport && Activity is { Animate: true, Progress: null });

    private sealed class ActivityPeer(ActivityIndicator owner) : ControlAutomationPeer(owner)
    {
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.StatusBar;

        protected override bool IsControlElementCore() => owner.Activity.Mark != ActivityMark.None;
    }
}
