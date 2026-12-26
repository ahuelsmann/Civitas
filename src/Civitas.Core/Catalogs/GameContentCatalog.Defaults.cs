using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Catalogs;

public sealed partial class GameContentCatalog
{
    /// <summary>
    /// Creates and validates the deterministic built-in default <see cref="GameContentCatalog"/>
    /// covering all biomes, planetary/space units, Turkish showcase variants, specialized sites,
    /// technologies, and planet archetypes with zero filesystem dependencies.
    /// </summary>
    public static GameContentCatalog CreateDefault() =>
        new(
            CreateDefaultBiomes(),
            CreateDefaultUnits(),
            CreateDefaultSites(),
            CreateDefaultTechs(),
            CreateDefaultPlanetArchetypes(),
            CreateDefaultCityBuildings());

    private static BiomeDefinition[] CreateDefaultBiomes() =>
    [
        new("biome.ocean", TerrainKind.Ocean, "enum.terrain.Ocean", 0, 0, 0, 0, 0, false, ["water", "marine", "impassable"]),
        new("biome.coast", TerrainKind.Coast, "enum.terrain.Coast", 0, 1, 0, 0, 0, false, ["water", "coastal", "impassable"]),
        new("biome.grassland", TerrainKind.Grassland, "enum.terrain.Grassland", 1, 1, 0, 0, 0, true, ["land", "fertile", "temperate"]),
        new("biome.forest", TerrainKind.Forest, "enum.terrain.Forest", 1, 0, 1, 0, 0, true, ["land", "woodland"]),
        new("biome.hills", TerrainKind.Hills, "enum.terrain.Hills", 1, 0, 1, 0, 0, true, ["land", "elevated", "mining"]),
        new("biome.mountain", TerrainKind.Mountain, "enum.terrain.Mountain", 0, 0, 0, 0, 0, false, ["land", "alpine", "impassable"]),
        new("biome.plains", TerrainKind.Plains, "enum.terrain.Plains", 1, 1, 0, 0, 0, true, ["land", "open"]),
        new("biome.desert", TerrainKind.Desert, "enum.terrain.Desert", 1, 0, 0, 0, 0, true, ["land", "arid"]),
        new("biome.desert_dunes", TerrainKind.DesertDunes, "enum.terrain.DesertDunes", 2, 0, 0, 0, 0, true, ["land", "arid", "rugged"]),
        new("biome.oasis", TerrainKind.Oasis, "enum.terrain.Oasis", 1, 2, 0, 0, 1, true, ["land", "arid", "fertile"]),
        new("biome.jungle", TerrainKind.Jungle, "enum.terrain.Jungle", 2, 1, 1, 0, 0, true, ["land", "tropical", "rugged"]),
        new("biome.marsh", TerrainKind.Marsh, "enum.terrain.Marsh", 2, 1, 0, 0, 0, true, ["land", "wetland", "rugged"]),
        new("biome.tundra", TerrainKind.Tundra, "enum.terrain.Tundra", 1, 0, 0, 0, 0, true, ["land", "subpolar"]),
        new("biome.snow", TerrainKind.Snow, "enum.terrain.Snow", 2, 0, 0, 0, 0, true, ["land", "polar", "rugged"]),
        new("biome.glacier", TerrainKind.Glacier, "enum.terrain.Glacier", 0, 0, 0, 0, 0, false, ["land", "polar", "impassable"]),
        new("biome.volcano", TerrainKind.Volcano, "enum.terrain.Volcano", 0, 0, 0, 0, 0, false, ["land", "hazard", "volcanic", "impassable"]),
        new("biome.coral_reef", TerrainKind.CoralReef, "enum.terrain.CoralReef", 0, 1, 0, 0, 1, false, ["water", "coastal", "reef", "impassable"]),
    ];

