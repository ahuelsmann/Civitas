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
    /// tailored to <paramref name="bodyKind"/> and optional <paramref name="planetArchetypeId"/>
    /// (gracefully formatting extended indices).
    /// </summary>
    public static string GetVariantDisplayName(
        TerrainKind terrain,
        TerrainVariant variant,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial,
        string? planetArchetypeId = null)
    {
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        if (!Enum.IsDefined(bodyKind))
        {
            throw new ArgumentOutOfRangeException(nameof(bodyKind), bodyKind, "PlanetBodyKind must be a defined enum value.");
        }

        if (!string.IsNullOrWhiteSpace(planetArchetypeId) &&
            TryGetExoticArchetypeVariantName(planetArchetypeId, terrain, variant.Index, out string? exoticName))
        {
            return exoticName;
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

    private static readonly Dictionary<(string ArchetypeId, TerrainKind Terrain), string[]> ExoticArchetypeVariantNames = new()
    {
        [("planet.lava_world", TerrainKind.Ocean)] = ["Deep Magma Sea", "Molten Rift", "Pyroclastic Trench", "Caldera Surge"],
        [("planet.volcanic_moon", TerrainKind.Ocean)] = ["Deep Magma Sea", "Molten Rift", "Pyroclastic Trench", "Caldera Surge"],
        [("planet.lava_world", TerrainKind.Coast)] = ["Cooling Magma Crust", "Glowing Shore Rim", "Basalt Lava Shelf", "Ember Tidepool"],
        [("planet.volcanic_moon", TerrainKind.Coast)] = ["Cooling Magma Crust", "Glowing Shore Rim", "Basalt Lava Shelf", "Ember Tidepool"],
        [("planet.lava_world", TerrainKind.Desert)] = ["Obsidian Basalt Flat", "Volcanic Ash Plain", "Charred Scoria Sheet", "Sulfur Fissure"],
        [("planet.lava_world", TerrainKind.DesertDunes)] = ["Obsidian Dune Ridge", "Charred Scoria Drift", "Black Glass Erg", "Cinder Ripples"],
        [("planet.volcanic_moon", TerrainKind.Desert)] = ["Sulfur Caldera Flat", "Obsidian Basalt Crust", "Io Ash Plain", "Pyroclastic Flow", "Volcanic Trench"],
        [("planet.volcanic_moon", TerrainKind.DesertDunes)] = ["Sulfur Scoria Drift", "Volcanic Ash Erg", "Magma Crust Ridge", "Cinder Dunes", "Pumice Crest"],
        [("planet.lava_world", TerrainKind.Hills)] = ["Sulfur Ash Ridge", "Basalt Vent Hills", "Scoria Terraces", "Obsidian Escarpment"],
        [("planet.lava_world", TerrainKind.Mountain)] = ["Sulfur Ash Caldera", "Obsidian Peak", "Basalt Ridge", "Fumarole Spire"],
        [("planet.lava_world", TerrainKind.Volcano)] = ["Magma Caldera", "Twin Magma Vent", "Obsidian Shield", "Pyroclastic Cone"],
        [("planet.volcanic_moon", TerrainKind.Hills)] = ["Sulfur Shield Slope", "Volcanic Crag", "Fumarole Mound", "Basalt Ridge", "Scoria Crater Rim"],
        [("planet.volcanic_moon", TerrainKind.Mountain)] = ["Io Caldera Peak", "Sulfur Spire", "Magma Shield", "Obsidian Massif", "Io Central Peak"],
        [("planet.volcanic_moon", TerrainKind.Volcano)] = ["Active Sulfur Caldera", "Io Magma Vent", "Superheated Shield", "Fissure Cone"],

        [("planet.ocean_world", TerrainKind.Ocean)] = ["Cerulean Abyss", "Pelagic Trench", "Turquoise Swell", "Archipelago Current"],
        [("planet.ocean_world", TerrainKind.Coast)] = ["Coral Shoals", "Archipelago Bay", "Atoll Sandbar", "Tidal Lagoon"],
        [("planet.ocean_world", TerrainKind.CoralReef)] = ["Living Atoll Reef", "Azure Staghorn", "Sunlit Sea Garden", "Emerald Lagoon"],
        [("planet.ocean_world", TerrainKind.Grassland)] = ["Coastal Atoll Meadow", "Sea-Spray Turf", "Island Pasture", "Lagoon Terrace"],
        [("planet.ocean_world", TerrainKind.Jungle)] = ["Monsoon Island Canopy", "Archipelago Rainforest", "Tropical Palm Grove", "Misty Atoll Jungle"],
        [("planet.ocean_world", TerrainKind.Forest)] = ["Maritime Cypress Grove", "Windward Pine Stand", "Coastal Woodland", "Island Canopy"],
        [("planet.ocean_world", TerrainKind.Hills)] = ["Volcanic Island Slope", "Basalt Headland", "Sea-Cliff Ridge", "Archipelago Knolls"],
        [("planet.ocean_world", TerrainKind.Mountain)] = ["Pelagic Island Peak", "Submerged Seamount Crest", "Basalt Crag", "Cloud-Capped Summit"],
        [("planet.ocean_world", TerrainKind.Volcano)] = ["Island Caldera", "Pelagic Shield Cone", "Venting Seamount", "Basalt Archipelago Peak"],
        [("planet.ocean_world", TerrainKind.Marsh)] = ["Tidal Mangrove Mire", "Estuary Fen", "Saltmarsh Lagoon", "Reed Atoll"],
        [("planet.ocean_world", TerrainKind.Snow)] = ["Polar Sea-Ice Sheet", "Frozen Archipelago", "Subpolar Drift", "Rime Island"],
        [("planet.ocean_world", TerrainKind.Glacier)] = ["Polar Ice Shelf", "Blue Sea-Glacier", "Tidal Ice Cliff", "Cryo-Flank"],

        [("planet.cryo_world", TerrainKind.Ocean)] = ["Subglacial Sea", "Cryo-Brine Basin", "Frozen Trench", "Abyssal Ice Shelf"],
        [("planet.cryo_world", TerrainKind.Coast)] = ["Pack Ice Shoals", "Frost Shelf", "Brine Cove", "Glacial Shore"],
        [("planet.cryo_world", TerrainKind.Snow)] = ["Nitrogen Frost Plain", "Rime Drift", "Cryo-Snowfield", "Polar Ice Sheet", "Methane Rime Crust"],
        [("planet.cryo_world", TerrainKind.Glacier)] = ["Sapphire Glacier", "Cryo-Geyser Ridge", "Blue Serac Wall", "Fracture Shelf", "Cryo-Fissure Spire"],
        [("planet.cryo_world", TerrainKind.Tundra)] = ["Permafrost Heath", "Frost Barrens", "Subzero Lichen", "Rime Terrace"],
        [("planet.cryo_world", TerrainKind.Hills)] = ["Frozen Escarpment", "Rime Uplands", "Cryo-Moraine Ridge", "Frost Knolls"],
        [("planet.cryo_world", TerrainKind.Mountain)] = ["Cryogenic Massif", "Rime-Armored Peak", "Glacial Divide", "Subzero Summit"],

        [("planet.crystal_world", TerrainKind.Desert)] = ["Amber Crystal Basin", "Sulfur Salt Flat", "Quartz Silica Plain", "Ochre Mineral Floor", "Crystal Fault Floor"],
        [("planet.crystal_world", TerrainKind.DesertDunes)] = ["Sulfur Crystal Drift", "Amber Glass Dunes", "Ochre Mineral Erg", "Resonant Sand Ridge", "Quartz Dune Crest"],
        [("planet.crystal_world", TerrainKind.Hills)] = ["Amethyst Crystal Spire", "Violet Quartz Ridge", "Mineral Mesa", "Crystalline Escarpment"],
        [("planet.crystal_world", TerrainKind.Mountain)] = ["Towering Amethyst Peak", "Prismatic Massif", "Sulfur Crystal Spire", "Quartz Summit", "Geode Crown Peak"],
        [("planet.crystal_world", TerrainKind.Oasis)] = ["Mineral Brine Pool", "Emerald Geode Spring", "Luminous Salt Pool", "Crystalline Well"],
        [("planet.crystal_world", TerrainKind.Volcano)] = ["Sulfur Geode Vent", "Molten Quartz Caldera", "Amber Magma Spire", "Crystalline Cone"],
        [("planet.crystal_world", TerrainKind.Tundra)] = ["Frosted Sulfur Flat", "Rime-Dusted Saltpan", "Cold Quartz Shelf", "Polar Mineral Steppe"],

        [("planet.bio_alien_world", TerrainKind.Ocean)] = ["Bioluminescent Deep", "Cyan Plankton Sea", "Luminous Abyss", "Teal Drift Current"],
        [("planet.bio_alien_world", TerrainKind.Coast)] = ["Luminous Tide Reef", "Spore-Lit Shallows", "Jade Tidal Cove", "Glowing Lagoon"],
        [("planet.bio_alien_world", TerrainKind.CoralReef)] = ["Glowing Xenoreef", "Cyan Spore Atoll", "Jade Coral Garden", "Luminescent Shoals"],
        [("planet.bio_alien_world", TerrainKind.Jungle)] = ["Bioluminescent Canopy", "Emerald Spore Thicket", "Teal Tendril Tropics", "Luminous Rainforest"],
        [("planet.bio_alien_world", TerrainKind.Forest)] = ["Glowing Xeno-Grove", "Jade Canopy", "Spore-Lit Woods", "Teal Fungal Forest"],
        [("planet.bio_alien_world", TerrainKind.Marsh)] = ["Glowing Spore Mire", "Luminous Bog", "Bioluminescent Fen", "Cyan Mire Basin"],
        [("planet.bio_alien_world", TerrainKind.Oasis)] = ["Spore-Lit Spring", "Luminous Lagoon", "Jade Oasis", "Cyan Grotto"],
        [("planet.bio_alien_world", TerrainKind.Grassland)] = ["Spore-Lichen Meadow", "Teal Xeno-Turf", "Bioluminescent Glade", "Emerald Moss Plain"],
        [("planet.bio_alien_world", TerrainKind.Hills)] = ["Fungal Terrace", "Xenomoss Ridge", "Glowing Tendril Slope", "Jade Uplands"],
        [("planet.bio_alien_world", TerrainKind.Mountain)] = ["Spore-Veiled Massif", "Teal Basalt Peak", "Xenosphere Spire", "Luminous Crag"],

        [("planet.ice_moon", TerrainKind.Snow)] = ["Cryo-Fracture Sheet", "Europa Frost Plain", "Smooth Ice Plate", "Nitrogen Rime"],
        [("planet.ice_moon", TerrainKind.Glacier)] = ["Sapphire Ice Ridge", "Upthrust Ice Block", "Cryo-Serac", "Fractured Ice Shelf"],
        [("planet.ice_moon", TerrainKind.Tundra)] = ["Sapphire Ice Rift", "Cryo-Trench", "Reddish Lineae Band", "Subsurface Brine Crack"],
        [("planet.ice_moon", TerrainKind.Hills)] = ["Cryo-Dome Hills", "Ice Chaos Terrain", "Frost Escarpment", "Europa Ridge", "Cryo-Crater Rim"],

        [("planet.ringed_ice_giant", TerrainKind.Snow)] = ["Cryo-Fracture Sheet", "Methane Ice Shelf", "Frozen Cloud Deck", "Pale Frost Band"],
        [("planet.ringed_ice_giant", TerrainKind.Glacier)] = ["Sapphire Methane Ridge", "Diamond Ice Shelf", "Cryogenic Serac", "Blue Haze Cliff"],
        [("planet.ringed_ice_giant", TerrainKind.Tundra)] = ["Deep Cyan Methane Band", "Cryo-Storm Trough", "Sapphire Jetstream", "Polar Vortex Rim"],
        [("planet.ringed_ice_giant", TerrainKind.Hills)] = ["Methane Anvil Ridge", "Cryo-Cloud Swell", "Cyan Turbulence Bank", "Diamond Hail Bank"],
        [("planet.ringed_ice_giant", TerrainKind.Mountain)] = ["Stratospheric Ice Tower", "Polar Hexagon Crest", "Cryo-Updraft Peak", "Deep Cyan Anvil"],
        [("planet.ringed_ice_giant", TerrainKind.Plains)] = ["Pale Ammonia Shelf", "High Methane Deck", "Laminar Blue Zone", "Stratospheric Belt"],

        [("planet.gas_giant", TerrainKind.Desert)] = ["Zonal Storm Cloud Deck", "Amber Ammonia Band", "Ochre Jetstream", "Warm Belt Floor"],
        [("planet.gas_giant", TerrainKind.Plains)] = ["Cream Cloud Shelf", "Golden Zonal Deck", "High Troposphere Band", "Turbulent Zone"],
        [("planet.gas_giant", TerrainKind.DesertDunes)] = ["Banded Storm Ripples", "Ammonia Shear Wave", "Terracotta Cloud Drift", "Eddy Crest"],
        [("planet.gas_giant", TerrainKind.Hills)] = ["Turbulent Jet Bank", "Ochre Cloud Swell", "Ammonia Wave Crest", "Banded Shear Mound"],
        [("planet.gas_giant", TerrainKind.Mountain)] = ["Anticyclone Updraft", "Towering Storm Anvil", "Supercell Peak", "Great Vortex Rim"],
        [("planet.gas_giant", TerrainKind.Volcano)] = ["Great Red Spot Eye", "Deep Thermal Plume", "Anticyclonic Core", "Storm Upwelling"],

        [("planet.basalt_moon", TerrainKind.Desert)] = ["Dark Basalt Mare", "Obsidian Regolith", "Ancient Impact Floor", "Charcoal Plain", "Basalt Rille Trench"],
        [("planet.basalt_moon", TerrainKind.DesertDunes)] = ["Basalt Ash Drift", "Dark Mare Ripples", "Scoria Ejecta", "Crater Floor Drift", "Regolith Ash Crest"],
        [("planet.basalt_moon", TerrainKind.Hills)] = ["Silver Ejecta Rim", "Basalt Terraces", "Crater Wall", "Highland Escarpment", "Basalt Crater Rim"],
        [("planet.basalt_moon", TerrainKind.Mountain)] = ["Central Impact Peak", "Jagged Basalt Massif", "Silver Rim Summit", "Crater Spire", "Ejecta Central Peak"],

        [("planet.desert_moon", TerrainKind.Desert)] = ["Rusty Regolith Erg", "Ochre Dust Plain", "Bronze Impact Floor", "Iron Oxide Basin", "Rust Rille Trench"],
        [("planet.desert_moon", TerrainKind.DesertDunes)] = ["Amber Dust Dunes", "Wind-Scoured Rust Erg", "Bronze Slipface", "Crimson Regolith Drift", "Rust Regolith Crest"],
        [("planet.desert_moon", TerrainKind.Hills)] = ["Rusty Crater Rim", "Sandstone Escarpment", "Bronze Mesa", "Eroded Uplands", "Iron Crater Rim"],
        [("planet.desert_moon", TerrainKind.Oasis)] = ["Brine Seep Crater", "Mineral Frost Well", "Subsurface Ice Hollow", "Shaded Canyon Well"],
    };

    /// <summary>
    /// Returns <see langword="true"/> when <paramref name="planetArchetypeId"/> defines a bespoke
    /// variant display name for <paramref name="terrain"/> and <paramref name="index"/>.
    /// </summary>
    public static bool HasExoticArchetypeVariantName(
        string? planetArchetypeId,
        TerrainKind terrain,
        int index) =>
        !string.IsNullOrWhiteSpace(planetArchetypeId) &&
        index >= 0 &&
        ExoticArchetypeVariantNames.TryGetValue((planetArchetypeId, terrain), out string[]? names) &&
        index < names.Length;

    private static bool TryGetExoticArchetypeVariantName(
        string planetArchetypeId,
        TerrainKind terrain,
        int index,
        out string specialized)
    {
        if (index >= 0 &&
            ExoticArchetypeVariantNames.TryGetValue((planetArchetypeId, terrain), out string[]? names) &&
            index < names.Length)
        {
            specialized = names[index];
            return true;
        }

        specialized = string.Empty;
        return false;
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
