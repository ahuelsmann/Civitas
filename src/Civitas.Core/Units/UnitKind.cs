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

    /// <summary>Fast light reconnaissance unit with high movement and extended sight range for early exploration.</summary>
    Scout = 6,

    /// <summary>Maritime exploration vessel crossing coastal and deep ocean waters to reveal distant continents and harvest marine deposits.</summary>
    ExplorerShip = 7,

    /// <summary>Diplomatic specialist capable of crossing open/customs borders peacefully and conducting trade missions.</summary>
    Envoy = 8,

    /// <summary>High-altitude atmospheric recon airship capable of flying over mountains, glaciers, and oceans with wide sight radius.</summary>
    ReconAirship = 9,
}
