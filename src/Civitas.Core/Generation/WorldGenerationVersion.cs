namespace Civitas.Core.Generation;

/// <summary>
/// Versioning marker preserving deterministic procedural generation output for legacy savegames
/// while enabling expanded #52 continents, rivers, POIs, spiral galaxies, and blizzards for new games.
/// </summary>
public enum WorldGenerationVersion
{
    /// <summary>Unspecified/unset generation version.</summary>
    None = 0,

    /// <summary>Pre-#52 world, deposit, galaxy, and weather generation (used when restoring v1 saves).</summary>
    LegacyV1 = 1,

    /// <summary>Expanded #52 world generation (4–6 large continents, rivers, POIs, spiral galaxies, blizzards).</summary>
    CurrentV2 = 2,

    /// <summary>#53 Earth-inspired mega-continents and real 8-planet Sol system layout.</summary>
    CurrentV3 = 3,

    /// <summary>#54/#58 true-proportion 160x128 Giant Earth, authentic Mars canyons/shield volcanoes &amp; Moon impact craters.</summary>
    CurrentV4 = 4,
}
