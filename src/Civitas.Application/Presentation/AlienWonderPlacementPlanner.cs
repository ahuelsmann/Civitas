using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure deterministic planner placing monumental multi-hex 3D alien wonders, floating islands,
/// sky-drifting spore jellyfish, and half-sunken megastructures while enforcing wide calm zones
/// between focal landmarks and keeping the Settler spawn and border crossings unobstructed.
/// </summary>
[CLSCompliant(false)]
public static class AlienWonderPlacementPlanner
{
    /// <summary>
    /// Computes deterministic <see cref="AlienWonderPlacement"/> records for <paramref name="map"/>.
    /// Returns an empty list for Earth and archetypes without configured wonders.
    /// </summary>
    public static IReadOnlyList<AlienWonderPlacement> PlanWonders(
        PlanetMap map,
        PlanetBodyKind bodyKind,
        AlienPlanetVisualProfile? profile = null,
        int maxGroundWonders = 5,
        int maxSkyOrWaterWonders = 6,
        IReadOnlyList<TerrainKind>? terrainSnapshot = null,
        IReadOnlySet<HexCoord>? occupiedCoords = null)
    {
        ArgumentNullException.ThrowIfNull(map);

        AlienPlanetVisualProfile resolved = profile ?? AlienPlanetVisualProfileCatalog.Resolve(
            map.PlanetArchetypeId,
            map.Kind,
            bodyKind);

        if (resolved.GroundWonders.Count == 0 && resolved.SkyOrWaterWonders.Count == 0)
        {
            return [];
        }

        HexMapDimensions dims = map.Dimensions;
        int minSpacing = Math.Max(4, Math.Min(dims.Width, dims.Height) / 10);
        var placed = new List<AlienWonderPlacement>(maxGroundWonders + maxSkyOrWaterWonders);
        var occupied = new List<HexCoord>(maxGroundWonders + maxSkyOrWaterWonders);

        if (resolved.GroundWonders.Count > 0 && maxGroundWonders > 0)
        {
            PlaceCandidates(
                map,
                terrainSnapshot,
                resolved.GroundWonders,
                maxGroundWonders,
                minSpacing,
                isSkyOrWater: false,
                occupiedCoords,
                placed,
                occupied);
        }

        if (resolved.SkyOrWaterWonders.Count > 0 && maxSkyOrWaterWonders > 0)
        {
            PlaceCandidates(
                map,
                terrainSnapshot,
                resolved.SkyOrWaterWonders,
                maxSkyOrWaterWonders,
                Math.Max(4, minSpacing - 1),
                isSkyOrWater: true,
                occupiedCoords,
                placed,
                occupied);
        }

        return placed;
    }

    private static void PlaceCandidates(
        PlanetMap map,
        IReadOnlyList<TerrainKind>? terrainSnapshot,
        IReadOnlyList<AlienWonderKind> kinds,
        int targetCount,
        int minSpacing,
        bool isSkyOrWater,
        IReadOnlySet<HexCoord>? occupiedCoords,
        List<AlienWonderPlacement> placed,
        List<HexCoord> occupied)
    {
        HexMapDimensions dims = map.Dimensions;
        var candidates = new List<(HexCoord Coord, ulong Score, AlienWonderKind Kind)>();

        for (int row = 2; row < dims.Height - 2; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                if (IsProtectedCoord(map, coord))
                {
                    continue;
                }

                TerrainKind terrain = ResolveTerrain(map, terrainSnapshot, col, row);
                if (map.GetResourceDeposit(col, row).HasValue)
                {
                    continue;
                }

                AlienWonderKind kind = SelectKindForTile(kinds, terrain, col, row, map.Seed.Value, isSkyOrWater);
                if (kind == AlienWonderKind.None || !IsTerrainSuitable(map, terrainSnapshot, coord, terrain, kind))
                {
                    continue;
                }

                ulong score = MixHash(map.Seed.Value, col, row, (int)kind);
                float scale = ComputePlacementScale(score, IsSkyWonder(kind));
                if (AlienWonderOccupancyPolicy.IsFootprintBlockedByOccupancy(dims, coord, kind, scale, occupiedCoords))
                {
                    continue;
                }

                candidates.Add((coord, score, kind));
            }
        }

        candidates.Sort(static (a, b) => b.Score.CompareTo(a.Score));

