using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Space;

public sealed partial class MultiScaleCampaignSession
{
    /// <summary>
    /// Advances Planet, Star System, and Galaxy simulations together on a single synchronized turn cadence.
    /// </summary>
    public void EndTurn()
    {
        int previousTurn = TurnNumber;
        ResourceYield beforeEmpire = EmpireStockpile.ToYield();

        TurnNumber = checked(previousTurn + 1);
        HomePlanetSession.EndTurn(emitTurnAdvancedEvent: false);

        foreach (StarSystemTurnSession system in GalaxySession.VisitedStarSystems.Values)
        {
            SyncSpaceportStatus(system);
            foreach (ColonizedBody colony in system.ColonizedPlanets.Values)
            {
                colony.Session.AttachEventCollector(Events, colony.Descriptor.Name);
                colony.Session.SyncTurnNumber(previousTurn);
                colony.Session.EndTurn(emitTurnAdvancedEvent: false);
            }

            foreach (ColonizedBody surface in system.ExtraPlanetSurfaces)
            {
                surface.Session.AttachEventCollector(Events, surface.Descriptor.Name);
                surface.Session.SyncTurnNumber(previousTurn);
                surface.Session.EndTurn(emitTurnAdvancedEvent: false);
            }

            system.EndTurn();
        }

        GalaxySession.EndTurn();

        ResourceYield afterEmpire = EmpireStockpile.ToYield();
        var netDelta = new ResourceYield(
            food: Math.Max(0, afterEmpire.Food - beforeEmpire.Food),
            materials: Math.Max(0, afterEmpire.Materials - beforeEmpire.Materials),
            energy: Math.Max(0, afterEmpire.Energy - beforeEmpire.Energy),
            credits: Math.Max(0, afterEmpire.Credits - beforeEmpire.Credits),
            spaceMetals: Math.Max(0, afterEmpire.SpaceMetals - beforeEmpire.SpaceMetals),
            fusionFuel: Math.Max(0, afterEmpire.FusionFuel - beforeEmpire.FusionFuel),
            exotics: Math.Max(0, afterEmpire.Exotics - beforeEmpire.Exotics));
        Events.Record(new TurnAdvancedEvent(TurnNumber, previousTurn, netDelta));
    }
    /// <summary>
    /// Restores the synchronized turn counter across the campaign and active sessions.
    /// </summary>
    public void RestoreTurnNumber(int turnNumber)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(turnNumber, 1);

