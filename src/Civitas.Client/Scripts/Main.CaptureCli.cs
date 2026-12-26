using System;
using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class Main
{
    private void ApplyCliSeedOverrideIfRequested(string[] userArgs)
    {
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--seed=", StringComparison.OrdinalIgnoreCase) &&
                ulong.TryParse(
                    arg["--seed=".Length..].Trim(),
                    NumberStyles.Integer,
                    CultureInfo.InvariantCulture,
                    out ulong parsedSeed) &&
                parsedSeed != 0UL)
            {
                _activeSeed = new WorldSeed(parsedSeed);
                return;
            }
        }
    }

    private void ApplyCaptureCameraCliFlagsIfRequested(string[] userArgs)
    {
        bool isCaptureMode = TryResolveCliCapturePath(userArgs, out _);
        bool captureSettle = isCaptureMode && Array.Exists(
            userArgs,
            static arg => string.Equals(arg, "--capture-settle", StringComparison.OrdinalIgnoreCase));
        bool captureFire = isCaptureMode && Array.Exists(
            userArgs,
            static arg => string.Equals(arg, "--capture-fire", StringComparison.OrdinalIgnoreCase));

        bool wantsCityScale = TryResolveCliScale(userArgs, out MapScale cliScale) && cliScale == MapScale.City;

        Vector3? customTarget = null;
        if ((_cameraRig.ActiveScale == MapScale.Planet || wantsCityScale) && (captureSettle || captureFire))
        {
            PlanetTurnSession session = _sceneBuilder.Session;
            HexCoord settleCoord = session.Settler.Position;
            if (captureSettle && session.Settler.IsAlive)
            {
                _ = session.TrySettle();
                _selectedCoord = settleCoord;
                _selectedPlanetUnitId = null;
                _isSettlerSelected = false;
            }

            if (captureFire && !session.HasFireTechUnlocked && session.HasFoundedFirstSettlement)
            {
                int requiredTurns = session.GetFireRequiredTurns();
                for (int i = 0; i < requiredTurns && !session.HasFireTechUnlocked; i++)
                {
                    _sceneBuilder.Campaign.EndTurn();
                }
            }

            if (wantsCityScale && _sceneBuilder.HasAnySettlement)
            {
                _ = _sceneBuilder.TrySelectActiveCity(settleCoord);
                _cameraRig.JumpToScale(MapScale.City);
                _sceneBuilder.RefreshCityVisuals(_citySelectedCoord);
                _hud.UpdateZoomProgress(_cameraRig.GlobalZoomProgress, _cameraRig.ActiveScale);
                customTarget = _sceneBuilder.GetCityFocusCenter();
            }
            else
            {
                if (captureSettle)
                {
                    HexCoord? escortCoord = FindAdjacentPassableTileForCapture(session, settleCoord);
                    if (escortCoord.HasValue &&
                        session.TryPlaceOrReplaceUnit(escortCoord.Value, UnitKind.Settler, out PlanetaryUnitState? escort, out _))
                    {
                        _selectedCoord = escort!.Position;
                        _selectedPlanetUnitId = escort.Id;
                        _isSettlerSelected = true;
                        Vector3 campPos = _sceneBuilder.GetPlanetTileSurfacePosition(settleCoord);
                        Vector3 familyPos = _sceneBuilder.GetPlanetTileSurfacePosition(escort.Position);
                        customTarget = (campPos + familyPos) * 0.5f;
                    }
                }

                _sceneBuilder.RefreshPlanetDynamicVisuals(_selectedCoord, _isSettlerSelected, _selectedPlanetUnitId);
            }
        }

        bool focusInnerTrio = Array.Exists(
            userArgs,
            static arg => string.Equals(arg, "--focus=inner-trio", StringComparison.OrdinalIgnoreCase));
        float? orthoOverride = null;
        foreach (string arg in userArgs)
        {
            if (arg.StartsWith("--ortho=", StringComparison.OrdinalIgnoreCase) &&
                float.TryParse(
                    arg["--ortho=".Length..].Trim(),
                    NumberStyles.Float,
                    CultureInfo.InvariantCulture,
                    out float parsed) &&
                float.IsFinite(parsed) &&
                parsed > 0.0f)
            {
                orthoOverride = parsed;
                break;
            }
        }

        if (focusInnerTrio || orthoOverride.HasValue || customTarget.HasValue)
        {
            Vector3 target = customTarget
                ?? (focusInnerTrio && _cameraRig.ActiveScale == MapScale.StarSystem
                    ? _sceneBuilder.GetStarSystemInnerTrioFocusCenter()
                    : _cameraRig.TargetPosition);
            _cameraRig.FocusAtImmediate(
                target,
                orthoOverride ?? _cameraRig.OrthoSize,
                allowCaptureCloseUp: isCaptureMode && orthoOverride.HasValue && _cameraRig.ActiveScale == MapScale.Planet);
        }

        if (_cameraRig.ActiveScale == MapScale.Planet &&
            Array.Exists(userArgs, static arg => string.Equals(arg, "--yield-overlay", StringComparison.OrdinalIgnoreCase)))
        {
            _isYieldOverlayEnabled = true;
            MarkYieldOverlayDirty();
        }
    }

    private static HexCoord? FindAdjacentPassableTileForCapture(PlanetTurnSession session, HexCoord center)
    {
        HexCoord? openWithDeposit = null;
        HexCoord? fallback = null;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!session.Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor))
            {
                continue;
            }

            TerrainKind terrain = session.GetTerrain(neighbor);
            if (!Civitas.Core.Catalogs.GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain) ||
                session.GetSettlementStage(neighbor) != SettlementStage.None ||
                session.Sites.TryGetSiteAt(neighbor, out _) ||
                session.IsRivalSettlementTile(neighbor))
            {
                continue;
            }

            if (terrain is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Desert or TerrainKind.Tundra)
            {
                if (session.GetResourceDeposit(neighbor) is null)
                {
                    return neighbor;
                }

                openWithDeposit ??= neighbor;
            }

            fallback ??= neighbor;
        }

        return openWithDeposit ?? fallback;
    }
}
