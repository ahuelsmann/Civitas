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
/// Centralized Obsidian-Slate, Warm-Brass, and Cyan visual theme helpers using native Godot <see cref="StyleBoxFlat"/>.
/// </summary>
internal static class CivitasUiTheme
{
    public static readonly Color ObsidianGlass = new(0.055f, 0.086f, 0.133f, 0.90f);       // #0E1622
    public static readonly Color ObsidianOverlay = new(0.047f, 0.075f, 0.118f, 0.95f);     // Deep ledger glass
    public static readonly Color ObsidianBackdrop = new(0.020f, 0.031f, 0.055f, 0.50f);
    public static readonly Color ObsidianButton = new(0.078f, 0.118f, 0.180f, 0.92f);
    public static readonly Color ObsidianButtonHover = new(0.114f, 0.173f, 0.255f, 0.96f);
    public static readonly Color ObsidianButtonPressed = new(0.043f, 0.067f, 0.106f, 0.96f);
    public static readonly Color ObsidianButtonDisabled = new(0.047f, 0.071f, 0.110f, 0.56f);

    public static readonly Color CyanBorder = new(0.180f, 0.827f, 0.973f, 0.42f);          // #2ED3F8 ~42%
    public static readonly Color CyanBorderHover = new(0.180f, 0.827f, 0.973f, 0.78f);
    public static readonly Color CyanBorderActive = new(0.180f, 0.827f, 0.973f, 0.92f);
    public static readonly Color CyanActiveFill = new(0.086f, 0.247f, 0.329f, 0.92f);
    public static readonly Color CyanAccent = new(0.180f, 0.827f, 0.973f, 1.0f);           // #2ED3F8
    public static readonly Color CyanPipDepleted = new(0.110f, 0.165f, 0.235f, 0.85f);

    public static readonly Color BrassBorder = new(0.839f, 0.659f, 0.306f, 0.56f);         // #D6A84E ~56%
    public static readonly Color BrassBorderStrong = new(0.839f, 0.659f, 0.306f, 0.88f);
    public static readonly Color BrassActiveFill = new(0.204f, 0.161f, 0.086f, 0.94f);
    public static readonly Color BrassAccent = new(0.839f, 0.659f, 0.306f, 1.0f);          // #D6A84E
    public static readonly Color BrassTurnFill = new(0.125f, 0.118f, 0.086f, 0.95f);
    public static readonly Color BrassTurnHover = new(0.196f, 0.173f, 0.110f, 0.98f);
    public static readonly Color BrassTurnPressed = new(0.086f, 0.078f, 0.055f, 0.98f);

    public static readonly Color TextPrimary = new(0.949f, 0.965f, 0.980f, 1.0f);          // #F2F6FA
    public static readonly Color TextSecondary = new(0.624f, 0.690f, 0.765f, 1.0f);        // #9FB0C3
    public static readonly Color TextMuted = new(0.427f, 0.502f, 0.588f, 1.0f);

    public static readonly Color FoodAccent = new(0.345f, 0.769f, 0.251f, 1.0f);           // #58C440
    public static readonly Color MaterialsAccent = new(0.878f, 0.541f, 0.235f, 1.0f);      // #E08A3C
    public static readonly Color EnergyAccent = CyanAccent;
    public static readonly Color CreditsAccent = BrassAccent;

    public static readonly Color ShadowColor = new(0.012f, 0.020f, 0.039f, 0.55f);
    public static readonly Color HairlineDivider = new(0.624f, 0.690f, 0.765f, 0.22f);

    private static Theme? _sharedHudTheme;

    public static Theme SharedHudTheme => _sharedHudTheme ??= CreateHudTheme();

    public static Theme CreateHudTheme()
    {
        var theme = new Theme();
        StyleBoxFlat tooltipPanel = CreateGlassPanelStyle(
            CyanBorderHover,
            marginH: 12,
            marginV: 8,
            bgOverride: ObsidianOverlay,
            cornerRadius: 5,
            borderWidth: 1,
            shadowSize: 12);
        theme.SetStylebox("panel", "TooltipPanel", tooltipPanel);
        theme.SetFontSize("font_size", "TooltipLabel", 14);
        theme.SetColor("font_color", "TooltipLabel", TextPrimary);
        theme.SetColor("font_outline_color", "TooltipLabel", new Color(0.02f, 0.03f, 0.06f, 0.9f));
        return theme;
    }

    public static StyleBoxFlat CreateGlassPanelStyle(
        Color borderColor,
        int marginH = 12,
        int marginV = 8,
        Color? bgOverride = null,
        int cornerRadius = 5,
        int borderWidth = 1,
        int shadowSize = 8)
    {
        return new StyleBoxFlat
        {
            BgColor = bgOverride ?? ObsidianGlass,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = cornerRadius,
            CornerRadiusTopRight = cornerRadius,
            CornerRadiusBottomLeft = cornerRadius,
            CornerRadiusBottomRight = cornerRadius,
            ContentMarginLeft = marginH,
            ContentMarginRight = marginH,
            ContentMarginTop = marginV,
            ContentMarginBottom = marginV,
            ShadowColor = ShadowColor,
            ShadowSize = shadowSize,
            ShadowOffset = new Vector2(0.0f, 2.0f),
        };
    }

