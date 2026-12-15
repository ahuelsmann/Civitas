using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;

namespace Civitas.Application.Audio;

/// <summary>
/// Pure deterministic resolver mapping active spatial scale, focused terrain biome,
/// planetary archetype, and normalized within-scale zoom to a blended <see cref="AmbienceProfile"/>.
/// </summary>
public static class ScaleBiomeAmbienceResolver
{
    private const float PlanetOrbitBlendThreshold = 0.65f;
    private const float StarSystemGalaxyBlendThreshold = 0.65f;
    private const float StarSystemPlanetHintThreshold = 0.30f;
    private const float GalaxySystemHintThreshold = 0.35f;
    private const float CityOutsideBlendThreshold = 0.65f;

    /// <summary>
    /// Resolves the target <see cref="AmbienceProfile"/> for the given scale, terrain, world archetype, and zoom factor.
    /// </summary>
    public static AmbienceProfile Resolve(
        MapScale scale,
        TerrainKind? focusedTerrain = null,
        string? planetArchetypeId = null,
        PlanetKind? planetKind = null,
        PlanetBodyKind? bodyKind = null,
        float zoomNormalized = 0.5f)
    {
        AmbienceProfileState state = ResolveState(
            scale,
            focusedTerrain,
            planetArchetypeId,
            planetKind,
            bodyKind,
            zoomNormalized);
        return AmbienceProfile.Create(
            state.Primary,
            state.PrimaryWeight,
            state.Secondary,
            state.SecondaryWeight,
            state.TargetGain,
            state.CrossfadeSeconds);
    }

    /// <summary>
    /// Allocation-free variant of <see cref="Resolve"/> returning a value-type <see cref="AmbienceProfileState"/>.
    /// </summary>
    public static AmbienceProfileState ResolveState(
        MapScale scale,
        TerrainKind? focusedTerrain = null,
        string? planetArchetypeId = null,
        PlanetKind? planetKind = null,
        PlanetBodyKind? bodyKind = null,
        float zoomNormalized = 0.5f)
    {
        float zoom = SanitizeZoom(zoomNormalized);

        return scale switch
        {
            MapScale.Galaxy => ResolveGalaxy(zoom),
            MapScale.StarSystem => ResolveStarSystem(focusedTerrain, planetArchetypeId, planetKind, bodyKind, zoom),
            MapScale.City => ResolveCity(focusedTerrain, planetArchetypeId, planetKind, bodyKind, zoom),
            _ => ResolvePlanet(focusedTerrain, planetArchetypeId, planetKind, bodyKind, zoom),
        };
    }

    private static AmbienceProfileState ResolveGalaxy(float zoom)
    {
        if (zoom < GalaxySystemHintThreshold)
        {
            float t = 1.0f - (zoom / GalaxySystemHintThreshold);
            float secondaryWeight = 0.32f * t;
            return AmbienceProfile.CreateState(
                AmbienceKind.GalaxySpace,
                1.0f - secondaryWeight,
                AmbienceKind.StarSystemDrone,
                secondaryWeight,
                targetGain: 0.94f + (0.06f * (1.0f - zoom)),
                crossfadeSeconds: 1.25f);
        }

        return AmbienceProfile.CreateState(
            AmbienceKind.GalaxySpace,
            1.0f,
            targetGain: 0.92f + (0.08f * (1.0f - zoom)),
            crossfadeSeconds: 1.25f);
    }