    private static UnitDefinition[] CreateDefaultUnits() =>
    [
        new("unit.settler", UnitKind.Settler, null, null, "enum.unit.Settler", 100, SettlerUnit.DefaultMaxMovementPoints, PlanetTurnSession.SettlerVisionRadius, 0, 0, UnitDomain.Land, MapScale.Planet, ["civilian", "settler"], actionPoints: 1, recruitmentCost: new ResourceYield(food: 10, materials: 6, credits: 12), archetypeId: "settler", modelKey: "settler_wagon", emblemKey: "SET"),
        new("unit.warrior", UnitKind.Warrior, null, null, "enum.unit.Warrior", 100, 4, 2, 10, 10, UnitDomain.Land, MapScale.Planet, ["military", "infantry"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 6, credits: 8), archetypeId: "infantry", modelKey: "warrior", emblemKey: "WAR"),
        new("unit.secret_agent", UnitKind.SecretAgent, null, null, "enum.unit.SecretAgent", 100, 5, 3, 4, 4, UnitDomain.Land, MapScale.Planet, ["stealth", "recon", "espionage"], actionPoints: 2, recruitmentCost: new ResourceYield(energy: 2, credits: 14), archetypeId: "recon", modelKey: "secret_agent", emblemKey: "AGT"),
        new("unit.secret_police", UnitKind.SecretPolice, null, null, "enum.unit.SecretPolice", 100, 4, 2, 6, 6, UnitDomain.Land, MapScale.Planet, ["security", "counter_intel"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 4, credits: 12), archetypeId: "security", modelKey: "secret_police", emblemKey: "POL"),
        new("unit.border_guard", UnitKind.BorderGuard, null, null, "enum.unit.BorderGuard", 100, 3, 2, 8, 8, UnitDomain.Land, MapScale.Planet, ["military", "garrison", "border"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 6, credits: 10), archetypeId: "garrison", modelKey: "border_guard", emblemKey: "GRD"),
        new("unit.road_builder", UnitKind.RoadBuilder, null, null, "enum.unit.RoadBuilder", 100, 4, 2, 1, 1, UnitDomain.Land, MapScale.Planet, ["civilian", "engineer"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 5, credits: 6), archetypeId: "engineer", modelKey: "road_builder", emblemKey: "ENG"),
        new("unit.scout", UnitKind.Scout, null, null, "enum.unit.Scout", 100, 6, 4, 3, 3, UnitDomain.Land, MapScale.Planet, ["recon", "scout", "land"], actionPoints: 2, recruitmentCost: new ResourceYield(food: 2, materials: 3, credits: 6), archetypeId: "scout", modelKey: "scout", emblemKey: "SCT"),
        new("unit.explorer_ship", UnitKind.ExplorerShip, null, null, "enum.unit.ExplorerShip", 100, 6, 3, 5, 5, UnitDomain.Naval, MapScale.Planet, ["naval", "recon", "maritime"], actionPoints: 2, recruitmentCost: new ResourceYield(food: 2, materials: 8, credits: 10), archetypeId: "explorer_ship", modelKey: "explorer_ship", emblemKey: "EXP"),
        new("unit.envoy", UnitKind.Envoy, null, null, "enum.unit.Envoy", 100, 5, 3, 2, 2, UnitDomain.Land, MapScale.Planet, ["civilian", "diplomacy", "trade"], actionPoints: 2, recruitmentCost: new ResourceYield(food: 4, materials: 2, credits: 14), archetypeId: "envoy", modelKey: "envoy", emblemKey: "ENV"),
        new("unit.recon_airship", UnitKind.ReconAirship, null, null, "enum.unit.ReconAirship", 100, 7, 5, 4, 4, UnitDomain.Air, MapScale.Planet, ["air", "recon", "overflight"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 8, energy: 4, credits: 14), archetypeId: "recon_airship", modelKey: "recon_airship", emblemKey: "AIR"),
        new("unit.turkey.tcg_anadolu", null, "turkey", "tcg_anadolu", "toolbox.figure.TcgAnadolu", 100, 5, 3, 14, 14, UnitDomain.Naval, MapScale.Planet, ["military", "turkey", "naval", "carrier", "showcase"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 12, energy: 4, credits: 20), archetypeId: "drone_carrier", modelKey: "showcase.tcg_anadolu", emblemKey: "LHD"),
        new("unit.turkey.altay_mbt", UnitKind.Warrior, "turkey", "altay_mbt", "toolbox.figure.AltayMbt", 100, 5, 2, 16, 14, UnitDomain.Land, MapScale.Planet, ["military", "turkey", "land", "armor", "showcase"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 10, energy: 2, credits: 16), archetypeId: "main_battle_tank", modelKey: "showcase.altay_mbt", emblemKey: "MBT"),
        new("unit.turkey.tai_kaan", null, "turkey", "tai_kaan", "toolbox.figure.TaiKaan", 100, 8, 4, 18, 12, UnitDomain.Air, MapScale.Planet, ["military", "turkey", "air", "stealth", "showcase"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 10, energy: 6, credits: 24), archetypeId: "stealth_fighter", modelKey: "showcase.tai_kaan", emblemKey: "KAA"),
        new("unit.turkey.bayraktar_ucav", null, "turkey", "bayraktar_ucav", "toolbox.figure.BayraktarUcav", 100, 6, 4, 12, 6, UnitDomain.Air, MapScale.Planet, ["military", "turkey", "air", "uav", "showcase"], actionPoints: 2, recruitmentCost: new ResourceYield(materials: 6, energy: 3, credits: 14), archetypeId: "ucav_drone", modelKey: "showcase.bayraktar_ucav", emblemKey: "TB3"),
        new("unit.space_probe", null, null, null, "enum.space_unit.SpaceProbe", 100, 6, 2, 0, 2, UnitDomain.Space, MapScale.StarSystem, ["space", "recon"], spaceUnitType: SpaceUnitKind.SpaceProbe, actionPoints: 1, recruitmentCost: SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost, archetypeId: "space_probe", modelKey: "space_probe", emblemKey: "PRB"),
        new("unit.colony_ship", null, null, null, "enum.space_unit.ColonyShip", 100, 4, 1, 0, 4, UnitDomain.Space, MapScale.StarSystem, ["space", "colony"], spaceUnitType: SpaceUnitKind.ColonyShip, actionPoints: 1, recruitmentCost: SpaceUnitCostsAndSpecs.ColonyShipLaunchCost, archetypeId: "colony_ship", modelKey: "colony_ship", emblemKey: "COL"),
        new("unit.freighter", null, null, null, "enum.space_unit.Freighter", 100, 5, 1, 0, 4, UnitDomain.Space, MapScale.StarSystem, ["space", "logistics"], spaceUnitType: SpaceUnitKind.Freighter, actionPoints: 1, recruitmentCost: SpaceUnitCostsAndSpecs.FreighterLaunchCost, archetypeId: "freighter", modelKey: "freighter", emblemKey: "FRT"),
        new("unit.sensor_buoy", null, null, null, "enum.space_unit.SensorBuoy", 100, 2, 4, 0, 3, UnitDomain.Space, MapScale.StarSystem, ["space", "sensor", "recon"], spaceUnitType: SpaceUnitKind.SensorBuoy, actionPoints: 1, recruitmentCost: SpaceUnitCostsAndSpecs.SensorBuoyLaunchCost, archetypeId: "sensor_buoy", modelKey: "sensor_buoy", emblemKey: "BUY"),
        new("unit.mining_vessel", null, null, null, "enum.space_unit.MiningVessel", 100, 4, 2, 0, 4, UnitDomain.Space, MapScale.StarSystem, ["space", "mining", "industry"], spaceUnitType: SpaceUnitKind.MiningVessel, actionPoints: 1, recruitmentCost: SpaceUnitCostsAndSpecs.MiningVesselLaunchCost, archetypeId: "mining_vessel", modelKey: "mining_vessel", emblemKey: "MIN"),
    ];

