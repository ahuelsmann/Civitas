using Godot;

namespace Civitas.Client;

internal enum ResourceIconKind
{
    Food,
    Materials,
    Energy,
    Credits,
    PlayArrow,
}

/// <summary>
/// Centralized, live-switchable visual theme helpers using native Godot <see cref="StyleBoxFlat"/>
/// backed by the active <see cref="UiThemePalette"/>.
/// </summary>
internal static class CivitasUiTheme
{
    private static UiThemePalette _activePalette = CivitasUiThemePalettes.TacticalNeon;
    private static Theme? _sharedHudTheme;

    public static UiThemePalette ActivePalette => _activePalette;
    public static string ActiveThemeId => _activePalette.Id;

    public static event Action? ThemeChanged;

    public static Color ObsidianGlass => _activePalette.GlassPanel;
    public static Color ObsidianOverlay => _activePalette.GlassOverlay;
    public static Color InsetCardBg => _activePalette.InsetCard;
    public static Color ObsidianBackdrop => _activePalette.Backdrop;
    public static Color ObsidianButton => _activePalette.ButtonNormal;
    public static Color ObsidianButtonHover => _activePalette.ButtonHover;
    public static Color ObsidianButtonPressed => _activePalette.ButtonPressed;
    public static Color ObsidianButtonDisabled => _activePalette.ButtonDisabled;

    public static Color CyanBorder => _activePalette.PrimaryBorder;
    public static Color CyanBorderHover => _activePalette.PrimaryBorderHover;
    public static Color CyanBorderActive => _activePalette.PrimaryBorderActive;
    public static Color CyanActiveFill => _activePalette.PrimaryActiveFill;
    public static Color CyanAccent => _activePalette.PrimaryAccent;
    public static Color CyanPipDepleted => _activePalette.PipDepleted;

    public static Color BrassBorder => _activePalette.SecondaryBorder;
    public static Color BrassBorderStrong => _activePalette.SecondaryBorderStrong;
    public static Color BrassActiveFill => _activePalette.SecondaryActiveFill;
    public static Color BrassAccent => _activePalette.SecondaryAccent;
    public static Color BrassTurnFill => _activePalette.TurnFill;
    public static Color BrassTurnHover => _activePalette.TurnHover;
    public static Color BrassTurnPressed => _activePalette.TurnPressed;

    public static Color TextPrimary => _activePalette.TextPrimary;
    public static Color TextSecondary => _activePalette.TextSecondary;
    public static Color TextMuted => _activePalette.TextMuted;

    public static Color FoodAccent => _activePalette.FoodAccent;
    public static Color MaterialsAccent => _activePalette.MaterialsAccent;
    public static Color EnergyAccent => _activePalette.PrimaryAccent;
    public static Color CreditsAccent => _activePalette.SecondaryAccent;
    public static Color ExoticsAccent => _activePalette.ExoticsAccent;
    public static Color WarningAccent => _activePalette.WarningAccent;
    public static Color DangerAccent => _activePalette.DangerAccent;

    public static Color ShadowColor => _activePalette.ShadowColor;
    public static Color HairlineDivider => _activePalette.HairlineDivider;
    public static int DefaultPanelBorderWidth => _activePalette.PanelBorderWidth;
    public static int DefaultPanelShadowSize => _activePalette.PanelShadowSize;

    public static Theme SharedHudTheme => _sharedHudTheme ??= CreateHudTheme();

    public static void SetActiveTheme(string? themeId)
    {
        UiThemePalette next = CivitasUiThemePalettes.Resolve(themeId);
        if (string.Equals(_activePalette.Id, next.Id, StringComparison.Ordinal))
        {
            return;
        }

        _activePalette = next;
        if (_sharedHudTheme is not null)
        {
            ApplyHudTheme(_sharedHudTheme);
        }

        HudKeycapFactory.RefreshAllForActiveTheme();
        ThemeChanged?.Invoke();
    }

