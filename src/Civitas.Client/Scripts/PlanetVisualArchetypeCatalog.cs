using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal enum PlanetVisualArchetype
{
    Earth = 0,
    Mars = 1,
    Luna = 2,
    Mercury = 3,
    Venus = 4,
    Jupiter = 5,
    Saturn = 6,
    Uranus = 7,
    Neptune = 8,
    LavaWorld = 9,
    OceanWorld = 10,
    IceWorld = 11,
    CrystalWorld = 12,
    BioAlienWorld = 13,
    GasGiant = 14,
    RingedIceGiant = 15,
    IceMoon = 16,
    VolcanicMoon = 17,
    BasaltMoon = 18,
    DesertMoon = 19,
    BarrenRock = 20,
    AridFrontier = 21,
    CryoWorld = 22,
}

internal enum SphereShaderMode
{
    GasBands = 0,
    DesertMars = 1,
    OceanArchipelago = 2,
    LavaMagma = 3,
    CryoIceRifts = 4,
    CrystalSulfur = 5,
    BioAlien = 6,
    VolcanicIo = 7,
    BasaltCrater = 8,
    BarrenMercury = 9,
}

internal enum SurfaceFluidMode
{
    Ocean = 0,
    MoltenLava = 1,
    FrozenIce = 2,
    BioluminescentOcean = 3,
}

internal sealed record PlanetVisualTheme(
    PlanetVisualArchetype Archetype,
    SphereShaderMode SphereMode,
    Color SpherePrimary,
    Color SphereSecondary,
    Color SphereAccent,
    Color SphereGlow,
    Color AtmosphereRimColor,
    float AtmosphereIntensity,
    bool HasClouds,
    Color CloudColor,
    bool HasRings,
    Color RingColorA,
    Color RingColorB,
    float RingTiltDeg,
    float DefaultRadius,
    float TiltDeg,
    bool HasLiquidOcean,
    SurfaceFluidMode FluidMode,
    Color DeepFluidColor,
    Color ShallowFluidColor,
    Color MidFluidColor,
    Color FoamColor,
    float FluidGlowEnergy,
    Color RockTint,
    float SlopeRockStrength,
    float BaseRoughness,
    Color SkyDayBgColor,
    Color AmbientDayColor,
    Color SunDayTint,
    Color MistBaseColor,
    Color MistHighlightColor,
    Color MistShadowColor,
    Color MistHazeColor,
    float RingInnerScale = 1.24f,
    float RingOuterScale = 2.28f,
    float RingOpacity = 1.0f,
    float StormSpotStrength = 0.72f)
{
    public AlienPlanetVisualProfile? ApplicationProfile { get; init; }
}

internal static class RgbColorExtensions
{
    public static Color ToGodotColor(this RgbColor color, float alpha = 1.0f) =>
        new(color.R, color.G, color.B, alpha);
}

internal static class PlanetVisualArchetypeCatalog
{
    private static readonly PlanetVisualTheme EarthTheme = new(
        PlanetVisualArchetype.Earth, SphereShaderMode.OceanArchipelago,
        Color.FromHtml("#1B436E"), Color.FromHtml("#3D4E35"), Color.FromHtml("#D8E2EA"), Color.FromHtml("#4E6278"),
        Color.FromHtml("#6B8CA8"), 1.15f, true, Color.FromHtml("#C8D4E0"),
        false, Colors.White, Colors.White, 0.0f, 0.44f, 12.0f,
        true, SurfaceFluidMode.Ocean,
        Color.FromHtml("#0E2A42"), Color.FromHtml("#286B78"), Color.FromHtml("#174B63"), Color.FromHtml("#C8D4DE"), 0.06f,
        Color.FromHtml("#565B5E"), 0.34f, 0.88f,
        Color.FromHtml("#182433"), Color.FromHtml("#4E6278"), Color.FromHtml("#B8CBE0"),
        Color.FromHtml("#98AAB8"), Color.FromHtml("#C2D0DC"), Color.FromHtml("#5E6F82"), Color.FromHtml("#4E6278"));

