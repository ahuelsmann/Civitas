using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Space;

/// <summary>
/// Pure-C# off-thread planet generation plan enabling async background <see cref="PlanetMap"/> generation
/// followed by main-thread session attachment.
/// </summary>
[CLSCompliant(false)]
public readonly record struct PlanetSurfacePreparationSpec(
    HexCoord StarSystemCoord,
    HexCoord PlanetCoord,
    PlanetDescriptor Descriptor,
    PlanetBodyKind BodyKind,
    HexMapDimensions Dimensions,
    bool IsAlreadyMaterialized,
    string? PlanetArchetypeId = null,
    bool PreserveLegacyKindWhenImplicit = true,
    bool IsHomeSystem = false);

public sealed partial class MultiScaleCampaignSession
{
    /// <summary>
    /// Gets whether <see cref="RevealAllSystemsAndBodiesForDemo"/> has unlocked galaxy-wide demo exploration,
    /// ensuring newly visited outer star systems reveal all celestial bodies on first entry.
    /// </summary>
    public bool IsDemoGalaxyRevealed { get; private set; }

    internal static HexMapDimensions ResolveDefaultOuterPlanetDimensions(HexMapDimensions homePlanetDimensions) =>
        homePlanetDimensions.Width > 64 || homePlanetDimensions.Height > 40
            ? StarSystemTurnSession.DefaultDemoPlanetDimensions
            : homePlanetDimensions;

    /// <summary>
    /// Selects and enters any revealed celestial body (Earth, Mars, Luna, or any revealed outer planet)
    /// at <paramref name="celestialCoord"/> inside <see cref="ActiveStarSystemSession"/>,
    /// initializing a playable <see cref="PlanetTurnSession"/> (with a Settler on terrestrial bodies) on first visit.
    /// </summary>
    public bool TrySelectPlanet(HexCoord celestialCoord) =>
        TrySelectPlanet(celestialCoord, allowUnexplored: false);

    /// <summary>
    /// Selects and enters any celestial body at <paramref name="celestialCoord"/> inside
    /// <see cref="ActiveStarSystemSession"/>, optionally bypassing Fog-of-War exploration checks.
    /// </summary>
    public bool TrySelectPlanet(HexCoord celestialCoord, bool allowUnexplored)
    {
        if (TryActivateHomeEarth(celestialCoord))
        {
            return true;
        }

        if (!ActiveStarSystemSession.TryGetOrCreatePlanetSurface(celestialCoord, out ColonizedBody? surface, allowUnexplored) ||
            surface is null)
        {
            return false;
        }

        surface.Session.AttachEventCollector(Events, surface.Descriptor.Name);
        surface.Session.SyncTurnNumber(TurnNumber);
        Universe.FindStarSystem(ActiveStarSystemCoord)
            ?.FindPlanetAt(surface.Descriptor.SystemCoord)
            ?.AttachMaterializedMap(surface.Map);

        ActivatePlanet(surface);
        return true;
    }

    /// <summary>
    /// Enters any revealed star system at <paramref name="galaxyCoord"/> from the Galaxy view,
    /// lazily materializing its <see cref="StarSystemTurnSession"/> (including 1 to 3 suns) if not yet visited.
    /// </summary>
    public bool TrySelectStarSystem(HexCoord galaxyCoord) =>
        TrySelectStarSystem(galaxyCoord, allowUnexplored: false);

    /// <summary>
    /// Enters any star system at <paramref name="galaxyCoord"/> from the Galaxy view,
    /// optionally bypassing Fog-of-War exploration checks.
    /// </summary>
    public bool TrySelectStarSystem(HexCoord galaxyCoord, bool allowUnexplored)
    {
        if (!GalaxySession.TryGetOrMaterializeStarSystem(galaxyCoord, out StarSystemTurnSession? system, allowUnexplored) ||
            system is null)
        {
            return false;
        }

        _ = GalaxySession.Map.TryResolveStarSystemAnchor(galaxyCoord, out HexCoord canonical);
        if (IsDemoGalaxyRevealed)
        {
            RevealAllBodiesInSystem(system);
        }

        ActiveStarSystemCoord = canonical;
        ActiveStarSystemSession = system;
        Universe.FindStarSystem(canonical)?.AttachSpatialMap(system.Map);
        SelectDefaultPlanetForSystem(canonical, system);
        return true;
    }

