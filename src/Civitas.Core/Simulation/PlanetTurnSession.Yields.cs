using Civitas.Core.AI;
using Civitas.Core.Catalogs;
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
            SettlementStage.Outpost => new ResourceYield(food: 3, materials: 2, energy: 1, credits: 2),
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
    /// Returns the base terrain per-turn <see cref="ResourceYield"/> when <paramref name="terrain"/> is worked by a settlement,
    /// consulting <paramref name="contentCatalog"/> before falling back to built-in terrain yields.
    /// </summary>
    public static ResourceYield GetTerrainBaseYield(TerrainKind terrain, IGameContentCatalog? contentCatalog) =>
        contentCatalog is not null && contentCatalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome)
            ? biome.BaseYield
            : GetTerrainBaseYield(terrain);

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
    public ResourceYield CalculateBorderTariffYield() =>
        new(credits: (int)Math.Min(CalculateBorderTariffYieldLong(), int.MaxValue));

    private long CalculateBorderTariffYieldLong()
    {
        long credits = 0;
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

            credits += tile.CrossingRegime switch
            {
                BorderCrossingRegime.Customs => 3,
                BorderCrossingRegime.Open => 1,
                _ => 0,
            };
        }

        return credits + Sites.CalculateTotalBorderTariffBonusLong(PlayerCivilizationId);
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

        SpecializedSiteSpec spec = Sites.GetSiteSpec(site.Kind);
        var total = new ResourceYieldAccumulator();
        total.Add(spec.BaseYieldPerTurn);
        total.AddCredits(spec.BorderTariffBonus);
        if (_cityMaps.TryGetValue(centerIndex, out CityMap? cityMap))
        {
            total.Add(cityMap.CalculateTurnYield(ContentCatalog));
        }

        if (spec.WorkedTileRadius > 0)
        {
            AddWorkedTilesInRadius(centerIndex, spec.WorkedTileRadius, [], ref total);
        }

        return total.ToResourceYield();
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

        var total = new ResourceYieldAccumulator();
        total.Add(CalculateSettlementBaseYield(stage));
        if (_cityMaps.TryGetValue(centerIndex, out CityMap? cityMap))
        {
            total.Add(cityMap.CalculateTurnYield(ContentCatalog));
        }

        AddWorkedTilesInRadius(centerIndex, radius: 1, [], ref total);
        return total.ToResourceYield();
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
            int radius = Sites.GetSiteSpec(site.Kind).WorkedTileRadius;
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
        var total = new ResourceYieldAccumulator();
        total.AddCredits(CalculateBorderTariffYieldLong());
        IReadOnlyList<SpecializedSiteState> playerSites = Sites.GetSitesByOwner(PlayerCivilizationId);
        if (_settlements.Count == 0 && playerSites.Count == 0)
        {
            return total.ToResourceYield();
        }

        var workedIndices = new HashSet<int>();
        foreach ((int tileIndex, SettlementStage stage) in _settlements)
        {
            total.Add(CalculateSettlementBaseYield(stage));
            if (_cityMaps.TryGetValue(tileIndex, out CityMap? cityMap))
            {
                total.Add(cityMap.CalculateTurnYield(ContentCatalog));
            }

            AddWorkedTilesInRadius(tileIndex, radius: 1, workedIndices, ref total);
        }

        foreach (SpecializedSiteState site in playerSites)
        {
            SpecializedSiteSpec spec = Sites.GetSiteSpec(site.Kind);
            total.Add(spec.BaseYieldPerTurn);
            int siteTileIndex = Dimensions.ResolveAxialIndex(site.Position, out _);
            if (_cityMaps.TryGetValue(siteTileIndex, out CityMap? cityMap))
            {
                total.Add(cityMap.CalculateTurnYield(ContentCatalog));
            }

            if (spec.WorkedTileRadius > 0)
            {
                AddWorkedTilesInRadius(siteTileIndex, spec.WorkedTileRadius, workedIndices, ref total);
            }
        }

        long upkeepCredits = Sites.CalculateTotalGarrisonUpkeepLong(PlayerCivilizationId);
        return total.ToResourceYield(creditDeduction: upkeepCredits);
    }

    internal static ResourceYield CalculateTileYield(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        bool hasSpaceport,
        TileImprovementKind improvement = TileImprovementKind.None,
        bool hasRiver = false,
        IGameContentCatalog? contentCatalog = null)
    {
        var tile = new ResourceYieldAccumulator();
        AccumulateTileYield(terrain, deposit, hasSpaceport, improvement, hasRiver, contentCatalog, ref tile);
        return tile.ToResourceYield();
    }

    private static void AccumulateTileYield(
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        bool hasSpaceport,
        TileImprovementKind improvement,
        bool hasRiver,
        IGameContentCatalog? contentCatalog,
        ref ResourceYieldAccumulator tile)
    {
        tile.Add(GetTerrainBaseYield(terrain, contentCatalog));
        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || hasSpaceport)
            {
                tile.Add(dep.ToYield());
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImprovementDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !hasSpaceport
                    ? null
                    : deposit;
            tile.Add(TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImprovementDeposit, contentCatalog));
        }

        if (hasRiver && !terrain.IsWaterTerrain())
        {
            tile.AddFood(1L);
        }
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

    private void AddWorkedTilesInRadius(int centerIndex, int radius, HashSet<int> workedIndices, ref ResourceYieldAccumulator total)
    {
        // On any WxH odd-r grid, max hex distance between two in-bounds tiles is <= (W - 1) + ceil((H - 1)/2) < W + H.
        if ((long)radius >= (long)Dimensions.Width + Dimensions.Height)
        {
            for (int tileIndex = 0; tileIndex < Dimensions.TotalTiles; tileIndex++)
            {
                if (workedIndices.Add(tileIndex))
                {
                    AccumulateTileIndexYield(tileIndex, ref total);
                }
            }

            return;
        }

        HexCoord center = HexCoord.FromOffset(
            centerIndex % Dimensions.Width,
            centerIndex / Dimensions.Width);

        int drMin = Math.Max(-radius, -center.R);
        int drMax = Math.Min(radius, (Dimensions.Height - 1) - center.R);
        for (int dr = drMin; dr <= drMax; dr++)
        {
            int row = center.R + dr;
            int rowOffset = row * Dimensions.Width;
            int rowHalf = (row - (row & 1)) / 2;
            int dqMin = Math.Max(-radius, -dr - radius);
            int dqMax = Math.Min(radius, -dr + radius);

            if (Dimensions.WrapsEastWest)
            {
                if ((long)dqMax - dqMin + 1 >= Dimensions.Width)
                {
                    for (int col = 0; col < Dimensions.Width; col++)
                    {
                        int tileIndex = rowOffset + col;
                        if (workedIndices.Add(tileIndex))
                        {
                            AccumulateTileIndexYield(tileIndex, ref total);
                        }
                    }

                    continue;
                }

                for (int dq = dqMin; dq <= dqMax; dq++)
                {
                    int col = Dimensions.WrapOffsetColumn(center.Q + dq + rowHalf);
                    int tileIndex = rowOffset + col;
                    if (workedIndices.Add(tileIndex))
                    {
                        AccumulateTileIndexYield(tileIndex, ref total);
                    }
                }
            }
            else
            {
                int colShift = center.Q + rowHalf;
                int clampedDqMin = Math.Max(dqMin, -colShift);
                int clampedDqMax = Math.Min(dqMax, (Dimensions.Width - 1) - colShift);

                for (int dq = clampedDqMin; dq <= clampedDqMax; dq++)
                {
                    int tileIndex = rowOffset + colShift + dq;
                    if (workedIndices.Add(tileIndex))
                    {
                        AccumulateTileIndexYield(tileIndex, ref total);
                    }
                }
            }
        }
    }

    private struct ResourceYieldAccumulator
    {
        private long _food;
        private long _materials;
        private long _energy;
        private long _credits;
        private long _spaceMetals;
        private long _fusionFuel;
        private long _exotics;

        public void Add(ResourceYield yield)
        {
            _food += yield.Food;
            _materials += yield.Materials;
            _energy += yield.Energy;
            _credits += yield.Credits;
            _spaceMetals += yield.SpaceMetals;
            _fusionFuel += yield.FusionFuel;
            _exotics += yield.Exotics;
        }

        public void Add(in ResourceYieldAccumulator other)
        {
            _food += other._food;
            _materials += other._materials;
            _energy += other._energy;
            _credits += other._credits;
            _spaceMetals += other._spaceMetals;
            _fusionFuel += other._fusionFuel;
            _exotics += other._exotics;
        }

        public void AddFood(long food) => _food += food;

        public void AddCredits(long credits) => _credits += credits;

        public void ApplyWeather(WeatherKind weather, bool hasSpaceEraEnergyBonus)
        {
            (int foodDelta, int materialsDelta, int energyDelta, int creditsDelta) =
                WeatherSimulation.GetWeatherDeltas(weather, hasSpaceEraEnergyBonus);
            _food = Math.Max(0L, _food + foodDelta);
            _materials = Math.Max(0L, _materials + materialsDelta);
            _energy = Math.Max(0L, _energy + energyDelta);
            _credits = Math.Max(0L, _credits + creditsDelta);
        }

        public readonly ResourceYield ToResourceYield(long creditDeduction = 0L) =>
            new(
                food: (int)Math.Min(_food, int.MaxValue),
                materials: (int)Math.Min(_materials, int.MaxValue),
                energy: (int)Math.Min(_energy, int.MaxValue),
                credits: (int)Math.Clamp(_credits - creditDeduction, 0L, int.MaxValue),
                spaceMetals: (int)Math.Min(_spaceMetals, int.MaxValue),
                fusionFuel: (int)Math.Min(_fusionFuel, int.MaxValue),
                exotics: (int)Math.Min(_exotics, int.MaxValue));
    }

    private ResourceYield CalculateTileIndexYield(int tileIndex)
    {
        var tile = new ResourceYieldAccumulator();
        AccumulateTileIndexYield(tileIndex, ref tile);
        return tile.ToResourceYield();
    }

    private void AccumulateTileIndexYield(int tileIndex, ref ResourceYieldAccumulator total)
    {
        TerrainKind tileTerrain = _terrain[tileIndex];
        var tile = new ResourceYieldAccumulator();
        AccumulateTileYield(
            tileTerrain,
            _resourceDeposits[tileIndex],
            HasSpaceport,
            _tileImprovements[tileIndex],
            _riverTiles[tileIndex],
            ContentCatalog,
            ref tile);
        if (GameContentCatalog.IsTerrainPassable(ContentCatalog, tileTerrain) && HasAdjacentVolcano(tileIndex))
        {
            tile.AddFood(1L);
        }

        if (!tileTerrain.IsWaterTerrain() &&
            !_riverTiles[tileIndex] &&
            _settlements.GetValueOrDefault(tileIndex, SettlementStage.None) != SettlementStage.None &&
            HasAdjacentRiver(tileIndex))
        {
            tile.AddFood(1L);
        }

        if (SupportsAtmosphereAndWeather())
        {
            WeatherKind weather = Weather.GetWeatherAt(tileIndex % Dimensions.Width, tileIndex / Dimensions.Width);
            if (weather != WeatherKind.Clear && !(weather == WeatherKind.RainCloud && !GameContentCatalog.IsTerrainPassable(ContentCatalog, tileTerrain)))
            {
                tile.ApplyWeather(weather, HasSpaceEraUnlocked());
            }
        }

        total.Add(in tile);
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