    public static Theme CreateHudTheme()
    {
        var theme = new Theme();
        ApplyHudTheme(theme);
        return theme;
    }

    private static void ApplyHudTheme(Theme theme)
    {
        StyleBoxFlat tooltipPanel = CreateGlassPanelStyle(
            CyanBorderHover,
            marginH: 10,
            marginV: 6,
            bgOverride: ObsidianOverlay,
            cornerRadius: 5,
            borderWidth: DefaultPanelBorderWidth,
            shadowSize: 8);
        theme.SetStylebox("panel", "TooltipPanel", tooltipPanel);
        theme.SetFontSize("font_size", "TooltipLabel", 13);
        theme.SetColor("font_color", "TooltipLabel", TextPrimary);
        theme.SetColor("font_outline_color", "TooltipLabel", _activePalette.TooltipOutline);
    }

    public static StyleBoxFlat CreateGlassPanelStyle(
        Color borderColor,
        int marginH = 10,
        int marginV = 6,
        Color? bgOverride = null,
        int cornerRadius = 5,
        int? borderWidth = null,
        int? shadowSize = null)
    {
        int resolvedBorderWidth = borderWidth ?? DefaultPanelBorderWidth;
        int resolvedShadowSize = shadowSize ?? DefaultPanelShadowSize;
        return new StyleBoxFlat
        {
            BgColor = bgOverride ?? ObsidianGlass,
            BorderColor = borderColor,
            BorderWidthLeft = resolvedBorderWidth,
            BorderWidthTop = resolvedBorderWidth,
            BorderWidthRight = resolvedBorderWidth,
            BorderWidthBottom = resolvedBorderWidth,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = marginH,
            ContentMarginRight = marginH,
            ContentMarginTop = marginV,
            ContentMarginBottom = marginV,
            ShadowColor = ShadowColor,
            ShadowSize = resolvedShadowSize,
            ShadowOffset = new Vector2(0.0f, 2.0f),
        };
    }

    public static StyleBoxFlat CreateButtonBox(
        Color bgColor,
        Color borderColor,
        int padH = 8,
        int padV = 3,
        int cornerRadius = 4,
        int borderWidth = 1)
    {
        return new StyleBoxFlat
        {
            BgColor = bgColor,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = padH,
            ContentMarginRight = padH,
            ContentMarginTop = padV,
            ContentMarginBottom = padV,
        };
    }

    public static void ApplyPillButtonTheme(
        Button button,
        bool isActive,
        bool brassAccent,
        int padH = 8,
        int padV = 3,
        int fontSize = 13,
        bool preserveFocus = false,
        bool passScrollEvents = false)
    {
        ArgumentNullException.ThrowIfNull(button);

        Color normalBg = isActive
            ? (brassAccent ? BrassActiveFill : CyanActiveFill)
            : ObsidianButton;
        Color normalBorder = isActive
            ? (brassAccent ? BrassBorderStrong : CyanBorderActive)
            : (brassAccent ? BrassBorder : CyanBorder);
        Color hoverBorder = brassAccent ? BrassBorderStrong : CyanBorderHover;
        Color textColor = isActive ? TextPrimary : TextSecondary;

        button.AddThemeStyleboxOverride("normal", CreateButtonBox(normalBg, normalBorder, padH, padV));
        button.AddThemeStyleboxOverride("hover", CreateButtonBox(ObsidianButtonHover, hoverBorder, padH, padV));
        button.AddThemeStyleboxOverride("pressed", CreateButtonBox(ObsidianButtonPressed, hoverBorder, padH, padV));
        button.AddThemeStyleboxOverride("disabled", CreateButtonBox(ObsidianButtonDisabled, new Color(normalBorder.R, normalBorder.G, normalBorder.B, 0.20f), padH, padV));
        if (!preserveFocus)
        {
            button.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
            button.FocusMode = Control.FocusModeEnum.None;
        }

        button.AddThemeFontSizeOverride("font_size", fontSize);
        button.AddThemeColorOverride("font_color", textColor);
        button.AddThemeColorOverride("font_hover_color", TextPrimary);
        button.AddThemeColorOverride("font_pressed_color", TextPrimary);
        button.AddThemeColorOverride("font_disabled_color", TextMuted);
        button.MouseFilter = Control.MouseFilterEnum.Stop;
        button.MouseForcePassScrollEvents = passScrollEvents;
        button.MouseDefaultCursorShape = Control.CursorShape.PointingHand;
        HudKeycapFactory.SyncButtonVisualState(button, isActive, padH, padV, fontSize);
    }