    /// <summary>
    /// Resolves a pure generation spec for <paramref name="celestialCoord"/> in <see cref="ActiveStarSystemSession"/>
    /// so <see cref="PlanetMapGenerator.GenerateParallel"/> can run on a background thread without touching session state.
    /// </summary>
    public bool TryCreatePlanetPreparationSpec(
        HexCoord celestialCoord,
        bool allowUnexplored,
        out PlanetSurfacePreparationSpec spec)
    {
        if (TryIsHomeEarthCoord(celestialCoord))
        {
            spec = new PlanetSurfacePreparationSpec(
                ActiveStarSystemCoord,
                HomeStarSystemSession.Map.EarthCoord,
                HomePlanetDescriptor,
                PlanetBodyKind.Terrestrial,
                PlanetDimensions,
                IsAlreadyMaterialized: true,
                PlanetArchetypeId: HomePlanetMap.PlanetArchetypeId,
                PreserveLegacyKindWhenImplicit: false,
                IsHomeSystem: true);
            return true;
        }

        if (!ActiveStarSystemSession.TryResolvePlanetGenerationSpec(
                celestialCoord,
                allowUnexplored,
                out PlanetDescriptor? descriptor,
                out PlanetBodyKind bodyKind,
                out HexMapDimensions surfaceDimensions,
                out string? planetArchetypeId,
                out bool preserveLegacyKindWhenImplicit,
                out bool alreadyMaterialized) ||
            descriptor is null)
        {
            spec = default;
            return false;
        }

        spec = new PlanetSurfacePreparationSpec(
            ActiveStarSystemCoord,
            descriptor.SystemCoord,
            descriptor,
            bodyKind,
            surfaceDimensions,
            alreadyMaterialized,
            planetArchetypeId,
            preserveLegacyKindWhenImplicit,
            IsHomeSystem: ReferenceEquals(ActiveStarSystemSession, HomeStarSystemSession));
        return true;
    }

    /// <summary>
    /// Generates a background <see cref="PlanetMap"/> for <paramref name="spec"/> using
    /// parallel row generation and the campaign's <see cref="IGameContentCatalog"/> without mutating session state.
    /// </summary>
    public static PlanetMap GeneratePreparedPlanetMap(
        in PlanetSurfacePreparationSpec spec,
        IGameContentCatalog? contentCatalog,
        CancellationToken cancellationToken = default) =>
        PlanetMapGenerator.GenerateForDescriptor(
            spec.Dimensions,
            spec.Descriptor.Kind,
            spec.Descriptor.PlanetSeed,
            includeSampleBorder: false,
            bodyKind: spec.BodyKind,
            useEarthTemplate: spec.Descriptor.UseEarthTemplate,
            contentCatalog: contentCatalog,
            planetArchetypeId: spec.PlanetArchetypeId ?? spec.Descriptor.ArchetypeId,
            preserveLegacyKindWhenImplicit: spec.PreserveLegacyKindWhenImplicit,
            useParallel: true,
            cancellationToken: cancellationToken,
            allowImplicitCatalogArchetype: spec.Descriptor.AllowImplicitCatalogArchetype);

    /// <summary>
    /// Attaches a background-generated <paramref name="prebuiltMap"/> to <see cref="ActiveStarSystemSession"/>
    /// and switches the active planet theater to <paramref name="spec"/>.
    /// </summary>
    public bool TrySelectPreparedPlanet(
        in PlanetSurfacePreparationSpec spec,
        PlanetMap? prebuiltMap,
        bool allowUnexplored = false)
    {
        if (spec.StarSystemCoord != ActiveStarSystemCoord)
        {
            return false;
        }

        if (TryActivateHomeEarth(spec.PlanetCoord))
        {
            return true;
        }

        ColonizedBody? surface;
        bool ok = prebuiltMap is not null
            ? ActiveStarSystemSession.TryAttachPrebuiltPlanetSurface(spec.PlanetCoord, prebuiltMap, allowUnexplored, out surface)
            : ActiveStarSystemSession.TryGetOrCreatePlanetSurface(spec.PlanetCoord, out surface, allowUnexplored);

        if (!ok || surface is null)
        {
            return false;
        }

        surface.Session.AttachEventCollector(Events, surface.Descriptor.Name);
        surface.Session.SyncTurnNumber(TurnNumber);
        Universe.FindStarSystem(ActiveStarSystemCoord)
            ?.FindPlanetAt(surface.Descriptor.SystemCoord)
            ?.AttachMaterializedMap(surface.Map);

        ActivatePlanet(surface);
        return true;
    }