    private static SiteDefinition[] CreateDefaultSites() =>
    [
        new("site.outpost", SpecializedSiteKind.Outpost, "enum.site.Outpost", 4, 0, new ResourceYield(food: 1, materials: 1, credits: 1), null, ["settlement", "frontier"], new ResourceYield(food: 2, materials: 4, credits: 6), 1, 2, 2, 0, false, false),
        new("site.small_city", SpecializedSiteKind.SmallCity, "enum.site.SmallCity", 8, 0, new ResourceYield(food: 3, materials: 2, energy: 2, credits: 4), null, ["settlement", "urban"], new ResourceYield(food: 4, materials: 8, energy: 2, credits: 12), 1, 3, 4, 0, false, false),
        new("site.large_city", SpecializedSiteKind.LargeCity, "enum.site.LargeCity", 14, 0, new ResourceYield(food: 5, materials: 4, energy: 4, credits: 8), null, ["settlement", "metropolis"], new ResourceYield(food: 6, materials: 14, energy: 6, credits: 22), 2, 4, 8, 0, false, false),
        new("site.border_post", SpecializedSiteKind.BorderPost, "enum.site.BorderPost", 5, 0, new ResourceYield(credits: 1), null, ["border", "defense", "tariff"], new ResourceYield(materials: 5, credits: 8), 0, 3, 6, 3, false, false),
        new("site.industrial_district", SpecializedSiteKind.IndustrialDistrict, "enum.site.IndustrialDistrict", 6, 0, new ResourceYield(materials: 5, energy: 3), null, ["economy", "production"], new ResourceYield(materials: 6, energy: 2, credits: 10), 1, 2, 2, 0, false, false),
        new("site.secret_research_facility", SpecializedSiteKind.SecretResearchFacility, "enum.site.SecretResearchFacility", 8, 0, new ResourceYield(energy: 2, credits: 4, exotics: 1), null, ["classified", "research", "exotics"], new ResourceYield(materials: 8, energy: 4, credits: 18), 0, 2, 5, 0, true, true),
        new("site.intelligence_headquarters", SpecializedSiteKind.IntelligenceHeadquarters, "enum.site.IntelligenceHeadquarters", 6, 0, new ResourceYield(energy: 1, credits: 3), null, ["security", "counter_intel"], new ResourceYield(materials: 6, energy: 3, credits: 16), 0, 5, 4, 0, false, true),
        new("site.military_zone", SpecializedSiteKind.MilitaryZone, "enum.site.MilitaryZone", 7, 2, new ResourceYield(materials: 1), null, ["military", "fortress"], new ResourceYield(materials: 7, energy: 2, credits: 12), 0, 3, 10, 0, false, true),
    ];

