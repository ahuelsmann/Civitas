using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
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
using NUnit.Framework;

namespace Civitas.Core.Tests.Catalogs;

[TestFixture]
internal sealed class GameContentCatalogValidatorTests
{
    private static readonly string[] ExpectedCustomErrors = ["err1", "err2"];
    private static readonly string[] ExpectedSingleError = ["Custom fail"];
    [Test]
    public void ValidateReturnsEmptyForDefaultAndBoundaryValidValues()
    {
        var validBoundary = new GameContentCatalog(
            [
                new BiomeDefinition("b.pass", TerrainKind.Grassland, "k.pass", 1, 0, 0, 0, 0, true, ["tag1"]),
                new BiomeDefinition("b.impass", TerrainKind.Ocean, "k.impass", 0, 0, 0, 0, 0, false),
            ],
            [
                new UnitDefinition("u.min", UnitKind.Settler, null, null, "k.u", 1, 1, 0, 0, 0, UnitDomain.Land, MapScale.Planet, actionPoints: 1),
            ],
            [
                new SiteDefinition("s.min", SpecializedSiteKind.Outpost, "k.s", 0, 0, ResourceYield.Zero, unlockTechId: "t.root", workedTileRadius: 0, visionRadius: 0, defenseBonus: 0, borderTariffBonus: 0),
            ],
            [
                new TechDefinition("t.root", "k.t1", ProgressionEra.Ancient, 0),
                new TechDefinition("t.left", "k.t2", ProgressionEra.Ancient, 5, ["t.root"]),
                new TechDefinition("t.right", "k.t3", ProgressionEra.Ancient, 5, ["t.root"]),
                new TechDefinition("t.diamond", "k.t4", ProgressionEra.Space, 10, ["t.left", "t.right"], ["u.min"], ["s.min"]),
            ],
            [
                new PlanetArchetypeDefinition("p.min", PlanetKind.EarthLike, "k.p", 2, 2, false, false, ["b.pass"]),
                new PlanetArchetypeDefinition("p.max", PlanetKind.Mars, "k.pm", HexMapDimensions.MaxDimension, 256, false, false, ["b.pass"]),
            ]);

        Assert.That(GameContentCatalogValidator.Validate(GameContentCatalog.Default), Is.Empty);
        Assert.That(GameContentCatalogValidator.Validate(validBoundary), Is.Empty);
        Assert.DoesNotThrow(() => GameContentCatalogValidator.ValidateAndThrow(validBoundary));
    }

    [Test]
    public void ValidateRejectsNullCatalogAndNullCollectionsOrNullEntries()
    {
        Assert.Throws<ArgumentNullException>(() => GameContentCatalogValidator.Validate(null!));
        Assert.Throws<ArgumentNullException>(() => GameContentCatalogValidator.ValidateAndThrow(null!));

        var nullCollections = new FakeCatalog(null!, null!, null!, null!, null!);
        IReadOnlyList<string> collectionErrors = GameContentCatalogValidator.Validate(nullCollections);
        Assert.That(collectionErrors, Has.Count.EqualTo(5));

        var nullEntries = new FakeCatalog(
            [null!],
            [null!],
            [null!],
            [null!],
            [null!]);
        IReadOnlyList<string> entryErrors = GameContentCatalogValidator.Validate(nullEntries);
        Assert.That(entryErrors, Has.Count.EqualTo(5));
    }

