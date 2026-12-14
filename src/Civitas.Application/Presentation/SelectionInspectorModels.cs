using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Semantic visual tone hint for an <see cref="InspectorPropertyEntry"/> rendered in the HUD Context Card.
/// </summary>
public enum InspectorPropertyTone
{
    Neutral = 0,
    AccentCyan = 1,
    AccentBrass = 2,
    Positive = 3,
    Warning = 4,
    Muted = 5,
}

/// <summary>
/// Immutable key-value property chip rendered inside the bottom-left Selection Inspector card.
/// </summary>
public readonly record struct InspectorPropertyEntry(
    string Label,
    string Value,
    InspectorPropertyTone Tone = InspectorPropertyTone.Neutral,
    string? Tooltip = null);

/// <summary>
/// Immutable telemetry snapshot for any player or visible rival unit occupying the inspected coordinate.
/// </summary>
public sealed record InspectorUnitStats(
    int UnitId,
    string DisplayName,
    string OwnerDisplay,
    bool IsPlayerOwned,
    bool IsSelected,
    int MovementPoints,
    int MaxMovementPoints,
    int? ActionPoints,
    int? MaxActionPoints,
    int? Health,
    int? MaxHealth,
    int VisionRadius,
    int? CombatStrength,
    int StealthLevel,
    int DetectionLevel,
    bool IsFortified,
    bool IsStealthed,
    bool AutoExplore,
    string StatusSummary,
    string PrimaryActionHint,
    string? SecondaryActionHint = null);

/// <summary>
/// Engine-free immutable view model representing the inspected tile, unit, settlement, celestial body,
/// star system, galactic sector, or city parcel across all four map scales.
/// </summary>
public sealed record SelectionInspectorSnapshot(
    MapScale Scale,
    string Title,
    string Subtitle,
    string CoordBadge,
    string SummaryLine,
    bool IsUnexplored,
    string SettlementSummary,
    IReadOnlyList<InspectorPropertyEntry> Properties,
    InspectorUnitStats? UnitStats,
    string ControlsHint,
    string? StatusNotice = null,
    string? HeaderTooltip = null,
    bool CanRecruitUnits = false);
