using System.Globalization;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class GameHudV2 : CanvasLayer
{
    private UiSettingsStateV2 _settings = new();

    private PanelContainer _topWorldPanel = null!;
    private PanelContainer _topNavPanel = null!;
    private PanelContainer _bottomBarPanel = null!;
    private PanelContainer _toastPanel = null!;
    private Label _toastLabel = null!;
    private double _toastTimer;

    private Label _worldStatusLabel = null!;
    private Label _selectionLabel = null!;
    private Label _resourceHoverLabel = null!;
    private Button _foundButton = null!;
    private Button _yieldsButton = null!;
    private Button _compassButton = null!;
    private Button _ledgerButton = null!;
    private Button _techButton = null!;
    private Button _menuButton = null!;
    private Button _endTurnButton = null!;
    private Button _hexGridButton = null!;
    private Button _atmoButton = null!;
    private HBoxContainer _planetActionsBar = null!;
    private HBoxContainer _cityActionsBar = null!;
    private HBoxContainer _spaceActionsBar = null!;
    private readonly List<(Button Btn, bool Primary)> _allButtons = [];

    public event Action? FoundSettlementRequested;
    public event Action? EndTurnRequested;
    public event Action<CameraPresetV2>? CameraPresetRequested;
    public event Action? AtmosphereToggleRequested;
    public event Action? HexGridToggleRequested;
    public event Action? YieldsToggleRequested;
    public event Action? CompassResetRequested;
    public event Action? LedgerToggleRequested;
    public event Action? PauseMenuToggleRequested;
    public event Action<SceneScaleV2>? ScaleRequested;
    public event Action<WorldThemeV2>? WorldThemeRequested;
    public event Action? TechTreeToggleRequested;
    public event Action<CityBuildingKindV2>? CityBuildKindRequested;

    public override void _Ready()
    {
        Name = "GameHudV2";
        Layer = 12;

        BuildTopWorldBar();
        BuildTopRightNavigationBar();
        BuildBottomActionBar();
        BuildToastBanner();
        ApplySettings(_settings);
    }

    public override void _Process(double delta)
    {
        if (_toastTimer > 0.0)
        {
            _toastTimer -= delta;
            if (_toastTimer <= 0.0 && _toastPanel is not null)
            {
                _toastPanel.Visible = false;
            }
        }
    }

    public void ShowToast(string message, double durationSeconds = 3.2)
    {
        if (_toastPanel is null || _toastLabel is null) return;
        _toastLabel.Text = message;
        _toastPanel.Visible = true;
        _toastTimer = durationSeconds;
    }

    public void ApplySettings(UiSettingsStateV2 settings)
    {
        _settings = settings;
        if (_topWorldPanel is null) return;

        UiThemeModeV2 theme = _settings.Theme;
        _topWorldPanel.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme));
        _topNavPanel.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme));
        _bottomBarPanel.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme));
        _toastPanel.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme, elevated: false));

        _worldStatusLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        _selectionLabel.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));
        _resourceHoverLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        _toastLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));

        _ledgerButton.Text = _settings.T("Kommandobuch [F1]", "Ledger [F1]");
        _techButton.Text = _settings.T("Forschung [F6]", "Tech [F6]");
        _menuButton.Text = _settings.T("Menü [Esc]", "Menu [Esc]");
        _foundButton.Text = _settings.T("Siedlung gründen [B]", "Found Camp [B]");
        _endTurnButton.Text = _settings.T("Runde beenden [Enter]", "End Turn [Enter]");
        _yieldsButton.Text = _settings.T("[Y] Erträge", "[Y] Yields");
        _hexGridButton.Text = _settings.T("[G] Hex-Gitter", "[G] Hex Grid");
        _atmoButton.Text = _settings.T("[F8] Licht", "[F8] Light");
        _compassButton.Text = _settings.T("N ↑ Nord", "N ↑ North");

        foreach ((Button btn, bool primary) in _allButtons)
        {
            UiStyleV2.ApplyButtonStyle(btn, theme, isPrimary: primary);
        }
    }

    public void SetYieldsActive(bool active)
    {
        if (_yieldsButton is not null)
        {
            UiStyleV2.ApplyButtonStyle(_yieldsButton, _settings.Theme, isPrimary: false, isActive: active);
        }
    }

    public void UpdateTurnAndWorld(
        string worldName,
        int gridWidth,
        int gridHeight,
        int turnNumber,
        int food,
        int materials,
        int energy,
        int credits,
        int settlementCount,
        string selectionSummary,
        bool canFoundSettlement,
        SceneScaleV2 activeScale)
    {
        string scaleTag = activeScale switch
        {
            SceneScaleV2.City => _settings.T("0 Stadt (Gridless)", "0 City (Gridless)"),
            SceneScaleV2.SolarSystem => _settings.T("2 Sternsystem (Sol)", "2 Star System (Sol)"),
            SceneScaleV2.Galaxy => _settings.T("3 Galaxie (Milchstraße)", "3 Galaxy (Milky Way)"),
            _ => $"{worldName} ({gridWidth}×{gridHeight})",
        };
        _worldStatusLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{_settings.T("Runde", "Turn")} {turnNumber}  |  {scaleTag}  |  {_settings.T("Siedlungen", "Settlements")}: {settlementCount}  |  {_settings.T("Nahrung", "Food")} {food} · Mat {materials} · {_settings.T("Energie", "Energy")} {energy} · Credits {credits}");
        _selectionLabel.Text = selectionSummary;
        _foundButton.Disabled = !canFoundSettlement;

        _planetActionsBar.Visible = activeScale == SceneScaleV2.Planet;
        _cityActionsBar.Visible = activeScale == SceneScaleV2.City;
        _spaceActionsBar.Visible = activeScale is SceneScaleV2.SolarSystem or SceneScaleV2.Galaxy;
    }

    public void SetHoverResourceTooltip(string? tooltip)
    {
        if (_resourceHoverLabel is null) return;
        bool hasText = !string.IsNullOrEmpty(tooltip);
        _resourceHoverLabel.Visible = hasText;
        if (hasText)
        {
            _resourceHoverLabel.Text = $"{_settings.T("Ressource", "Resource")}: {tooltip}";
        }
    }

    private void BuildTopWorldBar()
    {
        _topWorldPanel = new PanelContainer { Position = new Vector2(16, 118) };
        AddChild(_topWorldPanel);

        var vbox = new VBoxContainer();
        _topWorldPanel.AddChild(vbox);

        _worldStatusLabel = new Label { Text = "Runde 1 | Erde" };
        _worldStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_worldStatusLabel);

        _selectionLabel = new Label { Text = "Siedler-Familie bereit" };
        _selectionLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_selectionLabel);

        _resourceHoverLabel = new Label { Text = string.Empty, Visible = false };
        _resourceHoverLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_resourceHoverLabel);
    }

    private void BuildTopRightNavigationBar()
    {
        var anchor = new Control
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetLeft = -1060,
            OffsetRight = -16,
            OffsetTop = 16,
            OffsetBottom = 64,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(anchor);

        _topNavPanel = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            GrowHorizontal = Control.GrowDirection.Begin,
        };
        anchor.AddChild(_topNavPanel);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 5);
        _topNavPanel.AddChild(hbox);

        AddNavButton(hbox, "0 Stadt", true, () => ScaleRequested?.Invoke(SceneScaleV2.City));
        AddNavButton(hbox, "1 Planet", true, () => ScaleRequested?.Invoke(SceneScaleV2.Planet));
        AddNavButton(hbox, "2 System", true, () => ScaleRequested?.Invoke(SceneScaleV2.SolarSystem));
        AddNavButton(hbox, "3 Galaxie", true, () => ScaleRequested?.Invoke(SceneScaleV2.Galaxy));
        AddNavButton(hbox, "Erde", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Earth));
        AddNavButton(hbox, "Mars", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Mars));
        AddNavButton(hbox, "Mond", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Moon));
        AddNavButton(hbox, "Exo", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Exoplanet));
        _ledgerButton = AddNavButton(hbox, "Kommandobuch [F1]", true, () => LedgerToggleRequested?.Invoke());
        _techButton = AddNavButton(hbox, "Forschung [F6]", true, () => TechTreeToggleRequested?.Invoke());
        _menuButton = AddNavButton(hbox, "Menü [Esc]", false, () => PauseMenuToggleRequested?.Invoke());
    }

    private void BuildBottomActionBar()
    {
        var anchor = new Control
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetTop = -66,
            OffsetBottom = -16,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(anchor);

        var center = new CenterContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        anchor.AddChild(center);

        _bottomBarPanel = new PanelContainer();
        center.AddChild(_bottomBarPanel);

        var stack = new VBoxContainer();
        _bottomBarPanel.AddChild(stack);

        // Planet actions row
        _planetActionsBar = new HBoxContainer();
        _planetActionsBar.AddThemeConstantOverride("separation", 7);
        stack.AddChild(_planetActionsBar);

        _foundButton = AddNavButton(_planetActionsBar, "Siedlung gründen [B]", true, () => FoundSettlementRequested?.Invoke());
        _endTurnButton = AddNavButton(_planetActionsBar, "Runde beenden [Enter]", true, () => EndTurnRequested?.Invoke());
        AddNavButton(_planetActionsBar, "Strategisch [Home]", false, () => CameraPresetRequested?.Invoke(CameraPresetV2.Strategic));
        AddNavButton(_planetActionsBar, "Mid [PgUp]", false, () => CameraPresetRequested?.Invoke(CameraPresetV2.Mid));
        AddNavButton(_planetActionsBar, "Hero [End]", false, () => CameraPresetRequested?.Invoke(CameraPresetV2.Hero));
        _compassButton = AddNavButton(_planetActionsBar, "N ↑ Nord", false, () => CompassResetRequested?.Invoke());
        _yieldsButton = AddNavButton(_planetActionsBar, "[Y] Erträge", false, () => YieldsToggleRequested?.Invoke());
        _atmoButton = AddNavButton(_planetActionsBar, "[F8] Licht", false, () => AtmosphereToggleRequested?.Invoke());
        _hexGridButton = AddNavButton(_planetActionsBar, "[G] Hex-Gitter", false, () => HexGridToggleRequested?.Invoke());

        // Gridless 0-Stadt actions row
        _cityActionsBar = new HBoxContainer { Visible = false };
        _cityActionsBar.AddThemeConstantOverride("separation", 8);
        stack.AddChild(_cityActionsBar);

        AddNavButton(_cityActionsBar, "+ Versammlungsplatz", true, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.GatheringHall));
        AddNavButton(_cityActionsBar, "+ Ur-Hütte", true, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.UrHut));
        AddNavButton(_cityActionsBar, "+ Schafweide", true, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.SheepPasture));
        AddNavButton(_cityActionsBar, "Inspektion", false, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.None));
        AddNavButton(_cityActionsBar, "N ↑ Nord", false, () => CompassResetRequested?.Invoke());
        AddNavButton(_cityActionsBar, "Forschung [F6]", false, () => TechTreeToggleRequested?.Invoke());
        AddNavButton(_cityActionsBar, "Zurück zum Planet [1]", false, () => ScaleRequested?.Invoke(SceneScaleV2.Planet));

        // Space scales (2 Sternsystem / 3 Galaxie) actions row
        _spaceActionsBar = new HBoxContainer { Visible = false };
        _spaceActionsBar.AddThemeConstantOverride("separation", 8);
        stack.AddChild(_spaceActionsBar);

        AddNavButton(_spaceActionsBar, "Runde beenden [Enter]", true, () => EndTurnRequested?.Invoke());
        AddNavButton(_spaceActionsBar, "1 Planet (Erde)", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Earth));
        AddNavButton(_spaceActionsBar, "Mars", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Mars));
        AddNavButton(_spaceActionsBar, "Mond", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Moon));
        AddNavButton(_spaceActionsBar, "Exoplanet", false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Exoplanet));
        AddNavButton(_spaceActionsBar, "2 Sternsystem [2]", false, () => ScaleRequested?.Invoke(SceneScaleV2.SolarSystem));
        AddNavButton(_spaceActionsBar, "3 Galaxie [3]", false, () => ScaleRequested?.Invoke(SceneScaleV2.Galaxy));
    }

    private void BuildToastBanner()
    {
        var anchor = new Control
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 0f,
            OffsetTop = 70,
            OffsetBottom = 108,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(anchor);

        var center = new CenterContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        anchor.AddChild(center);

        _toastPanel = new PanelContainer { Visible = false };
        center.AddChild(_toastPanel);

        _toastLabel = new Label { Text = string.Empty };
        _toastLabel.AddThemeFontSizeOverride("font_size", 12);
        _toastPanel.AddChild(_toastLabel);
    }

    private Button AddNavButton(HBoxContainer parent, string text, bool isPrimary, Action onClick)
    {
        Button btn = UiStyleV2.CreateButton(text, _settings.Theme, isPrimary, fontSize: 12);
        btn.Pressed += onClick;
        parent.AddChild(btn);
        _allButtons.Add((btn, isPrimary));
        return btn;
    }
}
