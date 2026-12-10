using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using NUnit.Framework;

namespace Civitas.Core.Tests.Generation;

[TestFixture]
internal sealed class MoonAndOuterArmTests
{
    [Test]
    public void GalaxyGeneratorPlacesHomeSystemAlongOuterSpiralArmAcrossSeeds()
    {
        var galaxyDims = new HexMapDimensions(32, 24, wrapsEastWest: false);
        const double sqrt3 = 1.7320508075688772;
        static (double X, double Z) ToPlane(int col, int row) =>
            (sqrt3 * (col + (0.5 * (row & 1))), 1.5 * row);

        double maxX = Math.Max(ToPlane(galaxyDims.Width - 1, 0).X, ToPlane(galaxyDims.Width - 1, 1).X);
        double maxZ = ToPlane(galaxyDims.Width - 1, galaxyDims.Height - 1).Z;
        double centerX = maxX * 0.5;
        double centerZ = maxZ * 0.5;

        using (Assert.EnterMultipleScope())
        {
            ulong[] testedSeeds = [WorldSeed.Default.Value, 0UL, 66UL, 72UL, 100UL, 101UL, 102UL, 103UL, 104UL, 105UL, 106UL, 107UL];
            foreach (ulong s in testedSeeds)
            {
                GalaxyMap gal = GalaxyGenerator.Generate(galaxyDims, new WorldSeed(s));
                (int col, int row) = gal.HomeSystemCoord.ToOffset();
                Assert.That(col, Is.InRange(2, galaxyDims.Width - 3));
                Assert.That(row, Is.InRange(2, galaxyDims.Height - 3));

                (double px, double pz) = ToPlane(col, row);
                double dx = (px - centerX) / centerX;
                double dz = (pz - centerZ) / centerZ;
                double rNorm = Math.Sqrt((dx * dx) + (dz * dz));
                Assert.That(rNorm, Is.InRange(0.54, 0.72), $"Seed {s} placed Sol at unexpected radius {rNorm:F3}");

                double theta = Math.Atan2(dz, dx);
                double armCos = Math.Cos(4.0 * (theta - (2.45 * Math.Log(rNorm))));
                Assert.That(armCos, Is.GreaterThanOrEqualTo(0.70), $"Seed {s} placed Sol off spiral arm (armCos={armCos:F3})");
                Assert.That(gal.GetObject(gal.HomeSystemCoord), Is.EqualTo(SpaceObjectKind.StarSystem));
            }

            GalaxyMap tiny = GalaxyGenerator.Generate(new HexMapDimensions(4, 4, wrapsEastWest: false), WorldSeed.Default);
            Assert.That(tiny.HomeSystemCoord, Is.EqualTo(HexCoord.FromOffset(2, 2)));
        }
    }

    [Test]
    public void MoonSurfaceGenerationProducesStrictlyBarrenLunarTerrainWithoutWaterVegetationOrSnow()
    {
        var dims = new HexMapDimensions(40, 28, wrapsEastWest: true);
        using (Assert.EnterMultipleScope())
        {
            for (ulong s = 1; s <= 4; s++)
            {
                var seed = new WorldSeed(7000UL + s);
                var luna = new Planet(1, "Luna", seed, new HexCoord(1, 0), PlanetBodyKind.Moon, PlanetKind.AridMars, dims);

                PlanetMap rawMap = PlanetMapGenerator.Generate(dims, PlanetKind.AridMars, seed, includeSampleBorder: false, bodyKind: PlanetBodyKind.Moon);
                Assert.That(rawMap.Kind, Is.EqualTo(PlanetKind.AridMars));
                Assert.That(CountPassableNeighbors(dims, rawMap, rawMap.StartingSettlerCoord), Is.GreaterThanOrEqualTo(2));

                foreach (HexField field in luna.Map.Fields)
                {
                    Assert.That(
                        field.Terrain,
                        Is.AnyOf(TerrainKind.Desert, TerrainKind.DesertDunes, TerrainKind.Hills, TerrainKind.Mountain),
                        $"Unexpected non-barren terrain {field.Terrain} generated on Moon.");

                    if (field.Deposit is { } deposit)
                    {
                        Assert.That(
                            deposit.Flavor,
                            Is.AnyOf(
                                ResourceDepositFlavor.Iron,
                                ResourceDepositFlavor.Stone,
                                ResourceDepositFlavor.Gold,
                                ResourceDepositFlavor.Gems,
                                ResourceDepositFlavor.Uranium,
                                ResourceDepositFlavor.Helium3Craters,
                                ResourceDepositFlavor.WaterIce,
                                ResourceDepositFlavor.RareEarths,
                                ResourceDepositFlavor.TitaniumAsteroids),
                            $"Unexpected deposit {deposit.Flavor} on airless Moon.");
                    }
                }
            }
        }
    }

    private static int CountPassableNeighbors(HexMapDimensions dimensions, PlanetMap map, HexCoord coord)
    {
        var seen = new HashSet<HexCoord>();
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor) &&
                neighbor != coord &&
                seen.Add(neighbor) &&
                map.GetTerrain(neighbor).IsPassableByLandUnit())
            {
                count++;
            }
        }

        return count;
    }
}
