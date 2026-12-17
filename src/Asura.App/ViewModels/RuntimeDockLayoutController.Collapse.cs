using System.Runtime.CompilerServices;
using Asura.Docking;
using Dock.Model.Controls;
using Dock.Model.Core;

namespace Asura.App.ViewModels;

internal sealed partial class RuntimeDockLayoutController
{
    // Dock normalizes visible proportions as panels collapse. Keep the original
    // weights so restoring and durable recovery never inherit those temporary sizes.
    private readonly Dictionary<string, double> _expandedProportions = new(StringComparer.Ordinal);

    // Nested splits have no durable ID. A weak key lets a removed split
    // and its panel graph go away while another panel stays collapsed.
    private readonly ConditionalWeakTable<IProportionalDock, SplitShare> _expandedSplits = [];

    private sealed record SplitShare(double Value);

    internal void RememberExpandedProportions()
    {
        FinishCellMotion();
        foreach (var dockable in EnumerateDockables(Layout))
        {
            if (dockable is IProportionalDock split)
            {
                _expandedSplits.GetValue(split, static branch => new SplitShare(branch.Proportion));
            }
            else if (dockable.Id is { Length: > 0 } id)
            {
                _expandedProportions.TryAdd(id, dockable.Proportion);
            }
        }
    }

    internal void RestoreExpandedProportions()
    {
        // Nothing was collapsed, so there is nothing to put back; repairing
        // here would also end a cell's growth on every change to the panels.
        if (_expandedProportions.Count == 0)
        {
            return;
        }

        ApplyExpandedProportions(Layout);
        _expandedProportions.Clear();
        _expandedSplits.Clear();
        // A panel added while others were collapsed has no remembered share,
        // so the remembered ones no longer fill their split on their own.
        MutateTopology(static () => { });
    }

    private void ApplyExpandedProportions(IRootDock layout)
    {
        // The serializer preserves branch order. Pair the live tree with
        // its current copy, even if panels moved since the first collapse.
        var branches = EnumerateDockables(Layout).OfType<IProportionalDock>();
        foreach (var (source, target) in branches.Zip(EnumerateDockables(layout).OfType<IProportionalDock>()))
        {
            if (_expandedSplits.TryGetValue(source, out var share))
            {
                target.Proportion = share.Value;
                target.CollapsedProportion = share.Value;
            }
        }

        foreach (var dockable in EnumerateDockables(layout))
        {
            if (dockable is not IProportionalDock
                && dockable.Id is { } id
                && _expandedProportions.TryGetValue(id, out var proportion))
            {
                dockable.Proportion = proportion;
                dockable.CollapsedProportion = proportion;
            }
        }
    }

    private string SerializeExpandedLayout()
    {
        var serialized = _serializer.Serialize<IRootDock>(Layout);
        if (_expandedProportions.Count > 0 || _cellMotion is not null)
        {
            var expanded = _serializer.Deserialize<IRootDock>(serialized)
                ?? throw new InvalidOperationException("Could not copy the runtime layout for persistence.");
            ApplyExpandedProportions(expanded);
            SettleCellMotionIn(expanded);
            serialized = _serializer.Serialize<IRootDock>(expanded);
        }

        return DockLayoutPayloadCodec.Encode(serialized);
    }

    internal static bool IsCollapsed(IDockable dockable)
    {
        if (dockable is IDocument { Context: RuntimePanelViewModel panel })
        {
            return panel.IsCollapsed;
        }

        if (dockable is not IDock dock)
        {
            return false;
        }

        var children = (dock.VisibleDockables ?? [])
            .Where(child => child is not IProportionalDockSplitter).ToArray();
        return children.Length == 0 ? dock.IsCollapsable : children.All(IsCollapsed);
    }
}
