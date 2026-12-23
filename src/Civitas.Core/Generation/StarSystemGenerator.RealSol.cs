using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

public static partial class StarSystemGenerator
{
    private readonly record struct SolPlanetSpec(
        int Id,
        string Name,
        PlanetKind Kind,
        PlanetBodyKind BodyKind,
        int OrbitPercent,
        long BaseAngleOffsetQ30,
        ulong SeedSalt,
        bool HasRings = false,
        string? ArchetypeId = null);

    private static readonly SolPlanetSpec[] SolOuterGasIceSpecs =
    [
        new(Id: 4, Name: "Jupiter", Kind: PlanetKind.AridMars, BodyKind: PlanetBodyKind.GasGiant, OrbitPercent: 63, BaseAngleOffsetQ30: DegToQ30(235), SeedSalt: 0x4A55_5049_5445_5205UL, HasRings: false, ArchetypeId: "planet.gas_giant"),
        new(Id: 5, Name: "Saturn", Kind: PlanetKind.AridMars, BodyKind: PlanetBodyKind.GasGiant, OrbitPercent: 75, BaseAngleOffsetQ30: DegToQ30(83), SeedSalt: 0x5341_5455_524E_0006UL, HasRings: true, ArchetypeId: "planet.gas_giant"),
        new(Id: 6, Name: "Uranus", Kind: PlanetKind.IceWorld, BodyKind: PlanetBodyKind.GasGiant, OrbitPercent: 86, BaseAngleOffsetQ30: DegToQ30(301), SeedSalt: 0x5552_414E_5553_0007UL, HasRings: true, ArchetypeId: "planet.ringed_ice_giant"),
        new(Id: 7, Name: "Neptune", Kind: PlanetKind.IceWorld, BodyKind: PlanetBodyKind.GasGiant, OrbitPercent: 96, BaseAngleOffsetQ30: DegToQ30(180), SeedSalt: 0x4E45_5054_554E_4508UL, HasRings: false, ArchetypeId: "planet.ringed_ice_giant"),
    ];