    private static readonly PlanetVisualTheme MarsTheme = new(
        PlanetVisualArchetype.Mars, SphereShaderMode.DesertMars,
        Color.FromHtml("#EA6A3B"), Color.FromHtml("#9E3820"), Color.FromHtml("#F8FAFC"), Color.FromHtml("#F59E0B"),
        Color.FromHtml("#FDBA74"), 0.55f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.31f, 14.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#733F2E"), Color.FromHtml("#965038"), Color.FromHtml("#733F2E"), Color.FromHtml("#E6C0A8"), 0.0f,
        Color.FromHtml("#733F2E"), 0.30f, 0.90f,
        Color.FromHtml("#3D2420"), Color.FromHtml("#B8836B"), Color.FromHtml("#FFE0C4"),
        Color.FromHtml("#D6A989"), Color.FromHtml("#ECC8AD"), Color.FromHtml("#9E7358"), Color.FromHtml("#B88464"));

    private static readonly PlanetVisualTheme LunaTheme = new(
        PlanetVisualArchetype.Luna, SphereShaderMode.BasaltCrater,
        Color.FromHtml("#CBD5E1"), Color.FromHtml("#64748B"), Color.FromHtml("#F1F5F9"), Color.FromHtml("#94A3B8"),
        Color.FromHtml("#CBD5E1"), 0.0f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.19f, 4.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#3C4452"), Color.FromHtml("#646C78"), Color.FromHtml("#4B5563"), Color.FromHtml("#CBD5E1"), 0.0f,
        Color.FromHtml("#646C78"), 0.24f, 0.92f,
        Color.FromHtml("#070A12"), Color.FromHtml("#8C96A8"), Color.FromHtml("#FFFFFF"),
        Color.FromHtml("#4B5565"), Color.FromHtml("#6B778A"), Color.FromHtml("#28303D"), Color.FromHtml("#3A4454"));

    private static readonly PlanetVisualTheme LavaWorldTheme = new(
        PlanetVisualArchetype.LavaWorld, SphereShaderMode.LavaMagma,
        Color.FromHtml("#261D22"), Color.FromHtml("#4A2C2A"), Color.FromHtml("#FF5E1A"), Color.FromHtml("#FFB703"),
        Color.FromHtml("#FB923C"), 1.05f, true, Color.FromHtml("#784434"),
        false, Colors.White, Colors.White, 0.0f, 0.38f, 8.0f,
        true, SurfaceFluidMode.MoltenLava,
        Color.FromHtml("#A62208"), Color.FromHtml("#FF9A1F"), Color.FromHtml("#E04E0E"), Color.FromHtml("#2E2426"), 0.85f,
        Color.FromHtml("#3A2A2D"), 0.36f, 0.72f,
        Color.FromHtml("#2B110D"), Color.FromHtml("#C86D4A"), Color.FromHtml("#FFD0A8"),
        Color.FromHtml("#C86E3E"), Color.FromHtml("#ECA86A"), Color.FromHtml("#6B3224"), Color.FromHtml("#A44A2A"));

    private static readonly PlanetVisualTheme OceanWorldTheme = new(
        PlanetVisualArchetype.OceanWorld, SphereShaderMode.OceanArchipelago,
        Color.FromHtml("#0284C7"), Color.FromHtml("#10B981"), Color.FromHtml("#67E8F9"), Color.FromHtml("#22D3EE"),
        Color.FromHtml("#22D3EE"), 1.45f, true, Color.FromHtml("#F0FDFF"),
        false, Colors.White, Colors.White, 0.0f, 0.46f, 10.0f,
        true, SurfaceFluidMode.Ocean,
        Color.FromHtml("#0B4F78"), Color.FromHtml("#2EF2E8"), Color.FromHtml("#0E8EC4"), Color.FromHtml("#ECFEFF"), 0.24f,
        Color.FromHtml("#5B7472"), 0.22f, 0.82f,
        Color.FromHtml("#1A4E6E"), Color.FromHtml("#8AD6E8"), Color.FromHtml("#F4FCFF"),
        Color.FromHtml("#CBEFF7"), Color.FromHtml("#F0FCFF"), Color.FromHtml("#7CB8CC"), Color.FromHtml("#66B8CC"));

