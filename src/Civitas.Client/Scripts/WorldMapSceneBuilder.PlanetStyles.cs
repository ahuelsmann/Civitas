using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    private PlanetBodyKind GetActivePlanetBodyKind() =>
        Campaign.Universe
            .FindPlanetBySeed(Campaign.ActivePlanetDescriptor.PlanetSeed)?.BodyKind
        ?? PlanetBodyKind.Terrestrial;

    private (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(TerrainKind kind, TerrainVariant variant = default)
    {
        (float height, float bevel, Color top, Color bevelCol, Color skirt) = _visualSkin.GetTerrainStyle(kind);
        PlanetBodyKind bodyKind = GetActivePlanetBodyKind();
        if (bodyKind == PlanetBodyKind.Moon)
        {
            return kind switch
            {
                TerrainKind.DesertDunes => (
                    height,
                    bevel,
                    Color.FromHtml("#4B5563"),
                    Color.FromHtml("#3B4452"),
                    Color.FromHtml("#2D3440")),
                TerrainKind.Hills => (
                    height,
                    bevel,
                    Color.FromHtml("#B4BCC8"),
                    Color.FromHtml("#9CA3AF"),
                    Color.FromHtml("#6B7280")),
                TerrainKind.Mountain => (
                    0.34f,
                    0.05f,
                    Color.FromHtml("#C4CBD6"),
                    Color.FromHtml("#9CA3AF"),
                    Color.FromHtml("#4B5563")),
                TerrainKind.Desert when (variant.Index & 1) == 1 => (
                    height,
                    bevel,
                    Color.FromHtml("#4B5563"),
                    Color.FromHtml("#3B4452"),
                    Color.FromHtml("#2D3440")),
                _ => (
                    height,
                    bevel,
                    Color.FromHtml("#9CA3AF"),
                    Color.FromHtml("#838C99"),
                    Color.FromHtml("#5B6370")),
            };
        }

        if (bodyKind != PlanetBodyKind.DesertWorld)
        {
            return (height, bevel, top, bevelCol, skirt);
        }

        return kind switch
        {
            TerrainKind.Desert => (
                height,
                bevel,
                Color.FromHtml("#C9683B"),
                Color.FromHtml("#A84E29"),
                Color.FromHtml("#78341A")),
            TerrainKind.DesertDunes => (
                height,
                bevel,
                Color.FromHtml("#DA7944"),
                Color.FromHtml("#B55A2C"),
                Color.FromHtml("#803A1B")),
            TerrainKind.Hills => (
                height,
                bevel,
                Color.FromHtml("#9C4A2F"),
                Color.FromHtml("#7C3823"),
                Color.FromHtml("#5A2718")),
            TerrainKind.Mountain => (
                height,
                bevel,
                Color.FromHtml("#773A2D"),
                Color.FromHtml("#5C2A21"),
                Color.FromHtml("#421D16")),
            TerrainKind.Volcano => (
                height,
                bevel,
                Color.FromHtml("#5A2B24"),
                Color.FromHtml("#431F1A"),
                Color.FromHtml("#2F1511")),
            TerrainKind.Snow => (
                height,
                bevel,
                Color.FromHtml("#EFE8E1"),
                Color.FromHtml("#D6CCC3"),
                Color.FromHtml("#A89B90")),
            TerrainKind.Glacier => (
                height,
                bevel,
                Color.FromHtml("#D6DCE6"),
                Color.FromHtml("#B5C0CE"),
                Color.FromHtml("#8997A8")),
            TerrainKind.Oasis => (
                height,
                bevel,
                Color.FromHtml("#C87E49"),
                Color.FromHtml("#A66335"),
                Color.FromHtml("#754221")),
            TerrainKind.Plains or TerrainKind.Grassland => (
                height,
                bevel,
                Color.FromHtml("#B8663E"),
                Color.FromHtml("#964E2D"),
                Color.FromHtml("#68331B")),
            TerrainKind.Tundra => (
                height,
                bevel,
                Color.FromHtml("#A66248"),
                Color.FromHtml("#854B36"),
                Color.FromHtml("#5C3223")),
            _ => (height, bevel, top, bevelCol, skirt),
        };
    }

    private static Color GetTerrain2DColor(TerrainKind kind, PlanetBodyKind bodyKind)
    {
        if (bodyKind == PlanetBodyKind.Moon)
        {
            return kind switch
            {
                TerrainKind.DesertDunes => Color.FromHtml("#374151"),
                TerrainKind.Hills => Color.FromHtml("#737B88"),
                TerrainKind.Mountain => Color.FromHtml("#9CA3AF"),
                _ => Color.FromHtml("#59616E"),
            };
        }

        if (bodyKind == PlanetBodyKind.DesertWorld)
        {
            return kind switch
            {
                TerrainKind.Desert => Color.FromHtml("#763827"),
                TerrainKind.DesertDunes => Color.FromHtml("#87412B"),
                TerrainKind.Oasis => Color.FromHtml("#6E442F"),
                TerrainKind.Hills => Color.FromHtml("#5C2F25"),
                TerrainKind.Mountain => Color.FromHtml("#442420"),
                TerrainKind.Volcano => Color.FromHtml("#381C1B"),
                TerrainKind.Snow => Color.FromHtml("#BEB2A8"),
                TerrainKind.Glacier => Color.FromHtml("#8D9AA8"),
                TerrainKind.Plains or TerrainKind.Grassland => Color.FromHtml("#693426"),
                TerrainKind.Tundra => Color.FromHtml("#623A30"),
                _ => GetTerrestrial2DColor(kind),
            };
        }

        return GetTerrestrial2DColor(kind);
    }

    private static Color GetTerrestrial2DColor(TerrainKind kind) =>
        kind switch
        {
            TerrainKind.Ocean => Color.FromHtml("#0E253B"),
            TerrainKind.Coast => Color.FromHtml("#163F5B"),
            TerrainKind.CoralReef => Color.FromHtml("#1B5B70"),
            TerrainKind.Plains => Color.FromHtml("#2C4B3B"),
            TerrainKind.Desert => Color.FromHtml("#5C513A"),
            TerrainKind.DesertDunes => Color.FromHtml("#695C41"),
            TerrainKind.Oasis => Color.FromHtml("#4E563E"),
            TerrainKind.Forest => Color.FromHtml("#1B3531"),
            TerrainKind.Jungle => Color.FromHtml("#183C30"),
            TerrainKind.Marsh => Color.FromHtml("#253D42"),
            TerrainKind.Hills => Color.FromHtml("#35483E"),
            TerrainKind.Mountain => Color.FromHtml("#2A343E"),
            TerrainKind.Volcano => Color.FromHtml("#34292B"),
            TerrainKind.Tundra => Color.FromHtml("#3E4F50"),
            TerrainKind.Snow => Color.FromHtml("#A3BAC9"),
            TerrainKind.Glacier => Color.FromHtml("#4E7F9B"),
            _ => Color.FromHtml("#23413B"),
        };
}