    public static StyleBoxFlat CreateMovementPipStyle(bool filled)
    {
        return new StyleBoxFlat
        {
            BgColor = filled ? CyanAccent : CyanPipDepleted,
            BorderColor = filled ? TextPrimary with { A = 0.65f } : CyanBorder with { A = 0.25f },
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 2,
            CornerRadiusTopRight = 2,
            CornerRadiusBottomLeft = 2,
            CornerRadiusBottomRight = 2,
            ShadowColor = filled ? CyanAccent with { A = 0.30f } : Colors.Transparent,
            ShadowSize = filled ? 2 : 0,
        };
    }

    public static void StyleLedgerTree(Tree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var treePanel = new StyleBoxFlat
        {
            BgColor = _activePalette.TreePanelBg,
            BorderColor = BrassBorder with { A = 0.42f },
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 5,
            ContentMarginRight = 5,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

        var titleButton = new StyleBoxFlat
        {
            BgColor = _activePalette.TreeHeaderBg,
            BorderColor = BrassBorder with { A = 0.48f },
            BorderWidthBottom = 1,
            ContentMarginLeft = 7,
            ContentMarginRight = 7,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

        var titleButtonHover = new StyleBoxFlat
        {
            BgColor = _activePalette.TreeHeaderHoverBg,
            BorderColor = CyanBorderHover,
            BorderWidthBottom = 1,
            ContentMarginLeft = 7,
            ContentMarginRight = 7,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

        var treeFocus = new StyleBoxFlat
        {
            DrawCenter = false,
            BorderColor = CyanBorderHover,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
        };

        var selectedRow = new StyleBoxFlat
        {
            BgColor = _activePalette.TreeSelectedBg,
            BorderColor = CyanBorder,
            BorderWidthLeft = 2,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
        };

        var selectedFocusRow = new StyleBoxFlat
        {
            BgColor = _activePalette.TreeSelectedFocusBg,
            BorderColor = CyanBorderActive,
            BorderWidthLeft = 3,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
        };

        tree.AddThemeStyleboxOverride("panel", treePanel);
        tree.AddThemeStyleboxOverride("focus", treeFocus);
        tree.AddThemeStyleboxOverride("title_button_normal", titleButton);
        tree.AddThemeStyleboxOverride("title_button_hover", titleButtonHover);
        tree.AddThemeStyleboxOverride("title_button_pressed", titleButtonHover);
        tree.AddThemeStyleboxOverride("selected", selectedRow);
        tree.AddThemeStyleboxOverride("selected_focus", selectedFocusRow);

        tree.AddThemeFontSizeOverride("font_size", 14);
        tree.AddThemeFontSizeOverride("title_button_font_size", 13);
        tree.AddThemeColorOverride("font_color", TextPrimary);
        tree.AddThemeColorOverride("font_selected_color", TextPrimary);
        tree.AddThemeColorOverride("title_button_color", BrassAccent);
        tree.AddThemeColorOverride("guide_color", _activePalette.TreeGuideColor);
        tree.AddThemeConstantOverride("v_separation", 4);
        tree.AddThemeConstantOverride("h_separation", 10);
    }

    public static Control CreateVectorIcon(ResourceIconKind kind, Color color, float size = 14.0f) =>
        CreateVectorIcon(kind, () => color, size);

    public static Control CreateVectorIcon(ResourceIconKind kind, Func<Color> colorSelector, float size = 14.0f)
    {
        ArgumentNullException.ThrowIfNull(colorSelector);
        var icon = new Control
        {
            CustomMinimumSize = new Vector2(size, size),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        icon.Draw += () => DrawVectorIcon(icon, kind, colorSelector());
        return icon;
    }

    public static Control CreateVerticalDivider(float height = 18.0f)
    {
        return new ColorRect
        {
            CustomMinimumSize = new Vector2(1.0f, height),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            Color = HairlineDivider,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }

    public static Button CreateChamferedEndTurnButton()
    {
        var button = new Button
        {
            Name = "EndTurnButton",
            CustomMinimumSize = new Vector2(148.0f, 38.0f),
            Flat = true,
            FocusMode = Control.FocusModeEnum.None,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
            TooltipText = "Advance to the next turn and refresh unit movement points [Enter]",
        };

        var empty = new StyleBoxEmpty();
        button.AddThemeStyleboxOverride("normal", empty);
        button.AddThemeStyleboxOverride("hover", empty);
        button.AddThemeStyleboxOverride("pressed", empty);
        button.AddThemeStyleboxOverride("disabled", empty);
        button.AddThemeStyleboxOverride("focus", empty);

        var backdrop = new Control
        {
            Name = "EndTurnBackdrop",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        backdrop.Draw += () => DrawChamferedTurnFrame(backdrop, button);

        button.MouseEntered += backdrop.QueueRedraw;
        button.MouseExited += backdrop.QueueRedraw;
        button.ButtonDown += backdrop.QueueRedraw;
        button.ButtonUp += backdrop.QueueRedraw;

        var contentCenter = new CenterContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        contentCenter.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var row = new HBoxContainer
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 6);

        Control playIcon = CreateVectorIcon(ResourceIconKind.PlayArrow, () => CyanAccent, 13.0f);
        playIcon.Name = "EndTurnPlayIcon";
        playIcon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        var turnLabel = new Label
        {
            Name = "EndTurnTextLabel",
            Text = "TURN",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        turnLabel.AddThemeFontSizeOverride("font_size", 15);
        turnLabel.AddThemeColorOverride("font_color", TextPrimary);

        PanelContainer enterKeycap = HudKeycapFactory.CreateKeycapBadge(
            "Enter",
            KeycapAccent.Amber,
            isActive: true,
            fontSize: 11,
            minWidthOverride: 42);

        row.AddChild(playIcon);
        row.AddChild(turnLabel);
        row.AddChild(enterKeycap);
        contentCenter.AddChild(row);

        button.AddChild(backdrop);
        button.AddChild(contentCenter);
        return button;
    }

    public static void UpdateChamferedEndTurnButton(Button button, string text, string tooltip)
    {
        ArgumentNullException.ThrowIfNull(button);
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(tooltip);

        button.TooltipText = tooltip;
        if (button.FindChild("EndTurnTextLabel", recursive: true, owned: false) is Label turnLabel)
        {
            turnLabel.Text = text;
        }
    }

    public static void RefreshChamferedEndTurnTheme(Button button)
    {
        ArgumentNullException.ThrowIfNull(button);
        if (button.FindChild("EndTurnBackdrop", recursive: true, owned: false) is Control backdrop)
        {
            backdrop.QueueRedraw();
        }

        if (button.FindChild("EndTurnPlayIcon", recursive: true, owned: false) is Control playIcon)
        {
            playIcon.QueueRedraw();
        }

        if (button.FindChild("EndTurnTextLabel", recursive: true, owned: false) is Label turnLabel)
        {
            turnLabel.AddThemeColorOverride("font_color", TextPrimary);
        }
    }

    private static void DrawChamferedTurnFrame(Control canvas, Button owner)
    {
        Vector2 size = canvas.Size;
        if (size.X < 16.0f || size.Y < 16.0f)
        {
            return;
        }

        const float chamfer = 7.0f;
        float w = size.X;
        float h = size.Y;

        Vector2[] outerPoly =
        [
            new(chamfer, 1.0f),
            new(w - chamfer, 1.0f),
            new(w - 1.0f, chamfer),
            new(w - 1.0f, h - chamfer),
            new(w - chamfer, h - 1.0f),
            new(chamfer, h - 1.0f),
            new(1.0f, h - chamfer),
            new(1.0f, chamfer),
        ];

        bool pressed = owner.ButtonPressed;
        bool hovered = owner.IsHovered();

        Color fillColor = pressed
            ? BrassTurnPressed
            : (hovered ? BrassTurnHover : BrassTurnFill);
        Color borderColor = hovered || pressed ? BrassAccent : BrassBorderStrong;

        canvas.DrawColoredPolygon(outerPoly, fillColor);

        Vector2[] closedOutline = [.. outerPoly, outerPoly[0]];
        canvas.DrawPolyline(closedOutline, borderColor, DefaultPanelBorderWidth > 1 ? 2.0f : 1.5f, antialiased: true);

        Color cyanHighlight = hovered ? CyanAccent : CyanBorderHover;
        canvas.DrawLine(new Vector2(4.0f, chamfer + 2.0f), new Vector2(4.0f, h - chamfer - 2.0f), cyanHighlight, 1.5f, antialiased: true);
        canvas.DrawLine(new Vector2(w - 4.0f, chamfer + 2.0f), new Vector2(w - 4.0f, h - chamfer - 2.0f), cyanHighlight, 1.5f, antialiased: true);
    }

    private static void DrawVectorIcon(Control canvas, ResourceIconKind kind, Color color)
    {
        Vector2 s = canvas.Size;
        Vector2 c = s * 0.5f;
        float r = MathF.Min(s.X, s.Y) * 0.42f;

        switch (kind)
        {
            case ResourceIconKind.Food:
                {
                    Vector2[] pts =
                    [
                        new(c.X, c.Y - r),
                        new(c.X + (r * 0.85f), c.Y),
                        new(c.X, c.Y + r),
                        new(c.X - (r * 0.85f), c.Y),
                    ];
                    canvas.DrawColoredPolygon(pts, color);
                    canvas.DrawLine(new Vector2(c.X, c.Y - (r * 0.55f)), new Vector2(c.X, c.Y + (r * 0.65f)), ObsidianGlass, 1.2f, antialiased: true);
                    break;
                }
            case ResourceIconKind.Materials:
                {
                    var pts = new Vector2[6];
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = (MathF.PI / 3.0f * i) - (MathF.PI / 6.0f);
                        pts[i] = c + new Vector2(MathF.Cos(angle) * r, MathF.Sin(angle) * r);
                    }

                    canvas.DrawColoredPolygon(pts, color);
                    break;
                }
            case ResourceIconKind.Energy:
                {
                    Vector2[] bolt =
                    [
                        new(c.X + (r * 0.15f), c.Y - r),
                        new(c.X - (r * 0.55f), c.Y + (r * 0.08f)),
                        new(c.X + (r * 0.05f), c.Y + (r * 0.08f)),
                        new(c.X - (r * 0.18f), c.Y + r),
                        new(c.X + (r * 0.58f), c.Y - (r * 0.08f)),
                        new(c.X - (r * 0.02f), c.Y - (r * 0.08f)),
                    ];
                    canvas.DrawColoredPolygon(bolt, color);
                    break;
                }
            case ResourceIconKind.Credits:
                {
                    canvas.DrawCircle(c, r * 0.92f, color);
                    canvas.DrawCircle(c, r * 0.42f, ObsidianGlass);
                    break;
                }
            case ResourceIconKind.PlayArrow:
                {
                    Vector2[] arrow =
                    [
                        new(c.X - (r * 0.60f), c.Y - (r * 0.85f)),
                        new(c.X + (r * 0.90f), c.Y),
                        new(c.X - (r * 0.60f), c.Y + (r * 0.85f)),
                    ];
                    canvas.DrawColoredPolygon(arrow, color);
                    break;
                }
        }
    }
}