        int added = 0;
        for (int i = 0; i < candidates.Count && added < targetCount; i++)
        {
            (HexCoord coord, ulong score, AlienWonderKind kind) = candidates[i];
            if (!IsWellSpaced(dims, coord, occupied, minSpacing))
            {
                continue;
            }

            bool isSky = IsSkyWonder(kind);
            bool isWater = IsWaterWonder(kind);
            float scale = ComputePlacementScale(score, isSky);
            float altitude = isSky
                ? AlienWonderExtentCatalog.ComputeMinimumSkyBaseAltitude(kind, scale) + (((score >> 8) & 0x3FUL) / 63.0f * 0.90f)
                : isWater
                    ? -0.04f
                    : 0.0f;
            float yaw = ((score >> 16) & 0xFFUL) / 255.0f * MathF.Tau;

            placed.Add(new AlienWonderPlacement(
                kind,
                coord,
                altitude,
                yaw,
                scale,
                unchecked((int)(score & 0x7FFF_FFFFUL)),
                isSky,
                isWater));
            occupied.Add(coord);
            added++;
        }
    }

    private static AlienWonderKind SelectKindForTile(
        IReadOnlyList<AlienWonderKind> kinds,
        TerrainKind terrain,
        int col,
        int row,
        ulong seed,
        bool isSkyOrWater)
    {
        if (kinds.Count == 1)
        {
            return kinds[0];
        }

        if (isSkyOrWater)
        {
            if (terrain.IsWaterTerrain())
            {
                foreach (AlienWonderKind k in kinds)
                {
                    if (IsWaterWonder(k))
                    {
                        return k;
                    }
                }
            }

            foreach (AlienWonderKind k in kinds)
            {
                if (IsSkyWonder(k))
                {
                    return k;
                }
            }
        }

        ulong idx = MixHash(seed, col, row, 0x517CC1B7) % (ulong)kinds.Count;
        return kinds[(int)idx];
    }

    private static bool IsTerrainSuitable(
        PlanetMap map,
        IReadOnlyList<TerrainKind>? terrainSnapshot,
        HexCoord coord,
        TerrainKind terrain,
        AlienWonderKind kind)
    {
        if (IsWaterWonder(kind))
        {
            return terrain is TerrainKind.Coast or TerrainKind.CoralReef ||
                (terrain == TerrainKind.Ocean && HasLandNeighbor(map, terrainSnapshot, coord));
        }

        if (IsSkyWonder(kind))
        {
            return true;
        }

        if (terrain.IsWaterTerrain() || terrain == TerrainKind.Volcano)
        {
            return false;
        }

        return kind switch
        {
            AlienWonderKind.BioMegaMushroomSanctuary => terrain is TerrainKind.Jungle or TerrainKind.Forest or TerrainKind.Marsh or TerrainKind.Oasis,
            AlienWonderKind.CrystalRainbowGrove or AlienWonderKind.CrystalPrismSpire => terrain is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Oasis or TerrainKind.DesertDunes,
            AlienWonderKind.LavaObsidianCalderaArch => terrain is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.DesertDunes,
            AlienWonderKind.CryoAuroraIceArch or AlienWonderKind.CryoAuroraObelisk => terrain is TerrainKind.Glacier or TerrainKind.Snow or TerrainKind.Hills or TerrainKind.Tundra,
            AlienWonderKind.OceanCoralTitanArch => terrain is TerrainKind.Grassland or TerrainKind.Jungle or TerrainKind.Hills,
            AlienWonderKind.DesertSandstoneArch or AlienWonderKind.DesertWhisperingMonolith => terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Hills or TerrainKind.Oasis,
            _ => true,
        };
    }

    private static float ComputePlacementScale(ulong score, bool isSky) =>
        isSky
            ? AlienWonderExtentCatalog.SkyMinScale + (((score >> 24) & 0x3FUL) / 63.0f * AlienWonderExtentCatalog.SkyScaleSpan)
            : AlienWonderExtentCatalog.GroundMinScale + (((score >> 24) & 0x3FUL) / 63.0f * AlienWonderExtentCatalog.GroundScaleSpan);

    private static bool IsSkyWonder(AlienWonderKind kind) =>
        AlienWonderExtentCatalog.IsSkyBorne(kind);

    private static bool IsWaterWonder(AlienWonderKind kind) =>
        AlienWonderExtentCatalog.IsWaterBorne(kind);

    private static bool IsProtectedCoord(PlanetMap map, HexCoord coord)
    {
        if (WrappedDistance(map.Dimensions, coord, map.StartingSettlerCoord) <= 2)
        {
            return true;
        }

        if (map.SampleCrossingCoord is { } crossing &&
            WrappedDistance(map.Dimensions, coord, crossing) <= 1)
        {
            return true;
        }

        if (map.Borders.TryGetTile(coord, out TileBorderState border) && border.IsBorderTile)
        {
            return true;
        }

        return false;
    }

    private static TerrainKind ResolveTerrain(
        PlanetMap map,
        IReadOnlyList<TerrainKind>? terrainSnapshot,
        int col,
        int row)
    {
        if (terrainSnapshot is not null)
        {
            int index = (row * map.Dimensions.Width) + col;
            if ((uint)index < (uint)terrainSnapshot.Count)
            {
                return terrainSnapshot[index];
            }
        }

        return map.GetTerrain(col, row);
    }

    private static bool HasLandNeighbor(
        PlanetMap map,
        IReadOnlyList<TerrainKind>? terrainSnapshot,
        HexCoord coord)
    {
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (map.Dimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                (int nCol, int nRow) = neighbor.ToOffset();
                if (!ResolveTerrain(map, terrainSnapshot, nCol, nRow).IsWaterTerrain())
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool IsWellSpaced(HexMapDimensions dims, HexCoord candidate, List<HexCoord> occupied, int minSpacing)
    {
        for (int i = 0; i < occupied.Count; i++)
        {
            if (WrappedDistance(dims, candidate, occupied[i]) < minSpacing)
            {
                return false;
            }
        }

        return true;
    }

    public static int WrappedDistance(HexMapDimensions dims, HexCoord a, HexCoord b)
    {
        ArgumentNullException.ThrowIfNull(dims);
        int best = a.DistanceTo(b);
        if (!dims.WrapsEastWest)
        {
            return best;
        }

        (int colB, int rowB) = b.ToOffset();
        int left = a.DistanceTo(HexCoord.FromOffset(colB - dims.Width, rowB));
        int right = a.DistanceTo(HexCoord.FromOffset(colB + dims.Width, rowB));
        return Math.Min(best, Math.Min(left, right));
    }

    private static ulong MixHash(ulong seed, int col, int row, int salt)
    {
        ulong x = seed ^ ((ulong)(uint)col * 0x9E37_79B9_7F4A_7C15UL) ^ ((ulong)(uint)row * 0xBF58_476D_1CE4_E5B9UL) ^ (ulong)(uint)salt;
        x = (x ^ (x >> 30)) * 0xBF58_476D_1CE4_E5B9UL;
        x = (x ^ (x >> 27)) * 0x94D0_49BB_1331_11EBUL;
        return x ^ (x >> 31);
    }
}
