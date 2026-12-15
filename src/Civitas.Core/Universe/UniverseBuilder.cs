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
    private static readonly string[] OuterSystemNames =
    [
        "Alpha Centauri",
        "Sirius",
        "Vega",
        "Altair",
        "Procyon",
        "Arcturus",
        "Rigel",
        "Betelgeuse",
        "Aldebaran",
        "Capella",
        "Spica",
        "Polaris",
        "Antares",
        "Deneb",
        "Cygnus",
        "Kepler",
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

        int nextSystemId = 0;
        int outerNameCursor = 0;

        for (int row = 0; row < galaxyMap.Dimensions.Height; row++)
        {
            for (int col = 0; col < galaxyMap.Dimensions.Width; col++)
            {
                if (galaxyMap.GetObject(col, row) != SpaceObjectKind.StarSystem)
                {
                    continue;
                }

                HexCoord systemCoord = HexCoord.FromOffset(col, row);
                GalacticQuadrant quadrant = galaxyMap.GetQuadrant(systemCoord);
                int systemId = nextSystemId++;

                if (systemCoord == galaxyMap.HomeSystemCoord)
                {
                    (StarSystem builtHome, Planet builtEarth) = BuildHomeStarSystem(
                        systemId,
                        systemCoord,
                        quadrant,
                        homeStarSystemMap,
                        homePlanetMap,
                        contentCatalog);
                    starSystems.Add(builtHome);
                    homeStarSystem = builtHome;
                    homePlanet = builtEarth;
                }
                else
                {
                    WorldSeed outerSeed = galaxyMap.DeriveSystemSeed(systemCoord);
                    string systemName = ResolveOuterSystemName(outerSeed, outerNameCursor++);
                    StarSystem outerSystem = BuildOuterStarSystem(
                        systemId,
                        systemName,
                        outerSeed,
                        systemCoord,
                        quadrant,
                        systemDimensions,
                        resolvedOuterPlanetDimensions,
                        contentCatalog);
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
        IGameContentCatalog? contentCatalog)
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
                preserveLegacyKindWhenImplicit: !isHomeworld && string.IsNullOrWhiteSpace(descriptor.ArchetypeId));

            planets.Add(planet);
            if (isHomeworld)
            {
                earth = planet;
            }
        }

        string? requestedHomeMoonArchetypeId = contentCatalog is null ||
            (contentCatalog.TryGetPlanetArchetype("planet.lunar_moon", out PlanetArchetypeDefinition? homeMoonArch) &&
             homeMoonArch.BodyKind == PlanetBodyKind.Moon)
            ? "planet.lunar_moon"
            : null;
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
            preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(requestedHomeMoonArchetypeId)));

        if (earth is null)
        {
            throw new ArgumentException(
                "Home StarSystemMap must include homeworld PlanetDescriptor with Id 0.",
                nameof(homeStarSystemMap));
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
            quadrant: quadrant);

        return (system, earth);
    }

    private static StarSystem BuildOuterStarSystem(
        int systemId,
        string systemName,
        WorldSeed outerSeed,
        HexCoord systemCoord,
        GalacticQuadrant quadrant,
        HexMapDimensions systemDimensions,
        HexMapDimensions planetDimensions,
        IGameContentCatalog? contentCatalog)
    {
        Sun[] suns = BuildOuterSuns(systemName, outerSeed, systemDimensions);
        HexCoord[] sunCoords = new HexCoord[suns.Length];
        for (int i = 0; i < suns.Length; i++)
        {
            sunCoords[i] = suns[i].Coord;
        }

        Planet[] planets = BuildOuterLazyPlanets(outerSeed, systemDimensions, planetDimensions, sunCoords, contentCatalog);

        return new StarSystem(
            systemId,
            systemName,
            outerSeed,
            systemCoord,
            suns,
            planets,
            spatialMap: null,
            isHomeSystem: false,
            quadrant: quadrant);
    }

    internal static HexCoord[] BuildOuterSunCoords(
        WorldSeed outerSeed,
        HexMapDimensions systemDimensions)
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
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (sunCoords.Count >= targetStarCount)
            {
                break;
            }

            if (systemDimensions.TryResolveNeighbor(primaryCoord, dir, out HexCoord neighbor) &&
                !sunCoords.Contains(neighbor))
            {
                sunCoords.Add(neighbor);
            }
        }

        return [.. sunCoords];
    }

    private static Sun[] BuildOuterSuns(
        string systemName,
        WorldSeed outerSeed,
        HexMapDimensions systemDimensions)
    {
        HexCoord[] sunCoords = BuildOuterSunCoords(outerSeed, systemDimensions);

        var suns = new Sun[sunCoords.Length];
        string[] componentSuffix = ["A", "B", "C"];

        for (int i = 0; i < sunCoords.Length; i++)
        {
            SunSpectralClass spectralClass = PickSpectralClass(outerSeed, i);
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
        IGameContentCatalog? contentCatalog)
    {
        // Derive lightweight outer planet metadata deterministically without retaining a StarSystemMap.
        StarSystemMap previewMap = StarSystemGenerator.GenerateOuterSystem(systemDimensions, outerSeed, sunCoords, contentCatalog);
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
                preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(descriptor.ArchetypeId));
        }

        PlanetDescriptor? previewMoon = previewMap.MoonDescriptor;
        string? requestedOuterMoonArchetypeId = previewMoon?.ArchetypeId ??
            (contentCatalog is null ||
             (contentCatalog.TryGetPlanetArchetype("planet.lunar_moon", out PlanetArchetypeDefinition? outerMoonArch) &&
              outerMoonArch.BodyKind == PlanetBodyKind.Moon)
                ? "planet.lunar_moon"
                : null);
        PlanetKind moonGenKind = previewMoon?.Kind ?? PlanetKind.AridMars;
        PlanetBodyKind outerMoonBodyKind = GameContentCatalog.ResolveArchetypeAndBodyKind(
            contentCatalog,
            moonGenKind,
            previewMoon?.BodyKind ?? PlanetBodyKind.Moon,
            requestedOuterMoonArchetypeId,
            out string? outerMoonArchetypeId);
        HexMapDimensions moonDims = GameContentCatalog.ResolveBodyPlanetDimensions(
            contentCatalog,
            moonGenKind,
            outerMoonBodyKind,
            outerMoonArchetypeId,
            planetDimensions);
        planets[previewMap.Planets.Count] = new Planet(
            id: previewMap.Planets.Count,
            name: previewMoon?.Name ?? "Luna",
            planetSeed: previewMoon?.PlanetSeed ?? previewMap.Seed.Derive(0x4D4F_4F4E_4C55_4E41UL),
            coord: previewMap.MoonCoord,
            bodyKind: outerMoonBodyKind,
            generationKind: moonGenKind,
            mapDimensions: moonDims,
            isHomeworld: false,
            existingMap: null,
            contentCatalog: contentCatalog,
            planetArchetypeId: outerMoonArchetypeId,
            preserveLegacyKindWhenImplicit: string.IsNullOrWhiteSpace(requestedOuterMoonArchetypeId));

        return planets;
    }

    private static SunSpectralClass PickSpectralClass(WorldSeed seed, int starIndex)
    {
        int roll = seed.NextInt(200UL + (ulong)starIndex, 100);
        return roll switch
        {
            < 6 => SunSpectralClass.ClassO,
            < 16 => SunSpectralClass.ClassB,
            < 28 => SunSpectralClass.ClassA,
            < 44 => SunSpectralClass.ClassF,
            < 66 => SunSpectralClass.ClassG,
            < 82 => SunSpectralClass.ClassK,
            < 95 => SunSpectralClass.ClassM,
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

    private static string ResolveOuterSystemName(WorldSeed outerSeed, int index)
    {
        if (index < OuterSystemNames.Length)
        {
            return OuterSystemNames[index];
        }

        int code = 100 + outerSeed.NextInt(311UL, 900);
        return string.Create(CultureInfo.InvariantCulture, $"Sector-{code}");
    }

    private static string DeriveUniverseName(WorldSeed seed)
    {
        string prefix = SectorPrefixes[seed.NextInt(77UL, SectorPrefixes.Length)];
        string suffix = seed.ToString()[..4];
        return string.Create(CultureInfo.InvariantCulture, $"{prefix} Expanse {suffix}");
    }
}
