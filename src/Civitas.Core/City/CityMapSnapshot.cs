using Civitas.Core.Generation;
using Civitas.Core.World;

namespace Civitas.Core.City;

/// <summary>
/// Immutable in-memory snapshot of a <see cref="CityMap"/> for deterministic in-turn Undo/Redo restoration.
/// </summary>
public sealed class CityMapSnapshot
{
    internal CityMapSnapshot(
        HexCoord planetCoord,
        WorldSeed citySeed,
        CityTileState[] tiles,
        int population,
        bool hasSpaceport,
        CityBuildQueueItem[] buildQueue)
    {
        ArgumentNullException.ThrowIfNull(tiles);
        ArgumentNullException.ThrowIfNull(buildQueue);

        PlanetCoord = planetCoord;
        CitySeed = citySeed;
        Tiles = Array.AsReadOnly((CityTileState[])tiles.Clone());
        Population = population;
        HasSpaceport = hasSpaceport;
        BuildQueue = Array.AsReadOnly((CityBuildQueueItem[])buildQueue.Clone());
    }

    internal HexCoord PlanetCoord { get; }

    internal WorldSeed CitySeed { get; }

    internal IReadOnlyList<CityTileState> Tiles { get; }

    internal int Population { get; }

    internal bool HasSpaceport { get; }

    internal IReadOnlyList<CityBuildQueueItem> BuildQueue { get; }

    public bool StructuralEquals(CityMapSnapshot other)
    {
        ArgumentNullException.ThrowIfNull(other);
        if (PlanetCoord != other.PlanetCoord ||
            CitySeed != other.CitySeed ||
            Population != other.Population ||
            HasSpaceport != other.HasSpaceport ||
            Tiles.Count != other.Tiles.Count ||
            BuildQueue.Count != other.BuildQueue.Count)
        {
            return false;
        }

        for (int i = 0; i < Tiles.Count; i++)
        {
            if (Tiles[i] != other.Tiles[i])
            {
                return false;
            }
        }

        for (int i = 0; i < BuildQueue.Count; i++)
        {
            if (BuildQueue[i] != other.BuildQueue[i])
            {
                return false;
            }
        }

        return true;
    }
}