    private static TechDefinition[] CreateDefaultTechs() =>
    [
        new(DefaultProgressionCatalog.FireNodeId, "tech.fire", ProgressionEra.Ancient, 5, [], [], [], ["ancient", "survival", "light"], researchTurns: 5),
        new(DefaultProgressionCatalog.AgricultureNodeId, "tech.agriculture", ProgressionEra.Ancient, 8, [DefaultProgressionCatalog.FireNodeId], [], [], ["ancient", "economy"]),
        new(DefaultProgressionCatalog.CartographyNodeId, "tech.cartography", ProgressionEra.Ancient, 10, [DefaultProgressionCatalog.FireNodeId], [], [], ["ancient", "exploration"]),
        new(DefaultProgressionCatalog.WritingNodeId, "tech.writing", ProgressionEra.Ancient, 12, [DefaultProgressionCatalog.AgricultureNodeId], [], [], ["ancient", "civic"]),
        new(DefaultProgressionCatalog.BronzeWorkingNodeId, "tech.bronze_working", ProgressionEra.Ancient, 14, [DefaultProgressionCatalog.AgricultureNodeId], [], [], ["ancient", "metallurgy"]),
        new(DefaultProgressionCatalog.AstronomyNodeId, "tech.astronomy", ProgressionEra.Ancient, 18, [DefaultProgressionCatalog.WritingNodeId, DefaultProgressionCatalog.CartographyNodeId], [], [], ["ancient", "science"]),
        new(DefaultProgressionCatalog.OrbitalMechanicsNodeId, "tech.orbital_mechanics", ProgressionEra.Space, 26, [DefaultProgressionCatalog.AstronomyNodeId], [], [], ["space", "orbital"]),
        new(DefaultProgressionCatalog.SpaceportEngineeringNodeId, "tech.spaceport_engineering", ProgressionEra.Space, 34, [DefaultProgressionCatalog.OrbitalMechanicsNodeId, DefaultProgressionCatalog.BronzeWorkingNodeId], [], [], ["space", "infrastructure"]),
        new(DefaultProgressionCatalog.FusionPropulsionNodeId, "tech.fusion_propulsion", ProgressionEra.Space, 42, [DefaultProgressionCatalog.SpaceportEngineeringNodeId], [], [], ["space", "propulsion"]),
        new(DefaultProgressionCatalog.DecentralizedMeshNetworksNodeId, "tech.decentralized_mesh_networks", ProgressionEra.Space, 36, [DefaultProgressionCatalog.OrbitalMechanicsNodeId], [], [], ["space", "telemetry"]),
        new(DefaultProgressionCatalog.AutomatedSurveillanceGridNodeId, "tech.automated_surveillance_grid", ProgressionEra.Space, 36, [DefaultProgressionCatalog.OrbitalMechanicsNodeId], [], [], ["space", "security"]),
        new(DefaultProgressionCatalog.OrbitalTradeNetworkNodeId, "tech.orbital_trade_network", ProgressionEra.Space, 40, [DefaultProgressionCatalog.SpaceportEngineeringNodeId], [], [], ["space", "trade"]),
        new(DefaultProgressionCatalog.ColonyShipsNodeId, "tech.colony_ships", ProgressionEra.Space, 52, [DefaultProgressionCatalog.FusionPropulsionNodeId], [], [], ["space", "colonization"]),
        new(DefaultProgressionCatalog.JumpGatePhysicsNodeId, "tech.jump_gate_physics", ProgressionEra.Space, 70, [DefaultProgressionCatalog.ColonyShipsNodeId], [], [], ["space", "interstellar"]),
    ];

