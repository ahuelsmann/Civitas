namespace Civitas.Core.Economy;

/// <summary>
/// Rich biome-authentic visual and narrative flavor for a <see cref="TileResourceDeposit"/>,
/// mapped onto the 7 streamlined strategic <see cref="ResourceKind"/> currencies without production chains.
/// </summary>
public enum ResourceDepositFlavor
{
    Wheat = 0,
    Cattle = 1,
    Bananas = 2,
    Dates = 3,
    Fish = 4,
    TunaSchools = 5,
    Whales = 6,
    Sharks = 7,
    Grapes = 8,
    Gold = 9,
    Gems = 10,
    Spices = 11,
    Pearls = 12,
    AncientRuins = 13,
    Stone = 14,
    Iron = 15,
    Hardwood = 16,
    Coal = 17,
    Oil = 18,
    Uranium = 19,
    GeothermalVent = 20,
    TitaniumAsteroids = 21,
    Helium3Craters = 22,
    AnomalyCrystals = 23,
    Horses = 24,
    Deer = 25,
    Cacao = 26,
    Copper = 27,
    Salt = 28,
    Quartz = 29,
    Crabs = 30,
    Furs = 31,
    WaterIce = 32,
    RareEarths = 33,
    IronOxide = 34,
    IceCraters = 35,
    AncientTreasure = 36,
}

/// <summary>
/// Domain metadata helpers for <see cref="ResourceDepositFlavor"/>.
/// </summary>
public static class ResourceDepositFlavorExtensions
{
    /// <summary>
    /// Gets the primary <see cref="ResourceKind"/> associated with <paramref name="flavor"/>.
    /// </summary>
    public static ResourceKind GetPrimaryResourceKind(this ResourceDepositFlavor flavor) =>
        flavor switch
        {
            ResourceDepositFlavor.Wheat or
            ResourceDepositFlavor.Cattle or
            ResourceDepositFlavor.Bananas or
            ResourceDepositFlavor.Dates or
            ResourceDepositFlavor.Fish or
            ResourceDepositFlavor.TunaSchools or
            ResourceDepositFlavor.Whales or
            ResourceDepositFlavor.Sharks or
            ResourceDepositFlavor.Deer or
            ResourceDepositFlavor.Crabs or
            ResourceDepositFlavor.WaterIce or
            ResourceDepositFlavor.IceCraters => ResourceKind.Food,
            ResourceDepositFlavor.Grapes or
            ResourceDepositFlavor.Gold or
            ResourceDepositFlavor.Gems or
            ResourceDepositFlavor.Spices or
            ResourceDepositFlavor.Pearls or
            ResourceDepositFlavor.AncientRuins or
            ResourceDepositFlavor.Cacao or
            ResourceDepositFlavor.Salt or
            ResourceDepositFlavor.Furs or
            ResourceDepositFlavor.AncientTreasure => ResourceKind.Credits,
            ResourceDepositFlavor.Stone or
            ResourceDepositFlavor.Iron or
            ResourceDepositFlavor.Hardwood or
            ResourceDepositFlavor.Horses or
            ResourceDepositFlavor.Copper or
            ResourceDepositFlavor.RareEarths or
            ResourceDepositFlavor.IronOxide => ResourceKind.Materials,
            ResourceDepositFlavor.Coal or
            ResourceDepositFlavor.Oil or
            ResourceDepositFlavor.Uranium or
            ResourceDepositFlavor.GeothermalVent or
            ResourceDepositFlavor.Quartz => ResourceKind.Energy,
            ResourceDepositFlavor.TitaniumAsteroids => ResourceKind.SpaceMetals,
            ResourceDepositFlavor.Helium3Craters => ResourceKind.FusionFuel,
            ResourceDepositFlavor.AnomalyCrystals => ResourceKind.Exotics,
            _ => throw new ArgumentOutOfRangeException(nameof(flavor), flavor, "ResourceDepositFlavor must be a defined enum value."),
        };

    /// <summary>
    /// Returns a human-readable display name for <paramref name="flavor"/>.
    /// </summary>
    public static string GetDisplayName(this ResourceDepositFlavor flavor) =>
        flavor switch
        {
            ResourceDepositFlavor.Wheat => "Wheat",
            ResourceDepositFlavor.Cattle => "Cattle",
            ResourceDepositFlavor.Bananas => "Bananas",
            ResourceDepositFlavor.Dates => "Dates",
            ResourceDepositFlavor.Fish => "Fish",
            ResourceDepositFlavor.TunaSchools => "Tuna Schools",
            ResourceDepositFlavor.Whales => "Whales",
            ResourceDepositFlavor.Sharks => "Sharks",
            ResourceDepositFlavor.Grapes => "Grapes",
            ResourceDepositFlavor.Gold => "Gold",
            ResourceDepositFlavor.Gems => "Gems",
            ResourceDepositFlavor.Spices => "Spices",
            ResourceDepositFlavor.Pearls => "Pearls",
            ResourceDepositFlavor.AncientRuins => "Ancient Ruins",
            ResourceDepositFlavor.Stone => "Stone",
            ResourceDepositFlavor.Iron => "Iron",
            ResourceDepositFlavor.Hardwood => "Hardwood",
            ResourceDepositFlavor.Coal => "Coal",
            ResourceDepositFlavor.Oil => "Oil",
            ResourceDepositFlavor.Uranium => "Uranium",
            ResourceDepositFlavor.GeothermalVent => "Geothermal Vent",
            ResourceDepositFlavor.TitaniumAsteroids => "Titanium Asteroids",
            ResourceDepositFlavor.Helium3Craters => "Helium-3 Craters",
            ResourceDepositFlavor.AnomalyCrystals => "Anomaly Crystals",
            ResourceDepositFlavor.Horses => "Horses",
            ResourceDepositFlavor.Deer => "Deer",
            ResourceDepositFlavor.Cacao => "Cacao",
            ResourceDepositFlavor.Copper => "Copper",
            ResourceDepositFlavor.Salt => "Salt",
            ResourceDepositFlavor.Quartz => "Quartz",
            ResourceDepositFlavor.Crabs => "Crabs",
            ResourceDepositFlavor.Furs => "Furs",
            ResourceDepositFlavor.WaterIce => "Water Ice",
            ResourceDepositFlavor.RareEarths => "Rare Earths",
            ResourceDepositFlavor.IronOxide => "Iron Oxide",
            ResourceDepositFlavor.IceCraters => "Ice Craters",
            ResourceDepositFlavor.AncientTreasure => "Ancient Treasure Chest",
            _ => throw new ArgumentOutOfRangeException(nameof(flavor), flavor, "ResourceDepositFlavor must be a defined enum value."),
        };
}
