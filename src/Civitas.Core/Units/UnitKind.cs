namespace Civitas.Core.Units;

/// <summary>
/// Specialized planetary unit archetypes operating on <see cref="World.MapScale.Planet"/>.
/// </summary>
public enum UnitKind
{
    /// <summary>Civilian pioneer unit capable of founding a Pioneer Camp settlement.</summary>
    Settler = 0,

    /// <summary>Frontline combat unit capable of attacking hostile units/outposts and fortifying positions.</summary>
    Warrior = 1,

    /// <summary>Stealth reconnaissance operative capable of extended-radius espionage scouting.</summary>
    SecretAgent = 2,

    /// <summary>Internal security unit capable of detecting and exposing stealthed hostile agents.</summary>
    SecretPolice = 3,

    /// <summary>Frontier garrison unit capable of patrolling and reinforcing tile-owned borders.</summary>
    BorderGuard = 4,

    /// <summary>Civil engineering unit capable of constructing planetary roads to accelerate travel.</summary>
    RoadBuilder = 5,
}