    private static AmbienceProfileState ResolveStarSystem(
        TerrainKind? focusedTerrain,
        string? planetArchetypeId,
        PlanetKind? planetKind,
        PlanetBodyKind? bodyKind,
        float zoom)
    {
        if (zoom > StarSystemGalaxyBlendThreshold)
        {
            float t = (zoom - StarSystemGalaxyBlendThreshold) / (1.0f - StarSystemGalaxyBlendThreshold);
            float galaxyWeight = 0.45f * t;
            return AmbienceProfile.CreateState(
                AmbienceKind.StarSystemDrone,
                1.0f - galaxyWeight,
                AmbienceKind.GalaxySpace,
                galaxyWeight,
                targetGain: 0.94f,
                crossfadeSeconds: 1.15f);
        }

        if (zoom < StarSystemPlanetHintThreshold &&
            (!string.IsNullOrWhiteSpace(planetArchetypeId) || planetKind.HasValue || bodyKind.HasValue))
        {
            (AmbienceKind planetBase, _, _) = ResolvePlanetBiomePair(focusedTerrain, planetArchetypeId, planetKind, bodyKind);
            if (planetBase != AmbienceKind.None && planetBase != AmbienceKind.StarSystemDrone)
            {
                float t = 1.0f - (zoom / StarSystemPlanetHintThreshold);
                float hintWeight = 0.25f * t;
                return AmbienceProfile.CreateState(
                    AmbienceKind.StarSystemDrone,
                    1.0f - hintWeight,
                    planetBase,
                    hintWeight,
                    targetGain: 0.96f,
                    crossfadeSeconds: 1.10f);
            }
        }

        return AmbienceProfile.CreateState(
            AmbienceKind.StarSystemDrone,
            1.0f,
            targetGain: 0.94f,
            crossfadeSeconds: 1.15f);
    }

    private static AmbienceProfileState ResolveCity(
        TerrainKind? focusedTerrain,
        string? planetArchetypeId,
        PlanetKind? planetKind,
        PlanetBodyKind? bodyKind,
        float zoom)
    {
        if (zoom > CityOutsideBlendThreshold)
        {
            (AmbienceKind outsideBiome, _, _) = ResolvePlanetBiomePair(focusedTerrain, planetArchetypeId, planetKind, bodyKind);
            if (outsideBiome != AmbienceKind.None && outsideBiome != AmbienceKind.CitySettlement)
            {
                float t = (zoom - CityOutsideBlendThreshold) / (1.0f - CityOutsideBlendThreshold);
                float outsideWeight = 0.35f * t;
                return AmbienceProfile.CreateState(
                    AmbienceKind.CitySettlement,
                    1.0f - outsideWeight,
                    outsideBiome,
                    outsideWeight,
                    targetGain: 0.96f,
                    crossfadeSeconds: 0.90f);
            }
        }

        return AmbienceProfile.CreateState(
            AmbienceKind.CitySettlement,
            1.0f,
            targetGain: 0.96f,
            crossfadeSeconds: 0.90f);
    }