    private static StarSystemMap GenerateRealSolSystem(HexMapDimensions dimensions, WorldSeed seed, IGameContentCatalog? contentCatalog)
    {
        WorldSeed systemSeed = seed.Derive(0x5354_4152_5359_5301UL);
        var objects = new SpaceObjectKind[dimensions.TotalTiles];
        var fog = new FogGrid(dimensions);

        HexCoord sunCoord = HexCoord.FromOffset(dimensions.Width / 2, dimensions.Height / 2);
        objects[dimensions.ResolveAxialIndex(sunCoord, out _)] = SpaceObjectKind.Sun;
        var sunSet = new HashSet<HexCoord> { sunCoord };

        (int sunCol, int sunRow) = sunCoord.ToOffset();
        long maxWorldXMilli = (Math.Min(sunCol, dimensions.Width - 1 - sunCol) * 1732L) - 1300L;
        long maxWorldZMilli = (Math.Min(sunRow, dimensions.Height - 1 - sunRow) * 1500L) - 1125L;
        long maxMinorOrbitMilli = Math.Max(4200L, Math.Min(maxWorldXMilli, maxWorldZMilli));

        long basePhaseQ30 = ((long)systemSeed.NextInt(17UL, 3600) * DeterministicNoise.TwoPiQ30) / 3600L;

        // 1. Place Earth cleanly in the habitable mid-inner orbit while leaving >=2 inner tiers (Mercury, Venus)
        // and >=5 outer tiers (Mars, Jupiter, Saturn, Uranus, Neptune).
        long earthTargetMilli = Math.Max(3464L, (maxMinorOrbitMilli * 38L) / 100L);
        long earthMinMilli = Math.Max(3464L, (maxMinorOrbitMilli * 30L) / 100L);
        long earthMaxMilli = Math.Max(earthMinMilli, (maxMinorOrbitMilli * 44L) / 100L);
        HexCoord earthCoord = PickSolBody(
            dimensions,
            sunCoord,
            earthTargetMilli,
            basePhaseQ30,
            minRadiusMilli: earthMinMilli,
            maxRadiusMilli: earthMaxMilli,
            minNorm2Exclusive: 0L,
            maxNorm2Exclusive: long.MaxValue,
            requiredSmallerTiers: 2,
            requiredLargerTiers: 5,
            requireEarthNeighborPreserved: null,
            objects);
        objects[dimensions.ResolveAxialIndex(earthCoord, out _)] = SpaceObjectKind.Earth;
        long earthNorm2 = ComputeHexNorm2(sunCoord, earthCoord);
        long earthMilli = ComputeRadiusMilli(earthNorm2);
        long earthAngleQ30 = ApproximateAngleQ30(systemSeed, sunCoord, earthCoord, basePhaseQ30);

        // 2. Place Mars strictly outside Earth within Turn-1 SpaceProbe reach (distance 1..3), reserving 4 outer tiers + 1 Moon spot.
        long marsTargetMilli = Math.Max(earthMilli + 1050L, (maxMinorOrbitMilli * 49L) / 100L);
        long marsMaxMilli = Math.Max(marsTargetMilli + 600L, (maxMinorOrbitMilli * 58L) / 100L);
        HexCoord marsCoord = PickSolMarsCoord(
            dimensions,
            sunCoord,
            earthCoord,
            earthNorm2,
            earthAngleQ30,
            marsTargetMilli,
            marsMaxMilli,
            objects);
        objects[dimensions.ResolveAxialIndex(marsCoord, out _)] = SpaceObjectKind.Planet;
        long marsNorm2 = ComputeHexNorm2(sunCoord, marsCoord);
        long marsMilli = ComputeRadiusMilli(marsNorm2);

        // 3. Place Mercury & Venus strictly inside Earth's orbit in ascending order before placing Luna,
        // ensuring Luna never consumes the last inner orbit slot on compact 15x11 grids.
        long mercuryTargetMilli = Math.Min(earthMilli - 1200L, (maxMinorOrbitMilli * 17L) / 100L);
        long mercuryAngleQ30 = basePhaseQ30 + DegToQ30(32) + NextAngleJitterQ30(systemSeed, 50UL);
        HexCoord mercuryCoord = PickSolBody(
            dimensions,
            sunCoord,
            Math.Max(1732L, mercuryTargetMilli),
            mercuryAngleQ30,
            minRadiusMilli: 1732L,
            maxRadiusMilli: earthMilli - 500L,
            minNorm2Exclusive: 0L,
            maxNorm2Exclusive: earthNorm2,
            requiredSmallerTiers: 0,
            requiredLargerTiers: 0,
            requireEarthNeighborPreserved: earthCoord,
            objects,
            requiredLargerInnerTiersBelow: earthNorm2,
            minLargerInnerTiers: 1);
        objects[dimensions.ResolveAxialIndex(mercuryCoord, out _)] = SpaceObjectKind.Planet;
        long mercuryNorm2 = ComputeHexNorm2(sunCoord, mercuryCoord);

        long venusTargetMilli = Math.Max(ComputeRadiusMilli(mercuryNorm2) + 500L, (maxMinorOrbitMilli * 27L) / 100L);
        long venusAngleQ30 = basePhaseQ30 + DegToQ30(135) + NextAngleJitterQ30(systemSeed, 51UL);
        HexCoord venusCoord = PickSolBody(
            dimensions,
            sunCoord,
            Math.Min(earthMilli - 300L, venusTargetMilli),
            venusAngleQ30,
            minRadiusMilli: ComputeRadiusMilli(mercuryNorm2) + 100L,
            maxRadiusMilli: earthMilli - 100L,
            minNorm2Exclusive: mercuryNorm2,
            maxNorm2Exclusive: earthNorm2,
            requiredSmallerTiers: 0,
            requiredLargerTiers: 0,
            requireEarthNeighborPreserved: earthCoord,
            objects);
        objects[dimensions.ResolveAxialIndex(venusCoord, out _)] = SpaceObjectKind.Planet;

        // 4. Place Luna on an empty hex adjacent to Earth (never overwriting Mercury, Venus, or Mars).
        HexCoord moonCoord = PickSolMoonCoord(dimensions, objects, earthCoord, systemSeed);
        objects[dimensions.ResolveAxialIndex(moonCoord, out _)] = SpaceObjectKind.Moon;

        // Keep Earth (Id 0) and Mars (Id 1) at indices 0 and 1 for domain invariants, followed by Mercury, Venus, Jupiter, Saturn, Uranus, Neptune.
        var planets = new List<PlanetDescriptor>(8)
        {
            new(
                Id: 0,
                Name: "Earth",
                Kind: PlanetKind.EarthLike,
                SystemCoord: earthCoord,
                PlanetSeed: seed.Derive(0x4541_5254_4800_0001UL),
                BodyKind: PlanetBodyKind.Terrestrial,
                UseEarthTemplate: true),
            new(
                Id: 1,
                Name: "Mars",
                Kind: PlanetKind.Mars,
                SystemCoord: marsCoord,
                PlanetSeed: seed.Derive(0x4D41_5253_0000_0002UL),
                BodyKind: PlanetBodyKind.DesertWorld),
            new(
                Id: 2,
                Name: "Mercury",
                Kind: PlanetKind.AridMars,
                SystemCoord: mercuryCoord,
                PlanetSeed: seed.Derive(0x4D45_5243_5552_5901UL),
                BodyKind: PlanetBodyKind.Barren),
            new(
                Id: 3,
                Name: "Venus",
                Kind: PlanetKind.VolcanicToxic,
                SystemCoord: venusCoord,
                PlanetSeed: seed.Derive(0x5645_4E55_5300_0002UL),
                BodyKind: PlanetBodyKind.Volcanic),
        };

        // 5. Place Jupiter, Saturn, Uranus, Neptune strictly in increasing orbital tier order beyond Mars.
        long prevOuterNorm2 = marsNorm2;
        long jupiterNorm2 = long.MaxValue;
        for (int i = 0; i < SolOuterGasIceSpecs.Length; i++)
        {
            SolPlanetSpec spec = SolOuterGasIceSpecs[i];
            int remainingOuter = SolOuterGasIceSpecs.Length - 1 - i;
            long targetMilli = Math.Max(ComputeRadiusMilli(prevOuterNorm2) + 700L, (maxMinorOrbitMilli * spec.OrbitPercent) / 100L);
            long minAllowedMilli = ComputeRadiusMilli(prevOuterNorm2) + 100L;
            long maxAllowedMilli = Math.Max(minAllowedMilli + 1200L, (maxMinorOrbitMilli * (spec.OrbitPercent + 10)) / 100L);
            long targetAngleQ30 = basePhaseQ30 + spec.BaseAngleOffsetQ30 + NextAngleJitterQ30(systemSeed, 52UL + (ulong)i);

            HexCoord planetCoord = PickSolBody(
                dimensions,
                sunCoord,
                targetMilli,
                targetAngleQ30,
                minAllowedMilli,
                maxAllowedMilli,
                minNorm2Exclusive: prevOuterNorm2,
                maxNorm2Exclusive: long.MaxValue,
                requiredSmallerTiers: 0,
                requiredLargerTiers: remainingOuter,
                requireEarthNeighborPreserved: null,
                objects,
                requireBeltGapAboveMin: i == 0 && (dimensions.Width > 15 || dimensions.Height > 11));

            objects[dimensions.ResolveAxialIndex(planetCoord, out _)] = SpaceObjectKind.Planet;
            prevOuterNorm2 = ComputeHexNorm2(sunCoord, planetCoord);
            if (i == 0)
            {
                jupiterNorm2 = prevOuterNorm2;
            }

            string? resolvedPlanetArchetypeId = spec.ArchetypeId is not null &&
                (contentCatalog is null ||
                 (contentCatalog.TryGetPlanetArchetype(spec.ArchetypeId, out PlanetArchetypeDefinition? planetArch) &&
                  planetArch.BodyKind == spec.BodyKind))
                ? spec.ArchetypeId
                : null;
            planets.Add(new PlanetDescriptor(
                Id: spec.Id,
                Name: spec.Name,
                Kind: spec.Kind,
                SystemCoord: planetCoord,
                PlanetSeed: seed.Derive(spec.SeedSalt),
                BodyKind: spec.BodyKind,
                ArchetypeId: resolvedPlanetArchetypeId,
                HasRings: spec.HasRings));
        }

        // 6. Place iconic Sol moons (Luna + Io, Europa, Ganymede, Titan, Enceladus, Triton) around parent planets.
        List<PlanetDescriptor> moons = BuildAndPlaceSolMoons(
            dimensions,
            systemSeed,
            seed,
            objects,
            moonCoord,
            planets,
            contentCatalog);

        fog.RevealRadius(sunCoord, 0);
        fog.RevealRadius(earthCoord, 0);
        fog.RevealRadius(moonCoord, 0);
        fog.RevealRadius(marsCoord, 0);

        long jupiterMilli = ComputeRadiusMilli(jupiterNorm2);
        PopulateSolPerimeterFeatures(dimensions, systemSeed, sunCoord, marsMilli, jupiterMilli, objects);
        TileResourceDeposit?[] deposits = PopulateResourceDeposits(objects);

        return new StarSystemMap(
            dimensions,
            seed,
            objects,
            deposits,
            fog,
            sunCoord,
            earthCoord,
            moonCoord,
            [.. planets],
            marsCoord,
            [sunCoord],
            moonDescriptor: moons[0],
            moons: [.. moons]);
    }

