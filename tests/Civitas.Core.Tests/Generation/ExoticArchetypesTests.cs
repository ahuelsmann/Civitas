using System.Security.Cryptography;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class ExoticArchetypesTests
{
    private static readonly string[] ExpectedExoticPlanetIds =
    [
        "planet.lava_world",
        "planet.ocean_world",
        "planet.cryo_world",
        "planet.crystal_world",
        "planet.bio_alien_world",
        "planet.gas_giant",
        "planet.ringed_ice_giant",
    ];

    private static readonly string[] ExpectedExoticMoonIds =
    [
        "planet.ice_moon",
        "planet.volcanic_moon",
        "planet.basalt_moon",
        "planet.desert_moon",
    ];

    [Test]
    public void OuterSystemsSpanAllExoticPlanetAndMoonArchetypesWhilePreservingSol()
    {
        var galDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
        var sysDims = new HexMapDimensions(24, 20, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(40, 28, wrapsEastWest: true);

        GalaxyMap galaxy = GalaxyGenerator.Generate(galDims, WorldSeed.Default);
        StarSystemMap homeSys = StarSystemGenerator.GenerateHomeSystem(sysDims, WorldSeed.Default, GameContentCatalog.Default);
        PlanetMap homeEarth = PlanetMapGenerator.Generate(
            planetDims,
            PlanetKind.EarthLike,
            WorldSeed.Default,
            useEarthTemplate: true,
            contentCatalog: GameContentCatalog.Default);

        Civitas.Core.Universe.Universe universe = UniverseBuilder.Build(
            WorldSeed.Default,
            galaxy,
            homeSys,
            homeEarth,
            contentCatalog: GameContentCatalog.Default);

        StarSystem home = universe.HomeStarSystem;
        Assert.That(home.Planets.First(static p => p.Name == "Earth").PlanetArchetypeId, Is.EqualTo("planet.earth_like"));
        Assert.That(home.Planets.First(static p => p.Name == "Mars").PlanetArchetypeId, Is.EqualTo("planet.mars"));
        Assert.That(home.Planets.First(static p => p.Name == "Luna").PlanetArchetypeId, Is.EqualTo("planet.lunar_moon"));

        var seenPlanetIds = new HashSet<string>(StringComparer.Ordinal);
        var seenMoonIds = new HashSet<string>(StringComparer.Ordinal);

        foreach (StarSystem sys in universe.StarSystems.Where(static s => !s.IsHomeSystem))
        {
            var perSystemOuterPlanets = new HashSet<string>(StringComparer.Ordinal);
            foreach (Planet body in sys.Planets)
            {
                if (body.BodyKind == PlanetBodyKind.Moon)
                {
                    if (body.PlanetArchetypeId is not null)
                    {
                        seenMoonIds.Add(body.PlanetArchetypeId);
                    }
                }
                else if (body.PlanetArchetypeId is not null)
                {
                    seenPlanetIds.Add(body.PlanetArchetypeId);
                    if (!string.Equals(body.Name, "Inner World", StringComparison.Ordinal))
                    {
                        Assert.That(perSystemOuterPlanets.Add(body.PlanetArchetypeId), Is.True, $"Repeated outer archetype {body.PlanetArchetypeId} in {sys.Name}.");
                    }
                }
            }
        }

        foreach (string id in ExpectedExoticPlanetIds)
        {
            Assert.That(seenPlanetIds, Does.Contain(id), $"Expected outer star systems to include planet archetype '{id}'.");
        }

        foreach (string id in ExpectedExoticMoonIds)
        {
            Assert.That(seenMoonIds, Does.Contain(id), $"Expected outer star systems to include moon archetype '{id}'.");
        }
    }

    [Test]
    public void EveryExoticArchetypeGeneratesValidDeterministicAndDistinctSurfaces()
    {
        HexMapDimensions[] testedDimensions =
        [
            new HexMapDimensions(40, 28, wrapsEastWest: true),
            new HexMapDimensions(48, 32, wrapsEastWest: true),
        ];
        string[] allExoticIds =
        [
            "planet.lava_world",
            "planet.ocean_world",
            "planet.cryo_world",
            "planet.crystal_world",
            "planet.bio_alien_world",
            "planet.gas_giant",
            "planet.ringed_ice_giant",
            "planet.ice_moon",
            "planet.volcanic_moon",
            "planet.basalt_moon",
            "planet.desert_moon",
        ];

        var expected40x28TerrainCounts = new Dictionary<string, (HexCoord Start, (TerrainKind Kind, int Count)[] Counts, ResourceDepositFlavor[] Flavors)>
        {
            ["planet.lava_world"] = (
                new HexCoord(2, 16),
                [(TerrainKind.Coast, 245), (TerrainKind.Desert, 15), (TerrainKind.DesertDunes, 167), (TerrainKind.Hills, 121), (TerrainKind.Mountain, 411), (TerrainKind.Ocean, 127), (TerrainKind.Volcano, 34)],
                [ResourceDepositFlavor.Gems, ResourceDepositFlavor.GeothermalVent, ResourceDepositFlavor.Iron, ResourceDepositFlavor.Quartz, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.TitaniumAsteroids]),
            ["planet.ocean_world"] = (
                new HexCoord(-2, 12),
                [(TerrainKind.Coast, 124), (TerrainKind.CoralReef, 36), (TerrainKind.Forest, 2), (TerrainKind.Glacier, 2), (TerrainKind.Grassland, 27), (TerrainKind.Hills, 24), (TerrainKind.Jungle, 11), (TerrainKind.Marsh, 4), (TerrainKind.Mountain, 32), (TerrainKind.Ocean, 852), (TerrainKind.Snow, 4), (TerrainKind.Volcano, 2)],
                [ResourceDepositFlavor.Pearls, ResourceDepositFlavor.Sharks, ResourceDepositFlavor.TunaSchools, ResourceDepositFlavor.Whales]),
            ["planet.cryo_world"] = (
                new HexCoord(7, 14),
                [(TerrainKind.Coast, 259), (TerrainKind.Glacier, 10), (TerrainKind.Hills, 94), (TerrainKind.Mountain, 164), (TerrainKind.Ocean, 373), (TerrainKind.Snow, 134), (TerrainKind.Tundra, 86)],
                [ResourceDepositFlavor.Helium3Craters, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.TitaniumAsteroids, ResourceDepositFlavor.Uranium, ResourceDepositFlavor.WaterIce]),
            ["planet.crystal_world"] = (
                new HexCoord(-1, 3),
                [(TerrainKind.Desert, 29), (TerrainKind.DesertDunes, 475), (TerrainKind.Hills, 101), (TerrainKind.Mountain, 297), (TerrainKind.Oasis, 69), (TerrainKind.Tundra, 141), (TerrainKind.Volcano, 8)],
                [ResourceDepositFlavor.Copper, ResourceDepositFlavor.Gems, ResourceDepositFlavor.Gold, ResourceDepositFlavor.Quartz, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.Uranium, ResourceDepositFlavor.WaterIce]),
            ["planet.bio_alien_world"] = (
                new HexCoord(18, 17),
                [(TerrainKind.Coast, 221), (TerrainKind.CoralReef, 40), (TerrainKind.Forest, 221), (TerrainKind.Grassland, 270), (TerrainKind.Hills, 21), (TerrainKind.Jungle, 13), (TerrainKind.Marsh, 35), (TerrainKind.Mountain, 73), (TerrainKind.Oasis, 34), (TerrainKind.Ocean, 192)],
                [ResourceDepositFlavor.Hardwood, ResourceDepositFlavor.Pearls, ResourceDepositFlavor.Spices, ResourceDepositFlavor.Wheat]),
            ["planet.gas_giant"] = (
                new HexCoord(16, 12),
                [(TerrainKind.Desert, 285), (TerrainKind.DesertDunes, 165), (TerrainKind.Hills, 145), (TerrainKind.Mountain, 268), (TerrainKind.Plains, 249), (TerrainKind.Volcano, 8)],
                [ResourceDepositFlavor.AnomalyCrystals, ResourceDepositFlavor.Helium3Craters, ResourceDepositFlavor.Oil, ResourceDepositFlavor.TitaniumAsteroids, ResourceDepositFlavor.Uranium]),
            ["planet.ringed_ice_giant"] = (
                new HexCoord(18, 12),
                [(TerrainKind.Glacier, 100), (TerrainKind.Hills, 162), (TerrainKind.Mountain, 265), (TerrainKind.Plains, 134), (TerrainKind.Snow, 231), (TerrainKind.Tundra, 228)],
                [ResourceDepositFlavor.Helium3Craters, ResourceDepositFlavor.IceCraters, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.TitaniumAsteroids, ResourceDepositFlavor.Uranium, ResourceDepositFlavor.WaterIce]),
            ["planet.ice_moon"] = (
                new HexCoord(11, 20),
                [(TerrainKind.Glacier, 791), (TerrainKind.Hills, 56), (TerrainKind.Snow, 84), (TerrainKind.Tundra, 189)],
                [ResourceDepositFlavor.Helium3Craters, ResourceDepositFlavor.IceCraters, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.TitaniumAsteroids, ResourceDepositFlavor.Uranium, ResourceDepositFlavor.WaterIce]),
            ["planet.volcanic_moon"] = (
                new HexCoord(31, 15),
                [(TerrainKind.Coast, 45), (TerrainKind.Desert, 564), (TerrainKind.DesertDunes, 357), (TerrainKind.Hills, 78), (TerrainKind.Mountain, 20), (TerrainKind.Ocean, 16), (TerrainKind.Volcano, 40)],
                [ResourceDepositFlavor.Gems, ResourceDepositFlavor.GeothermalVent, ResourceDepositFlavor.Iron, ResourceDepositFlavor.Quartz, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.Uranium]),
            ["planet.basalt_moon"] = (
                new HexCoord(7, 14),
                [(TerrainKind.Desert, 345), (TerrainKind.DesertDunes, 584), (TerrainKind.Hills, 173), (TerrainKind.Mountain, 18)],
                [ResourceDepositFlavor.Gems, ResourceDepositFlavor.Gold, ResourceDepositFlavor.Helium3Craters, ResourceDepositFlavor.Iron, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.Stone, ResourceDepositFlavor.Uranium, ResourceDepositFlavor.WaterIce]),
            ["planet.desert_moon"] = (
                new HexCoord(9, 14),
                [(TerrainKind.Desert, 28), (TerrainKind.DesertDunes, 890), (TerrainKind.Hills, 138), (TerrainKind.Oasis, 64)],
                [ResourceDepositFlavor.Gold, ResourceDepositFlavor.Helium3Craters, ResourceDepositFlavor.Iron, ResourceDepositFlavor.RareEarths, ResourceDepositFlavor.Stone, ResourceDepositFlavor.Uranium, ResourceDepositFlavor.WaterIce]),
        };

        foreach (HexMapDimensions dims in testedDimensions)
        {
            foreach (string archetypeId in allExoticIds)
            {
                PlanetArchetypeDefinition arch = GameContentCatalog.Default.PlanetArchetypes.First(p => p.Id == archetypeId);
                var allowedTerrains = arch.AllowedBiomeIds
                    .Select(id => GameContentCatalog.Default.Biomes.First(b => b.Id == id).TerrainType)
                    .ToHashSet();

                var seed = new WorldSeed(9100UL + (ulong)Array.IndexOf(allExoticIds, archetypeId));
                PlanetMap seq = PlanetMapGenerator.Generate(
                    dims,
                    arch.PlanetType,
                    seed,
                    includeSampleBorder: false,
                    bodyKind: arch.BodyKind,
                    contentCatalog: GameContentCatalog.Default,
                    planetArchetypeId: archetypeId);
                PlanetMap par = PlanetMapGenerator.GenerateParallel(
                    dims,
                    arch.PlanetType,
                    seed,
                    includeSampleBorder: false,
                    bodyKind: arch.BodyKind,
                    contentCatalog: GameContentCatalog.Default,
                    planetArchetypeId: archetypeId);

                Assert.That(seq.PlanetArchetypeId, Is.EqualTo(archetypeId));
                Assert.That(par.ToTerrainArray(), Is.EqualTo(seq.ToTerrainArray()));
                Assert.That(par.ToResourceDepositArray(), Is.EqualTo(seq.ToResourceDepositArray()));
                Assert.That(par.StartingSettlerCoord, Is.EqualTo(seq.StartingSettlerCoord));

                TerrainKind startTerrain = seq.GetTerrain(seq.StartingSettlerCoord);
                Assert.That(startTerrain.IsPassableByLandUnit(), Is.True, $"Start terrain {startTerrain} on {archetypeId} ({dims.Width}x{dims.Height}) must be passable.");
                Assert.That(startTerrain.IsWaterTerrain(), Is.False, $"Start terrain {startTerrain} on {archetypeId} ({dims.Width}x{dims.Height}) must be land.");

                TerrainKind[] tiles = seq.ToTerrainArray();
                foreach (TerrainKind t in tiles)
                {
                    Assert.That(allowedTerrains, Does.Contain(t), $"Unexpected terrain {t} generated on {archetypeId} ({dims.Width}x{dims.Height}).");
                }

                bool hasWater = tiles.Any(static t => t.IsWaterTerrain());
                Assert.That(hasWater, Is.EqualTo(arch.HasOcean), $"Ocean presence mismatch on {archetypeId} ({dims.Width}x{dims.Height}).");

                if (dims.Width == 40 && dims.Height == 28)
                {
                    (HexCoord expectedStart, (TerrainKind Kind, int Count)[] expectedCounts, ResourceDepositFlavor[] expectedFlavors) =
                        expected40x28TerrainCounts[archetypeId];
                    Assert.That(seq.StartingSettlerCoord, Is.EqualTo(expectedStart), $"Start coord mismatch on {archetypeId}.");
                    Dictionary<TerrainKind, int> actualCounts = tiles
                        .GroupBy(static t => t)
                        .ToDictionary(static g => g.Key, static g => g.Count());
                    Assert.That(actualCounts.Count, Is.EqualTo(expectedCounts.Length), $"Terrain kind count mismatch on {archetypeId}.");
                    foreach ((TerrainKind k, int count) in expectedCounts)
                    {
                        Assert.That(actualCounts.GetValueOrDefault(k), Is.EqualTo(count), $"Count mismatch for {k} on {archetypeId}.");
                    }

                    HashSet<ResourceDepositFlavor> actualFlavors = seq.ToResourceDepositArray()
                        .Where(static d => d.HasValue)
                        .Select(static d => d!.Value.Flavor)
                        .ToHashSet();
                    foreach (ResourceDepositFlavor flavor in expectedFlavors)
                    {
                        Assert.That(actualFlavors, Does.Contain(flavor), $"Missing deposit flavor {flavor} on {archetypeId}.");
                    }
                }

                switch (archetypeId)
                {
                    case "planet.lava_world":
                    case "planet.volcanic_moon":
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Volcano));
                        break;
                    case "planet.ocean_world":
                        Assert.That(tiles.Count(static t => t.IsWaterTerrain()), Is.GreaterThan(dims.TotalTiles / 3));
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.CoralReef));
                        break;
                    case "planet.cryo_world":
                        Assert.That(tiles, Has.None.EqualTo(TerrainKind.Jungle));
                        Assert.That(tiles, Has.None.EqualTo(TerrainKind.Grassland));
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Snow));
                        break;
                    case "planet.bio_alien_world":
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Jungle));
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Marsh));
                        break;
                    case "planet.ice_moon":
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Glacier));
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Tundra));
                        break;
                    case "planet.crystal_world":
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.DesertDunes));
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Hills));
                        break;
                    case "planet.gas_giant":
                    case "planet.ringed_ice_giant":
                        Assert.That(tiles, Has.Some.EqualTo(TerrainKind.Hills));
                        break;
                }
            }
        }

        // Verify non-exotic fallback paths remain deterministic and distinct.
        PlanetMap mars = PlanetMapGenerator.Generate(testedDimensions[0], PlanetKind.Mars, new WorldSeed(9150UL), includeSampleBorder: false);
        PlanetMap moon = PlanetMapGenerator.Generate(testedDimensions[0], PlanetKind.AridMars, new WorldSeed(9151UL), includeSampleBorder: false, bodyKind: PlanetBodyKind.Moon);
        PlanetMap earth = PlanetMapGenerator.Generate(testedDimensions[0], PlanetKind.EarthLike, new WorldSeed(9152UL), includeSampleBorder: false);
        Assert.That(mars.GetTerrain(mars.StartingSettlerCoord), Is.EqualTo(TerrainKind.Desert));
        Assert.That(moon.GetTerrain(moon.StartingSettlerCoord), Is.EqualTo(TerrainKind.Desert));
        Assert.That(earth.GetTerrain(earth.StartingSettlerCoord), Is.EqualTo(TerrainKind.Grassland));

        // Verify exact volcano placement indices stay sensitive to candidate scoring and probability thresholds.
        PlanetMap lava40 = PlanetMapGenerator.Generate(testedDimensions[0], PlanetKind.VolcanicToxic, new WorldSeed(9100UL), includeSampleBorder: false, bodyKind: PlanetBodyKind.Volcanic, contentCatalog: GameContentCatalog.Default, planetArchetypeId: "planet.lava_world");
        TerrainKind[] lavaTiles = lava40.ToTerrainArray();
        int firstLavaVolcanoIdx = Array.IndexOf(lavaTiles, TerrainKind.Volcano);
        Assert.That(firstLavaVolcanoIdx, Is.GreaterThanOrEqualTo(0));
        int secondLavaVolcanoIdx = Array.IndexOf(lavaTiles, TerrainKind.Volcano, firstLavaVolcanoIdx + 1);
        Assert.That(secondLavaVolcanoIdx, Is.GreaterThan(firstLavaVolcanoIdx));

        var expectedSurfaceHashes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["planet.lava_world"] = "196BE6967DF0F50AC70F801DB936EB4B3926F8ED67BADEDE05E32008F626933B",
            ["planet.ocean_world"] = "A2FCA4A2A434577E0F81440BBC98404671C3DAAA98FD2F3B2B96F0F01FA7EBE4",
            ["planet.cryo_world"] = "2D1D3E8881529EEE77353F303C44504A866D5A6B0D58E0E8E46F1FD2EF954663",
            ["planet.crystal_world"] = "3AADEC30E13800CBF8591BB4C1538705BCAE58F25C228B050AE7671C360AF159",
            ["planet.bio_alien_world"] = "180AF7B00A3F24882A40604B2A4942D1E8887A1A4BC14F75CBE7A4A687580B60",
            ["planet.gas_giant"] = "C367D568F5D2800AE4BF64BF6FF4EA4D424F8FD6D2158E2DCCFA7D925D38A5D8",
            ["planet.ringed_ice_giant"] = "3D31024732919599E226A9E6ECFC821CE52D5556BCBF53845E7F111046F300B7",
            ["planet.ice_moon"] = "4D3551EABCB495E67FE654BD8309D9A7B4CA27BEA20A10CF770F00E9C006CA47",
            ["planet.volcanic_moon"] = "14CA3681F47B553A0F109C8AC8F59BA9F374AD2B60E34C110B122EEB6ECEB177",
            ["planet.basalt_moon"] = "A803C5687B027020CCCD75A5C8F268E1A9E686F33368FD58ADEEF223DAB6B340",
            ["planet.desert_moon"] = "DE56ECA3155BD4D1DC3A56184846682579D7E1D6B4DD9BED0C2D8FA2BFBF3F1D",
        };
        var expectedDepositHashes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["planet.lava_world"] = "6C59D90CA676278FE750CE898E6F874EEAA9987759B5830223974A4BDF3CAB14",
            ["planet.ocean_world"] = "1605A35C0652BDFA81C2EC2DD64642E8525D0715C9D80503FFB36FFE02E95B60",
            ["planet.cryo_world"] = "45AA5FE7BA219B8ED15283EB6A623E1A4D2BDDE45FF7D5FF0A4F445945B58795",
            ["planet.crystal_world"] = "BAB66547A9312E7D911A24A13DF25177EEA09EDC311789C1924372EFA146CA47",
            ["planet.bio_alien_world"] = "EC89C386F9DAFCD95AE4071E1A7EFC9E2772620FC434B5F53A2A4B7FFD1B5F1E",
            ["planet.gas_giant"] = "F3D13AC51E8F4121644BE1E5A28AE15AF5DBC6D081C2ABDACBD4345723A0B179",
            ["planet.ringed_ice_giant"] = "D513A8F65755864996BB89BDBBDEABAC3C821B2A495FC8C56605AEEDEEBCAB25",
            ["planet.ice_moon"] = "A5F8633600B6CFF44BACFFC3C1948C3C0160CECE17DE1E311FB49C0AE56CCE3D",
            ["planet.volcanic_moon"] = "396857F7DAC9FC6A79606BF8847D9D4D3BD702B4A3772EF6AF583800628EF281",
            ["planet.basalt_moon"] = "5D3FBA023DD84CB7DE9D9C70935EB3CF8DC60F2B33B0E02B24C21428BF5A1F35",
            ["planet.desert_moon"] = "4FE2AE8A1D1896333393814D9F343D38A1D30CF0FDA07530A35E63F82947ED18",
        };
        for (int i = 0; i < allExoticIds.Length; i++)
        {
            string id = allExoticIds[i];
            PlanetArchetypeDefinition arch = GameContentCatalog.Default.PlanetArchetypes.First(p => p.Id == id);
            PlanetMap map = PlanetMapGenerator.Generate(
                testedDimensions[0],
                arch.PlanetType,
                new WorldSeed(9100UL + (ulong)i),
                includeSampleBorder: false,
                bodyKind: arch.BodyKind,
                contentCatalog: GameContentCatalog.Default,
                planetArchetypeId: id);
            byte[] bytes = Array.ConvertAll(map.ToTerrainArray(), static t => (byte)(int)t);
            string hash = Convert.ToHexString(SHA256.HashData(bytes));
            Assert.That(hash, Is.EqualTo(expectedSurfaceHashes[id]), $"Deterministic surface hash mismatch on {id}.");

            using var ms = new MemoryStream();
            using (var bw = new BinaryWriter(ms))
            {
                foreach (TileResourceDeposit? d in map.ToResourceDepositArray())
                {
                    if (!d.HasValue)
                    {
                        bw.Write((byte)0);
                    }
                    else
                    {
                        bw.Write((byte)1);
                        bw.Write((int)d.Value.Kind);
                        bw.Write(d.Value.YieldPerTurn);
                        bw.Write(d.Value.RequiresSpaceport);
                        bw.Write((int)d.Value.Flavor);
                        bw.Write(d.Value.SecondaryKind.HasValue);
                        bw.Write((int)d.Value.SecondaryKind.GetValueOrDefault());
                        bw.Write(d.Value.SecondaryYieldPerTurn);
                    }
                }
            }

            string depositHash = Convert.ToHexString(SHA256.HashData(ms.ToArray()));
            Assert.That(depositHash, Is.EqualTo(expectedDepositHashes[id]), $"Deterministic deposit hash mismatch on {id}.");

            foreach (string biomeId in arch.AllowedBiomeIds)
            {
                TerrainKind terrainKind = GameContentCatalog.Default.Biomes.First(b => b.Id == biomeId).TerrainType;
                int variantCount = TerrainVariantCatalog.GetVariantCount(arch.BodyKind, terrainKind);
                for (int v = 0; v < variantCount; v++)
                {
                    Assert.That(
                        TerrainVariantCatalog.HasExoticArchetypeVariantName(id, terrainKind, v),
                        Is.True,
                        $"Missing exotic variant name for ({id}, {terrainKind}, {v}).");
                }
            }
        }

        // Verify implicit vs explicit planet.ice_world descriptor parity even without an explicit catalog
        // (preserving Sol Uranus/Neptune intact while planet.cryo_world handles exotic outer ice worlds).
        var implicitIceDesc = new PlanetDescriptor(
            7,
            "Neptune",
            PlanetKind.IceWorld,
            HexCoord.FromOffset(4, 4),
            new WorldSeed(9160UL),
            BodyKind: PlanetBodyKind.IceWorld,
            ArchetypeId: null);
        PlanetDescriptor explicitIceDesc = implicitIceDesc with { ArchetypeId = "planet.ice_world" };
        PlanetMap implicitIceNoCatalog = implicitIceDesc.GenerateMap(testedDimensions[0], includeSampleBorder: false);
        PlanetMap explicitIceNoCatalog = explicitIceDesc.GenerateMap(testedDimensions[0], includeSampleBorder: false);
        Assert.That(explicitIceNoCatalog.ToTerrainArray(), Is.EqualTo(implicitIceNoCatalog.ToTerrainArray()));
        Assert.That(explicitIceNoCatalog.ToResourceDepositArray(), Is.EqualTo(implicitIceNoCatalog.ToResourceDepositArray()));
        PlanetMap implicitIceDefaultCatalog = implicitIceDesc.GenerateMap(testedDimensions[0], includeSampleBorder: false, PlanetBodyKind.IceWorld, contentCatalog: GameContentCatalog.Default);
        PlanetMap explicitIceDefaultCatalog = explicitIceDesc.GenerateMap(testedDimensions[0], includeSampleBorder: false, PlanetBodyKind.IceWorld, contentCatalog: GameContentCatalog.Default);
        Assert.That(explicitIceDefaultCatalog.ToTerrainArray(), Is.EqualTo(implicitIceDefaultCatalog.ToTerrainArray()));
        Assert.That(explicitIceDefaultCatalog.ToTerrainArray(), Is.EqualTo(implicitIceNoCatalog.ToTerrainArray()));
    }

    [Test]
    public void ExoticTerrainVariantsAndOuterMoonSessionAgreementWorkCleanly()
    {
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Ocean, new TerrainVariant(0), PlanetBodyKind.Volcanic, "planet.lava_world"), Is.EqualTo("Deep Magma Sea"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Ocean, new TerrainVariant(1), PlanetBodyKind.Volcanic, "planet.lava_world"), Is.EqualTo("Molten Rift"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Ocean, new TerrainVariant(2), PlanetBodyKind.Volcanic, "planet.lava_world"), Is.EqualTo("Pyroclastic Trench"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Ocean, new TerrainVariant(3), PlanetBodyKind.Volcanic, "planet.lava_world"), Is.EqualTo("Caldera Surge"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Ocean, new TerrainVariant(0), PlanetBodyKind.IceWorld, "planet.cryo_world"), Is.EqualTo("Subglacial Sea"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Glacier, new TerrainVariant(4), PlanetBodyKind.IceWorld, "planet.cryo_world"), Is.EqualTo("Cryo-Fissure Spire"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(4), PlanetBodyKind.DesertWorld, "planet.crystal_world"), Is.EqualTo("Crystal Fault Floor"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Hills, new TerrainVariant(4), PlanetBodyKind.Moon, "planet.basalt_moon"), Is.EqualTo("Basalt Crater Rim"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Hills, new TerrainVariant(0), PlanetBodyKind.DesertWorld, "planet.crystal_world"), Is.EqualTo("Amethyst Crystal Spire"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Hills, new TerrainVariant(1), PlanetBodyKind.DesertWorld, "planet.crystal_world"), Is.EqualTo("Violet Quartz Ridge"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Jungle, new TerrainVariant(0), PlanetBodyKind.Terrestrial, "planet.bio_alien_world"), Is.EqualTo("Bioluminescent Canopy"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Tundra, new TerrainVariant(0), PlanetBodyKind.Moon, "planet.ice_moon"), Is.EqualTo("Sapphire Ice Rift"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Snow, new TerrainVariant(0), PlanetBodyKind.IceWorld, "planet.ringed_ice_giant"), Is.EqualTo("Cryo-Fracture Sheet"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(0), PlanetBodyKind.GasGiant, "planet.gas_giant"), Is.EqualTo("Zonal Storm Cloud Deck"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(0), PlanetBodyKind.Moon, "planet.basalt_moon"), Is.EqualTo("Dark Basalt Mare"));
        Assert.That(TerrainVariantCatalog.GetVariantDisplayName(TerrainKind.Desert, new TerrainVariant(0), PlanetBodyKind.Moon, "planet.desert_moon"), Is.EqualTo("Rusty Regolith Erg"));

        var sysDims = new HexMapDimensions(24, 20, wrapsEastWest: false);
        var planetDims = new HexMapDimensions(24, 16, wrapsEastWest: true);
        StarSystemMap outerMap = StarSystemGenerator.GenerateOuterSystem(
            sysDims,
            new WorldSeed(4242UL),
            [new HexCoord(5, 5)],
            GameContentCatalog.Default);
        Assert.That(outerMap.MoonDescriptor, Is.Not.Null);
        Assert.That(ExpectedExoticMoonIds, Does.Contain(outerMap.MoonDescriptor!.ArchetypeId));

        var session = new StarSystemTurnSession(outerMap, planetDims, contentCatalog: GameContentCatalog.Default);
        session.Fog.RevealRadius(outerMap.MoonCoord, 0);
        Assert.That(session.TryGetOrCreatePlanetSurface(outerMap.MoonCoord, out ColonizedBody? moonBody), Is.True);
        Assert.That(moonBody!.Map.PlanetArchetypeId, Is.EqualTo(outerMap.MoonDescriptor.ArchetypeId));

        // Minimal catalog without exotic planet/moon IDs falls back cleanly for outer inner worlds & outer moons.
        var minimalPlanets = GameContentCatalog.Default.PlanetArchetypes
            .Where(static p => p.Id is "planet.earth_like" or "planet.mars" or "planet.arid_mars" or "planet.ice_world" or "planet.volcanic_toxic" or "planet.barren_rock")
            .ToList();
        var minimalCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            minimalPlanets);
        StarSystemMap fallbackOuter = StarSystemGenerator.GenerateOuterSystem(sysDims, new WorldSeed(4243UL), [new HexCoord(5, 5)], minimalCatalog);
        Assert.That(fallbackOuter.MoonDescriptor, Is.Null);
        Assert.That(fallbackOuter.Planets[0].ArchetypeId, Is.Null);

        GalaxyMap gal = GalaxyGenerator.Generate(new HexMapDimensions(12, 10, false), new WorldSeed(4243UL));
        StarSystemMap home = StarSystemGenerator.GenerateHomeSystem(sysDims, new WorldSeed(4243UL), minimalCatalog);
        PlanetMap earth = PlanetMapGenerator.Generate(planetDims, PlanetKind.EarthLike, new WorldSeed(4243UL), useEarthTemplate: true, contentCatalog: minimalCatalog);
        Civitas.Core.Universe.Universe minUniv = UniverseBuilder.Build(new WorldSeed(4243UL), gal, home, earth, contentCatalog: minimalCatalog);
        Assert.That(minUniv.StarSystems.Where(static s => !s.IsHomeSystem).All(static s => s.Planets.Count > 0), Is.True);
    }

    [Test]
    public void LegacyStarSystemGeneratePreservesSolAndImplicitNullOuterArchetypes()
    {
        StarSystemMap legacy = StarSystemGenerator.Generate(new HexMapDimensions(24, 20, wrapsEastWest: false), new WorldSeed(777UL));
        Assert.That(legacy.MoonDescriptor, Is.Null);
        Assert.That(legacy.Planets.All(static p => p.ArchetypeId is null), Is.True);
        Assert.That(legacy.FindPlanetAt(legacy.EarthCoord)?.Kind, Is.EqualTo(PlanetKind.EarthLike));
        Assert.That(legacy.GetObject(legacy.MoonCoord), Is.EqualTo(SpaceObjectKind.Moon));
    }

    [Test]
    public void ImplicitCatalogResolutionIgnoresExoticOnlyArchetypesSoCustomizedLegacyCatalogsStillResolveCleanly()
    {
        List<PlanetArchetypeDefinition> customPlanets = [.. GameContentCatalog.Default.PlanetArchetypes];
        int earthIdx = customPlanets.FindIndex(static p => p.Id == "planet.earth_like");
        PlanetArchetypeDefinition origEarth = customPlanets[earthIdx];
        customPlanets[earthIdx] = new PlanetArchetypeDefinition(
            origEarth.Id,
            PlanetKind.EarthLike,
            origEarth.DisplayNameKey,
            120,
            100,
            origEarth.HasAtmosphere,
            origEarth.HasOcean,
            origEarth.AllowedBiomeIds,
            origEarth.Tags,
            PlanetBodyKind.Volcanic);

        var customCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            customPlanets);

        PlanetArchetypeDefinition? earthResolved = GameContentCatalog.ResolvePlanetArchetype(
            customCatalog,
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial);
        Assert.That(earthResolved, Is.Not.Null);
        Assert.That(earthResolved!.Id, Is.EqualTo("planet.earth_like"));

        PlanetArchetypeDefinition? explicitOcean = GameContentCatalog.ResolvePlanetArchetype(
            customCatalog,
            PlanetKind.EarthLike,
            PlanetBodyKind.Terrestrial,
            "planet.ocean_world");
        Assert.That(explicitOcean?.Id, Is.EqualTo("planet.ocean_world"));

        var strippedEarthOnly = GameContentCatalog.Default.PlanetArchetypes
            .Where(static p => p.Id != "planet.earth_like")
            .ToList();
        Assert.That(
            GameContentCatalog.HasPlanetArchetypeCoverage(strippedEarthOnly, PlanetKind.EarthLike, PlanetBodyKind.Terrestrial),
            Is.False);

        // Even when bodyKind is null and planet.earth_like is removed, implicit resolution skips exotic-only archetypes.
        var strippedAndCustom = new List<PlanetArchetypeDefinition>(strippedEarthOnly)
        {
            new(
                "planet.custom_standard_earth",
                PlanetKind.EarthLike,
                "enum.planet_kind.EarthLike",
                120,
                100,
                true,
                true,
                origEarth.AllowedBiomeIds,
                origEarth.Tags,
                PlanetBodyKind.Terrestrial),
        };
        var nullBodyCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            strippedAndCustom);
        Assert.That(
            GameContentCatalog.ResolvePlanetArchetype(nullBodyCatalog, PlanetKind.EarthLike, bodyKind: null)?.Id,
            Is.EqualTo("planet.custom_standard_earth"));
    }
}
