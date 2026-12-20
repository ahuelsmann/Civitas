using System.Collections.ObjectModel;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure linear/sRGB RGB triplet in [0, 1] without any engine-specific dependency.
/// </summary>
public readonly record struct RgbColor(float R, float G, float B)
{
    /// <summary>
    /// Creates an <see cref="RgbColor"/> from a 6-digit HTML hex literal such as <c>#2DD4BF</c>.
    /// </summary>
    public static RgbColor FromHex(string hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hex);
        ReadOnlySpan<char> span = hex.AsSpan().Trim();
        if (span.StartsWith("#", StringComparison.Ordinal))
        {
            span = span[1..];
        }

        if (span.Length != 6)
        {
            throw new FormatException($"Expected 6-digit RGB hex color, got '{hex}'.");
        }

        byte r = byte.Parse(span[..2], System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        byte g = byte.Parse(span.Slice(2, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        byte b = byte.Parse(span.Slice(4, 2), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture);
        return new RgbColor(r / 255.0f, g / 255.0f, b / 255.0f);
    }

    /// <summary>
    /// Linearly interpolates between this color and <paramref name="target"/>.
    /// </summary>
    public RgbColor Lerp(RgbColor target, float t)
    {
        float clamped = Math.Clamp(t, 0.0f, 1.0f);
        return new RgbColor(
            R + ((target.R - R) * clamped),
            G + ((target.G - G) * clamped),
            B + ((target.B - B) * clamped));
    }
}

/// <summary>
/// Ambient atmospheric particle system preset for planetary 3D scenes.
/// </summary>
public enum AlienParticleKind
{
    None = 0,
    BioluminescentSpores = 1,
    CrystalPrismMotes = 2,
    VolcanicAshAndEmbers = 3,
    AuroraFrostSnow = 4,
    DesertDustHaze = 5,
    OceanSeaMist = 6,
    GasStormSparks = 7,
}

/// <summary>
/// Surreal high-fantasy or macro-monumental 3D planetary wonder kind.
/// </summary>
public enum AlienWonderKind
{
    None = 0,
    BioMegaMushroomSanctuary = 1,
    BioSkySporeJellyfish = 2,
    BioSunkenAlienRing = 3,
    CrystalRainbowGrove = 4,
    CrystalFloatingIsland = 5,
    CrystalPrismSpire = 6,
    LavaObsidianCalderaArch = 7,
    LavaFloatingEmberMonolith = 8,
    CryoAuroraIceArch = 9,
    CryoAuroraObelisk = 10,
    OceanCoralTitanArch = 11,
    OceanSunkenMegastructure = 12,
    DesertSandstoneArch = 13,
    DesertWhisperingMonolith = 14,
    GasStormCitadelIsland = 15,
}

/// <summary>
/// Deterministic planetary atmosphere, sky, fog, lighting, and shader mood profile.
/// </summary>
public sealed record AlienAtmosphereMoodProfile(
    bool IsExoticAtmosphere,
    RgbColor SkyDayColor,
    RgbColor SkyDuskColor,
    RgbColor SkyNightColor,
    RgbColor SkyDawnColor,
    RgbColor AmbientDayColor,
    RgbColor AmbientDuskColor,
    RgbColor AmbientNightColor,
    RgbColor AmbientDawnColor,
    RgbColor SunDayColor,
    RgbColor SunDuskColor,
    RgbColor SunNightColor,
    RgbColor SunDawnColor,
    float SunDayEnergy,
    float FillDayEnergy,
    RgbColor FillDayColor,
    float DayAmbientEnergy,
    float NightAmbientEnergy,
    bool FogEnabled,
    RgbColor FogLightColor,
    float FogDensity,
    float FogAerialPerspective,
    float FogSkyAffect,
    float GlowIntensityBoost,
    float GlowBloomBoost,
    float GlowHdrThresholdDelta,
    float SaturationBoost,
    float ContrastBoost,
    float DaySunTintBlend,
    float DayAmbientBlend,
    float RiverGlowEnergy,
    bool HasAuroraSkyMood,
    RgbColor AuroraPrimaryColor,
    RgbColor AuroraSecondaryColor);

/// <summary>
/// Deterministic ambient GPU/CPU particle emitter configuration for a planetary archetype.
/// </summary>
public sealed record AlienParticleSystemProfile(
    AlienParticleKind Kind,
    int ParticleCount,
    float EmissionBoxHalfX,
    float EmissionBoxHalfY,
    float EmissionBoxHalfZ,
    RgbColor PrimaryColor,
    RgbColor SecondaryColor,
    float GravityX,
    float GravityY,
    float GravityZ,
    float MinSpeed,
    float MaxSpeed,
    float MinScale,
    float MaxScale,
    float LifetimeSeconds,
    float TurbulenceStrength,
    float EmissionEnergy)
{
    /// <summary>Disabled particle preset used for Earth and airless barren rocks.</summary>
    public static AlienParticleSystemProfile Disabled { get; } = new(
        AlienParticleKind.None,
        0,
        0.0f,
        0.0f,
        0.0f,
        RgbColor.FromHex("#FFFFFF"),
        RgbColor.FromHex("#FFFFFF"),
        0.0f,
        0.0f,
        0.0f,
        0.0f,
        0.0f,
        0.0f,
        0.0f,
        1.0f,
        0.0f,
        0.0f);
}

/// <summary>
/// Deterministic macro-geography rules controlling multi-hex canyons, impact craters,
/// terraced plateaus, and high-contrast surface materials.
/// </summary>
public sealed record AlienMacroTerrainSpec(
    bool EnableCanyons,
    float CanyonDepth,
    float CanyonRimLift,
    float CanyonWidthFactor,
    bool EnableImpactCraters,
    float CraterDepth,
    float CraterRimHeight,
    bool EnableTerracedPlateaus,
    float PlateauLift,
    int PlateauSteps,
    bool EnableHighContrastBasins,
    RgbColor BasinContrastColor,
    RgbColor RidgeContrastColor,
    RgbColor AnomalyAccentColor)
{
    /// <summary>Neutral disabled macro-terrain spec preserving Earth's classic relief.</summary>
    public static AlienMacroTerrainSpec EarthNeutral { get; } = new(
        EnableCanyons: false,
        CanyonDepth: 0.0f,
        CanyonRimLift: 0.0f,
        CanyonWidthFactor: 0.0f,
        EnableImpactCraters: false,
        CraterDepth: 0.0f,
        CraterRimHeight: 0.0f,
        EnableTerracedPlateaus: false,
        PlateauLift: 0.0f,
        PlateauSteps: 1,
        EnableHighContrastBasins: false,
        BasinContrastColor: RgbColor.FromHex("#405040"),
        RidgeContrastColor: RgbColor.FromHex("#7A7269"),
        AnomalyAccentColor: RgbColor.FromHex("#38BDF8"));
}

/// <summary>
/// Immutable visual identity for a planetary archetype combining atmosphere, particles,
/// macro-geography rules, and monumental 3D wonder assignments.
/// </summary>
public sealed class AlienPlanetVisualProfile
{
    public AlienPlanetVisualProfile(
        string archetypeKey,
        AlienAtmosphereMoodProfile atmosphere,
        AlienParticleSystemProfile particles,
        AlienMacroTerrainSpec macroTerrain,
        IReadOnlyList<AlienWonderKind> groundWonders,
        IReadOnlyList<AlienWonderKind> skyOrWaterWonders)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(archetypeKey);
        ArgumentNullException.ThrowIfNull(atmosphere);
        ArgumentNullException.ThrowIfNull(particles);
        ArgumentNullException.ThrowIfNull(macroTerrain);
        ArgumentNullException.ThrowIfNull(groundWonders);
        ArgumentNullException.ThrowIfNull(skyOrWaterWonders);

        ArchetypeKey = archetypeKey;
        Atmosphere = atmosphere;
        Particles = particles;
        MacroTerrain = macroTerrain;
        GroundWonders = new ReadOnlyCollection<AlienWonderKind>([.. groundWonders]);
        SkyOrWaterWonders = new ReadOnlyCollection<AlienWonderKind>([.. skyOrWaterWonders]);
    }

    public string ArchetypeKey { get; }

    public AlienAtmosphereMoodProfile Atmosphere { get; }

    public AlienParticleSystemProfile Particles { get; }

    public AlienMacroTerrainSpec MacroTerrain { get; }

    public IReadOnlyList<AlienWonderKind> GroundWonders { get; }

    public IReadOnlyList<AlienWonderKind> SkyOrWaterWonders { get; }
}

/// <summary>
/// Deterministic placement descriptor for a monumental or sky/water-borne 3D alien wonder.
/// </summary>
public readonly record struct AlienWonderPlacement(
    AlienWonderKind Kind,
    HexCoord Coord,
    float AltitudeOffset,
    float YawRadians,
    float Scale,
    int VariantSeed,
    bool IsSkyBorne,
    bool IsWaterBorne);
