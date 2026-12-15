using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Simulation;

namespace Civitas.Application.Settings;

/// <summary>
/// Immutable, self-normalizing user preference snapshot persisted to <c>user://settings.json</c>.
/// </summary>
public sealed record UserSettings
{
    public const string DefaultLanguageCode = "de-DE";
    public const string EnglishLanguageCode = "en-US";

    public const string ViewMode2D = "2D";
    public const string ViewMode3D = "3D";

    public const float MinSpeed = 0.5f;
    public const float MaxSpeed = 2.5f;
    public const float DefaultZoomSpeed = 1.0f;
    public const float DefaultPanSpeed = 1.0f;

    public const string DayNightAuto = "Auto";
    public const string DayNightDay = "Day";
    public const string DayNightDusk = "Dusk";
    public const string DayNightNight = "Night";
    public const string DayNightDawn = "Dawn";

    public const float MinDayDurationSeconds = 5.0f;
    public const float MaxDayDurationSeconds = 600.0f;
    public const float DefaultDayDurationSeconds = 60.0f;

    public const float MinDuskDurationSeconds = 1.0f;
    public const float MaxDuskDurationSeconds = 120.0f;
    public const float DefaultDuskDurationSeconds = 5.0f;

    public const float MinNightDurationSeconds = 5.0f;
    public const float MaxNightDurationSeconds = 600.0f;
    public const float DefaultNightDurationSeconds = 15.0f;

    public const float MinDawnDurationSeconds = 1.0f;
    public const float MaxDawnDurationSeconds = 120.0f;
    public const float DefaultDawnDurationSeconds = 5.0f;

    public const float MinVolume = 0.0f;
    public const float MaxVolume = 1.0f;
    public const float DefaultMasterVolume = 0.8f;
    public const float DefaultMusicVolume = 0.6f;
    public const float DefaultSfxVolume = 0.8f;

    public const string WindowMaximized = "Maximized";
    public const string WindowWindowed = "Windowed";
    public const string WindowFullscreen = "Fullscreen";

    public const string UiThemeTacticalNeon = "TacticalNeon";
    public const string UiThemeImperialBrass = "ImperialBrass";
    public const string UiThemeDeepSpaceEmerald = "DeepSpaceEmerald";
    public const string UiThemeHighContrast = "HighContrast";

    public const string TerrainSurfaceStylized = "Stylized";
    public const string TerrainSurfacePbrTextured = "PbrTextured";

    public const int MinUiScalePercent = 75;
    public const int MaxUiScalePercent = 125;
    public const int DefaultUiScalePercent = 100;
    public const int UiScaleStepPercent = 5;

    /// <summary>Gets the canonical default settings snapshot.</summary>
    public static UserSettings Default { get; } = new();

    /// <summary>Gets the supported UI language codes.</summary>
    public static IReadOnlyList<string> SupportedLanguageCodes { get; } =
        [DefaultLanguageCode, EnglishLanguageCode];

    /// <summary>Gets the supported camera view mode codes.</summary>
    public static IReadOnlyList<string> SupportedViewModes { get; } =
        [ViewMode3D, ViewMode2D];

    /// <summary>Gets the supported day/night cycle modes.</summary>
    public static IReadOnlyList<string> SupportedDayNightModes { get; } =
        [DayNightAuto, DayNightDay, DayNightDusk, DayNightNight, DayNightDawn];

    /// <summary>Gets the supported window start modes.</summary>
    public static IReadOnlyList<string> SupportedWindowStartModes { get; } =
        [WindowMaximized, WindowWindowed, WindowFullscreen];

    /// <summary>Gets the supported live-switchable HUD themes.</summary>
    public static IReadOnlyList<string> SupportedUiThemes { get; } =
        [UiThemeTacticalNeon, UiThemeImperialBrass, UiThemeDeepSpaceEmerald, UiThemeHighContrast];

