using Civitas.Core.World;

namespace Civitas.Core.Simulation;

/// <summary>
/// Dense per-tile fog-of-war visibility grid over a <see cref="HexMapDimensions"/> world,
/// supporting hex-radius revelation with East-West cylindrical wrapping and turn dimming.
/// </summary>
public sealed class FogGrid
{
    private readonly VisibilityState[] _states;

    /// <summary>
    /// Initializes an unexplored <see cref="FogGrid"/> matching <paramref name="dimensions"/>.
    /// </summary>
    public FogGrid(HexMapDimensions dimensions)
    {
        ArgumentNullException.ThrowIfNull(dimensions);
        Dimensions = dimensions;
        _states = new VisibilityState[dimensions.TotalTiles];
    }

    /// <summary>
    /// Gets the map dimensions governing bounds and cylindrical wrapping.
    /// </summary>
    public HexMapDimensions Dimensions { get; }

    /// <summary>
    /// Gets a read-only span over all per-tile visibility states in row-major odd-r offset order.
    /// </summary>
    public ReadOnlySpan<VisibilityState> States => _states;

    /// <summary>
    /// Gets the <see cref="VisibilityState"/> at canonical offset coordinates <c>(col, row)</c>.
    /// </summary>
    public VisibilityState GetVisibility(int col, int row) =>
        _states[Dimensions.ResolveOffsetIndex(col, row)];

    /// <summary>
    /// Gets the <see cref="VisibilityState"/> at <paramref name="coord"/>, applying East-West wrapping when enabled.
    /// </summary>
    public VisibilityState GetVisibility(HexCoord coord) =>
        _states[Dimensions.ResolveAxialIndex(coord, out _)];

    /// <summary>
    /// Attempts to read the <see cref="VisibilityState"/> at <paramref name="coord"/>,
    /// returning <see langword="false"/> if the coordinate lies outside polar or non-wrapping bounds.
    /// </summary>
    public bool TryGetVisibility(HexCoord coord, out VisibilityState state)
    {
        if (!Dimensions.TryResolveAxialIndex(coord, out int index, out _))
        {
            state = default;
            return false;
        }

        state = _states[index];
        return true;
    }

    /// <summary>
    /// Marks all valid tiles within hex-step distance <paramref name="radius"/> of <paramref name="center"/>
    /// as <see cref="VisibilityState.Visible"/>, applying East-West cylindrical wrapping when enabled.
    /// </summary>
    public void RevealRadius(HexCoord center, int radius)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(radius);
        _ = Dimensions.ResolveAxialIndex(center, out HexCoord canonicalCenter);

        // On any WxH odd-r grid, max hex distance between two in-bounds tiles is <= (W - 1) + ceil((H - 1)/2) < W + H.
        if (radius >= Dimensions.Width + Dimensions.Height)
        {
            Array.Fill(_states, VisibilityState.Visible);
            return;
        }

        int drMin = Math.Max(-radius, -canonicalCenter.R);
        int drMax = Math.Min(radius, (Dimensions.Height - 1) - canonicalCenter.R);

        for (int dr = drMin; dr <= drMax; dr++)
        {
            int row = canonicalCenter.R + dr;
            int rowOffset = row * Dimensions.Width;
            int rowHalf = (row - (row & 1)) / 2;
            int dqMin = Math.Max(-radius, -dr - radius);
            int dqMax = Math.Min(radius, -dr + radius);

            if (Dimensions.WrapsEastWest)
            {
                if (dqMax - dqMin + 1 >= Dimensions.Width)
                {
                    Array.Fill(_states, VisibilityState.Visible, rowOffset, Dimensions.Width);
                    continue;
                }

                for (int dq = dqMin; dq <= dqMax; dq++)
                {
                    int col = Dimensions.WrapOffsetColumn(canonicalCenter.Q + dq + rowHalf);
                    _states[rowOffset + col] = VisibilityState.Visible;
                }
            }
            else
            {
                int colShift = canonicalCenter.Q + rowHalf;
                int clampedDqMin = Math.Max(dqMin, -colShift);
                int clampedDqMax = Math.Min(dqMax, (Dimensions.Width - 1) - colShift);

                for (int dq = clampedDqMin; dq <= clampedDqMax; dq++)
                {
                    int col = colShift + dq;
                    _states[rowOffset + col] = VisibilityState.Visible;
                }
            }
        }
    }

    /// <summary>
    /// Transitions all currently <see cref="VisibilityState.Visible"/> tiles to <see cref="VisibilityState.Explored"/>
    /// while leaving <see cref="VisibilityState.Unexplored"/> tiles untouched.
    /// </summary>
    public void DimVisibleToExplored()
    {
        for (int i = 0; i < _states.Length; i++)
        {
            if (_states[i] == VisibilityState.Visible)
            {
                _states[i] = VisibilityState.Explored;
            }
        }
    }

    internal void RestoreStates(ReadOnlySpan<VisibilityState> states)
    {
        if (states.Length != _states.Length)
        {
            throw new ArgumentException($"Expected {_states.Length} visibility states, got {states.Length}.", nameof(states));
        }

        states.CopyTo(_states);
    }

    /// <summary>
    /// Counts how many tiles currently have visibility <paramref name="state"/>.
    /// </summary>
    public int CountStates(VisibilityState state)
    {
        if (!Enum.IsDefined(state))
        {
            throw new ArgumentOutOfRangeException(nameof(state), state, "VisibilityState must be a defined enum value.");
        }

        int count = 0;
        foreach (VisibilityState entry in _states)
        {
            if (entry == state)
            {
                count++;
            }
        }

        return count;
    }
}
