using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private Button? _yieldToggleButton;
    private Control? _yieldToggleDivider;
    private Action? _onToggleYieldOverlay;
    private bool? _renderedYieldOverlayActive;
    private MapScale? _renderedYieldOverlayScale;

    internal void SetYieldOverlayToggleCallback(Action callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _onToggleYieldOverlay = callback;
    }

    internal void UpdateYieldOverlayButton(bool isActive, MapScale activeScale)
    {
        if (_yieldToggleButton is null || _yieldToggleDivider is null)
        {
            return;
        }

        bool showToggle = activeScale == MapScale.Planet;
        _yieldToggleButton.Visible = showToggle;
        _yieldToggleDivider.Visible = showToggle;

        if (_renderedYieldOverlayActive == isActive && _renderedYieldOverlayScale == activeScale)
        {
            return;
        }

        _renderedYieldOverlayActive = isActive;
        _renderedYieldOverlayScale = activeScale;
        HudKeycapFactory.SetButtonLabel(
            _yieldToggleButton,
            _isNarrowViewport ? string.Empty : Loc.Get(isActive ? "hud.toolbar.yields_on" : "hud.toolbar.yields_off"));
        CivitasUiTheme.ApplyPillButtonTheme(
            _yieldToggleButton,
            isActive: isActive,
            brassAccent: isActive,
            padH: 7,
            padV: 3,
            fontSize: 12);
    }

    private void AttachYieldToggleButton(HBoxContainer cameraControls)
    {
        _yieldToggleDivider = TrackBottomHubDivider(16.0f);
        _yieldToggleButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.toolbar.yields_off"),
            "Y",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "YieldToggleButton",
            tooltipText: Loc.Get("hud.toolbar.yields_tooltip"));
        _yieldToggleButton.Pressed += () => _onToggleYieldOverlay?.Invoke();

        cameraControls.AddChild(_yieldToggleDivider);
        cameraControls.AddChild(_yieldToggleButton);
    }

    private void ApplyYieldToggleLocalization()
    {
        if (_yieldToggleButton is not null)
        {
            _yieldToggleButton.TooltipText = Loc.Get("hud.toolbar.yields_tooltip");
            _renderedYieldOverlayActive = null;
            _renderedYieldOverlayScale = null;
        }
    }
}