    private static AmbienceProfileState ResolvePlanet(
        TerrainKind? focusedTerrain,
        string? planetArchetypeId,
        PlanetKind? planetKind,
        PlanetBodyKind? bodyKind,
        float zoom)
    {
        (AmbienceKind primary, AmbienceKind? secondary, float secondaryWeight) =
            ResolvePlanetBiomePair(focusedTerrain, planetArchetypeId, planetKind, bodyKind);

        if (zoom > PlanetOrbitBlendThreshold)
        {
            float t = (zoom - PlanetOrbitBlendThreshold) / (1.0f - PlanetOrbitBlendThreshold);
            float orbitWeight = 0.45f * t;
            float targetGain = Lerp(0.90f, 0.78f, t);
            return AmbienceProfile.CreateState(
                primary,
                1.0f - orbitWeight,
                AmbienceKind.StarSystemDrone,
                orbitWeight,
                targetGain: targetGain,
                crossfadeSeconds: 0.80f);
        }

        const float biomeFadeStart = 0.45f;
        float effectiveSecondaryWeight = secondaryWeight;
        if (zoom > biomeFadeStart && secondary is not null && secondaryWeight > 0.0f)
        {
            float fadeT = (zoom - biomeFadeStart) / (PlanetOrbitBlendThreshold - biomeFadeStart);
            effectiveSecondaryWeight = Lerp(secondaryWeight, 0.0f, fadeT);
        }

        float closeGain = Lerp(1.0f, 0.90f, zoom / PlanetOrbitBlendThreshold);
        return AmbienceProfile.CreateState(
            primary,
            1.0f - effectiveSecondaryWeight,
            effectiveSecondaryWeight > 0.0001f ? secondary : null,
            effectiveSecondaryWeight,
            targetGain: closeGain,
            crossfadeSeconds: 0.75f);
    }

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolvePlanetBiomePair(
        TerrainKind? focusedTerrain,
        string? planetArchetypeId,
        PlanetKind? planetKind,
        PlanetBodyKind? bodyKind)
    {
        ReadOnlySpan<char> archetype = planetArchetypeId.AsSpan().Trim();
        if (!archetype.IsEmpty)
        {
            if (EqualsOrdinalIgnoreCase(archetype, "planet.lava_world") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.volcanic_moon") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.volcanic_toxic"))
            {
                return ResolveVolcanicWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.crystal_world"))
            {
                return ResolveCrystalWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.bio_alien_world"))
            {
                return ResolveBioAlienWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.cryo_world") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.ice_world") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.ice_moon") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.ringed_ice_giant"))
            {
                return ResolveCryoWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.lunar_moon") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.barren_rock") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.basalt_moon") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.desert_moon"))
            {
                return ResolveAirlessWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.gas_giant"))
            {
                return (AmbienceKind.PlanetDesert, AmbienceKind.PlanetArctic, 0.40f);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.ocean_world"))
            {
                return ResolveOceanWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.mars") ||
                EqualsOrdinalIgnoreCase(archetype, "planet.arid_mars"))
            {
                return ResolveAridMarsWorld(focusedTerrain);
            }

            if (EqualsOrdinalIgnoreCase(archetype, "planet.earth_like"))
            {
                return ResolveEarthLikeTerrain(focusedTerrain);
            }
        }

        if (bodyKind == PlanetBodyKind.Moon)
        {
            return planetKind switch
            {
                PlanetKind.IceWorld => ResolveCryoWorld(focusedTerrain),
                PlanetKind.VolcanicToxic => ResolveVolcanicWorld(focusedTerrain),
                _ => ResolveAirlessWorld(focusedTerrain),
            };
        }

        if (bodyKind == PlanetBodyKind.Barren)
        {
            return ResolveAirlessWorld(focusedTerrain);
        }

        if (bodyKind == PlanetBodyKind.GasGiant)
        {
            return planetKind == PlanetKind.IceWorld
                ? ResolveCryoWorld(focusedTerrain)
                : (AmbienceKind.PlanetDesert, AmbienceKind.PlanetArctic, 0.40f);
        }

        if (bodyKind == PlanetBodyKind.Volcanic || planetKind == PlanetKind.VolcanicToxic)
        {
            return ResolveVolcanicWorld(focusedTerrain);
        }

        if (bodyKind == PlanetBodyKind.IceWorld || planetKind == PlanetKind.IceWorld)
        {
            return ResolveCryoWorld(focusedTerrain);
        }

        if (bodyKind == PlanetBodyKind.DesertWorld || planetKind is PlanetKind.Mars or PlanetKind.AridMars)
        {
            return ResolveAridMarsWorld(focusedTerrain);
        }

        return ResolveEarthLikeTerrain(focusedTerrain);
    }

    private static bool EqualsOrdinalIgnoreCase(ReadOnlySpan<char> left, string right) =>
        MemoryExtensions.Equals(left, right.AsSpan(), StringComparison.OrdinalIgnoreCase);

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveVolcanicWorld(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Mountain or TerrainKind.Hills => (AmbienceKind.PlanetLava, AmbienceKind.PlanetDesert, 0.20f),
            _ => (AmbienceKind.PlanetLava, null, 0.0f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveCrystalWorld(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Desert or TerrainKind.DesertDunes => (AmbienceKind.PlanetCrystal, AmbienceKind.PlanetDesert, 0.25f),
            TerrainKind.Tundra => (AmbienceKind.PlanetCrystal, AmbienceKind.PlanetArctic, 0.22f),
            TerrainKind.Volcano => (AmbienceKind.PlanetCrystal, AmbienceKind.PlanetLava, 0.25f),
            _ => (AmbienceKind.PlanetCrystal, null, 0.0f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveBioAlienWorld(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.CoralReef => (AmbienceKind.PlanetBioAlien, AmbienceKind.PlanetOcean, 0.32f),
            TerrainKind.Forest or TerrainKind.Jungle => (AmbienceKind.PlanetBioAlien, AmbienceKind.PlanetForest, 0.18f),
            _ => (AmbienceKind.PlanetBioAlien, null, 0.0f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveCryoWorld(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Ocean or TerrainKind.Coast => (AmbienceKind.PlanetArctic, AmbienceKind.PlanetOcean, 0.25f),
            _ => (AmbienceKind.PlanetArctic, null, 0.0f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveAirlessWorld(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Volcano => (AmbienceKind.PlanetLava, AmbienceKind.PlanetMoonSilence, 0.30f),
            _ => (AmbienceKind.PlanetMoonSilence, null, 0.0f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveOceanWorld(TerrainKind? terrain) =>
        terrain switch
        {
            null or TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.CoralReef => (AmbienceKind.PlanetOcean, null, 0.0f),
            TerrainKind.Volcano => (AmbienceKind.PlanetLava, AmbienceKind.PlanetOcean, 0.25f),
            _ => (ResolveEarthLikeTerrain(terrain).Primary, AmbienceKind.PlanetOcean, 0.30f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveAridMarsWorld(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Snow or TerrainKind.Glacier or TerrainKind.Tundra => (AmbienceKind.PlanetArctic, AmbienceKind.PlanetDesert, 0.25f),
            TerrainKind.Volcano => (AmbienceKind.PlanetLava, AmbienceKind.PlanetDesert, 0.20f),
            TerrainKind.Ocean or TerrainKind.Coast => (AmbienceKind.PlanetOcean, AmbienceKind.PlanetDesert, 0.30f),
            _ => (AmbienceKind.PlanetDesert, null, 0.0f),
        };

    private static (AmbienceKind Primary, AmbienceKind? Secondary, float SecondaryWeight) ResolveEarthLikeTerrain(TerrainKind? terrain) =>
        terrain switch
        {
            TerrainKind.Ocean or TerrainKind.Coast or TerrainKind.CoralReef => (AmbienceKind.PlanetOcean, null, 0.0f),
            TerrainKind.Forest or TerrainKind.Jungle or TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Marsh or TerrainKind.Oasis => (AmbienceKind.PlanetForest, null, 0.0f),
            TerrainKind.Desert or TerrainKind.DesertDunes => (AmbienceKind.PlanetDesert, null, 0.0f),
            TerrainKind.Mountain or TerrainKind.Tundra or TerrainKind.Snow or TerrainKind.Glacier => (AmbienceKind.PlanetArctic, null, 0.0f),
            TerrainKind.Hills => (AmbienceKind.PlanetForest, AmbienceKind.PlanetArctic, 0.32f),
            TerrainKind.Volcano => (AmbienceKind.PlanetLava, AmbienceKind.PlanetArctic, 0.15f),
            null => (AmbienceKind.PlanetForest, AmbienceKind.PlanetOcean, 0.30f),
            _ => (AmbienceKind.PlanetForest, null, 0.0f),
        };

    private static float SanitizeZoom(float zoomNormalized) =>
        float.IsFinite(zoomNormalized) ? Math.Clamp(zoomNormalized, 0.0f, 1.0f) : 0.5f;

    private static float Lerp(float a, float b, float t) =>
        a + ((b - a) * Math.Clamp(t, 0.0f, 1.0f));
}