    private static HexCoord PickSolMarsCoord(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        HexCoord earthCoord,
        long earthNorm2,
        long earthAngleQ30,
        long targetMilli,
        long maxRadiusMilli,
        SpaceObjectKind[] objects)
    {
        long targetCosQ30 = DeterministicNoise.CosQ30(earthAngleQ30);
        long targetSinQ30 = DeterministicNoise.SinQ30(earthAngleQ30);

        HexCoord? bestInBand = null;
        long bestInBandScore = long.MaxValue;
        HexCoord? bestAnyOuter = null;
        long bestAnyOuterScore = long.MaxValue;

        for (int row = 1; row < dimensions.Height - 1; row++)
        {
            for (int col = 1; col < dimensions.Width - 1; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (objects[idx] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                HexCoord candidate = HexCoord.FromOffset(col, row);
                int earthDist = earthCoord.DistanceTo(candidate);
                if (earthDist > 3)
                {
                    continue;
                }

                long norm2 = ComputeHexNorm2(sunCoord, candidate);
                if (norm2 <= earthNorm2)
                {
                    continue;
                }

                if (CountDistinctEmptyTiersAbove(dimensions, sunCoord, objects, norm2, candidate) < 4)
                {
                    continue;
                }

                if (CountEmptyNeighborsExcluding(dimensions, objects, earthCoord, candidate) < 1)
                {
                    continue;
                }

                long rMilli = ComputeRadiusMilli(norm2);
                long anglePenalty = ComputeAnglePenaltyMilli(sunCoord, candidate, rMilli, targetCosQ30, targetSinQ30);
                long score = Math.Abs(rMilli - targetMilli) + ((anglePenalty * 14L) / 10L) + (earthDist == 2 ? 0L : 450L);

                if (rMilli <= maxRadiusMilli && score < bestInBandScore)
                {
                    bestInBandScore = score;
                    bestInBand = candidate;
                }

                if (score < bestAnyOuterScore)
                {
                    bestAnyOuterScore = score;
                    bestAnyOuter = candidate;
                }
            }
        }

        return bestInBand ?? bestAnyOuter
            ?? throw new InvalidOperationException($"Unable to place Mars outside Earth {earthCoord} on {dimensions.Width}x{dimensions.Height}.");
    }

    private static HexCoord PickSolBody(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        long targetMilli,
        long targetAngleQ30,
        long minRadiusMilli,
        long maxRadiusMilli,
        long minNorm2Exclusive,
        long maxNorm2Exclusive,
        int requiredSmallerTiers,
        int requiredLargerTiers,
        HexCoord? requireEarthNeighborPreserved,
        SpaceObjectKind[] objects,
        long requiredLargerInnerTiersBelow = 0L,
        int minLargerInnerTiers = 0,
        bool requireBeltGapAboveMin = false)
    {
        long targetCosQ30 = DeterministicNoise.CosQ30(targetAngleQ30);
        long targetSinQ30 = DeterministicNoise.SinQ30(targetAngleQ30);

        HexCoord? bestInBand = null;
        long bestInBandScore = long.MaxValue;
        HexCoord? bestStrictTier = null;
        long bestStrictTierScore = long.MaxValue;

        for (int row = 1; row < dimensions.Height - 1; row++)
        {
            for (int col = 1; col < dimensions.Width - 1; col++)
            {
                int idx = (row * dimensions.Width) + col;
                if (objects[idx] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                HexCoord candidate = HexCoord.FromOffset(col, row);
                long norm2 = ComputeHexNorm2(sunCoord, candidate);
                if (norm2 <= minNorm2Exclusive || norm2 >= maxNorm2Exclusive)
                {
                    continue;
                }

                if (requiredSmallerTiers > 0 &&
                    CountDistinctEmptyTiersBelow(dimensions, sunCoord, objects, norm2, candidate) < requiredSmallerTiers)
                {
                    continue;
                }

                if (requiredLargerTiers > 0 &&
                    CountDistinctEmptyTiersAbove(dimensions, sunCoord, objects, norm2, candidate) < requiredLargerTiers)
                {
                    continue;
                }

                if (minLargerInnerTiers > 0 &&
                    CountDistinctEmptyTiersBetween(dimensions, sunCoord, objects, norm2, requiredLargerInnerTiersBelow, candidate) < minLargerInnerTiers)
                {
                    continue;
                }

                if (requireBeltGapAboveMin &&
                    CountDistinctEmptyTiersBetween(dimensions, sunCoord, objects, minNorm2Exclusive, norm2, candidate) < 1)
                {
                    continue;
                }

                if (requireEarthNeighborPreserved.HasValue &&
                    CountEmptyNeighborsExcluding(dimensions, objects, requireEarthNeighborPreserved.Value, candidate) < 1)
                {
                    continue;
                }

                long rMilli = ComputeRadiusMilli(norm2);
                long anglePenalty = ComputeAnglePenaltyMilli(sunCoord, candidate, rMilli, targetCosQ30, targetSinQ30);
                long score = ((Math.Abs(rMilli - targetMilli) * 24L) / 10L) + ((anglePenalty * 11L) / 10L);

                if (rMilli >= minRadiusMilli && rMilli <= maxRadiusMilli && score < bestInBandScore)
                {
                    bestInBandScore = score;
                    bestInBand = candidate;
                }

                if (score < bestStrictTierScore)
                {
                    bestStrictTierScore = score;
                    bestStrictTier = candidate;
                }
            }
        }

        return bestInBand ?? bestStrictTier
            ?? throw new InvalidOperationException($"Unable to place Sol planet on {dimensions.Width}x{dimensions.Height}.");
    }

    private static void PopulateSolPerimeterFeatures(
        HexMapDimensions dimensions,
        WorldSeed systemSeed,
        HexCoord sunCoord,
        long marsMilli,
        long jupiterMilli,
        SpaceObjectKind[] objects)
    {
        var emptyCoords = new List<(HexCoord Coord, int Dist, long RadiusMilli, ulong Hash)>();
        HexCoord? jumpGateCoord = null;
        int maxDist = -1;
        ulong bestGateHash = 0;

        for (int row = 0; row < dimensions.Height; row++)
        {
            for (int col = 0; col < dimensions.Width; col++)
            {
                int index = (row * dimensions.Width) + col;
                if (objects[index] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                HexCoord coord = HexCoord.FromOffset(col, row);
                int dist = sunCoord.DistanceTo(coord);
                long rMilli = ComputeRadiusMilli(ComputeHexNorm2(sunCoord, coord));
                ulong hash = systemSeed.NextUInt64((ulong)index + 200UL);
                emptyCoords.Add((coord, dist, rMilli, hash));

                if (dist > maxDist || (dist == maxDist && hash > bestGateHash))
                {
                    maxDist = dist;
                    bestGateHash = hash;
                    jumpGateCoord = coord;
                }
            }
        }

        if (jumpGateCoord.HasValue)
        {
            objects[dimensions.ResolveAxialIndex(jumpGateCoord.Value, out _)] = SpaceObjectKind.JumpGate;
        }

        // Main Asteroid Belt between Mars and Jupiter (strictly between whenever intermediate hex tiers exist),
        // plus subtle outer Nebula pockets.
        long marsToJupiterMilli = jupiterMilli - marsMilli;
        long beltMinMilli = marsToJupiterMilli > 700L ? marsMilli + 350L : marsMilli + 1L;
        long beltMaxMilli = marsToJupiterMilli > 700L ? jupiterMilli - 350L : Math.Max(beltMinMilli, jupiterMilli - 1L);
        bool hasStrictBeltTier = false;
        foreach ((_, _, long rMilli, _) in emptyCoords)
        {
            if (rMilli >= beltMinMilli && rMilli <= beltMaxMilli)
            {
                hasStrictBeltTier = true;
                break;
            }
        }

        if (!hasStrictBeltTier && dimensions.Width <= 15 && dimensions.Height <= 11)
        {
            // On the minimum 15x11 golden layout Mars (norm2=21) and Jupiter (norm2=27) occupy consecutive
            // Eisenstein hex norm2 rings (no integer 3*(a^2+ab+b^2) exists between 21 and 27); match
            // baseline 15x11 behavior at Jupiter's tightest radial tier while larger grids stay strictly between.
            beltMaxMilli = Math.Max(beltMinMilli, jupiterMilli);
        }

        bool placedAnyBeltTile = false;
        (HexCoord Coord, ulong Hash)? fallbackBeltCandidate = null;
        foreach ((HexCoord coord, int dist, long rMilli, ulong hash) in emptyCoords)
        {
            int idx = dimensions.ResolveAxialIndex(coord, out _);
            if (objects[idx] != SpaceObjectKind.Empty)
            {
                continue;
            }

            int rollPermille = (int)(((hash >> 32) * 1000UL) >> 32);
            bool inBeltBand = rMilli >= beltMinMilli && rMilli <= beltMaxMilli;
            if (inBeltBand && rollPermille < 260)
            {
                objects[idx] = SpaceObjectKind.AsteroidBelt;
                placedAnyBeltTile = true;
            }
            else if (dist >= 6 && rollPermille >= 925)
            {
                objects[idx] = SpaceObjectKind.Nebula;
            }
            else if (inBeltBand && (fallbackBeltCandidate is null || hash < fallbackBeltCandidate.Value.Hash))
            {
                fallbackBeltCandidate = (coord, hash);
            }
        }

        if (!placedAnyBeltTile && fallbackBeltCandidate.HasValue)
        {
            objects[dimensions.ResolveAxialIndex(fallbackBeltCandidate.Value.Coord, out _)] = SpaceObjectKind.AsteroidBelt;
        }
    }

    private static int CountDistinctEmptyTiersBelow(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        SpaceObjectKind[] objects,
        long upperExclusiveNorm2,
        HexCoord excluded) =>
        CountDistinctEmptyTiersBetween(dimensions, sunCoord, objects, 0L, upperExclusiveNorm2, excluded);

    private static int CountDistinctEmptyTiersAbove(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        SpaceObjectKind[] objects,
        long lowerExclusiveNorm2,
        HexCoord excluded) =>
        CountDistinctEmptyTiersBetween(dimensions, sunCoord, objects, lowerExclusiveNorm2, long.MaxValue, excluded);

    private static int CountDistinctEmptyTiersBetween(
        HexMapDimensions dimensions,
        HexCoord sunCoord,
        SpaceObjectKind[] objects,
        long lowerExclusiveNorm2,
        long upperExclusiveNorm2,
        HexCoord excluded)
    {
        var tiers = new HashSet<long>();
        for (int row = 1; row < dimensions.Height - 1; row++)
        {
            for (int col = 1; col < dimensions.Width - 1; col++)
            {
                if (objects[(row * dimensions.Width) + col] != SpaceObjectKind.Empty)
                {
                    continue;
                }

                HexCoord c = HexCoord.FromOffset(col, row);
                if (c == excluded)
                {
                    continue;
                }

                long n2 = ComputeHexNorm2(sunCoord, c);
                if (n2 > lowerExclusiveNorm2 && n2 < upperExclusiveNorm2)
                {
                    tiers.Add(n2);
                }
            }
        }

        return tiers.Count;
    }

    private static HexCoord PickSolMoonCoord(
        HexMapDimensions dimensions,
        SpaceObjectKind[] objects,
        HexCoord earthCoord,
        WorldSeed seed)
    {
        var emptyNeighbors = new List<HexCoord>(6);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(earthCoord, dir, out HexCoord neighbor) &&
                objects[dimensions.ResolveAxialIndex(neighbor, out _)] == SpaceObjectKind.Empty &&
                !emptyNeighbors.Contains(neighbor))
            {
                emptyNeighbors.Add(neighbor);
            }
        }

        return emptyNeighbors.Count > 0
            ? emptyNeighbors[seed.NextInt(29UL, emptyNeighbors.Count)]
            : throw new InvalidOperationException($"Unable to place Luna adjacent to Earth {earthCoord}.");
    }

    private static int CountEmptyNeighborsExcluding(
        HexMapDimensions dimensions,
        SpaceObjectKind[] objects,
        HexCoord center,
        HexCoord excluded)
    {
        int count = 0;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (dimensions.TryResolveNeighbor(center, dir, out HexCoord n) &&
                n != excluded &&
                objects[dimensions.ResolveAxialIndex(n, out _)] == SpaceObjectKind.Empty)
            {
                count++;
            }
        }

        return count;
    }

