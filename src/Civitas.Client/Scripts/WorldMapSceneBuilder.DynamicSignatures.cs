using Civitas.Application.Presentation;
using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private const ulong FnvOffsetBasis = 14695981039346656037UL;
    private const ulong FnvPrime = 1099511628211UL;

    private long? _planetDynamicVisualsSignature;
    private long? _starSystemDynamicVisualsSignature;
    private long? _galaxyDynamicVisualsSignature;

    private static bool IsCoastalLighthouseEraUnlocked(PlanetTurnSession session) =>
        session.HasSpaceEraUnlocked();

    private static ulong ComputePlanetStaticSignature(PlanetTurnSession session, PlanetMap map, VisualSkin3DId skinId)
    {
        HexMapDimensions dims = map.Dimensions;
        BorderGrid borders = session.BorderGrid;
        ulong hash = FnvOffsetBasis;
        hash = MixSignature(hash, (ulong)skinId);
        hash = MixSignature(hash, (ulong)dims.Width);
        hash = MixSignature(hash, (ulong)dims.Height);
        hash = MixSignature(hash, IsCoastalLighthouseEraUnlocked(session) ? 1UL : 0UL);
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                hash = MixSignature(hash, (ulong)session.GetTerrain(col, row));
                hash = MixSignature(hash, (ulong)map.GetTerrainVariant(col, row).Index);
                TileBorderState border = borders.GetTile(col, row);
                if (border.IsBorderTile)
                {
                    hash = MixSignature(hash, 1UL + (ulong)border.Kind + (border.IsCrossing ? 0x100UL : 0UL));
                    hash = MixSignature(hash, (ulong)borders.GetConnectionMask(HexCoord.FromOffset(col, row)).Bits);
                }
                else
                {
                    hash = MixSignature(hash, 0UL);
                    hash = MixSignature(hash, 0UL);
                }
            }
        }

        return hash;
    }

    private static ulong MixSignature(ulong hash, ulong value) => unchecked((hash ^ value) * FnvPrime);

    private void InvalidateAllDynamicVisualSignatures()
    {
        _planetDynamicVisualsSignature = null;
        _starSystemDynamicVisualsSignature = null;
        _galaxyDynamicVisualsSignature = null;
    }

    private (ulong MistSignature, long DynamicSignature) ComputePlanetDynamicAndMistSignatures(
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedUnitId)
    {
        HexMapDimensions dims = PlanetDimensions;
        ulong mistHash = FnvOffsetBasis;
        mistHash = MixSignature(mistHash, _isFogEnabled ? 1UL : 0UL);
        mistHash = MixSignature(mistHash, (ulong)(_planetTerrainField?.GetHashCode() ?? 0));

        long dynHash = PlanetTransitionCachePolicy.BeginSignature();
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)_visualSkin.Id);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, _isSymbolic2DMode ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, _isFogEnabled ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, _planetTerrainField?.GetHashCode() ?? 0);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, dims.Width);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, dims.Height);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.TurnNumber);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.HasFireTechUnlocked ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.Progression.IsUnlocked(DefaultProgressionCatalog.BronzeWorkingNodeId) ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.HasSpaceEraUnlocked() ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.HasPlayerCounterIntelligence ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.Settler.IsAlive ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixCoord(dynHash, Session.Settler.Position);
        dynHash = PlanetTransitionCachePolicy.MixNullableCoord(dynHash, selectedCoord);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, isSettlerSelected ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, selectedUnitId.HasValue ? 1L : 0L);
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, selectedUnitId ?? 0);
        dynHash = PlanetTransitionCachePolicy.MixNullableCoord(dynHash, CrossingCoord);

        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                VisibilityState vis = GetVisualVisibility(Session.Fog, col, row);
                if (_isFogEnabled)
                {
                    mistHash = MixSignature(mistHash, (ulong)vis);
                }

                dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)vis);
                dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)Session.GetTerrain(col, row));
                dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)Session.GetTileImprovement(col, row));

                TileResourceDeposit? deposit = Session.GetResourceDeposit(col, row);
                if (deposit is { } dep)
                {
                    dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, 1L + (long)dep.Flavor);
                }
                else
                {
                    dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, 0L);
                }

                TileBorderState border = PlanetBorderGrid.GetTile(col, row);
                if (border.IsBorderTile)
                {
                    long regimePart = border.CrossingRegime is { } regime ? ((long)regime + 1L) << 12 : 0L;
                    dynHash = PlanetTransitionCachePolicy.MixSignature(
                        dynHash,
                        1L + (long)border.Kind + (border.IsCrossing ? 0x100L : 0L) + regimePart);
                    dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, PlanetBorderGrid.GetConnectionMask(HexCoord.FromOffset(col, row)).Bits);
                }
                else
                {
                    dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, 0L);
                }
            }
        }

        IReadOnlyList<PlanetaryUnitState> units = Session.Units;
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, units.Count);
        for (int i = 0; i < units.Count; i++)
        {
            PlanetaryUnitState u = units[i];
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, u.Id);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, u.IsAlive ? 1L : 0L);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)u.Kind);
            dynHash = PlanetTransitionCachePolicy.MixCoord(dynHash, u.Position);
            dynHash = PlanetTransitionCachePolicy.MixString(dynHash, u.OwnerCivId);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, u.IsFortified ? 1L : 0L);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, u.IsStealthed ? 1L : 0L);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, u.MovementPoints);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, u.HasRoadStrideBonus ? 1L : 0L);
            dynHash = PlanetTransitionCachePolicy.MixString(dynHash, u.CatalogUnitId);
        }

        long settlementAcc = 0L;
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.Settlements.Count);
        foreach ((int tileIndex, SettlementStage stage) in Session.Settlements)
        {
            long itemHash = PlanetTransitionCachePolicy.MixSignature(
                PlanetTransitionCachePolicy.MixSignature(PlanetTransitionCachePolicy.BeginSignature(), tileIndex),
                (long)stage);
            settlementAcc = PlanetTransitionCachePolicy.CombineUnordered(settlementAcc, itemHash);
        }

        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, settlementAcc);

        IReadOnlyList<SpecializedSiteState> sites = Session.Sites.AllSites;
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, sites.Count);
        for (int i = 0; i < sites.Count; i++)
        {
            SpecializedSiteState site = sites[i];
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, site.Id);
            dynHash = PlanetTransitionCachePolicy.MixCoord(dynHash, site.Position);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)site.Kind);
            dynHash = PlanetTransitionCachePolicy.MixString(dynHash, site.OwnerCivId);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, site.IsConcealed ? 1L : 0L);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, site.IsRevealedToRivals ? 1L : 0L);
        }

        long roadAcc = 0L;
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, Session.RoadTiles.Count);
        foreach (HexCoord roadCoord in Session.RoadTiles)
        {
            long roadHash = PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), roadCoord);
            roadAcc = PlanetTransitionCachePolicy.CombineUnordered(roadAcc, roadHash);
        }

        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, roadAcc);

        IReadOnlyList<RivalNationState> rivals = Session.RivalNations;
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, rivals.Count);
        for (int i = 0; i < rivals.Count; i++)
        {
            RivalNationState rival = rivals[i];
            dynHash = PlanetTransitionCachePolicy.MixString(dynHash, rival.CivilizationId);
            dynHash = PlanetTransitionCachePolicy.MixString(dynHash, rival.PrimaryColorHex);
            dynHash = PlanetTransitionCachePolicy.MixNullableCoord(dynHash, rival.SettlerPosition);
            dynHash = MixCoordList(dynHash, rival.CampPositions);
            dynHash = MixCoordList(dynHash, rival.CityPositions);
            dynHash = MixCoordList(dynHash, rival.OwnedBorderCoords);
        }

        Dictionary<HexCoord, ShowcaseFigureKind> showcaseMap = EnsureShowcaseFiguresForSession(Session);
        long showcaseAcc = 0L;
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, showcaseMap.Count);
        foreach ((HexCoord coord, ShowcaseFigureKind kind) in showcaseMap)
        {
            long sHash = PlanetTransitionCachePolicy.MixSignature(
                PlanetTransitionCachePolicy.MixCoord(PlanetTransitionCachePolicy.BeginSignature(), coord),
                (long)kind);
            showcaseAcc = PlanetTransitionCachePolicy.CombineUnordered(showcaseAcc, sHash);
        }

        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, showcaseAcc);

        IReadOnlyList<WeatherCell> weatherCells = Session.Weather.GetActiveCells();
        dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, weatherCells.Count);
        for (int i = 0; i < weatherCells.Count; i++)
        {
            WeatherCell cell = weatherCells[i];
            dynHash = PlanetTransitionCachePolicy.MixCoord(dynHash, cell.Coord);
            dynHash = PlanetTransitionCachePolicy.MixSignature(dynHash, (long)cell.Kind);
        }

        return (mistHash, dynHash);
    }

    private long ComputeStarSystemDynamicSignature(HexCoord? selectedCoord, int? selectedUnitId)
    {
        long hash = PlanetTransitionCachePolicy.BeginSignature();
        hash = PlanetTransitionCachePolicy.MixSignature(hash, unchecked((long)ActiveSeed.Value));
        hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)_visualSkin.Id);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _visualSkin.UseDetailedCelestialBodies ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _isFogEnabled ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _isSymbolic2DMode ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _isOrbitsVisible ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixCoord(hash, Campaign.ActiveStarSystemCoord);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, StarSystemMap.GetHashCode());
        hash = PlanetTransitionCachePolicy.MixSignature(hash, StarSystemDimensions.Width);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, StarSystemDimensions.Height);
        hash = PlanetTransitionCachePolicy.MixNullableCoord(hash, selectedCoord);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, selectedUnitId.HasValue ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, selectedUnitId ?? 0);

        StarSystemMap sysMap = StarSystemMap;
        for (int row = 0; row < StarSystemDimensions.Height; row++)
        {
            for (int col = 0; col < StarSystemDimensions.Width; col++)
            {
                VisibilityState vis = GetVisualVisibility(sysMap.Fog, col, row);
                hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)vis);
                if (vis != VisibilityState.Unexplored)
                {
                    hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)sysMap.GetObject(col, row));
                }
            }
        }

        hash = MixSpaceUnits(hash, StarSystemSession.Units);
        return hash;
    }

    private long ComputeGalaxyDynamicSignature(HexCoord? selectedCoord, int? selectedUnitId)
    {
        long hash = PlanetTransitionCachePolicy.BeginSignature();
        hash = PlanetTransitionCachePolicy.MixSignature(hash, unchecked((long)ActiveSeed.Value));
        hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)_visualSkin.Id);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _visualSkin.UseDetailedCelestialBodies ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _isFogEnabled ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, _isSymbolic2DMode ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, GalaxyMap.GetHashCode());
        hash = PlanetTransitionCachePolicy.MixSignature(hash, GalaxyDimensions.Width);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, GalaxyDimensions.Height);
        hash = PlanetTransitionCachePolicy.MixNullableCoord(hash, selectedCoord);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, selectedUnitId.HasValue ? 1L : 0L);
        hash = PlanetTransitionCachePolicy.MixSignature(hash, selectedUnitId ?? 0);

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                VisibilityState vis = GetVisualVisibility(GalaxyMap.Fog, col, row);
                hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)vis);
                if (vis != VisibilityState.Unexplored)
                {
                    hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)GalaxyMap.GetObject(col, row));
                }
            }
        }

        hash = MixSpaceUnits(hash, GalaxySession.Units);
        return hash;
    }

    private static long MixSpaceUnits(long hash, IReadOnlyList<SpaceUnitState> units)
    {
        hash = PlanetTransitionCachePolicy.MixSignature(hash, units.Count);
        for (int i = 0; i < units.Count; i++)
        {
            SpaceUnitState u = units[i];
            hash = PlanetTransitionCachePolicy.MixSignature(hash, u.Id);
            hash = PlanetTransitionCachePolicy.MixSignature(hash, (long)u.Kind);
            hash = PlanetTransitionCachePolicy.MixCoord(hash, u.Position);
            hash = PlanetTransitionCachePolicy.MixSignature(hash, u.IsDeployed ? 1L : 0L);
            hash = PlanetTransitionCachePolicy.MixSignature(hash, u.MovementPoints);
        }

        return hash;
    }

    private static long MixCoordList(long hash, IReadOnlyList<HexCoord> coords)
    {
        hash = PlanetTransitionCachePolicy.MixSignature(hash, coords.Count);
        for (int i = 0; i < coords.Count; i++)
        {
            hash = PlanetTransitionCachePolicy.MixCoord(hash, coords[i]);
        }

        return hash;
    }
}
