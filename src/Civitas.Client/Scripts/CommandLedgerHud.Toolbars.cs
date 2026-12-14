using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private VBoxContainer? _bottomRightHub;

    internal void SetUndoRedoService(IUndoRedoService undoRedoService)
    {
        ArgumentNullException.ThrowIfNull(undoRedoService);
        if (ReferenceEquals(_undoRedoService, undoRedoService) && _subscribedUndoRedo is not null)
        {
            return;
        }

        UnsubscribeFromUndoRedo();
        _undoRedoService = undoRedoService;
        _undoRedoDirty = true;
        if (IsInsideTree())
        {
            SubscribeToUndoRedo();
            SyncUndoRedoButtons();
        }
    }

    private void SubscribeToUndoRedo()
    {
        if (_undoRedoService is null || ReferenceEquals(_subscribedUndoRedo, _undoRedoService))
        {
            return;
        }

        UnsubscribeFromUndoRedo();
        _subscribedUndoRedo = _undoRedoService;
        _subscribedUndoRedo.HistoryChanged += OnUndoRedoHistoryChanged;
    }

    private void UnsubscribeFromUndoRedo()
    {
        if (_subscribedUndoRedo is not null)
        {
            _subscribedUndoRedo.HistoryChanged -= OnUndoRedoHistoryChanged;
            _subscribedUndoRedo = null;
        }
    }

    private void OnUndoRedoHistoryChanged(object? sender, EventArgs e)
    {
        _undoRedoDirty = true;
        if (!IsInsideTree())
        {
            return;
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            SyncUndoRedoButtons();
            return;
        }

        Callable.From(SyncUndoRedoButtonsIfInsideTree).CallDeferred();
    }

    private void SyncUndoRedoButtonsIfInsideTree()
    {
        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            SyncUndoRedoButtons();
        }
    }

    private void SyncUndoRedoButtons()
    {
        if (_undoButton is null || _redoButton is null)
        {
            return;
        }

        _undoRedoDirty = false;
        bool canUndo = _undoRedoService?.CanUndo ?? false;
        bool canRedo = _undoRedoService?.CanRedo ?? false;

        HudKeycapFactory.SetButtonLabel(_undoButton, _isNarrowViewport ? string.Empty : Loc.Get("hud.toolbar.undo"));
        HudKeycapFactory.SetKeycapText(_undoButton, Loc.Get("hud.toolbar.undo_keycap"));
        HudKeycapFactory.SetButtonDisabled(_undoButton, !canUndo);
        CivitasUiTheme.ApplyPillButtonTheme(_undoButton, isActive: false, brassAccent: canUndo, padH: 10, padV: 5, fontSize: 15);
        _undoButton.TooltipText = canUndo && _undoRedoService?.NextUndoLabel is { } undoLabel
            ? Loc.Format("hud.toolbar.undo_tooltip", undoLabel)
            : Loc.Get("hud.toolbar.undo_empty_tooltip");

        HudKeycapFactory.SetButtonLabel(_redoButton, _isNarrowViewport ? string.Empty : Loc.Get("hud.toolbar.redo"));
        HudKeycapFactory.SetKeycapText(_redoButton, Loc.Get("hud.toolbar.redo_keycap"));
        HudKeycapFactory.SetButtonDisabled(_redoButton, !canRedo);
        CivitasUiTheme.ApplyPillButtonTheme(_redoButton, isActive: false, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
        _redoButton.TooltipText = canRedo && _undoRedoService?.NextRedoLabel is { } redoLabel
            ? Loc.Format("hud.toolbar.redo_tooltip", redoLabel)
            : Loc.Get("hud.toolbar.redo_empty_tooltip");
    }

    private void SyncCameraToggleButtons(
        bool isGridVisible,
        bool isOrbitsVisible,
        MapScale activeScale,
        CameraViewMode viewMode,
        TimeOfDayMode timeMode)
    {
        if (_renderedGridVisible != isGridVisible)
        {
            _renderedGridVisible = isGridVisible;
            HudKeycapFactory.SetButtonLabel(_gridToggleButton, _isNarrowViewport ? string.Empty : Loc.Get(isGridVisible ? "hud.toolbar.grid_on" : "hud.toolbar.grid_off"));
            CivitasUiTheme.ApplyPillButtonTheme(_gridToggleButton, isActive: isGridVisible, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
        }

        bool showOrbitsToggle = activeScale == MapScale.StarSystem;
        if (_orbitToggleButton is not null)
        {
            _orbitToggleButton.Visible = showOrbitsToggle;
            _orbitToggleDivider.Visible = showOrbitsToggle;
            if (_renderedOrbitsVisible != isOrbitsVisible)
            {
                _renderedOrbitsVisible = isOrbitsVisible;
                HudKeycapFactory.SetButtonLabel(_orbitToggleButton, _isNarrowViewport ? string.Empty : Loc.Get(isOrbitsVisible ? "hud.toolbar.orbits_on" : "hud.toolbar.orbits_off"));
                CivitasUiTheme.ApplyPillButtonTheme(_orbitToggleButton, isActive: isOrbitsVisible, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
            }
        }

        if (_renderedViewMode != viewMode)
        {
            _renderedViewMode = viewMode;
            HudKeycapFactory.SetButtonLabel(_viewModeToggleButton, _isNarrowViewport ? string.Empty : Loc.Get(viewMode == CameraViewMode.TopDown2D ? "hud.toolbar.view_2d" : "hud.toolbar.view_3d"));
            CivitasUiTheme.ApplyPillButtonTheme(_viewModeToggleButton, isActive: viewMode == CameraViewMode.TopDown2D, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
        }

        if (_renderedTimeMode != timeMode)
        {
            _renderedTimeMode = timeMode;
            HudKeycapFactory.SetButtonLabel(_timeCycleToggleButton, _isNarrowViewport ? string.Empty : Loc.Get(GetTimeOfDayLabelKey(timeMode)));
            CivitasUiTheme.ApplyPillButtonTheme(_timeCycleToggleButton, isActive: timeMode != TimeOfDayMode.Day, brassAccent: true, padH: 10, padV: 5, fontSize: 15);
        }
    }

    private static string GetTimeOfDayLabelKey(TimeOfDayMode mode) =>
        mode switch
        {
            TimeOfDayMode.Day => "hud.toolbar.cycle_day",
            TimeOfDayMode.Dusk => "hud.toolbar.cycle_dusk",
            TimeOfDayMode.Night => "hud.toolbar.cycle_night",
            TimeOfDayMode.Dawn => "hud.toolbar.cycle_dawn",
            _ => "hud.toolbar.cycle_auto",
        };

    private void BuildBottomRightCommandHub(Control root)
    {
        var hub = new VBoxContainer
        {
            Name = "BottomRightCommandHub",
            AnchorLeft = 0.0f,
            AnchorRight = 1.0f,
            AnchorTop = 1.0f,
            AnchorBottom = 1.0f,
            OffsetLeft = 14.0f,
            OffsetRight = -14.0f,
            OffsetBottom = -14.0f,
            GrowVertical = Control.GrowDirection.Begin,
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        hub.AddThemeConstantOverride("separation", 8);

        var cameraRow = new HFlowContainer
        {
            Alignment = FlowContainer.AlignmentMode.End,
            LastWrapAlignment = FlowContainer.LastWrapAlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        cameraRow.AddThemeConstantOverride("h_separation", 8);
        cameraRow.AddThemeConstantOverride("v_separation", 6);

        var undoRedoPanel = new PanelContainer
        {
            Name = "UndoRedoPill",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        undoRedoPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 5));

        var undoRedoControls = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        undoRedoControls.AddThemeConstantOverride("separation", 6);

        _undoButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.undo"),
            "Ctrl+Z",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 13,
            name: "UndoButton",
            tooltipText: Loc.Get("hud.toolbar.undo_empty_tooltip"));
        _undoButton.Pressed += () => _callbacks?.Undo();

        _redoButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.redo"),
            "Ctrl+Y",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 13,
            name: "RedoButton",
            tooltipText: Loc.Get("hud.toolbar.redo_empty_tooltip"));
        _redoButton.Pressed += () => _callbacks?.Redo();

        undoRedoControls.AddChild(_undoButton);
        undoRedoControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        undoRedoControls.AddChild(_redoButton);
        undoRedoPanel.AddChild(undoRedoControls);
        cameraRow.AddChild(undoRedoPanel);

        var cameraPanel = new PanelContainer
        {
            Name = "CameraTogglePill",
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        cameraPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 8, marginV: 5));

        var cameraControls = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        cameraControls.AddThemeConstantOverride("separation", 6);

        _gridToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.grid_on"),
            "G",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 13,
            name: "GridToggleButton",
            tooltipText: Loc.Get("hud.toolbar.grid_tooltip"));
        _gridToggleButton.Pressed += () => _callbacks?.ToggleGrid();

        _orbitToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.orbits_on"),
            "V",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 13,
            name: "OrbitToggleButton",
            tooltipText: Loc.Get("hud.toolbar.orbits_tooltip"));
        _orbitToggleButton.Pressed += () => _callbacks?.ToggleOrbits();
        _orbitToggleDivider = CivitasUiTheme.CreateVerticalDivider(22.0f);

        _viewModeToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.view_3d"),
            "Tab",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 13,
            name: "ViewModeToggleButton",
            tooltipText: Loc.Get("hud.toolbar.view_tooltip"));
        _viewModeToggleButton.Pressed += () => _callbacks?.ToggleViewMode();

        _timeCycleToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.cycle_auto"),
            "F8",
            KeycapAccent.Amber,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 13,
            name: "TimeCycleToggleButton",
            tooltipText: Loc.Get("hud.toolbar.cycle_tooltip"));
        _timeCycleToggleButton.Pressed += () => _callbacks?.CycleTimeOfDay();

        cameraControls.AddChild(_gridToggleButton);
        AttachYieldToggleButton(cameraControls);
        cameraControls.AddChild(_orbitToggleDivider);
        cameraControls.AddChild(_orbitToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_viewModeToggleButton);
        cameraControls.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        cameraControls.AddChild(_timeCycleToggleButton);
        cameraPanel.AddChild(cameraControls);
        cameraRow.AddChild(cameraPanel);
        var bottomRow = new HFlowContainer
        {
            Alignment = FlowContainer.AlignmentMode.End,
            LastWrapAlignment = FlowContainer.LastWrapAlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        bottomRow.AddThemeConstantOverride("h_separation", 10);
        bottomRow.AddThemeConstantOverride("v_separation", 6);

        var dockPanel = new PanelContainer
        {
            Name = "LedgerDockPanel",
            CustomMinimumSize = new Vector2(0.0f, 52.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkEnd,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        dockPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 6));

        _dockRow = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.End,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _dockRow.AddThemeConstantOverride("separation", 4);

        foreach (var (tab, keyText, slug) in LedgerTabDefinitions)
        {
            Button tabButton = HudKeycapFactory.CreateKeycapButton(
                Loc.Get($"hud.tabs.{slug}_short"),
                keyText,
                KeycapAccent.Amber,
                isActive: false,
                placement: KeycapPlacement.Leading,
                padH: 7,
                padV: 6,
                fontSize: 16,
                keycapFontSize: 13,
                name: string.Create(CultureInfo.InvariantCulture, $"DockTab_{tab}"),
                tooltipText: Loc.Get($"hud.tabs.{slug}_full"));
            LedgerTabKind capturedTab = tab;
            tabButton.Pressed += () => _callbacks?.OpenOrSwitchLedger(capturedTab);
            _dockTabButtons[tab] = tabButton;
            _dockRow.AddChild(tabButton);
        }

        dockPanel.AddChild(_dockRow);

        _endTurnButton = CivitasUiTheme.CreateChamferedEndTurnButton();
        CivitasUiTheme.UpdateChamferedEndTurnButton(_endTurnButton, Loc.Get("hud.toolbar.turn"), Loc.Get("hud.toolbar.turn_tooltip"));
        _endTurnButton.Pressed += () => _callbacks?.EndTurn();

        bottomRow.AddChild(dockPanel);
        bottomRow.AddChild(_endTurnButton);

        hub.AddChild(cameraRow);
        hub.AddChild(bottomRow);
        _bottomRightHub = hub;
        root.AddChild(hub);
    }

    internal bool IsPointOverBlockingHud(Vector2 screenPosition)
    {
        if (IsLedgerOpen)
        {
            return true;
        }

        if (_contextCardPanel is { Visible: true } && _contextCardPanel.GetGlobalRect().HasPoint(screenPosition))
        {
            return true;
        }

        if (_cityToolbarPanel is { Visible: true } && _cityToolbarPanel.GetGlobalRect().HasPoint(screenPosition))
        {
            return true;
        }

        if (_planetSiteToolbarPanel is { Visible: true } && _planetSiteToolbarPanel.GetGlobalRect().HasPoint(screenPosition))
        {
            return true;
        }

        if (_topBarFlow is not null && HasPointInVisiblePanelChildren(_topBarFlow, screenPosition))
        {
            return true;
        }

        if (_bottomRightHub is { Visible: true } hub)
        {
            foreach (Node child in hub.GetChildren())
            {
                if (child is Control row && row.Visible && HasPointInVisiblePanelChildren(row, screenPosition))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasPointInVisiblePanelChildren(Control parent, Vector2 screenPosition)
    {
        foreach (Node child in parent.GetChildren())
        {
            if (child is (PanelContainer or Button) && child is Control ctrl && ctrl.Visible && ctrl.GetGlobalRect().HasPoint(screenPosition))
                return true;
        }

        return false;
    }
}
