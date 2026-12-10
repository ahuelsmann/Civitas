using Civitas.Core.AI;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Sites;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    /// <summary>
    /// Returns the base per-turn <see cref="ResourceYield"/> produced by a settlement of <paramref name="stage"/>.
    /// </summary>
    public static ResourceYield CalculateSettlementBaseYield(SettlementStage stage) =>
        stage switch
        {
            SettlementStage.None => ResourceYield.Zero,
            SettlementStage.PioneerCamp => new ResourceYield(food: 2, materials: 1, energy: 0, credits: 1),
            SettlementStage.City => new ResourceYield(food: 4, materials: 2, energy: 2, credits: 4),
            _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, "SettlementStage must be a defined enum value."),
        };

    /// <summary>
    /// Returns the base terrain per-turn <see cref="ResourceYield"/> when <paramref name="terrain"/> is worked by a settlement.
    /// </summary>
    public static ResourceYield GetTerrainBaseYield(TerrainKind terrain) =>
        terrain switch
        {
            TerrainKind.Grassland or TerrainKind.Plains => new ResourceYield(food: 1),
            TerrainKind.Forest or TerrainKind.Hills => new ResourceYield(materials: 1),
            TerrainKind.Coast or TerrainKind.Marsh => new ResourceYield(food: 1),
            TerrainKind.Jungle => new ResourceYield(food: 1, materials: 1),
            TerrainKind.Oasis => new ResourceYield(food: 2, credits: 1),
            TerrainKind.CoralReef => new ResourceYield(food: 1, credits: 1),
            TerrainKind.Ocean or
            TerrainKind.Mountain or
            TerrainKind.Desert or
            TerrainKind.DesertDunes or
            TerrainKind.Tundra or
            TerrainKind.Snow or
            TerrainKind.Glacier or
            TerrainKind.Volcano => ResourceYield.Zero,
            _ => throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value."),
        };

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> of working the tile at <paramref name="coord"/>
    /// (terrain yield plus any active <see cref="TileResourceDeposit"/>).
    /// </summary>
    public ResourceYield CalculateTileYield(HexCoord coord) =>
        CalculateTileIndexYield(Dimensions.ResolveAxialIndex(coord, out _));

    /// <summary>
    /// Calculates the per-turn <see cref="ResourceYield"/> collected from active <see cref="BorderTileKind.BorderCrossing"/>
    /// tariffs (<see cref="BorderCrossingRegime.Customs"/> +3 Credits, <see cref="BorderCrossingRegime.Open"/> +1 Credit).
    /// </summary>
    public ResourceYield CalculateBorderTariffYield()
    {
        int credits = 0;
        ReadOnlySpan<TileBorderState> tiles = BorderGrid.Tiles;
        for (int i = 0; i < tiles.Length; i++)
        {
            TileBorderState tile = tiles[i];
            if (!tile.IsCrossing)
            {
                continue;
            }

            HexCoord coord = HexCoord.FromOffset(i % Dimensions.Width, i / Dimensions.Width);
            if (_aiCoordinator is not null && _aiCoordinator.IsRivalBorderTile(coord))
            {
                continue;
            }

            credits = checked(credits + (tile.CrossingRegime switch
            {
                BorderCrossingRegime.Customs => 3,
                BorderCrossingRegime.Open => 1,
                _ => 0,
            }));
        }

        credits = checked(credits + Sites.CalculateTotalBorderTariffBonus(PlayerCivilizationId));
        return new ResourceYield(credits: credits);
    }

    /// <summary>
    /// Calculates the individual per-turn <see cref="ResourceYield"/> of the specialized site at
    /// <paramref name="coord"/> (base output, tariff bonus, and any worked tiles within
    /// <see cref="SpecializedSiteSpec.WorkedTileRadius"/>), or <see cref="ResourceYield.Zero"/> if absent.
    /// </summary>
    public ResourceYield CalculateSpecializedSiteYield(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int centerIndex, out HexCoord canonicalCoord) ||
            !Sites.TryGetSiteAt(canonicalCoord, out SpecializedSiteState? site))
        {
            return ResourceYield.Zero;
        }

        SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(site.Kind);
        ResourceYield total = Sites.CalculateSiteBonusYield(canonicalCoord);
        if (_cityMaps.TryGetValue(centerIndex, out CityMap? cityMap))
        {
            total = total.Add(cityMap.CalculateTurnYield());
        }

        if (spec.WorkedTileRadius > 0)
        {
            total = AddWorkedTilesInRadius(centerIndex, spec.WorkedTileRadius, [], total);
        }

        return total;
    }

    /// <summary>
    /// Calculates the individual per-turn <see cref="ResourceYield"/> of the settlement at <paramref name="coord"/>
    /// (base output plus its own tile and adjacent worked tiles), or <see cref="ResourceYield.Zero"/> if unsettled.
    /// </summary>
    public ResourceYield CalculateSettlementYield(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int centerIndex, out _))
        {
            return ResourceYield.Zero;
        }

        SettlementStage stage = _settlements.GetValueOrDefault(centerIndex, SettlementStage.None);
        if (stage == SettlementStage.None)
        {
            return ResourceYield.Zero;
        }

        ResourceYield total = CalculateSettlementBaseYield(stage);
        if (_cityMaps.TryGetValue(centerIndex, out CityMap? cityMap))
        {
            total = total.Add(cityMap.CalculateTurnYield());
        }

        return AddWorkedTilesInRadius(centerIndex, radius: 1, [], total);
    }

    /// <summary>
    /// Returns whether <paramref name="coord"/> is currently worked by any player settlement
    /// or specialized site with a positive <see cref="SpecializedSiteSpec.WorkedTileRadius"/>.
    /// </summary>
    public bool IsTileWorked(HexCoord coord)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonicalTarget))
        {
            return false;
        }

        foreach (int centerIndex in _settlements.Keys)
        {
            HexCoord center = HexCoord.FromOffset(centerIndex % Dimensions.Width, centerIndex / Dimensions.Width);
            if (FogFilteredPlanetView.ComputeWrappedDistance(Dimensions, center, canonicalTarget) <= 1)
            {
                return true;
            }
        }

        foreach (SpecializedSiteState site in Sites.GetSitesByOwner(PlayerCivilizationId))
        {
            int radius = SpecializedSiteCatalog.GetSpec(site.Kind).WorkedTileRadius;
            if (radius > 0 && FogFilteredPlanetView.ComputeWrappedDistance(Dimensions, site.Position, canonicalTarget) <= radius)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Calculates the net per-turn <see cref="ResourceYield"/> across all active settlements and player
    /// specialized sites (deduplicating overlapping worked tiles), city districts/landmarks,
    /// open/customs border crossing &amp; border-post credit tariffs, minus garrison upkeep.
    /// </summary>
    public ResourceYield CalculateTurnYield()
    {
        ResourceYield total = CalculateBorderTariffYield();
        IReadOnlyList<SpecializedSiteState> playerSites = Sites.GetSitesByOwner(PlayerCivilizationId);
        if (_settlements.Count == 0 && playerSites.Count == 0)
        {
            return total;
        }

        var workedIndices = new HashSet<int>();
        foreach ((int tileIndex, SettlementStage stage) in _settlements)
        {
            total = total.Add(CalculateSettlementBaseYield(stage));
            if (_cityMaps.TryGetValue(tileIndex, out CityMap? cityMap))
            {
                total = total.Add(cityMap.CalculateTurnYield());
            }

            total = AddWorkedTilesInRadius(tileIndex, radius: 1, workedIndices, total);
        }

        foreach (SpecializedSiteState site in playerSites)
        {
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(site.Kind);
            total = total.Add(spec.BaseYieldPerTurn);
            int siteTileIndex = Dimensions.ResolveAxialIndex(site.Position, out _);
            if (_cityMaps.TryGetValue(siteTileIndex, out CityMap? cityMap))
            {
                total = total.Add(cityMap.CalculateTurnYield());
            }

            if (spec.WorkedTileRadius > 0)
            {
                total = AddWorkedTilesInRadius(siteTileIndex, spec.WorkedTileRadius, workedIndices, total);
            }
        }

        int upkeepCredits = Sites.CalculateTotalGarrisonUpkeep(PlayerCivilizationId);
        if (upkeepCredits > 0)
        {
            int netCredits = Math.Max(0, total.Credits - upkeepCredits);
            total = new ResourceYield(
                food: total.Food,
                materials: total.Materials,
                energy: total.Energy,
                credits: netCredits,
                spaceMetals: total.SpaceMetals,
                fusionFuel: total.FusionFuel,
                exotics: total.Exotics);
        }

        return total;
    }

    internal static ResourceYield CalculateTileYield(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        bool hasSpaceport,
        TileImprovementKind improvement = TileImprovementKind.None,
        bool hasRiver = false)
    {
        ResourceYield yield = GetTerrainBaseYield(terrain);
        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || hasSpaceport)
            {
                yield = yield.Add(dep.ToYield());
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImprovementDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !hasSpaceport
                    ? null
                    : deposit;
            yield = yield.Add(TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImprovementDeposit));
        }

        if (hasRiver && !terrain.IsWaterTerrain())
        {
            yield = yield.Add(new ResourceYield(food: 1));
        }

        return yield;
    }

    private bool HasSufficientResources(ResourceYield cost)
    {
        foreach (ResourceKind kind in ResourceKindExtensions.All)
        {
            if (Stockpile.Get(kind) < cost.Get(kind))
            {
                return false;
            }
        }

        return true;
    }

    private ResourceYield AddWorkedTilesInRadius(int centerIndex, int radius, HashSet<int> workedIndices, ResourceYield total)
    {
        HexCoord center = HexCoord.FromOffset(
            centerIndex % Dimensions.Width,
            centerIndex / Dimensions.Width);

        for (int dr = -radius; dr <= radius; dr++)
        {
            int dqMin = Math.Max(-radius, -dr - radius);
            int dqMax = Math.Min(radius, -dr + radius);
            for (int dq = dqMin; dq <= dqMax; dq++)
            {
                var candidate = new HexCoord(center.Q + dq, center.R + dr);
                if (Dimensions.TryResolveAxialIndex(candidate, out int tileIndex, out _) &&
                    workedIndices.Add(tileIndex))
                {
                    total = total.Add(CalculateTileIndexYield(tileIndex));
                }
            }
        }

        return total;
    }

    private ResourceYield CalculateTileIndexYield(int tileIndex)
    {
        TerrainKind tileTerrain = _terrain[tileIndex];
        ResourceYield yield = CalculateTileYield(
            tileTerrain,
            _resourceDeposits[tileIndex],
            HasSpaceport,
            _tileImprovements[tileIndex],
            _riverTiles[tileIndex]);
        if (tileTerrain.IsPassableByLandUnit() && HasAdjacentVolcano(tileIndex))
        {
            yield = yield.Add(new ResourceYield(food: 1));
        }

        if (!tileTerrain.IsWaterTerrain() &&
            !_riverTiles[tileIndex] &&
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None &&
            HasAdjacentRiver(tileIndex))
        {
            yield = yield.Add(new ResourceYield(food: 1));
        }

        if (BodyKind.SupportsWeather())
        {
            WeatherKind weather = Weather.GetWeatherAt(tileIndex % Dimensions.Width, tileIndex / Dimensions.Width);
            if (weather != WeatherKind.Clear && !(weather == WeatherKind.RainCloud && !tileTerrain.IsPassableByLandUnit()))
            {
                yield = WeatherSimulation.ApplyWeatherToTileYield(yield, weather, HasSpaceEraUnlocked());
            }
        }

        return yield;
    }

    private bool HasAdjacentVolcano(int tileIndex)
    {
        HexCoord center = HexCoord.FromOffset(tileIndex % Dimensions.Width, tileIndex / Dimensions.Width);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                _terrain[neighborIndex] == TerrainKind.Volcano)
            {
                return true;
            }
        }

        return false;
    }

    internal bool HasAdjacentRiver(int tileIndex)
    {
        HexCoord center = HexCoord.FromOffset(tileIndex % Dimensions.Width, tileIndex / Dimensions.Width);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (Dimensions.TryResolveNeighbor(center, dir, out HexCoord neighbor) &&
                Dimensions.TryResolveAxialIndex(neighbor, out int neighborIndex, out _) &&
                _riverTiles[neighborIndex])
            {
                return true;
            }
        }

        return false;
    }
}
