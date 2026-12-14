using Civitas.Core.World;

namespace Civitas.Client;

public partial class Main
{
    private TileYieldResourceOverlay? _yieldOverlay;
    private bool _yieldOverlayManualToggle;
    private bool _yieldOverlaySuppressedForSettler;
    private bool _wasSettlerSelected;
    private int? _lastSelectedSettlerUnitId;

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

        bool settlerSelectedAlive = IsAnyPlayerSettlerSelectedAlive();
        bool currentlyActive = IsYieldOverlayEffectivelyActive(settlerSelectedAlive);

        if (currentlyActive)
        {
            _yieldOverlayManualToggle = false;
            if (settlerSelectedAlive)
            {
                _yieldOverlaySuppressedForSettler = true;
            }
        }
        else
        {
            _yieldOverlayManualToggle = true;
            _yieldOverlaySuppressedForSettler = false;
        }

        _unitActionStatusMessage = _compositionRoot.LocalizationService.Get(
            !currentlyActive ? "hud.yield_overlay.enabled" : "hud.yield_overlay.disabled");
        MarkYieldOverlayDirty();
    }

    private bool IsYieldOverlayEffectivelyActive(bool settlerSelectedAlive) =>
        _yieldOverlayManualToggle || (settlerSelectedAlive && !_yieldOverlaySuppressedForSettler);

    private void MarkYieldOverlayDirty()
    {
        _yieldOverlay?.MarkSettlerSitesDirty();
    }

    private void UpdateYieldOverlayState(MapScale activeScale, bool settlerSelectedAlive)
    {
        bool effectiveSettlerSelected = settlerSelectedAlive || IsAnyPlayerSettlerSelectedAlive();
        int? activeSettlerUnitId = ResolveSelectedSettlerUnitId();

        if (effectiveSettlerSelected && (!_wasSettlerSelected || activeSettlerUnitId != _lastSelectedSettlerUnitId))
        {
            // Newly selecting a Settler (or switching to a different Settler) restores automatic site highlights.
            _yieldOverlaySuppressedForSettler = false;
        }
        else if (!effectiveSettlerSelected && _wasSettlerSelected)
        {
            _yieldOverlaySuppressedForSettler = false;
        }

        _wasSettlerSelected = effectiveSettlerSelected;
        _lastSelectedSettlerUnitId = effectiveSettlerSelected ? activeSettlerUnitId : null;

        bool uiBlocking = _hud.IsLedgerOpen || _pauseMenu.IsOpen;
        bool showOnPlanet = activeScale == MapScale.Planet && !uiBlocking && IsYieldOverlayEffectivelyActive(effectiveSettlerSelected);
        bool showSettlerSites = effectiveSettlerSelected || (_yieldOverlayManualToggle && HasAnyPlayerSettlerAlive());

        _yieldOverlay?.UpdateState(showOnPlanet, showSettlerSites, _elapsedSeconds);
        _hud.UpdateYieldOverlayButton(IsYieldOverlayEffectivelyActive(effectiveSettlerSelected), activeScale);
    }

    private int? ResolveSelectedSettlerUnitId()
    {
        if (ResolveSelectedPlanetUnit() is { Kind: Civitas.Core.Units.UnitKind.Settler, IsAlive: true } unit)
        {
            return unit.Id;
        }

        return _isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive ? -1 : null;
    }

    private bool IsAnyPlayerSettlerSelectedAlive()
    {
        if (_isSettlerSelected && _sceneBuilder.Session.Settler.IsAlive)
        {
            return true;
        }

        return ResolveSelectedPlanetUnit() is { Kind: Civitas.Core.Units.UnitKind.Settler, IsAlive: true };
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
