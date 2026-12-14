using Civitas.Core.AI;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Events;
using Civitas.Core.Generation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;

namespace Civitas.Core.Simulation;

public sealed partial class PlanetTurnSession
{
    /// <summary>
    /// Gets the dynamic per-tile weather grid for this planet.
    /// </summary>
    public WeatherGrid Weather { get; }

    /// <summary>
    /// Gets whether this planetary session currently has an atmosphere and supports weather simulation,
    /// combining <see cref="BodyKind"/> defaults with any <see cref="PlanetArchetypeDefinition.HasAtmosphere"/> override.
    /// </summary>
    public bool HasAtmosphere => SupportsAtmosphereAndWeather();

    /// <summary>
    /// Gets whether deterministic weather simulation (seeding and per-turn spawns) is enabled on this session.
    /// </summary>
    public bool IsWeatherEnabled { get; private set; }

    /// <summary>
    /// Gets the <see cref="WeatherKind"/> currently active at <paramref name="coord"/>.
    /// </summary>
    public WeatherKind GetWeatherAt(HexCoord coord) =>
        Weather.GetWeatherAt(coord);

    /// <summary>
    /// Gets the full <see cref="WeatherCell"/> currently at <paramref name="coord"/>.
    /// </summary>
    public WeatherCell GetWeatherCellAt(HexCoord coord) =>
        Weather.GetCell(coord);

    /// <summary>
    /// Enables deterministic dynamic weather simulation and seeds Turn-1 weather systems
    /// from <paramref name="weatherSeed"/> (or <see cref="WorldSeed"/> when omitted).
    /// </summary>
    [CLSCompliant(false)]
    public void EnableWeather(WorldSeed? weatherSeed = null)
    {
        _weatherSeed = weatherSeed ?? WorldSeed;
        if (!SupportsAtmosphereAndWeather())
        {
            IsWeatherEnabled = false;
            Weather.ClearAll();
            return;
        }

        IsWeatherEnabled = true;
        WeatherSimulation.SeedInitialWeather(
            Weather,
            _terrain,
            _weatherSeed,
            TurnNumber,
            allowBlizzards: BodyKind.SupportsBlizzards());
    }

    private bool SupportsAtmosphereAndWeather()
    {
        if (!string.IsNullOrWhiteSpace(PlanetArchetypeId) &&
            ContentCatalog.TryGetPlanetArchetype(PlanetArchetypeId, out PlanetArchetypeDefinition? explicitArchetype))
        {
            return explicitArchetype.HasAtmosphere;
        }

        if (!BodyKind.SupportsWeather())
        {
            return false;
        }

        PlanetKind fallbackKind = BodyKind switch
        {
            PlanetBodyKind.DesertWorld => PlanetKind.AridMars,
            PlanetBodyKind.IceWorld => PlanetKind.IceWorld,
            PlanetBodyKind.Volcanic => PlanetKind.VolcanicToxic,
            _ => PlanetKind.EarthLike,
        };
        PlanetArchetypeDefinition? resolved = GameContentCatalog.ResolvePlanetArchetype(
            ContentCatalog,
            fallbackKind,
            BodyKind,
            PlanetArchetypeId);
        return resolved?.HasAtmosphere ?? true;
    }

    /// <summary>
    /// Gets the active AI coordinator when rival nations are enabled, or <see langword="null"/> otherwise.
    /// </summary>
    [CLSCompliant(false)]
    public AiSimulationCoordinator? AiCoordinator => _aiCoordinator;

    /// <summary>
    /// Gets the simulated rival nations active in this planetary session.
    /// </summary>
    public IReadOnlyList<RivalNationState> RivalNations =>
        _aiCoordinator is null ? [] : _aiCoordinator.Rivals;

    /// <summary>
    /// Deterministically spawns <paramref name="rivalCount"/> rival nations safely away from the player's starting coordinate.
    /// </summary>
    [CLSCompliant(false)]
    public void EnableRivalNations(
        WorldSeed worldSeed,
        int rivalCount = 2,
        ResourceStockpile? rivalStartingStockpile = null)
    {
        _aiCoordinator = AiSimulationCoordinator.CreateForPlanet(
            Dimensions,
            _terrain,
            BorderGrid,
            Settler.Position,
            worldSeed,
            rivalCount,
            rivalStartingStockpile,
            ContentCatalog);
    }

