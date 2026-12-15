using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

internal readonly record struct KeycapPaletteColors(
    Color Fill,
    Color FillActive,
    Color FillDisabled,
    Color Border,
    Color BorderActive,
    Color BorderDisabled,
    Color Text,
    Color TextActive,
    Color Outline,
    Color Glow,
    Color GlowActive);

/// <summary>
/// Immutable color and border specification for a live-switchable Civitas HUD theme.
/// </summary>
internal sealed record UiThemePalette
{
    public required string Id { get; init; }

    public required Color GlassPanel { get; init; }
    public required Color GlassOverlay { get; init; }
    public required Color InsetCard { get; init; }
    public required Color Backdrop { get; init; }
    public required Color ButtonNormal { get; init; }
    public required Color ButtonHover { get; init; }
    public required Color ButtonPressed { get; init; }
    public required Color ButtonDisabled { get; init; }

    public required Color PrimaryBorder { get; init; }
    public required Color PrimaryBorderHover { get; init; }
    public required Color PrimaryBorderActive { get; init; }
    public required Color PrimaryActiveFill { get; init; }
    public required Color PrimaryAccent { get; init; }
    public required Color PipDepleted { get; init; }

    public required Color SecondaryBorder { get; init; }
    public required Color SecondaryBorderStrong { get; init; }
    public required Color SecondaryActiveFill { get; init; }
    public required Color SecondaryAccent { get; init; }
    public required Color TurnFill { get; init; }
    public required Color TurnHover { get; init; }
    public required Color TurnPressed { get; init; }

    public required Color TextPrimary { get; init; }
    public required Color TextSecondary { get; init; }
    public required Color TextMuted { get; init; }

    public required Color FoodAccent { get; init; }
    public required Color MaterialsAccent { get; init; }
    public required Color ExoticsAccent { get; init; }
    public required Color WarningAccent { get; init; }
    public required Color DangerAccent { get; init; }

    public required Color ShadowColor { get; init; }
    public required Color HairlineDivider { get; init; }
    public required Color TooltipOutline { get; init; }

    public required KeycapPaletteColors PrimaryKeycap { get; init; }
    public required KeycapPaletteColors SecondaryKeycap { get; init; }

    public required Color TreePanelBg { get; init; }
    public required Color TreeHeaderBg { get; init; }
    public required Color TreeHeaderHoverBg { get; init; }
    public required Color TreeSelectedBg { get; init; }
    public required Color TreeSelectedFocusBg { get; init; }
    public required Color TreeGuideColor { get; init; }
    public required Color ZoomTrackBg { get; init; }

    public int PanelBorderWidth { get; init; } = 1;
    public int PanelShadowSize { get; init; } = 6;
}

