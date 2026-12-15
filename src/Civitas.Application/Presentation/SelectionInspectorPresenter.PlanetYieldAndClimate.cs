using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using System.Globalization;

namespace Civitas.Application.Presentation;

public sealed partial class SelectionInspectorPresenter
{
    private ResourceYield CalculateFogSafeTileYield(
        PlanetTurnSession session,
        TerrainKind terrain,
        TileResourceDeposit? deposit,
        TileImprovementKind improvement,
        HexCoord coord,
        bool hasRiver,
        bool hasVisibleVolcanicAsh,
        bool includeLiveWeather,
        out string breakdown)
    {
        ResourceYield baseYield = session.ContentCatalog.TryGetBiomeByTerrain(terrain, out BiomeDefinition? biome)
            ? biome.BaseYield
            : PlanetTurnSession.GetTerrainBaseYield(terrain);
        long food = baseYield.Food;
        long materials = baseYield.Materials;
        long energy = baseYield.Energy;
        long credits = baseYield.Credits;
        long spaceMetals = baseYield.SpaceMetals;
        long fusionFuel = baseYield.FusionFuel;
        long exotics = baseYield.Exotics;
        var sources = new List<string>(6);

        void AddYield(ResourceYield yield)
        {
            food += yield.Food;
            materials += yield.Materials;
            energy += yield.Energy;
            credits += yield.Credits;
            spaceMetals += yield.SpaceMetals;
            fusionFuel += yield.FusionFuel;
            exotics += yield.Exotics;
        }

        if (baseYield != ResourceYield.Zero)
        {
            sources.Add(_localization.Format("inspector.planet.yield_base", FormatStandardYield(baseYield)));
        }

        if (deposit is { } dep)
        {
            bool needsSpaceport = dep.RequiresSpaceport || dep.Kind.IsSpace();
            if (!needsSpaceport || session.HasSpaceport)
            {
                ResourceYield depYield = dep.ToYield();
                AddYield(depYield);
                sources.Add(_localization.Format("inspector.planet.yield_dep", FormatStandardYield(depYield)));
            }
        }

        if (improvement != TileImprovementKind.None)
        {
            TileResourceDeposit? effectiveImpDeposit =
                deposit is { } d && (d.RequiresSpaceport || d.Kind.IsSpace()) && !session.HasSpaceport
                    ? null
                    : deposit;
            ResourceYield impBonus = TileImprovementCatalog.GetYieldBonus(improvement, terrain, effectiveImpDeposit, session.ContentCatalog);
            AddYield(impBonus);
            if (impBonus != ResourceYield.Zero)
            {
                sources.Add(string.Create(CultureInfo.InvariantCulture, $"{_localization.GetImprovementName(improvement)} {FormatStandardYield(impBonus)}"));
            }
        }

        if (hasRiver && !terrain.IsWaterTerrain())
        {
            food += 1L;
            sources.Add(_localization.Get("inspector.planet.yield_river"));
        }

        if (hasVisibleVolcanicAsh)
        {
            food += 1L;
            sources.Add(_localization.Get("inspector.planet.yield_ash"));
        }

        if (includeLiveWeather && session.HasAtmosphere)
        {
            WeatherKind weather = session.GetWeatherAt(coord);
            if (weather != WeatherKind.Clear && !(weather == WeatherKind.RainCloud && !GameContentCatalog.IsTerrainPassable(session.ContentCatalog, terrain)))
            {
                ResourceYield weatherBaseline = new(food: 10, materials: 10, energy: 10, credits: 10);
                ResourceYield weatherAdjusted = WeatherSimulation.ApplyWeatherToTileYield(weatherBaseline, weather, session.HasSpaceEraUnlocked());
                food = Math.Max(0L, food + (weatherAdjusted.Food - weatherBaseline.Food));
                materials = Math.Max(0L, materials + (weatherAdjusted.Materials - weatherBaseline.Materials));
                energy = Math.Max(0L, energy + (weatherAdjusted.Energy - weatherBaseline.Energy));
                credits = Math.Max(0L, credits + (weatherAdjusted.Credits - weatherBaseline.Credits));
                sources.Add(_localization.GetWeatherName(weather));
            }
        }

        breakdown = sources.Count > 0 ? string.Join(", ", sources) : _localization.Get("inspector.planet.yield_none");
        return new ResourceYield(
            food: (int)Math.Clamp(food, 0L, int.MaxValue),
            materials: (int)Math.Clamp(materials, 0L, int.MaxValue),
            energy: (int)Math.Clamp(energy, 0L, int.MaxValue),
            credits: (int)Math.Clamp(credits, 0L, int.MaxValue),
            spaceMetals: (int)Math.Clamp(spaceMetals, 0L, int.MaxValue),
            fusionFuel: (int)Math.Clamp(fusionFuel, 0L, int.MaxValue),
            exotics: (int)Math.Clamp(exotics, 0L, int.MaxValue));
    }