    /// <summary>
    /// Attaches a preconfigured <see cref="AiSimulationCoordinator"/> to this session.
    /// </summary>
    [CLSCompliant(false)]
    public void AttachAiCoordinator(AiSimulationCoordinator coordinator)
    {
        ArgumentNullException.ThrowIfNull(coordinator);
        _aiCoordinator = coordinator;
    }

    /// <summary>
    /// Builds Fog-filtered ledger summaries for all simulated rival nations as observed by the player.
    /// </summary>
    public IReadOnlyList<RivalNationLedgerSnapshot> GetRivalLedgerSnapshots() =>
        _aiCoordinator is null ? [] : _aiCoordinator.BuildLedgerSnapshots(Fog);

    /// <summary>
    /// Returns whether <paramref name="coord"/> hosts a border tile constructed by a simulated rival nation.
    /// </summary>
    public bool IsRivalBorderTile(HexCoord coord) =>
        _aiCoordinator is not null &&
        Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical) &&
        _aiCoordinator.IsRivalBorderTile(canonical);

    /// <summary>
    /// Returns whether <paramref name="coord"/> hosts a camp or city founded by a simulated rival nation.
    /// </summary>
    public bool IsRivalSettlementTile(HexCoord coord)
    {
        if (_aiCoordinator is null ||
            !Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical))
        {
            return false;
        }

        foreach (RivalNationState rival in _aiCoordinator.Rivals)
        {
            if (rival.CampPositions.Contains(canonical) || rival.CityPositions.Contains(canonical))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Advances the turn counter, applies <see cref="CalculateTurnYield"/> to <see cref="Stockpile"/>,
    /// restores movement points for a living Settler, and maintains active settlement and unit vision in the Fog grid.
    /// </summary>
    public void EndTurn() =>
        EndTurn(emitTurnAdvancedEvent: true);

    internal void EndTurn(bool emitTurnAdvancedEvent)
    {
        int previousTurn = TurnNumber;
        int nextTurn = checked(previousTurn + 1);
        ResourceYield turnYield = CalculateTurnYield();
        Stockpile.AddYieldsSaturating(turnYield);
        TurnNumber = nextTurn;
        if (Settler.IsAlive)
        {
            Settler = Settler with { MovementPoints = Settler.MaxMovementPoints };
        }

        foreach (PlanetaryUnitState unit in _units)
        {
            unit.ResetTurnPoints();
        }

        foreach ((int tileIndex, CityMap cityMap) in _cityMaps)
        {
            SettlementStage stage = _settlements.GetValueOrDefault(tileIndex, SettlementStage.None);
            ResourceYield baseSupply = stage != SettlementStage.None
                ? CalculateSettlementBaseYield(stage)
                : Sites.CalculateSiteBonusYield(cityMap.PlanetCoord);
            int radius = stage != SettlementStage.None
                ? 1
                : (Sites.TryGetSiteAt(cityMap.PlanetCoord, out SpecializedSiteState? site)
                    ? Sites.GetSiteSpec(site.Kind).WorkedTileRadius
                    : 1);
            var supplyAccumulator = new ResourceYieldAccumulator();
            supplyAccumulator.Add(baseSupply);
            AddWorkedTilesInRadius(tileIndex, radius, [], ref supplyAccumulator);
            ResourceYield settlementSupply = supplyAccumulator.ToResourceYield();
            cityMap.AdvanceTurn(settlementSupply.Energy);
        }

        if (_aiCoordinator is not null)
        {
            HexCoord? playerSettlerCoord = Settler.IsAlive ? Settler.Position : null;
            _aiCoordinator.AdvancePlanetTurn(
                nextTurn,
                Dimensions,
                _terrain,
                _resourceDeposits,
                BorderGrid,
                playerSettlerCoord,
                _settlements,
                ResolvePrimaryPlayerCrossingRegime(),
                _roadTiles,
                _riverTiles);
        }

        IReadOnlyList<WeatherCell>? weatherBefore = IsWeatherEnabled || Weather.CountTotalActive() > 0
            ? Weather.GetActiveCells()
            : null;

        if (!SupportsAtmosphereAndWeather())
        {
            IsWeatherEnabled = false;
            Weather.ClearAll();
        }
        else if (IsWeatherEnabled)
        {
            WeatherSimulation.AdvanceTurn(
                Weather,
                _terrain,
                _weatherSeed,
                nextTurn,
                allowSpawning: true,
                allowBlizzards: BodyKind.SupportsBlizzards());
        }
        else if (Weather.CountTotalActive() > 0)
        {
            WeatherSimulation.AdvanceTurn(
                Weather,
                _terrain,
                _weatherSeed,
                nextTurn,
                allowSpawning: false,
                allowBlizzards: BodyKind.SupportsBlizzards());
        }

        if (weatherBefore is not null || Weather.CountTotalActive() > 0)
        {
            RecordWeatherChanges(nextTurn, weatherBefore ?? []);
        }

        RefreshActiveVision();
        if (emitTurnAdvancedEvent)
        {
            _events.Record(new TurnAdvancedEvent(nextTurn, previousTurn, turnYield));
        }
    }

    private void RecordWeatherChanges(int turnNumber, IReadOnlyList<WeatherCell> beforeCells)
    {
        IReadOnlyList<WeatherCell> afterCells = Weather.GetActiveCells();
        var beforeByCoord = new Dictionary<HexCoord, WeatherKind>(beforeCells.Count);
        for (int i = 0; i < beforeCells.Count; i++)
        {
            beforeByCoord[beforeCells[i].Coord] = beforeCells[i].Kind;
        }

        var afterCoords = new HashSet<HexCoord>(afterCells.Count);
        for (int i = 0; i < afterCells.Count; i++)
        {
            WeatherCell cell = afterCells[i];
            afterCoords.Add(cell.Coord);
            WeatherKind previousKind = beforeByCoord.GetValueOrDefault(cell.Coord, WeatherKind.Clear);
            if (previousKind != cell.Kind)
            {
                _events.Record(new WeatherChangedEvent(
                    turnNumber,
                    cell.Coord,
                    previousKind,
                    cell.Kind,
                    cell.RemainingTurns,
                    PlanetName: PlanetName));
            }
        }

        for (int i = 0; i < beforeCells.Count; i++)
        {
            WeatherCell oldCell = beforeCells[i];
            if (!afterCoords.Contains(oldCell.Coord))
            {
                _events.Record(new WeatherChangedEvent(
                    turnNumber,
                    oldCell.Coord,
                    oldCell.Kind,
                    WeatherKind.Clear,
                    RemainingTurns: 0,
                    PlanetName: PlanetName));
            }
        }
    }

    private BorderCrossingRegime ResolvePrimaryPlayerCrossingRegime()
    {
        ReadOnlySpan<TileBorderState> tiles = BorderGrid.Tiles;
        for (int i = 0; i < tiles.Length; i++)
        {
            if (!tiles[i].IsCrossing)
            {
                continue;
            }

            HexCoord coord = HexCoord.FromOffset(i % Dimensions.Width, i / Dimensions.Width);
            if (_aiCoordinator is not null && _aiCoordinator.IsRivalBorderTile(coord))
            {
                continue;
            }

            if (tiles[i].CrossingRegime is { } regime)
            {
                return regime;
            }
        }

        return BorderCrossingRegime.Customs;
    }

    private OutpostCombatOutcome? TryAttackRivalOutpost(HexCoord targetCoord, int attackerStrength)
    {
        if (_aiCoordinator is null || !_aiCoordinator.IsRivalBorderTile(targetCoord))
        {
            return null;
        }

        TileBorderState border = BorderGrid.GetTile(targetCoord);
        if (!border.IsBorderTile)
        {
            return null;
        }

        int defense = border.Kind switch
        {
            BorderTileKind.FortifiedLine => 10,
            BorderTileKind.Wall => 7,
            BorderTileKind.BorderCrossing => 6,
            _ => 4,
        };
        long advantage = (long)attackerStrength - defense;
        int damage = (int)Math.Clamp(30L + (advantage * 5L), 20L, 100L);
        int counterDamage = (int)Math.Clamp(16L - (advantage * 2L), 4L, 30L);
        bool defeated = damage >= 40 || border.Kind == BorderTileKind.Fence;
        if (defeated)
        {
            BorderGrid.SetTile(targetCoord, TileBorderState.None);
        }

        return new OutpostCombatOutcome(damage, counterDamage, defeated);
    }
}