internal static class CivitasUiThemePalettes
{
    public static UiThemePalette TacticalNeon { get; } = new()
    {
        Id = UserSettings.UiThemeTacticalNeon,
        GlassPanel = new(0.043f, 0.071f, 0.114f, 0.88f),       // #0B121D sleek obsidian glass
        GlassOverlay = new(0.035f, 0.059f, 0.098f, 0.94f),     // #090F19
        InsetCard = new(0.039f, 0.063f, 0.102f, 0.86f),
        Backdrop = new(0.016f, 0.027f, 0.047f, 0.50f),
        ButtonNormal = new(0.067f, 0.106f, 0.165f, 0.90f),
        ButtonHover = new(0.102f, 0.161f, 0.243f, 0.96f),
        ButtonPressed = new(0.039f, 0.063f, 0.102f, 0.96f),
        ButtonDisabled = new(0.043f, 0.067f, 0.106f, 0.54f),

        PrimaryBorder = new(0.180f, 0.827f, 0.973f, 0.40f),    // #2ED3F8 1px tactical hairline
        PrimaryBorderHover = new(0.180f, 0.827f, 0.973f, 0.80f),
        PrimaryBorderActive = new(0.180f, 0.827f, 0.973f, 0.94f),
        PrimaryActiveFill = new(0.067f, 0.235f, 0.310f, 0.92f),
        PrimaryAccent = new(0.180f, 0.827f, 0.973f, 1.0f),     // #2ED3F8
        PipDepleted = new(0.102f, 0.153f, 0.224f, 0.85f),

        SecondaryBorder = new(0.839f, 0.659f, 0.306f, 0.52f),  // #D6A84E warm gold hairline
        SecondaryBorderStrong = new(0.886f, 0.714f, 0.349f, 0.88f),
        SecondaryActiveFill = new(0.200f, 0.153f, 0.075f, 0.94f),
        SecondaryAccent = new(0.886f, 0.714f, 0.349f, 1.0f),   // #E2B659
        TurnFill = new(0.118f, 0.106f, 0.075f, 0.94f),
        TurnHover = new(0.192f, 0.165f, 0.102f, 0.98f),
        TurnPressed = new(0.082f, 0.075f, 0.051f, 0.98f),

        TextPrimary = new(0.949f, 0.965f, 0.980f, 1.0f),       // #F2F6FA
        TextSecondary = new(0.639f, 0.706f, 0.780f, 1.0f),     // #A3B4C7
        TextMuted = new(0.427f, 0.502f, 0.588f, 1.0f),         // #6D8096

        FoodAccent = new(0.345f, 0.769f, 0.251f, 1.0f),
        MaterialsAccent = new(0.878f, 0.541f, 0.235f, 1.0f),
        ExoticsAccent = new(0.750f, 0.520f, 0.990f, 1.0f),
        WarningAccent = new(0.980f, 0.560f, 0.320f, 1.0f),
        DangerAccent = new(0.960f, 0.360f, 0.300f, 1.0f),

        ShadowColor = new(0.012f, 0.020f, 0.039f, 0.52f),
        HairlineDivider = new(0.624f, 0.690f, 0.765f, 0.20f),
        TooltipOutline = new(0.020f, 0.031f, 0.059f, 0.90f),

        PrimaryKeycap = new(
            Fill: Color.FromHtml("#092238") with { A = 0.96f },
            FillActive: Color.FromHtml("#103D63") with { A = 0.98f },
            FillDisabled: Color.FromHtml("#061523") with { A = 0.68f },
            Border: Color.FromHtml("#38BDF8"),
            BorderActive: Color.FromHtml("#7DD3FC"),
            BorderDisabled: Color.FromHtml("#38BDF8") with { A = 0.24f },
            Text: Color.FromHtml("#E0F9FF"),
            TextActive: Color.FromHtml("#F4FCFF"),
            Outline: Color.FromHtml("#04101C"),
            Glow: Color.FromHtml("#22D3EE") with { A = 0.42f },
            GlowActive: Color.FromHtml("#22D3EE") with { A = 0.78f }),
        SecondaryKeycap = new(
            Fill: Color.FromHtml("#2A1D08") with { A = 0.96f },
            FillActive: Color.FromHtml("#4A310B") with { A = 0.98f },
            FillDisabled: Color.FromHtml("#191205") with { A = 0.68f },
            Border: Color.FromHtml("#FBBF24"),
            BorderActive: Color.FromHtml("#FDE68A"),
            BorderDisabled: Color.FromHtml("#FBBF24") with { A = 0.24f },
            Text: Color.FromHtml("#FEF3C7"),
            TextActive: Color.FromHtml("#FFFBEB"),
            Outline: Color.FromHtml("#170E02"),
            Glow: Color.FromHtml("#F59E0B") with { A = 0.44f },
            GlowActive: Color.FromHtml("#F59E0B") with { A = 0.80f }),

        TreePanelBg = new(0.031f, 0.051f, 0.086f, 0.86f),
        TreeHeaderBg = new(0.067f, 0.106f, 0.165f, 0.96f),
        TreeHeaderHoverBg = new(0.102f, 0.157f, 0.235f, 0.98f),
        TreeSelectedBg = new(0.082f, 0.204f, 0.282f, 0.52f),
        TreeSelectedFocusBg = new(0.098f, 0.255f, 0.345f, 0.72f),
        TreeGuideColor = new(0.624f, 0.690f, 0.765f, 0.12f),
        ZoomTrackBg = new(0.024f, 0.043f, 0.075f, 0.94f),
        PanelBorderWidth = 1,
        PanelShadowSize = 6,
    };

