using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Godot-native HUD displaying the compact top-left status bar and the toggleable F1 PC Command Ledger overlay.
/// </summary>
public partial class CommandLedgerHud : CanvasLayer
{
    private Label _statusLabel = null!;
    private Label _hintsLabel = null!;
    private PanelContainer _ledgerPanel = null!;
    private Tree _ledgerTree = null!;
    private Label _ledgerSubtitle = null!;

    private List<LedgerEntry> _currentEntries = [];
    private MapScale _currentScale = MapScale.Planet;
    private int _sortColumn;
    private bool _sortAscending = true;

    public bool IsLedgerOpen => _ledgerPanel is not null && _ledgerPanel.Visible;

    public override void _Ready()
    {
        BuildTopLeftHud();
        BuildLedgerOverlay();
    }

    internal void UpdateStatus(
        WorldSeed activeSeed,
        MapScale scale,
        CameraViewMode viewMode,
        float yawDegrees,
        float orthoSize,
        PlanetTurnSession session,
        bool isGridVisible,
        HexCoord? selectedCoord)
    {
        if (_statusLabel is null)
        {
            return;
        }

        string scaleLabel = scale switch
        {
            MapScale.Planet => "Earth",
            MapScale.StarSystem => "Star System",
            MapScale.Galaxy => "Galaxy",
            _ => scale.ToString(),
        };

        string cameraLabel = viewMode == CameraViewMode.TopDown2D
            ? "90° 2D"
            : "32° 3D";

        string settlerStatus = session.Settler.IsAlive
            ? string.Create(CultureInfo.InvariantCulture, $"Settler {session.Settler.MovementPoints}/{session.Settler.MaxMovementPoints} MP")
            : "Settler Consumed";

        int camps = session.CountSettlements(SettlementStage.PioneerCamp);
        int cities = session.CountSettlements(SettlementStage.City);
        string gridState = isGridVisible ? "ON" : "OFF";

        string selectedInfo = string.Empty;
        if (selectedCoord.HasValue)
        {
            (int sCol, int sRow) = selectedCoord.Value.ToOffset();
            if (session.Dimensions.IsOffsetInBounds(sCol, sRow))
            {
                if (session.Fog.GetVisibility(sCol, sRow) == VisibilityState.Unexplored)
                {
                    selectedInfo = string.Create(CultureInfo.InvariantCulture, $"  |  Hex ({sCol},{sRow}) Unexplored");
                }
                else
                {
                    TerrainKind terrain = session.GetTerrain(sCol, sRow);
                    SettlementStage stage = session.GetSettlementStage(selectedCoord.Value);
                    string stageSuffix = stage == SettlementStage.None ? string.Empty : $" [{stage}]";
                    selectedInfo = string.Create(CultureInfo.InvariantCulture, $"  |  Hex ({sCol},{sRow}) {terrain}{stageSuffix}");
                }
            }
        }

        int yawRounded = Mathf.RoundToInt(yawDegrees) % 360;
        _statusLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"CIVITAS  |  Seed {activeSeed}  |  Turn {session.TurnNumber}  |  {settlerStatus}  |  Camps: {camps}  Cities: {cities}  |  Grid: {gridState}  |  {scaleLabel} ({cameraLabel}, {yawRounded}°, {orthoSize:0.0}x){selectedInfo}");
    }

    internal void ToggleLedger(IReadOnlyList<LedgerEntry> entries, MapScale activeScale)
    {
        if (_ledgerPanel is null)
        {
            return;
        }

        _ledgerPanel.Visible = !_ledgerPanel.Visible;
        if (_ledgerPanel.Visible)
        {
            PopulateLedger(entries, activeScale);
            _ledgerTree.GrabFocus();
        }
    }

    internal void RefreshLedgerIfOpen(IReadOnlyList<LedgerEntry> entries, MapScale activeScale)
    {
        if (IsLedgerOpen)
        {
            PopulateLedger(entries, activeScale);
        }
    }

    public void CloseLedger()
    {
        if (_ledgerPanel is not null)
        {
            _ledgerPanel.Visible = false;
        }
    }

    private void PopulateLedger(IReadOnlyList<LedgerEntry> entries, MapScale activeScale)
    {
        _currentEntries = [.. entries];
        _currentScale = activeScale;
        RenderSortedEntries();
    }

    private void RenderSortedEntries()
    {
        IEnumerable<LedgerEntry> ordered = _sortColumn switch
        {
            0 => _sortAscending
                ? _currentEntries.OrderBy(static e => e.Category, StringComparer.OrdinalIgnoreCase)
                : _currentEntries.OrderByDescending(static e => e.Category, StringComparer.OrdinalIgnoreCase),
            1 => _sortAscending
                ? _currentEntries.OrderBy(static e => e.Item, StringComparer.OrdinalIgnoreCase)
                : _currentEntries.OrderByDescending(static e => e.Item, StringComparer.OrdinalIgnoreCase),
            2 => _sortAscending
                ? _currentEntries.OrderBy(static e => e.Location, StringComparer.OrdinalIgnoreCase)
                : _currentEntries.OrderByDescending(static e => e.Location, StringComparer.OrdinalIgnoreCase),
            _ => _sortAscending
                ? _currentEntries.OrderBy(static e => e.Status, StringComparer.OrdinalIgnoreCase)
                : _currentEntries.OrderByDescending(static e => e.Status, StringComparer.OrdinalIgnoreCase),
        };

        string sortOrder = _sortAscending ? "ASC" : "DESC";
        string sortColName = _ledgerTree.GetColumnTitle(_sortColumn);
        _ledgerSubtitle.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Active Map Scale: {_currentScale}  —  Entries: {_currentEntries.Count}  |  Sort: {sortColName} ({sortOrder})  (1-4: Sort Column  |  Space: Flip Order  |  Click headers  |  F1/Esc: Close)");

        _ledgerTree.Clear();
        TreeItem root = _ledgerTree.CreateItem();
        TreeItem? firstRow = null;

        foreach (LedgerEntry entry in ordered)
        {
            TreeItem row = _ledgerTree.CreateItem(root);
            row.SetText(0, entry.Category);
            row.SetText(1, entry.Item);
            row.SetText(2, entry.Location);
            row.SetText(3, entry.Status);
            firstRow ??= row;
        }

        firstRow?.Select(0);
    }

    public override void _Input(InputEvent @event)
    {
        if (!IsLedgerOpen || @event is not InputEventKey keyEvent || !keyEvent.Pressed || keyEvent.Echo)
        {
            return;
        }

        if (HandleLedgerSortKey(keyEvent.Keycode))
        {
            GetViewport().SetInputAsHandled();
        }
    }

    private bool HandleLedgerSortKey(Key keycode)
    {
        if (!IsLedgerOpen)
        {
            return false;
        }

        int? targetCol = keycode switch
        {
            Key.Key1 => 0,
            Key.Key2 => 1,
            Key.Key3 => 2,
            Key.Key4 => 3,
            _ => null,
        };

        if (targetCol.HasValue)
        {
            SortByColumn(targetCol.Value);
            return true;
        }

        if (keycode == Key.Space)
        {
            _sortAscending = !_sortAscending;
            RenderSortedEntries();
            return true;
        }

        return false;
    }

    private void OnColumnTitleClicked(long column, long mouseButtonIndex)
    {
        if (mouseButtonIndex != (long)MouseButton.Left)
        {
            return;
        }

        SortByColumn((int)column);
    }

    private void SortByColumn(int colIndex)
    {
        if (_sortColumn == colIndex)
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _sortColumn = colIndex;
            _sortAscending = true;
        }

        RenderSortedEntries();
    }

    private void BuildTopLeftHud()
    {
        var panel = new PanelContainer
        {
            Name = "TopHudBar",
            OffsetLeft = 16.0f,
            OffsetTop = 16.0f,
        };
        panel.AddThemeStyleboxOverride("panel", CreateSlateStyleBox(new Color(0.07f, 0.10f, 0.14f, 0.90f), new Color(0.20f, 0.72f, 0.86f, 0.90f), 12));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);

        _statusLabel = new Label
        {
            Text = "CIVITAS  |  Seed --  |  Turn 1  |  Settler 2/2 MP  |  Camps: 0  Cities: 0  |  Grid: ON",
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 15);
        _statusLabel.AddThemeColorOverride("font_color", new Color(0.94f, 0.96f, 0.98f));

        _hintsLabel = new Label
        {
            Text = "LMB: Move/Select  |  B: Settle  |  U: Upgrade City  |  Space: End Turn  |  N: New Seed  |  G: Grid  |  WASD/MMB: Pan  |  Q/E/RMB: Rotate  |  Tab: 3D↔2D  |  1/2/3: Scale  |  F1: Ledger  |  R: Reset",
        };
        _hintsLabel.AddThemeFontSizeOverride("font_size", 12);
        _hintsLabel.AddThemeColorOverride("font_color", new Color(0.70f, 0.82f, 0.92f));

        vbox.AddChild(_statusLabel);
        vbox.AddChild(_hintsLabel);
        panel.AddChild(vbox);
        AddChild(panel);
    }

    private void BuildLedgerOverlay()
    {
        _ledgerPanel = new PanelContainer
        {
            Name = "CommandLedgerPanel",
            Visible = false,
            AnchorLeft = 0.12f,
            AnchorRight = 0.88f,
            AnchorTop = 0.14f,
            AnchorBottom = 0.86f,
        };
        _ledgerPanel.AddThemeStyleboxOverride("panel", CreateSlateStyleBox(new Color(0.06f, 0.09f, 0.13f, 0.95f), new Color(0.20f, 0.84f, 0.96f, 0.90f), 16));

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);

        var title = new Label
        {
            Text = "F1 — COMMAND LEDGER (WORLD, UNITS, SETTLEMENTS & BORDERS)",
        };
        title.AddThemeFontSizeOverride("font_size", 18);
        title.AddThemeColorOverride("font_color", new Color(0.32f, 0.92f, 1.00f));

        _ledgerSubtitle = new Label
        {
            Text = "Active Map Scale: Planet",
        };
        _ledgerSubtitle.AddThemeFontSizeOverride("font_size", 13);
        _ledgerSubtitle.AddThemeColorOverride("font_color", new Color(0.72f, 0.81f, 0.90f));

        _ledgerTree = new Tree
        {
            Columns = 4,
            ColumnTitlesVisible = true,
            HideRoot = true,
            FocusMode = Control.FocusModeEnum.All,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SelectMode = Tree.SelectModeEnum.Row,
        };
        _ledgerTree.SetColumnTitle(0, "Category");
        _ledgerTree.SetColumnTitle(1, "Entity / Structure");
        _ledgerTree.SetColumnTitle(2, "Hex (Col, Row)");
        _ledgerTree.SetColumnTitle(3, "Status / Details");
        _ledgerTree.SetColumnExpandRatio(0, 1);
        _ledgerTree.SetColumnExpandRatio(1, 2);
        _ledgerTree.SetColumnExpandRatio(2, 1);
        _ledgerTree.SetColumnExpandRatio(3, 3);
        _ledgerTree.AddThemeColorOverride("font_color", new Color(0.90f, 0.93f, 0.96f));
        _ledgerTree.AddThemeColorOverride("title_button_color", new Color(0.78f, 0.86f, 0.94f));
        _ledgerTree.ColumnTitleClicked += OnColumnTitleClicked;

        vbox.AddChild(title);
        vbox.AddChild(_ledgerSubtitle);
        vbox.AddChild(_ledgerTree);
        _ledgerPanel.AddChild(vbox);
        AddChild(_ledgerPanel);
    }

    private static StyleBoxFlat CreateSlateStyleBox(Color bgColor, Color borderColor, int padding)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = borderColor,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = padding,
            ContentMarginRight = padding,
            ContentMarginTop = padding - 2,
            ContentMarginBottom = padding - 2,
        };
    }
}
