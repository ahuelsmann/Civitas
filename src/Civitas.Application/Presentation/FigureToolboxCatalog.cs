using System.Diagnostics.CodeAnalysis;
using Civitas.Core.Catalogs;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;

namespace Civitas.Application.Presentation;

/// <summary>
/// Grouping categories displayed inside the runtime Figure Placement Toolbox.
/// </summary>
public enum FigureToolboxCategory
{
    StandardUnits = 0,
    ModernShowcase = 1,
    SpaceUnits = 2,
}

/// <summary>
/// Terrain eligibility rules enforced when dragging a toolbox figure onto planetary or space hexes.
/// </summary>
public enum FigureTerrainRule
{
    LandPassable = 0,
    Water = 1,
    AnyInBounds = 2,
    SpacePassable = 3,
}

/// <summary>
/// Stylized Made-in-Turkey modern tabletop miniature archetypes available in the runtime toolbox.
/// </summary>
public enum ShowcaseFigureKind
{
    TcgAnadolu = 0,
    AltayMbt = 1,
    TaiKaan = 2,
    BayraktarUcav = 3,
}

/// <summary>
/// Immutable catalog descriptor for a single draggable figure in the runtime Figure Placement Toolbox.
/// </summary>
public sealed record FigureToolboxEntry(
    string Id,
    FigureToolboxCategory Category,
    FigureTerrainRule TerrainRule,
    UnitKind? UnitKind,
    ShowcaseFigureKind? ShowcaseKind,
    string LocalizationNameKey,
    string LocalizationRoleKey,
    string AccentColorHex,
    string BadgeCode,
    SpaceUnitKind? SpaceUnitKind = null)
{
    /// <summary>
    /// Returns whether this figure may be placed onto <paramref name="terrain"/>.
    /// </summary>
    public bool CanPlaceOnTerrain(TerrainKind terrain, IGameContentCatalog? contentCatalog = null) =>
        FigureToolboxCatalog.CanPlaceOnTerrain(this, terrain, contentCatalog);

    /// <summary>
    /// Returns whether this figure may be placed onto <paramref name="spaceObject"/> in Star System or Galaxy view.
    /// </summary>
    public bool CanPlaceOnSpaceObject(SpaceObjectKind spaceObject) =>
        FigureToolboxCatalog.CanPlaceOnSpaceObject(this, spaceObject);
}

/// <summary>
/// Godot-free catalog of all standard planetary units and modern showcase figures
/// available for runtime drag-and-drop placement and replacement.
/// </summary>
public static class FigureToolboxCatalog
{
    private static readonly FigureToolboxEntry[] StandardUnits =
    [
        new(
            Id: "unit.Settler",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.Settler,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.Settler",
            LocalizationRoleKey: "toolbox.role.Settler",
            AccentColorHex: "#38BDF8",
            BadgeCode: "SET"),
        new(
            Id: "unit.Warrior",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.Warrior,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.Warrior",
            LocalizationRoleKey: "toolbox.role.Warrior",
            AccentColorHex: "#E08A3C",
            BadgeCode: "WAR"),
        new(
            Id: "unit.RoadBuilder",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.RoadBuilder,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.RoadBuilder",
            LocalizationRoleKey: "toolbox.role.RoadBuilder",
            AccentColorHex: "#D6A84E",
            BadgeCode: "ENG"),
        new(
            Id: "unit.SecretAgent",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.SecretAgent,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.SecretAgent",
            LocalizationRoleKey: "toolbox.role.SecretAgent",
            AccentColorHex: "#A855F7",
            BadgeCode: "AGT"),
        new(
            Id: "unit.SecretPolice",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.SecretPolice,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.SecretPolice",
            LocalizationRoleKey: "toolbox.role.SecretPolice",
            AccentColorHex: "#3B82F6",
            BadgeCode: "POL"),
        new(
            Id: "unit.BorderGuard",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.BorderGuard,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.BorderGuard",
            LocalizationRoleKey: "toolbox.role.BorderGuard",
            AccentColorHex: "#58C440",
            BadgeCode: "GRD"),
        new(
            Id: "unit.Scout",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.Scout,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.Scout",
            LocalizationRoleKey: "toolbox.role.Scout",
            AccentColorHex: "#22C55E",
            BadgeCode: "SCT"),
        new(
            Id: "unit.ExplorerShip",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.Water,
            UnitKind: UnitKind.ExplorerShip,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.ExplorerShip",
            LocalizationRoleKey: "toolbox.role.ExplorerShip",
            AccentColorHex: "#0EA5E9",
            BadgeCode: "EXP"),
        new(
            Id: "unit.Envoy",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: UnitKind.Envoy,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.Envoy",
            LocalizationRoleKey: "toolbox.role.Envoy",
            AccentColorHex: "#F59E0B",
            BadgeCode: "ENV"),
        new(
            Id: "unit.ReconAirship",
            Category: FigureToolboxCategory.StandardUnits,
            TerrainRule: FigureTerrainRule.AnyInBounds,
            UnitKind: UnitKind.ReconAirship,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.unit.ReconAirship",
            LocalizationRoleKey: "toolbox.role.ReconAirship",
            AccentColorHex: "#38BDF8",
            BadgeCode: "AIR"),
    ];