        TurnNumber = turnNumber;
        HomePlanetSession.SyncTurnNumber(turnNumber);
        ActivePlanetSession.SyncTurnNumber(turnNumber);
        GalaxySession.RestoreTurnNumber(turnNumber);
        ActiveStarSystemSession.RestoreTurnNumber(turnNumber);
        if (!ReferenceEquals(ActiveStarSystemSession, HomeStarSystemSession))
        {
            HomeStarSystemSession.RestoreTurnNumber(turnNumber);
        }
    }

    /// <summary>
    /// Restores the active star system and planetary theater to <paramref name="starSystemCoord"/> and
    /// <paramref name="planetCoord"/>, materializing and optionally marking the planet as colonized.
    /// </summary>
    public bool TryRestoreActiveLocation(
        HexCoord starSystemCoord,
        HexCoord planetCoord,
        bool markColonized = false)
    {
        if (!GalaxySession.Map.TryResolveStarSystemAnchor(starSystemCoord, out HexCoord canonicalSystem))
        {
            return false;
        }

        StarSystemTurnSession? targetSystem;
        bool alreadyVisited = true;
        if (canonicalSystem == GalaxySession.Map.HomeSystemCoord)
        {
            targetSystem = HomeStarSystemSession;
        }
        else if (!GalaxySession.TryPeekOrCreateStarSystem(canonicalSystem, out targetSystem, out _, out alreadyVisited) ||
                 targetSystem is null)
        {
            return false;
        }

        if (!targetSystem.Map.Dimensions.TryResolveAxialIndex(planetCoord, out _, out HexCoord canonicalPlanet))
        {
            return false;
        }

        bool isHomeEarth = canonicalSystem == GalaxySession.Map.HomeSystemCoord &&
                           canonicalPlanet == HomeStarSystemSession.Map.EarthCoord;
        bool stayingOnSystemOverview = canonicalSystem != GalaxySession.Map.HomeSystemCoord &&
                                       canonicalPlanet == HomeStarSystemSession.Map.EarthCoord &&
                                       !markColonized &&
                                       targetSystem.Map.GetObject(canonicalPlanet) is not (SpaceObjectKind.Planet or SpaceObjectKind.Earth or SpaceObjectKind.Moon);

        ColonizedBody? stagedSurface = null;
        bool surfaceAlreadyMaterialized = true;
        if (!isHomeEarth && !stayingOnSystemOverview)
        {
            if (markColonized && !targetSystem.CanMarkPlanetColonized(canonicalPlanet, allowUnexplored: true))
            {
                return false;
            }

            if (!targetSystem.TryCreateUncommittedPlanetSurface(
                    canonicalPlanet,
                    allowUnexplored: true,
                    out stagedSurface,
                    out surfaceAlreadyMaterialized) ||
                stagedSurface is null)
            {
                return false;
            }
        }

        if (canonicalSystem == GalaxySession.Map.HomeSystemCoord)
        {
            ActiveStarSystemCoord = canonicalSystem;
            ActiveStarSystemSession = HomeStarSystemSession;
        }
        else
        {
            if (!alreadyVisited)
            {
                GalaxySession.CommitStarSystemSession(canonicalSystem, targetSystem);
            }

            if (GalaxySession.Fog.GetVisibility(canonicalSystem) == VisibilityState.Unexplored)
            {
                GalaxySession.Fog.RevealRadius(canonicalSystem, 0);
            }

            if (!TrySelectStarSystem(canonicalSystem))
            {
                return false;
            }
        }

        if (isHomeEarth)
        {
            SwitchToHomePlanet();
            return true;
        }

        if (stayingOnSystemOverview)
        {
            return true;
        }

        if (!surfaceAlreadyMaterialized && stagedSurface is not null)
        {
            ActiveStarSystemSession.CommitPreparedPlanetSurface(canonicalPlanet, stagedSurface);
        }

        if (ActiveStarSystemSession.Fog.GetVisibility(canonicalPlanet) == VisibilityState.Unexplored)
        {
            ActiveStarSystemSession.Fog.RevealRadius(canonicalPlanet, 0);
        }

        if (!TrySelectPlanet(canonicalPlanet))
        {
            return false;
        }

        if (markColonized && stagedSurface is not null)
        {
            ActiveStarSystemSession.MarkPreparedPlanetColonized(stagedSurface);
        }

        return true;
    }

    /// <summary>
    /// Returns whether the campaign can currently launch a <paramref name="kind"/> spacecraft
    /// based on home spaceport availability, catalog technology unlocks, and empire stockpile affordability.
    /// </summary>
    public bool CanLaunchSpaceUnit(SpaceUnitKind kind)
    {
        SyncSpaceportStatus(HomeStarSystemSession);
        if (!HomePlanetSession.HasSpaceport && !HomeStarSystemSession.HasSpaceport)
        {
            return false;
        }

        if (!GameContentCatalog.IsSpaceUnitUnlocked(ContentCatalog, kind, HomePlanetSession.Progression))
        {
            return false;
        }

        ResourceYield cost = GameContentCatalog.TryResolveSpaceUnit(ContentCatalog, kind, out UnitDefinition? unitDef)
            ? unitDef.RecruitmentCost
            : kind switch
            {
                SpaceUnitKind.SpaceProbe => SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost,
                SpaceUnitKind.ColonyShip => SpaceUnitCostsAndSpecs.ColonyShipLaunchCost,
                SpaceUnitKind.Freighter => SpaceUnitCostsAndSpecs.FreighterLaunchCost,
                SpaceUnitKind.SensorBuoy => SpaceUnitCostsAndSpecs.SensorBuoyLaunchCost,
                SpaceUnitKind.MiningVessel => SpaceUnitCostsAndSpecs.MiningVesselLaunchCost,
                _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unsupported space unit kind."),
            };
        return SpaceUnitCostsAndSpecs.CanAfford(EmpireStockpile, cost);
    }

    /// <summary>
    /// Synchronizes star-system spaceport availability across the home system and all visited systems
    /// from their underlying planetary and city states.
    /// </summary>
    public void RefreshSpaceportStatus()
    {
        SyncSpaceportStatus(HomeStarSystemSession);
        foreach (StarSystemTurnSession system in GalaxySession.VisitedStarSystems.Values)
        {
            if (!ReferenceEquals(system, HomeStarSystemSession))
            {
                SyncSpaceportStatus(system);
            }
        }
    }

    private void SyncSpaceportStatus(StarSystemTurnSession system)
    {
        bool anyPlanetHasSpaceport = system == HomeStarSystemSession && HomePlanetSession.HasSpaceport;

        if (!anyPlanetHasSpaceport)
        {
            foreach (ColonizedBody colony in system.ColonizedPlanets.Values)
            {
                if (colony.Session.HasSpaceport)
                {
                    anyPlanetHasSpaceport = true;
                    break;
                }
            }
        }

        if (!anyPlanetHasSpaceport)
        {
            foreach (ColonizedBody surface in system.ExtraPlanetSurfaces)
            {
                if (surface.Session.HasSpaceport)
                {
                    anyPlanetHasSpaceport = true;
                    break;
                }
            }
        }

        system.SetPlanetDerivedSpaceport(anyPlanetHasSpaceport);
    }
}
