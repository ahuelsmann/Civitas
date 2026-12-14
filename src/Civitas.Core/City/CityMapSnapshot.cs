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
        bool hasSpaceport)
    {
        PlanetCoord = planetCoord;
        CitySeed = citySeed;
        Tiles = tiles;
        Population = population;
        HasSpaceport = hasSpaceport;
    }

    internal HexCoord PlanetCoord { get; }

    internal WorldSeed CitySeed { get; }

    internal CityTileState[] Tiles { get; }

    internal int Population { get; }

    internal bool HasSpaceport { get; }
}
