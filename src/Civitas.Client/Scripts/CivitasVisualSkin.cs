using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum VisualSkin3DId
{
    OrganicAtlas = 0,
}

/// <summary>
/// Pluggable 3D visual skin profile controlling terrain sculpting, water/coastline shaders,
/// fog canopies, cosmic nebulae, celestial detail, city atmosphere, and ACES lighting across all 4 scales.
/// </summary>
internal sealed record VisualSkin3DProfile
{
    public required VisualSkin3DId Id { get; init; }
    public required string ShortButtonLabel { get; init; }
    public required string DisplayName { get; init; }

    // Lighting & ACES Post-Processing
    public required Color SunLightColor { get; init; }
    public required float SunLightEnergy { get; init; }
    public required Vector3 SunRotationDegrees { get; init; }
    public required Color FillLightColor { get; init; }
    public required float FillLightEnergy { get; init; }
    public required Color AmbientColorPlanet { get; init; }
    public required float AmbientEnergyPlanet { get; init; }
    public required Color AmbientColorSpace { get; init; }
    public required float AmbientEnergySpace { get; init; }
    public required Color PlanetBackgroundColor { get; init; }
    public required Color SpaceBackgroundColor { get; init; }
    public required float TonemapExposure { get; init; }
    public required float TonemapWhite { get; init; }
    public required float TonemapAgxContrast { get; init; }
    public required float AdjustmentBrightness { get; init; }
    public required float AdjustmentContrast { get; init; }
    public required float AdjustmentSaturation { get; init; }
    public required float GlowIntensity { get; init; }
    public required float GlowBloom { get; init; }
    public required float GlowHdrThreshold { get; init; }

    // Scale 1: Planet Features
    public required bool UseOrganicPlanetTerrain { get; init; }
    public required bool UseVolumetricCloudCanopy { get; init; }
    public required float BorderGlowEnergy { get; init; }
    public required float CoastGlowEmissionEnergy { get; init; }
    public required Color CoastGlowInnerColor { get; init; }
    public required Color CoastGlowOuterColor { get; init; }
    public required Color CoastFoamColor { get; init; }
    public required Color BeachSandTopColor { get; init; }
    public required Color BeachSandSlopeColor { get; init; }
    public required Color CloudSunlitColor { get; init; }
    public required Color CloudMidColor { get; init; }
    public required Color CloudShadowColor { get; init; }

    // Scale 2 & 3: StarSystem & Galaxy Features
    public required bool UseDetailedCelestialBodies { get; init; }
    public required int StarSystemStarCount { get; init; }
    public required int GalaxyStarCount { get; init; }
    public required Color SpaceNebulaVoid { get; init; }
    public required Color StarSystemNebulaDeep { get; init; }
    public required Color StarSystemNebulaMid { get; init; }
    public required Color StarSystemNebulaHigh { get; init; }
    public required Color StarSystemNebulaWisp { get; init; }
    public required Color GalaxyNebulaDeep { get; init; }
    public required Color GalaxyNebulaMid { get; init; }
    public required Color GalaxyNebulaHigh { get; init; }
    public required Color GalaxyNebulaWisp { get; init; }

    // Scale 4: City Diorama Features
    public required bool UseRichCityDetails { get; init; }
    public required Color CityMeadowTop { get; init; }
    public required Color CityMeadowBevel { get; init; }
    public required Color CityMeadowSkirt { get; init; }
    public required Color CityApronTop { get; init; }
    public required Color CityApronBevel { get; init; }
    public required Color CityApronSkirt { get; init; }
    public required float CityWindowEmissionEnergy { get; init; }

    // City / Custom Extensibility Hooks
    public Func<TerrainKind, (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt)>? TerrainStyleOverride { get; init; }

