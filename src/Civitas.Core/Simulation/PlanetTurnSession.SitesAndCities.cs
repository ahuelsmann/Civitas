using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Improvements;
using Civitas.Core.Progression;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    /// <summary>
    /// Gets whether Space-Era technology, a Power Plant, or a Spaceport is unlocked on this planet,
    /// enabling modern night illumination and Storm Cloud energy harvesting.
    /// </summary>
    public bool HasSpaceEraUnlocked()
    {
        if (HasSpaceport)
        {
            return true;
        }

        foreach (string nodeId in Progression.UnlockedNodeIds)
        {
            if (Progression.Graph.GetNode(nodeId).Era == ProgressionEra.Space)
            {
                return true;
            }
        }

        foreach (CityMap cityMap in _cityMaps.Values)
        {
            if (cityMap.HasLandmark(CityLandmarkKind.PowerPlant))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Gets whether the planet's spaceport state was activated manually (distinct from city-built Spaceport landmarks).
    /// </summary>
    public bool HasManualSpaceport => _hasManualSpaceport;

    /// <summary>
    /// Gets or sets whether this planet has an operational spaceport unlocking spaceport-gated deposits.
    /// Automatically returns <see langword="true"/> when any city has constructed a <see cref="CityLandmarkKind.Spaceport"/>.
    /// </summary>
    public bool HasSpaceport
    {
        get
        {
            if (_hasManualSpaceport)
            {
                return true;
            }

            foreach (CityMap cityMap in _cityMaps.Values)
            {
                if (cityMap.HasSpaceport)
                {
                    return true;
                }
            }

            return false;
        }
        set => _hasManualSpaceport = value;
    }

    /// <summary>
    /// Gets the read-only map of row-major settlement tile indices to lazily instantiated <see cref="CityMap"/> interiors.
    /// </summary>
    public IReadOnlyDictionary<int, CityMap> CityMaps => _readOnlyCityMaps;

    /// <summary>
    /// Lazily retrieves or creates the deterministic <see cref="CityMap"/> for the founded settlement at <paramref name="settlementCoord"/>.
    /// </summary>
    public CityMap GetOrCreateCityMap(HexCoord settlementCoord)
    {
        int tileIndex = Dimensions.ResolveAxialIndex(settlementCoord, out HexCoord canonicalCoord);
        bool hasClassicSettlement = _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None;
        bool hasSpecializedCity = Sites.TryGetSiteAt(canonicalCoord, out SpecializedSiteState? site) &&
                                  site.Kind is SpecializedSiteKind.Outpost
                                      or SpecializedSiteKind.SmallCity
                                      or SpecializedSiteKind.LargeCity;
        if (!hasClassicSettlement && !hasSpecializedCity)
        {
            throw new ArgumentException(
                $"No settlement exists at coordinate {canonicalCoord}.",
                nameof(settlementCoord));
        }

        if (_cityMaps.TryGetValue(tileIndex, out CityMap? existing))
        {
            return existing;
        }

        var cityMap = new CityMap(WorldSeed, canonicalCoord);
        _cityMaps[tileIndex] = cityMap;
        return cityMap;
    }

    /// <summary>
    /// Enqueues a city landmark construction project at <paramref name="cityTileCoord"/> inside the settlement
    /// at <paramref name="settlementCoord"/>, recording a <see cref="CityBuildingQueuedEvent"/> upon success.
    /// </summary>
    public bool TryEnqueueCityBuilding(
        HexCoord settlementCoord,
        HexCoord cityTileCoord,
        CityLandmarkKind landmark)
    {
        if (!IsCityBuildingUnlocked(landmark))
        {
            return false;
        }

        CityMap cityMap = GetOrCreateCityMap(settlementCoord);
        if (!cityMap.TryEnqueueBuilding(cityTileCoord, landmark, Stockpile, ContentCatalog))
        {
            return false;
        }

        int buildTurns = CityMap.GetLandmarkBuildTurns(landmark, ContentCatalog);
        _events.Record(new CityBuildingQueuedEvent(
            TurnNumber,
            cityMap.PlanetCoord,
            cityTileCoord,
            landmark,
            buildTurns,
            PlanetName: PlanetName));
        return true;
    }

    /// <summary>
    /// Returns whether <paramref name="landmark"/> satisfies any configured technology unlock requirement
    /// in <see cref="ContentCatalog"/>.
    /// </summary>
    public bool IsCityBuildingUnlocked(CityLandmarkKind landmark) =>
        !ContentCatalog.TryGetCityBuildingByLandmark(landmark, out Catalogs.CityBuildingDefinition? def) ||
        string.IsNullOrWhiteSpace(def.UnlockTechId) ||
        Progression.IsUnlocked(def.UnlockTechId);

    /// <summary>
    /// Cancels the queued city building at <paramref name="queueIndex"/> inside the settlement at
    /// <paramref name="settlementCoord"/> and refunds its paid cost into <see cref="Stockpile"/>.
    /// </summary>
    public bool TryCancelQueuedCityBuilding(HexCoord settlementCoord, int queueIndex)
    {
        CityMap cityMap = GetOrCreateCityMap(settlementCoord);
        return cityMap.TryCancelQueuedBuilding(queueIndex, Stockpile);
    }

    /// <summary>
    /// Cancels the queued city building at <paramref name="queueIndex"/> only if it still matches
    /// <paramref name="expectedLandmark"/> at <paramref name="expectedTargetCoord"/>, preventing stale index races.
    /// </summary>
    public bool TryCancelQueuedCityBuilding(
        HexCoord settlementCoord,
        int queueIndex,
        CityLandmarkKind expectedLandmark,
        HexCoord expectedTargetCoord)
    {
        CityMap cityMap = GetOrCreateCityMap(settlementCoord);
        if (queueIndex < 0 || queueIndex >= cityMap.BuildQueue.Count)
        {
            return false;
        }

        CityBuildQueueItem current = cityMap.BuildQueue[queueIndex];
        if (current.Landmark != expectedLandmark || current.TargetCoord != expectedTargetCoord)
        {
            return false;
        }

        return cityMap.TryCancelQueuedBuilding(queueIndex, Stockpile);
    }

    /// <summary>
    /// Reorders a queued city building inside the settlement at <paramref name="settlementCoord"/>.
    /// </summary>
    public bool TryMoveQueuedCityBuilding(HexCoord settlementCoord, int fromIndex, int toIndex)
    {
        CityMap cityMap = GetOrCreateCityMap(settlementCoord);
        return cityMap.TryMoveQueuedBuilding(fromIndex, toIndex);
    }

    /// <summary>
    /// Reorders a queued city building only if <paramref name="fromIndex"/> still holds
    /// <paramref name="expectedLandmark"/> targeting <paramref name="expectedTargetCoord"/>.
    /// </summary>
    public bool TryMoveQueuedCityBuilding(
        HexCoord settlementCoord,
        int fromIndex,
        int toIndex,
        CityLandmarkKind expectedLandmark,
        HexCoord expectedTargetCoord)
    {
        CityMap cityMap = GetOrCreateCityMap(settlementCoord);
        if (fromIndex < 0 || fromIndex >= cityMap.BuildQueue.Count)
        {
            return false;
        }

        CityBuildQueueItem current = cityMap.BuildQueue[fromIndex];
        if (current.Landmark != expectedLandmark || current.TargetCoord != expectedTargetCoord)
        {
            return false;
        }

        return cityMap.TryMoveQueuedBuilding(fromIndex, toIndex);
    }

    internal int ResolveCityGarrisonDefenseBonus(HexCoord coord, string ownerCivId)
    {
        if (!string.Equals(ownerCivId, PlayerCivilizationId, StringComparison.Ordinal))
        {
            return 0;
        }

        return TryGetCityMap(coord, out CityMap? cityMap)
            ? cityMap.CalculateDefenseBonus(ContentCatalog)
            : 0;
    }

    /// <summary>
    /// Attempts to retrieve an already-created <see cref="CityMap"/> for <paramref name="settlementCoord"/>.
    /// </summary>
    public bool TryGetCityMap(HexCoord settlementCoord, [NotNullWhen(true)] out CityMap? cityMap)
    {
        if (!Dimensions.TryResolveAxialIndex(settlementCoord, out int tileIndex, out _))
        {
            cityMap = null;
            return false;
        }

        return _cityMaps.TryGetValue(tileIndex, out cityMap);
    }

    /// <summary>
    /// Returns whether <paramref name="coord"/> can be terraformed (and optionally paid from <see cref="Stockpile"/>).
    /// </summary>
    public bool CanTerraformTile(HexCoord coord, bool checkCost = true)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            IsRivalBorderTile(canonicalCoord) ||
            !TerrainTransformationCatalog.TryGetRule(_terrain[tileIndex], out TerrainTransformationRule? rule) ||
            !GameContentCatalog.IsTerrainPassable(ContentCatalog, rule.TargetTerrain))
        {
            return false;
        }

        TileImprovementKind existingImprovement = _tileImprovements[tileIndex];
        if (existingImprovement != TileImprovementKind.None &&
            !TileImprovementCatalog.CanBuild(existingImprovement, rule.TargetTerrain, _resourceDeposits[tileIndex], ContentCatalog))
        {
            return false;
        }

        return !checkCost || HasSufficientResources(rule.BuildCost);
    }

    /// <summary>
    /// Deterministically terraforms the tile at <paramref name="coord"/> according to
    /// <see cref="TerrainTransformationCatalog"/>, spending the rule's build cost from <see cref="Stockpile"/>.
    /// </summary>
    public bool TryTerraformTile(HexCoord coord)
    {
        if (!CanTerraformTile(coord, checkCost: false))
        {
            return false;
        }

        int tileIndex = Dimensions.ResolveAxialIndex(coord, out _);
        TerrainTransformationRule rule = TerrainTransformationCatalog.GetRule(_terrain[tileIndex]);
        if (!Stockpile.TrySpend(rule.BuildCost))
        {
            return false;
        }

        _terrain[tileIndex] = rule.TargetTerrain;
        Sites.UpdateTerrainTile(tileIndex, rule.TargetTerrain);
        return true;
    }

    /// <summary>
    /// Resolves the highest-priority valid <see cref="TileImprovementKind"/> constructible at
    /// <paramref name="coord"/>, or <see cref="TileImprovementKind.None"/> if occupied, already improved, or ineligible.
    /// </summary>
    public TileImprovementKind ResolveAvailableTileImprovement(HexCoord coord)
    {
        if (!BodyKind.SupportsTerrestrialSettler() ||
            !Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _tileImprovements[tileIndex] != TileImprovementKind.None ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None ||
            Sites.TryGetSiteAt(canonicalCoord, out _) ||
            IsRivalBorderTile(canonicalCoord))
        {
            return TileImprovementKind.None;
        }

        return TileImprovementCatalog.ResolveBestImprovement(_terrain[tileIndex], _resourceDeposits[tileIndex], ContentCatalog);
    }

    /// <summary>
    /// Returns whether <paramref name="kind"/> can be constructed at <paramref name="coord"/>
    /// (and optionally paid from <see cref="Stockpile"/>).
    /// </summary>
    public bool CanBuildTileImprovement(HexCoord coord, TileImprovementKind kind, bool checkCost = true)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "TileImprovementKind must be a defined enum value.");
        }

        if (kind == TileImprovementKind.None ||
            !BodyKind.SupportsTerrestrialSettler() ||
            !Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _tileImprovements[tileIndex] != TileImprovementKind.None ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None ||
            Sites.TryGetSiteAt(canonicalCoord, out _) ||
            IsRivalBorderTile(canonicalCoord))
        {
            return false;
        }

        if (!TileImprovementCatalog.CanBuild(kind, _terrain[tileIndex], _resourceDeposits[tileIndex], ContentCatalog))
        {
            return false;
        }

        return !checkCost || HasSufficientResources(TileImprovementCatalog.GetBuildCost(kind));
    }

    /// <summary>
    /// Constructs <paramref name="kind"/> at <paramref name="coord"/>, spending its build cost from <see cref="Stockpile"/>.
    /// </summary>
    public bool TryBuildTileImprovement(HexCoord coord, TileImprovementKind kind)
    {
        if (!CanBuildTileImprovement(coord, kind, checkCost: false))
        {
            return false;
        }

        int tileIndex = Dimensions.ResolveAxialIndex(coord, out HexCoord canonicalCoord);
        if (!Stockpile.TrySpend(TileImprovementCatalog.GetBuildCost(kind)))
        {
            return false;
        }

        _tileImprovements[tileIndex] = kind;
        _events.Record(new ImprovementBuiltEvent(
            TurnNumber,
            canonicalCoord,
            kind,
            PlayerCivilizationId,
            PlanetName: PlanetName));
        return true;
    }

    /// <summary>
    /// Gets the <see cref="SettlementStage"/> at <paramref name="coord"/>, or <see cref="SettlementStage.None"/> if unsettled.
    /// </summary>
    public SettlementStage GetSettlementStage(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            return SettlementStage.None;
        }

        return _settlements.GetValueOrDefault(index, SettlementStage.None);
    }

    /// <summary>
    /// Counts how many settlements currently exist at the requested <paramref name="stage"/>.
    /// </summary>
    public int CountSettlements(SettlementStage stage)
    {
        if (!Enum.IsDefined(stage))
        {
            throw new ArgumentOutOfRangeException(nameof(stage), stage, "SettlementStage must be a defined enum value.");
        }

        if (stage == SettlementStage.None)
        {
            return Dimensions.TotalTiles - _settlements.Count;
        }

        int count = 0;
        foreach (SettlementStage value in _settlements.Values)
        {
            if (value == stage)
            {
                count++;
            }
        }

        return count;
    }

    /// <summary>
    /// Consumes the living Settler on its current passable unsettled tile to establish a
    /// <see cref="SettlementStage.PioneerCamp"/> and reveal Fog radius 2.
    /// </summary>
    public bool TrySettle()
    {
        if (!BodyKind.SupportsTerrestrialSettler() || !Settler.IsAlive)
        {
            return false;
        }

        int index = Dimensions.ResolveAxialIndex(Settler.Position, out HexCoord canonicalPos);
        if (!GameContentCatalog.IsTerrainPassable(ContentCatalog, _terrain[index]) ||
            _settlements.GetValueOrDefault(index, SettlementStage.None) != SettlementStage.None ||
            Sites.TryGetSiteAt(canonicalPos, out _) ||
            _roadTiles.Contains(canonicalPos) ||
            IsRivalSettlementTile(canonicalPos))
        {
            return false;
        }

        _settlements[index] = SettlementStage.PioneerCamp;
        _tileImprovements[index] = TileImprovementKind.None;
        Settler = new SettlerUnit(canonicalPos, 0, Settler.MaxMovementPoints, IsAlive: false);
        if (TryGetPrimarySettlerUnit(out PlanetaryUnitState? primarySettler))
        {
            primarySettler.ConsumeForSettlement();
            _ = _units.Remove(primarySettler);
            _primarySettlerUnitId = null;
        }

        RefreshActiveVision();
        _events.Record(new SettlementFoundedEvent(
            TurnNumber,
            canonicalPos,
            SettlementStage.PioneerCamp,
            PlayerCivilizationId,
            PlanetName: PlanetName));
        return true;
    }

    /// <summary>
    /// Returns whether <paramref name="kind"/> is unlocked by current technology progression in <see cref="ContentCatalog"/>.
    /// </summary>
    public bool IsSiteUnlocked(SpecializedSiteKind kind) =>
        !ContentCatalog.TryGetSiteByKind(kind, out SiteDefinition? siteDef) ||
        GameContentCatalog.IsSiteUnlocked(ContentCatalog, siteDef, Progression);

    /// <summary>
    /// Returns whether the player can establish a specialized site of <paramref name="kind"/> at
    /// <paramref name="coord"/> (not occupied by any classic settlement or specialized site).
    /// </summary>
    public bool CanEstablishSpecializedSite(HexCoord coord, SpecializedSiteKind kind, bool checkCost = true)
    {
        if (!BodyKind.SupportsTerrestrialSettler() ||
            !Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None ||
            _roadTiles.Contains(canonicalCoord) ||
            IsRivalSettlementTile(canonicalCoord) ||
            !IsSiteUnlocked(kind))
        {
            return false;
        }

        return Sites.CanEstablishSite(canonicalCoord, kind, checkCost ? Stockpile : null);
    }

    /// <summary>
    /// Attempts to establish a player-owned specialized site of <paramref name="kind"/> at
    /// <paramref name="coord"/>, spending its build cost from <see cref="Stockpile"/> and updating Fog vision.
    /// </summary>
    public bool TryEstablishSpecializedSite(HexCoord coord, SpecializedSiteKind kind, string? name = null)
    {
        if (!BodyKind.SupportsTerrestrialSettler() ||
            !Dimensions.TryResolveAxialIndex(coord, out int tileIndex, out HexCoord canonicalCoord) ||
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None ||
            _roadTiles.Contains(canonicalCoord) ||
            IsRivalSettlementTile(canonicalCoord) ||
            (ContentCatalog.TryGetSiteByKind(kind, out SiteDefinition? siteDef) &&
             !GameContentCatalog.IsSiteUnlocked(ContentCatalog, siteDef, Progression)))
        {
            return false;
        }

        if (!Sites.TryEstablishSite(PlayerCivilizationId, canonicalCoord, kind, TurnNumber, Stockpile, name, out _))
        {
            return false;
        }

        _tileImprovements[tileIndex] = TileImprovementKind.None;
        RefreshActiveVision();
        if (kind is SpecializedSiteKind.Outpost or SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity)
        {
            SettlementStage stage = kind == SpecializedSiteKind.Outpost
                ? SettlementStage.PioneerCamp
                : SettlementStage.City;
            _events.Record(new SettlementFoundedEvent(
                TurnNumber,
                canonicalCoord,
                stage,
                PlayerCivilizationId,
                SiteKind: kind,
                SiteName: name,
                PlanetName: PlanetName));
        }

        return true;
    }

    /// <summary>
    /// Returns whether the player owns an upgradeable specialized site at <paramref name="coord"/>
    /// whose upgrade target is unlocked and affordable.
    /// </summary>
    public bool CanUpgradeSpecializedSite(HexCoord coord, bool checkCost = true)
    {
        if (!Sites.TryGetSiteAt(coord, out SpecializedSiteState? site) ||
            !string.Equals(site.OwnerCivId, PlayerCivilizationId, StringComparison.Ordinal))
        {
            return false;
        }

        if (Sites.GetSiteSpec(site.Kind).UpgradeTarget is not { } targetKind ||
            !Sites.TryGetUpgradeCost(site.Kind, out ResourceYield upgradeCost))
        {
            return false;
        }

        if (ContentCatalog.TryGetSiteByKind(targetKind, out SiteDefinition? targetSiteDef) &&
            !GameContentCatalog.IsSiteUnlocked(ContentCatalog, targetSiteDef, Progression))
        {
            return false;
        }

        if (!checkCost)
        {
            return true;
        }

        foreach (ResourceKind resourceKind in ResourceKindExtensions.All)
        {
            if (Stockpile.Get(resourceKind) < upgradeCost.Get(resourceKind))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Attempts to upgrade an existing player-owned specialized site at <paramref name="coord"/>
    /// (for example <c>Outpost -&gt; SmallCity -&gt; LargeCity</c>) and expands its Fog vision.
    /// </summary>
    public bool TryUpgradeSpecializedSite(HexCoord coord)
    {
        if (!CanUpgradeSpecializedSite(coord, checkCost: true) ||
            !Sites.TryUpgradeSite(coord, Stockpile, out _))
        {
            return false;
        }

        RefreshActiveVision();
        return true;
    }

    /// <summary>
    /// Upgrades an existing settlement one progression step (<see cref="SettlementStage.PioneerCamp"/>
    /// -&gt; <see cref="SettlementStage.Outpost"/> -&gt; <see cref="SettlementStage.City"/>).
    /// </summary>
    public bool TryUpgradeSettlementStage(HexCoord tile)
    {
        if (!Dimensions.TryResolveAxialIndex(tile, out int index, out _))
        {
            return false;
        }

        SettlementStage current = _settlements.GetValueOrDefault(index, SettlementStage.None);
        if (current == SettlementStage.PioneerCamp)
        {
            _settlements[index] = SettlementStage.Outpost;
            RefreshActiveVision();
            return true;
        }

        if (current == SettlementStage.Outpost)
        {
            _settlements[index] = SettlementStage.City;
            RefreshActiveVision();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Upgrades an existing <see cref="SettlementStage.PioneerCamp"/> or <see cref="SettlementStage.Outpost"/>
    /// at <paramref name="tile"/> to a <see cref="SettlementStage.City"/> and expands its Fog vision radius to 3.
    /// </summary>
    public bool TryUpgradeCampToCity(HexCoord tile)
    {
        if (!Dimensions.TryResolveAxialIndex(tile, out int index, out _))
        {
            return false;
        }

        SettlementStage current = _settlements.GetValueOrDefault(index, SettlementStage.None);
        if (current is not (SettlementStage.PioneerCamp or SettlementStage.Outpost))
        {
            return false;
        }

        _settlements[index] = SettlementStage.City;
        RefreshActiveVision();
        return true;
    }

    private void RefreshActiveVision()
    {
        Fog.DimVisibleToExplored();

        foreach ((int tileIndex, SettlementStage stage) in _settlements)
        {
            int col = tileIndex % Dimensions.Width;
            int row = tileIndex / Dimensions.Width;
            HexCoord settlementCoord = HexCoord.FromOffset(col, row);
            int visionRadius = stage == SettlementStage.City
                ? CityVisionRadius
                : PioneerCampVisionRadius;
            Fog.RevealRadius(settlementCoord, visionRadius);
        }

        foreach (SpecializedSiteState site in Sites.GetSitesByOwner(PlayerCivilizationId))
        {
            int visionRadius = Sites.GetSiteSpec(site.Kind).VisionRadius;
            Fog.RevealRadius(site.Position, visionRadius);
        }

        if (Settler.IsAlive && !TryGetPrimarySettlerUnit(out _))
        {
            int settlerVision = ContentCatalog.TryGetUnitVariant(UnitKind.Settler, PlayerCivilizationId, out Catalogs.UnitDefinition? settlerDef)
                ? settlerDef.SightRange
                : SettlerVisionRadius;
            Fog.RevealRadius(Settler.Position, settlerVision);
        }

        foreach (PlanetaryUnitState unit in _units)
        {
            if (unit.IsAlive && string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                Fog.RevealRadius(unit.Position, unit.VisionRadius);
            }
        }
    }
}
