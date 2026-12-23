using System.Text.Json;
using Asura.App.ViewModels;
using Asura.Application;
using Asura.Core;

namespace Asura.App.Tests;

public sealed partial class MainWindowRuntimeGraphIntegrationTests
{
    [Fact]
    public async Task OpeningALinkSavesTheNewTabEvenWhenAnExistingPanelCannotBeReopened()
    {
        var store = new PanelMoveRecoveryStore();
        var startup = new ApplicationStartupState();
        startup.Initialize(new ApplicationRunStart("popup-recovery", false,
            new ApplicationRunState(null, true, null, null)));
        var writer = new RuntimeRecoveryWriter(store, startup, TimeProvider.System);
        var factory = new RecordingBrowserRendererViewFactory();
        var (client, _) = CreateSessionClient();
        using var source = CreateViewModel(client, CreateCatalogSnapshot(),
            browserRendererFactory: factory, runtimeRecoveryWriter: writer);
        source.RuntimeRecovery.AssignWindowSlot(0);
        Assert.True(await source.OpenWorkspaceAsync(WorkspaceId));
        var workspace = source.RuntimeWorkspace!;
        var original = workspace.ActiveTab!;
        var browser = Assert.Single(original.Panels.OfType<BrowserRuntimePanelViewModel>());
        var index = original.Panels.IndexOf(browser);
        var local = BrowserAddress.ForLocalFile(Path.GetFullPath("private-draft.html"));
        browser.ApplyBrowserState(new BrowserSessionState(
            local, "Draft", BrowserLoadState.Ready, false, false, 1));
        Assert.True((await writer.FlushAsync(CancellationToken.None)).IsSuccess);
        store.Snapshots.Clear();

        var destination = new BrowserAddress(new Uri("https://docs.example.test/next"));
        var count = workspace.Tabs.Count;
        Assert.Single(factory.Renderers).RaiseNewTabRequested(destination);
        await WaitForAsync(() => workspace.Tabs.Count == count + 1);
        Assert.True((await writer.FlushAsync(CancellationToken.None)).IsSuccess);
        Assert.Same(browser, original.Panels[index]);
        Assert.Equal(local, browser.CurrentAddress);
        Assert.NotEmpty(store.Snapshots);
        var snapshot = store.Snapshots.Last();
        Assert.DoesNotContain("private-draft", snapshot.PayloadJson, StringComparison.Ordinal);

        var (recoveredClient, _) = CreateSessionClient();
        using var recovered = CreateViewModel(recoveredClient, CreateCatalogSnapshot(),
            browserRendererFactory: new RecordingBrowserRendererViewFactory());
        Assert.True(await recovered.RestoreRuntimeSnapshotsAsync([snapshot]));
        var restored = recovered.RuntimeWorkspace!;
        Assert.Equal(count + 1, restored.Tabs.Count);
        var restoredOriginal = restored.Tabs[workspace.Tabs.IndexOf(original)];
        Assert.IsType<PanelPlaceholderViewModel>(restoredOriginal.Panels[index]);
        Assert.Equal(original.Panels.Select(panel => panel == browser ? PanelKind.Placeholder : panel.Kind),
            restoredOriginal.Panels.Select(panel => panel.Kind));
        var reopened = Assert.IsType<BrowserRuntimePanelViewModel>(Assert.Single(restored.ActiveTab!.Panels));
        Assert.Equal(destination, reopened.CurrentAddress);

        // Navigating the original panel back to a supported address repairs
        // the next snapshot without re-creating the panel.
        var valid = new BrowserAddress(new Uri("https://docs.example.test/recovered"));
        browser.ApplyBrowserState(new BrowserSessionState(
            valid, "Docs", BrowserLoadState.Ready, false, false, 2));
        Assert.True((await writer.FlushAsync(CancellationToken.None)).IsSuccess);
        Assert.True(RuntimeWorkspaceRecoveryCodec.TryDeserialize(
            store.Snapshots.Last(), out var next, out var error), error);
        var repaired = next!.Workspace!.Tabs[workspace.Tabs.IndexOf(original)].Panels[index];
        Assert.Equal(RuntimePanelRecoveryKind.Browser, repaired.Kind);
        Assert.Equal(valid.ToString(), repaired.StartupLocation);
    }

