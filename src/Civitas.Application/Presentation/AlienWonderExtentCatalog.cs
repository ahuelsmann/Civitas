namespace Civitas.Application.Presentation;

/// <summary>
/// Authoritative world- and local-space extent metadata for a single <see cref="AlienWonderKind"/>.
/// </summary>
public readonly record struct AlienWonderExtentSpec(
    AlienWonderKind Kind,
    bool IsSkyBorne,
    bool IsWaterBorne,
    float LocalHorizontalRadius,
    float LocalSolidDepth,
    float LocalTotalDepth,
    float LocalMaxHeight,
    float VerticalBobAmplitude,
    float VerticalStretchMax,
    float HorizontalDriftRadius);

/// <summary>
/// Pure, engine-free geometry and clearance catalog shared by <see cref="AlienWonderPlacementPlanner"/>,
/// <see cref="AlienWonderOccupancyPolicy"/>, and the Godot client wonder builder/animator.
/// </summary>
public static class AlienWonderExtentCatalog
{
    /// <summary>Default planet hex circumradius in world units (<c>WorldMapSceneBuilder.PlanetHexRadius</c>).</summary>
    public const float DefaultPlanetHexRadius = 1.0f;

    /// <summary>Maximum allowed world-space horizontal radius for ground and water wonders so they stay inside their own hex.</summary>
    public const float MaxGroundWorldHorizontalRadius = 0.82f;

    /// <summary>Reference height of a standard planet city mesh (keep + roof) in world units.</summary>
    public const float CityReferenceHeight = 0.77f;

    /// <summary>Reference height of a large city spire in world units.</summary>
    public const float LargeCityReferenceHeight = 1.15f;

    /// <summary>Minimum vertical air gap above ground maintained even at the lowest sky-wonder animation phase.</summary>
    public const float SkySafetyClearance = 1.70f;

    /// <summary>Minimum placement scale for ground and water wonders.</summary>
    public const float GroundMinScale = 1.05f;

    /// <summary>Deterministic scale span for ground and water wonders (max 1.25).</summary>
    public const float GroundScaleSpan = 0.20f;

    /// <summary>Minimum placement scale for sky-borne wonders.</summary>
    public const float SkyMinScale = 1.15f;

    /// <summary>Deterministic scale span for sky-borne wonders (max 1.60).</summary>
    public const float SkyScaleSpan = 0.45f;

    /// <summary>Vertical bobbing amplitude in world units for sky-drifting spore jellyfish.</summary>
    public const float JellyfishVerticalBobAmplitude = 0.28f;

    /// <summary>Maximum vertical pulse scale factor for sky-drifting spore jellyfish.</summary>
    public const float JellyfishVerticalStretchMax = 1.05f;

    /// <summary>Horizontal drift radius in world units for sky-drifting spore jellyfish.</summary>
    public const float JellyfishDriftRadius = 1.55f;

    /// <summary>Vertical bobbing amplitude in world units for floating islands and ember monoliths.</summary>
    public const float FloatingIslandVerticalBobAmplitude = 0.18f;

    /// <summary>Horizontal drift parameter passed to the animator for floating islands.</summary>
    public const float FloatingIslandDriftRadius = 0.35f;

    private static readonly IReadOnlyList<AlienWonderKind> AllKindsList =
    [
        AlienWonderKind.BioMegaMushroomSanctuary,
        AlienWonderKind.BioSkySporeJellyfish,
        AlienWonderKind.BioSunkenAlienRing,
        AlienWonderKind.CrystalRainbowGrove,
        AlienWonderKind.CrystalFloatingIsland,
        AlienWonderKind.CrystalPrismSpire,
        AlienWonderKind.LavaObsidianCalderaArch,
        AlienWonderKind.LavaFloatingEmberMonolith,
        AlienWonderKind.CryoAuroraIceArch,
        AlienWonderKind.CryoAuroraObelisk,
        AlienWonderKind.OceanCoralTitanArch,
        AlienWonderKind.OceanSunkenMegastructure,
        AlienWonderKind.DesertSandstoneArch,
        AlienWonderKind.DesertWhisperingMonolith,
        AlienWonderKind.GasStormCitadelIsland,
    ];

    /// <summary>Gets all concrete <see cref="AlienWonderKind"/> values excluding <see cref="AlienWonderKind.None"/>.</summary>
    public static IReadOnlyList<AlienWonderKind> AllKinds => AllKindsList;

    /// <summary>Returns whether <paramref name="kind"/> hovers high in the sky.</summary>
    public static bool IsSkyBorne(AlienWonderKind kind) =>
        kind is AlienWonderKind.BioSkySporeJellyfish
            or AlienWonderKind.CrystalFloatingIsland
            or AlienWonderKind.LavaFloatingEmberMonolith
            or AlienWonderKind.GasStormCitadelIsland;