    public static UiThemePalette ImperialBrass { get; } = new()
    {
        Id = UserSettings.UiThemeImperialBrass,
        GlassPanel = Color.FromHtml("#15110D") with { A = 0.90f },
        GlassOverlay = Color.FromHtml("#110D0A") with { A = 0.95f },
        InsetCard = Color.FromHtml("#1C1610") with { A = 0.88f },
        Backdrop = Color.FromHtml("#0A0705") with { A = 0.54f },
        ButtonNormal = Color.FromHtml("#201912") with { A = 0.93f },
        ButtonHover = Color.FromHtml("#2E2419") with { A = 0.97f },
        ButtonPressed = Color.FromHtml("#140F0B") with { A = 0.97f },
        ButtonDisabled = Color.FromHtml("#14100C") with { A = 0.58f },

        PrimaryBorder = Color.FromHtml("#C89D4C") with { A = 0.48f },
        PrimaryBorderHover = Color.FromHtml("#E6C88A") with { A = 0.82f },
        PrimaryBorderActive = Color.FromHtml("#F5DCA0") with { A = 0.95f },
        PrimaryActiveFill = Color.FromHtml("#3D2E16") with { A = 0.94f },
        PrimaryAccent = Color.FromHtml("#E6C88A"),
        PipDepleted = Color.FromHtml("#292117") with { A = 0.85f },

        SecondaryBorder = Color.FromHtml("#D98A3C") with { A = 0.56f },
        SecondaryBorderStrong = Color.FromHtml("#F0A854") with { A = 0.90f },
        SecondaryActiveFill = Color.FromHtml("#442811") with { A = 0.95f },
        SecondaryAccent = Color.FromHtml("#F0A854"),
        TurnFill = Color.FromHtml("#261B0F") with { A = 0.95f },
        TurnHover = Color.FromHtml("#382816") with { A = 0.98f },
        TurnPressed = Color.FromHtml("#181109") with { A = 0.98f },

        TextPrimary = Color.FromHtml("#FAF3E6"),
        TextSecondary = Color.FromHtml("#CBB99B"),
        TextMuted = Color.FromHtml("#8C7C63"),

        FoodAccent = Color.FromHtml("#73C95B"),
        MaterialsAccent = Color.FromHtml("#E89246"),
        ExoticsAccent = Color.FromHtml("#D4A2FF"),
        WarningAccent = Color.FromHtml("#FA8F42"),
        DangerAccent = Color.FromHtml("#EB5B4D"),

        ShadowColor = new(0.025f, 0.016f, 0.008f, 0.58f),
        HairlineDivider = Color.FromHtml("#C89D4C") with { A = 0.24f },
        TooltipOutline = Color.FromHtml("#100B06") with { A = 0.92f },

        PrimaryKeycap = new(
            Fill: Color.FromHtml("#292011") with { A = 0.96f },
            FillActive: Color.FromHtml("#45351A") with { A = 0.98f },
            FillDisabled: Color.FromHtml("#17120A") with { A = 0.68f },
            Border: Color.FromHtml("#E6C88A"),
            BorderActive: Color.FromHtml("#FAF0D2"),
            BorderDisabled: Color.FromHtml("#E6C88A") with { A = 0.25f },
            Text: Color.FromHtml("#FAF0D7"),
            TextActive: Color.FromHtml("#FFFDF5"),
            Outline: Color.FromHtml("#171006"),
            Glow: Color.FromHtml("#D6A84E") with { A = 0.36f },
            GlowActive: Color.FromHtml("#E6C88A") with { A = 0.72f }),
        SecondaryKeycap = new(
            Fill: Color.FromHtml("#301A09") with { A = 0.96f },
            FillActive: Color.FromHtml("#522C0F") with { A = 0.98f },
            FillDisabled: Color.FromHtml("#1B0F05") with { A = 0.68f },
            Border: Color.FromHtml("#F0A854"),
            BorderActive: Color.FromHtml("#FFD094"),
            BorderDisabled: Color.FromHtml("#F0A854") with { A = 0.25f },
            Text: Color.FromHtml("#FFEDD5"),
            TextActive: Color.FromHtml("#FFF9F0"),
            Outline: Color.FromHtml("#1A0C02"),
            Glow: Color.FromHtml("#D98A3C") with { A = 0.42f },
            GlowActive: Color.FromHtml("#F0A854") with { A = 0.78f }),

        TreePanelBg = Color.FromHtml("#120E0A") with { A = 0.88f },
        TreeHeaderBg = Color.FromHtml("#221A12") with { A = 0.96f },
        TreeHeaderHoverBg = Color.FromHtml("#30251A") with { A = 0.98f },
        TreeSelectedBg = Color.FromHtml("#3C2B14") with { A = 0.56f },
        TreeSelectedFocusBg = Color.FromHtml("#4F391A") with { A = 0.75f },
        TreeGuideColor = Color.FromHtml("#C89D4C") with { A = 0.14f },
        ZoomTrackBg = Color.FromHtml("#110D09") with { A = 0.94f },
        PanelBorderWidth = 1,
        PanelShadowSize = 6,
    };

