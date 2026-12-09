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

    private (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(TerrainKind kind)
    {
        (float height, float bevel, Color top, Color bevelCol, Color skirt) = _visualSkin.GetTerrainStyle(kind);
        if (GetActivePlanetBodyKind() != PlanetBodyKind.DesertWorld)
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
        if (bodyKind == PlanetBodyKind.DesertWorld)
        {
            return kind switch
            {
                TerrainKind.Desert => Color.FromHtml("#C9683B"),
                TerrainKind.DesertDunes => Color.FromHtml("#DC7B45"),
                TerrainKind.Oasis => Color.FromHtml("#C8824E"),
                TerrainKind.Hills => Color.FromHtml("#9E4D31"),
                TerrainKind.Mountain => Color.FromHtml("#7C3C2E"),
                TerrainKind.Volcano => Color.FromHtml("#5A2B24"),
                TerrainKind.Snow => Color.FromHtml("#EFE8E1"),
                TerrainKind.Glacier => Color.FromHtml("#D2DAE4"),
                TerrainKind.Plains or TerrainKind.Grassland => Color.FromHtml("#B8673F"),
                TerrainKind.Tundra => Color.FromHtml("#A66248"),
                _ => GetTerrestrial2DColor(kind),
            };
        }

        return GetTerrestrial2DColor(kind);
    }

    private static Color GetTerrestrial2DColor(TerrainKind kind) =>
        kind switch
        {
            TerrainKind.Ocean => Color.FromHtml("#2E6D91"),
            TerrainKind.Coast => Color.FromHtml("#28B8C4"),
            TerrainKind.CoralReef => Color.FromHtml("#2CE0D2"),
            TerrainKind.Plains => Color.FromHtml("#98CB5A"),
            TerrainKind.Desert => Color.FromHtml("#E3C776"),
            TerrainKind.DesertDunes => Color.FromHtml("#EBD07C"),
            TerrainKind.Oasis => Color.FromHtml("#D8C272"),
            TerrainKind.Forest => Color.FromHtml("#5E9468"),
            TerrainKind.Jungle => Color.FromHtml("#2D8A4E"),
            TerrainKind.Marsh => Color.FromHtml("#588164"),
            TerrainKind.Hills => Color.FromHtml("#98996B"),
            TerrainKind.Mountain => Color.FromHtml("#A6987E"),
            TerrainKind.Volcano => Color.FromHtml("#7B5B53"),
            TerrainKind.Tundra => Color.FromHtml("#9EB0A6"),
            TerrainKind.Snow => Color.FromHtml("#DFEBF4"),
            TerrainKind.Glacier => Color.FromHtml("#A2DCF2"),
            _ => Color.FromHtml("#6EA879"),
        };
}
