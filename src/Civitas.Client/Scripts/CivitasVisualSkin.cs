using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal enum VisualSkin3DId
{
    OrganicAtlas = 0,
    TactileDiorama = 1,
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

    public (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(TerrainKind kind)
    {
        if (!UseOrganicPlanetTerrain)
        {
            return kind switch
            {
                TerrainKind.Ocean => (
                    0.06f,
                    0.02f,
                    Color.FromHtml("#0E4D82"),
                    Color.FromHtml("#0B3E6A"),
                    Color.FromHtml("#082E50")),
                TerrainKind.Coast => (
                    0.13f,
                    0.02f,
                    Color.FromHtml("#189AB4"),
                    Color.FromHtml("#137F95"),
                    Color.FromHtml("#0D5D6E")),
                TerrainKind.Forest => (
                    0.28f,
                    0.05f,
                    Color.FromHtml("#2E7D28"),
                    Color.FromHtml("#256620"),
                    Color.FromHtml("#593920")),
                TerrainKind.Hills => (
                    0.32f,
                    0.05f,
                    Color.FromHtml("#7A8A45"),
                    Color.FromHtml("#647237"),
                    Color.FromHtml("#5C4A38")),
                TerrainKind.Mountain => (
                    0.38f,
                    0.06f,
                    Color.FromHtml("#525B66"),
                    Color.FromHtml("#434B54"),
                    Color.FromHtml("#343B42")),
                _ => (
                    0.24f,
                    0.04f,
                    Color.FromHtml("#47A82E"),
                    Color.FromHtml("#3B8E26"),
                    Color.FromHtml("#6E4728")),
            };
        }

        // OrganicAtlas (Art-Bible 1a/1b palette): deep sapphire ocean, bright turquoise shallow coast,
        // sunlit lime-olive meadows, lush forest green, and warm alpine stone.
        return kind switch
        {
            TerrainKind.Ocean => (
                0.06f,
                0.02f,
                Color.FromHtml("#0A327C"),
                Color.FromHtml("#082864"),
                Color.FromHtml("#061D4A")),
            TerrainKind.Coast => (
                0.07f,
                0.02f,
                Color.FromHtml("#0C3E94"),
                Color.FromHtml("#093178"),
                Color.FromHtml("#07245A")),
            TerrainKind.Forest => (
                0.27f,
                0.05f,
                Color.FromHtml("#4BAE1E"),
                Color.FromHtml("#3C8D18"),
                Color.FromHtml("#6E4E2E")),
            TerrainKind.Hills => (
                0.34f,
                0.05f,
                Color.FromHtml("#83BD30"),
                Color.FromHtml("#6C9E25"),
                Color.FromHtml("#6E563A")),
            TerrainKind.Mountain => (
                0.27f,
                0.05f,
                Color.FromHtml("#5AA824"),
                Color.FromHtml("#488B1C"),
                Color.FromHtml("#6A4B2E")),
            _ => (
                0.25f,
                0.04f,
                Color.FromHtml("#6BC91B"),
                Color.FromHtml("#58AD14"),
                Color.FromHtml("#7D5632")),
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

        SunLightColor = Color.FromHtml("#FFF5DF"),
        SunLightEnergy = 1.16f,
        SunRotationDegrees = new Vector3(-48.0f, 36.0f, 0.0f),
        FillLightColor = Color.FromHtml("#82B8F0"),
        FillLightEnergy = 0.34f,
        AmbientColorPlanet = new Color(0.24f, 0.33f, 0.46f),
        AmbientEnergyPlanet = 0.50f,
        AmbientColorSpace = new Color(0.10f, 0.11f, 0.22f),
        AmbientEnergySpace = 0.34f,
        PlanetBackgroundColor = new Color(0.032f, 0.088f, 0.220f),
        SpaceBackgroundColor = Color.FromHtml("#02040C"),
        TonemapExposure = 0.95f,
        AdjustmentBrightness = 1.03f,
        AdjustmentContrast = 1.08f,
        AdjustmentSaturation = 1.22f,
        GlowIntensity = 0.62f,
        GlowBloom = 0.14f,
        GlowHdrThreshold = 1.05f,

        UseOrganicPlanetTerrain = true,
        UseVolumetricCloudCanopy = true,
        BorderGlowEnergy = 2.05f,
        CoastGlowEmissionEnergy = 1.15f,
        CoastGlowInnerColor = new Color(0.14f, 0.94f, 0.98f, 0.92f),
        CoastGlowOuterColor = new Color(0.04f, 0.48f, 0.86f, 0.0f),
        CoastFoamColor = Color.FromHtml("#F4FFFF"),
        BeachSandTopColor = Color.FromHtml("#DFC573"),
        BeachSandSlopeColor = Color.FromHtml("#C8A754"),
        CloudSunlitColor = Color.FromHtml("#FFFFFF"),
        CloudMidColor = Color.FromHtml("#E2ECF8"),
        CloudShadowColor = Color.FromHtml("#B3C4DC"),

        UseDetailedCelestialBodies = true,
        UseGalacticHyperlanes = true,
        StarSystemStarCount = 1350,
        GalaxyStarCount = 1650,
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
        CityMeadowTop = Color.FromHtml("#52AF2A"),
        CityMeadowBevel = Color.FromHtml("#3F8D20"),
        CityMeadowSkirt = Color.FromHtml("#5B4028"),
        CityApronTop = Color.FromHtml("#152334"),
        CityApronBevel = Color.FromHtml("#0F1A28"),
        CityApronSkirt = Color.FromHtml("#09111B"),
        CityWindowEmissionEnergy = 1.85f,
    };

    public static VisualSkin3DProfile TactileDiorama { get; } = new()
    {
        Id = VisualSkin3DId.TactileDiorama,
        ShortButtonLabel = "Skin: Diorama",
        DisplayName = "Tactile Diorama",

        SunLightColor = Color.FromHtml("#FFF2DC"),
        SunLightEnergy = 1.05f,
        SunRotationDegrees = new Vector3(-48.0f, 36.0f, 0.0f),
        FillLightColor = Color.FromHtml("#7BA7D9"),
        FillLightEnergy = 0.26f,
        AmbientColorPlanet = new Color(0.18f, 0.24f, 0.34f),
        AmbientEnergyPlanet = 0.45f,
        AmbientColorSpace = new Color(0.10f, 0.11f, 0.22f),
        AmbientEnergySpace = 0.36f,
        PlanetBackgroundColor = new Color(0.045f, 0.090f, 0.155f),
        SpaceBackgroundColor = Color.FromHtml("#02040C"),
        TonemapExposure = 0.90f,
        AdjustmentBrightness = 1.02f,
        AdjustmentContrast = 1.08f,
        AdjustmentSaturation = 1.18f,
        GlowIntensity = 0.50f,
        GlowBloom = 0.08f,
        GlowHdrThreshold = 1.15f,

        UseOrganicPlanetTerrain = false,
        UseVolumetricCloudCanopy = false,
        BorderGlowEnergy = 1.60f,
        CoastGlowEmissionEnergy = 0.0f,
        CoastGlowInnerColor = Color.FromHtml("#96E6F2"),
        CoastGlowOuterColor = Color.FromHtml("#189AB4"),
        CoastFoamColor = Color.FromHtml("#96E6F2"),
        BeachSandTopColor = Color.FromHtml("#C8B470"),
        BeachSandSlopeColor = Color.FromHtml("#9E8B52"),
        CloudSunlitColor = Color.FromHtml("#EDF3FA"),
        CloudMidColor = Color.FromHtml("#D6E3F2"),
        CloudShadowColor = Color.FromHtml("#BACBE0"),

        UseDetailedCelestialBodies = false,
        UseGalacticHyperlanes = false,
        StarSystemStarCount = 920,
        GalaxyStarCount = 1080,
        SpaceNebulaVoid = Color.FromHtml("#04030D"),
        StarSystemNebulaDeep = Color.FromHtml("#110824"),
        StarSystemNebulaMid = Color.FromHtml("#1B0D36"),
        StarSystemNebulaHigh = Color.FromHtml("#331861"),
        StarSystemNebulaWisp = Color.FromHtml("#4E248C"),
        GalaxyNebulaDeep = Color.FromHtml("#110824"),
        GalaxyNebulaMid = Color.FromHtml("#1B0D36"),
        GalaxyNebulaHigh = Color.FromHtml("#331861"),
        GalaxyNebulaWisp = Color.FromHtml("#4E248C"),

        UseRichCityDetails = false,
        CityMeadowTop = Color.FromHtml("#3C8D3A"),
        CityMeadowBevel = Color.FromHtml("#2F722D"),
        CityMeadowSkirt = Color.FromHtml("#4B3624"),
        CityApronTop = Color.FromHtml("#1B2836"),
        CityApronBevel = Color.FromHtml("#131D28"),
        CityApronSkirt = Color.FromHtml("#0D141C"),
        CityWindowEmissionEnergy = 1.55f,
    };

    public static VisualSkin3DProfile GetProfile(VisualSkin3DId id) => id switch
    {
        VisualSkin3DId.TactileDiorama => TactileDiorama,
        _ => OrganicAtlas,
    };

    public static VisualSkin3DId Toggle(VisualSkin3DId id) => id == VisualSkin3DId.OrganicAtlas
        ? VisualSkin3DId.TactileDiorama
        : VisualSkin3DId.OrganicAtlas;
}