    private static long ApproximateAngleQ30(
        WorldSeed systemSeed,
        HexCoord sunCoord,
        HexCoord coord,
        long fallbackAngleQ30)
    {
        long norm2 = ComputeHexNorm2(sunCoord, coord);
        long rMilli = ComputeRadiusMilli(norm2);
        long bestAngleQ30 = fallbackAngleQ30;
        long bestPenalty = long.MaxValue;
        for (int step = 0; step < 36; step++)
        {
            long angleQ30 = ((long)step * DeterministicNoise.TwoPiQ30) / 36L;
            long penalty = ComputeAnglePenaltyMilli(
                sunCoord,
                coord,
                rMilli,
                DeterministicNoise.CosQ30(angleQ30),
                DeterministicNoise.SinQ30(angleQ30));
            if (penalty < bestPenalty)
            {
                bestPenalty = penalty;
                bestAngleQ30 = angleQ30;
            }
        }

        return bestAngleQ30 + NextAngleJitterQ30(systemSeed, 31UL);
    }

    private static long ComputeAnglePenaltyMilli(
        HexCoord sunCoord,
        HexCoord coord,
        long radiusMilli,
        long targetCosQ30,
        long targetSinQ30)
    {
        long dq = coord.Q - sunCoord.Q;
        long dr = coord.R - sunCoord.R;
        long vx = ((2L * dq) + dr) * 1_732_051L;
        long vz = 3_000_000L * dr;
        long lenScaled = 2000L * radiusMilli;
        long cosAlignQ30 = (long)((((Int128)vx * targetCosQ30) + ((Int128)vz * targetSinQ30)) / lenScaled);
        return ((DeterministicNoise.One - Math.Clamp(cosAlignQ30, -DeterministicNoise.One, DeterministicNoise.One)) * 1000L) / DeterministicNoise.One;
    }

    private static long ComputeHexNorm2(HexCoord sunCoord, HexCoord coord)
    {
        long dq = coord.Q - sunCoord.Q;
        long dr = coord.R - sunCoord.R;
        return 3L * ((dq * dq) + (dq * dr) + (dr * dr));
    }

    private static long ComputeRadiusMilli(long norm2) =>
        norm2 <= 0L ? 0L : DeterministicNoise.IntegerSqrt(norm2 * 1_000_000L);

    private static long NextAngleJitterQ30(WorldSeed systemSeed, ulong salt)
    {
        int signedDeciDeg = systemSeed.NextInt(salt, 360) - 180;
        return ((long)signedDeciDeg * DeterministicNoise.TwoPiQ30) / 3600L;
    }

    private const long DegToQ30Scale = DeterministicNoise.TwoPiQ30;

    private static long DegToQ30(int degrees) => (degrees * DegToQ30Scale) / 360L;
}
