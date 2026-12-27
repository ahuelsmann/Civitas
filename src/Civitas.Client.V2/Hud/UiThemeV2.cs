using Civitas.Client.V2.Rendering;
using Godot;

namespace Civitas.Client.V2.Hud;

internal enum UiThemeModeV2
{
    Dark = 0,
    Light = 1,
}

internal enum UiLanguageV2
{
    De = 0,
    En = 1,
}

internal sealed class UiSettingsStateV2
{
    public UiThemeModeV2 Theme { get; set; } = UiThemeModeV2.Dark;
    public UiLanguageV2 Language { get; set; } = UiLanguageV2.De;
    public AtmosphereModeV2 DayTimeMode { get; set; } = AtmosphereModeV2.NordicDay;
    public WeatherModeV2 Weather { get; set; } = WeatherModeV2.Clear;
    public float AudioVolume { get; set; } = 0.55f;
    public bool AudioMuted { get; set; }

    public string T(string de, string en) => Language == UiLanguageV2.De ? de : en;
}

internal static class UiStyleV2
{
    public static Color TextPrimary(UiThemeModeV2 theme) =>
        theme == UiThemeModeV2.Light ? new Color(0.11f, 0.14f, 0.20f) : new Color(0.95f, 0.96f, 0.98f);

    public static Color TextAccent(UiThemeModeV2 theme) =>
        theme == UiThemeModeV2.Light ? new Color(0.56f, 0.36f, 0.06f) : new Color(0.96f, 0.87f, 0.58f);

    public static Color TextSecondary(UiThemeModeV2 theme) =>
        theme == UiThemeModeV2.Light ? new Color(0.24f, 0.33f, 0.44f) : new Color(0.75f, 0.85f, 0.94f);

    public static Color TextMuted(UiThemeModeV2 theme) =>
        theme == UiThemeModeV2.Light ? new Color(0.36f, 0.42f, 0.50f) : new Color(0.62f, 0.70f, 0.78f);

    public static Color BackdropColor(UiThemeModeV2 theme) =>
        theme == UiThemeModeV2.Light ? new Color(0.86f, 0.90f, 0.94f, 0.58f) : new Color(0.02f, 0.04f, 0.08f, 0.72f);

    public static StyleBoxFlat CreatePanelStyle(UiThemeModeV2 theme, bool elevated = false)
    {
        bool light = theme == UiThemeModeV2.Light;
        return new StyleBoxFlat
        {
            BgColor = light
                ? (elevated ? new Color(0.96f, 0.97f, 0.99f, 0.96f) : new Color(0.94f, 0.96f, 0.98f, 0.90f))
                : (elevated ? new Color(0.07f, 0.10f, 0.15f, 0.96f) : new Color(0.06f, 0.09f, 0.13f, 0.84f)),
            BorderColor = light
                ? (elevated ? new Color(0.62f, 0.48f, 0.22f, 0.75f) : new Color(0.46f, 0.54f, 0.64f, 0.52f))
                : (elevated ? new Color(0.88f, 0.74f, 0.42f, 0.72f) : new Color(0.60f, 0.70f, 0.82f, 0.38f)),
            BorderWidthLeft = elevated ? 2 : 1,
            BorderWidthTop = elevated ? 2 : 1,
            BorderWidthRight = elevated ? 2 : 1,
            BorderWidthBottom = elevated ? 2 : 1,
            CornerRadiusTopLeft = elevated ? 10 : 6,
            CornerRadiusTopRight = elevated ? 10 : 6,
            CornerRadiusBottomLeft = elevated ? 10 : 6,
            CornerRadiusBottomRight = elevated ? 10 : 6,
            ContentMarginLeft = elevated ? 18 : 11,
            ContentMarginRight = elevated ? 18 : 11,
            ContentMarginTop = elevated ? 14 : 7,
            ContentMarginBottom = elevated ? 14 : 7,
        };
    }

