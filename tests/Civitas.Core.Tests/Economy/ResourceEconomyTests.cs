using Civitas.Core.Economy;
using NUnit.Framework;

namespace Civitas.Core.Tests.Economy;

[TestFixture]
internal sealed class ResourceEconomyTests
{
    [Test]
    public void ResourceKindClassifiesLayersDisplayNamesAndRejectsInvalidValues()
    {
        using (Assert.EnterMultipleScope())
        {
            Assert.That(ResourceKindExtensions.All, Has.Count.EqualTo(7));
            Assert.That(ResourceStockpile.AllKinds, Is.EqualTo(ResourceKindExtensions.All));

            Assert.That(ResourceKind.Food.GetLayer(), Is.EqualTo(ResourceLayer.Planet));
            Assert.That(ResourceKind.Materials.GetLayer(), Is.EqualTo(ResourceLayer.Planet));
            Assert.That(ResourceKind.Energy.GetLayer(), Is.EqualTo(ResourceLayer.Planet));
            Assert.That(ResourceKind.Credits.GetLayer(), Is.EqualTo(ResourceLayer.Planet));

            Assert.That(ResourceKind.SpaceMetals.GetLayer(), Is.EqualTo(ResourceLayer.Space));
            Assert.That(ResourceKind.FusionFuel.GetLayer(), Is.EqualTo(ResourceLayer.Space));
            Assert.That(ResourceKind.Exotics.GetLayer(), Is.EqualTo(ResourceLayer.Space));

            foreach (ResourceKind kind in ResourceKindExtensions.All)
            {
                bool expectedPlanet = kind is ResourceKind.Food or ResourceKind.Materials or ResourceKind.Energy or ResourceKind.Credits;
                Assert.That(kind.IsPlanetary(), Is.EqualTo(expectedPlanet));
                Assert.That(kind.IsSpace(), Is.EqualTo(!expectedPlanet));
                Assert.That(kind.GetDisplayName(), Is.Not.Null.And.Not.Empty);
            }

            Assert.That(ResourceKind.Food.GetDisplayName(), Is.EqualTo("Food"));
            Assert.That(ResourceKind.Materials.GetDisplayName(), Is.EqualTo("Materials"));
            Assert.That(ResourceKind.Energy.GetDisplayName(), Is.EqualTo("Energy"));
            Assert.That(ResourceKind.Credits.GetDisplayName(), Is.EqualTo("Credits"));
            Assert.That(ResourceKind.SpaceMetals.GetDisplayName(), Is.EqualTo("Space Metals"));
            Assert.That(ResourceKind.FusionFuel.GetDisplayName(), Is.EqualTo("Fusion Fuel"));
            Assert.That(ResourceKind.Exotics.GetDisplayName(), Is.EqualTo("Exotics"));

            var invalid = (ResourceKind)99;
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.GetLayer());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.IsPlanetary());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.IsSpace());
            Assert.Throws<ArgumentOutOfRangeException>(() => invalid.GetDisplayName());
        }
    }

    [Test]
    public void ResourceYieldValidatesNonNegativeAmountsSumsAndGuardsOverflow()
    {
        var a = new ResourceYield(food: 3, materials: 2, energy: 1, credits: 4, spaceMetals: 5, fusionFuel: 6, exotics: 7);
        var b = new ResourceYield(food: 1, materials: 2, energy: 3, credits: 4, spaceMetals: 1, fusionFuel: 2, exotics: 3);
        ResourceYield sum = a + b;

        using (Assert.EnterMultipleScope())
        {
            Assert.That(ResourceYield.Zero.Total, Is.Zero);
            Assert.That(ResourceYield.Zero.TotalPlanetary, Is.Zero);
            Assert.That(ResourceYield.Zero.TotalSpace, Is.Zero);

            Assert.That(a.TotalPlanetary, Is.EqualTo(10));
            Assert.That(a.TotalSpace, Is.EqualTo(18));
            Assert.That(a.Total, Is.EqualTo(28));

            Assert.That(sum.Food, Is.EqualTo(4));
            Assert.That(sum.Materials, Is.EqualTo(4));
            Assert.That(sum.Energy, Is.EqualTo(4));
            Assert.That(sum.Credits, Is.EqualTo(8));
            Assert.That(sum.SpaceMetals, Is.EqualTo(6));
            Assert.That(sum.FusionFuel, Is.EqualTo(8));
            Assert.That(sum.Exotics, Is.EqualTo(10));

            Assert.That(a.Get(ResourceKind.Food), Is.EqualTo(3));
            Assert.That(a.Get(ResourceKind.Materials), Is.EqualTo(2));
            Assert.That(a.Get(ResourceKind.Energy), Is.EqualTo(1));
            Assert.That(a.Get(ResourceKind.Credits), Is.EqualTo(4));
            Assert.That(a.Get(ResourceKind.SpaceMetals), Is.EqualTo(5));
            Assert.That(a.Get(ResourceKind.FusionFuel), Is.EqualTo(6));
            Assert.That(a.Get(ResourceKind.Exotics), Is.EqualTo(7));

            foreach (ResourceKind kind in ResourceKindExtensions.All)
            {
                ResourceYield single = ResourceYield.For(kind, 9);
                Assert.That(single.Get(kind), Is.EqualTo(9));
                Assert.That(single.Total, Is.EqualTo(9));

                ResourceYield added = ResourceYield.Zero.WithAdded(kind, 5);
                Assert.That(added.Get(kind), Is.EqualTo(5));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(food: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(materials: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(energy: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(credits: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(spaceMetals: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(fusionFuel: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceYield(exotics: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ResourceYield.For(ResourceKind.Food, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => ResourceYield.For((ResourceKind)99, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.Get((ResourceKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => a.WithAdded(ResourceKind.Energy, -1));

            foreach (ResourceKind kind in ResourceKindExtensions.All)
            {
                ResourceYield maxed = ResourceYield.For(kind, int.MaxValue);
                ResourceYield one = ResourceYield.For(kind, 1);
                Assert.Throws<OverflowException>(() => _ = maxed + one);
            }

            Assert.Throws<OverflowException>(() => _ = new ResourceYield(food: int.MaxValue, materials: 1).TotalPlanetary);
            Assert.Throws<OverflowException>(() => _ = new ResourceYield(spaceMetals: int.MaxValue, fusionFuel: 1).TotalSpace);
            Assert.Throws<OverflowException>(() => _ = new ResourceYield(food: int.MaxValue, spaceMetals: 1).Total);
        }
    }

    [Test]
    public void ResourceStockpileSupportsAddSpendYieldsCloningAndAtomicOverflowGuards()
    {
        var stockpile = new ResourceStockpile(food: 10, materials: 5, energy: 2, credits: 20, spaceMetals: 3, fusionFuel: 4, exotics: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(stockpile.Get(ResourceKind.Food), Is.EqualTo(10));
            Assert.That(stockpile.Get(ResourceKind.Materials), Is.EqualTo(5));
            Assert.That(stockpile.Get(ResourceKind.Energy), Is.EqualTo(2));
            Assert.That(stockpile.Get(ResourceKind.Credits), Is.EqualTo(20));
            Assert.That(stockpile.Get(ResourceKind.SpaceMetals), Is.EqualTo(3));
            Assert.That(stockpile.Get(ResourceKind.FusionFuel), Is.EqualTo(4));
            Assert.That(stockpile.Get(ResourceKind.Exotics), Is.EqualTo(1));

            stockpile.Add(ResourceKind.Food, 0);
            stockpile.Add(ResourceKind.Food, 4);
            Assert.That(stockpile.Get(ResourceKind.Food), Is.EqualTo(14));

            Assert.That(stockpile.TrySpend(ResourceKind.Materials, 0), Is.True);
            Assert.That(stockpile.TrySpend(ResourceKind.Materials, 5), Is.True);
            Assert.That(stockpile.Get(ResourceKind.Materials), Is.Zero);
            Assert.That(stockpile.TrySpend(ResourceKind.Materials, 1), Is.False);
            Assert.That(stockpile.Get(ResourceKind.Materials), Is.Zero);

            // Atomic multi-resource TrySpend(ResourceYield)
            var multiSpendStock = new ResourceStockpile(food: 5, materials: 4, energy: 3, credits: 10, spaceMetals: 2, fusionFuel: 1, exotics: 1);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(food: 5, credits: 11)), Is.False);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(food: 6, credits: 1)), Is.False);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(materials: 5)), Is.False);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(energy: 4)), Is.False);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(spaceMetals: 3)), Is.False);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(fusionFuel: 2)), Is.False);
            Assert.That(multiSpendStock.TrySpend(new ResourceYield(exotics: 2)), Is.False);
            Assert.That(multiSpendStock.ToYield(), Is.EqualTo(new ResourceYield(food: 5, materials: 4, energy: 3, credits: 10, spaceMetals: 2, fusionFuel: 1, exotics: 1)));

            Assert.That(multiSpendStock.TrySpend(new ResourceYield(food: 2, materials: 1, energy: 1, credits: 4, spaceMetals: 1, fusionFuel: 1, exotics: 1)), Is.True);
            Assert.That(multiSpendStock.ToYield(), Is.EqualTo(new ResourceYield(food: 3, materials: 3, energy: 2, credits: 6, spaceMetals: 1, fusionFuel: 0, exotics: 0)));

            ResourceStockpile clone = stockpile.Clone();
            clone.Add(ResourceKind.Credits, 100);
            Assert.That(stockpile.Get(ResourceKind.Credits), Is.EqualTo(20));
            Assert.That(clone.Get(ResourceKind.Credits), Is.EqualTo(120));

            stockpile.AddYields(new ResourceYield(food: 2, materials: 3, energy: 4, credits: 5, spaceMetals: 6, fusionFuel: 7, exotics: 8));
            Assert.That(stockpile.ToYield(), Is.EqualTo(new ResourceYield(food: 16, materials: 3, energy: 6, credits: 25, spaceMetals: 9, fusionFuel: 11, exotics: 9)));

            // Atomic overflow guard in AddYields: none of the balances mutate if any field overflows.
            var nearMax = new ResourceStockpile(food: 10, materials: 10, energy: 10, credits: 10, spaceMetals: 10, fusionFuel: 10, exotics: int.MaxValue);
            Assert.Throws<OverflowException>(() => nearMax.AddYields(new ResourceYield(food: 5, exotics: 1)));
            Assert.That(nearMax.Get(ResourceKind.Food), Is.EqualTo(10));
            Assert.That(nearMax.Get(ResourceKind.Exotics), Is.EqualTo(int.MaxValue));

            var maxFood = new ResourceStockpile(food: int.MaxValue);
            Assert.Throws<OverflowException>(() => maxFood.Add(ResourceKind.Food, 1));

            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(food: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(materials: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(energy: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(credits: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(spaceMetals: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(fusionFuel: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ResourceStockpile(exotics: -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stockpile.Get((ResourceKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => stockpile.Add((ResourceKind)99, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stockpile.Add(ResourceKind.Food, -1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stockpile.TrySpend((ResourceKind)99, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => stockpile.TrySpend(ResourceKind.Food, -1));
        }
    }

    [Test]
    public void TileResourceDepositValidatesInputsAndConvertsToYield()
    {
        var surfaceDeposit = new TileResourceDeposit(ResourceKind.Materials, yieldPerTurn: 3);
        var orbitalDeposit = new TileResourceDeposit(ResourceKind.FusionFuel, yieldPerTurn: 2, requiresSpaceport: true);
        var whalesDeposit = new TileResourceDeposit(
            ResourceKind.Food,
            yieldPerTurn: 2,
            flavor: ResourceDepositFlavor.Whales,
            secondaryKind: ResourceKind.Credits,
            secondaryYieldPerTurn: 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(surfaceDeposit.Kind, Is.EqualTo(ResourceKind.Materials));
            Assert.That(surfaceDeposit.YieldPerTurn, Is.EqualTo(3));
            Assert.That(surfaceDeposit.RequiresSpaceport, Is.False);
            Assert.That(surfaceDeposit.Flavor, Is.EqualTo(ResourceDepositFlavor.Stone));
            Assert.That(surfaceDeposit.SecondaryKind, Is.Null);
            Assert.That(surfaceDeposit.SecondaryYieldPerTurn, Is.Zero);
            Assert.That(surfaceDeposit.ToYield(), Is.EqualTo(new ResourceYield(materials: 3)));

            Assert.That(orbitalDeposit.Kind, Is.EqualTo(ResourceKind.FusionFuel));
            Assert.That(orbitalDeposit.YieldPerTurn, Is.EqualTo(2));
            Assert.That(orbitalDeposit.RequiresSpaceport, Is.True);
            Assert.That(orbitalDeposit.Flavor, Is.EqualTo(ResourceDepositFlavor.Helium3Craters));
            Assert.That(orbitalDeposit.ToYield(), Is.EqualTo(new ResourceYield(fusionFuel: 2)));

            Assert.That(whalesDeposit.Flavor, Is.EqualTo(ResourceDepositFlavor.Whales));
            Assert.That(whalesDeposit.SecondaryKind, Is.EqualTo(ResourceKind.Credits));
            Assert.That(whalesDeposit.SecondaryYieldPerTurn, Is.EqualTo(1));
            Assert.That(whalesDeposit.ToYield(), Is.EqualTo(new ResourceYield(food: 2, credits: 1)));

            foreach (ResourceKind kind in ResourceKindExtensions.All)
            {
                Assert.That(Enum.IsDefined(TileResourceDeposit.GetDefaultFlavor(kind)), Is.True);
            }

            foreach (ResourceDepositFlavor flavor in Enum.GetValues<ResourceDepositFlavor>())
            {
                Assert.That(Enum.IsDefined(flavor.GetPrimaryResourceKind()), Is.True);
                Assert.That(flavor.GetDisplayName(), Is.Not.Null.And.Not.Empty);
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => TileResourceDeposit.GetDefaultFlavor((ResourceKind)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => ((ResourceDepositFlavor)99).GetPrimaryResourceKind());
            Assert.Throws<ArgumentOutOfRangeException>(() => ((ResourceDepositFlavor)99).GetDisplayName());
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileResourceDeposit((ResourceKind)99, 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileResourceDeposit(ResourceKind.Food, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileResourceDeposit(ResourceKind.Food, -2));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileResourceDeposit(ResourceKind.Food, 1, flavor: (ResourceDepositFlavor)99));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileResourceDeposit(ResourceKind.Food, 1, secondaryKind: (ResourceKind)99, secondaryYieldPerTurn: 1));
            Assert.Throws<ArgumentOutOfRangeException>(() => new TileResourceDeposit(ResourceKind.Food, 1, secondaryKind: ResourceKind.Credits, secondaryYieldPerTurn: -1));
            Assert.Throws<ArgumentException>(() => new TileResourceDeposit(ResourceKind.Food, 1, secondaryYieldPerTurn: 1));
        }
    }

    [Test]
    public void FreighterTransferValidatesAmountStockpileStateAndExecutesAtomically()
    {
        var moonBase = new ResourceStockpile(fusionFuel: 10, spaceMetals: 5);
        var earthOrbital = new ResourceStockpile(fusionFuel: 2, spaceMetals: 1);

        var validRequest = new FreighterTransfer(ResourceKind.FusionFuel, 4);
        var exactDrainRequest = new FreighterTransfer(ResourceKind.SpaceMetals, 5);
        var zeroRequest = new FreighterTransfer(ResourceKind.FusionFuel, 0);
        var negativeRequest = new FreighterTransfer(ResourceKind.FusionFuel, -3);
        var tooLargeRequest = new FreighterTransfer(ResourceKind.FusionFuel, 7);
        var invalidKindRequest = new FreighterTransfer((ResourceKind)99, 1);

        using (Assert.EnterMultipleScope())
        {
            Assert.That(validRequest.IsValidRequest, Is.True);
            Assert.That(zeroRequest.IsValidRequest, Is.False);
            Assert.That(negativeRequest.IsValidRequest, Is.False);
            Assert.That(invalidKindRequest.IsValidRequest, Is.False);

            // Reject zero, negative, self-transfer, and insufficient stock without mutation.
            Assert.That(zeroRequest.TryExecute(moonBase, earthOrbital, out FreighterTransferStatus zeroStatus), Is.False);
            Assert.That(zeroStatus, Is.EqualTo(FreighterTransferStatus.InvalidAmount));

            Assert.That(negativeRequest.TryExecute(moonBase, earthOrbital, out FreighterTransferStatus negativeStatus), Is.False);
            Assert.That(negativeStatus, Is.EqualTo(FreighterTransferStatus.InvalidAmount));

            Assert.That(validRequest.TryExecute(moonBase, moonBase, out FreighterTransferStatus sameStatus), Is.False);
            Assert.That(sameStatus, Is.EqualTo(FreighterTransferStatus.SameStockpile));

            Assert.That(tooLargeRequest.TryExecute(moonBase, earthOrbital), Is.True);
            Assert.That(moonBase.Get(ResourceKind.FusionFuel), Is.EqualTo(3));
            Assert.That(earthOrbital.Get(ResourceKind.FusionFuel), Is.EqualTo(9));

            Assert.That(tooLargeRequest.TryExecute(moonBase, earthOrbital, out FreighterTransferStatus insufficientStatus), Is.False);
            Assert.That(insufficientStatus, Is.EqualTo(FreighterTransferStatus.InsufficientStock));
            Assert.That(moonBase.Get(ResourceKind.FusionFuel), Is.EqualTo(3));
            Assert.That(earthOrbital.Get(ResourceKind.FusionFuel), Is.EqualTo(9));

            // Exact remaining stock succeeds via static helper.
            Assert.That(FreighterTransfer.TryTransfer(moonBase, earthOrbital, ResourceKind.SpaceMetals, 5), Is.True);
            Assert.That(moonBase.Get(ResourceKind.SpaceMetals), Is.Zero);
            Assert.That(earthOrbital.Get(ResourceKind.SpaceMetals), Is.EqualTo(6));

            Assert.That(exactDrainRequest.TryExecute(moonBase, earthOrbital, out FreighterTransferStatus drainedStatus), Is.False);
            Assert.That(drainedStatus, Is.EqualTo(FreighterTransferStatus.InsufficientStock));

            // Overflow check happens before source is spent.
            var fullDest = new ResourceStockpile(exotics: int.MaxValue - 1);
            var sourceExotics = new ResourceStockpile(exotics: 5);
            Assert.That(new FreighterTransfer(ResourceKind.Exotics, 1).TryExecute(sourceExotics, fullDest), Is.True);
            Assert.That(fullDest.Get(ResourceKind.Exotics), Is.EqualTo(int.MaxValue));
            Assert.That(sourceExotics.Get(ResourceKind.Exotics), Is.EqualTo(4));

            Assert.That(new FreighterTransfer(ResourceKind.Exotics, 1).TryExecute(sourceExotics, fullDest, out FreighterTransferStatus overflowStatus), Is.False);
            Assert.That(overflowStatus, Is.EqualTo(FreighterTransferStatus.DestinationOverflow));
            Assert.That(sourceExotics.Get(ResourceKind.Exotics), Is.EqualTo(4));

            Assert.Throws<ArgumentNullException>(() => validRequest.TryExecute(null!, earthOrbital));
            Assert.Throws<ArgumentNullException>(() => validRequest.TryExecute(moonBase, null!));
            Assert.Throws<InvalidOperationException>(() => invalidKindRequest.TryExecute(moonBase, earthOrbital));
        }
    }
}
