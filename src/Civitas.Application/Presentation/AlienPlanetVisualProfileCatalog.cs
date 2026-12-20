using Civitas.Core.Generation;
using Civitas.Core.Universe;

namespace Civitas.Application.Presentation;

/// <summary>
/// Pure deterministic catalog resolving each planetary archetype into its unmistakable
/// atmosphere/lighting mood, ambient particle profile, macro-geography contrast rules,
/// and surreal high-fantasy 3D wonder assignments.
/// </summary>
public static partial class AlienPlanetVisualProfileCatalog
{
    private static readonly AlienPlanetVisualProfile EarthProfile = new(
        "planet.earth_like",
        new AlienAtmosphereMoodProfile(
            IsExoticAtmosphere: false,
            SkyDayColor: RgbColor.FromHex("#0F3558"),
            SkyDuskColor: RgbColor.FromHex("#1D1938"),
            SkyNightColor: RgbColor.FromHex("#050A18"),
            SkyDawnColor: RgbColor.FromHex("#192140"),
            AmbientDayColor: new RgbColor(0.35f, 0.47f, 0.59f),
            AmbientDuskColor: RgbColor.FromHex("#3A2B48"),
            AmbientNightColor: RgbColor.FromHex("#0F1A34"),
            AmbientDawnColor: RgbColor.FromHex("#3A3852"),
            SunDayColor: RgbColor.FromHex("#FFF2DA"),
            SunDuskColor: RgbColor.FromHex("#FF9E5E"),
            SunNightColor: RgbColor.FromHex("#4E74B8"),
            SunDawnColor: RgbColor.FromHex("#FFB68A"),
            SunDayEnergy: 1.56f,
            FillDayEnergy: 0.42f,
            FillDayColor: RgbColor.FromHex("#8AC4F2"),
            DayAmbientEnergy: 0.48f,
            NightAmbientEnergy: 0.24f,
            FogEnabled: false,
            FogLightColor: RgbColor.FromHex("#8FB2DB"),
            FogDensity: 0.0f,
            FogAerialPerspective: 0.0f,
            FogSkyAffect: 0.0f,
            GlowIntensityBoost: 0.0f,
            GlowBloomBoost: 0.0f,
            GlowHdrThresholdDelta: 0.0f,
            SaturationBoost: 0.0f,
            ContrastBoost: 0.0f,
            DaySunTintBlend: 0.0f,
            DayAmbientBlend: 0.0f,
            RiverGlowEnergy: 0.0f,
            HasAuroraSkyMood: false,
            AuroraPrimaryColor: RgbColor.FromHex("#38BDF8"),
            AuroraSecondaryColor: RgbColor.FromHex("#22C55E")),
        AlienParticleSystemProfile.Disabled,
        AlienMacroTerrainSpec.EarthNeutral,
        [],
        []);

    private static readonly AlienPlanetVisualProfile BioAlienProfile = new(
        "planet.bio_alien_world",
        new AlienAtmosphereMoodProfile(
            IsExoticAtmosphere: true,
            SkyDayColor: RgbColor.FromHex("#092B30"),
            SkyDuskColor: RgbColor.FromHex("#0B2A3E"),
            SkyNightColor: RgbColor.FromHex("#03161C"),
            SkyDawnColor: RgbColor.FromHex("#0C3B3A"),
            AmbientDayColor: RgbColor.FromHex("#4BD8BE"),
            AmbientDuskColor: RgbColor.FromHex("#235C6E"),
            AmbientNightColor: RgbColor.FromHex("#0E3C46"),
            AmbientDawnColor: RgbColor.FromHex("#2E786E"),
            SunDayColor: RgbColor.FromHex("#C8FFF0"),
            SunDuskColor: RgbColor.FromHex("#5AE8C8"),
            SunNightColor: RgbColor.FromHex("#26A8B8"),
            SunDawnColor: RgbColor.FromHex("#72FFD2"),
            SunDayEnergy: 1.38f,
            FillDayEnergy: 0.48f,
            FillDayColor: RgbColor.FromHex("#36E8C8"),
            DayAmbientEnergy: 0.56f,
            NightAmbientEnergy: 0.34f,
            FogEnabled: true,
            FogLightColor: RgbColor.FromHex("#24B89E"),
            FogDensity: 0.0052f,
            FogAerialPerspective: 0.38f,
            FogSkyAffect: 0.42f,
            GlowIntensityBoost: 0.22f,
            GlowBloomBoost: 0.05f,
            GlowHdrThresholdDelta: -0.14f,
            SaturationBoost: 0.12f,
            ContrastBoost: 0.05f,
            DaySunTintBlend: 0.68f,
            DayAmbientBlend: 0.78f,
            RiverGlowEnergy: 0.68f,
            HasAuroraSkyMood: false,
            AuroraPrimaryColor: RgbColor.FromHex("#34F5C5"),
            AuroraSecondaryColor: RgbColor.FromHex("#A855F7")),
        new AlienParticleSystemProfile(
            AlienParticleKind.BioluminescentSpores,
            ParticleCount: 320,
            EmissionBoxHalfX: 24.0f,
            EmissionBoxHalfY: 7.5f,
            EmissionBoxHalfZ: 22.0f,
            PrimaryColor: RgbColor.FromHex("#34F5C5"),
            SecondaryColor: RgbColor.FromHex("#B86BFF"),
            GravityX: 0.06f,
            GravityY: 0.24f,
            GravityZ: 0.04f,
            MinSpeed: 0.18f,
            MaxSpeed: 0.52f,
            MinScale: 0.06f,
            MaxScale: 0.14f,
            LifetimeSeconds: 7.5f,
            TurbulenceStrength: 0.55f,
            EmissionEnergy: 2.25f),
        new AlienMacroTerrainSpec(
            EnableCanyons: true,
            CanyonDepth: 0.18f,
            CanyonRimLift: 0.10f,
            CanyonWidthFactor: 1.05f,
            EnableImpactCraters: false,
            CraterDepth: 0.0f,
            CraterRimHeight: 0.0f,
            EnableTerracedPlateaus: true,
            PlateauLift: 0.22f,
            PlateauSteps: 3,
            EnableHighContrastBasins: true,
            BasinContrastColor: RgbColor.FromHex("#0D5258"),
            RidgeContrastColor: RgbColor.FromHex("#1D3340"),
            AnomalyAccentColor: RgbColor.FromHex("#3EF8C8")),
        [AlienWonderKind.BioMegaMushroomSanctuary],
        [AlienWonderKind.BioSkySporeJellyfish, AlienWonderKind.BioSunkenAlienRing]);