    [Test]
    public void ValidateRejectsDuplicateAndEmptyIdsAndDisplayKeys()
    {
        var invalid = new FakeCatalog(
            [
                new BiomeDefinition("", TerrainKind.Grassland, " ", 1, 0, 0, 0, 0, true, [""]),
                new BiomeDefinition("b1", TerrainKind.Grassland, "k", 1, 0, 0, 0, 0, true),
                new BiomeDefinition("b1", TerrainKind.Plains, "k", 1, 0, 0, 0, 0, true),
            ],
            [
                new UnitDefinition(" ", UnitKind.Warrior, " ", " ", "", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet, [" "], archetypeId: " ", modelKey: " ", emblemKey: " "),
                new UnitDefinition("u1", UnitKind.Warrior, "turkey", "v1", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet),
                new UnitDefinition("u1", UnitKind.Warrior, "turkey", "v1", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet),
                new UnitDefinition("u2", UnitKind.Warrior, "TURKEY", "V1", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet),
                new UnitDefinition("u3", UnitKind.Warrior, "turkey", "v1", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet, archetypeId: "stealth_fighter"),
                new UnitDefinition("u4", UnitKind.Warrior, "turkey", "v1", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet, archetypeId: "ucav_drone"),
                new UnitDefinition("u5", UnitKind.Warrior, "north:west", "standard", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet, archetypeId: "armor"),
                new UnitDefinition("u6", UnitKind.Warrior, "north", "west:standard", "k", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet, archetypeId: "armor"),
            ],
            [
                new SiteDefinition("", SpecializedSiteKind.Outpost, "", 1, 0, ResourceYield.Zero, unlockTechId: " ", tags: [""]),
                new SiteDefinition("s1", SpecializedSiteKind.Outpost, "k", 1, 0, ResourceYield.Zero),
                new SiteDefinition("s1", SpecializedSiteKind.SmallCity, "k", 1, 0, ResourceYield.Zero),
            ],
            [
                new TechDefinition("", "", ProgressionEra.Ancient, 10, tags: [" "]),
                new TechDefinition("t1", "k", ProgressionEra.Ancient, 10),
                new TechDefinition("t1", "k", ProgressionEra.Ancient, 10),
            ],
            [
                new PlanetArchetypeDefinition("", PlanetKind.EarthLike, "", 10, 10, true, true, [], [" "]),
                new PlanetArchetypeDefinition("p1", PlanetKind.EarthLike, "k", 10, 10, true, true, ["b1"]),
                new PlanetArchetypeDefinition("p1", PlanetKind.Mars, "k", 10, 10, true, true, ["b1"]),
            ]);

        GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(
            () => GameContentCatalogValidator.ValidateAndThrow(invalid))!;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ex.Errors, Has.Some.Contains("Duplicate Biome Id 'b1'"));
            Assert.That(ex.Errors, Has.Some.Contains("Duplicate Unit Id 'u1'"));
            Assert.That(ex.Errors, Has.Some.Contains("Duplicate civilization unit variant"));
            Assert.That(ex.Errors, Has.Some.Contains("Duplicate Site Id 's1'"));
            Assert.That(ex.Errors, Has.Some.Contains("Duplicate Tech Id 't1'"));
            Assert.That(ex.Errors, Has.Some.Contains("Duplicate PlanetArchetype Id 'p1'"));
            Assert.That(ex.Errors, Has.Some.Contains("empty or whitespace Id"));
            Assert.That(ex.Errors, Has.Some.Contains("empty or whitespace DisplayNameKey"));
            Assert.That(ex.Errors, Has.Some.Contains("UnlockTechId must be null"));
            Assert.That(ex.Errors, Has.Some.Contains("at least one AllowedBiomeId"));
            Assert.That(ex.Errors, Has.Some.Contains("empty or whitespace tag"));
            Assert.That(ex.Errors, Has.Some.Contains("ArchetypeId must be null"));
            Assert.That(ex.Errors, Has.Some.Contains("ModelKey must be null"));
            Assert.That(ex.Errors, Has.Some.Contains("EmblemKey must be null"));
        }
    }

    [Test]
    public void ValidateRejectsNegativeStatsInvalidEnumsAndBrokenReferences()
    {
        var invalid = new FakeCatalog(
            [
                new BiomeDefinition("b.neg", (TerrainKind)999, "k", -1, -1, -1, -1, -1, true),
                new BiomeDefinition("b.zero_mp", TerrainKind.Grassland, "k", 0, 0, 0, 0, 0, true),
            ],
            [
                new UnitDefinition("u.neg", (UnitKind)999, null, null, "k", 0, 0, -1, -1, -1, (UnitDomain)999, (MapScale)999, spaceUnitType: (SpaceUnitKind)999, actionPoints: 0),
            ],
            [
                new SiteDefinition("s.neg", (SpecializedSiteKind)999, "k", -1, -1, ResourceYield.Zero, unlockTechId: "t.missing", workedTileRadius: -1, visionRadius: -1, defenseBonus: -1, borderTariffBonus: -1),
            ],
            [
                new TechDefinition("t.bad", "k", (ProgressionEra)999, -1, ["", "t.bad", "t.unknown"], ["", "u.missing"], ["", "s.missing"]),
            ],
            [
                new PlanetArchetypeDefinition("p.bad", (PlanetKind)999, "k", 0, 0, true, true, ["", "b.missing"], bodyKind: (PlanetBodyKind)999),
            ]);

        IReadOnlyList<string> errors = GameContentCatalogValidator.Validate(invalid);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(errors, Has.Some.Contains("undefined TerrainType"));
            Assert.That(errors, Has.Some.Contains("negative MovementCost"));
            Assert.That(errors, Has.Some.Contains("Passable biome 'b.zero_mp' must have MovementCost >= 1"));
            Assert.That(errors, Has.Some.Contains("negative BaseFood"));
            Assert.That(errors, Has.Some.Contains("negative BaseMaterials"));
            Assert.That(errors, Has.Some.Contains("negative BaseEnergy"));
            Assert.That(errors, Has.Some.Contains("negative BaseCredits"));
            Assert.That(errors, Has.Some.Contains("undefined UnitType"));
            Assert.That(errors, Has.Some.Contains("undefined SpaceUnitType"));
            Assert.That(errors, Has.Some.Contains("undefined Domain"));
            Assert.That(errors, Has.Some.Contains("undefined Layer"));
            Assert.That(errors, Has.Some.Contains("MaxHealth >= 1"));
            Assert.That(errors, Has.Some.Contains("MovementPoints >= 1"));
            Assert.That(errors, Has.Some.Contains("ActionPoints >= 1"));
            Assert.That(errors, Has.Some.Contains("negative SightRange"));
            Assert.That(errors, Has.Some.Contains("negative AttackStrength"));
            Assert.That(errors, Has.Some.Contains("negative DefenseStrength"));
            Assert.That(errors, Has.Some.Contains("undefined SiteKind"));
            Assert.That(errors, Has.Some.Contains("negative BuildCostMaterials"));
            Assert.That(errors, Has.Some.Contains("negative MaintenanceCredits"));
            Assert.That(errors, Has.Some.Contains("unknown UnlockTechId 't.missing'"));
            Assert.That(errors, Has.Some.Contains("undefined Era"));
            Assert.That(errors, Has.Some.Contains("negative ResearchCost"));
            Assert.That(errors, Has.Some.Contains("cannot reference itself"));
            Assert.That(errors, Has.Some.Contains("unknown ID 't.unknown'"));
            Assert.That(errors, Has.Some.Contains("unknown ID 'u.missing'"));
            Assert.That(errors, Has.Some.Contains("unknown ID 's.missing'"));
            Assert.That(errors, Has.Some.Contains("undefined PlanetType"));
            Assert.That(errors, Has.Some.Contains("undefined BodyKind"));
            Assert.That(errors, Has.Some.Contains("DefaultWidth in [2, 16384]"));
            Assert.That(errors, Has.Some.Contains("DefaultHeight in [2, 16384]"));
            Assert.That(errors, Has.Some.Contains("unknown ID 'b.missing'"));
        }
    }

    [Test]
    public void ValidateRejectsCyclicTechPrerequisites()
    {
        var cyclicTechs = new TechDefinition[]
        {
            new("tech.a", "k.a", ProgressionEra.Ancient, 10, ["tech.c"]),
            new("tech.b", "k.b", ProgressionEra.Ancient, 10, ["tech.a"]),
            new("tech.c", "k.c", ProgressionEra.Ancient, 10, ["tech.b"]),
        };

        GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(
            () => new GameContentCatalog(
                [new BiomeDefinition("b1", TerrainKind.Grassland, "k", 1, 1, 0, 0, 0, true)],
                [],
                [],
                cyclicTechs,
                [new PlanetArchetypeDefinition("p1", PlanetKind.EarthLike, "k", 10, 10, true, true, ["b1"])]))!;

        Assert.That(ex.Errors, Has.Some.Contains("Cyclic technology prerequisite"));
    }

    [Test]
    public void ValidateRejectsCrossTreeCycleThroughMergedLawPrerequisites()
    {
        var techs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int writingIdx = techs.FindIndex(static t => t.Id == DefaultProgressionCatalog.WritingNodeId);
        int orbitalIdx = techs.FindIndex(static t => t.Id == DefaultProgressionCatalog.OrbitalTradeNetworkNodeId);
        TechDefinition origWriting = techs[writingIdx];
        TechDefinition origOrbital = techs[orbitalIdx];
        techs[writingIdx] = new TechDefinition(
            origWriting.Id,
            origWriting.DisplayNameKey,
            origWriting.Era,
            origWriting.ResearchCost,
            [DefaultProgressionCatalog.OrbitalTradeNetworkNodeId],
            origWriting.UnlocksUnitIds,
            origWriting.UnlocksSiteIds,
            origWriting.Tags);
        techs[orbitalIdx] = new TechDefinition(
            origOrbital.Id,
            origOrbital.DisplayNameKey,
            origOrbital.Era,
            origOrbital.ResearchCost,
            [],
            origOrbital.UnlocksUnitIds,
            origOrbital.UnlocksSiteIds,
            origOrbital.Tags);

        GameContentCatalogValidationException ex = Assert.Throws<GameContentCatalogValidationException>(
            () => new GameContentCatalog(
                GameContentCatalog.Default.Biomes,
                GameContentCatalog.Default.Units,
                GameContentCatalog.Default.Sites,
                techs,
                GameContentCatalog.Default.PlanetArchetypes))!;

        Assert.That(ex.Errors, Has.Some.Contains("Cyclic technology prerequisite"));
    }

    [Test]
    public void ValidateRejectsContradictoryExclusivePrerequisitesAndNonTechIdCollisions()
    {
        var contradictoryTechs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int orbitalIdx = contradictoryTechs.FindIndex(static t => t.Id == DefaultProgressionCatalog.OrbitalTradeNetworkNodeId);
        TechDefinition origOrbital = contradictoryTechs[orbitalIdx];
        contradictoryTechs[orbitalIdx] = new TechDefinition(
            origOrbital.Id,
            origOrbital.DisplayNameKey,
            origOrbital.Era,
            origOrbital.ResearchCost,
            [DefaultProgressionCatalog.SpaceportEngineeringNodeId, DefaultProgressionCatalog.AutomatedSurveillanceGridNodeId],
            origOrbital.UnlocksUnitIds,
            origOrbital.UnlocksSiteIds,
            origOrbital.Tags);

        GameContentCatalogValidationException contradictoryEx = Assert.Throws<GameContentCatalogValidationException>(
            () => new GameContentCatalog(
                GameContentCatalog.Default.Biomes,
                GameContentCatalog.Default.Units,
                GameContentCatalog.Default.Sites,
                contradictoryTechs,
                GameContentCatalog.Default.PlanetArchetypes))!;
        Assert.That(contradictoryEx.Errors, Has.Some.Contains("constraint violated"));

        var collidingTechs = new List<TechDefinition>(GameContentCatalog.Default.Techs)
        {
            new(DefaultProgressionCatalog.FreeTradeCharterNodeId, "tech.collision", ProgressionEra.Space, 20),
        };
        GameContentCatalogValidationException collisionEx = Assert.Throws<GameContentCatalogValidationException>(
            () => new GameContentCatalog(
                GameContentCatalog.Default.Biomes,
                GameContentCatalog.Default.Units,
                GameContentCatalog.Default.Sites,
                collidingTechs,
                GameContentCatalog.Default.PlanetArchetypes))!;
        Assert.That(collisionEx.Errors, Has.Some.Contains("collides with built-in Law"));

        // Planet dimensions below HexMapDimensions.MinDimension (2) or above MaxDimension (16384), or with no passable biomes, fail closed.
        var badPlanets = new FakeCatalog(
            [
                new BiomeDefinition("b1", TerrainKind.Grassland, "k", 1, 1, 0, 0, 0, true),
                new BiomeDefinition("b.wall", TerrainKind.Mountain, "k.w", 0, 0, 0, 0, 0, false),
            ],
            [],
            [],
            [],
            [
                new PlanetArchetypeDefinition("p.tiny", PlanetKind.EarthLike, "k", 1, 10, true, true, ["b1"]),
                new PlanetArchetypeDefinition("p.huge", PlanetKind.Mars, "k", 10, HexMapDimensions.MaxDimension + 1, true, false, ["b1"]),
                new PlanetArchetypeDefinition("p.impass", PlanetKind.IceWorld, "k", 10, 10, true, false, ["b.wall"]),
            ]);
        IReadOnlyList<string> planetDimErrors = GameContentCatalogValidator.Validate(badPlanets);
        Assert.That(planetDimErrors, Has.Some.Contains("DefaultWidth in [2, 16384]"));
        Assert.That(planetDimErrors, Has.Some.Contains("DefaultHeight in [2, 16384]"));
        Assert.That(planetDimErrors, Has.Some.Contains("at least one passable biome"));

        // A planet whose first-allowed biome per TerrainKind is impassable (or overrides global passability with an impassable variant) fails closed.
        var shadowedTerrainCatalog = new FakeCatalog(
            [
                new BiomeDefinition("b.mtn", TerrainKind.Mountain, "k.m", 0, 0, 0, 0, 0, false),
                new BiomeDefinition("b.mtn_pass", TerrainKind.Mountain, "k.mp", 2, 0, 1, 0, 0, true),
                new BiomeDefinition("b.grass", TerrainKind.Grassland, "k.g", 1, 1, 0, 0, 0, true),
                new BiomeDefinition("b.grass_toxic", TerrainKind.Grassland, "k.gt", 0, 0, 0, 0, 0, false),
            ],
            [],
            [],
            [],
            [
                new PlanetArchetypeDefinition("p.shadowed", PlanetKind.Mars, "k", 10, 10, true, false, ["b.mtn", "b.mtn_pass"]),
                new PlanetArchetypeDefinition("p.impass_variant", PlanetKind.EarthLike, "k2", 10, 10, true, false, ["b.grass_toxic"]),
            ]);
        IReadOnlyList<string> shadowedErrors = GameContentCatalogValidator.Validate(shadowedTerrainCatalog);
        Assert.That(shadowedErrors, Has.Some.Contains("PlanetArchetype 'p.shadowed' must allow at least one passable biome."));
        Assert.That(shadowedErrors, Has.Some.Contains("PlanetArchetype 'p.impass_variant' must allow at least one passable biome."));

        var dryWaterOnly = new FakeCatalog(
            [new BiomeDefinition("b.water_pass", TerrainKind.Ocean, "k.wp", 1, 0, 0, 0, 0, true)],
            [],
            [],
            [],
            [new PlanetArchetypeDefinition("p.dry_water_only", PlanetKind.AridMars, "k.dw", 10, 10, false, false, ["b.water_pass"])]);
        Assert.That(GameContentCatalogValidator.Validate(dryWaterOnly), Has.Some.Contains("Dry planets require passable land."));

        // Shadowing every global land TerrainKind with an impassable first biome fails closed unless a GasGiant archetype exists.
        var impassableGlobalBiomes = new List<BiomeDefinition>();
        var passableAltIds = new List<string>();
        foreach (TerrainKind tk in Enum.GetValues<TerrainKind>())
        {
            if (tk.IsWaterTerrain())
            {
                impassableGlobalBiomes.Add(new BiomeDefinition($"b.impass.{tk}", tk, $"k.{tk}", 0, 0, 0, 0, 0, false));
                continue;
            }

            impassableGlobalBiomes.Add(new BiomeDefinition($"b.impass.{tk}", tk, $"k.{tk}", 0, 0, 0, 0, 0, false));
            string openId = $"b.open.{tk}";
            impassableGlobalBiomes.Add(new BiomeDefinition(openId, tk, $"k.open.{tk}", 1, 1, 0, 0, 0, true));
            passableAltIds.Add(openId);
        }

        // Shadowing every global land TerrainKind with an impassable first biome fails closed unless all generated planet/body pairs are covered.
        var fullShadowedPlanets = new List<PlanetArchetypeDefinition>
        {
            new("planet.earth_like", PlanetKind.EarthLike, "k.el", 10, 10, true, false, passableAltIds),
            new("planet.mars", PlanetKind.Mars, "k.ma", 10, 10, true, false, passableAltIds, bodyKind: PlanetBodyKind.DesertWorld),
            new("planet.arid_mars", PlanetKind.AridMars, "k.am", 10, 10, true, false, passableAltIds, bodyKind: PlanetBodyKind.DesertWorld),
            new("planet.ice_world", PlanetKind.IceWorld, "k.iw", 10, 10, true, false, passableAltIds, bodyKind: PlanetBodyKind.IceWorld),
            new("planet.volcanic_toxic", PlanetKind.VolcanicToxic, "k.vt", 10, 10, true, false, passableAltIds, bodyKind: PlanetBodyKind.Volcanic),
            new("planet.sol_gas_giant", PlanetKind.AridMars, "k.gg", 10, 10, true, false, passableAltIds, bodyKind: PlanetBodyKind.GasGiant),
            new("planet.lunar_moon", PlanetKind.AridMars, "k.lm", 10, 10, false, false, passableAltIds, bodyKind: PlanetBodyKind.Moon),
            new("planet.barren_rock", PlanetKind.AridMars, "k.br", 10, 10, false, false, passableAltIds, bodyKind: PlanetBodyKind.Barren),
        };
        Assert.That(
            GameContentCatalogValidator.Validate(new FakeCatalog(impassableGlobalBiomes, [], [], [], fullShadowedPlanets)),
            Is.Empty);

        // Omitting any required pair (e.g., IceWorld/IceWorld, GasGiant, Moon, Mars, Volcanic, Earth) fails closed with exact pair listed.
        foreach ((string omitId, string expectedMissing) in new[]
        {
            ("planet.sol_gas_giant", "AridMars/GasGiant"),
            ("planet.lunar_moon", "AridMars/Moon"),
            ("planet.earth_like", "EarthLike/Terrestrial"),
            ("planet.ice_world", "IceWorld/IceWorld"),
            ("planet.mars", "Mars/DesertWorld"),
            ("planet.volcanic_toxic", "VolcanicToxic/Volcanic"),
        })
        {
            var partialPlanets = fullShadowedPlanets.Where(p => p.Id != omitId).ToList();
            Assert.That(
                GameContentCatalogValidator.Validate(new FakeCatalog(impassableGlobalBiomes, [], [], [], partialPlanets)),
                Has.Some.Contains(expectedMissing));
        }

        // Reclassifying Moon to GasGiant leaves Moon un-archetyped and must also fail when global land is impassable.
        var reclassifiedMoonPlanets = fullShadowedPlanets
            .Select(p => p.Id == "planet.lunar_moon"
                ? new PlanetArchetypeDefinition(p.Id, p.PlanetType, p.DisplayNameKey, p.DefaultWidth, p.DefaultHeight, p.HasAtmosphere, p.HasOcean, p.AllowedBiomeIds, p.Tags, PlanetBodyKind.GasGiant)
                : p)
            .ToList();
        Assert.That(
            GameContentCatalogValidator.Validate(new FakeCatalog(impassableGlobalBiomes, [], [], [], reclassifiedMoonPlanets)),
            Has.Some.Contains("AridMars/Moon"));

        var badUnitLayers = new FakeCatalog(
            [new BiomeDefinition("b.pass", TerrainKind.Grassland, "k.p", 1, 0, 0, 0, 0, true)],
            [
                new UnitDefinition("u.space_warrior", UnitKind.Warrior, null, null, "k.sw", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.StarSystem),
                new UnitDefinition("u.land_probe", null, null, null, "k.lp", 100, 2, 1, 0, 0, UnitDomain.Space, MapScale.Planet, spaceUnitType: SpaceUnitKind.SpaceProbe),
                new UnitDefinition("u.city_probe", null, null, null, "k.cp", 100, 2, 1, 0, 0, UnitDomain.Space, MapScale.City, spaceUnitType: SpaceUnitKind.SpaceProbe),
                new UnitDefinition("u.custom_star", null, null, null, "k.cs", 100, 2, 1, 0, 0, UnitDomain.Air, MapScale.StarSystem),
                new UnitDefinition("u.custom_space_planet", null, null, null, "k.sp", 100, 2, 1, 0, 0, UnitDomain.Space, MapScale.Planet),
                new UnitDefinition("u.unanchored_land", null, null, null, "k.ul", 100, 2, 1, 1, 1, UnitDomain.Land, MapScale.Planet),
                new UnitDefinition("unit.space_probe", null, null, null, "enum.space_unit.SpaceProbe", 100, 6, 2, 0, 2, UnitDomain.Space, MapScale.StarSystem),
                new UnitDefinition("unit.colony_ship", null, "turkey", null, "enum.space_unit.ColonyShip", 100, 4, 1, 0, 4, UnitDomain.Space, MapScale.StarSystem, spaceUnitType: SpaceUnitKind.Freighter),
                new UnitDefinition("unit.freighter", null, null, null, "enum.space_unit.Freighter", 100, 5, 1, 0, 4, UnitDomain.Space, MapScale.Galaxy, spaceUnitType: SpaceUnitKind.Freighter),
            ],
            [
                new SiteDefinition("site.a", SpecializedSiteKind.Outpost, "k.sa", 4, 0, new Civitas.Core.Economy.ResourceYield(food: 1)),
                new SiteDefinition("site.b", SpecializedSiteKind.Outpost, "k.sb", 4, 0, new Civitas.Core.Economy.ResourceYield(food: 1)),
                new SiteDefinition("site.c", SpecializedSiteKind.BorderPost, "k.sc", 9, 0, new Civitas.Core.Economy.ResourceYield(credits: 1), buildCost: new Civitas.Core.Economy.ResourceYield(materials: 4)),
            ],
            [],
            [new PlanetArchetypeDefinition("p.ok", PlanetKind.EarthLike, "k.po", 10, 10, true, true, ["b.pass"])]);
        IReadOnlyList<string> unitLayerErrors = GameContentCatalogValidator.Validate(badUnitLayers);
        Assert.That(unitLayerErrors, Has.Some.Contains("must use Domain 'Land' and Layer 'Planet'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("must use Domain 'Space' and a space Layer"));
        Assert.That(unitLayerErrors, Has.Some.Contains("must use Domain 'Space'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("with Domain 'Space' must use Layer 'StarSystem' or 'Galaxy'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("must specify UnitType"));
        Assert.That(unitLayerErrors, Has.Some.Contains("SpaceUnitType 'SpaceProbe'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("SpaceUnitType 'ColonyShip'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("CivilizationId null"));
        Assert.That(unitLayerErrors, Has.Some.Contains("SpaceUnitType 'Freighter'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("Duplicate SiteKind 'Outpost'"));
        Assert.That(unitLayerErrors, Has.Some.Contains("mismatched BuildCostMaterials"));

        // Bounding total planet tiles and max tech node count prevents OOM / excessive graph traversal.
        var hugePlanet = new FakeCatalog(
            [new BiomeDefinition("b.pass", TerrainKind.Grassland, "k", 1, 0, 0, 0, 0, true)],
            [],
            [],
            [],
            [new PlanetArchetypeDefinition("p.huge_tiles", PlanetKind.Mars, "k", HexMapDimensions.MaxDimension, 257, false, false, ["b.pass"])]);
        Assert.That(GameContentCatalogValidator.Validate(hugePlanet), Has.Some.Contains("total tile count"));

        var tooManyTechs = new List<TechDefinition>(GameContentCatalogValidator.MaxTechCount + 1);
        for (int i = 0; i <= GameContentCatalogValidator.MaxTechCount; i++)
        {
            tooManyTechs.Add(new TechDefinition($"t.{i}", $"k.{i}", ProgressionEra.Ancient, 10, i == 0 ? [] : [$"t.{i - 1}"]));
        }

        var hugeTechCatalog = new FakeCatalog(
            [new BiomeDefinition("b.pass", TerrainKind.Grassland, "k", 1, 0, 0, 0, 0, true)],
            [],
            [],
            tooManyTechs,
            [new PlanetArchetypeDefinition("p.ok", PlanetKind.Mars, "k", 10, 10, false, false, ["b.pass"])]);
        Assert.That(GameContentCatalogValidator.Validate(hugeTechCatalog), Has.Some.Contains("exceeds maximum allowed"));

        // Deep chain (2,000 prerequisite links) validates iteratively without StackOverflowException.
        var deepNodes = new List<ProgressionNode>(2000);
        for (int i = 0; i < 2000; i++)
        {
            deepNodes.Add(new ProgressionNode(
                $"deep.{i}",
                $"Deep {i}",
                ProgressionTreeKind.Technology,
                ProgressionEra.Ancient,
                10,
                "Deep node",
                requiresNodeIds: i == 0 ? [] : [$"deep.{i - 1}"]));
        }

        Assert.DoesNotThrow(() => _ = new ProgressionGraph(deepNodes));

        // Bitwise conflict propagation detects an inherited fork conflict at depth 1,000 cleanly without quadratic blowup.
        var deepConflictNodes = new List<ProgressionNode>(1002)
        {
            new("fork.a", "Fork A", ProgressionTreeKind.Culture, ProgressionEra.Ancient, 10, "A", exclusiveBranchGroupId: "grp", excludesNodeIds: ["fork.b"]),
            new("fork.b", "Fork B", ProgressionTreeKind.Culture, ProgressionEra.Ancient, 10, "B", exclusiveBranchGroupId: "grp", excludesNodeIds: ["fork.a"]),
        };
        for (int i = 0; i < 1000; i++)
        {
            deepConflictNodes.Add(new ProgressionNode(
                $"chain.{i}",
                $"Chain {i}",
                ProgressionTreeKind.Technology,
                ProgressionEra.Ancient,
                10,
                "Chain",
                requiresNodeIds: i == 0 ? ["fork.a"] : i == 999 ? [$"chain.{i - 1}", "fork.b"] : [$"chain.{i - 1}"]));
        }

        Assert.Throws<ArgumentException>(() => _ = new ProgressionGraph(deepConflictNodes));
    }

    [Test]
    public void ValidationExceptionConstructorsExposeExpectedMessagesAndErrors()
    {
        var empty = new GameContentCatalogValidationException();
        var msgOnly = new GameContentCatalogValidationException("Custom fail");
        var withInner = new GameContentCatalogValidationException("Wrapped", new InvalidOperationException("root"));
        var blankWithInner = new GameContentCatalogValidationException("  ", new InvalidOperationException("root"));
        var fromEmptyList = new GameContentCatalogValidationException(Array.Empty<string>());
        var customWithErrors = new GameContentCatalogValidationException("Custom", ["err1", "err2"]);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(empty.Errors, Is.Empty);
            Assert.That(msgOnly.Errors, Is.EqualTo(ExpectedSingleError));
            Assert.That(withInner.InnerException, Is.TypeOf<InvalidOperationException>());
            Assert.That(blankWithInner.Errors, Is.Empty);
            Assert.That(fromEmptyList.Message, Is.EqualTo("Game content catalog validation failed."));
            Assert.That(customWithErrors.Message, Is.EqualTo("Custom"));
            Assert.That(customWithErrors.Errors, Is.EqualTo(ExpectedCustomErrors));
        }
    }

    private sealed class FakeCatalog(
        IReadOnlyList<BiomeDefinition> biomes,
        IReadOnlyList<UnitDefinition> units,
        IReadOnlyList<SiteDefinition> sites,
        IReadOnlyList<TechDefinition> techs,
        IReadOnlyList<PlanetArchetypeDefinition> planets) : IGameContentCatalog
    {
        public IReadOnlyList<BiomeDefinition> Biomes { get; } = biomes;
        public IReadOnlyList<UnitDefinition> Units { get; } = units;
        public IReadOnlyList<SiteDefinition> Sites { get; } = sites;
        public IReadOnlyList<TechDefinition> Techs { get; } = techs;
        public IReadOnlyList<PlanetArchetypeDefinition> PlanetArchetypes { get; } = planets;
        public IReadOnlyList<CityBuildingDefinition> CityBuildings { get; } = GameContentCatalog.CreateDefaultCityBuildings();

        public bool TryGetBiome(string id, [NotNullWhen(true)] out BiomeDefinition? biome) { biome = null; return false; }
        public bool TryGetBiomeByTerrain(TerrainKind terrainType, [NotNullWhen(true)] out BiomeDefinition? biome) { biome = null; return false; }
        public bool TryGetUnit(string id, [NotNullWhen(true)] out UnitDefinition? unit) { unit = null; return false; }
        public IReadOnlyList<UnitDefinition> GetUnitsForCivilization(string? civilizationId) => Array.Empty<UnitDefinition>();
        public bool TryGetUnitVariant(UnitKind unitType, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) { unit = null; return false; }
        public IReadOnlyList<UnitDefinition> GetUnitsByArchetype(string archetypeId) => Array.Empty<UnitDefinition>();
        public bool TryGetUnitByArchetype(string archetypeId, string? civilizationId, [NotNullWhen(true)] out UnitDefinition? unit) { unit = null; return false; }
        public bool TryGetSite(string id, [NotNullWhen(true)] out SiteDefinition? site) { site = null; return false; }
        public bool TryGetSiteByKind(SpecializedSiteKind siteKind, [NotNullWhen(true)] out SiteDefinition? site) { site = null; return false; }
        public bool TryGetTech(string id, [NotNullWhen(true)] out TechDefinition? tech) { tech = null; return false; }
        public bool TryGetPlanetArchetype(string id, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) { planet = null; return false; }
        public bool TryGetPlanetArchetypeByKind(PlanetKind planetType, [NotNullWhen(true)] out PlanetArchetypeDefinition? planet) { planet = null; return false; }
        public bool TryGetCityBuilding(string id, [NotNullWhen(true)] out CityBuildingDefinition? building) { building = null; return false; }
        public bool TryGetCityBuildingByLandmark(CityLandmarkKind landmarkKind, [NotNullWhen(true)] out CityBuildingDefinition? building) { building = null; return false; }
    }
}