    /// <summary>Gets the supported planetary terrain surface styles (<c>Stylized</c> vs. <c>PbrTextured</c>).</summary>
    public static IReadOnlyList<string> SupportedTerrainSurfaceStyles { get; } =
        [TerrainSurfaceStylized, TerrainSurfacePbrTextured];

    /// <summary>Gets the preferred BCP-47 UI language code (<c>de-DE</c> or <c>en-US</c>).</summary>
    public string LanguageCode { get; init; } = DefaultLanguageCode;

    /// <summary>Gets the default camera view mode (<c>3D</c> or <c>2D</c>).</summary>
    public string DefaultViewMode { get; init; } = ViewMode3D;

    /// <summary>Gets the mouse-wheel zoom speed multiplier in [0.5, 2.5].</summary>
    public float ZoomSpeed { get; init; } = DefaultZoomSpeed;

    /// <summary>Gets the camera pan speed multiplier in [0.5, 2.5].</summary>
    public float PanSpeed { get; init; } = DefaultPanSpeed;

    /// <summary>Gets the day/night lighting mode (<c>Auto</c>, <c>Day</c>, <c>Dusk</c>, <c>Night</c>, or <c>Dawn</c>).</summary>
    public string DayNightCycleMode { get; init; } = DayNightAuto;

    /// <summary>Gets the Day phase duration in seconds within [5, 600] (default 60s).</summary>
    public float DayDurationSeconds { get; init; } = DefaultDayDurationSeconds;

    /// <summary>Gets the Dusk phase duration in seconds within [1, 120] (default 5s).</summary>
    public float DuskDurationSeconds { get; init; } = DefaultDuskDurationSeconds;

    /// <summary>Gets the Night phase duration in seconds within [5, 600] (default 15s).</summary>
    public float NightDurationSeconds { get; init; } = DefaultNightDurationSeconds;

    /// <summary>Gets the Dawn phase duration in seconds within [1, 120] (default 5s).</summary>
    public float DawnDurationSeconds { get; init; } = DefaultDawnDurationSeconds;

    /// <summary>Gets the master audio bus linear volume in [0.0, 1.0].</summary>
    public float MasterVolume { get; init; } = DefaultMasterVolume;

    /// <summary>Gets the music audio bus linear volume in [0.0, 1.0].</summary>
    public float MusicVolume { get; init; } = DefaultMusicVolume;

    /// <summary>Gets the SFX audio bus linear volume in [0.0, 1.0].</summary>
    public float SfxVolume { get; init; } = DefaultSfxVolume;

    /// <summary>Gets the startup window mode (<c>Maximized</c>, <c>Windowed</c>, or <c>Fullscreen</c>).</summary>
    public string WindowStartMode { get; init; } = WindowMaximized;

    /// <summary>Gets the active UI visual theme identifier (<c>TacticalNeon</c>, <c>ImperialBrass</c>, <c>DeepSpaceEmerald</c>, or <c>HighContrast</c>).</summary>
    public string UiThemeId { get; init; } = UiThemeTacticalNeon;

    /// <summary>Gets the user UI scale percentage multiplier in [75, 125] (step 5%, default 100).</summary>
    public int UiScalePercent { get; init; } = DefaultUiScalePercent;

    /// <summary>Gets the planetary terrain surface style (<c>Stylized</c> or <c>PbrTextured</c>).</summary>
    public string TerrainSurfaceStyle { get; init; } = TerrainSurfaceStylized;

