using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Universe;

namespace Civitas.Core.Simulation;

/// <summary>
/// Open-ended catalog mapping <c>(PlanetBodyKind, TerrainKind)</c> and <c>(PlanetKind, TerrainKind)</c>
/// to available <see cref="TerrainVariant"/> counts and descriptive biome labels.
/// Earth initially seeds 4 rich visual variants (<c>0..3</c>) per terrain kind, while Mars, Moon,
/// and exotic worlds can define extended variant sets without changing <see cref="HexField"/> or <see cref="PlanetMap"/>.
/// </summary>
public static class TerrainVariantCatalog
{
    /// <summary>
    /// Default number of variants seeded per terrain kind on Earth-like worlds.
    /// </summary>
    public const int DefaultVariantCount = 4;

    /// <summary>
    /// Returns the number of registered visual variants for <paramref name="bodyKind"/> and <paramref name="terrain"/>.
    /// </summary>
    public static int GetVariantCount(PlanetBodyKind bodyKind, TerrainKind terrain)
    {
        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        return (bodyKind, terrain) switch
        {
            (PlanetBodyKind.DesertWorld, TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Mountain) => 5,
            (PlanetBodyKind.Moon, TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Hills or TerrainKind.Mountain) => 5,
            (PlanetBodyKind.IceWorld, TerrainKind.Glacier or TerrainKind.Snow) => 5,
            _ => DefaultVariantCount,
        };
    }

    /// <summary>
    /// Normalizes <paramref name="variant"/> into the valid range <c>[0, GetVariantCount(bodyKind, terrain))</c>,
    /// ensuring terraformed tiles retain a valid biome-matched variant.
    /// </summary>
    public static TerrainVariant ResolveEffectiveVariant(
        PlanetBodyKind bodyKind,
        TerrainKind terrain,
        TerrainVariant variant)
    {
        int count = GetVariantCount(bodyKind, terrain);
        return variant.Index < count
            ? variant
            : new TerrainVariant(variant.Index % count);
    }

    /// <summary>
    /// Returns the number of registered visual variants for procedural <paramref name="planetKind"/> and <paramref name="terrain"/>.
    /// </summary>
    public static int GetVariantCount(PlanetKind planetKind, TerrainKind terrain)
    {
        if (!Enum.IsDefined(planetKind))
        {
            throw new ArgumentOutOfRangeException(nameof(planetKind), planetKind, "PlanetKind must be a defined enum value.");
        }

        PlanetBodyKind bodyKind = planetKind switch
        {
            PlanetKind.EarthLike => PlanetBodyKind.Terrestrial,
            PlanetKind.AridMars or PlanetKind.Mars => PlanetBodyKind.DesertWorld,
            PlanetKind.IceWorld => PlanetBodyKind.IceWorld,
            _ => PlanetBodyKind.Barren,
        };

        return GetVariantCount(bodyKind, terrain);
    }

    /// <summary>
    /// Returns the descriptive display name for <paramref name="terrain"/> and <paramref name="variant"/>,
    /// tailored to <paramref name="bodyKind"/> (and gracefully formatting extended indices).
    /// </summary>
    public static string GetVariantDisplayName(
        TerrainKind terrain,
        TerrainVariant variant,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        if (TryGetSpecializedBodyVariantName(bodyKind, terrain, variant.Index, out string? specialized))
        {
            return specialized;
        }

        string? standardName = GetTerrestrialName(terrain, variant.Index);
        if (standardName is not null)
        {
            return standardName;
        }

        return string.Create(
            CultureInfo.InvariantCulture,
            $"{terrain.GetDisplayName()} Variant #{variant.Index + 1}");
    }

    private static bool TryGetSpecializedBodyVariantName(
        PlanetBodyKind bodyKind,
        TerrainKind terrain,
        int index,
        out string specialized)
    {
        specialized = (bodyKind, terrain, index) switch
        {
            (PlanetBodyKind.DesertWorld, TerrainKind.Desert, 0) => "Rust Regolith",
            (PlanetBodyKind.DesertWorld, TerrainKind.Desert, 1) => "Basalt Outcrop",
            (PlanetBodyKind.DesertWorld, TerrainKind.Desert, 2) => "Iron Oxide Basin",
            (PlanetBodyKind.DesertWorld, TerrainKind.Desert, 3) => "Canyon Scarp",
            (PlanetBodyKind.DesertWorld, TerrainKind.Desert, 4) => "Valles Rift",
            (PlanetBodyKind.DesertWorld, TerrainKind.Mountain, 4) => "Olympus Caldera",
            (PlanetBodyKind.DesertWorld, TerrainKind.DesertDunes, 4) => "Dark Sand Erg",

            (PlanetBodyKind.Moon, TerrainKind.Desert, 0) => "Lunar Regolith",
            (PlanetBodyKind.Moon, TerrainKind.Desert, 1) => "Impact Basin",
            (PlanetBodyKind.Moon, TerrainKind.Desert, 2) => "Basalt Mare",
            (PlanetBodyKind.Moon, TerrainKind.Desert, 3) => "Ejecta Blanket",
            (PlanetBodyKind.Moon, TerrainKind.Desert, 4) => "Rille Trench",
            (PlanetBodyKind.Moon, TerrainKind.DesertDunes, 4) => "Regolith Drift",
            (PlanetBodyKind.Moon, TerrainKind.Hills, 4) => "Crater Rim",
            (PlanetBodyKind.Moon, TerrainKind.Mountain, 4) => "Central Peak",

            (PlanetBodyKind.IceWorld, TerrainKind.Glacier, 4) => "Cryo-Geyser Ridge",
            (PlanetBodyKind.IceWorld, TerrainKind.Snow, 4) => "Nitrogen Frost",

            _ => string.Empty,
        };

        return specialized.Length > 0;
    }