    /// <summary>
    /// Returns up to <paramref name="maxCount"/> neighboring planet/moon coordinates in
    /// <see cref="ActiveStarSystemSession"/> sorted by orbital hex distance for bounded background pre-warming.
    /// </summary>
    public IReadOnlyList<HexCoord> GetNeighboringPlanetCoords(
        HexCoord centerPlanetCoord,
        int maxCount = 3,
        bool allowUnexplored = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(maxCount);
        if (maxCount == 0)
        {
            return [];
        }

        StarSystemMap sysMap = ActiveStarSystemSession.Map;
        var candidates = new List<(HexCoord Coord, int Dist, int Priority)>();
        var seenCoords = new HashSet<HexCoord>();

        void Consider(HexCoord coord, int priority)
        {
            if (coord == centerPlanetCoord || !seenCoords.Add(coord))
            {
                return;
            }

            if (!allowUnexplored && sysMap.Fog.GetVisibility(coord) == VisibilityState.Unexplored)
            {
                return;
            }

            candidates.Add((coord, centerPlanetCoord.DistanceTo(coord), priority));
        }

        foreach (PlanetDescriptor planet in sysMap.Planets)
        {
            Consider(planet.SystemCoord, planet.Id);
        }

        foreach (PlanetDescriptor moon in sysMap.Moons)
        {
            Consider(moon.SystemCoord, moon.Id);
        }

        Consider(sysMap.MoonCoord, sysMap.Planets.Count + sysMap.Moons.Count);

        candidates.Sort(static (a, b) =>
        {
            int cmp = a.Dist.CompareTo(b.Dist);
            return cmp != 0 ? cmp : a.Priority.CompareTo(b.Priority);
        });

        int take = Math.Min(maxCount, candidates.Count);
        var result = new HexCoord[take];
        for (int i = 0; i < take; i++)
        {
            result[i] = candidates[i].Coord;
        }

        return result;
    }

    /// <summary>
    /// Reveals all star systems across the galaxy and all celestial bodies in every visited system
    /// for galaxy-wide demo traversal.
    /// </summary>
    public void RevealAllSystemsAndBodiesForDemo()
    {
        IsDemoGalaxyRevealed = true;
        GalaxyMap galMap = GalaxySession.Map;
        for (int row = 0; row < galMap.Dimensions.Height; row++)
        {
            for (int col = 0; col < galMap.Dimensions.Width; col++)
            {
                if (galMap.GetObject(col, row) == SpaceObjectKind.StarSystem)
                {
                    galMap.Fog.RevealRadius(HexCoord.FromOffset(col, row), 0);
                }
            }
        }

        foreach (StarSystemTurnSession sysSession in GalaxySession.VisitedStarSystems.Values)
        {
            RevealAllBodiesInSystem(sysSession);
        }
    }

    /// <summary>
    /// Reveals all celestial bodies inside <paramref name="sysSession"/> for galaxy-wide demo exploration.
    /// </summary>
    public static void RevealAllBodiesInSystem(StarSystemTurnSession sysSession)
    {
        ArgumentNullException.ThrowIfNull(sysSession);
        StarSystemMap sysMap = sysSession.Map;
        foreach (PlanetDescriptor planet in sysMap.Planets)
        {
            sysSession.Fog.RevealRadius(planet.SystemCoord, 0);
        }

        foreach (PlanetDescriptor moon in sysMap.Moons)
        {
            sysSession.Fog.RevealRadius(moon.SystemCoord, 0);
        }

        sysSession.Fog.RevealRadius(sysMap.MoonCoord, 0);
    }

    private bool TryIsHomeEarthCoord(HexCoord coord) =>
        ActiveStarSystemCoord == GalaxySession.Map.HomeSystemCoord &&
        ActiveStarSystemSession.Map.Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical) &&
        canonical == HomeStarSystemSession.Map.EarthCoord;
}
