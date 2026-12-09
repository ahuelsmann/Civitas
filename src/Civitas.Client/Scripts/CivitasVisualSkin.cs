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

        // OrganicAtlas: cohesive painterly 4X palette with physically grounded HDR-safe PBR albedos
        // (nautical slate ocean, muted turquoise shallows, sage/olive grasslands, warm sandstone,
        // rich woodland floors, warm slate-granite mountains & soft warm-ivory snow caps).
        return kind switch
        {
            TerrainKind.Ocean => (
                0.065f,
                0.02f,
                Color.FromHtml("#183B57"),
                Color.FromHtml("#122E45"),
                Color.FromHtml("#0E2335")),
            TerrainKind.Coast => (
                0.065f,
                0.02f,
                Color.FromHtml("#28677B"),
                Color.FromHtml("#1F5263"),
                Color.FromHtml("#173E4B")),
            TerrainKind.CoralReef => (
                0.065f,
                0.02f,
                Color.FromHtml("#347D84"),
                Color.FromHtml("#29656B"),
                Color.FromHtml("#1E4C51")),
            TerrainKind.Plains => (
                0.25f,
                0.04f,
                Color.FromHtml("#889456"),
                Color.FromHtml("#707A45"),
                Color.FromHtml("#5D4D38")),
            TerrainKind.Desert => (
                0.24f,
                0.04f,
                Color.FromHtml("#C5AF88"),
                Color.FromHtml("#AC9771"),
                Color.FromHtml("#7E694B")),
            TerrainKind.DesertDunes => (
                0.28f,
                0.05f,
                Color.FromHtml("#C5B088"),
                Color.FromHtml("#AC9771"),
                Color.FromHtml("#806B4D")),
            TerrainKind.Oasis => (
                0.24f,
                0.04f,
                Color.FromHtml("#C4AE86"),
                Color.FromHtml("#A9936D"),
                Color.FromHtml("#796547")),
            TerrainKind.Forest => (
                0.27f,
                0.05f,
                Color.FromHtml("#4C6D41"),
                Color.FromHtml("#3D5834"),
                Color.FromHtml("#50412E")),
            TerrainKind.Jungle => (
                0.28f,
                0.05f,
                Color.FromHtml("#3F6642"),
                Color.FromHtml("#315134"),
                Color.FromHtml("#463827")),
            TerrainKind.Marsh => (
                0.21f,
                0.03f,
                Color.FromHtml("#526E54"),
                Color.FromHtml("#415843"),
                Color.FromHtml("#39453A")),
            TerrainKind.Hills => (
                0.34f,
                0.05f,
                Color.FromHtml("#6E7D55"),
                Color.FromHtml("#5A6644"),
                Color.FromHtml("#564E40")),
            TerrainKind.Mountain => (
                0.29f,
                0.05f,
                Color.FromHtml("#6E747D"),
                Color.FromHtml("#5C626B"),
                Color.FromHtml("#484D54")),
            TerrainKind.Volcano => (
                0.30f,
                0.05f,
                Color.FromHtml("#534945"),
                Color.FromHtml("#403835"),
                Color.FromHtml("#2E2826")),
            TerrainKind.Tundra => (
                0.25f,
                0.04f,
                Color.FromHtml("#829184"),
                Color.FromHtml("#6C7A6F"),
                Color.FromHtml("#545D56")),
            TerrainKind.Snow => (
                0.27f,
                0.04f,
                Color.FromHtml("#BDC1C5"),
                Color.FromHtml("#A8ADB5"),
                Color.FromHtml("#838A94")),
            TerrainKind.Glacier => (
                0.30f,
                0.05f,
                Color.FromHtml("#96B5C4"),
                Color.FromHtml("#7898A8"),
                Color.FromHtml("#587888")),
            _ => (
                0.25f,
                0.04f,
                Color.FromHtml("#749352"),
                Color.FromHtml("#5F7942"),
                Color.FromHtml("#564836")),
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

        SunLightColor = Color.FromHtml("#FFE8CA"),
        SunLightEnergy = 1.08f,
        SunRotationDegrees = new Vector3(-42.0f, 34.0f, 0.0f),
        FillLightColor = Color.FromHtml("#8EB4D9"),
        FillLightEnergy = 0.34f,
        AmbientColorPlanet = new Color(0.28f, 0.35f, 0.43f),
        AmbientEnergyPlanet = 0.42f,
        AmbientColorSpace = new Color(0.10f, 0.11f, 0.22f),
        AmbientEnergySpace = 0.34f,
        PlanetBackgroundColor = Color.FromHtml("#12263A"),
        SpaceBackgroundColor = Color.FromHtml("#090B14"),
        TonemapExposure = 1.00f,
        TonemapWhite = 6.50f,
        TonemapAgxContrast = 1.18f,
        AdjustmentBrightness = 1.00f,
        AdjustmentContrast = 1.05f,
        AdjustmentSaturation = 0.98f,
        GlowIntensity = 0.28f,
        GlowBloom = 0.04f,
        GlowHdrThreshold = 1.18f,

        UseOrganicPlanetTerrain = true,
        UseVolumetricCloudCanopy = true,
        BorderGlowEnergy = 1.35f,
        CoastGlowEmissionEnergy = 0.04f,
        CoastGlowInnerColor = new Color(0.20f, 0.52f, 0.58f, 0.55f),
        CoastGlowOuterColor = new Color(0.08f, 0.34f, 0.52f, 0.0f),
        CoastFoamColor = Color.FromHtml("#BFC4C6"),
        BeachSandTopColor = Color.FromHtml("#C5AF86"),
        BeachSandSlopeColor = Color.FromHtml("#AA946E"),
        CloudSunlitColor = Color.FromHtml("#BDC1C5"),
        CloudMidColor = Color.FromHtml("#A6B0BD"),
        CloudShadowColor = Color.FromHtml("#7E8A9A"),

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