    private static readonly FigureToolboxEntry[] SpaceUnits =
    [
        new(
            Id: "space.SpaceProbe",
            Category: FigureToolboxCategory.SpaceUnits,
            TerrainRule: FigureTerrainRule.SpacePassable,
            UnitKind: null,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.space_unit.SpaceProbe",
            LocalizationRoleKey: "toolbox.role.SpaceProbe",
            AccentColorHex: "#38BDF8",
            BadgeCode: "PRB",
            SpaceUnitKind: SpaceUnitKind.SpaceProbe),
        new(
            Id: "space.ColonyShip",
            Category: FigureToolboxCategory.SpaceUnits,
            TerrainRule: FigureTerrainRule.SpacePassable,
            UnitKind: null,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.space_unit.ColonyShip",
            LocalizationRoleKey: "toolbox.role.ColonyShip",
            AccentColorHex: "#34D399",
            BadgeCode: "COL",
            SpaceUnitKind: SpaceUnitKind.ColonyShip),
        new(
            Id: "space.Freighter",
            Category: FigureToolboxCategory.SpaceUnits,
            TerrainRule: FigureTerrainRule.SpacePassable,
            UnitKind: null,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.space_unit.Freighter",
            LocalizationRoleKey: "toolbox.role.Freighter",
            AccentColorHex: "#F59E0B",
            BadgeCode: "FRT",
            SpaceUnitKind: SpaceUnitKind.Freighter),
        new(
            Id: "space.SensorBuoy",
            Category: FigureToolboxCategory.SpaceUnits,
            TerrainRule: FigureTerrainRule.SpacePassable,
            UnitKind: null,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.space_unit.SensorBuoy",
            LocalizationRoleKey: "toolbox.role.SensorBuoy",
            AccentColorHex: "#22D3EE",
            BadgeCode: "BUY",
            SpaceUnitKind: SpaceUnitKind.SensorBuoy),
        new(
            Id: "space.MiningVessel",
            Category: FigureToolboxCategory.SpaceUnits,
            TerrainRule: FigureTerrainRule.SpacePassable,
            UnitKind: null,
            ShowcaseKind: null,
            LocalizationNameKey: "enum.space_unit.MiningVessel",
            LocalizationRoleKey: "toolbox.role.MiningVessel",
            AccentColorHex: "#FB923C",
            BadgeCode: "MIN",
            SpaceUnitKind: SpaceUnitKind.MiningVessel),
    ];

    private static readonly FigureToolboxEntry[] ShowcaseFigures =
    [
        new(
            Id: "showcase.TcgAnadolu",
            Category: FigureToolboxCategory.ModernShowcase,
            TerrainRule: FigureTerrainRule.Water,
            UnitKind: null,
            ShowcaseKind: ShowcaseFigureKind.TcgAnadolu,
            LocalizationNameKey: "toolbox.figure.TcgAnadolu",
            LocalizationRoleKey: "toolbox.role.TcgAnadolu",
            AccentColorHex: "#38BDF8",
            BadgeCode: "LHD"),
        new(
            Id: "showcase.AltayMbt",
            Category: FigureToolboxCategory.ModernShowcase,
            TerrainRule: FigureTerrainRule.LandPassable,
            UnitKind: null,
            ShowcaseKind: ShowcaseFigureKind.AltayMbt,
            LocalizationNameKey: "toolbox.figure.AltayMbt",
            LocalizationRoleKey: "toolbox.role.AltayMbt",
            AccentColorHex: "#E30A17",
            BadgeCode: "MBT"),
        new(
            Id: "showcase.TaiKaan",
            Category: FigureToolboxCategory.ModernShowcase,
            TerrainRule: FigureTerrainRule.AnyInBounds,
            UnitKind: null,
            ShowcaseKind: ShowcaseFigureKind.TaiKaan,
            LocalizationNameKey: "toolbox.figure.TaiKaan",
            LocalizationRoleKey: "toolbox.role.TaiKaan",
            AccentColorHex: "#E30A17",
            BadgeCode: "KAA"),
        new(
            Id: "showcase.BayraktarUcav",
            Category: FigureToolboxCategory.ModernShowcase,
            TerrainRule: FigureTerrainRule.AnyInBounds,
            UnitKind: null,
            ShowcaseKind: ShowcaseFigureKind.BayraktarUcav,
            LocalizationNameKey: "toolbox.figure.BayraktarUcav",
            LocalizationRoleKey: "toolbox.role.BayraktarUcav",
            AccentColorHex: "#D6A84E",
            BadgeCode: "TB3"),
    ];