    public static StyleBoxFlat CreateCardStyle(UiThemeModeV2 theme, Color? accentBorder = null)
    {
        bool light = theme == UiThemeModeV2.Light;
        return new StyleBoxFlat
        {
            BgColor = light ? new Color(0.90f, 0.93f, 0.96f, 0.95f) : new Color(0.10f, 0.14f, 0.20f, 0.92f),
            BorderColor = accentBorder ?? (light ? new Color(0.55f, 0.62f, 0.70f, 0.60f) : new Color(0.48f, 0.60f, 0.74f, 0.45f)),
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 7,
            ContentMarginBottom = 7,
        };
    }

    public static void ApplyButtonStyle(Button btn, UiThemeModeV2 theme, bool isPrimary = false, bool isActive = false)
    {
        bool light = theme == UiThemeModeV2.Light;
        Color bg;
        Color border;
        Color fg;

        if (isActive)
        {
            bg = light ? new Color(0.18f, 0.44f, 0.58f, 0.96f) : new Color(0.24f, 0.48f, 0.62f, 0.96f);
            border = new Color(0.94f, 0.80f, 0.42f, 0.92f);
            fg = Colors.White;
        }
        else if (isPrimary)
        {
            bg = light ? new Color(0.20f, 0.40f, 0.52f, 0.94f) : new Color(0.18f, 0.34f, 0.44f, 0.92f);
            border = light ? new Color(0.74f, 0.56f, 0.22f, 0.85f) : new Color(0.92f, 0.78f, 0.45f, 0.72f);
            fg = Colors.White;
        }
        else
        {
            bg = light ? new Color(0.86f, 0.90f, 0.95f, 0.94f) : new Color(0.11f, 0.16f, 0.22f, 0.88f);
            border = light ? new Color(0.48f, 0.56f, 0.66f, 0.62f) : new Color(0.55f, 0.66f, 0.76f, 0.38f);
            fg = light ? new Color(0.10f, 0.14f, 0.20f) : new Color(0.95f, 0.96f, 0.98f);
        }

        var normal = new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthRight = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 5,
            CornerRadiusTopRight = 5,
            CornerRadiusBottomLeft = 5,
            CornerRadiusBottomRight = 5,
            ContentMarginLeft = 9,
            ContentMarginRight = 9,
            ContentMarginTop = 5,
            ContentMarginBottom = 5,
        };

        var hover = (StyleBoxFlat)normal.Duplicate();
        hover.BgColor = light
            ? bg.Darkened(0.08f)
            : bg.Lightened(0.12f);

        var disabled = (StyleBoxFlat)normal.Duplicate();
        disabled.BgColor = light ? new Color(0.84f, 0.86f, 0.89f, 0.65f) : new Color(0.08f, 0.10f, 0.14f, 0.58f);
        disabled.BorderColor = new Color(0.45f, 0.50f, 0.56f, 0.25f);

        btn.AddThemeStyleboxOverride("normal", normal);
        btn.AddThemeStyleboxOverride("hover", hover);
        btn.AddThemeStyleboxOverride("pressed", hover);
        btn.AddThemeStyleboxOverride("disabled", disabled);
        btn.AddThemeColorOverride("font_color", fg);
        btn.AddThemeColorOverride("font_hover_color", fg);
        btn.AddThemeColorOverride("font_pressed_color", fg);
        btn.AddThemeColorOverride("font_disabled_color", light ? new Color(0.48f, 0.52f, 0.58f) : new Color(0.48f, 0.54f, 0.60f));
    }

    public static Button CreateButton(string text, UiThemeModeV2 theme, bool isPrimary = false, int fontSize = 12)
    {
        var btn = new Button
        {
            Text = text,
            FocusMode = Control.FocusModeEnum.None,
        };
        btn.AddThemeFontSizeOverride("font_size", fontSize);
        ApplyButtonStyle(btn, theme, isPrimary);
        return btn;
    }
}
