namespace Civitas.Core.AI;

/// <summary>
/// Categorizes the deterministic action selected by the utility AI engine for a single turn.
/// </summary>
public enum AiActionKind
{
    /// <summary>
    /// Maintain current posture with no state mutation.
    /// </summary>
    Hold = 0,

    /// <summary>
    /// Move a scout/settler or space probe toward the edge of the nation's own Fog of War.
    /// </summary>
    ExploreFrontier = 1,

    /// <summary>
    /// Move a mobile unit toward a high-yield revealed strategic resource deposit.
    /// </summary>
    MoveToDeposit = 2,

    /// <summary>
    /// Establish a Pioneer Camp at the Settler's current location.
    /// </summary>
    FoundCamp = 3,

    /// <summary>
    /// Upgrade an existing Pioneer Camp to an Ancient City.
    /// </summary>
    UpgradeToCity = 4,

    /// <summary>
    /// Launch a spaceport-enabled orbital/deep-space exploration or colony preparation mission.
    /// </summary>
    LaunchSpaceMission = 5,

    /// <summary>
    /// Construct a contiguous tile-owned border barrier on a frontier hex tile.
    /// </summary>
    BuildBorderLine = 6,

    /// <summary>
    /// Establish or reconfigure a <see cref="World.BorderTileKind.BorderCrossing"/> transit policy.
    /// </summary>
    ConfigureBorderCrossing = 7,

    /// <summary>
    /// Adjust impersonal bilateral diplomatic standing or propose a stance transition.
    /// </summary>
    ProposeDiplomacy = 8,
}