    private static bool HasAdjacentVolcano(PlanetTurnSession session, HexCoord coord, bool isFogEnabled)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (session.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                (!isFogEnabled || session.Fog.GetVisibility(neighbor) != VisibilityState.Unexplored) &&
                session.GetTerrain(neighbor) == TerrainKind.Volcano)
            {
                return true;
            }
        }

        return false;
    }

    private string ResolveClimateBiome(
        PlanetBodyKind bodyKind,
        PlanetKind planetKind,
        TerrainKind terrain,
        int row,
        int mapHeight,
        string? planetArchetypeId = null)
    {
        if (!string.IsNullOrWhiteSpace(planetArchetypeId))
        {
            string? exoticClimateKey = planetArchetypeId switch
            {
                "planet.lava_world" => "inspector.climate.lava_magma",
                "planet.ocean_world" => "inspector.climate.ocean_archipelago",
                "planet.crystal_world" => "inspector.climate.crystal_sulfur",
                "planet.bio_alien_world" => "inspector.climate.bio_alien",
                "planet.gas_giant" => "inspector.climate.gas_giant_bands",
                "planet.ringed_ice_giant" => "inspector.climate.ice_giant_bands",
                "planet.ice_moon" => "inspector.climate.ice_moon_rifts",
                "planet.volcanic_moon" => "inspector.climate.volcanic_moon_io",
                "planet.basalt_moon" => "inspector.climate.basalt_moon_mare",
                "planet.desert_moon" => "inspector.climate.desert_moon_rust",
                _ => null,
            };
            if (exoticClimateKey is not null)
            {
                return _localization.Get(exoticClimateKey);
            }
        }

        if (bodyKind == PlanetBodyKind.Moon)
        {
            return terrain switch
            {
                TerrainKind.Mountain => _localization.Get("inspector.climate.lunar_highlands"),
                TerrainKind.Hills => _localization.Get("inspector.climate.cratered_rim"),
                TerrainKind.DesertDunes => _localization.Get("inspector.climate.regolith_drift"),
                _ => _localization.Get("inspector.climate.lunar_mare"),
            };
        }

        if (bodyKind == PlanetBodyKind.DesertWorld || planetKind is PlanetKind.Mars or PlanetKind.AridMars)
        {
            return terrain is TerrainKind.Snow or TerrainKind.Glacier
                ? _localization.Get("inspector.climate.martian_polar")
                : terrain == TerrainKind.Volcano
                    ? _localization.Get("inspector.climate.volcanic_shield")
                    : _localization.Get("inspector.climate.martian_arid");
        }

        if (bodyKind == PlanetBodyKind.IceWorld || planetKind == PlanetKind.IceWorld)
        {
            return _localization.Get("inspector.climate.cryo_ice");
        }

        if (bodyKind == PlanetBodyKind.Volcanic)
        {
            return _localization.Get("inspector.climate.volcanic_shield");
        }

        if (terrain.IsWaterTerrain())
        {
            return terrain == TerrainKind.CoralReef
                ? _localization.Get("inspector.climate.tropical_reef")
                : _localization.Get("inspector.climate.marine_basin");
        }

        double halfH = Math.Max(1.0, (mapHeight - 1) * 0.5);
        double absLat = Math.Abs(row - halfH) / halfH;
        if (terrain is TerrainKind.Snow or TerrainKind.Glacier || absLat >= 0.86)
        {
            return _localization.Get("inspector.climate.polar_glacial");
        }

        if (terrain == TerrainKind.Tundra || absLat >= 0.76)
        {
            return _localization.Get("inspector.climate.subpolar_boreal");
        }

        if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Oasis or TerrainKind.Jungle || absLat <= 0.35)
        {
            return terrain is TerrainKind.Jungle or TerrainKind.Oasis
                ? _localization.Get("inspector.climate.tropical_equatorial")
                : _localization.Get("inspector.climate.subtropical_arid");
        }

        return _localization.Get("inspector.climate.temperate");
    }
}
