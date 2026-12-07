namespace Civitas.Core.World;

/// <summary>
/// Immutable value type representing the tile-owned border structure and optional crossing policy on a single hex tile.
/// </summary>
public readonly record struct TileBorderState
{
    /// <summary>
    /// Empty state representing a tile with no border structure.
    /// </summary>
    public static TileBorderState None => default;

    /// <summary>
    /// Initializes a validated <see cref="TileBorderState"/>.
    /// </summary>
    /// <param name="kind">The border structure occupying the tile.</param>
    /// <param name="crossingRegime">
    /// The explicit transit policy required when <paramref name="kind"/> is <see cref="BorderTileKind.BorderCrossing"/>.
    /// Must be <see langword="null"/> for non-crossing tiles.
    /// </param>
    public TileBorderState(BorderTileKind kind, BorderCrossingRegime? crossingRegime = null)
    {
        if (!Enum.IsDefined(kind))
        {
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "BorderTileKind must be a defined enum value.");
        }

        if (kind == BorderTileKind.BorderCrossing)
        {
            if (!crossingRegime.HasValue)
            {
                throw new ArgumentException(
                    "BorderCrossing tiles must specify an explicit BorderCrossingRegime.",
                    nameof(crossingRegime));
            }

            if (!Enum.IsDefined(crossingRegime.Value))
            {
                throw new ArgumentOutOfRangeException(
                    nameof(crossingRegime),
                    crossingRegime,
                    "BorderCrossingRegime must be a defined enum value.");
            }

            Kind = kind;
            CrossingRegime = crossingRegime.Value;
            return;
        }

        if (crossingRegime.HasValue)
        {
            throw new ArgumentException(
                "Only BorderCrossing tiles may specify a BorderCrossingRegime.",
                nameof(crossingRegime));
        }

        Kind = kind;
        CrossingRegime = null;
    }

    /// <summary>
    /// Gets the border structure present on this tile.
    /// </summary>
    public BorderTileKind Kind { get; }

    /// <summary>
    /// Gets the crossing policy when <see cref="Kind"/> is <see cref="BorderTileKind.BorderCrossing"/>; otherwise <see langword="null"/>.
    /// </summary>
    public BorderCrossingRegime? CrossingRegime { get; }

    /// <summary>
    /// Gets whether any border structure or checkpoint occupies this tile.
    /// </summary>
    public bool IsBorderTile => Kind != BorderTileKind.None;

    /// <summary>
    /// Gets whether this tile hosts a physical border barrier (<see cref="BorderTileKind.Fence"/>,
    /// <see cref="BorderTileKind.Wall"/>, or <see cref="BorderTileKind.FortifiedLine"/>).
    /// </summary>
    public bool IsBarrier =>
        Kind is BorderTileKind.Fence or BorderTileKind.Wall or BorderTileKind.FortifiedLine;

    /// <summary>
    /// Gets whether this tile is a <see cref="BorderTileKind.BorderCrossing"/> checkpoint.
    /// </summary>
    public bool IsCrossing => Kind == BorderTileKind.BorderCrossing;

    /// <summary>
    /// Creates a <see cref="TileBorderState"/> for a non-crossing border tile (<see cref="BorderTileKind.None"/>,
    /// <see cref="BorderTileKind.Fence"/>, <see cref="BorderTileKind.Wall"/>, or <see cref="BorderTileKind.FortifiedLine"/>).
    /// </summary>
    public static TileBorderState ForStructure(BorderTileKind kind)
    {
        if (kind == BorderTileKind.BorderCrossing)
        {
            throw new ArgumentException(
                "Use ForCrossing(BorderCrossingRegime) to construct a BorderCrossing state.",
                nameof(kind));
        }

        return new TileBorderState(kind);
    }

    /// <summary>
    /// Creates a <see cref="TileBorderState"/> for a <see cref="BorderTileKind.BorderCrossing"/> tile
    /// with an explicit <paramref name="regime"/>.
    /// </summary>
    public static TileBorderState ForCrossing(BorderCrossingRegime regime) =>
        new(BorderTileKind.BorderCrossing, regime);

    /// <summary>
    /// Returns an updated state with the specified <see cref="BorderCrossingRegime"/>.
    /// Throws <see cref="InvalidOperationException"/> if this tile is not a <see cref="BorderTileKind.BorderCrossing"/>.
    /// </summary>
    public TileBorderState WithCrossingRegime(BorderCrossingRegime regime)
    {
        if (!IsCrossing)
        {
            throw new InvalidOperationException(
                $"Cannot assign a crossing regime to a tile of kind '{Kind}'.");
        }

        return ForCrossing(regime);
    }
}