    /// <summary>
    /// Returns a normalized copy with every enum-like string canonicalized and all numeric values clamped
    /// to safe, finite ranges (protecting against hand-edited JSON anomalies).
    /// </summary>
    public UserSettings Normalize()
    {
        string normalizedLanguage = NormalizeLanguageCode(LanguageCode);
        string normalizedViewMode = NormalizeViewMode(DefaultViewMode);
        float normalizedZoom = ClampSpeed(ZoomSpeed, DefaultZoomSpeed);
        float normalizedPan = ClampSpeed(PanSpeed, DefaultPanSpeed);
        string normalizedDayNight = NormalizeDayNightCycleMode(DayNightCycleMode);
        float normalizedDaySeconds = ClampDayDurationSeconds(DayDurationSeconds);
        float normalizedDuskSeconds = ClampDuskDurationSeconds(DuskDurationSeconds);
        float normalizedNightSeconds = ClampNightDurationSeconds(NightDurationSeconds);
        float normalizedDawnSeconds = ClampDawnDurationSeconds(DawnDurationSeconds);
        float normalizedMaster = ClampVolume(MasterVolume, DefaultMasterVolume);
        float normalizedMusic = ClampVolume(MusicVolume, DefaultMusicVolume);
        float normalizedSfx = ClampVolume(SfxVolume, DefaultSfxVolume);
        string normalizedWindow = NormalizeWindowStartMode(WindowStartMode);
        string normalizedUiTheme = NormalizeUiThemeId(UiThemeId);
        int normalizedUiScalePercent = NormalizeUiScalePercent(UiScalePercent);
        string normalizedTerrainStyle = NormalizeTerrainSurfaceStyle(TerrainSurfaceStyle);

        if (string.Equals(LanguageCode, normalizedLanguage, StringComparison.Ordinal) &&
            string.Equals(DefaultViewMode, normalizedViewMode, StringComparison.Ordinal) &&
            ZoomSpeed.Equals(normalizedZoom) &&
            PanSpeed.Equals(normalizedPan) &&
            string.Equals(DayNightCycleMode, normalizedDayNight, StringComparison.Ordinal) &&
            DayDurationSeconds.Equals(normalizedDaySeconds) &&
            DuskDurationSeconds.Equals(normalizedDuskSeconds) &&
            NightDurationSeconds.Equals(normalizedNightSeconds) &&
            DawnDurationSeconds.Equals(normalizedDawnSeconds) &&
            MasterVolume.Equals(normalizedMaster) &&
            MusicVolume.Equals(normalizedMusic) &&
            SfxVolume.Equals(normalizedSfx) &&
            string.Equals(WindowStartMode, normalizedWindow, StringComparison.Ordinal) &&
            string.Equals(UiThemeId, normalizedUiTheme, StringComparison.Ordinal) &&
            UiScalePercent == normalizedUiScalePercent &&
            string.Equals(TerrainSurfaceStyle, normalizedTerrainStyle, StringComparison.Ordinal))
        {
            return this;
        }

        return new UserSettings
        {
            LanguageCode = normalizedLanguage,
            DefaultViewMode = normalizedViewMode,
            ZoomSpeed = normalizedZoom,
            PanSpeed = normalizedPan,
            DayNightCycleMode = normalizedDayNight,
            DayDurationSeconds = normalizedDaySeconds,
            DuskDurationSeconds = normalizedDuskSeconds,
            NightDurationSeconds = normalizedNightSeconds,
            DawnDurationSeconds = normalizedDawnSeconds,
            MasterVolume = normalizedMaster,
            MusicVolume = normalizedMusic,
            SfxVolume = normalizedSfx,
            WindowStartMode = normalizedWindow,
            UiThemeId = normalizedUiTheme,
            UiScalePercent = normalizedUiScalePercent,
            TerrainSurfaceStyle = normalizedTerrainStyle,
        };
    }

    /// <summary>Resolves <see cref="LanguageCode"/> as a <see cref="CivitasLanguage"/>.</summary>
    public CivitasLanguage GetLanguage() =>
        CivitasLanguageExtensions.TryParseCultureCode(LanguageCode, out CivitasLanguage language)
            ? language
            : CivitasLanguage.German;

    /// <summary>Resolves <see cref="DefaultViewMode"/> as a <see cref="CameraViewMode"/>.</summary>
    public CameraViewMode GetCameraViewMode() =>
        string.Equals(NormalizeViewMode(DefaultViewMode), ViewMode2D, StringComparison.Ordinal)
            ? CameraViewMode.TopDown2D
            : CameraViewMode.Isometric25D;