    private static PlanetArchetypeDefinition[] CreateDefaultPlanetArchetypes() =>
    [
        new(
            "planet.earth_like",
            PlanetKind.EarthLike,
            "enum.planet_kind.EarthLike",
            256,
            128,
            true,
            true,
            [
                "biome.ocean", "biome.coast", "biome.grassland", "biome.forest", "biome.hills",
                "biome.mountain", "biome.plains", "biome.desert", "biome.desert_dunes", "biome.oasis",
                "biome.jungle", "biome.marsh", "biome.tundra", "biome.snow", "biome.glacier",
                "biome.volcano", "biome.coral_reef",
            ],
            ["terrestrial", "biosphere", "oceanic"],
            PlanetBodyKind.Terrestrial),
        new(
            "planet.arid_mars",
            PlanetKind.AridMars,
            "enum.planet_kind.AridMars",
            160,
            128,
            true,
            true,
            [
                "biome.ocean", "biome.coast", "biome.desert", "biome.desert_dunes", "biome.hills",
                "biome.mountain", "biome.volcano", "biome.tundra", "biome.snow", "biome.glacier",
                "biome.grassland", "biome.plains",
            ],
            ["arid", "frontier"],
            PlanetBodyKind.DesertWorld),
        new(
            "planet.ice_world",
            PlanetKind.IceWorld,
            "enum.planet_kind.IceWorld",
            160,
            128,
            true,
            true,
            ["biome.snow", "biome.glacier", "biome.tundra", "biome.hills", "biome.mountain", "biome.ocean", "biome.coast"],
            ["cryogenic", "polar"],
            PlanetBodyKind.IceWorld),
        new(
            "planet.volcanic_toxic",
            PlanetKind.VolcanicToxic,
            "enum.planet_kind.VolcanicToxic",
            160,
            128,
            true,
            true,
            ["biome.ocean", "biome.coast", "biome.volcano", "biome.mountain", "biome.hills", "biome.desert", "biome.desert_dunes", "biome.marsh"],
            ["volcanic", "hazardous"],
            PlanetBodyKind.Volcanic),
        new(
            "planet.mars",
            PlanetKind.Mars,
            "enum.planet_kind.Mars",
            160,
            128,
            true,
            false,
            ["biome.desert", "biome.desert_dunes", "biome.hills", "biome.mountain", "biome.volcano", "biome.snow", "biome.glacier"],
            ["sol", "mars", "arid"],
            PlanetBodyKind.DesertWorld),
        new(
            "planet.lunar_moon",
            PlanetKind.AridMars,
            "enum.body_kind.Moon",
            160,
            128,
            false,
            false,
            ["biome.desert", "biome.desert_dunes", "biome.hills", "biome.mountain"],
            ["airless", "moon", "regolith"],
            PlanetBodyKind.Moon),
        new(
            "planet.barren_rock",
            PlanetKind.VolcanicToxic,
            "enum.body_kind.Barren",
            160,
            128,
            false,
            true,
            ["biome.ocean", "biome.coast", "biome.desert", "biome.hills", "biome.mountain"],
            ["airless", "barren"],
            PlanetBodyKind.Barren),
        new(
            "planet.lava_world",
            PlanetKind.VolcanicToxic,
            "enum.planet_archetype.lava_world",
            160,
            128,
            true,
            true,
            ["biome.ocean", "biome.coast", "biome.volcano", "biome.mountain", "biome.hills", "biome.desert", "biome.desert_dunes"],
            ["volcanic", "lava", "exotic", "hazardous"],
            PlanetBodyKind.Volcanic),
        new(
            "planet.ocean_world",
            PlanetKind.EarthLike,
            "enum.planet_archetype.ocean_world",
            160,
            128,
            true,
            true,
            [
                "biome.ocean", "biome.coast", "biome.coral_reef", "biome.grassland", "biome.jungle",
                "biome.forest", "biome.hills", "biome.mountain", "biome.volcano", "biome.marsh",
                "biome.snow", "biome.glacier",
            ],
            ["oceanic", "archipelago", "exotic", "biosphere"],
            PlanetBodyKind.Terrestrial),
        new(
            "planet.crystal_world",
            PlanetKind.AridMars,
            "enum.planet_archetype.crystal_world",
            160,
            128,
            true,
            false,
            ["biome.desert", "biome.desert_dunes", "biome.hills", "biome.mountain", "biome.oasis", "biome.volcano", "biome.tundra"],
            ["arid", "crystal", "sulfur", "exotic"],
            PlanetBodyKind.DesertWorld),
        new(
            "planet.bio_alien_world",
            PlanetKind.EarthLike,
            "enum.planet_archetype.bio_alien_world",
            160,
            128,
            true,
            true,
            [
                "biome.ocean", "biome.coast", "biome.coral_reef", "biome.jungle", "biome.marsh",
                "biome.forest", "biome.grassland", "biome.hills", "biome.mountain", "biome.oasis",
            ],
            ["biosphere", "bioluminescent", "alien", "exotic"],
            PlanetBodyKind.Terrestrial),
        new(
            "planet.gas_giant",
            PlanetKind.AridMars,
            "enum.planet_archetype.gas_giant",
            160,
            128,
            true,
            false,
            ["biome.desert", "biome.desert_dunes", "biome.hills", "biome.mountain", "biome.volcano", "biome.plains"],
            ["gas_giant", "banded", "storm", "exotic"],
            PlanetBodyKind.GasGiant),
        new(
            "planet.ringed_ice_giant",
            PlanetKind.IceWorld,
            "enum.planet_archetype.ringed_ice_giant",
            160,
            128,
            true,
            false,
            ["biome.snow", "biome.glacier", "biome.tundra", "biome.hills", "biome.mountain", "biome.plains"],
            ["ice_giant", "ringed", "cryogenic", "exotic"],
            PlanetBodyKind.GasGiant),
        new(
            "planet.ice_moon",
            PlanetKind.IceWorld,
            "enum.planet_archetype.ice_moon",
            160,
            128,
            false,
            false,
            ["biome.snow", "biome.glacier", "biome.tundra", "biome.hills"],
            ["airless", "moon", "cryogenic", "europa", "exotic"],
            PlanetBodyKind.Moon),
        new(
            "planet.volcanic_moon",
            PlanetKind.VolcanicToxic,
            "enum.planet_archetype.volcanic_moon",
            160,
            128,
            false,
            true,
            ["biome.ocean", "biome.coast", "biome.volcano", "biome.mountain", "biome.hills", "biome.desert", "biome.desert_dunes"],
            ["airless", "moon", "volcanic", "io", "exotic"],
            PlanetBodyKind.Moon),
        new(
            "planet.basalt_moon",
            PlanetKind.AridMars,
            "enum.planet_archetype.basalt_moon",
            160,
            128,
            false,
            false,
            ["biome.desert", "biome.desert_dunes", "biome.hills", "biome.mountain"],
            ["airless", "moon", "basalt", "crater", "exotic"],
            PlanetBodyKind.Moon),
        new(
            "planet.desert_moon",
            PlanetKind.AridMars,
            "enum.planet_archetype.desert_moon",
            160,
            128,
            false,
            false,
            ["biome.desert", "biome.desert_dunes", "biome.hills", "biome.oasis"],
            ["airless", "moon", "arid", "rust", "exotic"],
            PlanetBodyKind.Moon),
        new(
            "planet.cryo_world",
            PlanetKind.IceWorld,
            "enum.planet_archetype.cryo_world",
            160,
            128,
            true,
            true,
            ["biome.snow", "biome.glacier", "biome.tundra", "biome.hills", "biome.mountain", "biome.ocean", "biome.coast"],
            ["cryogenic", "polar", "exotic"],
            PlanetBodyKind.IceWorld),
    ];

