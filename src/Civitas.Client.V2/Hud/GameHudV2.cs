using System.Globalization;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.Rendering;
using Civitas.Client.V2.World;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class GameHudV2 : CanvasLayer
{
    private Label _worldStatusLabel = null!;
    private Label _selectionLabel = null!;
    private Label _resourceHoverLabel = null!;
    private Button _foundButton = null!;
    private HBoxContainer _planetActionsBar = null!;
    private HBoxContainer _cityActionsBar = null!;
    private HBoxContainer _spaceActionsBar = null!;

    public event Action? FoundSettlementRequested;
    public event Action? EndTurnRequested;
    public event Action<CameraPresetV2>? CameraPresetRequested;
    public event Action? AtmosphereToggleRequested;
    public event Action? HexGridToggleRequested;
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
            SceneScaleV2.City => "0 Stadt (Gridless)",
            SceneScaleV2.SolarSystem => "2 Sternsystem (Sol)",
            SceneScaleV2.Galaxy => "3 Galaxie (Milchstraße)",
            _ => $"{worldName} ({gridWidth}×{gridHeight})",
        };
        _worldStatusLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Runde {turnNumber}  |  {scaleTag}  |  Siedlungen: {settlementCount}  |  Nahrung {food} · Mat {materials} · Energie {energy} · Credits {credits}");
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
            _resourceHoverLabel.Text = $"Ressource: {tooltip}";
        }
    }

    private void BuildTopWorldBar()
    {
        var panel = new PanelContainer { Position = new Vector2(16, 118) };
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        AddChild(panel);

        var vbox = new VBoxContainer();
        panel.AddChild(vbox);

        _worldStatusLabel = new Label { Text = "Runde 1 | Erde" };
        _worldStatusLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.91f, 0.76f));
        _worldStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_worldStatusLabel);

        _selectionLabel = new Label { Text = "Siedler-Familie bereit" };
        _selectionLabel.AddThemeColorOverride("font_color", new Color(0.76f, 0.86f, 0.94f));
        _selectionLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_selectionLabel);

        _resourceHoverLabel = new Label { Text = string.Empty, Visible = false };
        _resourceHoverLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.86f, 0.44f));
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
            OffsetLeft = -920,
            OffsetRight = -16,
            OffsetTop = 16,
            OffsetBottom = 64,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        AddChild(anchor);

        var panel = new PanelContainer
        {
            AnchorLeft = 1f,
            AnchorRight = 1f,
            GrowHorizontal = Control.GrowDirection.Begin,
        };
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        anchor.AddChild(panel);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 5);
        panel.AddChild(hbox);

        AddNavButton(hbox, "0 Stadt", isPrimary: true, () => ScaleRequested?.Invoke(SceneScaleV2.City));
        AddNavButton(hbox, "1 Planet", isPrimary: true, () => ScaleRequested?.Invoke(SceneScaleV2.Planet));
        AddNavButton(hbox, "2 System", isPrimary: true, () => ScaleRequested?.Invoke(SceneScaleV2.SolarSystem));
        AddNavButton(hbox, "3 Galaxie", isPrimary: true, () => ScaleRequested?.Invoke(SceneScaleV2.Galaxy));
        AddNavButton(hbox, "Erde", isPrimary: false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Earth));
        AddNavButton(hbox, "Mars", isPrimary: false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Mars));
        AddNavButton(hbox, "Mond", isPrimary: false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Moon));
        AddNavButton(hbox, "Exoplanet", isPrimary: false, () => WorldThemeRequested?.Invoke(WorldThemeV2.Exoplanet));
        AddNavButton(hbox, "Forschung [F6]", isPrimary: true, () => TechTreeToggleRequested?.Invoke());
    }

    private void BuildBottomActionBar()
    {
        var anchor = new Control
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 1f,
            AnchorBottom = 1f,
            OffsetTop = -68,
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

        var panel = new PanelContainer();
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        center.AddChild(panel);

        var stack = new VBoxContainer();
        panel.AddChild(stack);

        // Planet actions row
        _planetActionsBar = new HBoxContainer();
        _planetActionsBar.AddThemeConstantOverride("separation", 8);
        stack.AddChild(_planetActionsBar);

        _foundButton = CreateActionButton("Siedlung gründen [B]", isPrimary: true);
        _foundButton.Pressed += () => FoundSettlementRequested?.Invoke();
        _planetActionsBar.AddChild(_foundButton);

        AddNavButton(_planetActionsBar, "Runde beenden [Enter]", isPrimary: true, () => EndTurnRequested?.Invoke());
        AddNavButton(_planetActionsBar, "Strategisch [Home]", false, () => CameraPresetRequested?.Invoke(CameraPresetV2.Strategic));
        AddNavButton(_planetActionsBar, "Mid [PgUp]", false, () => CameraPresetRequested?.Invoke(CameraPresetV2.Mid));
        AddNavButton(_planetActionsBar, "Hero [End]", false, () => CameraPresetRequested?.Invoke(CameraPresetV2.Hero));
        AddNavButton(_planetActionsBar, "[F8] Licht", false, () => AtmosphereToggleRequested?.Invoke());
        AddNavButton(_planetActionsBar, "[G] Hex-Gitter", false, () => HexGridToggleRequested?.Invoke());

        // Gridless 0-Stadt actions row
        _cityActionsBar = new HBoxContainer { Visible = false };
        _cityActionsBar.AddThemeConstantOverride("separation", 8);
        stack.AddChild(_cityActionsBar);

        AddNavButton(_cityActionsBar, "+ Versammlungsplatz", true, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.GatheringHall));
        AddNavButton(_cityActionsBar, "+ Ur-Hütte", true, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.UrHut));
        AddNavButton(_cityActionsBar, "+ Schafweide", true, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.SheepPasture));
        AddNavButton(_cityActionsBar, "Inspektion", false, () => CityBuildKindRequested?.Invoke(CityBuildingKindV2.None));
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

    private static void AddNavButton(HBoxContainer parent, string text, bool isPrimary, Action onClick)
    {
        Button btn = CreateActionButton(text, isPrimary);
        btn.Pressed += onClick;
        parent.AddChild(btn);
    }

    private static Button CreateActionButton(string text, bool isPrimary = false)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
        };
        btn.AddThemeFontSizeOverride("font_size", 12);

        var normal = new StyleBoxFlat
        {
            BgColor = isPrimary ? new Color(0.18f, 0.34f, 0.44f, 0.92f) : new Color(0.11f, 0.16f, 0.22f, 0.88f),
            BorderColor = isPrimary ? new Color(0.92f, 0.78f, 0.45f, 0.72f) : new Color(0.55f, 0.66f, 0.76f, 0.38f),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 6,
            ContentMarginBottom = 6,
        };

        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = isPrimary ? new Color(0.24f, 0.44f, 0.56f, 0.96f) : new Color(0.18f, 0.25f, 0.34f, 0.94f);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", hover);
        btn.AddThemeColorOverride("font_color", new Color(0.95f, 0.96f, 0.98f));
        return btn;
    }

    private static StyleBoxFlat CreatePanelStyle() => new()
    {
        BgColor = new Color(0.06f, 0.09f, 0.13f, 0.80f),
        BorderColor = new Color(0.62f, 0.72f, 0.82f, 0.36f),
        BorderWidthLeft = 1,
        BorderWidthTop = 1,
        BorderWidthRight = 1,
        BorderWidthBottom = 1,
        CornerRadiusTopLeft = 6,
        CornerRadiusTopRight = 6,
        CornerRadiusBottomLeft = 6,
        CornerRadiusBottomRight = 6,
        ContentMarginLeft = 12,
        ContentMarginRight = 12,
        ContentMarginTop = 7,
        ContentMarginBottom = 7,
    };
}
