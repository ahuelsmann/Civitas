using Civitas.Application.Presentation;
using Civitas.Application.Services;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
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
    public void GuardClausesThrowArgumentNullExceptionOnNullCampaign()
    {
        var presenter = new CampaignLedgerPresenter();

        Assert.Throws<ArgumentNullException>(() => presenter.ComputeEconomy(null!));
        Assert.Throws<ArgumentNullException>(() =>
            presenter.BuildLedgerRows(null!, LedgerTabKind.Overview, MapScale.Planet, false, true, null));
    }
}