    [Fact]
    public async Task UnrecognizedStoredPanelTypeDoesNotAbortRestoringItsSiblings()
    {
        var tab = SplitTab();
        tab.Panels[0] = tab.Panels[0] with { KindLabel = "Unknown adapter" };
        var (client, _) = CreateSessionClient();
        using var window = CreateViewModel(client, CreateCatalogSnapshot());

        Assert.True(await window.RestoreRuntimeSnapshotsAsync([PanelSnapshot(tab)]));
        var restored = Assert.Single(window.RuntimeWorkspace!.Tabs);
        var replacement = Assert.IsType<PanelPlaceholderViewModel>(restored.Panels[0]);
        Assert.Equal(replacement.Id, restored.ActivePanelId);
        Assert.Equal(replacement.Id, restored.ZoomedPanelId);
        Assert.Equal(PanelKind.FileViewer, restored.Panels[1].Kind);
    }

    [Fact]
    public void InvalidSavedPanelKeepsItsDockSlotAndDropsAllLaunchData()
    {
        var tab = SplitTab();
        var first = tab.Panels[0];
        tab.Panels[0] = first with
        {
            Kind = RuntimePanelRecoveryKind.Terminal,
            KindLabel = null,
            StartupLocation = new string('x', 4_097),
            ConnectionId = "private-connection",
        };

        Assert.True(RuntimeWorkspaceRecoveryCodec.TryDeserialize(
            PanelSnapshot(tab), out var payload, out var error), error);
        var restored = Assert.Single(payload!.Workspace!.Tabs);
        var slot = restored.Panels[0];
        Assert.Equal(RuntimePanelRecoveryKind.Placeholder, slot.Kind);
        Assert.Null(slot.ConnectionId);
        Assert.Null(slot.StartupLocation);
        Assert.Equal(first.Key, slot.Key);
        Assert.Equal(first.Key, restored.ActivePanelKey);
        Assert.Equal(first.Key, restored.ZoomedPanelKey);
        Assert.Equal((first.Column, first.Row, first.ColumnSpan, first.RowSpan),
            (slot.Column, slot.Row, slot.ColumnSpan, slot.RowSpan));
        Assert.Equal(tab.DockLayoutJson, restored.DockLayoutJson);
        Assert.Equal(tab.Panels[1], restored.Panels[1]);
    }

    [Fact]
    public void APlaceholderCannotRepairAmbiguousOrOutOfBoundsSlots()
    {
        var tab = SplitTab();
        var panel = tab.Panels[0] with { Title = string.Empty };
        tab.Panels[0] = panel with { Key = tab.Panels[1].Key };
        Assert.False(RuntimeWorkspaceRecoveryCodec.TryDeserialize(PanelSnapshot(tab), out _, out _));

        tab.Panels[0] = panel with { Column = 1, ColumnSpan = int.MaxValue };
        Assert.False(RuntimeWorkspaceRecoveryCodec.TryDeserialize(PanelSnapshot(tab), out _, out _));
    }

    private static RuntimeTabRecoveryPayload SplitTab()
    {
        var tab = new RuntimeTabViewModel(new TabInstanceId("tab"), "Tools", "Local");
        try
        {
            var first = new UnavailableRuntimePanelViewModel(
                new PanelInstanceId("first"), PanelKind.Terminal, "Terminal", "Local", "Unavailable");
            tab.AddPanel(first);
            var second = new UnavailableRuntimePanelViewModel(
                new PanelInstanceId("second"), PanelKind.FileViewer, "Files", "Local", "Unavailable");
            Assert.True(tab.SplitActivePanel(second, PanelSplitOrientation.LeftRight));
            _ = tab.ActivatePanel(first.Id);
            Assert.True(tab.ToggleActivePanelZoom());
            return RuntimeWorkspaceRecoveryCodec.CaptureTab(tab);
        }
        finally
        {
            tab.DisposePanels();
        }
    }

    private static RuntimeRecoverySnapshot PanelSnapshot(RuntimeTabRecoveryPayload tab)
    {
        var window = new RuntimeWindowRecoveryPayload(
            new RuntimeWorkspaceRecoveryPayload("Workspace", "Bronze", tab.Key, [], null, [tab]));
        return new RuntimeRecoverySnapshot("run", RuntimeWorkspaceRecoveryCodec.SnapshotKey,
            RuntimeWorkspaceRecoveryCodec.SchemaVersion,
            JsonSerializer.Serialize(window, RuntimeWorkspaceRecoveryJsonContext.Default.RuntimeWindowRecoveryPayload),
            DateTimeOffset.UnixEpoch);
    }
}