    private static readonly PlanetVisualTheme CryoWorldTheme = new(
        PlanetVisualArchetype.CryoWorld, SphereShaderMode.CryoIceRifts,
        Color.FromHtml("#E0F2FE"), Color.FromHtml("#7DD3FC"), Color.FromHtml("#0284C7"), Color.FromHtml("#BAE6FD"),
        Color.FromHtml("#7DD3FC"), 1.15f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.40f, -18.0f,
        true, SurfaceFluidMode.FrozenIce,
        Color.FromHtml("#1A5B82"), Color.FromHtml("#BAE6FD"), Color.FromHtml("#50A8D8"), Color.FromHtml("#F0F9FF"), 0.22f,
        Color.FromHtml("#7094AC"), 0.26f, 0.56f,
        Color.FromHtml("#1C3B58"), Color.FromHtml("#9DC8EB"), Color.FromHtml("#EAF6FF"),
        Color.FromHtml("#DAE9F8"), Color.FromHtml("#F4FAFF"), Color.FromHtml("#8AAEC9"), Color.FromHtml("#77A6C8"));

    private static readonly PlanetVisualTheme LegacyIceWorldTheme = EarthTheme with
    {
        Archetype = PlanetVisualArchetype.IceWorld,
        SphereMode = SphereShaderMode.GasBands,
        SpherePrimary = Color.FromHtml("#BAE6FD"),
        SphereSecondary = Color.FromHtml("#38BDF8"),
        SphereAccent = Color.FromHtml("#0284C7"),
        DefaultRadius = 0.44f,
        TiltDeg = -18.0f,
        FluidMode = SurfaceFluidMode.Ocean,
    };

    private static readonly PlanetVisualTheme CrystalWorldTheme = new(
        PlanetVisualArchetype.CrystalWorld, SphereShaderMode.CrystalSulfur,
        Color.FromHtml("#D97706"), Color.FromHtml("#7C3AED"), Color.FromHtml("#FDE047"), Color.FromHtml("#E879F9"),
        Color.FromHtml("#D8B4FE"), 0.90f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.37f, 11.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#92400E"), Color.FromHtml("#D97706"), Color.FromHtml("#B45309"), Color.FromHtml("#FDE68A"), 0.0f,
        Color.FromHtml("#6D3D7A"), 0.34f, 0.54f,
        Color.FromHtml("#2F1E3A"), Color.FromHtml("#BA95BA"), Color.FromHtml("#FFECC2"),
        Color.FromHtml("#D9B27E"), Color.FromHtml("#F3D79B"), Color.FromHtml("#85576F"), Color.FromHtml("#AE758C"));

    private static readonly PlanetVisualTheme BioAlienWorldTheme = new(
        PlanetVisualArchetype.BioAlienWorld, SphereShaderMode.BioAlien,
        Color.FromHtml("#0D9488"), Color.FromHtml("#16A34A"), Color.FromHtml("#2DD4BF"), Color.FromHtml("#4ADE80"),
        Color.FromHtml("#2DD4BF"), 1.40f, true, Color.FromHtml("#99F6E4"),
        false, Colors.White, Colors.White, 0.0f, 0.46f, -9.0f,
        true, SurfaceFluidMode.BioluminescentOcean,
        Color.FromHtml("#0B4B52"), Color.FromHtml("#34F5C5"), Color.FromHtml("#11857D"), Color.FromHtml("#D1FAE5"), 0.44f,
        Color.FromHtml("#3D6E64"), 0.24f, 0.78f,
        Color.FromHtml("#0D3338"), Color.FromHtml("#7AD4C2"), Color.FromHtml("#E2FFF4"),
        Color.FromHtml("#8CE0CB"), Color.FromHtml("#C8FAEB"), Color.FromHtml("#3D7A72"), Color.FromHtml("#4EA89B"));

