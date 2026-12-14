using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Space;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Application.Tests;

[TestFixture]
internal sealed class CampaignLedgerPresenterTests
{
    [Test]
    public void ComputeEconomyReflectsLiveCampaignStockpileAndTurnYield()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 2, RevealStartingSlice: true));
        var presenter = new CampaignLedgerPresenter();

        CampaignEconomySnapshot snapshot = presenter.ComputeEconomy(campaign);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(snapshot.Stockpile, Is.EqualTo(campaign.EmpireStockpile.ToYield()));
            Assert.That(snapshot.YieldPerTurn, Is.EqualTo(campaign.CalculateCombinedTurnYield()));
            Assert.That(snapshot.Stockpile.Food, Is.EqualTo(24));
            Assert.That(snapshot.Stockpile.Credits, Is.EqualTo(40));
        }
    }

    [Test]
    public void BuildLedgerRowsProducesStructuredRowsAcrossAllSevenLedgerTabs()
    {
        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(new WorldSeed(4242UL), RivalCount: 2, RevealStartingSlice: true));

        PlanetTurnSession planet = campaign.ActivePlanetSession;
        HexCoord settlerCoord = planet.Settler.Position;
        Assert.That(planet.TrySettle(), Is.True);
        CityMap cityMap = planet.GetOrCreateCityMap(settlerCoord);

        string? unlockableNodeId = null;
        foreach (ProgressionNode node in planet.Progression.Graph.Nodes)
        {
            if (planet.Progression.EvaluateNode(node.Id) == ProgressionNodeStatus.Available)
            {
                unlockableNodeId = node.Id;
                break;
            }
        }

        if (unlockableNodeId is not null)
        {
            _ = planet.TryUnlockProgressionNode(unlockableNodeId);
        }

        var presenter = new CampaignLedgerPresenter();

        using (Assert.EnterMultipleScope())
        {
            IReadOnlyList<LedgerRowViewModel> overview = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Overview,
                MapScale.City,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord,
                activeCityMap: cityMap);
            Assert.That(overview.Any(static row => row.Category == "Map Scale" && row.Item == "City" && row.Status.Contains("City Map", StringComparison.Ordinal)), Is.True);
            Assert.That(overview.Any(static row => row.Category == "Settlement"), Is.True);

            IReadOnlyList<LedgerRowViewModel> economy = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Economy,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord);
            Assert.That(economy.Any(static row => row.Category == "Planetary Resource" && row.Item == "Food"), Is.True);
            Assert.That(economy.Any(static row => row.Category == "Settlement Yield"), Is.True);

            IReadOnlyList<LedgerRowViewModel> sites = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Sites,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord);
            Assert.That(sites.Any(static row => row.Category == "Settlement"), Is.True);
            Assert.That(sites.Any(static row => row.Category == "Star System"), Is.True);

            IReadOnlyList<LedgerRowViewModel> borders = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Borders,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: false,
                selectedCoord: settlerCoord);
            Assert.That(borders.Any(static row => row.Category == "Summary" && row.Item == "Tile-Owned Border Network"), Is.True);

            IReadOnlyList<LedgerRowViewModel> diplomacy = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Diplomacy,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord);
            Assert.That(diplomacy.Any(static row => row.Category == "Sovereign"), Is.True);
            Assert.That(diplomacy.Any(static row => row.Category == "Envoys"), Is.True);

            IReadOnlyList<LedgerRowViewModel> trees = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Trees,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord);
            Assert.That(trees.Count, Is.EqualTo(planet.Progression.Graph.Nodes.Count));
            Assert.That(trees.All(static row => row.ProgressionNodeId is not null && row.NodeStatus is not null), Is.True);
            if (unlockableNodeId is not null)
            {
                Assert.That(trees.Any(row => row.ProgressionNodeId == unlockableNodeId && row.NodeStatus == ProgressionNodeStatus.Unlocked), Is.True);
            }

            IReadOnlyList<LedgerRowViewModel> rankings = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Rankings,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord);
            Assert.That(rankings.Any(static row => row.Category == "Territorial" && row.Item == "Planetary Footprint"), Is.True);
            Assert.That(rankings.Any(static row => row.Category == "Rival Polity"), Is.True);

            planet.Weather.SetWeather(settlerCoord, Civitas.Core.Weather.WeatherKind.Blizzard, remainingTurns: 2);
            IReadOnlyList<LedgerRowViewModel> economyWithBlizzard = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Economy,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: true,
                selectedCoord: settlerCoord);
            Assert.That(economyWithBlizzard.Any(static row => row.Category == "Weather Summary" && row.Status.Contains("Blizzard 1", StringComparison.Ordinal)), Is.True);
            Assert.That(economyWithBlizzard.Any(static row => row.Category == "Weather" && row.Item == "Polar Blizzard"), Is.True);

            // F3 Economy Ledger reports Mine bonus on Moon Helium-3 Craters as +0 before Spaceport and +2 Fusion Fuel after Spaceport.
            HexCoord moonCoord = campaign.HomeStarSystemSession.Map.MoonCoord;
            Assert.That(campaign.TrySelectPlanet(moonCoord), Is.True);
            PlanetTurnSession moon = campaign.ActivePlanetSession;
            moon.Stockpile.AddYields(new ResourceYield(materials: 30, credits: 30));
            HexCoord? heliumCoord = null;
            for (int r = 0; r < moon.Dimensions.Height && !heliumCoord.HasValue; r++)
            {
                for (int c = 0; c < moon.Dimensions.Width; c++)
                {
                    if (moon.GetResourceDeposit(c, r) is { Flavor: ResourceDepositFlavor.Helium3Craters })
                    {
                        heliumCoord = HexCoord.FromOffset(c, r);
                        break;
                    }
                }
            }

            Assert.That(heliumCoord.HasValue, Is.True);
            moon.Fog.RevealRadius(heliumCoord!.Value, 1);
            Assert.That(moon.TryBuildTileImprovement(heliumCoord.Value, Civitas.Core.Improvements.TileImprovementKind.Mine), Is.True);

            IReadOnlyList<LedgerRowViewModel> preSpaceportEco = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Economy,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: false,
                selectedCoord: heliumCoord);
            Assert.That(preSpaceportEco.Any(static row => row.Category == "Tile Improvement" && row.Item == "Mine" && row.Status.StartsWith("+0 ", StringComparison.Ordinal)), Is.True);

            moon.HasSpaceport = true;
            IReadOnlyList<LedgerRowViewModel> postSpaceportEco = presenter.BuildLedgerRows(
                campaign,
                LedgerTabKind.Economy,
                MapScale.Planet,
                isGridVisible: false,
                isFogEnabled: false,
                selectedCoord: heliumCoord);
            Assert.That(postSpaceportEco.Any(static row => row.Category == "Tile Improvement" && row.Item == "Mine" && row.Status.Contains("+2 Fusion Fuel", StringComparison.Ordinal)), Is.True);
        }
    }

    [Test]
    public void BuildRankingsTabFormatsPlanetaryNetOutputWithoutOverflowAtMaxFood()
    {
        var biomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int grassIdx = biomes.FindIndex(static b => b.TerrainType == TerrainKind.Grassland);
        BiomeDefinition origGrass = biomes[grassIdx];
        biomes[grassIdx] = new BiomeDefinition(
            origGrass.Id, origGrass.TerrainType, origGrass.DisplayNameKey,
            origGrass.MovementCost, baseFood: int.MaxValue, baseMaterials: 1,
            origGrass.BaseEnergy, origGrass.BaseCredits, origGrass.Passable, origGrass.Tags);
        var catalog = new GameContentCatalog(
            biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs,
            GameContentCatalog.Default.PlanetArchetypes);

        MultiScaleCampaignSession campaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, RivalCount: 1, RevealStartingSlice: true, ContentCatalog: catalog));
        Assert.That(campaign.HomePlanetSession.TrySettle(), Is.True);

        var presenter = new CampaignLedgerPresenter();
        IReadOnlyList<LedgerRowViewModel> rows = presenter.BuildLedgerRows(
            campaign,
            LedgerTabKind.Rankings,
            MapScale.Planet,
            isGridVisible: false,
            isFogEnabled: true,
            selectedCoord: null);

        LedgerRowViewModel netOutputRow = rows.First(static r => r.Category == "Economic" && r.Item == "Planetary Net Output");
        Assert.That(netOutputRow.Location, Does.StartWith("+"));
        Assert.That(campaign.CalculateCombinedTurnYield().Food, Is.EqualTo(int.MaxValue));

        // Overview ledger renders unit MaxUnitHealth (175/175) instead of hardcoded /100.
        var units = new List<UnitDefinition>(GameContentCatalog.Default.Units);
        int settlerIdx = units.FindIndex(static u => u.Id == "unit.settler");
        UnitDefinition origSettler = units[settlerIdx];
        units[settlerIdx] = new UnitDefinition(
            origSettler.Id, origSettler.UnitType, origSettler.CivilizationId, origSettler.VariantId,
            origSettler.DisplayNameKey, maxHealth: 175, origSettler.MovementPoints, origSettler.SightRange,
            origSettler.AttackStrength, origSettler.DefenseStrength, origSettler.Domain, origSettler.Layer,
            origSettler.Tags, origSettler.SpaceUnitType, origSettler.ActionPoints, origSettler.RecruitmentCost,
            origSettler.ArchetypeId, origSettler.ModelKey, origSettler.EmblemKey);
        var hpCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, units, GameContentCatalog.Default.Sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        MultiScaleCampaignSession hpCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: hpCatalog));
        IReadOnlyList<LedgerRowViewModel> overview = presenter.BuildLedgerRows(
            hpCampaign, LedgerTabKind.Overview, MapScale.Planet, isGridVisible: false, isFogEnabled: true, selectedCoord: null);
        Assert.That(overview.Any(static r => r.Category == "Unit" && r.Status.Contains("HP 175/175", StringComparison.Ordinal)), Is.True);

        // Overview site rows reflect catalog DefenseBonus, VisionRadius, and SpaceMetals/FusionFuel/Exotics upgrade costs.
        var sites = new List<SiteDefinition>(GameContentCatalog.Default.Sites);
        int outpostIdx = sites.FindIndex(static s => s.SiteKind == SpecializedSiteKind.Outpost);
        int smallIdx = sites.FindIndex(static s => s.SiteKind == SpecializedSiteKind.SmallCity);
        SiteDefinition origOutpost = sites[outpostIdx];
        SiteDefinition origSmall = sites[smallIdx];
        sites[outpostIdx] = new SiteDefinition(
            origOutpost.Id, origOutpost.SiteKind, origOutpost.DisplayNameKey,
            origOutpost.BuildCostMaterials, origOutpost.MaintenanceCredits, origOutpost.YieldBonus,
            origOutpost.UnlockTechId, origOutpost.Tags, origOutpost.BuildCost,
            origOutpost.WorkedTileRadius, visionRadius: 6, defenseBonus: 13,
            origOutpost.BorderTariffBonus, origOutpost.IsConcealed, origOutpost.IsRestrictedAccess);
        sites[smallIdx] = new SiteDefinition(
            origSmall.Id, origSmall.SiteKind, origSmall.DisplayNameKey,
            origSmall.BuildCostMaterials, origSmall.MaintenanceCredits, origSmall.YieldBonus,
            origSmall.UnlockTechId, origSmall.Tags,
            new ResourceYield(food: 4, materials: 8, energy: 2, credits: 12, spaceMetals: 3, fusionFuel: 2, exotics: 1),
            origSmall.WorkedTileRadius, origSmall.VisionRadius, origSmall.DefenseBonus,
            origSmall.BorderTariffBonus, origSmall.IsConcealed, origSmall.IsRestrictedAccess);
        var siteCatalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes, units, sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        MultiScaleCampaignSession siteCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: siteCatalog));
        PlanetTurnSession siteSession = siteCampaign.HomePlanetSession;
        siteSession.Stockpile.AddYields(new ResourceYield(materials: 30, credits: 30));
        HexCoord siteCoord = HexCoord.FromOffset(
            (siteSession.Settler.Position.ToOffset().Column + 1) % siteSession.Dimensions.Width,
            siteSession.Settler.Position.ToOffset().Row);
        if (!siteSession.GetTerrain(siteCoord).IsPassableByLandUnit())
        {
            for (int r = 0; r < siteSession.Dimensions.Height; r++)
            {
                for (int c = 0; c < siteSession.Dimensions.Width; c++)
                {
                    if (siteSession.GetTerrain(c, r).IsPassableByLandUnit())
                    {
                        siteCoord = HexCoord.FromOffset(c, r);
                        r = siteSession.Dimensions.Height;
                        break;
                    }
                }
            }
        }

        Assert.That(siteSession.TryEstablishSpecializedSite(siteCoord, SpecializedSiteKind.Outpost), Is.True);
        IReadOnlyList<LedgerRowViewModel> siteOverview = presenter.BuildLedgerRows(
            siteCampaign, LedgerTabKind.Sites, MapScale.Planet, isGridVisible: false, isFogEnabled: false, selectedCoord: siteCoord);
        Assert.That(siteOverview.Any(static r =>
            r.Category == "Specialized Site" &&
            r.Status.Contains("Def +13", StringComparison.Ordinal) &&
            r.Status.Contains("Vis 6", StringComparison.Ordinal) &&
            r.Status.Contains("3SM 2FF 1EX", StringComparison.Ordinal)), Is.True);

        // Selected hex passability & movement cost in Overview ledger honor catalog Forest MovementCost = 5.
        var costBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int forestIdx = costBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Forest);
        BiomeDefinition origForest = costBiomes[forestIdx];
        costBiomes[forestIdx] = new BiomeDefinition(
            origForest.Id, origForest.TerrainType, origForest.DisplayNameKey,
            movementCost: 5, origForest.BaseFood, origForest.BaseMaterials,
            origForest.BaseEnergy, origForest.BaseCredits, passable: true, origForest.Tags);
        var costCatalog = new GameContentCatalog(
            costBiomes, units, sites,
            GameContentCatalog.Default.Techs, GameContentCatalog.Default.PlanetArchetypes);
        MultiScaleCampaignSession costCampaign = AsyncCampaignGeneratorService.GenerateSynchronously(
            new CampaignGenerationRequest(WorldSeed.Default, PlanetDimensions: new HexMapDimensions(16, 10, true), RivalCount: 0, RevealStartingSlice: true, ContentCatalog: costCatalog));
        PlanetTurnSession costSession = costCampaign.HomePlanetSession;
        HexCoord? forestCoord = null;
        for (int r = 0; r < costSession.Dimensions.Height && !forestCoord.HasValue; r++)
        {
            for (int c = 0; c < costSession.Dimensions.Width; c++)
            {
                if (costSession.GetTerrain(c, r) == TerrainKind.Forest)
                {
                    forestCoord = HexCoord.FromOffset(c, r);
                    break;
                }
            }
        }

        Assert.That(forestCoord.HasValue, Is.True);
        IReadOnlyList<LedgerRowViewModel> forestOverview = presenter.BuildLedgerRows(
            costCampaign, LedgerTabKind.Overview, MapScale.Planet, isGridVisible: false, isFogEnabled: false, selectedCoord: forestCoord);
        Assert.That(forestOverview.Any(static r => r.Category == "Selected Hex" && r.Status.Contains("Cost 5 MP", StringComparison.Ordinal)), Is.True);
    }

    [Test]
    public void SitesTabUsesOffWorldDimensionsAndTreesTabResolvesCustomTechLocalization()
    {
        var techs = new List<TechDefinition>(GameContentCatalog.Default.Techs)
        {
            new("tech_plasma_forging", "tech.plasma_forging", ProgressionEra.Space, 75),
        };
        var planets = new List<PlanetArchetypeDefinition>(GameContentCatalog.Default.PlanetArchetypes);
        int marsIdx = planets.FindIndex(static p => p.Id == "planet.mars");
        PlanetArchetypeDefinition origMars = planets[marsIdx];
        planets[marsIdx] = new PlanetArchetypeDefinition(
            origMars.Id, origMars.PlanetType, origMars.DisplayNameKey,
            defaultWidth: 14, defaultHeight: 9, origMars.HasAtmosphere, origMars.HasOcean,
            origMars.AllowedBiomeIds, origMars.Tags, origMars.BodyKind);
        var catalog = new GameContentCatalog(
            GameContentCatalog.Default.Biomes,
            GameContentCatalog.Default.Units,
            GameContentCatalog.Default.Sites,
            techs,
            planets);

        var locOverrides = new Dictionary<CivitasLanguage, IReadOnlyDictionary<string, string>>
        {
            [CivitasLanguage.English] = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["tech.plasma_forging"] = "Plasma Forging",
            },
        };
        var loc = new EmbeddedJsonLocalizationService(CivitasLanguage.English, locOverrides);
        var presenter = new CampaignLedgerPresenter(loc);

        var campaign = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(22, 14, wrapsEastWest: true),
            new HexMapDimensions(14, 14, wrapsEastWest: false),
            new HexMapDimensions(16, 12, wrapsEastWest: false),
            new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 500),
            rivalCount: 0,
            contentCatalog: catalog);

        HexCoord marsCoord = campaign.HomeStarSystemSession.Map.MarsCoord!.Value;
        Assert.That(campaign.TrySelectPlanet(marsCoord), Is.True);
        Assert.That(campaign.ActivePlanetSession.Dimensions, Is.EqualTo(new HexMapDimensions(14, 9, wrapsEastWest: true)));

        HexCoord marsStart = campaign.ActivePlanetSession.Settler.Position;
        (int mCol, int mRow) = marsStart.ToOffset();
        Assert.That(campaign.ActivePlanetSession.TrySettle(), Is.True);

        IReadOnlyList<LedgerRowViewModel> sites = presenter.BuildLedgerRows(
            campaign, LedgerTabKind.Sites, MapScale.Planet, isGridVisible: false, isFogEnabled: true, selectedCoord: marsStart);
        string expectedCoord = $"({mCol}, {mRow})";
        Assert.That(sites.Any(r => r.Category == "Settlement" && r.Location == expectedCoord), Is.True);

        IReadOnlyList<LedgerRowViewModel> trees = presenter.BuildLedgerRows(
            campaign, LedgerTabKind.Trees, MapScale.Planet, isGridVisible: false, isFogEnabled: true, selectedCoord: null);
        LedgerRowViewModel plasmaRow = trees.First(static r => r.ProgressionNodeId == "tech_plasma_forging");
        Assert.That(plasmaRow.Item, Does.Contain("Plasma Forging"));
        Assert.That(plasmaRow.Status, Does.Contain("Plasma Forging"));

        // Built-in tech honors German translation and catalog displayNameKey overrides, and Economy surveyed biomes honor catalog passability/MP.
        var germanLoc = new EmbeddedJsonLocalizationService(CivitasLanguage.German);
        var germanPresenter = new CampaignLedgerPresenter(germanLoc);
        IReadOnlyList<LedgerRowViewModel> germanTrees = germanPresenter.BuildLedgerRows(
            campaign, LedgerTabKind.Trees, MapScale.Planet, isGridVisible: false, isFogEnabled: true, selectedCoord: null);
        LedgerRowViewModel agRow = germanTrees.First(static r => r.ProgressionNodeId == DefaultProgressionCatalog.AgricultureNodeId);
        Assert.That(agRow.Item, Does.Contain("Landwirtschaft"));

        var overrideBiomes = new List<BiomeDefinition>(GameContentCatalog.Default.Biomes);
        int mtnIdx = overrideBiomes.FindIndex(static b => b.TerrainType == TerrainKind.Mountain);
        BiomeDefinition origMtn = overrideBiomes[mtnIdx];
        overrideBiomes[mtnIdx] = new BiomeDefinition(origMtn.Id, origMtn.TerrainType, origMtn.DisplayNameKey, 3, origMtn.BaseFood, origMtn.BaseMaterials, origMtn.BaseEnergy, origMtn.BaseCredits, passable: true, origMtn.Tags);
        var overrideTechs = new List<TechDefinition>(GameContentCatalog.Default.Techs);
        int agIdx = overrideTechs.FindIndex(static t => t.Id == DefaultProgressionCatalog.AgricultureNodeId);
        TechDefinition origAg = overrideTechs[agIdx];
        overrideTechs[agIdx] = new TechDefinition(origAg.Id, "tech.ag_custom_override", origAg.Era, origAg.ResearchCost, origAg.PrerequisiteTechIds, origAg.UnlocksUnitIds, origAg.UnlocksSiteIds, origAg.Tags);
        var ecoOverrideCatalog = new GameContentCatalog(overrideBiomes, GameContentCatalog.Default.Units, GameContentCatalog.Default.Sites, overrideTechs, GameContentCatalog.Default.PlanetArchetypes);
        var overrideLoc = new EmbeddedJsonLocalizationService(
            CivitasLanguage.English,
            new Dictionary<CivitasLanguage, IReadOnlyDictionary<string, string>>
            {
                [CivitasLanguage.English] = new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["tech.ag_custom_override"] = "Hydroponic Cultivation",
                },
            });
        var ecoSession = new MultiScaleCampaignSession(
            WorldSeed.Default,
            new HexMapDimensions(16, 10, wrapsEastWest: true),
            new HexMapDimensions(14, 14, wrapsEastWest: false),
            new HexMapDimensions(16, 12, wrapsEastWest: false),
            new ResourceStockpile(food: 50, materials: 50, energy: 50, credits: 200),
            rivalCount: 0,
            contentCatalog: ecoOverrideCatalog);
        HexCoord mtnCoord = HexCoord.FromOffset(
            (ecoSession.HomePlanetSession.Settler.Position.ToOffset().Column + 1) % 16,
            ecoSession.HomePlanetSession.Settler.Position.ToOffset().Row);
        ecoSession.HomePlanetSession.RestoreState(
            ecoSession.HomePlanetSession.TurnNumber,
            ecoSession.HomePlanetSession.Stockpile.ToYield(),
            [(mtnCoord, TerrainKind.Mountain)],
            [],
            ecoSession.HomePlanetSession.Sites.AllSites,
            ecoSession.HomePlanetSession.Units,
            [],
            [],
            [],
            []);
        var overridePresenter = new CampaignLedgerPresenter(overrideLoc);
        IReadOnlyList<LedgerRowViewModel> ecoRows = overridePresenter.BuildLedgerRows(
            ecoSession, LedgerTabKind.Economy, MapScale.Planet, isGridVisible: false, isFogEnabled: false, selectedCoord: null);
        Assert.That(ecoRows.Any(static r => r.Category == "Surveyed Biome" && r.Item == "Mountains" && r.Status == "Passable (3 MP)"), Is.True);
        IReadOnlyList<LedgerRowViewModel> overrideTrees = overridePresenter.BuildLedgerRows(
            ecoSession, LedgerTabKind.Trees, MapScale.Planet, isGridVisible: false, isFogEnabled: true, selectedCoord: null);
        Assert.That(overrideTrees.First(static r => r.ProgressionNodeId == DefaultProgressionCatalog.AgricultureNodeId).Item, Does.Contain("Hydroponic Cultivation"));
    }

    [Test]
    public void GuardClausesThrowArgumentNullExceptionOnNullCampaign()
    {
        var presenter = new CampaignLedgerPresenter();

        Assert.Throws<ArgumentNullException>(() => presenter.ComputeEconomy(null!));
        Assert.Throws<ArgumentNullException>(() =>
            presenter.BuildLedgerRows(null!, LedgerTabKind.Overview, MapScale.Planet, false, true, null));
    }
}
