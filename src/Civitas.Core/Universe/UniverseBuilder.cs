using System.Globalization;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.Universe;

/// <summary>
/// Deterministic builder constructing the strongly-typed <see cref="Universe"/> object graph
/// from <see cref="GalaxyMap"/>, the home <see cref="StarSystemMap"/>, and the home <see cref="PlanetMap"/>
/// without eagerly materializing unvisited outer star systems or unvisited planetary surfaces.
/// </summary>
[CLSCompliant(false)]
public static class UniverseBuilder
{
    private static readonly string[] SupergiantSystemNames =
    [
        "Betelgeuse",
        "Antares",
        "Mu Cephei",
        "VY Canis Majoris",
        "UY Scuti",
        "Aldebaran",
    ];

    private static readonly string[] OuterSystemNames =
    [
        "Alpha Centauri",
        "Sirius",
        "Vega",
        "Altair",
        "Procyon",
        "Arcturus",
        "Rigel",
        "Capella",
        "Spica",
        "Polaris",
        "Deneb",
        "Cygnus",
        "Kepler",
        "Fomalhaut",
        "Regulus",
        "Castor",
        "Pollux",
        "Bellatrix",
        "Alnilam",
        "Alnitak",
        "Mintaka",
        "Achernar",
        "Canopus",
        "Hadar",
        "Mimosa",
        "Shaula",
        "Sargas",
        "Kaus Australis",
        "Nunki",
        "Alpheratz",
        "Mirach",
        "Almach",
        "Hamal",
        "Algol",
        "Mirfak",
        "Menkar",
        "Elnath",
        "Alhena",
        "Wezen",
        "Adhara",
        "Aludra",
        "Suhail",
        "Avior",
        "Aspidiske",
        "Miaplacidus",
        "Atria",
        "Peacock",
        "Alnair",
        "Ankaa",
        "Diphda",
        "Rasalhague",
        "Etamin",
        "Eltanin",
        "Sadr",
        "Albireo",
        "Tarazed",
        "Enif",
        "Markab",
        "Scheat",
        "Matar",
        "Sadalsuud",
        "Sadalmelik",
        "Caph",
        "Schedar",
    ];

    private static readonly string[] SectorPrefixes =
    [
        "Orion",
        "Andromeda",
        "Perseus",
        "Cygnus",
        "Carina",
        "Lyra",
        "Vela",
        "Centaurus",
    ];