    private static readonly PlanetVisualTheme GasGiantTheme = new(
        PlanetVisualArchetype.GasGiant, SphereShaderMode.GasBands,
        Color.FromHtml("#FEF3C7"), Color.FromHtml("#D97706"), Color.FromHtml("#B45309"), Color.FromHtml("#F97316"),
        Color.FromHtml("#FDBA74"), 0.95f, false, Colors.White,
        true, Color.FromHtml("#FDE68A"), Color.FromHtml("#B45309"), 18.0f, 0.62f, -10.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#B45309"), Color.FromHtml("#F59E0B"), Color.FromHtml("#D97706"), Color.FromHtml("#FEF3C7"), 0.0f,
        Color.FromHtml("#9A4F22"), 0.28f, 0.76f,
        Color.FromHtml("#362012"), Color.FromHtml("#CE9B6B"), Color.FromHtml("#FFE5BD"),
        Color.FromHtml("#E6B882"), Color.FromHtml("#FCE0AD"), Color.FromHtml("#9E6B42"), Color.FromHtml("#BD8354"));

    private static readonly PlanetVisualTheme RingedIceGiantTheme = new(
        PlanetVisualArchetype.RingedIceGiant, SphereShaderMode.GasBands,
        Color.FromHtml("#CFFAFE"), Color.FromHtml("#06B6D4"), Color.FromHtml("#1D4ED8"), Color.FromHtml("#38BDF8"),
        Color.FromHtml("#67E8F9"), 1.15f, false, Colors.White,
        true, Color.FromHtml("#A5F3FC"), Color.FromHtml("#0891B2"), 24.0f, 0.55f, -22.0f,
        false, SurfaceFluidMode.FrozenIce,
        Color.FromHtml("#164E63"), Color.FromHtml("#67E8F9"), Color.FromHtml("#0E7490"), Color.FromHtml("#ECFEFF"), 0.0f,
        Color.FromHtml("#4B7C96"), 0.28f, 0.62f,
        Color.FromHtml("#112942"), Color.FromHtml("#83BDD8"), Color.FromHtml("#DCF7FF"),
        Color.FromHtml("#B3E2F2"), Color.FromHtml("#E0F8FF"), Color.FromHtml("#598CA8"), Color.FromHtml("#6CA8C4"));

    private static readonly PlanetVisualTheme IceMoonTheme = new(
        PlanetVisualArchetype.IceMoon, SphereShaderMode.CryoIceRifts,
        Color.FromHtml("#F0F9FF"), Color.FromHtml("#7DD3FC"), Color.FromHtml("#0369A1"), Color.FromHtml("#38BDF8"),
        Color.FromHtml("#7DD3FC"), 0.25f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.19f, 6.0f,
        false, SurfaceFluidMode.FrozenIce,
        Color.FromHtml("#0C4A6E"), Color.FromHtml("#7DD3FC"), Color.FromHtml("#0284C7"), Color.FromHtml("#F0F9FF"), 0.0f,
        Color.FromHtml("#5B8BA8"), 0.24f, 0.48f,
        Color.FromHtml("#091524"), Color.FromHtml("#90BED8"), Color.FromHtml("#E6F6FF"),
        Color.FromHtml("#B4D8EE"), Color.FromHtml("#E0F2FE"), Color.FromHtml("#4F7492"), Color.FromHtml("#5B89A8"));