    public static StyleBoxFlat CreateButtonBox(
        Color bgColor,
        Color borderColor,
        int padH = 10,
        int padV = 4,
        int cornerRadius = 5,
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
        int padH = 10,
        int padV = 4,
        int fontSize = 15,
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
        button.AddThemeStyleboxOverride("disabled", CreateButtonBox(ObsidianButtonDisabled, new Color(normalBorder.R, normalBorder.G, normalBorder.B, 0.16f), padH, padV));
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
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
            ShadowColor = filled ? CyanAccent with { A = 0.35f } : Colors.Transparent,
            ShadowSize = filled ? 3 : 0,
        };
    }

    public static void StyleLedgerTree(Tree tree)
    {
        ArgumentNullException.ThrowIfNull(tree);

        var treePanel = new StyleBoxFlat
        {
            BgColor = new Color(0.035f, 0.055f, 0.090f, 0.85f),
            BorderColor = BrassBorder with { A = 0.38f },
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 6,
            ContentMarginRight = 6,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

        var titleButton = new StyleBoxFlat
        {
            BgColor = new Color(0.075f, 0.114f, 0.173f, 0.96f),
            BorderColor = BrassBorder with { A = 0.45f },
            BorderWidthBottom = 1,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 5,
            ContentMarginBottom = 5,
        };

        var titleButtonHover = new StyleBoxFlat
        {
            BgColor = new Color(0.110f, 0.165f, 0.245f, 0.98f),
            BorderColor = CyanBorderHover,
            BorderWidthBottom = 1,
            ContentMarginLeft = 8,
            ContentMarginRight = 8,
            ContentMarginTop = 5,
            ContentMarginBottom = 5,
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
            BgColor = new Color(0.086f, 0.212f, 0.290f, 0.52f),
            BorderColor = CyanBorder,
            BorderWidthLeft = 2,
            CornerRadiusTopLeft = 3,
            CornerRadiusTopRight = 3,
            CornerRadiusBottomLeft = 3,
            CornerRadiusBottomRight = 3,
        };

        var selectedFocusRow = new StyleBoxFlat
        {
            BgColor = new Color(0.102f, 0.267f, 0.357f, 0.72f),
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

        tree.AddThemeFontSizeOverride("font_size", 17);
        tree.AddThemeFontSizeOverride("title_button_font_size", 16);
        tree.AddThemeColorOverride("font_color", TextPrimary);
        tree.AddThemeColorOverride("font_selected_color", TextPrimary);
        tree.AddThemeColorOverride("title_button_color", BrassAccent);
        tree.AddThemeColorOverride("guide_color", new Color(0.624f, 0.690f, 0.765f, 0.12f));
        tree.AddThemeConstantOverride("v_separation", 6);
        tree.AddThemeConstantOverride("h_separation", 12);
    }

    public static Control CreateVectorIcon(ResourceIconKind kind, Color color, float size = 14.0f)
    {
        var icon = new Control
        {
            CustomMinimumSize = new Vector2(size, size),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        icon.Draw += () => DrawVectorIcon(icon, kind, color);
        return icon;
    }

    public static Control CreateVerticalDivider(float height = 22.0f)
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
            CustomMinimumSize = new Vector2(210.0f, 52.0f),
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
        row.AddThemeConstantOverride("separation", 7);

        Control playIcon = CreateVectorIcon(ResourceIconKind.PlayArrow, CyanAccent, 16.0f);
        playIcon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        var turnLabel = new Label
        {
            Name = "EndTurnTextLabel",
            Text = "TURN",
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        turnLabel.AddThemeFontSizeOverride("font_size", 20);
        turnLabel.AddThemeColorOverride("font_color", TextPrimary);

        PanelContainer enterKeycap = HudKeycapFactory.CreateKeycapBadge(
            "Enter",
            KeycapAccent.Amber,
            isActive: true,
            fontSize: 13,
            minWidthOverride: 54);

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

    private static void DrawChamferedTurnFrame(Control canvas, Button owner)
    {
        Vector2 size = canvas.Size;
        if (size.X < 16.0f || size.Y < 16.0f)
        {
            return;
        }

        const float chamfer = 9.0f;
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
        canvas.DrawPolyline(closedOutline, borderColor, 1.5f, antialiased: true);

        // Subtle cyan inner accent brackets along left and right chamfers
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
                    // Leaf / organic diamond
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
                    // Hexagonal ingot / stone block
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
                    // Crisp stylized lightning bolt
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
                    // Octagonal brass coin with dark inner core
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
