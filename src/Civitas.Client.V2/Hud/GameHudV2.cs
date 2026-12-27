using System.Globalization;
using Civitas.Client.V2.Camera;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class GameHudV2 : CanvasLayer
{
    private Label _worldStatusLabel = null!;
    private Label _selectionLabel = null!;
    private Button _foundButton = null!;
    private Button _endTurnButton = null!;

    public event Action? FoundSettlementRequested;
    public event Action? EndTurnRequested;
    public event Action<CameraPresetV2>? CameraPresetRequested;
    public event Action? AtmosphereToggleRequested;
    public event Action? HexGridToggleRequested;

    public override void _Ready()
    {
        Name = "GameHudV2";
        Layer = 12;

        BuildTopWorldBar();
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
        bool canFoundSettlement)
    {
        _worldStatusLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Runde {turnNumber}  |  {worldName} ({gridWidth}×{gridHeight})  |  Siedlungen: {settlementCount}  |  Nahrung {food} · Mat {materials} · Energie {energy} · Credits {credits}");
        _selectionLabel.Text = selectionSummary;
        _foundButton.Disabled = !canFoundSettlement;
    }

    private void BuildTopWorldBar()
    {
        var panel = new PanelContainer
        {
            Position = new Vector2(16, 98),
        };
        panel.AddThemeStyleboxOverride("panel", CreatePanelStyle());
        AddChild(panel);

        var vbox = new VBoxContainer();
        panel.AddChild(vbox);

        _worldStatusLabel = new Label
        {
            Text = "Runde 1 | Erde",
        };
        _worldStatusLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.91f, 0.76f));
        _worldStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(_worldStatusLabel);

        _selectionLabel = new Label
        {
            Text = "Siedler-Familie bereit — Rechtsklick zum Bewegen, [B] Siedlung gründen",
        };
        _selectionLabel.AddThemeColorOverride("font_color", new Color(0.76f, 0.86f, 0.94f));
        _selectionLabel.AddThemeFontSizeOverride("font_size", 11);
        vbox.AddChild(_selectionLabel);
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

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 8);
        panel.AddChild(hbox);

        _foundButton = CreateActionButton("Siedlung gründen [B]", isPrimary: true);
        _foundButton.Pressed += () => FoundSettlementRequested?.Invoke();
        hbox.AddChild(_foundButton);

        _endTurnButton = CreateActionButton("Runde beenden [Enter]", isPrimary: true);
        _endTurnButton.Pressed += () => EndTurnRequested?.Invoke();
        hbox.AddChild(_endTurnButton);

        Button cam1 = CreateActionButton("[1] Strategisch");
        cam1.Pressed += () => CameraPresetRequested?.Invoke(CameraPresetV2.Strategic);
        hbox.AddChild(cam1);

        Button cam2 = CreateActionButton("[2] Mid");
        cam2.Pressed += () => CameraPresetRequested?.Invoke(CameraPresetV2.Mid);
        hbox.AddChild(cam2);

        Button cam3 = CreateActionButton("[3] Hero");
        cam3.Pressed += () => CameraPresetRequested?.Invoke(CameraPresetV2.Hero);
        hbox.AddChild(cam3);

        Button lightBtn = CreateActionButton("[F8] Licht");
        lightBtn.Pressed += () => AtmosphereToggleRequested?.Invoke();
        hbox.AddChild(lightBtn);

        Button gridBtn = CreateActionButton("[G] Hex-Gitter");
        gridBtn.Pressed += () => HexGridToggleRequested?.Invoke();
        hbox.AddChild(gridBtn);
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
