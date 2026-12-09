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
    public required bool UseGalacticHyperlanes { get; init; }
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

        // OrganicAtlas (Art-Bible 1a/1b palette): deep ocean, calm turquoise shallow coast,
        // natural earthy greens, golden dunes, lush rainforests, frosty poles & glowing volcanoes.
        return kind switch
        {
            TerrainKind.Ocean => (
                0.065f,
                0.02f,
                Color.FromHtml("#0B2C5C"),
                Color.FromHtml("#082248"),
                Color.FromHtml("#061834")),
            TerrainKind.Coast => (
                0.065f,
                0.02f,
                Color.FromHtml("#124E7D"),
                Color.FromHtml("#0D3E66"),
                Color.FromHtml("#092C4A")),
            TerrainKind.CoralReef => (
                0.065f,
                0.02f,
                Color.FromHtml("#1A7D8C"),
                Color.FromHtml("#136470"),
                Color.FromHtml("#0D4852")),
            TerrainKind.Plains => (
                0.25f,
                0.04f,
                Color.FromHtml("#7CA044"),
                Color.FromHtml("#658435"),
                Color.FromHtml("#705434")),
            TerrainKind.Desert => (
                0.24f,
                0.04f,
                Color.FromHtml("#DFC06C"),
                Color.FromHtml("#C4A350"),
                Color.FromHtml("#8F6E36")),
            TerrainKind.DesertDunes => (
                0.28f,
                0.05f,
                Color.FromHtml("#E8C874"),
                Color.FromHtml("#CBA852"),
                Color.FromHtml("#946F34")),
            TerrainKind.Oasis => (
                0.24f,
                0.04f,
                Color.FromHtml("#D8BC6B"),
                Color.FromHtml("#BB9D4E"),
                Color.FromHtml("#876734")),
            TerrainKind.Forest => (
                0.27f,
                0.05f,
                Color.FromHtml("#3B7A2C"),
                Color.FromHtml("#2E6222"),
                Color.FromHtml("#5E442A")),
            TerrainKind.Jungle => (
                0.28f,
                0.05f,
                Color.FromHtml("#247D3E"),
                Color.FromHtml("#1C6331"),
                Color.FromHtml("#4D3721")),
            TerrainKind.Marsh => (
                0.21f,
                0.03f,
                Color.FromHtml("#4B7C52"),
                Color.FromHtml("#3B6642"),
                Color.FromHtml("#3B4B39")),
            TerrainKind.Hills => (
                0.34f,
                0.05f,
                Color.FromHtml("#6B8C3D"),
                Color.FromHtml("#567230"),
                Color.FromHtml("#635038")),
            TerrainKind.Mountain => (
                0.29f,
                0.05f,
                Color.FromHtml("#64704A"),
                Color.FromHtml("#515B3B"),
                Color.FromHtml("#544634")),
            TerrainKind.Volcano => (
                0.30f,
                0.05f,
                Color.FromHtml("#574943"),
                Color.FromHtml("#423632"),
                Color.FromHtml("#302622")),
            TerrainKind.Tundra => (
                0.25f,
                0.04f,
                Color.FromHtml("#92A89C"),
                Color.FromHtml("#768B80"),
                Color.FromHtml("#58615D")),
            TerrainKind.Snow => (
                0.27f,
                0.04f,
                Color.FromHtml("#E2ECF4"),
                Color.FromHtml("#C2D5E3"),
                Color.FromHtml("#90A6BA")),
            TerrainKind.Glacier => (
                0.30f,
                0.05f,
                Color.FromHtml("#A2D8EE"),
                Color.FromHtml("#74C0E0"),
                Color.FromHtml("#5093B5")),
            _ => (
                0.25f,
                0.04f,
                Color.FromHtml("#4E8A36"),
                Color.FromHtml("#3E702B"),
                Color.FromHtml("#6B4C30")),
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

        SunLightColor = Color.FromHtml("#FFF4DD"),
        SunLightEnergy = 0.92f,
        SunRotationDegrees = new Vector3(-48.0f, 36.0f, 0.0f),
        FillLightColor = Color.FromHtml("#8CC4FA"),
        FillLightEnergy = 0.34f,
        AmbientColorPlanet = new Color(0.28f, 0.38f, 0.52f),
        AmbientEnergyPlanet = 0.45f,
        AmbientColorSpace = new Color(0.10f, 0.11f, 0.22f),
        AmbientEnergySpace = 0.34f,
        PlanetBackgroundColor = new Color(0.032f, 0.088f, 0.220f),
        SpaceBackgroundColor = Color.FromHtml("#02040C"),
        TonemapExposure = 0.86f,
        AdjustmentBrightness = 0.99f,
        AdjustmentContrast = 1.07f,
        AdjustmentSaturation = 1.04f,
        GlowIntensity = 0.36f,
        GlowBloom = 0.06f,
        GlowHdrThreshold = 1.28f,

        UseOrganicPlanetTerrain = true,
        UseVolumetricCloudCanopy = true,
        BorderGlowEnergy = 1.45f,
        CoastGlowEmissionEnergy = 0.16f,
        CoastGlowInnerColor = new Color(0.14f, 0.62f, 0.72f, 0.55f),
        CoastGlowOuterColor = new Color(0.04f, 0.40f, 0.76f, 0.0f),
        CoastFoamColor = Color.FromHtml("#E6F4F7"),
        BeachSandTopColor = Color.FromHtml("#D4B86A"),
        BeachSandSlopeColor = Color.FromHtml("#B8984C"),
        CloudSunlitColor = Color.FromHtml("#EBF2FA"),
        CloudMidColor = Color.FromHtml("#CBD9EA"),
        CloudShadowColor = Color.FromHtml("#98AEC8"),

        UseDetailedCelestialBodies = true,
        UseGalacticHyperlanes = true,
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
        CityMeadowTop = Color.FromHtml("#448232"),
        CityMeadowBevel = Color.FromHtml("#356827"),
        CityMeadowSkirt = Color.FromHtml("#5B4028"),
        CityApronTop = Color.FromHtml("#152334"),
        CityApronBevel = Color.FromHtml("#0F1A28"),
        CityApronSkirt = Color.FromHtml("#09111B"),
        CityWindowEmissionEnergy = 1.85f,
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