    /// <summary>
    /// Builds a complete <see cref="Universe"/> hierarchy for <paramref name="seed"/>,
    /// injecting <paramref name="homeStarSystemMap"/> and <paramref name="homePlanetMap"/> directly
    /// while keeping outer planets lazily materialized on demand.
    /// </summary>
    public static Universe Build(
        WorldSeed seed,
        GalaxyMap galaxyMap,
        StarSystemMap homeStarSystemMap,
        PlanetMap homePlanetMap,
        string? universeName = null,
        IGameContentCatalog? contentCatalog = null,
        HexMapDimensions? outerPlanetDimensions = null)
    {
        ArgumentNullException.ThrowIfNull(galaxyMap);
        ArgumentNullException.ThrowIfNull(homeStarSystemMap);
        ArgumentNullException.ThrowIfNull(homePlanetMap);

        string resolvedName = string.IsNullOrWhiteSpace(universeName)
            ? DeriveUniverseName(seed)
            : universeName;

        HexMapDimensions systemDimensions = homeStarSystemMap.Dimensions;
        HexMapDimensions planetDimensions = homePlanetMap.Dimensions;
        HexMapDimensions resolvedOuterPlanetDimensions = outerPlanetDimensions ?? planetDimensions;

        var starSystems = new List<StarSystem>();
        StarSystem? homeStarSystem = null;
        Planet? homePlanet = null;

        var visitedAnchors = new HashSet<HexCoord>();
        int nextSystemId = 0;
        int outerNameCursor = 0;
        int supergiantNameCursor = 0;

        for (int row = 0; row < galaxyMap.Dimensions.Height; row++)
        {
            for (int col = 0; col < galaxyMap.Dimensions.Width; col++)
            {
                HexCoord tileCoord = HexCoord.FromOffset(col, row);
                if (!galaxyMap.TryResolveStarSystemAnchor(tileCoord, out HexCoord systemCoord) ||
                    !visitedAnchors.Add(systemCoord))
                {
                    continue;
                }

                GalacticQuadrant quadrant = galaxyMap.GetQuadrant(systemCoord);
                int systemId = nextSystemId++;
                IReadOnlyList<HexCoord> footprint = galaxyMap.GetStarSystemFootprint(systemCoord);

                if (systemCoord == galaxyMap.HomeSystemCoord)
                {
                    (StarSystem builtHome, Planet builtEarth) = BuildHomeStarSystem(
                        systemId,
                        systemCoord,
                        quadrant,
                        homeStarSystemMap,
                        homePlanetMap,
                        contentCatalog,
                        footprint);
                    starSystems.Add(builtHome);
                    homeStarSystem = builtHome;
                    homePlanet = builtEarth;
                }
                else
                {
                    bool isSupergiant = footprint.Count > 1;
                    WorldSeed outerSeed = galaxyMap.DeriveSystemSeed(systemCoord);
                    string systemName = isSupergiant
                        ? ResolveIndexedSystemName(outerSeed, supergiantNameCursor++, SupergiantSystemNames, "Hyperion", 317UL)
                        : ResolveIndexedSystemName(outerSeed, outerNameCursor++, OuterSystemNames, "Sector", 311UL);
                    StarSystem outerSystem = BuildOuterStarSystem(
                        systemId,
                        systemName,
                        outerSeed,
                        systemCoord,
                        quadrant,
                        systemDimensions,
                        resolvedOuterPlanetDimensions,
                        contentCatalog,
                        footprint,
                        isSupergiant);
                    starSystems.Add(outerSystem);
                }
            }
        }

        if (homeStarSystem is null || homePlanet is null)
        {
            throw new ArgumentException(
                "GalaxyMap must contain a StarSystem tile at HomeSystemCoord.",
                nameof(galaxyMap));
        }

        return new Universe(
            resolvedName,
            seed,
            galaxyMap,
            starSystems,
            homeStarSystem,
            homePlanet,
            contentCatalog);
    }

