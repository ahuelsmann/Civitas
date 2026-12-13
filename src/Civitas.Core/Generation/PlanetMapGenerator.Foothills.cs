using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class PlanetMapGenerator
{
    private const ulong FoothillSalt = 0x464F_4F54_4849_4C4CUL;

    /// <summary>
    /// Rings every mountain massif on large Earth-like worlds with rolling <see cref="TerrainKind.Hills"/> foothills (#58),
    /// so isolated peaks rise naturally out of grassland/plains/desert/tundra instead of popping up as a lone rock blob.
    /// Roughly three in four flat neighbors become foothills (deterministic per tile); forests, jungle, marsh, water,
    /// snow and other special biomes are preserved.
    /// </summary>
    private static void AddMountainFoothills(
        HexMapDimensions dimensions,
        PlanetKind kind,
        TerrainKind[] terrain,
        WorldSeed climateSeed,
        bool useLargeWorldShaping,
        WorldGenerationVersion generationVersion)
    {
        if (!useLargeWorldShaping ||
            kind != PlanetKind.EarthLike ||
            generationVersion < WorldGenerationVersion.CurrentV4)
        {
            return;
        }

        WorldSeed foothillSeed = climateSeed.Derive(FoothillSalt);
        var snapshot = (TerrainKind[])terrain.Clone();
        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                if (snapshot[(row * dimensions.Width) + col] != TerrainKind.Mountain)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (!dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
                    {
                        continue;
                    }

                    int neighborIndex = dimensions.ResolveAxialIndex(neighbor, out _);
                    if (IsFoothillCandidate(snapshot[neighborIndex]) &&
                        foothillSeed.NextInt((ulong)neighborIndex, 4) != 0)
                    {
                        terrain[neighborIndex] = TerrainKind.Hills;
                    }
                }
            }
        }
    }

    private static bool IsFoothillCandidate(TerrainKind kind) =>
        kind is TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Desert or TerrainKind.Tundra;
}