    private static readonly AlienPlanetVisualProfile CrystalProfile = new(
        "planet.crystal_world",
        new AlienAtmosphereMoodProfile(
            IsExoticAtmosphere: true,
            SkyDayColor: RgbColor.FromHex("#24153A"),
            SkyDuskColor: RgbColor.FromHex("#2F1445"),
            SkyNightColor: RgbColor.FromHex("#0B061A"),
            SkyDawnColor: RgbColor.FromHex("#361C48"),
            AmbientDayColor: RgbColor.FromHex("#B888E8"),
            AmbientDuskColor: RgbColor.FromHex("#6B3A8C"),
            AmbientNightColor: RgbColor.FromHex("#28184B"),
            AmbientDawnColor: RgbColor.FromHex("#8858A8"),
            SunDayColor: RgbColor.FromHex("#FFE8C8"),
            SunDuskColor: RgbColor.FromHex("#F48FB1"),
            SunNightColor: RgbColor.FromHex("#8B68E8"),
            SunDawnColor: RgbColor.FromHex("#FFD180"),
            SunDayEnergy: 1.54f,
            FillDayEnergy: 0.48f,
            FillDayColor: RgbColor.FromHex("#C084FC"),
            DayAmbientEnergy: 0.50f,
            NightAmbientEnergy: 0.30f,
            FogEnabled: true,
            FogLightColor: RgbColor.FromHex("#9D6BE6"),
            FogDensity: 0.0038f,
            FogAerialPerspective: 0.32f,
            FogSkyAffect: 0.34f,
            GlowIntensityBoost: 0.20f,
            GlowBloomBoost: 0.045f,
            GlowHdrThresholdDelta: -0.12f,
            SaturationBoost: 0.10f,
            ContrastBoost: 0.08f,
            DaySunTintBlend: 0.62f,
            DayAmbientBlend: 0.74f,
            RiverGlowEnergy: 0.0f,
            HasAuroraSkyMood: false,
            AuroraPrimaryColor: RgbColor.FromHex("#E879F9"),
            AuroraSecondaryColor: RgbColor.FromHex("#38BDF8")),
        new AlienParticleSystemProfile(
            AlienParticleKind.CrystalPrismMotes,
            ParticleCount: 280,
            EmissionBoxHalfX: 24.0f,
            EmissionBoxHalfY: 8.5f,
            EmissionBoxHalfZ: 22.0f,
            PrimaryColor: RgbColor.FromHex("#E879F9"),
            SecondaryColor: RgbColor.FromHex("#5EEAD4"),
            GravityX: 0.04f,
            GravityY: 0.10f,
            GravityZ: -0.03f,
            MinSpeed: 0.12f,
            MaxSpeed: 0.38f,
            MinScale: 0.055f,
            MaxScale: 0.13f,
            LifetimeSeconds: 6.5f,
            TurbulenceStrength: 0.35f,
            EmissionEnergy: 2.35f),
        new AlienMacroTerrainSpec(
            EnableCanyons: true,
            CanyonDepth: 0.22f,
            CanyonRimLift: 0.14f,
            CanyonWidthFactor: 1.15f,
            EnableImpactCraters: true,
            CraterDepth: 0.15f,
            CraterRimHeight: 0.09f,
            EnableTerracedPlateaus: true,
            PlateauLift: 0.24f,
            PlateauSteps: 4,
            EnableHighContrastBasins: true,
            BasinContrastColor: RgbColor.FromHex("#EAE0F5"),
            RidgeContrastColor: RgbColor.FromHex("#4A226E"),
            AnomalyAccentColor: RgbColor.FromHex("#E066FF")),
        [AlienWonderKind.CrystalRainbowGrove, AlienWonderKind.CrystalPrismSpire],
        [AlienWonderKind.CrystalFloatingIsland]);

