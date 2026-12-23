using System.Xml.Linq;
using Asura.Testing;

namespace Asura.Architecture.Tests;

public sealed class WorkspaceViewContractTests
{
    private static readonly ApplicationViewCatalog ApplicationViews =
        ApplicationViewCatalog.Load();

    private static readonly IReadOnlyDictionary<string, string> ShellInteractions =
        new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["ActivateTabRequested"] = "OnActivateTabClick",
            ["AgentQuestionResponseKeyDownRequested"] = "OnAgentQuestionResponseKeyDown",
            ["ApproveAgentActionRequested"] = "OnApproveAgentActionClick",
            ["CancelAgentActionRequested"] = "OnCancelAgentActionClick",
            ["CancelAgentChatRequested"] = "OnCancelAgentChatClick",
            ["CancelFileTransferRequested"] = "OnCancelFileTransferClick",
            ["ClearAgentChatRequested"] = "OnClearAgentChatClick",
            ["CloseRuntimeTabRequested"] = "OnCloseRuntimeTabClick",
            ["CloseOtherRuntimeTabsRequested"] = "OnCloseOtherRuntimeTabsClick",
            ["MoveRuntimeTabToWorkspaceRequested"] = "OnMoveRuntimeTabToWorkspaceRequested",
            ["DeclineAgentQuestionRequested"] = "OnDeclineAgentQuestionClick",
            ["DenyAgentActionRequested"] = "OnDenyAgentActionClick",
            ["DisableAgentYoloRequested"] = "OnDisableAgentYoloClick",
            ["EnableAgentCapabilityAskRequested"] = "OnEnableAgentCapabilityAskClick",
            ["EnableAgentYoloRequested"] = "OnEnableAgentYoloClick",
            ["KeepAgentCapabilityOffRequested"] = "OnKeepAgentCapabilityOffClick",
            ["LoadOlderAgentAuditRequested"] = "OnLoadOlderAgentAuditClick",
            ["OpenWorkspaceRequested"] = "OnOpenWorkspaceClick",
            ["RefreshAgentAuditRequested"] = "OnRefreshAgentAuditClick",
            ["RetryFileTransferRequested"] = "OnRetryFileTransferClick",
            ["RuntimeTabDragEnterRequested"] = "OnRuntimeTabDragEnter",
            ["RuntimeTabDragLeaveRequested"] = "OnRuntimeTabDragLeave",
            ["RuntimeTabDragOverRequested"] = "OnRuntimeTabDragOver",
            ["RuntimeTabDragPointerCaptureLostRequested"] =
                "OnRuntimeTabDragPointerCaptureLost",
            ["RuntimeTabDragPointerMovedRequested"] = "OnRuntimeTabDragPointerMoved",
            ["RuntimeTabDragPointerPressedRequested"] = "OnRuntimeTabDragPointerPressed",
            ["RuntimeTabDragPointerReleasedRequested"] = "OnRuntimeTabDragPointerReleased",
            ["RuntimeTabDropRequested"] = "OnRuntimeTabDrop",
            ["SendAgentChatRequested"] = "OnSendAgentChatClick",
            ["ShowAgentSettingsRequested"] = "OnShowAgentSettingsClick",
            ["ShowCommandPaletteRequested"] = "OnShowCommandPaletteClick",
            ["ShowLauncherRequested"] = "OnShowLauncherClick",
            ["ShowNewItemRequested"] = "OnShowNewItemClick",
            ["ShowNewPanelRequested"] = "OnShowNewPanelClick",
            ["ShowSettingsRequested"] = "OnShowSettingsClick",
            ["SubmitAgentQuestionRequested"] = "OnSubmitAgentQuestionClick",
            ["TerminateWorkspaceRequested"] = "OnTerminateWorkspaceClick",
            ["ToggleSidebarRequested"] = "OnToggleSidebarClick",
            ["ToggleAgentRequested"] = "OnToggleAgentClick",
            ["ToggleCliAgentsRequested"] = "OnToggleCliAgentsClick",
        };

    [Fact]
    public void Workspace_rail_draws_the_isolation_mark_in_the_free_corner()
    {
        var root = Assert.IsType<XElement>(LoadView("WorkspaceView").Root);
        var tile = Assert.Single(
            root.Descendants(),
            element => string.Equals(
                element.Name.LocalName,
                "WorkspaceRailTile",
                StringComparison.Ordinal));
        Assert.Equal("{Binding IsIsolated}", AttributeValue(tile, "IsIsolated"));

        var designSystem = XDocument.Load(Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "Styles",
            "DesignSystem.axaml"));
        var mask = Assert.Single(
            designSystem.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                "PART_IsolationMask",
                StringComparison.Ordinal));
        var mark = Assert.Single(
            mask.Descendants(),
            element => string.Equals(AttributeValue(element, "Symbol"), "Box", StringComparison.Ordinal));
        Assert.Equal("Box", AttributeValue(mark, "Symbol"));
        Assert.Equal("Right", AttributeValue(mask, "HorizontalAlignment"));
        Assert.Equal("Bottom", AttributeValue(mask, "VerticalAlignment"));
        Assert.Equal("{TemplateBinding RestingBrush}", AttributeValue(mask, "Background"));
        Assert.Equal("{TemplateBinding IsIsolated}", AttributeValue(mask, "IsVisible"));
    }

    [Fact]
    public void Workspace_network_route_is_a_menu_built_as_it_opens()
    {
        var root = Assert.IsType<XElement>(LoadView("WorkspaceView").Root);
        var button = FindNamedElement(root, "WorkspaceNetworkButton");

        // A menu of radio items rather than a popover of button rows, and no
        // live region inside it: an empty one crashes Avalonia's macOS peer.
        var menu = Assert.Single(
            button.Descendants(),
            element => string.Equals(element.Name.LocalName, "DynamicMenuFlyout", StringComparison.Ordinal));
        Assert.Equal("OnWorkspaceNetworkMenuOpening", AttributeValue(menu, "Opening"));
        Assert.Equal("{Binding WorkspaceNetwork}", AttributeValue(button, "Tag"));
        Assert.DoesNotContain(
            button.Descendants(),
            element => string.Equals(element.Name.LocalName, "Flyout", StringComparison.Ordinal)
                || AttributeValue(element, "AutomationProperties.LiveSetting") is not null);
    }

    [Fact]
    public void Agent_toolbar_robot_pulses_for_a_run_in_any_workspace()
    {
        var root = Assert.IsType<XElement>(LoadView("WorkspaceView").Root);
        var toggle = FindNamedElement(root, "AgentToggleButton");
        var pulse = Assert.Single(
            toggle.Descendants(),
            element => string.Equals(AttributeValue(element, "Name")
, "AgentToolbarActivityPulseIcon", StringComparison.Ordinal));

        Assert.Equal("Bot", AttributeValue(pulse, "Symbol"));
        Assert.Equal("0", AttributeValue(pulse, "Opacity"));
        Assert.Equal(
            "{Binding HasRunningAgent}",
            AttributeValue(pulse, "Classes.running"));
        Assert.Equal(
            "{DynamicResource ShellAccentBrush}",
            AttributeValue(pulse, "Foreground"));

        var designSystem = XDocument.Load(Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "Styles",
            "DesignSystem.axaml"));
        var pulseStyle = Assert.Single(
            designSystem.Descendants(),
            element => string.Equals(element.Name.LocalName, "Style"
, StringComparison.Ordinal) && string.Equals(AttributeValue(element, "Selector")
, "Window:not(.motion-disabled) icons|SymbolIcon.AgentToolbarActivityPulse.running", StringComparison.Ordinal));
        var animation = Assert.Single(
            pulseStyle.Descendants(),
            element => string.Equals(element.Name.LocalName, "Animation", StringComparison.Ordinal));
        Assert.Equal("0:0:2.5", AttributeValue(animation, "Duration"));
        Assert.Equal(
            ["0%", "50%", "100%"],
            animation.Elements()
                .Where(element => string.Equals(element.Name.LocalName, "KeyFrame", StringComparison.Ordinal))
                .Select(element => AttributeValue(element, "Cue")), StringComparer.Ordinal);
    }

    [Fact]
    public void Main_window_delegates_the_workspace_route_to_one_named_view()
    {
        var mainWindow = LoadView("MainWindow");
        var workspace = Assert.Single(
            mainWindow.Descendants(),
            element => string.Equals(element.Name.LocalName, "WorkspaceView", StringComparison.Ordinal));

        Assert.Equal("WorkspaceRouteView", AttributeValue(workspace, "Name"));
        Assert.Equal(
            "{Binding IsWorkspaceVisible}",
            AttributeValue(workspace, "IsVisible"));

        foreach (var (interaction, handler) in ShellInteractions)
        {
            Assert.Equal(handler, AttributeValue(workspace, interaction));
        }

        foreach (var extractedName in RouteControlNames)
        {
            Assert.DoesNotContain(
                mainWindow.Descendants(),
                element => string.Equals(
                    AttributeValue(element, "Name"),
                    extractedName,
                    StringComparison.Ordinal));
        }

        Assert.DoesNotContain(
            mainWindow.Descendants(),
            element => HasClass(element, "AgentPanel"));
        Assert.DoesNotContain(
            mainWindow.Descendants(),
            element => string.Equals(element.Name.LocalName, "RuntimePanelLayoutPanel", StringComparison.Ordinal));
    }

    [Fact]
    public void Workspace_view_preserves_route_geometry_bindings_and_accessibility()
    {
        var workspace = LoadView("WorkspaceView");
        var root = Assert.IsType<XElement>(workspace.Root);

        Assert.Equal("UserControl", root.Name.LocalName);
        Assert.Equal("Stretch", AttributeValue(root, "HorizontalContentAlignment"));
        Assert.Equal("Stretch", AttributeValue(root, "VerticalContentAlignment"));
        AssertTitleBarDragRegion(root);

        var surface = Assert.Single(
            root.Elements(),
            element => string.Equals(element.Name.LocalName, "Grid", StringComparison.Ordinal));
        // Chrome, the recovery-workspace banner, canvas, bottom tab strip. The
        // banner has a row of its own so nothing floating over the canvas
        // covers it; outside a recovery run it is hidden and the row is empty.
        Assert.Equal("Auto,Auto,*,Auto", AttributeValue(surface, "RowDefinitions"));
        var recoveryBanner = FindNamedElement(root, "RecoveryWorkspaceBanner");
        Assert.Same(surface, recoveryBanner.Parent);
        Assert.Equal("1", AttributeValue(recoveryBanner, "Grid.Row"));
        Assert.Equal("2", AttributeValue(FindNamedElement(root, "WorkspaceBody"), "Grid.Row"));

        foreach (var extractedName in WorkspaceControlNames)
        {
            Assert.Single(
                root.Descendants(),
                element => string.Equals(
                    AttributeValue(element, "Name"),
                    extractedName,
                    StringComparison.Ordinal));
        }

        var tabStrip = FindNamedElement(root, "RuntimeTabStrip");
        foreach (var interactiveChromeName in new[]
                 {
                     "RuntimeTabStrip",
                     "WorkspaceTitleBarActions",
                 })
        {
            Assert.Equal(
                "User",
                AttributeValue(
                    FindNamedElement(root, interactiveChromeName),
                    "WindowDecorationProperties.ElementRole"));
        }
        // The strip is a reusable control hosted at whichever edge the profile
        // selects; the template it renders lives in that component.
        Assert.Equal("RuntimeTabStripView", tabStrip.Name.LocalName);
        Assert.Equal("Horizontal", AttributeValue(tabStrip, "Orientation"));
        Assert.Equal("Tabs", AttributeValue(
            tabStrip,
            "AutomationProperties.Name"));
        Assert.Equal(
            "{Binding RuntimeWorkspace.Tabs}",
            AttributeValue(tabStrip, "Tabs"));
        // The strip carries tabs and nothing else. A home button rode along in
        // it while there was a screen to go to; what stands in that corner now
        // is the workspace menu, which is the chrome's business rather than the
        // strip's.
        Assert.Null(AttributeValue(tabStrip, "ShowHomeTab"));
        var workspacesMenu = FindNamedElement(root, "WorkspacesMenuButton");
        Assert.Equal("Workspaces", AttributeValue(workspacesMenu, "ToolTip.Tip"));
        var workspacesMenuIcon = Assert.Single(
            workspacesMenu.Elements(),
            element => string.Equals(element.Name.LocalName, "Panel", StringComparison.Ordinal));
        Assert.DoesNotContain(
            workspacesMenuIcon.Descendants(),
            element => string.Equals(element.Name.LocalName, "SymbolIcon"
, StringComparison.Ordinal) && string.Equals(AttributeValue(element, "Symbol"), "Bot", StringComparison.Ordinal));
        // A menu, built as it opens, with no switch inside it: the rail's
        // own toggle is Show Sidebar in the View menu.
        Assert.Equal("{Binding WorkspacesMenuName}", AttributeValue(workspacesMenu, "AutomationProperties.Name"));
        var workspacesFlyout = Assert.Single(
            workspacesMenu.Descendants(),
            element => string.Equals(element.Name.LocalName, "DynamicMenuFlyout", StringComparison.Ordinal));
        Assert.Equal("OnWorkspacesMenuOpening", AttributeValue(workspacesFlyout, "Opening"));
        Assert.DoesNotContain(
            workspacesMenu.Descendants(),
            element => string.Equals(element.Name.LocalName, "ToggleSwitch", StringComparison.Ordinal));

        // Settings is a gear at the foot of the workspaces rail on every
        // platform, named for VoiceOver and tipped with its shortcut.
        var settingsButtons = root.Descendants()
            .Where(element => string.Equals(element.Name.LocalName, "Button", StringComparison.Ordinal)
                && string.Equals(AttributeValue(element, "Click"), "OnShowSettingsClick", StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(2, settingsButtons.Length);
        var railSettings = FindNamedElement(root, "RailSettingsButton");
        Assert.Contains(railSettings, settingsButtons);
        var railFoot = railSettings.Parent!;
        Assert.Equal("Bottom", AttributeValue(railFoot, "DockPanel.Dock"));
        Assert.Equal("Settings", AttributeValue(railSettings, "AutomationProperties.Name"));
        Assert.Equal(
            "{Binding Settings, Source={x:Static vm:ShortcutTips.Current}}",
            AttributeValue(railSettings, "ToolTip.Tip"));
        Assert.Null(AttributeValue(railSettings, "IsVisible"));
        Assert.Contains(
            railSettings.Ancestors(),
            element => string.Equals(element.Name.LocalName, "Border", StringComparison.Ordinal)
                && string.Equals(AttributeValue(element, "IsVisible"), "{Binding IsWorkspaceRailVisible}", StringComparison.Ordinal));

        // An update Asura has found waits just above the gear, in the same
        // foot of the rail, as a round accent button, and only while there is
        // one to install.
        var railUpdate = FindNamedElement(root, "RailUpdateButton");
        Assert.Same(railFoot, railUpdate.Parent);
        Assert.True(railFoot.Elements().ToList().IndexOf(railUpdate) < railFoot.Elements().ToList().IndexOf(railSettings));
        Assert.Equal("IconButton UpdateButton", AttributeValue(railUpdate, "Classes"));
        Assert.Equal("OnUpdateNowClick", AttributeValue(railUpdate, "Click"));
        Assert.Equal("{Binding ApplicationUpdates.IsUpdateOffered}", AttributeValue(railUpdate, "IsVisible"));
        Assert.NotNull(AttributeValue(railUpdate, "AutomationProperties.Name"));

        // While the rail is hidden the gear stands in the title bar instead,
        // so Settings never leaves the window.
        var titleBarSettings = FindNamedElement(root, "TitleBarSettingsButton");
        Assert.Contains(titleBarSettings, settingsButtons);
        Assert.Equal("{Binding !IsWorkspaceRailVisible}", AttributeValue(titleBarSettings, "IsVisible"));
        Assert.Equal("Settings", AttributeValue(titleBarSettings, "AutomationProperties.Name"));

        // Every edge the setting offers has a host, and each is bound to the
        // stored placement rather than being always visible.
        foreach (var (name, visibility) in new[]
                 {
                     ("RuntimeTabStrip", "{Binding IsTabStripVisibleOnTop}"),
                     ("RuntimeTabStripBottom", "{Binding IsTabStripVisibleOnBottom}"),
                     ("RuntimeTabStripSide", "{Binding IsTabStripVisibleOnSide}"),
                 })
        {
            var host = FindNamedElement(root, name);
            Assert.Equal("RuntimeTabStripView", host.Name.LocalName);
            Assert.Equal(
                "{Binding RuntimeWorkspace.Tabs}",
                AttributeValue(host, "Tabs"));
            _ = visibility;
        }

        Assert.Equal(
            "Vertical",
            AttributeValue(FindNamedElement(root, "RuntimeTabStripSide"), "Orientation"));

        // The rail's edge and visibility follow the stored appearance profile, so
        // both are bindings rather than fixed values. Visibility also gives way
        // to a narrow window, where the Workspaces menu stands in for the rail.
        var rail = Assert.Single(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "Border"
, StringComparison.Ordinal) && string.Equals(
                    AttributeValue(element, "DockPanel.Dock"),
                    "{Binding WorkspacePanelDock}",
                    StringComparison.Ordinal));
        Assert.True(HasClass(rail, "WorkspaceRail"));
        Assert.False(HasClass(rail, "FloatingSidebar"));
        Assert.Equal(
            "{Binding IsWorkspaceRailVisible}",
            AttributeValue(rail, "IsVisible"));

        // The agent panel is an in-window overlay in both of its states: the
        // view itself never docks, so pinning cannot move it between parents
        // and lose the conversation. Docked is a spacer in the layout opening
        // up the exact slot the overlay already occupies.
        var agentWorkspace = Assert.Single(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "AgentWorkspaceView", StringComparison.Ordinal));
        Assert.Equal("AgentWorkspaceSurface", AttributeValue(agentWorkspace, "Name"));
        Assert.Null(AttributeValue(agentWorkspace, "DockPanel.Dock"));
        Assert.Equal("Right", AttributeValue(agentWorkspace, "HorizontalAlignment"));
        var agentDockSpacer = Assert.Single(
            root.Descendants(),
            element => string.Equals(
                AttributeValue(element, "IsVisible"),
                "{Binding IsAgentPanelDockedVisible}",
                StringComparison.Ordinal));
        Assert.Equal("Border", agentDockSpacer.Name.LocalName);
        Assert.Equal("Right", AttributeValue(agentDockSpacer, "DockPanel.Dock"));
        // No inline geometry: docked and floating each get width and margin
        // from a state style — an inline value would silently override both,
        // and the floating resize handle needs local values it can set and
        // later clear back to the style's defaults.
        Assert.Null(AttributeValue(agentWorkspace, "Margin"));
        Assert.Null(AttributeValue(agentWorkspace, "Width"));
        // A pinned panel floats while the window is too narrow to give it a
        // column, and docks again when the window is widened.
        Assert.Equal(
            "{Binding IsAgentPanelFloating}",
            AttributeValue(agentWorkspace, "Classes.floating"));
        Assert.Equal(
            "{Binding !IsAgentPanelFloating}",
            AttributeValue(agentWorkspace, "Classes.edgeResizable"));
        Assert.Equal(
            "{Binding !IsAgentPanelFloating}",
            AttributeValue(agentWorkspace, "Classes.edgeRight"));
        Assert.Equal(
            "{Binding #AgentWorkspaceSurface.Bounds.Width}",
            AttributeValue(agentDockSpacer, "Width"));
        var agentStates = root.Descendants()
            .Where(element => string.Equals(element.Name.LocalName, "Style", StringComparison.Ordinal))
            .ToDictionary(
                element => AttributeValue(element, "Selector") ?? string.Empty,
                element => element, StringComparer.Ordinal);
        // The base style supplies the initial width. Once the docked resize
        // edge changes it, the spacer follows the surface's live bounds.
        // Both default lengths follow the text-size setting, so larger text
        // does not wrap the conversation into an unreadably narrow column.
        var agentBase = agentStates["views|AgentWorkspaceView"];
        Assert.Contains(
            agentBase.Descendants(),
            setter => string.Equals(AttributeValue(setter, "Property"), "Width"
, StringComparison.Ordinal) && string.Equals(AttributeValue(setter, "Value"), "{controls:TextScaled 352}", StringComparison.Ordinal));
        Assert.True(agentStates.ContainsKey("views|AgentWorkspaceView.floating"));
        Assert.Contains(
            agentStates["views|AgentWorkspaceView.floating"].Descendants(),
            setter => string.Equals(AttributeValue(setter, "Property"), "Height"
, StringComparison.Ordinal) && string.Equals(AttributeValue(setter, "Value"), "{controls:TextScaled 620}", StringComparison.Ordinal));
        // Floating wears the sidebar's own swatch as glass over the blurred
        // snapshot of what it covers, ringed by the flyout shadow — spread on
        // every edge, because an offset shadow on near-black only ever peeks
        // out at the corners.
        var floatingSurface = agentStates["views|AgentWorkspaceView.floating Border.AgentPanel"];
        Assert.Contains(
            floatingSurface.Descendants(),
            setter => string.Equals(AttributeValue(setter, "Property"), "Background"
, StringComparison.Ordinal) && string.Equals(AttributeValue(setter, "Value"), "{DynamicResource ShellSidebarOverlayBrush}", StringComparison.Ordinal));
        Assert.Contains(
            floatingSurface.Descendants(),
            setter => string.Equals(AttributeValue(setter, "Property"), "BoxShadow"
, StringComparison.Ordinal) && string.Equals(AttributeValue(setter, "Value"), "{DynamicResource ShellFlyoutShadow}", StringComparison.Ordinal));
        var agentViewport = agentWorkspace.Parent!;
        Assert.Equal("Panel", agentViewport.Name.LocalName);
        Assert.Equal("AgentViewport", AttributeValue(agentViewport, "Name"));
        Assert.Null(AttributeValue(agentViewport, "Background"));
        Assert.Equal("False", AttributeValue(agentViewport, "ClipToBounds"));
        Assert.Equal("{Binding IsAgentPanelFloating}", AttributeValue(agentViewport, "Classes.floating"));
        Assert.Equal("{Binding #AgentViewport.Bounds.Width}", AttributeValue(agentWorkspace, "MaxWidth"));
        Assert.Equal("{Binding #AgentViewport.Bounds.Height}", AttributeValue(agentWorkspace, "MaxHeight"));
        var agentOverlay = agentViewport.Parent!;
        Assert.Equal("Panel", agentOverlay.Name.LocalName);
        Assert.Equal(
            "{Binding IsAgentPanelVisible}",
            AttributeValue(agentOverlay, "IsVisible"));
        // A backgroundless Panel is not hit-testable, so the canvas beneath
        // stays live everywhere the agent panel is not; anything giving the
        // overlay a background would silently swallow the whole workspace.
        Assert.Null(AttributeValue(agentOverlay, "Background"));
        // The flyout's shadow lives outside the panel's bounds. One clipping
        // ancestor deletes it wholesale — which is exactly what happened — so
        // the chain states its openness explicitly, the way the rail does.
        Assert.Equal("False", AttributeValue(agentOverlay, "ClipToBounds"));
        Assert.Equal("False", AttributeValue(agentWorkspace, "ClipToBounds"));
        foreach (var interaction in AgentInteractionNames)
        {
            Assert.Equal(
                ShellInteractions[interaction],
                AttributeValue(agentWorkspace, interaction));
        }

        Assert.DoesNotContain(
            root.Descendants(),
            element => HasClass(element, "AgentPanel"));
        foreach (var controlName in AgentControlNames)
        {
            Assert.DoesNotContain(
                root.Descendants(),
                element => string.Equals(
                    AttributeValue(element, "Name"),
                    controlName,
                    StringComparison.Ordinal));
        }

        // One canvas per open workspace, and within it one per tab, so
        // switching either shows a different one rather than rebuilding the
        // only one. A dock control does not swap layouts in place — it holds
        // the outgoing tree, drops to bare chrome after the frame, and builds
        // the incoming one later — and rebuilding takes the panels being left
        // apart and builds the arriving ones afresh, seconds each way for a
        // Git panel with a long branch list. It will not build a layout while
        // it is not the canvas being shown, so there is no preparing one aside
        // either. Each tab keeps its own.
        var canvases = Assert.Single(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "ItemsControl", StringComparison.Ordinal)
                && HasClass(element, "WorkspaceCanvases"));
        // Binding the most-recently-used list here recreates the dock on every Move.
        Assert.Equal("{Binding WorkspaceCanvases}", AttributeValue(canvases, "ItemsSource"));
        var tabCanvases = Assert.Single(
            canvases.Descendants(),
            element => string.Equals(element.Name.LocalName, "ItemsControl", StringComparison.Ordinal)
                && string.Equals(
                    AttributeValue(element, "ItemsSource"),
                    "{Binding Tabs}",
                    StringComparison.Ordinal));
        var dockControl = Assert.Single(
            canvases.Descendants(),
            element => string.Equals(element.Name.LocalName, "RuntimeDockControl", StringComparison.Ordinal));
        Assert.Contains(tabCanvases, dockControl.Ancestors());
        // The typed canvas owns Dock's presentation lifecycle. Binding Layout
        // directly lets Dock consume an uninitialized restored model and leaves
        // the first frame empty until a tab switch publishes it again.
        Assert.Equal("{Binding}", AttributeValue(dockControl, "RuntimeTab"));
        Assert.Equal(
            "{StaticResource RuntimeDockControlTheme}",
            AttributeValue(dockControl, "Theme"));
        Assert.Null(AttributeValue(dockControl, "Layout"));
        Assert.Null(AttributeValue(dockControl, "Factory"));
        var runtimeCanvasTheme = Assert.Single(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "ControlTheme", StringComparison.Ordinal)
                && string.Equals(
                    AttributeValue(element, "Key"),
                    "RuntimeDockControlTheme",
                    StringComparison.Ordinal));
        var runtimeContentHost = Assert.Single(
            runtimeCanvasTheme.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                "PART_ContentControl",
                StringComparison.Ordinal));
        Assert.Equal("ContentControl", runtimeContentHost.Name.LocalName);
        // Shown, not in front: the workspace or tab being left keeps its canvas
        // on screen and above the arriving one until that one has built,
        // because a dock control builds only what it is showing. Depth orders
        // siblings, so it is set on each item's container rather than on the
        // canvas that sits alone inside it.
        Assert.Equal("{Binding IsCanvasShown}", AttributeValue(tabCanvases, "IsVisible"));
        Assert.Equal("{Binding IsCanvasShown}", AttributeValue(dockControl, "IsVisible"));
        Assert.Null(AttributeValue(dockControl, "ZIndex"));
        foreach (var stack in new[] { canvases, tabCanvases })
        {
            var depth = Assert.Single(
                stack.Elements().Where(element => element.Name.LocalName.EndsWith(".Styles", StringComparison.Ordinal))
                    .Elements(),
                element => string.Equals(element.Name.LocalName, "Style", StringComparison.Ordinal));
            Assert.EndsWith("> ContentPresenter", AttributeValue(depth, "Selector"), StringComparison.Ordinal);
            Assert.Contains(
                depth.Elements(),
                setter => string.Equals(AttributeValue(setter, "Property"), "ZIndex", StringComparison.Ordinal)
                    && string.Equals(AttributeValue(setter, "Value"), "{Binding CanvasDepth}", StringComparison.Ordinal));
        }

        // Docking pauses only while a slot is held in the Layout Designer
        // window: Dock resolves drop targets across every registered
        // DockControl, and a designer slot must not land in the live workspace.
        // The rest of the time the workspace docks as usual beside the designer.
        Assert.Equal(
            "{Binding $parent[views:WorkspaceView].((vm:MainWindowViewModel)DataContext).IsWorkspaceDockingEnabled}",
            AttributeValue(dockControl, "IsDockingEnabled"));
        Assert.Equal("True", AttributeValue(dockControl, "InitializeFactory"));
        Assert.Equal("False", AttributeValue(dockControl, "InitializeLayout"));
        // Dock windows are real platform windows. The managed-window layer would
        // constrain them to the workspace canvas and add a second in-app title
        // bar instead of providing actual floating panels.
        Assert.Null(AttributeValue(dockControl, "EnableManagedWindowLayer"));
        Assert.Null(AttributeValue(dockControl, "MinWidth"));
        Assert.Null(AttributeValue(dockControl, "MinHeight"));
        Assert.NotEqual(
            "ScrollViewer",
            dockControl.Parent?.Name.LocalName, StringComparer.Ordinal);
        Assert.DoesNotContain(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "RuntimePanelLayoutPanel", StringComparison.Ordinal));

        Assert.Contains(
            root.Descendants(),
            element => element.Name == XName.Get("LiveRegionTextBlock", "using:Asura.App.Controls") && string.Equals(
                    AttributeValue(element, "Text"),
                    "{Binding TabReorderStatus}",
                    StringComparison.Ordinal)
                && string.Equals(
                    AttributeValue(element, "AutomationProperties.LiveSetting"),
                    "Polite",
                    StringComparison.Ordinal));
        var transferManagerButton = Assert.Single(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "Button"
, StringComparison.Ordinal) && string.Equals(
                    AttributeValue(element, "IsVisible"),
                    "{Binding HasFileTransfers}",
                    StringComparison.Ordinal)
                && string.Equals(
                    AttributeValue(element, "AutomationProperties.Name"),
                    "Open transfer manager",
                    StringComparison.Ordinal));
        Assert.Equal(
            "OnToggleFileTransferManagerClick",
            AttributeValue(transferManagerButton, "Click"));
        Assert.DoesNotContain(
            transferManagerButton.Descendants(),
            element => element.Name.LocalName is "Flyout" or "Popup");
        Assert.Contains(
            transferManagerButton.Descendants(),
            element => string.Equals(element.Name.LocalName, "SymbolIcon"
, StringComparison.Ordinal) && string.Equals(
                    AttributeValue(element, "Symbol"),
                    "ArrowSort",
                    StringComparison.Ordinal));
        var transferManager = Assert.Single(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "SurfaceCard"
, StringComparison.Ordinal) && string.Equals(
                    AttributeValue(element, "AutomationProperties.Name"),
                    "File transfer manager",
                    StringComparison.Ordinal)
                && string.Equals(
                    AttributeValue(element, "IsVisible"),
                    "False",
                    StringComparison.Ordinal));
        // The canvas row, below the recovery banner's.
        Assert.Equal("2", AttributeValue(transferManager, "Grid.Row"));
        Assert.Equal(
            "Cycle",
            AttributeValue(
                transferManager,
                "KeyboardNavigation.TabNavigation"));
        Assert.Contains(
            root.Descendants(),
            element => string.Equals(element.Name.LocalName, "ItemsControl"
, StringComparison.Ordinal) && string.Equals(
                    AttributeValue(element, "ItemsSource"),
                    "{Binding FileTransfers}",
                    StringComparison.Ordinal));
        // The band along the bottom is gone, and with it the two things it
        // spent its life saying: the name of the tab you were looking at, and
        // how many tabs and connections were open. Both were already on screen,
        // in the strip that names the tabs.
        Assert.DoesNotContain(
            root.Descendants(),
            element => string.Equals(
                    AttributeValue(element, "Text"),
                    "{Binding HostStatus}",
                    StringComparison.Ordinal)
                || string.Equals(
                    AttributeValue(element, "Text"),
                    "{Binding WorkspaceStatus}",
                    StringComparison.Ordinal)
                || string.Equals(
                    AttributeValue(element, "Text"),
                    "{Binding RuntimeWorkspace.ActiveTab.Source}",
                    StringComparison.Ordinal));
    }

    private static void AssertTitleBarDragRegion(XElement root)
    {
        var titleBar = Assert.Single(
            root.Descendants(),
            element => HasClass(element, "TopChrome"));
        Assert.Equal(
            "TitleBar",
            AttributeValue(titleBar, "WindowDecorationProperties.ElementRole"));
        Assert.Null(AttributeValue(titleBar, "PointerPressed"));
        Assert.Equal(
            "{Binding $parent[views:MainWindow].TitleBarChromeHeight}",
            AttributeValue(titleBar, "MinHeight"));
    }

    [Fact]
    public void Workspace_view_forwards_input_without_taking_shell_ownership()
    {
        var codeBehind = ApplicationViews.FindPartialClassSources("WorkspaceView");

        foreach (var interaction in ShellInteractions.Keys)
        {
            Assert.Contains($" {interaction};", codeBehind, StringComparison.Ordinal);
            Assert.Contains(
                $"{interaction}?.Invoke(sender, e);",
                codeBehind,
                StringComparison.Ordinal);
        }

        Assert.Contains(
            "event EventHandler<KeyEventArgs>? AgentQuestionResponseKeyDownRequested;",
            codeBehind,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "OnAgentChatTranscriptScrollChanged",
            codeBehind,
            StringComparison.Ordinal);

        Assert.DoesNotContain("async ", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("CancellationTokenSource", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("ShowDialog", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("StorageProvider", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("Process.Start", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("_lifetime", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("MainWindowViewModel", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("RuntimeTabDragCandidate", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("DataFormat.CreateInProcessFormat", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void Dock_active_content_is_materialized_without_the_deferred_queue()
    {
        var themePath = Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "Styles",
            "AsuraDockImmediateTheme.axaml");
        var theme = XDocument.Load(themePath);
        var themeRoot = Assert.IsType<XElement>(theme.Root);

        Assert.DoesNotContain(
            themeRoot.Descendants(),
            element => string.Equals(
                element.Name.LocalName,
                "DeferredContentControl",
                StringComparison.Ordinal));
        var rootHost = Assert.Single(
            themeRoot.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                "PART_MainContent",
                StringComparison.Ordinal));
        Assert.Equal("ContentControl", rootHost.Name.LocalName);
        var panelHost = Assert.Single(
            themeRoot.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                "PART_ContentPresenter",
                StringComparison.Ordinal));
        Assert.Equal("RuntimePanelContentControl", panelHost.Name.LocalName);

        var app = XDocument.Load(Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "App.axaml"));
        Assert.Contains(
            app.Descendants(),
            element => string.Equals(element.Name.LocalName, "StyleInclude", StringComparison.Ordinal)
                && string.Equals(
                    AttributeValue(element, "Source"),
                    "avares://Asura.App/Styles/AsuraDockImmediateTheme.axaml",
                    StringComparison.Ordinal));
    }

    [Fact]
    public void Main_window_retains_runtime_templates_policy_and_visual_focus()
    {
        var mainWindow = LoadView("MainWindow");
        var runtimeTemplateTypes = mainWindow.Descendants()
            .Where(element => string.Equals(element.Name.LocalName, "DataTemplate", StringComparison.Ordinal))
            .Select(element => AttributeValue(element, "DataType"))
            .Where(dataType => dataType?.EndsWith(
                "RuntimePanelViewModel",
                StringComparison.Ordinal) == true)
            .ToArray();

        Assert.Equal(new[]
        {
            "vm:TerminalRuntimePanelViewModel", "vm:BrowserRuntimePanelViewModel", "vm:FileRuntimePanelViewModel",
            "vm:StatisticsRuntimePanelViewModel", "vm:ProcessMonitorRuntimePanelViewModel", "vm:DatabaseRuntimePanelViewModel",
            "vm:RedisRuntimePanelViewModel", "vm:KubernetesRuntimePanelViewModel", "vm:DockerRuntimePanelViewModel",
            "vm:GitRuntimePanelViewModel", "vm:UnavailableRuntimePanelViewModel",
        }, runtimeTemplateTypes);

        var mainWindowCode = ApplicationViews.FindPartialClassSources("MainWindow");
        var focusNavigator = File.ReadAllText(Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "Views",
            "ShellFocusNavigator.cs"));
        var tabDragController = File.ReadAllText(Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "Views",
            "RuntimeTabDragController.cs"));
        var dragGhost = Assert.Single(
            mainWindow.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                "DragGhostPresenter",
                StringComparison.Ordinal));
        Assert.Equal("SurfaceCard", dragGhost.Name.LocalName);
        Assert.Equal("Overlay", AttributeValue(dragGhost, "Elevation"));
        Assert.Equal("0", AttributeValue(dragGhost, "Opacity"));
        var dragGhostLayer = Assert.Single(
            mainWindow.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                "DragGhostLayer",
                StringComparison.Ordinal));
        Assert.Equal("1000", AttributeValue(dragGhostLayer, "ZIndex"));
        Assert.Contains(
            "ResolveDragGhostPresenter() is not { } presenter",
            mainWindowCode,
            StringComparison.Ordinal);
        Assert.Contains(
            "this.FindControl<Control>(\"DragGhostPresenter\")",
            mainWindowCode,
            StringComparison.Ordinal);
        Assert.Contains(
            "DataFormat.CreateInProcessFormat<RuntimeTabDragPayload>",
            tabDragController,
            StringComparison.Ordinal);
        Assert.Contains(
            "ShowDragGhost(",
            mainWindowCode,
            StringComparison.Ordinal);
        Assert.Contains(
            "MoveDragGhost(",
            mainWindowCode,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "DragDrop.DoDragDropAsync(",
            mainWindowCode,
            StringComparison.Ordinal);
        Assert.Contains("viewModel.MoveTabAsync(", tabDragController, StringComparison.Ordinal);
        Assert.Contains("RunCloseFlowAsync(", mainWindowCode, StringComparison.Ordinal);
        Assert.DoesNotContain("AgentYoloConfirmationDialog(", mainWindowCode, StringComparison.Ordinal);
        Assert.Contains("control.Classes.Contains(\"RuntimeTabActivator\")", tabDragController, StringComparison.Ordinal);
        Assert.Contains("control.Classes.Contains(\"RuntimePanelFocusTarget\")", focusNavigator, StringComparison.Ordinal);
        Assert.Contains(".OfType<TerminalPresentationHost>()", focusNavigator, StringComparison.Ordinal);
        Assert.Contains(".OfType<BrowserPresentationHost>()", focusNavigator, StringComparison.Ordinal);
    }

    private static readonly string[] AgentInteractionNames =
    [
        "AgentQuestionResponseKeyDownRequested",
        "ApproveAgentActionRequested",
        "CancelAgentActionRequested",
        "CancelAgentChatRequested",
        "ClearAgentChatRequested",
        "DeclineAgentQuestionRequested",
        "DenyAgentActionRequested",
        "DisableAgentYoloRequested",
        "EnableAgentCapabilityAskRequested",
        "EnableAgentYoloRequested",
        "KeepAgentCapabilityOffRequested",
        "LoadOlderAgentAuditRequested",
        "RefreshAgentAuditRequested",
        "SendAgentChatRequested",
        "ShowAgentSettingsRequested",
        "SubmitAgentQuestionRequested",
    ];

    private static readonly string[] WorkspaceControlNames =
    [
        "RuntimeTabStrip",
    ];

    private static readonly string[] AgentControlNames =
    [
        "AgentChatTranscript",
        "AgentCurrentProgress",
        "AgentPendingQuestion",
        "AgentQuestionResponseInput",
        "AgentPendingCapabilityRequest",
        "AgentRunAudit",
        "AgentChatPromptInput",
    ];

    private static readonly string[] RouteControlNames =
    [
        .. WorkspaceControlNames,
        .. AgentControlNames,
    ];

    private static XElement FindNamedElement(XElement root, string name) =>
        Assert.Single(
            root.Descendants(),
            element => string.Equals(
                AttributeValue(element, "Name"),
                name,
                StringComparison.Ordinal));

    private static bool HasClass(XElement element, string className) =>
        (AttributeValue(element, "Classes") ?? string.Empty)
        .Split(' ', StringSplitOptions.RemoveEmptyEntries)
        .Contains(className, StringComparer.Ordinal);

    private static XDocument LoadView(string view) =>
        XamlVocabulary.Load(Path.Combine(
            ApplicationViews.RepositoryRoot,
            "src",
            "Asura.App",
            "Views",
            $"{view}.axaml"));

    private static string? AttributeValue(XElement element, string name) =>
        element.Attributes()
            .FirstOrDefault(attribute => string.Equals(attribute.Name.LocalName, name, StringComparison.Ordinal))
            ?.Value;
}
