using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class ExoticArchetypeLocalizationAndInspectorTests
{
    [Test]
    public void EnglishAndGermanCatalogsIncludeEveryExoticPlanetArchetypeAndClimateKey()
    {
        var service = new EmbeddedJsonLocalizationService();
        IReadOnlyDictionary<string, string> enCatalog = service.GetCatalog(CivitasLanguage.English);
        IReadOnlyDictionary<string, string> deCatalog = service.GetCatalog(CivitasLanguage.German);

        foreach (PlanetArchetypeDefinition arch in GameContentCatalog.Default.PlanetArchetypes)
        {
            Assert.That(enCatalog.TryGetValue(arch.DisplayNameKey, out string? enVal) && !string.IsNullOrWhiteSpace(enVal), Is.True, $"Missing en-US translation for {arch.DisplayNameKey}");
            Assert.That(deCatalog.TryGetValue(arch.DisplayNameKey, out string? deVal) && !string.IsNullOrWhiteSpace(deVal), Is.True, $"Missing de-DE translation for {arch.DisplayNameKey}");
        }

        string[] climateKeys =
        [
            "inspector.climate.lava_magma",
            "inspector.climate.ocean_archipelago",
            "inspector.climate.crystal_sulfur",
            "inspector.climate.bio_alien",
            "inspector.climate.gas_giant_bands",
            "inspector.climate.ice_giant_bands",
            "inspector.climate.ice_moon_rifts",
            "inspector.climate.volcanic_moon_io",
            "inspector.climate.basalt_moon_mare",
            "inspector.climate.desert_moon_rust",
        ];

        foreach (string key in climateKeys)
        {
            Assert.That(enCatalog.TryGetValue(key, out string? enVal) && !string.IsNullOrWhiteSpace(enVal), Is.True, $"Missing en-US climate key {key}");
            Assert.That(deCatalog.TryGetValue(key, out string? deVal) && !string.IsNullOrWhiteSpace(deVal), Is.True, $"Missing de-DE climate key {key}");
        }
    }

    [Test]
    public void DisplayHelpersAndInspectorReflectExoticArchetypeClimateAndPreservedSolNames()
    {
        var loc = new EmbeddedJsonLocalizationService();
        loc.SetLanguage(CivitasLanguage.English);

        PlanetArchetypeDefinition marsArch = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition lavaArch = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.lava_world");
        PlanetArchetypeDefinition iceMoonArch = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.ice_moon");

        Assert.That(
            loc.GetPlanetBodyDisplayName(marsArch, PlanetBodyKind.DesertWorld),
            Is.EqualTo("Desert World"));
        Assert.That(
            loc.GetPlanetBodyDisplayName(lavaArch, PlanetBodyKind.Volcanic),
            Is.EqualTo("Lava World"));
        Assert.That(
            loc.GetPlanetBodyDisplayName(iceMoonArch, PlanetBodyKind.Moon),
            Is.EqualTo("Cryo Ice Moon"));

        Assert.That(
            loc.GetTerrainVariantName(TerrainKind.Ocean, new TerrainVariant(2), PlanetBodyKind.Volcanic, "planet.lava_world"),
            Is.EqualTo("Pyroclastic Trench"));
        loc.SetLanguage(CivitasLanguage.German);
        Assert.That(
            loc.GetTerrainVariantName(TerrainKind.Ocean, new TerrainVariant(2), PlanetBodyKind.Volcanic, "planet.lava_world"),
            Is.Not.EqualTo("Kobalt-Dünung"));
        Assert.That(
            loc.GetTerrainVariantName(TerrainKind.Ocean, new TerrainVariant(2), PlanetBodyKind.IceWorld, "planet.ice_world"),
            Is.EqualTo("Kobalt-Dünung"));
        loc.SetLanguage(CivitasLanguage.English);

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(
                WorldSeed.Default,
                PlanetDimensions: new HexMapDimensions(24, 16, wrapsEastWest: true),
                StarSystemDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
                GalaxyDimensions: new HexMapDimensions(24, 20, wrapsEastWest: false),
                RivalCount: 0,
                RevealStartingSlice: true));

        StarSystem exoticSys = campaign.Universe.StarSystems.First(
            static s => !s.IsHomeSystem && s.Planets.Any(static p => p.PlanetArchetypeId == "planet.lava_world"));
        Planet lavaPlanet = exoticSys.Planets.First(static p => p.PlanetArchetypeId == "planet.lava_world");

        Assert.That(campaign.TrySelectStarSystem(exoticSys.Coord, allowUnexplored: true), Is.True);

        var presenter = new SelectionInspectorPresenter(loc);
        SelectionInspectorSnapshot moonSnap = presenter.Inspect(
            campaign,
            MapScale.StarSystem,
            selectedCoord: campaign.ActiveStarSystemSession.Map.MoonCoord,
            isFogEnabled: false);
        Planet outerMoon = exoticSys.Planets.First(static p => p.BodyKind == PlanetBodyKind.Moon);
        string expectedMoonType = loc.GetPlanetBodyDisplayName(
            GameContentCatalog.Default.PlanetArchetypes.First(p => p.Id == outerMoon.PlanetArchetypeId),
            PlanetBodyKind.Moon);
        Assert.That(moonSnap.Subtitle, Does.Contain(expectedMoonType));

        // Also isolate the StarSystemMap.MoonDescriptor fallback path without a domain Planet entry.
        PlanetArchetypeDefinition cryMoonArch = GameContentCatalog.Default.PlanetArchetypes.First(static p => p.Id == "planet.ice_moon");
        var moonOnlyDesc = new PlanetDescriptor(99, "Isolated Cryo Moon", cryMoonArch.PlanetType, campaign.ActiveStarSystemSession.Map.MoonCoord, new WorldSeed(123UL), PlanetBodyKind.Moon, ArchetypeId: cryMoonArch.Id);
        Assert.That(loc.GetPlanetBodyDisplayName(GameContentCatalog.ResolvePlanetArchetype(GameContentCatalog.Default, moonOnlyDesc.Kind, moonOnlyDesc.BodyKind, moonOnlyDesc.ArchetypeId), PlanetBodyKind.Moon), Is.EqualTo("Cryo Ice Moon"));

        Assert.That(campaign.TrySelectPlanet(lavaPlanet.Coord, allowUnexplored: true), Is.True);

        SelectionInspectorSnapshot snapshot = presenter.Inspect(
            campaign,
            MapScale.Planet,
            selectedCoord: campaign.ActivePlanetSession.Settler.Position,
            isFogEnabled: false,
            selectedPlanetUnitId: null,
            selectedSpaceUnitId: null,
            isSettlerSelected: true);

        Assert.That(snapshot.HeaderTooltip, Does.Contain("Molten Magma"));
    }
}