    private static readonly PlanetVisualTheme VolcanicMoonTheme = new(
        PlanetVisualArchetype.VolcanicMoon, SphereShaderMode.VolcanicIo,
        Color.FromHtml("#EAB308"), Color.FromHtml("#422006"), Color.FromHtml("#FF5714"), Color.FromHtml("#FACC15"),
        Color.FromHtml("#FB923C"), 0.35f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.20f, -5.0f,
        true, SurfaceFluidMode.MoltenLava,
        Color.FromHtml("#991B1B"), Color.FromHtml("#FB923C"), Color.FromHtml("#EA580C"), Color.FromHtml("#292524"), 0.78f,
        Color.FromHtml("#4E351B"), 0.34f, 0.74f,
        Color.FromHtml("#1A0D08"), Color.FromHtml("#BF864B"), Color.FromHtml("#FFE09E"),
        Color.FromHtml("#CA8E44"), Color.FromHtml("#F2C46D"), Color.FromHtml("#6E4624"), Color.FromHtml("#9B6632"));

    private static readonly PlanetVisualTheme BasaltMoonTheme = new(
        PlanetVisualArchetype.BasaltMoon, SphereShaderMode.BasaltCrater,
        Color.FromHtml("#64748B"), Color.FromHtml("#1E293B"), Color.FromHtml("#CBD5E1"), Color.FromHtml("#94A3B8"),
        Color.FromHtml("#94A3B8"), 0.0f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.18f, 5.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#1E293B"), Color.FromHtml("#475569"), Color.FromHtml("#334155"), Color.FromHtml("#CBD5E1"), 0.0f,
        Color.FromHtml("#475569"), 0.28f, 0.90f,
        Color.FromHtml("#070A10"), Color.FromHtml("#7E8A9C"), Color.FromHtml("#F8FAFC"),
        Color.FromHtml("#475569"), Color.FromHtml("#64748B"), Color.FromHtml("#1E293B"), Color.FromHtml("#334155"));

    private static readonly PlanetVisualTheme DesertMoonTheme = new(
        PlanetVisualArchetype.DesertMoon, SphereShaderMode.DesertMars,
        Color.FromHtml("#D97706"), Color.FromHtml("#78350F"), Color.FromHtml("#FDE68A"), Color.FromHtml("#F59E0B"),
        Color.FromHtml("#FDBA74"), 0.0f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.18f, -7.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#78350F"), Color.FromHtml("#B45309"), Color.FromHtml("#92400E"), Color.FromHtml("#FDE68A"), 0.0f,
        Color.FromHtml("#7C4A2B"), 0.28f, 0.88f,
        Color.FromHtml("#140D09"), Color.FromHtml("#B2845F"), Color.FromHtml("#FFE8C8"),
        Color.FromHtml("#B6855E"), Color.FromHtml("#DDB08A"), Color.FromHtml("#6E4831"), Color.FromHtml("#8C5D40"));

    private static readonly PlanetVisualTheme MercuryTheme = new(
        PlanetVisualArchetype.Mercury, SphereShaderMode.BarrenMercury,
        Color.FromHtml("#CBD5E1"), Color.FromHtml("#64748B"), Color.FromHtml("#334155"), Color.FromHtml("#94A3B8"),
        Color.FromHtml("#94A3B8"), 0.0f, false, Colors.White,
        false, Colors.White, Colors.White, 0.0f, 0.21f, 4.0f,
        false, SurfaceFluidMode.Ocean,
        Color.FromHtml("#334155"), Color.FromHtml("#64748B"), Color.FromHtml("#475569"), Color.FromHtml("#CBD5E1"), 0.0f,
        Color.FromHtml("#646C78"), 0.28f, 0.90f,
        Color.FromHtml("#0D1018"), Color.FromHtml("#9AA2B0"), Color.FromHtml("#FFF4E2"),
        Color.FromHtml("#64748B"), Color.FromHtml("#94A3B8"), Color.FromHtml("#334155"), Color.FromHtml("#475569"));

