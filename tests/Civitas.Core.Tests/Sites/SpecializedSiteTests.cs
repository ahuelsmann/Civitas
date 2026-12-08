using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Sites;

[TestFixture]
internal sealed class SpecializedSiteTests
{
    private static TerrainKind[] CreateGrasslandTerrain(HexMapDimensions dimensions)
    {
        var terrain = new TerrainKind[dimensions.TotalTiles];
        Array.Fill(terrain, TerrainKind.Grassland);
        return terrain;
    }

    [Test]
    public void CatalogAndEnumsCoverAllEightSiteKindsWithValidatedSpecs()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(SpecializedSiteKindExtensions.All, Has.Count.EqualTo(8));
            Assert.That(SpecializedSiteCatalog.All, Has.Count.EqualTo(8));

            foreach (SpecializedSiteKind kind in SpecializedSiteKindExtensions.All)
            {
                SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(kind);
                Assert.That(spec.Kind, Is.EqualTo(kind));
                Assert.That(spec.DisplayName, Is.Not.Null.And.Not.Empty);
                Assert.That(kind.GetDisplayName(), Is.EqualTo(spec.DisplayName));
                Assert.That(spec.BuildCost.Total, Is.GreaterThan(0));
            }

            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.Outpost).UpgradeTarget, Is.EqualTo(SpecializedSiteKind.SmallCity));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.SmallCity).UpgradeTarget, Is.EqualTo(SpecializedSiteKind.LargeCity));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.LargeCity).UpgradeTarget, Is.Null);
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.LargeCity).WorkedTileRadius, Is.EqualTo(2));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.BorderPost).BorderTariffBonus, Is.GreaterThan(0));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.IndustrialDistrict).BaseYieldPerTurn.Materials, Is.GreaterThanOrEqualTo(5));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.IndustrialDistrict).BaseYieldPerTurn.Energy, Is.GreaterThanOrEqualTo(3));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.SecretResearchFacility).IsConcealed, Is.True);
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.SecretResearchFacility).IsRestrictedAccess, Is.True);
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.SecretResearchFacility).BaseYieldPerTurn.Exotics, Is.GreaterThan(0));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.IntelligenceHeadquarters).VisionRadius, Is.GreaterThanOrEqualTo(5));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.IntelligenceHeadquarters).IsRestrictedAccess, Is.True);
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.MilitaryZone).DefenseBonus, Is.GreaterThanOrEqualTo(10));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.MilitaryZone).GarrisonUpkeepCredits, Is.GreaterThan(0));
            Assert.That(SpecializedSiteCatalog.GetSpec(SpecializedSiteKind.MilitaryZone).IsRestrictedAccess, Is.True);

            Assert.That(SpecializedSiteCatalog.TryGetUpgradeCost(SpecializedSiteKind.Outpost, out ResourceYield outpostUpgradeCost), Is.True);
            Assert.That(outpostUpgradeCost, Is.EqualTo(new ResourceYield(food: 2, materials: 4, energy: 2, credits: 6)));

            Assert.That(SpecializedSiteCatalog.TryGetUpgradeCost(SpecializedSiteKind.SmallCity, out ResourceYield cityUpgradeCost), Is.True);
            Assert.That(cityUpgradeCost, Is.EqualTo(new ResourceYield(food: 2, materials: 6, energy: 4, credits: 10)));

            Assert.That(SpecializedSiteCatalog.TryGetUpgradeCost(SpecializedSiteKind.LargeCity, out ResourceYield noneCost), Is.False);
            Assert.That(noneCost, Is.EqualTo(ResourceYield.Zero));

            Assert.Throws<ArgumentOutOfRangeException>(() => SpecializedSiteCatalog.GetSpec((SpecializedSiteKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((SpecializedSiteKind)99).GetDisplayName());
            Assert.Throws<ArgumentOutOfRangeException>(() => SpecializedSiteCatalog.TryGetUpgradeCost((SpecializedSiteKind)99, out _));
        }
    }

    [Test]
    public void SpecAndStateConstructorsValidateAllInvariants()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                (SpecializedSiteKind)99, "Bad", ResourceYield.Zero, ResourceYield.Zero, 0, 1, 0, 0, false, false));
            Assert.Throws<ArgumentException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, " ", ResourceYield.Zero, ResourceYield.Zero, 0, 1, 0, 0, false, false));
            Assert.Throws<ArgumentNullException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, null!, ResourceYield.Zero, ResourceYield.Zero, 0, 1, 0, 0, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, "Outpost", ResourceYield.Zero, ResourceYield.Zero, -1, 1, 0, 0, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, "Outpost", ResourceYield.Zero, ResourceYield.Zero, 0, -1, 0, 0, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, "Outpost", ResourceYield.Zero, ResourceYield.Zero, 0, 1, -1, 0, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, "Outpost", ResourceYield.Zero, ResourceYield.Zero, 0, 1, 0, -1, false, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, "Outpost", ResourceYield.Zero, ResourceYield.Zero, 0, 1, 0, 0, false, false, (SpecializedSiteKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteSpec(
                SpecializedSiteKind.Outpost, "Outpost", ResourceYield.Zero, ResourceYield.Zero, 0, 1, 0, 0, false, false, null, -1));

            HexCoord pos = HexCoord.FromOffset(2, 3);
            var state = new SpecializedSiteState(1, SpecializedSiteKind.SecretResearchFacility, "civ-a", pos, "Area 51", 3, isConcealed: true);
            Assert.That(state.Id, Is.EqualTo(1));
            Assert.That(state.Kind, Is.EqualTo(SpecializedSiteKind.SecretResearchFacility));
            Assert.That(state.OwnerCivId, Is.EqualTo("civ-a"));
            Assert.That(state.Position, Is.EqualTo(pos));
            Assert.That(state.Name, Is.EqualTo("Area 51"));
            Assert.That(state.FoundedTurn, Is.EqualTo(3));
            Assert.That(state.IsConcealed, Is.True);
            Assert.That(state.IsRevealedToRivals, Is.False);

            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteState(0, SpecializedSiteKind.Outpost, "civ-a", pos, "Site", 1, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteState(1, (SpecializedSiteKind)99, "civ-a", pos, "Site", 1, false));
            Assert.Throws<ArgumentException>(() => new SpecializedSiteState(1, SpecializedSiteKind.Outpost, " ", pos, "Site", 1, false));
            Assert.Throws<ArgumentNullException>(() => new SpecializedSiteState(1, SpecializedSiteKind.Outpost, null!, pos, "Site", 1, false));
            Assert.Throws<ArgumentException>(() => new SpecializedSiteState(1, SpecializedSiteKind.Outpost, "civ-a", pos, " ", 1, false));
            Assert.Throws<ArgumentNullException>(() => new SpecializedSiteState(1, SpecializedSiteKind.Outpost, "civ-a", pos, null!, 1, false));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteState(1, SpecializedSiteKind.Outpost, "civ-a", pos, "Site", 0, false));
        }
    }

    [Test]
    public void RegistryEnforcesPlacementRulesAtomicSpendingAndUpgrades()
    {
        var dimensions = new HexMapDimensions(width: 12, height: 8, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        terrain[(2 * dimensions.Width) + 1] = TerrainKind.Ocean;
        terrain[(2 * dimensions.Width) + 2] = TerrainKind.Coast;
        terrain[(2 * dimensions.Width) + 3] = TerrainKind.Mountain;
        terrain[(4 * dimensions.Width) + 4] = TerrainKind.Forest;
        terrain[(4 * dimensions.Width) + 5] = TerrainKind.Hills;

        var registry = new SpecializedSiteRegistry(dimensions, terrain);
        terrain[(4 * dimensions.Width) + 4] = TerrainKind.Ocean;

        var stockpile = new ResourceStockpile(food: 20, materials: 40, energy: 20, credits: 60);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentNullException>(() => new SpecializedSiteRegistry(null!, terrain));
            Assert.Throws<ArgumentException>(() => new SpecializedSiteRegistry(dimensions, [TerrainKind.Grassland]));
            TerrainKind[] badTerrain = CreateGrasslandTerrain(dimensions);
            badTerrain[0] = (TerrainKind)99;
            Assert.Throws<ArgumentOutOfRangeException>(() => new SpecializedSiteRegistry(dimensions, badTerrain));

            Assert.That(registry.Count, Is.Zero);
            Assert.That(registry.AllSites, Is.Empty);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(1, 2), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(2, 2), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(3, 2), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(0, -1), SpecializedSiteKind.Outpost), Is.False);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(4, 4), (SpecializedSiteKind)99), Is.False);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(4, 4), SpecializedSiteKind.Outpost, new ResourceStockpile()), Is.False);
            Assert.That(registry.CanEstablishSite(HexCoord.FromOffset(4, 4), SpecializedSiteKind.Outpost, stockpile), Is.True);

            Assert.Throws<ArgumentException>(() => registry.TryEstablishSite(" ", HexCoord.FromOffset(4, 4), SpecializedSiteKind.Outpost, 1, stockpile));
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.TryEstablishSite("civ-1", HexCoord.FromOffset(4, 4), SpecializedSiteKind.Outpost, 0, stockpile));
            Assert.Throws<ArgumentNullException>(() => registry.TryEstablishSite("civ-1", HexCoord.FromOffset(4, 4), SpecializedSiteKind.Outpost, 1, null!));
            Assert.Throws<ArgumentOutOfRangeException>(() => registry.TryEstablishSite("civ-1", HexCoord.FromOffset(4, 4), (SpecializedSiteKind)99, 1, stockpile));

            // Fail atomically on impassable, out-of-bounds, and insufficient funds.
            var poorStockpile = new ResourceStockpile(food: 2, materials: 4, credits: 5);
            Assert.That(registry.TryEstablishSite("civ-1", HexCoord.FromOffset(1, 2), SpecializedSiteKind.Outpost, 1, stockpile), Is.False);
            Assert.That(registry.TryEstablishSite("civ-1", HexCoord.FromOffset(0, -1), SpecializedSiteKind.Outpost, 1, stockpile), Is.False);
            Assert.That(registry.TryEstablishSite("civ-1", HexCoord.FromOffset(4, 4), SpecializedSiteKind.Outpost, 1, poorStockpile), Is.False);
            Assert.That(poorStockpile.Get(ResourceKind.Credits), Is.EqualTo(5));
            Assert.That(stockpile.Get(ResourceKind.Credits), Is.EqualTo(60));

            // Establish Outpost on Forest tile via wrapped coordinate (-8, 4) -> canonical (4, 4).
            HexCoord wrappedCoord = HexCoord.FromOffset(-8, 4);
            HexCoord canonicalCoord = HexCoord.FromOffset(4, 4);
            Assert.That(registry.TryEstablishSite("civ-1", wrappedCoord, SpecializedSiteKind.Outpost, 2, stockpile, null, out SpecializedSiteState? outpost), Is.True);
            Assert.That(outpost, Is.Not.Null);
            Assert.That(outpost!.Position, Is.EqualTo(canonicalCoord));
            Assert.That(outpost.Name, Is.EqualTo("Outpost (4, 4)"));
            Assert.That(registry.Count, Is.EqualTo(1));
            Assert.That(registry.TryGetSiteAt(canonicalCoord, out SpecializedSiteState? fetched), Is.True);
            Assert.That(fetched, Is.EqualTo(outpost));
            Assert.That(registry.TryGetSiteById(outpost.Id, out SpecializedSiteState? fetchedById), Is.True);
            Assert.That(fetchedById, Is.EqualTo(outpost));
            Assert.That(registry.TryGetSiteAt(HexCoord.FromOffset(0, -1), out _), Is.False);
            Assert.That(registry.TryGetSiteById(999, out _), Is.False);

            // Reject duplicate placement on occupied tile.
            Assert.That(registry.CanEstablishSite(canonicalCoord, SpecializedSiteKind.BorderPost), Is.False);
            Assert.That(registry.TryEstablishSite("civ-1", canonicalCoord, SpecializedSiteKind.BorderPost, 2, stockpile), Is.False);

            // Upgrade Outpost -> SmallCity -> LargeCity and keep default naming synced.
            Assert.Throws<ArgumentNullException>(() => registry.TryUpgradeSite(canonicalCoord, null!));
            Assert.That(registry.TryUpgradeSite(HexCoord.FromOffset(0, -1), stockpile), Is.False);
            Assert.That(registry.TryUpgradeSite(HexCoord.FromOffset(5, 4), stockpile), Is.False);
            Assert.That(registry.TryUpgradeSite(canonicalCoord, new ResourceStockpile()), Is.False);

            Assert.That(registry.TryUpgradeSite(canonicalCoord, stockpile, out SpecializedSiteState? smallCity), Is.True);
            Assert.That(smallCity!.Kind, Is.EqualTo(SpecializedSiteKind.SmallCity));
            Assert.That(smallCity.Name, Is.EqualTo("Small City (4, 4)"));

            Assert.That(registry.TryUpgradeSite(canonicalCoord, stockpile, out SpecializedSiteState? largeCity), Is.True);
            Assert.That(largeCity!.Kind, Is.EqualTo(SpecializedSiteKind.LargeCity));
            Assert.That(largeCity.Name, Is.EqualTo("Large City (4, 4)"));
            Assert.That(registry.TryUpgradeSite(canonicalCoord, stockpile), Is.False);

            // Custom-named Outpost preserves its custom name when upgraded.
            HexCoord hillsCoord = HexCoord.FromOffset(5, 4);
            Assert.That(registry.TryEstablishSite("civ-1", hillsCoord, SpecializedSiteKind.Outpost, 3, stockpile, "  New Haven  ", out SpecializedSiteState? customOutpost), Is.True);
            Assert.That(customOutpost!.Name, Is.EqualTo("New Haven"));
            Assert.That(registry.TryUpgradeSite(hillsCoord, stockpile, out SpecializedSiteState? customCity), Is.True);
            Assert.That(customCity!.Name, Is.EqualTo("New Haven"));
            Assert.That(customCity.Kind, Is.EqualTo(SpecializedSiteKind.SmallCity));
        }
    }

    [Test]
    public void RegistryFiltersConcealedArea51SitesAndComputesYieldsTariffsAndDefense()
    {
        var dimensions = new HexMapDimensions(width: 14, height: 10, wrapsEastWest: true);
        TerrainKind[] terrain = CreateGrasslandTerrain(dimensions);
        var registry = new SpecializedSiteRegistry(dimensions, terrain);
        var stockpile = new ResourceStockpile(food: 50, materials: 100, energy: 60, credits: 200);

        HexCoord area51Coord = HexCoord.FromOffset(2, 2);
        HexCoord borderPostCoord = HexCoord.FromOffset(4, 2);
        HexCoord militaryCoord = HexCoord.FromOffset(6, 2);
        HexCoord intelCoord = HexCoord.FromOffset(8, 2);
        HexCoord rivalArea51Coord = HexCoord.FromOffset(10, 5);

        Assert.That(registry.TryEstablishSite("player", area51Coord, SpecializedSiteKind.SecretResearchFacility, 1, stockpile), Is.True);
        Assert.That(registry.TryEstablishSite("player", borderPostCoord, SpecializedSiteKind.BorderPost, 1, stockpile), Is.True);
        Assert.That(registry.TryEstablishSite("player", militaryCoord, SpecializedSiteKind.MilitaryZone, 1, stockpile), Is.True);
        Assert.That(registry.TryEstablishSite("player", intelCoord, SpecializedSiteKind.IntelligenceHeadquarters, 1, stockpile), Is.True);
        Assert.That(registry.TryEstablishSite("rival", rivalArea51Coord, SpecializedSiteKind.SecretResearchFacility, 1, stockpile), Is.True);

        var rivalFog = new FogGrid(dimensions);
        rivalFog.RevealRadius(borderPostCoord, 0);
        rivalFog.RevealRadius(area51Coord, 0);

        using (Assert.EnterMultipleScope())
        {
            Assert.Throws<ArgumentException>(() => registry.GetSitesVisibleTo(" ", rivalFog));
            Assert.Throws<ArgumentNullException>(() => registry.GetSitesVisibleTo("rival", null!));
            Assert.Throws<ArgumentException>(() => registry.GetSitesVisibleTo("rival", new FogGrid(new HexMapDimensions(4, 4))));
            Assert.Throws<ArgumentException>(() => registry.GetSitesByOwner(" "));
            Assert.Throws<ArgumentException>(() => registry.HasCounterIntelligence(" "));
            Assert.Throws<ArgumentException>(() => registry.CalculateTotalBorderTariffBonus(" "));
            Assert.Throws<ArgumentException>(() => registry.CalculateTotalGarrisonUpkeep(" "));
            Assert.Throws<ArgumentException>(() => registry.GetTotalDefenseBonus(" "));

            // Owner always sees all own sites including concealed Area 51.
            IReadOnlyList<SpecializedSiteState> playerOwnSites = registry.GetSitesByOwner("player");
            Assert.That(playerOwnSites, Has.Count.EqualTo(4));
            IReadOnlyList<SpecializedSiteState> visibleToPlayer = registry.GetSitesVisibleTo("player", new FogGrid(dimensions));
            Assert.That(visibleToPlayer, Has.Count.EqualTo(4));

            // Rival without counter-intel sees revealed BorderPost, NOT concealed Area 51, and NOT unexplored MilitaryZone.
            IReadOnlyList<SpecializedSiteState> rivalStd = registry.GetSitesVisibleTo("rival", rivalFog, hasCounterIntel: false);
            Assert.That(rivalStd.Select(static s => s.Position), Is.EquivalentTo(new[] { borderPostCoord, rivalArea51Coord }));

            // Rival WITH counter-intel detects revealed Area 51, still cannot see Unexplored MilitaryZone/IntelHQ.
            IReadOnlyList<SpecializedSiteState> rivalCounter = registry.GetSitesVisibleTo("rival", rivalFog, hasCounterIntel: true);
            Assert.That(rivalCounter.Select(static s => s.Position), Is.EquivalentTo(new[] { area51Coord, borderPostCoord, rivalArea51Coord }));

            // Exposing concealed site marks it visible even without counter-intel.
            Assert.That(registry.TryRevealConcealedSite(HexCoord.FromOffset(0, -1)), Is.False);
            Assert.That(registry.TryRevealConcealedSite(borderPostCoord), Is.False);
            Assert.That(registry.TryRevealConcealedSite(area51Coord), Is.True);
            Assert.That(registry.TryRevealConcealedSite(area51Coord), Is.False);
            IReadOnlyList<SpecializedSiteState> rivalAfterExpose = registry.GetSitesVisibleTo("rival", rivalFog, hasCounterIntel: false);
            Assert.That(rivalAfterExpose.Select(static s => s.Position), Is.EquivalentTo(new[] { area51Coord, borderPostCoord, rivalArea51Coord }));

            // Counter-intelligence & defense/tariff/upkeep queries.
            Assert.That(registry.HasCounterIntelligence("player"), Is.True);
            Assert.That(registry.HasCounterIntelligence("rival"), Is.False);
            Assert.That(registry.CalculateSiteBonusYield(HexCoord.FromOffset(0, 0)), Is.EqualTo(ResourceYield.Zero));
            Assert.That(registry.CalculateSiteBonusYield(borderPostCoord), Is.EqualTo(new ResourceYield(credits: 4)));
            Assert.That(registry.CalculateSiteBonusYield(area51Coord), Is.EqualTo(new ResourceYield(energy: 2, credits: 4, exotics: 1)));
            Assert.That(registry.CalculateTotalBorderTariffBonus("player"), Is.EqualTo(3));
            Assert.That(registry.CalculateTotalGarrisonUpkeep("player"), Is.EqualTo(2));
            Assert.That(registry.GetDefenseBonusAt(militaryCoord), Is.EqualTo(10));
            Assert.That(registry.GetDefenseBonusAt(HexCoord.FromOffset(0, 0)), Is.Zero);
            Assert.That(registry.GetTotalDefenseBonus("player"), Is.EqualTo(25));
        }
    }
}
