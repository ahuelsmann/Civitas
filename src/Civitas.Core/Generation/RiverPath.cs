using System.Collections.ObjectModel;
using Civitas.Core.World;

namespace Civitas.Core.Generation;

/// <summary>
/// Immutable deterministic river path flowing downhill from a highland source tile
/// across valley land tiles into a coastal or ocean mouth coordinate.
/// </summary>
public sealed class RiverPath
{
    /// <summary>
    /// Initializes a validated <see cref="RiverPath"/>.
    /// </summary>
    public RiverPath(IReadOnlyList<HexCoord> landTiles, HexCoord mouthWaterCoord)
    {
        ArgumentNullException.ThrowIfNull(landTiles);
        if (landTiles.Count == 0)
        {
            throw new ArgumentException("RiverPath must contain at least one land tile.", nameof(landTiles));
        }

        LandTiles = new ReadOnlyCollection<HexCoord>([.. landTiles]);
        MouthWaterCoord = mouthWaterCoord;
    }

    /// <summary>Gets the ordered land hex coordinates from source (index 0) downstream to the estuary.</summary>
    public IReadOnlyList<HexCoord> LandTiles { get; }

    /// <summary>Gets the destination coastal or ocean tile where the river discharges.</summary>
    public HexCoord MouthWaterCoord { get; }
}