    public (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(TerrainKind kind)
    {
        if (TerrainStyleOverride is not null)
        {
            return TerrainStyleOverride(kind);
        }

        // OrganicAtlas: cohesive painterly 4X palette with physically grounded HDR-safe PBR albedos
        // (nautical slate ocean, muted turquoise shallows, sage/olive grasslands, warm sandstone,
        // rich woodland floors, warm slate-granite mountains & soft warm-ivory snow caps).
        return kind switch
        {
            TerrainKind.Ocean => (
                0.065f,
                0.02f,
                Color.FromHtml("#0F3558"),
                Color.FromHtml("#0C2A47"),
                Color.FromHtml("#092138")),
            TerrainKind.Coast => (
                0.065f,
                0.02f,
                Color.FromHtml("#28B8C8"),
                Color.FromHtml("#1F9AA8"),
                Color.FromHtml("#167885")),
            TerrainKind.CoralReef => (
                0.065f,
                0.02f,
                Color.FromHtml("#4AD2DC"),
                Color.FromHtml("#34B6C2"),
                Color.FromHtml("#228E9A")),
            TerrainKind.Plains => (
                0.25f,
                0.04f,
                Color.FromHtml("#4A593B"),
                Color.FromHtml("#3C4830"),
                Color.FromHtml("#3A342B")),
            TerrainKind.Desert => (
                0.24f,
                0.04f,
                Color.FromHtml("#9E8D6C"),
                Color.FromHtml("#87775A"),
                Color.FromHtml("#645640")),
            TerrainKind.DesertDunes => (
                0.28f,
                0.05f,
                Color.FromHtml("#A2916F"),
                Color.FromHtml("#8A7A5C"),
                Color.FromHtml("#665842")),
            TerrainKind.Oasis => (
                0.24f,
                0.04f,
                Color.FromHtml("#64704E"),
                Color.FromHtml("#525D40"),
                Color.FromHtml("#443D32")),
            TerrainKind.Forest => (
                0.27f,
                0.05f,
                Color.FromHtml("#2E3A28"),
                Color.FromHtml("#242E20"),
                Color.FromHtml("#332B21")),
            TerrainKind.Jungle => (
                0.28f,
                0.05f,
                Color.FromHtml("#2B402D"),
                Color.FromHtml("#213223"),
                Color.FromHtml("#2E261E")),
            TerrainKind.Marsh => (
                0.21f,
                0.03f,
                Color.FromHtml("#354537"),
                Color.FromHtml("#2A372C"),
                Color.FromHtml("#272F29")),
            TerrainKind.Hills => (
                0.34f,
                0.05f,
                Color.FromHtml("#49513B"),
                Color.FromHtml("#3B4230"),
                Color.FromHtml("#3E3A33")),
            TerrainKind.Mountain => (
                0.29f,
                0.05f,
                Color.FromHtml("#565B5E"),
                Color.FromHtml("#454A4D"),
                Color.FromHtml("#35393C")),
            TerrainKind.Volcano => (
                0.30f,
                0.05f,
                Color.FromHtml("#423B38"),
                Color.FromHtml("#332D2B"),
                Color.FromHtml("#24201E")),
            TerrainKind.Tundra => (
                0.25f,
                0.04f,
                Color.FromHtml("#566158"),
                Color.FromHtml("#465048"),
                Color.FromHtml("#39403A")),
            TerrainKind.Snow => (
                0.27f,
                0.04f,
                Color.FromHtml("#B8C0C8"),
                Color.FromHtml("#9FA8B2"),
                Color.FromHtml("#7C848E")),
            TerrainKind.Glacier => (
                0.30f,
                0.05f,
                Color.FromHtml("#708B9A"),
                Color.FromHtml("#5A7483"),
                Color.FromHtml("#445B68")),
            _ => (
                0.25f,
                0.04f,
                Color.FromHtml("#3D4E35"),
                Color.FromHtml("#303F2A"),
                Color.FromHtml("#383228")),
        };
    }
}

internal static class CivitasVisualSkinCatalog
{
    public static VisualSkin3DProfile OrganicAtlas { get; } = new()
    {
        Id = VisualSkin3DId.OrganicAtlas,
        ShortButtonLabel = "Skin: Organic",
        DisplayName = "Organic Atlas (1a/1b)",

        SunLightColor = Color.FromHtml("#B8CBE0"),
        SunLightEnergy = 1.14f,
        SunRotationDegrees = new Vector3(-24.0f, 44.0f, 0.0f),
        FillLightColor = Color.FromHtml("#4E6278"),
        FillLightEnergy = 0.34f,
        AmbientColorPlanet = Color.FromHtml("#4E6278"),
        AmbientEnergyPlanet = 0.36f,
        AmbientColorSpace = new Color(0.10f, 0.11f, 0.22f),
        AmbientEnergySpace = 0.34f,
        PlanetBackgroundColor = Color.FromHtml("#182433"),
        SpaceBackgroundColor = Color.FromHtml("#090B14"),
        TonemapExposure = 1.02f,
        TonemapWhite = 6.20f,
        TonemapAgxContrast = 1.22f,
        AdjustmentBrightness = 1.00f,
        AdjustmentContrast = 1.10f,
        AdjustmentSaturation = 0.94f,
        GlowIntensity = 0.36f,
        GlowBloom = 0.07f,
        GlowHdrThreshold = 1.04f,

        UseOrganicPlanetTerrain = true,
        UseVolumetricCloudCanopy = true,
        BorderGlowEnergy = 0.95f,
        CoastGlowEmissionEnergy = 0.05f,
        CoastGlowInnerColor = new Color(0.18f, 0.56f, 0.64f, 0.72f),
        CoastGlowOuterColor = new Color(0.08f, 0.24f, 0.38f, 0.0f),
        CoastFoamColor = Color.FromHtml("#CFD9E2"),
        BeachSandTopColor = Color.FromHtml("#8C826E"),
        BeachSandSlopeColor = Color.FromHtml("#6E6554"),
        CloudSunlitColor = Color.FromHtml("#B8C6D4"),
        CloudMidColor = Color.FromHtml("#8C9CAE"),
        CloudShadowColor = Color.FromHtml("#5B6A7D"),

        UseDetailedCelestialBodies = true,
        StarSystemStarCount = 2800,
        GalaxyStarCount = 4000,
        SpaceNebulaVoid = Color.FromHtml("#04030D"),
        StarSystemNebulaDeep = Color.FromHtml("#110824"),
        StarSystemNebulaMid = Color.FromHtml("#1F0E3D"),
        StarSystemNebulaHigh = Color.FromHtml("#3B1A6E"),
        StarSystemNebulaWisp = Color.FromHtml("#5B2A9E"),
        GalaxyNebulaDeep = Color.FromHtml("#110824"),
        GalaxyNebulaMid = Color.FromHtml("#1F0E3D"),
        GalaxyNebulaHigh = Color.FromHtml("#3B1A6E"),
        GalaxyNebulaWisp = Color.FromHtml("#5B2A9E"),

        UseRichCityDetails = true,
        CityMeadowTop = Color.FromHtml("#5E7F45"),
        CityMeadowBevel = Color.FromHtml("#4C6838"),
        CityMeadowSkirt = Color.FromHtml("#544633"),
        CityApronTop = Color.FromHtml("#182636"),
        CityApronBevel = Color.FromHtml("#111C28"),
        CityApronSkirt = Color.FromHtml("#0E1721"),
        CityWindowEmissionEnergy = 1.65f,
    };

    public static VisualSkin3DProfile GetProfile(VisualSkin3DId id)
    {
        if (!Enum.IsDefined(id))
        {
            throw new ArgumentOutOfRangeException(nameof(id), id, "VisualSkin3DId must be a defined enum value.");
        }

        return id switch
        {
            VisualSkin3DId.OrganicAtlas => OrganicAtlas,
            _ => throw new ArgumentOutOfRangeException(nameof(id), id, "Unsupported VisualSkin3DId."),
        };
    }
}