    private static (StarSystem HomeSystem, Planet HomePlanet) BuildHomeStarSystem(
        int systemId,
        HexCoord systemCoord,
        GalacticQuadrant quadrant,
        StarSystemMap homeStarSystemMap,
        PlanetMap homePlanetMap,
        IGameContentCatalog? contentCatalog,
        IReadOnlyList<HexCoord> footprint)
    {
        (double radiusScale, double luminosity) = SunSpectralClass.ClassG.GetBaselineProfile();
        var sol = new Sun(
            id: 0,
            name: "Sol",
            spectralClass: SunSpectralClass.ClassG,
            coord: homeStarSystemMap.SunCoord,
            radiusScale: radiusScale,
            luminosity: luminosity);

        var planets = new List<Planet>(homeStarSystemMap.Planets.Count + 1);
        Planet? earth = null;

        foreach (PlanetDescriptor descriptor in homeStarSystemMap.Planets)
        {
            bool isHomeworld = descriptor.Id == 0;
            PlanetBodyKind legacyBodyKind = MapBodyKind(descriptor, isHomeworld);
            PlanetBodyKind bodyKind = GameContentCatalog.ResolveArchetypeAndBodyKind(
                contentCatalog,
                descriptor.Kind,
                legacyBodyKind,
                isHomeworld ? homePlanetMap.PlanetArchetypeId : descriptor.ArchetypeId,
                out string? resolvedArchetypeId);
            HexMapDimensions bodyDims = isHomeworld
                ? homePlanetMap.Dimensions
                : GameContentCatalog.ResolveBodyPlanetDimensions(
                    contentCatalog,
                    descriptor.Kind,
                    bodyKind,
                    resolvedArchetypeId,
                    homePlanetMap.Dimensions);
            Planet planet = new(
                descriptor.Id,
                descriptor.Name,
                descriptor.PlanetSeed,
                descriptor.SystemCoord,
                bodyKind,
                descriptor.Kind,
                bodyDims,
                isHomeworld: isHomeworld,
                existingMap: isHomeworld ? homePlanetMap : null,
                contentCatalog: contentCatalog,
                planetArchetypeId: isHomeworld ? homePlanetMap.PlanetArchetypeId : resolvedArchetypeId,
                preserveLegacyKindWhenImplicit: !isHomeworld && string.IsNullOrWhiteSpace(descriptor.ArchetypeId),
                hasRings: descriptor.HasRings,
                parentPlanetId: descriptor.ParentPlanetId);

            planets.Add(planet);
            if (isHomeworld)
            {
                earth = planet;
            }
        }

        if (earth is null)
        {
            throw new ArgumentException(
                "Home StarSystemMap must include homeworld PlanetDescriptor with Id 0.",
                nameof(homeStarSystemMap));
        }

        string? requestedHomeMoonArchetypeId = ResolveMoonArchetypeId(contentCatalog, "planet.lunar_moon");
        PlanetBodyKind homeMoonBodyKind = GameContentCatalog.ResolveArchetypeAndBodyKind(
            contentCatalog,
            PlanetKind.AridMars,
            PlanetBodyKind.Moon,
            requestedHomeMoonArchetypeId,
            out string? homeMoonArchetypeId);
        HexMapDimensions moonDims = GameContentCatalog.ResolveBodyPlanetDimensions(
            contentCatalog,
            PlanetKind.AridMars,
            homeMoonBodyKind,
            homeMoonArchetypeId,
            homePlanetMap.Dimensions);
        planets.Add(new Planet(
            id: homeStarSystemMap.Planets.Count,
            name: "Luna",
            planetSeed: homeStarSystemMap.Seed.Derive(0x4D4F_4F4E_4C55_4E41UL),
            coord: homeStarSystemMap.MoonCoord,
            bodyKind: homeMoonBodyKind,
            generationKind: PlanetKind.AridMars,
            mapDimensions: moonDims,
            isHomeworld: false,
            existingMap: null,
            contentCatalog: contentCatalog,
            planetArchetypeId: homeMoonArchetypeId,
            preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(requestedHomeMoonArchetypeId),
            hasRings: false,
            parentPlanetId: earth.Id));

        foreach (PlanetDescriptor moonDesc in homeStarSystemMap.Moons)
        {
            if (moonDesc.SystemCoord == homeStarSystemMap.MoonCoord)
            {
                continue;
            }

            string? requestedMoonArchId = ResolveMoonArchetypeId(contentCatalog, moonDesc.ArchetypeId);
            PlanetBodyKind moonBodyKind = ResolveBodyArchetypeOrFallback(
                contentCatalog,
                moonDesc.Kind,
                moonDesc.BodyKind ?? PlanetBodyKind.Moon,
                requestedMoonArchId,
                moonDesc.AllowImplicitCatalogArchetype,
                out string? resolvedMoonArchId);
            HexMapDimensions extraMoonDims = GameContentCatalog.ResolveBodyPlanetDimensions(
                contentCatalog,
                moonDesc.Kind,
                moonBodyKind,
                resolvedMoonArchId,
                homePlanetMap.Dimensions,
                moonDesc.AllowImplicitCatalogArchetype);
            planets.Add(new Planet(
                id: planets.Count,
                name: moonDesc.Name,
                planetSeed: moonDesc.PlanetSeed,
                coord: moonDesc.SystemCoord,
                bodyKind: moonBodyKind,
                generationKind: moonDesc.Kind,
                mapDimensions: extraMoonDims,
                isHomeworld: false,
                existingMap: null,
                contentCatalog: contentCatalog,
                planetArchetypeId: resolvedMoonArchId,
                preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(requestedMoonArchId),
                hasRings: moonDesc.HasRings,
                parentPlanetId: moonDesc.ParentPlanetId,
                allowImplicitCatalogArchetype: moonDesc.AllowImplicitCatalogArchetype));
        }

        var system = new StarSystem(
            systemId,
            name: "Sol",
            homeStarSystemMap.Seed,
            systemCoord,
            [sol],
            planets,
            spatialMap: homeStarSystemMap,
            isHomeSystem: true,
            quadrant: quadrant,
            footprintTiles: footprint);

        return (system, earth);
    }

