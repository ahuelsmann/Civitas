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
                    0.12f,
                    0.02f,
                    Color.FromHtml("#189AB4"),
                    Color.FromHtml("#137F95"),
                    Color.FromHtml("#0D5D6E")),
                TerrainKind.CoralReef => (
                    0.13f,
                    0.02f,
                    Color.FromHtml("#1BC5CE"),
                    Color.FromHtml("#149DA6"),
                    Color.FromHtml("#0E6E78")),
                TerrainKind.Plains => (
                    0.24f,
                    0.04f,
                    Color.FromHtml("#73B834"),
                    Color.FromHtml("#5D9928"),
                    Color.FromHtml("#70502C")),
                TerrainKind.Desert => (
                    0.23f,
                    0.04f,
                    Color.FromHtml("#DFBF68"),
                    Color.FromHtml("#C4A14C"),
                    Color.FromHtml("#8C6C34")),
                TerrainKind.DesertDunes => (
                    0.28f,
                    0.05f,
                    Color.FromHtml("#EAC96F"),
                    Color.FromHtml("#C9A54A"),
                    Color.FromHtml("#916E32")),
                TerrainKind.Oasis => (
                    0.24f,
                    0.04f,
                    Color.FromHtml("#D8BC6A"),
                    Color.FromHtml("#B89A4B"),
                    Color.FromHtml("#826330")),
                TerrainKind.Forest => (
                    0.28f,
                    0.05f,
                    Color.FromHtml("#2E7D28"),
                    Color.FromHtml("#256620"),
                    Color.FromHtml("#593920")),
                TerrainKind.Jungle => (
                    0.29f,
                    0.05f,
                    Color.FromHtml("#1F8B3E"),
                    Color.FromHtml("#176F30"),
                    Color.FromHtml("#4A331C")),
                TerrainKind.Marsh => (
                    0.20f,
                    0.03f,
                    Color.FromHtml("#4C784E"),
                    Color.FromHtml("#3C623E"),
                    Color.FromHtml("#3B4834")),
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
                TerrainKind.Volcano => (
                    0.36f,
                    0.06f,
                    Color.FromHtml("#4D423E"),
                    Color.FromHtml("#3B322F"),
                    Color.FromHtml("#2B2320")),
                TerrainKind.Tundra => (
                    0.25f,
                    0.04f,
                    Color.FromHtml("#8EA39B"),
                    Color.FromHtml("#73877F"),
                    Color.FromHtml("#525B58")),
                TerrainKind.Snow => (
                    0.26f,
                    0.04f,
                    Color.FromHtml("#DCE9F4"),
                    Color.FromHtml("#BFD3E3"),
                    Color.FromHtml("#8BA3B8")),
                TerrainKind.Glacier => (
                    0.34f,
                    0.06f,
                    Color.FromHtml("#9CDCF5"),
                    Color.FromHtml("#72C2E6"),
                    Color.FromHtml("#4C93B8")),
                _ => (
                    0.24f,
                    0.04f,
                    Color.FromHtml("#47A82E"),
                    Color.FromHtml("#3B8E26"),
                    Color.FromHtml("#6E4728")),
            };
        }

        // OrganicAtlas (Art-Bible 1a/1b palette): deep sapphire ocean, bright turquoise shallow coast,
        // sunlit meadows, wildflower plains, golden dunes, lush rainforests, frosty poles & glowing volcanoes.
        return kind switch
        {
            TerrainKind.Ocean => (
                0.065f,
                0.02f,
                Color.FromHtml("#0A327C"),
                Color.FromHtml("#082864"),
                Color.FromHtml("#061D4A")),
            TerrainKind.Coast => (
                0.065f,
                0.02f,
                Color.FromHtml("#0C5B9E"),
                Color.FromHtml("#094880"),
                Color.FromHtml("#07335E")),
            TerrainKind.CoralReef => (
                0.065f,
                0.02f,
                Color.FromHtml("#14A8B8"),
                Color.FromHtml("#0F8896"),
                Color.FromHtml("#0B636E")),
            TerrainKind.Plains => (
                0.25f,
                0.04f,
                Color.FromHtml("#8BD334"),
                Color.FromHtml("#73B327"),
                Color.FromHtml("#7B5A34")),
            TerrainKind.Desert => (
                0.24f,
                0.04f,
                Color.FromHtml("#E6C66A"),
                Color.FromHtml("#CBA84D"),
                Color.FromHtml("#967236")),
            TerrainKind.DesertDunes => (
                0.28f,
                0.05f,
                Color.FromHtml("#F0CF73"),
                Color.FromHtml("#D2AE4F"),
                Color.FromHtml("#997334")),
            TerrainKind.Oasis => (
                0.24f,
                0.04f,
                Color.FromHtml("#DFC16B"),
                Color.FromHtml("#C2A14E"),
                Color.FromHtml("#8C6B34")),
            TerrainKind.Forest => (
                0.27f,
                0.05f,
                Color.FromHtml("#4BAE1E"),
                Color.FromHtml("#3C8D18"),
                Color.FromHtml("#6E4E2E")),
            TerrainKind.Jungle => (
                0.28f,
                0.05f,
                Color.FromHtml("#229B44"),
                Color.FromHtml("#1A7D36"),
                Color.FromHtml("#553B22")),
            TerrainKind.Marsh => (
                0.21f,
                0.03f,
                Color.FromHtml("#4F8456"),
                Color.FromHtml("#3F6D45"),
                Color.FromHtml("#3D4E3B")),
            TerrainKind.Hills => (
                0.34f,
                0.05f,
                Color.FromHtml("#83BD30"),
                Color.FromHtml("#6C9E25"),
                Color.FromHtml("#6E563A")),
            TerrainKind.Mountain => (
                0.29f,
                0.05f,
                Color.FromHtml("#6E7B4E"),
                Color.FromHtml("#5A6540"),
                Color.FromHtml("#5A4A36")),
            TerrainKind.Volcano => (
                0.30f,
                0.05f,
                Color.FromHtml("#574943"),
                Color.FromHtml("#423632"),
                Color.FromHtml("#302622")),
            TerrainKind.Tundra => (
                0.25f,
                0.04f,
                Color.FromHtml("#9BB3A7"),
                Color.FromHtml("#7D9489"),
                Color.FromHtml("#5C6662")),
            TerrainKind.Snow => (
                0.27f,
                0.04f,
                Color.FromHtml("#E6F1FA"),
                Color.FromHtml("#C7DBE9"),
                Color.FromHtml("#94ACC0")),
            TerrainKind.Glacier => (
                0.30f,
                0.05f,
                Color.FromHtml("#AEE4FA"),
                Color.FromHtml("#7ECAEC"),
                Color.FromHtml("#549BBF")),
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
        AdjustmentSaturation = 1.18f,
        GlowIntensity = 0.36f,
        GlowBloom = 0.06f,
        GlowHdrThreshold = 1.28f,

        UseOrganicPlanetTerrain = true,
        UseVolumetricCloudCanopy = true,
        BorderGlowEnergy = 1.45f,
        CoastGlowEmissionEnergy = 0.18f,
        CoastGlowInnerColor = new Color(0.12f, 0.80f, 0.88f, 0.65f),
        CoastGlowOuterColor = new Color(0.04f, 0.44f, 0.82f, 0.0f),
        CoastFoamColor = Color.FromHtml("#EDF9FC"),
        BeachSandTopColor = Color.FromHtml("#D8BC68"),
        BeachSandSlopeColor = Color.FromHtml("#BF9D4B"),
        CloudSunlitColor = Color.FromHtml("#EBF2FA"),
        CloudMidColor = Color.FromHtml("#CBD9EA"),
        CloudShadowColor = Color.FromHtml("#98AEC8"),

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
        SunLightEnergy = 0.92f,
        SunRotationDegrees = new Vector3(-48.0f, 36.0f, 0.0f),
        FillLightColor = Color.FromHtml("#7BA7D9"),
        FillLightEnergy = 0.22f,
        AmbientColorPlanet = new Color(0.18f, 0.24f, 0.34f),
        AmbientEnergyPlanet = 0.36f,
        AmbientColorSpace = new Color(0.10f, 0.11f, 0.22f),
        AmbientEnergySpace = 0.36f,
        PlanetBackgroundColor = new Color(0.045f, 0.090f, 0.155f),
        SpaceBackgroundColor = Color.FromHtml("#02040C"),
        TonemapExposure = 0.84f,
        AdjustmentBrightness = 0.98f,
        AdjustmentContrast = 1.08f,
        AdjustmentSaturation = 1.16f,
        GlowIntensity = 0.36f,
        GlowBloom = 0.06f,
        GlowHdrThreshold = 1.28f,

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
