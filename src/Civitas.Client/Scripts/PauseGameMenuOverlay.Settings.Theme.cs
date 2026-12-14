using Godot;

namespace Civitas.Client;

public partial class PauseGameMenuOverlay
{
    private static void StyleOptionButton(OptionButton option)
    {
        CivitasUiTheme.ApplyPillButtonTheme(option, isActive: false, brassAccent: false, padH: 11, padV: 5, fontSize: 15);
        EnableKeyboardFocus(option);
        PopupMenu popup = option.GetPopup();
        popup.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.CyanBorder,
                marginH: 6,
                marginV: 6,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 5,
                borderWidth: 1,
                shadowSize: 12));
        popup.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        popup.AddThemeColorOverride("font_hover_color", CivitasUiTheme.CyanAccent);
        popup.AddThemeFontSizeOverride("font_size", 15);
    }

    private static void StyleSlider(HSlider slider)
    {
        var rail = CreateSliderRailStyle(CivitasUiTheme.CyanBorder, borderWidth: 1);
        var focusedRail = CreateSliderRailStyle(CivitasUiTheme.CyanAccent, borderWidth: 2);
        var fill = new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.CyanActiveFill,
            BorderColor = CivitasUiTheme.CyanBorderActive,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };
        var fillHighlight = new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.CyanAccent with { A = 0.45f },
            BorderColor = CivitasUiTheme.CyanAccent,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

        slider.AddThemeStyleboxOverride("slider", rail);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fillHighlight);
        slider.FocusEntered += () => slider.AddThemeStyleboxOverride("slider", focusedRail);
        slider.FocusExited += () => slider.AddThemeStyleboxOverride("slider", rail);
    }

    private static StyleBoxFlat CreateSliderRailStyle(Color borderColor, int borderWidth) =>
        new()
        {
            BgColor = CivitasUiTheme.ObsidianButton,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

    private static void EnableKeyboardFocus(Control control)
    {
        control.FocusMode = Control.FocusModeEnum.All;
        control.MouseForcePassScrollEvents = true;
        control.AddThemeStyleboxOverride(
            "focus",
            new StyleBoxFlat
            {
                DrawCenter = false,
                BorderColor = CivitasUiTheme.CyanBorderActive,
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomLeft = 5,
                CornerRadiusBottomRight = 5,
            });
    }
}
