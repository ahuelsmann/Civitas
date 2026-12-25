using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Core.Space;

public sealed partial class StarSystemTurnSession
{
    /// <summary>
    /// Retrieves or lazily materializes the playable <see cref="ColonizedBody"/> surface theater
    /// (including <see cref="PlanetMap"/> and <see cref="PlanetTurnSession"/> with a starting Settler
    /// on terrestrial bodies) for any revealed planet or moon at <paramref name="coord"/>.
    /// </summary>
    public bool TryGetOrCreatePlanetSurface(HexCoord coord, out ColonizedBody? surface) =>
        TryGetOrCreatePlanetSurface(coord, out surface, allowUnexplored: false);

    /// <summary>
    /// Retrieves or lazily materializes the playable <see cref="ColonizedBody"/> surface theater
    /// for a planet or moon at <paramref name="coord"/>, optionally bypassing Fog-of-War exploration checks
    /// when <paramref name="allowUnexplored"/> is <see langword="true"/>.
    /// </summary>
    public bool TryGetOrCreatePlanetSurface(HexCoord coord, out ColonizedBody? surface, bool allowUnexplored)
    {
        if (!TryResolvePlanetSurfaceTarget(coord, allowUnexplored, out HexCoord canonical, out surface, out PlanetDescriptor? descriptor, out _))
        {
            return false;
        }

        if (surface is not null)
        {
            return true;
        }

        surface = CreatePlanetSurface(descriptor!);
        _planetSurfaces[canonical] = surface;
        return true;
    }

    internal bool TryCreateUncommittedPlanetSurface(
        HexCoord coord,
        bool allowUnexplored,
        out ColonizedBody? surface,
        out bool alreadyMaterialized)
    {
        if (!TryResolvePlanetSurfaceTarget(coord, allowUnexplored, out _, out surface, out PlanetDescriptor? descriptor, out _))
        {
            alreadyMaterialized = false;
            return false;
        }

        if (surface is not null)
        {
            alreadyMaterialized = true;
            return true;
        }

        alreadyMaterialized = false;
        surface = CreatePlanetSurface(descriptor!);
        return true;
    }

    internal void CommitPreparedPlanetSurface(HexCoord coord, ColonizedBody surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        if (Map.Dimensions.TryResolveAxialIndex(coord, out _, out HexCoord canonical))
        {
            _planetSurfaces.TryAdd(canonical, surface);
        }
    }

    internal bool CanMarkPlanetColonized(HexCoord coord, bool allowUnexplored = false) =>
        TryResolvePlanetGenerationSpec(coord, allowUnexplored, out _, out PlanetBodyKind bodyKind, out _, out _, out _, out _) &&
        bodyKind.SupportsTerrestrialSettler();

    /// <summary>Marks the planet or moon at <paramref name="coord"/> as colonized, materializing its surface if needed.</summary>
    public bool TryMarkPlanetColonized(HexCoord coord)
    {
        if (!CanMarkPlanetColonized(coord) ||
            !TryGetOrCreatePlanetSurface(coord, out ColonizedBody? surface) ||
            surface is null)
        {
            return false;
        }

        _colonizedPlanets[surface.Descriptor.SystemCoord] = surface;
        RefreshActiveVision();
        return true;
    }

    internal void MarkPreparedPlanetColonized(ColonizedBody surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        _planetSurfaces.TryAdd(surface.Descriptor.SystemCoord, surface);
        _colonizedPlanets[surface.Descriptor.SystemCoord] = surface;
        RefreshActiveVision();
    }

    internal bool TryResolvePlanetGenerationSpec(
        HexCoord coord,
        bool allowUnexplored,
        out PlanetDescriptor? descriptor,
        out PlanetBodyKind bodyKind,
        out HexMapDimensions surfaceDimensions,
        out string? planetArchetypeId,
        out bool preserveLegacyKindWhenImplicit,
        out bool alreadyMaterialized)
    {
        if (!TryResolvePlanetSurfaceTarget(coord, allowUnexplored, out _, out ColonizedBody? existing, out descriptor, out bodyKind))
        {
            surfaceDimensions = PlanetDimensions;
            planetArchetypeId = null;
            preserveLegacyKindWhenImplicit = false;
            alreadyMaterialized = false;
            return false;
        }

        ResolveCatalogSurfaceMetadata(
            descriptor!,
            out bodyKind,
            out planetArchetypeId,
            out surfaceDimensions,
            out preserveLegacyKindWhenImplicit);
        alreadyMaterialized = existing is not null;
        return true;
    }

    internal bool TryAttachPrebuiltPlanetSurface(
        HexCoord coord,
        PlanetMap prebuiltMap,
        bool allowUnexplored,
        out ColonizedBody? surface)
    {
        ArgumentNullException.ThrowIfNull(prebuiltMap);
        if (!TryResolvePlanetSurfaceTarget(coord, allowUnexplored, out HexCoord canonical, out surface, out PlanetDescriptor? descriptor, out _))
        {
            return false;
        }

        if (surface is not null)
        {
            return true;
        }

        ResolveCatalogSurfaceMetadata(
            descriptor!,
            out PlanetBodyKind resolvedBodyKind,
            out string? resolvedArchetypeId,
            out HexMapDimensions surfaceDimensions,
            out bool preserveLegacyKindWhenImplicit);
        PlanetMap? validatedMap = Equals(prebuiltMap.Dimensions, surfaceDimensions) ? prebuiltMap : null;
        surface = CreatePlanetSurface(
            descriptor!,
            resolvedBodyKind,
            resolvedArchetypeId,
            surfaceDimensions,
            preserveLegacyKindWhenImplicit,
            validatedMap);
        _planetSurfaces[canonical] = surface;
        return true;
    }

    private bool TryResolvePlanetSurfaceTarget(
        HexCoord coord,
        bool allowUnexplored,
        out HexCoord canonical,
        out ColonizedBody? existingSurface,
        out PlanetDescriptor? descriptor,
        out PlanetBodyKind bodyKind)
    {
        if (!Map.Dimensions.TryResolveAxialIndex(coord, out _, out canonical))
        {
            existingSurface = null;
            descriptor = null;
            bodyKind = default;
            return false;
        }

        if (_colonizedPlanets.TryGetValue(canonical, out existingSurface) ||
            _planetSurfaces.TryGetValue(canonical, out existingSurface))
        {
            descriptor = existingSurface.Descriptor;
            bodyKind = existingSurface.Session.BodyKind;
            return true;
        }

        if ((!allowUnexplored && Fog.GetVisibility(canonical) == VisibilityState.Unexplored) ||
            (Map.MarsCoord.HasValue && Map.GetObject(canonical) == SpaceObjectKind.Earth))
        {
            existingSurface = null;
            descriptor = null;
            bodyKind = default;
            return false;
        }

        if (!TryResolveBodyDescriptor(canonical, out descriptor) || descriptor is null)
        {
            existingSurface = null;
            bodyKind = default;
            return false;
        }

        bodyKind = Map.GetObject(descriptor.SystemCoord) == SpaceObjectKind.Moon
            ? PlanetBodyKind.Moon
            : UniverseBuilder.MapBodyKind(descriptor, isHomeworld: false);
        existingSurface = null;
        return true;
    }
}