    /// <summary>
    /// Resolves catalog archetype and body kind, or preserves <paramref name="legacyBodyKind"/>
    /// when implicit catalog resolution is disabled and no explicit archetype is provided.
    /// </summary>
    public static PlanetBodyKind ResolveBodyArchetypeOrFallback(
        IGameContentCatalog? contentCatalog,
        PlanetKind kind,
        PlanetBodyKind legacyBodyKind,
        string? requestedArchetypeId,
        bool allowImplicitCatalogArchetype,
        out string? resolvedArchetypeId)
    {
        if (!allowImplicitCatalogArchetype && requestedArchetypeId is null)
        {
            resolvedArchetypeId = null;
            return legacyBodyKind;
        }

        return GameContentCatalog.ResolveArchetypeAndBodyKind(
            contentCatalog,
            kind,
            legacyBodyKind,
            requestedArchetypeId,
            out resolvedArchetypeId);
    }

    private static string? ResolveMoonArchetypeId(IGameContentCatalog? contentCatalog, string? requestedArchetypeId)
    {
        if (string.IsNullOrWhiteSpace(requestedArchetypeId))
        {
            return null;
        }

        return contentCatalog is null ||
            (contentCatalog.TryGetPlanetArchetype(requestedArchetypeId, out PlanetArchetypeDefinition? moonArch) &&
             moonArch.BodyKind == PlanetBodyKind.Moon)
            ? requestedArchetypeId
            : null;
    }

    private static StarSystem BuildOuterStarSystem(
        int systemId,
        string systemName,
        WorldSeed outerSeed,
        HexCoord systemCoord,
        GalacticQuadrant quadrant,
        HexMapDimensions systemDimensions,
        HexMapDimensions planetDimensions,
        IGameContentCatalog? contentCatalog,
        IReadOnlyList<HexCoord> footprint,
        bool isSupergiant)
    {
        Sun[] suns = BuildOuterSuns(systemName, outerSeed, systemDimensions, isSupergiant);
        HexCoord[] sunCoords = new HexCoord[suns.Length];
        for (int i = 0; i < suns.Length; i++)
        {
            sunCoords[i] = suns[i].Coord;
        }

        int minOrbitDistance = isSupergiant ? 4 : 2;
        Planet[] planets = BuildOuterLazyPlanets(outerSeed, systemDimensions, planetDimensions, sunCoords, contentCatalog, minOrbitDistance);

        return new StarSystem(
            systemId,
            systemName,
            outerSeed,
            systemCoord,
            suns,
            planets,
            spatialMap: null,
            isHomeSystem: false,
            quadrant: quadrant,
            footprintTiles: footprint);
    }

    internal static HexCoord[] BuildOuterSunCoords(
        WorldSeed outerSeed,
        HexMapDimensions systemDimensions,
        bool isSupergiant = false)
    {
        ArgumentNullException.ThrowIfNull(systemDimensions);
        HexCoord primaryCoord = HexCoord.FromOffset(systemDimensions.Width / 2, systemDimensions.Height / 2);
        int multiplicityRoll = outerSeed.NextInt(101UL, 20);
        int targetStarCount = multiplicityRoll switch
        {
            < 9 => 1,
            < 16 => 2,
            _ => 3,
        };

        var sunCoords = new List<HexCoord>(targetStarCount) { primaryCoord };
        bool useWideSeparation = isSupergiant && systemDimensions.Width >= 15 && systemDimensions.Height >= 15;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (sunCoords.Count >= targetStarCount)
            {
                break;
            }

            if (systemDimensions.TryResolveNeighbor(primaryCoord, dir, out HexCoord step1))
            {
                HexCoord candidate = step1;
                if (useWideSeparation &&
                    systemDimensions.TryResolveNeighbor(step1, dir, out HexCoord step2))
                {
                    candidate = step2;
                }

                if (!sunCoords.Contains(candidate))
                {
                    sunCoords.Add(candidate);
                }
            }
        }

