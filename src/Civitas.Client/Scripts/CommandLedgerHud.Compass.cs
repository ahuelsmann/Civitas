using Civitas.Application.Presentation;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private const float CompassDialSize = 46.0f;
    private const int CompassButtonCornerRadius = 23;

    private Button? _compassButton;
    private Control? _compassRoseCanvas;
    private Action? _onCompassAlignNorth;
    private float _compassYawDegrees;
    private float _compassPitchDegrees = CameraOrientationMath.DefaultIsometricPitchDegrees;
    private CameraViewMode _compassViewMode = CameraViewMode.Isometric25D;
    private bool _compassAlignedToNorth = true;
    private float _drawnCompassYawDegrees;
    private float _drawnCompassPitchDegrees = CameraOrientationMath.DefaultIsometricPitchDegrees;
    private CameraViewMode _drawnCompassViewMode = CameraViewMode.Isometric25D;
    private bool? _drawnCompassAligned;
    private bool? _renderedCompassAligned;
    private int _renderedCompassTooltipHeading = -1;
    private int _renderedCompassTooltipPitch = -1;
    private bool? _renderedCompassTooltipAligned;
    private int _renderedViewPitchDegrees = -1;

    internal void SetCompassAlignNorthCallback(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _onCompassAlignNorth = callback;
    }

    internal void UpdateCameraOrientation(float yawDegrees, float pitchDegrees, CameraViewMode viewMode)
    {
        if (_compassButton is null || _compassRoseCanvas is null)
        {
            return;
        }

        float normalizedYaw = CameraOrientationMath.NormalizeDegrees(yawDegrees);
        float safePitch = float.IsFinite(pitchDegrees)
            ? pitchDegrees
            : CameraOrientationMath.DefaultIsometricPitchDegrees;
        bool aligned = CameraOrientationMath.IsAlignedToNorth(normalizedYaw);

        bool needsRedraw =
            MathF.Abs(CameraOrientationMath.ComputeShortestAngleDeltaDegrees(_drawnCompassYawDegrees, normalizedYaw)) > 0.05f ||
            MathF.Abs(_drawnCompassPitchDegrees - safePitch) > 0.1f ||
            _drawnCompassViewMode != viewMode ||
            _drawnCompassAligned != aligned;

        _compassYawDegrees = normalizedYaw;
        _compassPitchDegrees = safePitch;
        _compassViewMode = viewMode;
        _compassAlignedToNorth = aligned;

        if (needsRedraw)
        {
            _drawnCompassYawDegrees = normalizedYaw;
            _drawnCompassPitchDegrees = safePitch;
            _drawnCompassViewMode = viewMode;
            _drawnCompassAligned = aligned;
            _compassRoseCanvas.QueueRedraw();
        }

        if (_renderedCompassAligned != aligned)
        {
            ApplyCompassButtonTheme();
        }

        RefreshCompassTooltip();

        int roundedPitch = CameraOrientationMath.RoundPitchDegrees(safePitch);
        if (viewMode == CameraViewMode.Isometric25D &&
            _viewModeToggleButton is not null &&
            (_renderedViewMode != viewMode || _renderedViewPitchDegrees != roundedPitch))
        {
            _renderedViewMode = viewMode;
            _renderedViewPitchDegrees = roundedPitch;
            HudKeycapFactory.SetButtonLabel(_viewModeToggleButton, FormatViewModeLabel(viewMode, safePitch));
        }
    }

    private string FormatViewModeLabel(CameraViewMode viewMode, float pitchDegrees)
    {
        if (_isNarrowViewport)
        {
            return string.Empty;
        }

        return viewMode == CameraViewMode.TopDown2D
            ? Loc.Get("hud.toolbar.view_2d")
            : Loc.Format("hud.toolbar.view_3d_pitch", CameraOrientationMath.RoundPitchDegrees(pitchDegrees));
    }

    private Button BuildCompassRoseButton()
    {
        _compassButton = new Button
        {
            Name = "CompassAutoNorthButton",
            Text = string.Empty,
            CustomMinimumSize = new Vector2(CompassDialSize, CompassDialSize),
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.None,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        _compassButton.Pressed += () => _onCompassAlignNorth?.Invoke();

        _compassRoseCanvas = new Control
        {
            Name = "CompassRoseCanvas",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _compassRoseCanvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _compassRoseCanvas.Draw += DrawCompassRose;
        _compassButton.AddChild(_compassRoseCanvas);

        ApplyCompassButtonTheme();
        RefreshCompassTooltip(force: true);
        return _compassButton;
    }

    private void ApplyCompassButtonTheme()
    {
        if (_compassButton is null)
        {
            return;
        }

        _renderedCompassAligned = _compassAlignedToNorth;
        Color normalBg = _compassAlignedToNorth
            ? CivitasUiTheme.ObsidianGlass
            : CivitasUiTheme.ObsidianButton;
        Color normalBorder = _compassAlignedToNorth
            ? CivitasUiTheme.CyanBorder
            : CivitasUiTheme.BrassBorderStrong;
        Color hoverBorder = _compassAlignedToNorth
            ? CivitasUiTheme.CyanBorderHover
            : CivitasUiTheme.BrassAccent;

        _compassButton.AddThemeStyleboxOverride(
            "normal",
            CivitasUiTheme.CreateButtonBox(
                normalBg,
                normalBorder,
                padH: 0,
                padV: 0,
                cornerRadius: CompassButtonCornerRadius,
                borderWidth: CivitasUiTheme.DefaultPanelBorderWidth));
        _compassButton.AddThemeStyleboxOverride(
            "hover",
            CivitasUiTheme.CreateButtonBox(
                CivitasUiTheme.ObsidianButtonHover,
                hoverBorder,
                padH: 0,
                padV: 0,
                cornerRadius: CompassButtonCornerRadius,
                borderWidth: CivitasUiTheme.DefaultPanelBorderWidth));
        _compassButton.AddThemeStyleboxOverride(
            "pressed",
            CivitasUiTheme.CreateButtonBox(
                CivitasUiTheme.ObsidianButtonPressed,
                CivitasUiTheme.CyanBorderActive,
                padH: 0,
                padV: 0,
                cornerRadius: CompassButtonCornerRadius,
                borderWidth: CivitasUiTheme.DefaultPanelBorderWidth));
        _compassButton.AddThemeStyleboxOverride("focus", new StyleBoxEmpty());
        _compassRoseCanvas?.QueueRedraw();
    }

    private void ApplyCompassLocalization()
    {
        RefreshCompassTooltip(force: true);
        _renderedViewPitchDegrees = -1;
    }

    private void RefreshCompassTooltip(bool force = false)
    {
        if (_compassButton is null)
        {
            return;
        }

        int heading = CameraOrientationMath.RoundCompassHeadingDegrees(_compassYawDegrees);
        int pitch = CameraOrientationMath.RoundPitchDegrees(_compassPitchDegrees);
        if (!force &&
            _renderedCompassTooltipHeading == heading &&
            _renderedCompassTooltipPitch == pitch &&
            _renderedCompassTooltipAligned == _compassAlignedToNorth)
        {
            return;
        }

        _renderedCompassTooltipHeading = heading;
        _renderedCompassTooltipPitch = pitch;
        _renderedCompassTooltipAligned = _compassAlignedToNorth;
        string key = _compassAlignedToNorth
            ? "hud.toolbar.compass_tooltip_aligned"
            : "hud.toolbar.compass_tooltip_rotated";
        _compassButton.TooltipText = Loc.Format(key, heading, pitch);
    }

    private void DrawCompassRose()
    {
        if (_compassRoseCanvas is null)
        {
            return;
        }

        Vector2 size = _compassRoseCanvas.Size;
        if (size.X <= 4.0f || size.Y <= 4.0f)
        {
            return;
        }

        Vector2 center = size * 0.5f;
        float radius = (MathF.Min(size.X, size.Y) * 0.5f) - 4.0f;

        Color ringColor = _compassAlignedToNorth
            ? CivitasUiTheme.CyanBorder with { A = 0.55f }
            : CivitasUiTheme.BrassBorderStrong with { A = 0.78f };
        _compassRoseCanvas.DrawArc(center, radius, 0.0f, MathF.Tau, 40, ringColor, 1.25f, antialiased: true);

        for (int i = 0; i < 8; i++)
        {
            float angle = i * (MathF.PI * 0.25f);
            var tickDir = new Vector2(MathF.Sin(angle), -MathF.Cos(angle));
            bool isCardinal = (i & 1) == 0;
            float inner = radius - (isCardinal ? 3.2f : 1.8f);
            Color tickColor = CivitasUiTheme.TextMuted with { A = isCardinal ? 0.65f : 0.35f };
            _compassRoseCanvas.DrawLine(
                center + (tickDir * inner),
                center + (tickDir * radius),
                tickColor,
                isCardinal ? 1.25f : 1.0f,
                antialiased: true);
        }

        (float northX, float northY) = CameraOrientationMath.ComputeCompassNorthVector2D(_compassYawDegrees);
        var northDir = new Vector2(northX, northY);
        var perp = new Vector2(-northDir.Y, northDir.X);

        float northTipLen = radius * 0.54f;
        float southTipLen = radius * 0.48f;
        float baseHalfWidth = 3.1f;

        Vector2 northTip = center + (northDir * northTipLen);
        Vector2 southTip = center - (northDir * southTipLen);
        Vector2 leftBase = center - (perp * baseHalfWidth);
        Vector2 rightBase = center + (perp * baseHalfWidth);

        _compassRoseCanvas.DrawColoredPolygon(
            [northTip, leftBase, rightBase],
            CivitasUiTheme.DangerAccent);
        _compassRoseCanvas.DrawColoredPolygon(
            [southTip, rightBase, leftBase],
            CivitasUiTheme.TextSecondary with { A = 0.58f });

        _compassRoseCanvas.DrawCircle(center, 2.7f, CivitasUiTheme.ObsidianOverlay);
        _compassRoseCanvas.DrawCircle(center, 1.7f, CivitasUiTheme.TextPrimary);

        Font? font = ThemeDB.FallbackFont;
        if (font is not null)
        {
            const int fontSize = 10;
            string northGlyph = Loc.Get("hud.toolbar.compass_label");
            Vector2 textSize = font.GetStringSize(northGlyph, HorizontalAlignment.Left, -1, fontSize);
            float ascent = font.GetAscent(fontSize);
            Vector2 labelCenter = center + (northDir * (radius - 3.6f));
            Vector2 drawPos = labelCenter + new Vector2(-textSize.X * 0.5f, ascent * 0.36f);
            Color labelColor = _compassAlignedToNorth ? CivitasUiTheme.CyanAccent : CivitasUiTheme.BrassAccent;
            _compassRoseCanvas.DrawStringOutline(
                font,
                drawPos,
                northGlyph,
                HorizontalAlignment.Left,
                -1,
                fontSize,
                2,
                CivitasUiTheme.ActivePalette.TooltipOutline);
            _compassRoseCanvas.DrawString(
                font,
                drawPos,
                northGlyph,
                HorizontalAlignment.Left,
                -1,
                fontSize,
                labelColor);
        }
    }
}