    private static readonly PlanetVisualTheme VenusTheme = new(
        PlanetVisualArchetype.Venus, SphereShaderMode.CrystalSulfur,
        Color.FromHtml("#FDE68A"), Color.FromHtml("#F59E0B"), Color.FromHtml("#B45309"), Color.FromHtml("#FBBF24"),
        Color.FromHtml("#FBBF24"), 0.90f, true, Color.FromHtml("#FDE68A"),
        false, Colors.White, Colors.White, 0.0f, 0.38f, 6.0f,
        true, SurfaceFluidMode.MoltenLava,
        Color.FromHtml("#9A3412"), Color.FromHtml("#F59E0B"), Color.FromHtml("#D97706"), Color.FromHtml("#451A03"), 0.65f,
        Color.FromHtml("#5C3524"), 0.32f, 0.84f,
        Color.FromHtml("#382312"), Color.FromHtml("#CFA068"), Color.FromHtml("#FFE8BA"),
        Color.FromHtml("#C89B5E"), Color.FromHtml("#E6BE7E"), Color.FromHtml("#7D5636"), Color.FromHtml("#A67646"));

    private static readonly PlanetVisualTheme SaturnTheme = GasGiantTheme with
    {
        Archetype = PlanetVisualArchetype.Saturn,
        SpherePrimary = Color.FromHtml("#FEF3C7"),
        SphereSecondary = Color.FromHtml("#D97706"),
        SphereAccent = Color.FromHtml("#92400E"),
        HasRings = true,
        RingColorA = Color.FromHtml("#FEF3C7"),
        RingColorB = Color.FromHtml("#D97706"),
        RingTiltDeg = 22.0f,
        DefaultRadius = 0.60f,
        StormSpotStrength = 0.0f,
    };

    private static readonly PlanetVisualTheme JupiterTheme = GasGiantTheme with
    {
        Archetype = PlanetVisualArchetype.Jupiter,
        SphereGlow = Color.FromHtml("#EA580C"),
        HasRings = false,
        DefaultRadius = 0.68f,
        StormSpotStrength = 0.86f,
    };

    private static readonly PlanetVisualTheme UranusTheme = RingedIceGiantTheme with
    {
        Archetype = PlanetVisualArchetype.Uranus,
        SpherePrimary = Color.FromHtml("#CFFAFE"),
        SphereSecondary = Color.FromHtml("#67E8F9"),
        SphereAccent = Color.FromHtml("#0891B2"),
        HasRings = true,
        RingColorA = Color.FromHtml("#CFFAFE"),
        RingColorB = Color.FromHtml("#67E8F9"),
        RingTiltDeg = 72.0f,
        RingInnerScale = 1.34f,
        RingOuterScale = 1.66f,
        RingOpacity = 0.48f,
        DefaultRadius = 0.52f,
        StormSpotStrength = 0.0f,
    };

    private static readonly PlanetVisualTheme NeptuneTheme = RingedIceGiantTheme with
    {
        Archetype = PlanetVisualArchetype.Neptune,
        SpherePrimary = Color.FromHtml("#93C5FD"),
        SphereSecondary = Color.FromHtml("#2563EB"),
        SphereAccent = Color.FromHtml("#1E3A8A"),
        HasRings = false,
        DefaultRadius = 0.50f,
        StormSpotStrength = 0.38f,
    };

    private static readonly PlanetVisualTheme TitanTheme = DesertMoonTheme with
    {
        AtmosphereRimColor = Color.FromHtml("#F59E0B"),
        AtmosphereIntensity = 0.72f,
        DefaultRadius = 0.21f,
    };

    private static readonly PlanetVisualTheme GanymedeTheme = BasaltMoonTheme with
    {
        DefaultRadius = 0.22f,
    };

    private static readonly PlanetVisualTheme EnceladusTheme = IceMoonTheme with
    {
        DefaultRadius = 0.17f,
    };

    private static readonly PlanetVisualTheme TritonTheme = IceMoonTheme with
    {
        SpherePrimary = Color.FromHtml("#E0E7FF"),
        SphereSecondary = Color.FromHtml("#93C5FD"),
        SphereAccent = Color.FromHtml("#4338CA"),
        DefaultRadius = 0.18f,
    };