    internal static CityBuildingDefinition[] CreateDefaultCityBuildings() =>
    [
        new("city.granary", CityLandmarkKind.Granary, "enum.city_landmark.Granary", new ResourceYield(materials: 4, credits: 8), buildTurns: 2, new ResourceYield(food: 3), populationBonus: 100, defenseBonus: 0, tags: ["food", "growth"]),
        new("city.marketplace", CityLandmarkKind.Marketplace, "enum.city_landmark.Marketplace", new ResourceYield(materials: 4, credits: 10), buildTurns: 2, new ResourceYield(credits: 4), populationBonus: 0, defenseBonus: 0, tags: ["commerce", "credits"]),
        new("city.workshop", CityLandmarkKind.Workshop, "enum.city_landmark.Workshop", new ResourceYield(materials: 5, credits: 8), buildTurns: 2, new ResourceYield(materials: 3), populationBonus: 0, defenseBonus: 0, tags: ["industry", "production"]),
        new("city.library", CityLandmarkKind.Library, "enum.city_landmark.Library", new ResourceYield(materials: 4, credits: 12), buildTurns: 2, new ResourceYield(credits: 3), populationBonus: 0, defenseBonus: 0, tags: ["science", "culture"]),
        new("city.barracks", CityLandmarkKind.Barracks, "enum.city_landmark.Barracks", new ResourceYield(materials: 6, credits: 12), buildTurns: 3, new ResourceYield(materials: 2, credits: 1), populationBonus: 0, defenseBonus: 3, tags: ["military", "garrison"]),
        new("city.city_wall", CityLandmarkKind.CityWall, "enum.city_landmark.CityWall", new ResourceYield(materials: 8, credits: 10), buildTurns: 3, new ResourceYield(materials: 1, credits: 1), populationBonus: 0, defenseBonus: 5, tags: ["defense", "fortification"]),
        new("city.university", CityLandmarkKind.University, "enum.city_landmark.University", new ResourceYield(materials: 6, energy: 2, credits: 16), buildTurns: 4, new ResourceYield(credits: 5), populationBonus: 0, defenseBonus: 0, tags: ["science", "education"]),
        new("city.power_plant", CityLandmarkKind.PowerPlant, "enum.city_landmark.PowerPlant", new ResourceYield(materials: 8, credits: 14), buildTurns: 4, new ResourceYield(energy: 4), populationBonus: 0, defenseBonus: 0, tags: ["energy", "industry"]),
        new("city.spaceport", CityLandmarkKind.Spaceport, "enum.city_landmark.Spaceport", new ResourceYield(materials: 12, energy: 6, credits: 24), buildTurns: 5, new ResourceYield(energy: 2, credits: 3), populationBonus: 0, defenseBonus: 0, tags: ["space", "orbital"]),
    ];
}