    private static readonly FigureToolboxEntry[] All = [.. StandardUnits, .. ShowcaseFigures, .. SpaceUnits];

    /// <summary>Gets all placeable toolbox figures in canonical order.</summary>
    public static IReadOnlyList<FigureToolboxEntry> AllEntries { get; } = Array.AsReadOnly(All);

    /// <summary>Gets all standard playable planetary unit entries.</summary>
    public static IReadOnlyList<FigureToolboxEntry> StandardUnitEntries { get; } = Array.AsReadOnly(StandardUnits);

    /// <summary>Gets all modern Made-in-Turkey showcase miniature entries.</summary>
    public static IReadOnlyList<FigureToolboxEntry> ShowcaseEntries { get; } = Array.AsReadOnly(ShowcaseFigures);

    /// <summary>Gets all spaceborne orbital and deep-space unit entries.</summary>
    public static IReadOnlyList<FigureToolboxEntry> SpaceUnitEntries { get; } = Array.AsReadOnly(SpaceUnits);

    /// <summary>Attempts to resolve a catalog entry by its stable identifier.</summary>
    public static bool TryGetById(string? id, [NotNullWhen(true)] out FigureToolboxEntry? entry)
    {
        if (!string.IsNullOrWhiteSpace(id))
        {
            foreach (FigureToolboxEntry candidate in All)
            {
                if (string.Equals(candidate.Id, id, StringComparison.Ordinal))
                {
                    entry = candidate;
                    return true;
                }
            }
        }

        entry = null;
        return false;
    }

    /// <summary>Attempts to resolve the catalog entry for standard playable <paramref name="kind"/>.</summary>
    public static bool TryGetByUnitKind(UnitKind kind, [NotNullWhen(true)] out FigureToolboxEntry? entry)
    {
        foreach (FigureToolboxEntry candidate in StandardUnits)
        {
            if (candidate.UnitKind == kind)
            {
                entry = candidate;
                return true;
            }
        }

        entry = null;
        return false;
    }

    /// <summary>Attempts to resolve the catalog entry for modern showcase <paramref name="kind"/>.</summary>
    public static bool TryGetByShowcaseKind(ShowcaseFigureKind kind, [NotNullWhen(true)] out FigureToolboxEntry? entry)
    {
        foreach (FigureToolboxEntry candidate in ShowcaseFigures)
        {
            if (candidate.ShowcaseKind == kind)
            {
                entry = candidate;
                return true;
            }
        }

        entry = null;
        return false;
    }

    /// <summary>Attempts to resolve the catalog entry for space unit <paramref name="kind"/>.</summary>
    public static bool TryGetBySpaceUnitKind(SpaceUnitKind kind, [NotNullWhen(true)] out FigureToolboxEntry? entry)
    {
        foreach (FigureToolboxEntry candidate in SpaceUnits)
        {
            if (candidate.SpaceUnitKind == kind)
            {
                entry = candidate;
                return true;
            }
        }

        entry = null;
        return false;
    }

    /// <summary>
    /// Evaluates whether <paramref name="entry"/> may be placed on <paramref name="terrain"/>.
    /// </summary>
    public static bool CanPlaceOnTerrain(
        FigureToolboxEntry entry,
        TerrainKind terrain,
        IGameContentCatalog? contentCatalog = null)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!Enum.IsDefined(terrain))
        {
            throw new ArgumentOutOfRangeException(nameof(terrain), terrain, "TerrainKind must be a defined enum value.");
        }

        return entry.TerrainRule switch
        {
            FigureTerrainRule.LandPassable => GameContentCatalog.IsTerrainPassable(contentCatalog, terrain),
            FigureTerrainRule.Water => terrain.IsWaterTerrain(),
            FigureTerrainRule.AnyInBounds => true,
            FigureTerrainRule.SpacePassable => false,
            _ => throw new ArgumentOutOfRangeException(nameof(entry), entry.TerrainRule, "FigureTerrainRule must be a defined enum value."),
        };
    }

    /// <summary>
    /// Evaluates whether <paramref name="entry"/> may be placed on <paramref name="spaceObject"/>.
    /// </summary>
    public static bool CanPlaceOnSpaceObject(FigureToolboxEntry entry, SpaceObjectKind spaceObject)
    {
        ArgumentNullException.ThrowIfNull(entry);
        if (!Enum.IsDefined(spaceObject))
        {
            throw new ArgumentOutOfRangeException(nameof(spaceObject), spaceObject, "SpaceObjectKind must be a defined enum value.");
        }

        return entry.TerrainRule == FigureTerrainRule.SpacePassable && spaceObject.IsPassableBySpaceUnit();
    }

    /// <summary>Gets the localization key for <paramref name="kind"/>.</summary>
    public static string GetShowcaseNameKey(ShowcaseFigureKind kind) =>
        TryGetByShowcaseKind(kind, out FigureToolboxEntry? entry)
            ? entry.LocalizationNameKey
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "ShowcaseFigureKind must be a defined enum value.");
}