    /// <summary>Resolves the normalized 4-phase Day/Night durations snapshot.</summary>
    public DayNightCycleDurations GetDayNightCycleDurations() =>
        new DayNightCycleDurations(
            DayDurationSeconds,
            DuskDurationSeconds,
            NightDurationSeconds,
            DawnDurationSeconds).Normalize();

    /// <summary>Normalizes a language tag or name into <c>de-DE</c> or <c>en-US</c>.</summary>
    public static string NormalizeLanguageCode(string? value) =>
        CivitasLanguageExtensions.TryParseCultureCode(value, out CivitasLanguage language)
            ? language.ToCultureCode()
            : DefaultLanguageCode;

    /// <summary>Normalizes a view mode string into <c>3D</c> or <c>2D</c>.</summary>
    public static string NormalizeViewMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return ViewMode3D;
        }

        string trimmed = value.Trim();
        if (string.Equals(trimmed, ViewMode2D, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, nameof(CameraViewMode.TopDown2D), StringComparison.OrdinalIgnoreCase))
        {
            return ViewMode2D;
        }

        if (string.Equals(trimmed, ViewMode3D, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, nameof(CameraViewMode.Isometric25D), StringComparison.OrdinalIgnoreCase))
        {
            return ViewMode3D;
        }

        return ViewMode3D;
    }

    /// <summary>Normalizes a day/night cycle mode string into one of the five canonical values.</summary>
    public static string NormalizeDayNightCycleMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return DayNightAuto;
        }

        string trimmed = value.Trim();
        if (string.Equals(trimmed, DayNightAuto, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "AutoCycle", StringComparison.OrdinalIgnoreCase))
        {
            return DayNightAuto;
        }

        if (string.Equals(trimmed, DayNightDay, StringComparison.OrdinalIgnoreCase))
        {
            return DayNightDay;
        }

        if (string.Equals(trimmed, DayNightDusk, StringComparison.OrdinalIgnoreCase))
        {
            return DayNightDusk;
        }

        if (string.Equals(trimmed, DayNightNight, StringComparison.OrdinalIgnoreCase))
        {
            return DayNightNight;
        }

        if (string.Equals(trimmed, DayNightDawn, StringComparison.OrdinalIgnoreCase))
        {
            return DayNightDawn;
        }

        return DayNightAuto;
    }

    /// <summary>Normalizes a window start mode string into <c>Maximized</c>, <c>Windowed</c>, or <c>Fullscreen</c>.</summary>
    public static string NormalizeWindowStartMode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return WindowMaximized;
        }

        string trimmed = value.Trim();
        if (string.Equals(trimmed, WindowWindowed, StringComparison.OrdinalIgnoreCase))
        {
            return WindowWindowed;
        }

        if (string.Equals(trimmed, WindowFullscreen, StringComparison.OrdinalIgnoreCase))
        {
            return WindowFullscreen;
        }

        if (string.Equals(trimmed, WindowMaximized, StringComparison.OrdinalIgnoreCase))
        {
            return WindowMaximized;
        }

        return WindowMaximized;
    }

    /// <summary>Clamps a camera speed multiplier into [<see cref="MinSpeed"/>, <see cref="MaxSpeed"/>], falling back on non-finite values.</summary>
    public static float ClampSpeed(float value, float fallback = DefaultZoomSpeed) =>
        float.IsFinite(value)
            ? Math.Clamp(value, MinSpeed, MaxSpeed)
            : fallback;

    /// <summary>Clamps a linear audio volume into [<see cref="MinVolume"/>, <see cref="MaxVolume"/>], falling back on non-finite values.</summary>
    public static float ClampVolume(float value, float fallback = DefaultMasterVolume) =>
        float.IsFinite(value)
            ? Math.Clamp(value, MinVolume, MaxVolume)
            : fallback;

    /// <summary>Clamps Day duration seconds into [<see cref="MinDayDurationSeconds"/>, <see cref="MaxDayDurationSeconds"/>], falling back on non-finite values.</summary>
    public static float ClampDayDurationSeconds(float value) =>
        ClampDurationSeconds(value, MinDayDurationSeconds, MaxDayDurationSeconds, DefaultDayDurationSeconds);

    /// <summary>Clamps Dusk duration seconds into [<see cref="MinDuskDurationSeconds"/>, <see cref="MaxDuskDurationSeconds"/>], falling back on non-finite values.</summary>
    public static float ClampDuskDurationSeconds(float value) =>
        ClampDurationSeconds(value, MinDuskDurationSeconds, MaxDuskDurationSeconds, DefaultDuskDurationSeconds);

    /// <summary>Clamps Night duration seconds into [<see cref="MinNightDurationSeconds"/>, <see cref="MaxNightDurationSeconds"/>], falling back on non-finite values.</summary>
    public static float ClampNightDurationSeconds(float value) =>
        ClampDurationSeconds(value, MinNightDurationSeconds, MaxNightDurationSeconds, DefaultNightDurationSeconds);

    /// <summary>Clamps Dawn duration seconds into [<see cref="MinDawnDurationSeconds"/>, <see cref="MaxDawnDurationSeconds"/>], falling back on non-finite values.</summary>
    public static float ClampDawnDurationSeconds(float value) =>
        ClampDurationSeconds(value, MinDawnDurationSeconds, MaxDawnDurationSeconds, DefaultDawnDurationSeconds);

    /// <summary>Normalizes a UI theme identifier into one of the four canonical theme IDs.</summary>
    public static string NormalizeUiThemeId(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return UiThemeTacticalNeon;
        }

        string trimmed = value.Trim();
        if (string.Equals(trimmed, UiThemeTacticalNeon, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Tactical Neon", StringComparison.OrdinalIgnoreCase))
        {
            return UiThemeTacticalNeon;
        }

        if (string.Equals(trimmed, UiThemeImperialBrass, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Imperial Brass", StringComparison.OrdinalIgnoreCase))
        {
            return UiThemeImperialBrass;
        }

        if (string.Equals(trimmed, UiThemeDeepSpaceEmerald, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "Deep Space Emerald", StringComparison.OrdinalIgnoreCase))
        {
            return UiThemeDeepSpaceEmerald;
        }

        if (string.Equals(trimmed, UiThemeHighContrast, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "High Contrast", StringComparison.OrdinalIgnoreCase))
        {
            return UiThemeHighContrast;
        }

        return UiThemeTacticalNeon;
    }

    /// <summary>Clamps and snaps the UI scale percentage into [<see cref="MinUiScalePercent"/>, <see cref="MaxUiScalePercent"/>] in 5% steps.</summary>
    public static int NormalizeUiScalePercent(int value)
    {
        int clamped = Math.Clamp(value, MinUiScalePercent, MaxUiScalePercent);
        int offset = clamped - MinUiScalePercent;
        int snappedOffset = ((offset + (UiScaleStepPercent / 2)) / UiScaleStepPercent) * UiScaleStepPercent;
        return Math.Clamp(MinUiScalePercent + snappedOffset, MinUiScalePercent, MaxUiScalePercent);
    }

    /// <summary>Normalizes a terrain surface style into <c>Stylized</c> or <c>PbrTextured</c>.</summary>
    public static string NormalizeTerrainSurfaceStyle(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return TerrainSurfaceStylized;
        }

        string trimmed = value.Trim();
        if (string.Equals(trimmed, TerrainSurfacePbrTextured, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "PBR", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "PBR Textured", StringComparison.OrdinalIgnoreCase) ||
            string.Equals(trimmed, "PBR Texturiert", StringComparison.OrdinalIgnoreCase))
        {
            return TerrainSurfacePbrTextured;
        }

        return TerrainSurfaceStylized;
    }

    private static float ClampDurationSeconds(float value, float min, float max, float fallback) =>
        float.IsFinite(value)
            ? Math.Clamp(value, min, max)
            : fallback;
}