    public static UiThemePalette DeepSpaceEmerald { get; } = new()
    {
        Id = UserSettings.UiThemeDeepSpaceEmerald,
        GlassPanel = Color.FromHtml("#091312") with { A = 0.89f },
        GlassOverlay = Color.FromHtml("#07100F") with { A = 0.95f },
        InsetCard = Color.FromHtml("#0C1A18") with { A = 0.88f },
        Backdrop = Color.FromHtml("#030808") with { A = 0.52f },
        ButtonNormal = Color.FromHtml("#0F201D") with { A = 0.92f },
        ButtonHover = Color.FromHtml("#16302B") with { A = 0.97f },
        ButtonPressed = Color.FromHtml("#081412") with { A = 0.97f },
        ButtonDisabled = Color.FromHtml("#0A1513") with { A = 0.55f },

        PrimaryBorder = Color.FromHtml("#34D399") with { A = 0.42f },
        PrimaryBorderHover = Color.FromHtml("#6EE7B7") with { A = 0.80f },
        PrimaryBorderActive = Color.FromHtml("#6EE7B7") with { A = 0.94f },
        PrimaryActiveFill = Color.FromHtml("#0D3B2E") with { A = 0.94f },
        PrimaryAccent = Color.FromHtml("#34D399"),
        PipDepleted = Color.FromHtml("#122622") with { A = 0.85f },

        SecondaryBorder = Color.FromHtml("#F59E0B") with { A = 0.54f },
        SecondaryBorderStrong = Color.FromHtml("#FBBF24") with { A = 0.88f },
        SecondaryActiveFill = Color.FromHtml("#3A2708") with { A = 0.94f },
        SecondaryAccent = Color.FromHtml("#FBBF24"),
        TurnFill = Color.FromHtml("#1E1809") with { A = 0.94f },
        TurnHover = Color.FromHtml("#2E240D") with { A = 0.98f },
        TurnPressed = Color.FromHtml("#130F05") with { A = 0.98f },

        TextPrimary = Color.FromHtml("#ECFDF5"),
        TextSecondary = Color.FromHtml("#9BC0B3"),
        TextMuted = Color.FromHtml("#608277"),

        FoodAccent = Color.FromHtml("#4ADE80"),
        MaterialsAccent = Color.FromHtml("#FB923C"),
        ExoticsAccent = Color.FromHtml("#C084FC"),
        WarningAccent = Color.FromHtml("#FB923C"),
        DangerAccent = Color.FromHtml("#F87171"),

        ShadowColor = new(0.008f, 0.024f, 0.020f, 0.54f),
        HairlineDivider = Color.FromHtml("#34D399") with { A = 0.20f },
        TooltipOutline = Color.FromHtml("#040C0B") with { A = 0.90f },

        PrimaryKeycap = new(
            Fill: Color.FromHtml("#082920") with { A = 0.96f },
            FillActive: Color.FromHtml("#0F4536") with { A = 0.98f },
            FillDisabled: Color.FromHtml("#051913") with { A = 0.68f },
            Border: Color.FromHtml("#34D399"),
            BorderActive: Color.FromHtml("#6EE7B7"),
            BorderDisabled: Color.FromHtml("#34D399") with { A = 0.24f },
            Text: Color.FromHtml("#D1FAE5"),
            TextActive: Color.FromHtml("#ECFDF5"),
            Outline: Color.FromHtml("#03140F"),
            Glow: Color.FromHtml("#10B981") with { A = 0.40f },
            GlowActive: Color.FromHtml("#34D399") with { A = 0.76f }),
        SecondaryKeycap = new(
            Fill: Color.FromHtml("#2A1C07") with { A = 0.96f },
            FillActive: Color.FromHtml("#48300C") with { A = 0.98f },
            FillDisabled: Color.FromHtml("#171004") with { A = 0.68f },
            Border: Color.FromHtml("#FBBF24"),
            BorderActive: Color.FromHtml("#FDE68A"),
            BorderDisabled: Color.FromHtml("#FBBF24") with { A = 0.24f },
            Text: Color.FromHtml("#FEF3C7"),
            TextActive: Color.FromHtml("#FFFBEB"),
            Outline: Color.FromHtml("#140D02"),
            Glow: Color.FromHtml("#F59E0B") with { A = 0.42f },
            GlowActive: Color.FromHtml("#FBBF24") with { A = 0.78f }),

        TreePanelBg = Color.FromHtml("#060E0D") with { A = 0.87f },
        TreeHeaderBg = Color.FromHtml("#0F201D") with { A = 0.96f },
        TreeHeaderHoverBg = Color.FromHtml("#16302B") with { A = 0.98f },
        TreeSelectedBg = Color.FromHtml("#0F3B2F") with { A = 0.54f },
        TreeSelectedFocusBg = Color.FromHtml("#144D3E") with { A = 0.74f },
        TreeGuideColor = Color.FromHtml("#34D399") with { A = 0.13f },
        ZoomTrackBg = Color.FromHtml("#050C0B") with { A = 0.94f },
        PanelBorderWidth = 1,
        PanelShadowSize = 6,
    };

