using Civitas.Core.Catalogs;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class StarSystemGenerator
{
    private readonly record struct SolMoonSpec(
        int ParentPlanetId,
        string Name,
        PlanetKind Kind,
        string ArchetypeId,
        ulong SeedSalt);

    private static readonly SolMoonSpec[] SolIconicOuterMoonSpecs =
    [
        new(ParentPlanetId: 4, Name: "Io", Kind: PlanetKind.VolcanicToxic, ArchetypeId: "planet.volcanic_moon", SeedSalt: 0x494F_4D4F_4F4E_0001UL),
        new(ParentPlanetId: 4, Name: "Europa", Kind: PlanetKind.IceWorld, ArchetypeId: "planet.ice_moon", SeedSalt: 0x4555_524F_5041_0002UL),
        new(ParentPlanetId: 4, Name: "Ganymede", Kind: PlanetKind.AridMars, ArchetypeId: "planet.basalt_moon", SeedSalt: 0x4741_4E59_4D45_0003UL),
        new(ParentPlanetId: 5, Name: "Titan", Kind: PlanetKind.AridMars, ArchetypeId: "planet.desert_moon", SeedSalt: 0x5449_5441_4E00_0004UL),
        new(ParentPlanetId: 5, Name: "Enceladus", Kind: PlanetKind.IceWorld, ArchetypeId: "planet.ice_moon", SeedSalt: 0x454E_4345_4C41_0005UL),
        new(ParentPlanetId: 7, Name: "Triton", Kind: PlanetKind.IceWorld, ArchetypeId: "planet.ice_moon", SeedSalt: 0x5452_4954_4F4E_0006UL),
    ];

    private static List<PlanetDescriptor> BuildAndPlaceSolMoons(
        HexMapDimensions dimensions,
        WorldSeed systemSeed,
        WorldSeed rootSeed,
        SpaceObjectKind[] objects,
        HexCoord earthMoonCoord,
        List<PlanetDescriptor> planets,
        IGameContentCatalog? contentCatalog)
    {
        int nextMoonId = planets.Count;
        var moons = new List<PlanetDescriptor>(1 + SolIconicOuterMoonSpecs.Length)
        {
            new(
                Id: nextMoonId++,
                Name: "Luna",
                Kind: PlanetKind.AridMars,
                SystemCoord: earthMoonCoord,
                PlanetSeed: rootSeed.Derive(0x4D4F_4F4E_4C55_4E41UL),
                BodyKind: PlanetBodyKind.Moon,
                ArchetypeId: ResolveSolMoonArchetypeId(contentCatalog, "planet.lunar_moon"),
                ParentPlanetId: 0),
        };

        int[] parentIds = [4, 5, 7];
        foreach (int parentId in parentIds)
        {
            var group = new List<SolMoonSpec>(3);
            foreach (SolMoonSpec spec in SolIconicOuterMoonSpecs)
            {
                if (spec.ParentPlanetId == parentId)
                {
                    group.Add(spec);
                }
            }

            HexCoord parentCoord = planets[parentId].SystemCoord;
            var emptyNeighbors = new List<HexCoord>(6);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (dimensions.TryResolveNeighbor(parentCoord, dir, out HexCoord neighbor) &&
                    objects[dimensions.ResolveAxialIndex(neighbor, out _)] == SpaceObjectKind.Empty &&
                    !emptyNeighbors.Contains(neighbor))
                {
                    emptyNeighbors.Add(neighbor);
                }
            }

            if (emptyNeighbors.Count == 0)
            {
                continue;
            }

            int startOffset = systemSeed.NextInt(80UL + (ulong)parentId, emptyNeighbors.Count);
            int stride = Math.Max(1, emptyNeighbors.Count / group.Count);
            var usedSlots = new HashSet<int>();

            for (int i = 0; i < group.Count && usedSlots.Count < emptyNeighbors.Count; i++)
            {
                int slot = (startOffset + (i * stride)) % emptyNeighbors.Count;
                while (!usedSlots.Add(slot))
                {
                    slot = (slot + 1) % emptyNeighbors.Count;
                }

                SolMoonSpec spec = group[i];
                HexCoord moonCoord = emptyNeighbors[slot];
                objects[dimensions.ResolveAxialIndex(moonCoord, out _)] = SpaceObjectKind.Moon;

                moons.Add(new PlanetDescriptor(
                    Id: nextMoonId++,
                    Name: spec.Name,
                    Kind: spec.Kind,
                    SystemCoord: moonCoord,
                    PlanetSeed: rootSeed.Derive(spec.SeedSalt),
                    BodyKind: PlanetBodyKind.Moon,
                    ArchetypeId: ResolveSolMoonArchetypeId(contentCatalog, spec.ArchetypeId),
                    ParentPlanetId: parentId,
                    AllowImplicitCatalogArchetype: false));
            }
        }

        return moons;
    }

    private static string? ResolveSolMoonArchetypeId(IGameContentCatalog? contentCatalog, string requestedArchetypeId)
    {
        if (contentCatalog is null)
        {
            return requestedArchetypeId;
        }

        return contentCatalog.TryGetPlanetArchetype(requestedArchetypeId, out PlanetArchetypeDefinition? moonArch) &&
            moonArch.BodyKind == PlanetBodyKind.Moon
            ? requestedArchetypeId
            : null;
    }
}