    /// <summary>
    /// Resolves the deterministic <see cref="AlienPlanetVisualProfile"/> for a planet archetype, kind, and body class.
    /// </summary>
    public static AlienPlanetVisualProfile Resolve(
        string? planetArchetypeId,
        PlanetKind planetKind,
        PlanetBodyKind bodyKind,
        string? planetName = null,
        bool isHomeSystem = false)
    {
        if (isHomeSystem && !string.IsNullOrWhiteSpace(planetName))
        {
            switch (planetName)
            {
                case "Earth": return EarthProfile;
                case "Mars": return AridDesertProfile.WithArchetype("planet.mars");
                case "Luna":
                case "Moon": return AirlessMoonProfile;
                case "Mercury": return AirlessMoonProfile.WithArchetype("planet.barren_rock");
                case "Venus": return LavaProfile.WithArchetype("planet.volcanic_toxic");
                case "Jupiter":
                case "Saturn": return GasGiantProfile;
                case "Uranus":
                case "Neptune": return BuildRingedIceGiantProfile();
            }
        }

        if (!string.IsNullOrWhiteSpace(planetArchetypeId))
        {
            switch (planetArchetypeId)
            {
                case "planet.earth_like": return EarthProfile;
                case "planet.bio_alien_world": return BioAlienProfile;
                case "planet.crystal_world": return CrystalProfile;
                case "planet.lava_world": return LavaProfile;
                case "planet.volcanic_moon": return BuildVolcanicMoonProfile();
                case "planet.volcanic_toxic": return LavaProfile.WithArchetype("planet.volcanic_toxic");
                case "planet.cryo_world": return CryoProfile;
                case "planet.ice_world": return CryoProfile.WithArchetype("planet.ice_world");
                case "planet.ice_moon": return BuildIceMoonProfile();
                case "planet.ocean_world": return OceanProfile;
                case "planet.arid_mars": return AridDesertProfile;
                case "planet.mars": return AridDesertProfile.WithArchetype("planet.mars");
                case "planet.desert_moon": return BuildDesertMoonProfile();
                case "planet.basalt_moon": return BuildBasaltMoonProfile();
                case "planet.gas_giant": return GasGiantProfile;
                case "planet.ringed_ice_giant": return BuildRingedIceGiantProfile();
                case "planet.lunar_moon": return AirlessMoonProfile;
                case "planet.barren_rock": return AirlessMoonProfile.WithArchetype("planet.barren_rock");
            }
        }

        return (bodyKind, planetKind) switch
        {
            (PlanetBodyKind.Moon, PlanetKind.IceWorld) => BuildIceMoonProfile(),
            (PlanetBodyKind.Moon, PlanetKind.VolcanicToxic) => BuildVolcanicMoonProfile(),
            (PlanetBodyKind.Moon, _) => AirlessMoonProfile,
            (PlanetBodyKind.GasGiant, PlanetKind.IceWorld) => BuildRingedIceGiantProfile(),
            (PlanetBodyKind.GasGiant, _) => GasGiantProfile,
            (PlanetBodyKind.IceWorld, _) => CryoProfile.WithArchetype("planet.ice_world"),
            (PlanetBodyKind.Volcanic, _) => LavaProfile,
            (PlanetBodyKind.DesertWorld, PlanetKind.Mars) => AridDesertProfile.WithArchetype("planet.mars"),
            (PlanetBodyKind.DesertWorld, _) => AridDesertProfile,
            (PlanetBodyKind.Barren, _) => AirlessMoonProfile.WithArchetype("planet.barren_rock"),
            _ => EarthProfile,
        };
    }

    private static AlienPlanetVisualProfile WithArchetype(this AlienPlanetVisualProfile profile, string key) =>
        new(
            key,
            profile.Atmosphere,
            profile.Particles,
            profile.MacroTerrain,
            profile.GroundWonders,
            profile.SkyOrWaterWonders);
}