    public static PlanetVisualTheme Resolve(
        string? planetArchetypeId,
        PlanetKind planetKind,
        PlanetBodyKind bodyKind,
        string? planetName = null,
        bool isHomeSystem = false)
    {
        AlienPlanetVisualProfile appProfile = AlienPlanetVisualProfileCatalog.Resolve(
            planetArchetypeId,
            planetKind,
            bodyKind,
            planetName,
            isHomeSystem);
        PlanetVisualTheme theme = ResolveThemeCore(planetArchetypeId, planetKind, bodyKind, planetName, isHomeSystem);
        return theme with { ApplicationProfile = appProfile };
    }

    private static PlanetVisualTheme ResolveThemeCore(
        string? planetArchetypeId,
        PlanetKind planetKind,
        PlanetBodyKind bodyKind,
        string? planetName,
        bool isHomeSystem)
    {
        if (isHomeSystem && !string.IsNullOrWhiteSpace(planetName))
        {
            switch (planetName)
            {
                case "Earth": return EarthTheme;
                case "Mars": return MarsTheme;
                case "Luna":
                case "Moon": return LunaTheme;
                case "Mercury": return MercuryTheme;
                case "Venus": return VenusTheme;
                case "Jupiter": return JupiterTheme;
                case "Saturn": return SaturnTheme;
                case "Uranus": return UranusTheme;
                case "Neptune": return NeptuneTheme;
                case "Io": return VolcanicMoonTheme;
                case "Europa": return IceMoonTheme;
                case "Ganymede": return GanymedeTheme;
                case "Titan": return TitanTheme;
                case "Enceladus": return EnceladusTheme;
                case "Triton": return TritonTheme;
            }
        }

        if (!string.IsNullOrWhiteSpace(planetArchetypeId))
        {
            switch (planetArchetypeId)
            {
                case "planet.lava_world":
                    return LavaWorldTheme;
                case "planet.ocean_world":
                    return OceanWorldTheme;
                case "planet.crystal_world":
                    return CrystalWorldTheme;
                case "planet.bio_alien_world":
                    return BioAlienWorldTheme;
                case "planet.gas_giant":
                    return GasGiantTheme;
                case "planet.ringed_ice_giant":
                    return RingedIceGiantTheme;
                case "planet.ice_moon":
                    return IceMoonTheme;
                case "planet.volcanic_moon":
                    return VolcanicMoonTheme;
                case "planet.basalt_moon":
                    return BasaltMoonTheme;
                case "planet.desert_moon":
                    return DesertMoonTheme;
                case "planet.cryo_world":
                    return CryoWorldTheme;
                case "planet.ice_world":
                    return LegacyIceWorldTheme;
                case "planet.volcanic_toxic":
                    return VenusTheme;
                case "planet.mars":
                    return MarsTheme;
                case "planet.arid_mars":
                    return MarsTheme with { Archetype = PlanetVisualArchetype.AridFrontier };
                case "planet.lunar_moon":
                    return LunaTheme;
                case "planet.earth_like":
                    return EarthTheme;
            }
        }

        return (bodyKind, planetKind) switch
        {
            (PlanetBodyKind.Moon, PlanetKind.IceWorld) => IceMoonTheme,
            (PlanetBodyKind.Moon, PlanetKind.VolcanicToxic) => VolcanicMoonTheme,
            (PlanetBodyKind.Moon, _) => LunaTheme,
            (PlanetBodyKind.GasGiant, PlanetKind.IceWorld) => RingedIceGiantTheme,
            (PlanetBodyKind.GasGiant, _) => GasGiantTheme,
            (PlanetBodyKind.IceWorld, _) => LegacyIceWorldTheme,
            (PlanetBodyKind.Volcanic, _) => LavaWorldTheme,
            (PlanetBodyKind.DesertWorld, PlanetKind.Mars) => MarsTheme,
            (PlanetBodyKind.DesertWorld, _) => MarsTheme with { Archetype = PlanetVisualArchetype.AridFrontier },
            (PlanetBodyKind.Barren, _) => MercuryTheme with { Archetype = PlanetVisualArchetype.BarrenRock },
            _ => EarthTheme,
        };
    }
}