    /// <summary>Returns whether <paramref name="kind"/> is partially submerged in coastal/shallow water.</summary>
    public static bool IsWaterBorne(AlienWonderKind kind) =>
        kind is AlienWonderKind.BioSunkenAlienRing
            or AlienWonderKind.OceanSunkenMegastructure;

    /// <summary>Returns the authoritative extent specification for <paramref name="kind"/>.</summary>
    public static AlienWonderExtentSpec GetSpec(AlienWonderKind kind) =>
        kind switch
        {
            AlienWonderKind.None => new(
                AlienWonderKind.None, false, false, 0.0f, 0.0f, 0.0f, 0.0f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.BioMegaMushroomSanctuary => new(
                kind, false, false, 0.63f, 0.04f, 0.04f, 2.30f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.BioSkySporeJellyfish => new(
                kind, true, false, 0.78f, 1.86f, 1.86f, 0.70f,
                JellyfishVerticalBobAmplitude, JellyfishVerticalStretchMax, JellyfishDriftRadius),
            AlienWonderKind.BioSunkenAlienRing => new(
                kind, false, true, 0.63f, 0.24f, 0.24f, 0.90f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.CrystalRainbowGrove => new(
                kind, false, false, 0.60f, 0.04f, 0.04f, 1.92f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.CrystalFloatingIsland => new(
                kind, true, false, 0.88f, 1.21f, 2.10f, 1.41f,
                FloatingIslandVerticalBobAmplitude, 1.0f, FloatingIslandDriftRadius),
            AlienWonderKind.CrystalPrismSpire => new(
                kind, false, false, 0.58f, 0.04f, 0.04f, 2.05f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.LavaObsidianCalderaArch => new(
                kind, false, false, 0.63f, 0.04f, 0.04f, 1.50f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.LavaFloatingEmberMonolith => new(
                kind, true, false, 0.52f, 0.80f, 0.80f, 1.88f,
                FloatingIslandVerticalBobAmplitude, 1.0f, FloatingIslandDriftRadius),
            AlienWonderKind.CryoAuroraIceArch => new(
                kind, false, false, 0.64f, 0.04f, 0.04f, 1.60f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.CryoAuroraObelisk => new(
                kind, false, false, 0.54f, 0.04f, 0.04f, 2.36f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.OceanCoralTitanArch => new(
                kind, false, false, 0.62f, 0.02f, 0.02f, 1.42f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.OceanSunkenMegastructure => new(
                kind, false, true, 0.63f, 0.24f, 0.24f, 0.90f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.DesertSandstoneArch => new(
                kind, false, false, 0.64f, 0.04f, 0.04f, 1.48f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.DesertWhisperingMonolith => new(
                kind, false, false, 0.58f, 0.04f, 0.04f, 2.26f, 0.0f, 1.0f, 0.0f),
            AlienWonderKind.GasStormCitadelIsland => new(
                kind, true, false, 0.88f, 1.21f, 2.10f, 1.41f,
                FloatingIslandVerticalBobAmplitude, 1.0f, FloatingIslandDriftRadius),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown alien wonder kind."),
        };

    /// <summary>Computes the scaled world-space horizontal radius of <paramref name="kind"/> at <paramref name="scale"/>.</summary>
    public static float ComputeWorldHorizontalRadius(AlienWonderKind kind, float scale)
    {
        if (!float.IsFinite(scale) || scale <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "Wonder scale must be finite and positive.");
        }

        return GetSpec(kind).LocalHorizontalRadius * scale;
    }

    /// <summary>
    /// Computes the deterministic minimum base altitude above local ground for sky-borne wonders so that
    /// even at the lowest bobbing and stretch phase, the lowest solid body or tentacle clears
    /// <see cref="SkySafetyClearance"/> (well above <see cref="CityReferenceHeight"/>).
    /// </summary>
    public static float ComputeMinimumSkyBaseAltitude(AlienWonderKind kind, float scale)
    {
        if (!float.IsFinite(scale) || scale <= 0.0f)
        {
            throw new ArgumentOutOfRangeException(nameof(scale), scale, "Wonder scale must be finite and positive.");
        }

        AlienWonderExtentSpec spec = GetSpec(kind);
        if (!spec.IsSkyBorne)
        {
            return spec.IsWaterBorne ? -0.04f : 0.0f;
        }

        return (spec.LocalSolidDepth * scale * spec.VerticalStretchMax)
            + spec.VerticalBobAmplitude
            + SkySafetyClearance;
    }

    /// <summary>
    /// Computes the worst-case lowest world-space Y above local ground reached by the solid body
    /// or tentacles of <paramref name="kind"/> across all animation bobbing and pulse phases.
    /// </summary>
    public static float ComputeLowestSolidAltitudeAboveGround(
        AlienWonderKind kind,
        float baseAltitudeOffset,
        float scale)
    {
        AlienWonderExtentSpec spec = GetSpec(kind);
        return baseAltitudeOffset
            - (spec.LocalSolidDepth * scale * spec.VerticalStretchMax)
            - spec.VerticalBobAmplitude;
    }
}
