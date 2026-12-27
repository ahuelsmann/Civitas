using System.Globalization;
using Civitas.Client.V2.World;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class ContextCardV2Hud : CanvasLayer
{
    private UiSettingsStateV2 _settings = new();
    private PanelContainer _cardPanel = null!;
    private Label _headerLabel = null!;
    private Label _subLabel = null!;
    private Label _yieldLabel = null!;
    private HBoxContainer _recruitRow = null!;
    private HBoxContainer _improveRow = null!;
    private HBoxContainer _spaceOpsRow = null!;
    private Label _spaceHintLabel = null!;

    private Button _btnRecruitWarrior = null!;
    private Button _btnRecruitScout = null!;
    private Button _btnRecruitSettler = null!;
    private Button _btnRecruitRoad = null!;
    private Button _btnUpgradeCity = null!;

    private Button _btnBuildFarm = null!;
    private Button _btnBuildMine = null!;
    private Button _btnBuildRoad = null!;

    private Button _btnSpaceport = null!;
    private Button _btnProbe = null!;
    private Button _btnColony = null!;
    private Button _btnBuoy = null!;
    private Button _btnMining = null!;

    public event Action<UnitKind>? RecruitRequested;
    public event Action? UpgradeSettlementRequested;
    public event Action<TileImprovementKind>? BuildImprovementRequested;
    public event Action? BuildRoadRequested;
    public event Action? BuildSpaceportRequested;
    public event Action? LaunchProbeRequested;
    public event Action? LaunchColonyShipRequested;
    public event Action? LaunchBuoyRequested;
    public event Action? LaunchMiningVesselRequested;

    public override void _Ready()
    {
        Name = "ContextCardV2Hud";
        Layer = 13;
        BuildUi();
    }

    public void ApplySettings(UiSettingsStateV2 settings)
    {
        _settings = settings;
        if (_cardPanel is null) return;

        UiThemeModeV2 theme = _settings.Theme;
        _cardPanel.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme));
        _headerLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        _subLabel.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        _yieldLabel.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));
        _spaceHintLabel.AddThemeColorOverride("font_color", UiStyleV2.TextMuted(theme));

        _btnRecruitWarrior.Text = _settings.T("+ Krieger", "+ Warrior");
        _btnRecruitScout.Text = _settings.T("+ Späher", "+ Scout");
        _btnRecruitSettler.Text = _settings.T("+ Siedler", "+ Settler");
        _btnRecruitRoad.Text = _settings.T("+ Straßenbauer", "+ Road Builder");
        _btnUpgradeCity.Text = _settings.T("Ausbau → Stadt", "Upgrade → City");

        _btnBuildFarm.Text = _settings.T("Farm", "Farm");
        _btnBuildMine.Text = _settings.T("Mine", "Mine");
        _btnBuildRoad.Text = _settings.T("Straße", "Road");

        _btnSpaceport.Text = _settings.T("[K] Raumhafen", "[K] Spaceport");
        _btnProbe.Text = _settings.T("[P] Sonde", "[P] Probe");
        _btnColony.Text = _settings.T("[C] Kolonieschiff", "[C] Colony Ship");
        _btnBuoy.Text = _settings.T("Boje", "Buoy");
        _btnMining.Text = _settings.T("Bergbau", "Mining");

        foreach (Button b in new[]
        {
            _btnRecruitWarrior, _btnRecruitScout, _btnRecruitSettler, _btnRecruitRoad,
            _btnBuildFarm, _btnBuildMine, _btnBuildRoad, _btnBuoy, _btnMining,
        })
        {
            UiStyleV2.ApplyButtonStyle(b, theme, isPrimary: false);
        }

        foreach (Button b in new[] { _btnUpgradeCity, _btnSpaceport, _btnProbe, _btnColony })
        {
            UiStyleV2.ApplyButtonStyle(b, theme, isPrimary: true);
        }
    }

    public void UpdateContext(
        CoreWorldAdapterV2 adapter,
        SceneScaleV2 scale,
        HexCoordV2? selectedHex,
        int? selectedUnitId)
    {
        if (_cardPanel is null) return;

        bool show = scale == SceneScaleV2.Planet && adapter.Theme == WorldThemeV2.Earth;
        _cardPanel.Visible = show;
        if (!show) return;

        PlanetTurnSession session = adapter.ActiveSession;
        HexCoordV2 focusHex = selectedHex ?? adapter.StartingHex;
        HexCoord coreHex = focusHex.ToCore();
        (int col, int row) = coreHex.ToOffset();

        PlanetaryUnitState? unit = selectedUnitId.HasValue && session.TryGetUnit(selectedUnitId.Value, out PlanetaryUnitState? u) && u.IsAlive
            ? u
            : adapter.FindPlayerUnitAt(focusHex);
        SettlementStage stage = session.GetSettlementStage(coreHex);
        TerrainKind terrain = session.GetTerrain(coreHex);
        TileImprovementKind imp = session.GetTileImprovement(coreHex);
        TileYieldInfoV2 y = adapter.GetTileYield(focusHex);

        if (stage != SettlementStage.None)
        {
            string stageText = stage == SettlementStage.City
                ? _settings.T("Stadt", "City")
                : _settings.T("Ur-Siedlung / Pionierlager", "Pioneer Camp");
            _headerLabel.Text = $"{stageText}  ({col}, {row})";
            _subLabel.Text = $"{CoreWorldAdapterV2.GetGermanTerrainName(terrain)}  ·  {_settings.T("Ausbau", "Improvement")}: {CoreWorldAdapterV2.GetGermanImprovementName(imp)}";
        }
        else if (unit is not null)
        {
            _headerLabel.Text = $"{CoreWorldAdapterV2.GetGermanUnitName(unit.Kind)} #{unit.Id}  ({col}, {row})";
            _subLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"MP {unit.MovementPoints}/{unit.MaxMovementPoints} · HP {unit.Health}/{PlanetaryUnitState.MaxHealth} · {CoreWorldAdapterV2.GetGermanTerrainName(terrain)}");
        }
        else if (session.IsRivalSettlementTile(coreHex) || session.IsRivalBorderTile(coreHex))
        {
            _headerLabel.Text = _settings.T($"Rivalen-Gebiet ({col}, {row})", $"Rival Territory ({col}, {row})");
            _subLabel.Text = $"{CoreWorldAdapterV2.GetGermanTerrainName(terrain)} · {_settings.T("Fremde Grenze", "Foreign Border")}";
        }
        else
        {
            _headerLabel.Text = $"{CoreWorldAdapterV2.GetGermanTerrainName(terrain)}  ({col}, {row})";
            _subLabel.Text = $"{_settings.T("Ausbau", "Improvement")}: {CoreWorldAdapterV2.GetGermanImprovementName(imp)}";
        }

        _yieldLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{_settings.T("Ertrag", "Yield")}: +{y.Food} Nahrung · +{y.Materials} Mat · +{y.Energy} Energie · +{y.Credits} Credits");

        bool hasAnySettlement = session.Settlements.Count > 0;
        _recruitRow.Visible = hasAnySettlement;
        _btnUpgradeCity.Visible = stage == SettlementStage.PioneerCamp;

        _improveRow.Visible = true;
        _btnBuildFarm.Disabled = !session.CanBuildTileImprovement(coreHex, TileImprovementKind.Farm, checkCost: true);
        _btnBuildMine.Disabled = !session.CanBuildTileImprovement(coreHex, TileImprovementKind.Mine, checkCost: true);
        _btnBuildRoad.Disabled = unit is null || unit.Kind != UnitKind.RoadBuilder;

        // Space Operations status
        bool spaceEra = session.HasSpaceEraUnlocked();
        bool hasPort = session.HasSpaceport;
        _btnSpaceport.Disabled = hasPort;
        _spaceHintLabel.Text = hasPort
            ? _settings.T("Raumhafen aktiv — Raumsonde [P], Kolonieschiff [C], Boje & Bergbau bereit", "Spaceport active — Probe [P], Colony Ship [C], Buoy & Mining ready")
            : (spaceEra
                ? _settings.T("Raumfahrt-Epoche aktiv — [K] Raumhafen errichten", "Space Era unlocked — Press [K] to build Spaceport")
                : _settings.T("Raumfahrt: Erst Raumfahrt-Tech in [F6] erforschen, dann [K] Raumhafen", "Space Ops: Unlock Space Tech in [F6], then build [K] Spaceport"));
    }

    private void BuildUi()
    {
        var anchor = new Control
        {
            AnchorLeft = 0f,
            AnchorRight = 0f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetLeft = 16,
            OffsetRight = 468,
            OffsetTop = -238,
            OffsetBottom = -78,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(anchor);

        _cardPanel = new PanelContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorBottom = 1f,
            GrowVertical = Control.GrowDirection.Begin,
        };
        _cardPanel.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(UiThemeModeV2.Dark));
        anchor.AddChild(_cardPanel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 5);
        _cardPanel.AddChild(vbox);

        _headerLabel = new Label { Text = "Kontext" };
        _headerLabel.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(_headerLabel);

        _subLabel = new Label { Text = string.Empty };
        _subLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_subLabel);

        _yieldLabel = new Label { Text = string.Empty };
        _yieldLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_yieldLabel);

        // Settlement recruitment row
        _recruitRow = new HBoxContainer();
        _recruitRow.AddThemeConstantOverride("separation", 5);
        vbox.AddChild(_recruitRow);

        _btnRecruitWarrior = AddCompactBtn(_recruitRow, "+ Krieger", false, () => RecruitRequested?.Invoke(UnitKind.Warrior));
        _btnRecruitScout = AddCompactBtn(_recruitRow, "+ Späher", false, () => RecruitRequested?.Invoke(UnitKind.Scout));
        _btnRecruitSettler = AddCompactBtn(_recruitRow, "+ Siedler", false, () => RecruitRequested?.Invoke(UnitKind.Settler));
        _btnRecruitRoad = AddCompactBtn(_recruitRow, "+ Straßenbauer", false, () => RecruitRequested?.Invoke(UnitKind.RoadBuilder));
        _btnUpgradeCity = AddCompactBtn(_recruitRow, "Ausbau → Stadt", true, () => UpgradeSettlementRequested?.Invoke());

        // Tile improvement row
        _improveRow = new HBoxContainer();
        _improveRow.AddThemeConstantOverride("separation", 5);
        vbox.AddChild(_improveRow);

        _btnBuildFarm = AddCompactBtn(_improveRow, "Farm", false, () => BuildImprovementRequested?.Invoke(TileImprovementKind.Farm));
        _btnBuildMine = AddCompactBtn(_improveRow, "Mine", false, () => BuildImprovementRequested?.Invoke(TileImprovementKind.Mine));
        _btnBuildRoad = AddCompactBtn(_improveRow, "Straße", false, () => BuildRoadRequested?.Invoke());

        // Space Ops row
        _spaceOpsRow = new HBoxContainer();
        _spaceOpsRow.AddThemeConstantOverride("separation", 5);
        vbox.AddChild(_spaceOpsRow);

        _btnSpaceport = AddCompactBtn(_spaceOpsRow, "[K] Raumhafen", true, () => BuildSpaceportRequested?.Invoke());
        _btnProbe = AddCompactBtn(_spaceOpsRow, "[P] Sonde", true, () => LaunchProbeRequested?.Invoke());
        _btnColony = AddCompactBtn(_spaceOpsRow, "[C] Kolonieschiff", true, () => LaunchColonyShipRequested?.Invoke());
        _btnBuoy = AddCompactBtn(_spaceOpsRow, "Boje", false, () => LaunchBuoyRequested?.Invoke());
        _btnMining = AddCompactBtn(_spaceOpsRow, "Bergbau", false, () => LaunchMiningVesselRequested?.Invoke());

        _spaceHintLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _spaceHintLabel.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(_spaceHintLabel);

        ApplySettings(_settings);
    }

    private static Button AddCompactBtn(HBoxContainer parent, string text, bool isPrimary, Action onClick)
    {
        Button btn = UiStyleV2.CreateButton(text, UiThemeModeV2.Dark, isPrimary, fontSize: 11);
        btn.Pressed += onClick;
        parent.AddChild(btn);
        return btn;
    }
}
