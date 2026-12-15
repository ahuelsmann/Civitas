using Civitas.Core.World;

namespace Civitas.Client;

public partial class Main
{
    private TileYieldResourceOverlay? _yieldOverlay;
    private bool _isYieldOverlayEnabled;

    private void InitializeYieldOverlay()
    {
        _yieldOverlay = _compositionRoot.CreateTileYieldResourceOverlay();
        AddChild(_yieldOverlay);
        _yieldOverlay.BindScene(_sceneBuilder, _cameraRig.Camera);
        _hud.SetYieldOverlayToggleCallback(ToggleYieldOverlayFromAction);
    }

    private void ToggleYieldOverlayFromAction()
    {
        if (_cameraRig.ActiveScale != MapScale.Planet)
        {
            return;
        }

        _isYieldOverlayEnabled = !_isYieldOverlayEnabled;
        _unitActionStatusMessage = _compositionRoot.LocalizationService.Get(
            _isYieldOverlayEnabled ? "hud.yield_overlay.enabled" : "hud.yield_overlay.disabled");
        MarkYieldOverlayDirty();
    }

    private void MarkYieldOverlayDirty()
    {
        _yieldOverlay?.MarkSettlerSitesDirty();
    }

    private void UpdateYieldOverlayState(MapScale activeScale, bool settlerSelectedAlive)
    {
        bool uiBlocking = _hud.IsLedgerOpen || _pauseMenu.IsOpen;
        bool showOnPlanet = activeScale == MapScale.Planet && !uiBlocking && _isYieldOverlayEnabled;
        bool showSettlerSites = _isYieldOverlayEnabled && (settlerSelectedAlive || HasAnyPlayerSettlerAlive());

        _yieldOverlay?.UpdateState(showOnPlanet, showSettlerSites, _elapsedSeconds);
        _hud.UpdateYieldOverlayButton(_isYieldOverlayEnabled, activeScale);
    }

    private bool HasAnyPlayerSettlerAlive()
    {
        if (_sceneBuilder.Session.Settler.IsAlive)
        {
            return true;
        }

        foreach (Civitas.Core.Units.PlanetaryUnitState unit in _sceneBuilder.Session.Units)
        {
            if (unit.IsAlive &&
                unit.Kind == Civitas.Core.Units.UnitKind.Settler &&
                string.Equals(unit.OwnerCivId, Civitas.Core.Units.PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }
}