    private static string? GetTerrestrialName(TerrainKind terrain, int index) =>
        (terrain, index) switch
        {
            (TerrainKind.Ocean, 0) => "Deep Abyss",
            (TerrainKind.Ocean, 1) => "Open Sea",
            (TerrainKind.Ocean, 2) => "Cobalt Swell",
            (TerrainKind.Ocean, 3) => "Azure Currents",

            (TerrainKind.Coast, 0) => "Calm Shallows",
            (TerrainKind.Coast, 1) => "Tidal Cove",
            (TerrainKind.Coast, 2) => "Sandy Shoals",
            (TerrainKind.Coast, 3) => "Seafoam Bay",

            (TerrainKind.CoralReef, 0) => "Atoll Lagoon",
            (TerrainKind.CoralReef, 1) => "Staghorn Reef",
            (TerrainKind.CoralReef, 2) => "Turquoise Shallows",
            (TerrainKind.CoralReef, 3) => "Tidepool Arch",

            (TerrainKind.Grassland, 0) => "Lush Meadow",
            (TerrainKind.Grassland, 1) => "Rolling Pasture",
            (TerrainKind.Grassland, 2) => "Clover Glade",
            (TerrainKind.Grassland, 3) => "Sunlit Turf",

            (TerrainKind.Plains, 0) => "Wildflower Field",
            (TerrainKind.Plains, 1) => "Golden Steppe",
            (TerrainKind.Plains, 2) => "Breezy Prairie",
            (TerrainKind.Plains, 3) => "Amber Savanna",

            (TerrainKind.Forest, 0) => "Dense Pine",
            (TerrainKind.Forest, 1) => "Birch Grove",
            (TerrainKind.Forest, 2) => "Ancient Canopy",
            (TerrainKind.Forest, 3) => "Woodland Clearing",

            (TerrainKind.Jungle, 0) => "Emerald Canopy",
            (TerrainKind.Jungle, 1) => "Rivervine Tropics",
            (TerrainKind.Jungle, 2) => "Orchid Thicket",
            (TerrainKind.Jungle, 3) => "Misty Rainforest",

            (TerrainKind.Marsh, 0) => "Mossy Fen",
            (TerrainKind.Marsh, 1) => "Reed Bayou",
            (TerrainKind.Marsh, 2) => "Sunken Bog",
            (TerrainKind.Marsh, 3) => "Mire Basin",

            (TerrainKind.Hills, 0) => "Grassy Knoll",
            (TerrainKind.Hills, 1) => "Rocky Tor",
            (TerrainKind.Hills, 2) => "Twin Mounds",
            (TerrainKind.Hills, 3) => "Sunlit Ridge",

            (TerrainKind.Mountain, 0) => "Alpine Peak",
            (TerrainKind.Mountain, 1) => "Twin Peaks",
            (TerrainKind.Mountain, 2) => "Craggy Ridge",
            (TerrainKind.Mountain, 3) => "High Mesa",

            (TerrainKind.Desert, 0) => "Sand Flats",
            (TerrainKind.Desert, 1) => "Rock Spires",
            (TerrainKind.Desert, 2) => "Windswept Basin",
            (TerrainKind.Desert, 3) => "Red Sandstone",

            (TerrainKind.DesertDunes, 0) => "Crescent Dunes",
            (TerrainKind.DesertDunes, 1) => "Wind-Carved Erg",
            (TerrainKind.DesertDunes, 2) => "Golden Slipface",
            (TerrainKind.DesertDunes, 3) => "Star Dunes",

            (TerrainKind.Oasis, 0) => "Palm Spring",
            (TerrainKind.Oasis, 1) => "Twin-Palm Well",
            (TerrainKind.Oasis, 2) => "Shaded Lagoon",
            (TerrainKind.Oasis, 3) => "Caravan Oasis",

            (TerrainKind.Tundra, 0) => "Frost Heath",
            (TerrainKind.Tundra, 1) => "Lichen Barrens",
            (TerrainKind.Tundra, 2) => "Permafrost Slope",
            (TerrainKind.Tundra, 3) => "Boreal Taiga",

            (TerrainKind.Snow, 0) => "Powder Drift",
            (TerrainKind.Snow, 1) => "Frost Plain",
            (TerrainKind.Snow, 2) => "Wind-Scoured Snow",
            (TerrainKind.Snow, 3) => "Rime Terrace",

            (TerrainKind.Glacier, 0) => "Ice Spire",
            (TerrainKind.Glacier, 1) => "Crevasse Shelf",
            (TerrainKind.Glacier, 2) => "Sapphire Serac",
            (TerrainKind.Glacier, 3) => "Glacial Shelf",

            (TerrainKind.Volcano, 0) => "Caldera Peak",
            (TerrainKind.Volcano, 1) => "Twin-Vent Cone",
            (TerrainKind.Volcano, 2) => "Basalt Shield",
            (TerrainKind.Volcano, 3) => "Obsidian Spire",

            _ => null,
        };
}