        return [.. sunCoords];
    }

    private static Sun[] BuildOuterSuns(
        string systemName,
        WorldSeed outerSeed,
        HexMapDimensions systemDimensions,
        bool isSupergiant)
    {
        HexCoord[] sunCoords = BuildOuterSunCoords(outerSeed, systemDimensions, isSupergiant);

        var suns = new Sun[sunCoords.Length];
        string[] componentSuffix = ["A", "B", "C"];

        for (int i = 0; i < sunCoords.Length; i++)
        {
            SunSpectralClass spectralClass = isSupergiant && i == 0
                ? SunSpectralClass.RedSupergiant
                : PickSpectralClass(outerSeed, i);
            (double baseRadius, double baseLuminosity) = spectralClass.GetBaselineProfile();
            double jitter = 0.90 + (outerSeed.NextUnitDouble(150UL + (ulong)i) * 0.20);
            string starName = sunCoords.Length == 1
                ? systemName
                : string.Create(CultureInfo.InvariantCulture, $"{systemName} {componentSuffix[i]}");

            suns[i] = new Sun(
                id: i,
                name: starName,
                spectralClass: spectralClass,
                coord: sunCoords[i],
                radiusScale: baseRadius * jitter,
                luminosity: baseLuminosity * jitter);
        }

        return suns;
    }

    private static Planet[] BuildOuterLazyPlanets(
        WorldSeed outerSeed,
        HexMapDimensions systemDimensions,
        HexMapDimensions planetDimensions,
        HexCoord[] sunCoords,
        IGameContentCatalog? contentCatalog,
        int minOrbitDistance)
    {
        // Derive lightweight outer planet metadata deterministically without retaining a StarSystemMap.
        StarSystemMap previewMap = StarSystemGenerator.GenerateOuterSystem(systemDimensions, outerSeed, sunCoords, contentCatalog, minOrbitDistance);
        var planets = new Planet[previewMap.Planets.Count + 1];

        for (int i = 0; i < previewMap.Planets.Count; i++)
        {
            PlanetDescriptor descriptor = previewMap.Planets[i];
            PlanetBodyKind bodyKind = GameContentCatalog.ResolveArchetypeAndBodyKind(
                contentCatalog,
                descriptor.Kind,
                MapBodyKind(descriptor, isHomeworld: false),
                descriptor.ArchetypeId,
                out string? resolvedArchetypeId);
            HexMapDimensions bodyDims = GameContentCatalog.ResolveBodyPlanetDimensions(
                contentCatalog,
                descriptor.Kind,
                bodyKind,
                resolvedArchetypeId,
                planetDimensions);
            planets[i] = new Planet(
                descriptor.Id,
                descriptor.Name,
                descriptor.PlanetSeed,
                descriptor.SystemCoord,
                bodyKind,
                descriptor.Kind,
                bodyDims,
                isHomeworld: false,
                existingMap: null,
                contentCatalog: contentCatalog,
                planetArchetypeId: resolvedArchetypeId,
                preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(descriptor.ArchetypeId),
                hasRings: descriptor.HasRings);
        }

        PlanetDescriptor previewMoon = previewMap.MoonDescriptor ?? previewMap.FindMoonAt(previewMap.MoonCoord)!;
        string? requestedOuterMoonArchetypeId = previewMoon.ArchetypeId;
        PlanetKind moonGenKind = previewMoon.Kind;
        PlanetBodyKind outerMoonBodyKind = ResolveBodyArchetypeOrFallback(
            contentCatalog,
            moonGenKind,
            previewMoon.BodyKind ?? PlanetBodyKind.Moon,
            requestedOuterMoonArchetypeId,
            previewMoon.AllowImplicitCatalogArchetype,
            out string? outerMoonArchetypeId);
        HexMapDimensions moonDims = GameContentCatalog.ResolveBodyPlanetDimensions(
            contentCatalog,
            moonGenKind,
            outerMoonBodyKind,
            outerMoonArchetypeId,
            planetDimensions,
            previewMoon.AllowImplicitCatalogArchetype);
        planets[previewMap.Planets.Count] = new Planet(
            id: previewMap.Planets.Count,
            name: previewMoon.Name,
            planetSeed: previewMoon.PlanetSeed,
            coord: previewMap.MoonCoord,
            bodyKind: outerMoonBodyKind,
            generationKind: moonGenKind,
            mapDimensions: moonDims,
            isHomeworld: false,
            existingMap: null,
            contentCatalog: contentCatalog,
            planetArchetypeId: outerMoonArchetypeId,
            preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(requestedOuterMoonArchetypeId),
            parentPlanetId: previewMoon.ParentPlanetId,
            allowImplicitCatalogArchetype: previewMoon.AllowImplicitCatalogArchetype);

        return planets;
    }

    private static SunSpectralClass PickSpectralClass(WorldSeed seed, int starIndex)
    {
        int roll = seed.NextInt(200UL + (ulong)starIndex, 100);
        return roll switch
        {
            < 5 => SunSpectralClass.BlueHypergiant,
            < 11 => SunSpectralClass.ClassO,
            < 20 => SunSpectralClass.ClassB,
            < 30 => SunSpectralClass.ClassA,
            < 42 => SunSpectralClass.ClassF,
            < 56 => SunSpectralClass.ClassG,
            < 68 => SunSpectralClass.ClassK,
            < 79 => SunSpectralClass.OrangeDwarf,
            < 88 => SunSpectralClass.ClassM,
            < 93 => SunSpectralClass.WhiteDwarf,
            < 97 => SunSpectralClass.NeutronStar,
            _ => SunSpectralClass.Pulsar,
        };
    }

    internal static PlanetBodyKind MapBodyKind(PlanetDescriptor descriptor, bool isHomeworld)
    {
        if (isHomeworld)
        {
            return PlanetBodyKind.Terrestrial;
        }

        if (descriptor.BodyKind is { } explicitBodyKind)
        {
            return explicitBodyKind;
        }

        return descriptor.Kind switch
        {
            PlanetKind.EarthLike => descriptor.Id >= 4 ? PlanetBodyKind.GasGiant : PlanetBodyKind.Terrestrial,
            PlanetKind.AridMars or PlanetKind.Mars => PlanetBodyKind.DesertWorld,
            PlanetKind.IceWorld => PlanetBodyKind.IceWorld,
            PlanetKind.VolcanicToxic => descriptor.Id % 3 == 0 ? PlanetBodyKind.GasGiant : PlanetBodyKind.Barren,
            _ => PlanetBodyKind.Barren,
        };
    }

    private static string ResolveIndexedSystemName(
        WorldSeed outerSeed,
        int index,
        string[] names,
        string fallbackPrefix,
        ulong salt)
    {
        if (index < names.Length)
        {
            return names[index];
        }

        int code = 100 + outerSeed.NextInt(salt, 900);
        return string.Create(CultureInfo.InvariantCulture, $"{fallbackPrefix}-{code}");
    }

    private static string DeriveUniverseName(WorldSeed seed)
    {
        string prefix = SectorPrefixes[seed.NextInt(77UL, SectorPrefixes.Length)];
        string suffix = seed.ToString()[..4];
        return string.Create(CultureInfo.InvariantCulture, $"{prefix} Expanse {suffix}");
    }
}
