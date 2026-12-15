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
                    Color.FromHtml("#A6AEBA"),
                    Color.FromHtml("#8E96A3"),
                    Color.FromHtml("#646B76")),
                TerrainKind.Mountain => (
                    0.34f,
                    0.05f,
                    Color.FromHtml("#B5BCC6"),
                    Color.FromHtml("#929AA6"),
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
                Color.FromHtml("#B36846"),
                Color.FromHtml("#955235"),
                Color.FromHtml("#6B3924")),
            TerrainKind.DesertDunes => (
                height,
                bevel,
                Color.FromHtml("#BF744E"),
                Color.FromHtml("#9F5C3B"),
                Color.FromHtml("#714027")),
            TerrainKind.Hills => (
                height,
                bevel,
                Color.FromHtml("#8F4F38"),
                Color.FromHtml("#733D2B"),
                Color.FromHtml("#532B1E")),
            TerrainKind.Mountain => (
                height,
                bevel,
                Color.FromHtml("#744135"),
                Color.FromHtml("#5A3128"),
                Color.FromHtml("#41221C")),
            TerrainKind.Volcano => (
                height,
                bevel,
                Color.FromHtml("#593028"),
                Color.FromHtml("#43231D"),
                Color.FromHtml("#2F1814")),
            TerrainKind.Snow => (
                height,
                bevel,
                Color.FromHtml("#C2BCB5"),
                Color.FromHtml("#ABA49C"),
                Color.FromHtml("#867E76")),
            TerrainKind.Glacier => (
                height,
                bevel,
                Color.FromHtml("#A4ACB8"),
                Color.FromHtml("#8993A1"),
                Color.FromHtml("#687280")),
            TerrainKind.Oasis => (
                height,
                bevel,
                Color.FromHtml("#AF724C"),
                Color.FromHtml("#905B3B"),
                Color.FromHtml("#673F28")),
            TerrainKind.Plains or TerrainKind.Grassland => (
                height,
                bevel,
                Color.FromHtml("#A66141"),
                Color.FromHtml("#874C32"),
                Color.FromHtml("#5F3422")),
            TerrainKind.Tundra => (
                height,
                bevel,
                Color.FromHtml("#965E49"),
                Color.FromHtml("#794938"),
                Color.FromHtml("#543226")),
            _ => (height, bevel, top, bevelCol, skirt),
        };
    }

    private static Color GetTerrain2DColor(TerrainKind kind, PlanetBodyKind bodyKind, string? planetArchetypeId = null)
    {
        if (!string.IsNullOrWhiteSpace(planetArchetypeId))
        {
            Color? exotic2D = planetArchetypeId switch
            {
                "planet.lava_world" => kind.IsWaterTerrain() ? Color.FromHtml("#B8330C") : Color.FromHtml("#332224"),
                "planet.volcanic_moon" => kind.IsWaterTerrain() ? Color.FromHtml("#C4420E") : Color.FromHtml("#8F671B"),
                "planet.ocean_world" => kind.IsWaterTerrain() ? Color.FromHtml("#0D5F8A") : Color.FromHtml("#2E7D54"),
                "planet.crystal_world" => kind is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Volcano ? Color.FromHtml("#6E3A94") : Color.FromHtml("#9E6822"),
                "planet.bio_alien_world" => kind.IsWaterTerrain() ? Color.FromHtml("#0F575E") : Color.FromHtml("#1B7D66"),
                "planet.gas_giant" => Color.FromHtml("#A66024"),
                "planet.ringed_ice_giant" => Color.FromHtml("#2B78A6"),
                "planet.ice_moon" => kind == TerrainKind.Tundra ? Color.FromHtml("#2F709E") : Color.FromHtml("#7EA8C4"),
                "planet.cryo_world" => kind.IsWaterTerrain() ? Color.FromHtml("#154E73") : Color.FromHtml("#7DB0CF"),
                "planet.basalt_moon" => Color.FromHtml("#2D3542"),
                "planet.desert_moon" => Color.FromHtml("#7F4925"),
                _ => null,
            };
            if (exotic2D is { } c)
            {
                return c;
            }
        }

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
            TerrainKind.Ocean => Color.FromHtml("#142D42"),
            TerrainKind.Coast => Color.FromHtml("#1E475B"),
            TerrainKind.CoralReef => Color.FromHtml("#28606A"),
            TerrainKind.Plains => Color.FromHtml("#41543A"),
            TerrainKind.Desert => Color.FromHtml("#6A5D46"),
            TerrainKind.DesertDunes => Color.FromHtml("#73654B"),
            TerrainKind.Oasis => Color.FromHtml("#595A42"),
            TerrainKind.Forest => Color.FromHtml("#263D2E"),
            TerrainKind.Jungle => Color.FromHtml("#213B2B"),
            TerrainKind.Marsh => Color.FromHtml("#2E433A"),
            TerrainKind.Hills => Color.FromHtml("#3C4B3B"),
            TerrainKind.Mountain => Color.FromHtml("#343B43"),
            TerrainKind.Volcano => Color.FromHtml("#382D2B"),
            TerrainKind.Tundra => Color.FromHtml("#44524B"),
            TerrainKind.Snow => Color.FromHtml("#98A4AE"),
            TerrainKind.Glacier => Color.FromHtml("#587F94"),
            _ => Color.FromHtml("#334D38"),
        };
}