    public static UiThemePalette HighContrast { get; } = new()
    {
        Id = UserSettings.UiThemeHighContrast,
        GlassPanel = Color.FromHtml("#05070B") with { A = 0.97f },
        GlassOverlay = Color.FromHtml("#020305") with { A = 0.99f },
        InsetCard = Color.FromHtml("#0C1018") with { A = 0.98f },
        Backdrop = Color.FromHtml("#000000") with { A = 0.72f },
        ButtonNormal = Color.FromHtml("#101622") with { A = 0.98f },
        ButtonHover = Color.FromHtml("#1D283D") with { A = 1.00f },
        ButtonPressed = Color.FromHtml("#080B12") with { A = 1.00f },
        ButtonDisabled = Color.FromHtml("#0A0D14") with { A = 0.80f },

        PrimaryBorder = Color.FromHtml("#7CE8FF") with { A = 0.88f },
        PrimaryBorderHover = Color.FromHtml("#FFFFFF"),
        PrimaryBorderActive = Color.FromHtml("#FFFFFF"),
        PrimaryActiveFill = Color.FromHtml("#0F4A66") with { A = 0.98f },
        PrimaryAccent = Color.FromHtml("#7CE8FF"),
        PipDepleted = Color.FromHtml("#1B2433") with { A = 0.95f },

        SecondaryBorder = Color.FromHtml("#FFE066") with { A = 0.90f },
        SecondaryBorderStrong = Color.FromHtml("#FFF2B2"),
        SecondaryActiveFill = Color.FromHtml("#4A3A06") with { A = 0.98f },
        SecondaryAccent = Color.FromHtml("#FFE066"),
        TurnFill = Color.FromHtml("#211A04") with { A = 0.98f },
        TurnHover = Color.FromHtml("#382C08") with { A = 1.00f },
        TurnPressed = Color.FromHtml("#141002") with { A = 1.00f },

        TextPrimary = Color.FromHtml("#FFFFFF"),
        TextSecondary = Color.FromHtml("#DCE6F2"),
        TextMuted = Color.FromHtml("#A6B6CC"),

        FoodAccent = Color.FromHtml("#74F25E"),
        MaterialsAccent = Color.FromHtml("#FFB366"),
        ExoticsAccent = Color.FromHtml("#D6A6FF"),
        WarningAccent = Color.FromHtml("#FFB366"),
        DangerAccent = Color.FromHtml("#FF7A7A"),

        ShadowColor = new(0.0f, 0.0f, 0.0f, 0.75f),
        HairlineDivider = Color.FromHtml("#9CB2CC") with { A = 0.55f },
        TooltipOutline = Color.FromHtml("#000000"),

        PrimaryKeycap = new(
            Fill: Color.FromHtml("#072638") with { A = 0.99f },
            FillActive: Color.FromHtml("#0F4C6E") with { A = 1.00f },
            FillDisabled: Color.FromHtml("#0B111A") with { A = 0.85f },
            Border: Color.FromHtml("#9CEEFF"),
            BorderActive: Color.FromHtml("#FFFFFF"),
            BorderDisabled: Color.FromHtml("#7CE8FF") with { A = 0.45f },
            Text: Color.FromHtml("#FFFFFF"),
            TextActive: Color.FromHtml("#FFFFFF"),
            Outline: Color.FromHtml("#000000"),
            Glow: Colors.Transparent,
            GlowActive: Color.FromHtml("#7CE8FF") with { A = 0.55f }),
        SecondaryKeycap = new(
            Fill: Color.FromHtml("#2B2103") with { A = 0.99f },
            FillActive: Color.FromHtml("#523F06") with { A = 1.00f },
            FillDisabled: Color.FromHtml("#141106") with { A = 0.85f },
            Border: Color.FromHtml("#FFE066"),
            BorderActive: Color.FromHtml("#FFFFFF"),
            BorderDisabled: Color.FromHtml("#FFE066") with { A = 0.45f },
            Text: Color.FromHtml("#FFFFFF"),
            TextActive: Color.FromHtml("#FFFFFF"),
            Outline: Color.FromHtml("#000000"),
            Glow: Colors.Transparent,
            GlowActive: Color.FromHtml("#FFE066") with { A = 0.55f }),

        TreePanelBg = Color.FromHtml("#04060A") with { A = 0.98f },
        TreeHeaderBg = Color.FromHtml("#101724") with { A = 0.99f },
        TreeHeaderHoverBg = Color.FromHtml("#1B273D") with { A = 1.00f },
        TreeSelectedBg = Color.FromHtml("#0E445E") with { A = 0.85f },
        TreeSelectedFocusBg = Color.FromHtml("#135C80") with { A = 0.95f },
        TreeGuideColor = Color.FromHtml("#9CB2CC") with { A = 0.30f },
        ZoomTrackBg = Color.FromHtml("#030508") with { A = 0.98f },
        PanelBorderWidth = 2,
        PanelShadowSize = 4,
    };

    public static UiThemePalette Resolve(string? themeId) =>
        UserSettings.NormalizeUiThemeId(themeId) switch
        {
            UserSettings.UiThemeImperialBrass => ImperialBrass,
            UserSettings.UiThemeDeepSpaceEmerald => DeepSpaceEmerald,
            UserSettings.UiThemeHighContrast => HighContrast,
            _ => TacticalNeon,
        };
}
