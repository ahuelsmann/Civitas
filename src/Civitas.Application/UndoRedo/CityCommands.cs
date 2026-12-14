using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Application.UndoRedo;

/// <summary>
/// Deterministic snapshot-backed reversible command for in-turn <see cref="CityMap"/> road, zone,
/// landmark, and demolition edits paired with player <see cref="ResourceStockpile"/> balances.
/// Resolves the live <see cref="CityMap"/> from <see cref="PlanetTurnSession"/> on every execution and undo
/// so lazily recreated city maps never become detached after Settle Undo/Redo sequences.
/// </summary>
public sealed class CityEditCommand : IGameCommand
{
    private readonly PlanetTurnSession _session;
    private readonly HexCoord _settlementCoord;
    private readonly Func<CityMap, ResourceStockpile, bool> _executeAction;

    private CityMapSnapshot? _beforeCity;
    private ResourceYield _beforeStockpile;
    private CityMapSnapshot? _afterCity;
    private ResourceYield _afterStockpile;

    private CityEditCommand(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        Func<CityMap, ResourceStockpile, bool> executeAction,
        string actionKey,
        params object[] actionArgs)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(executeAction);
        ArgumentException.ThrowIfNullOrWhiteSpace(actionKey);

        _session = session;
        _settlementCoord = settlementCoord;
        _executeAction = executeAction;
        ActionKey = actionKey;
        ActionArgs = actionArgs is { Length: > 0 } ? Array.AsReadOnly(actionArgs) : [];
    }

    /// <inheritdoc />
    public string ActionKey { get; }

    /// <inheritdoc />
    public IReadOnlyList<object> ActionArgs { get; }

    /// <summary>Gets the planetary settlement coordinate whose city interior this command edits.</summary>
    public HexCoord SettlementCoord => _settlementCoord;

    /// <summary>Creates a reversible command paving an asphalt road at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand BuildRoad(PlanetTurnSession session, HexCoord settlementCoord, HexCoord tileCoord) =>
        new(session, settlementCoord, (map, stock) => map.TryBuildRoad(tileCoord, stock), "undo.action.city_road");

    /// <summary>Creates a reversible command assigning <paramref name="zone"/> at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand AssignZone(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        HexCoord tileCoord,
        CityZoneKind zone) =>
        new(session, settlementCoord, (map, stock) => map.TryAssignZone(tileCoord, zone, stock), "undo.action.city_zone", zone);

    /// <summary>Creates a reversible command constructing <paramref name="landmark"/> at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand BuildLandmark(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        HexCoord tileCoord,
        CityLandmarkKind landmark) =>
        new(session, settlementCoord, (map, stock) => map.TryBuildLandmark(tileCoord, landmark, stock), "undo.action.city_landmark", landmark);

    /// <summary>Creates a reversible command clearing a road, zone, or non-TownHall landmark at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand Demolish(PlanetTurnSession session, HexCoord settlementCoord, HexCoord tileCoord) =>
        new(session, settlementCoord, (map, _) => map.TryClearTile(tileCoord), "undo.action.city_clear");

    /// <inheritdoc />
    public bool Execute()
    {
        CityMap cityMap = _session.GetOrCreateCityMap(_settlementCoord);
        if (_afterCity is not null)
        {
            cityMap.RestoreSnapshot(_afterCity);
            _session.Stockpile.SetBalances(_afterStockpile);
            return true;
        }

        CityMapSnapshot beforeCity = cityMap.CaptureSnapshot();
        ResourceYield beforeStockpile = _session.Stockpile.ToYield();
        bool succeeded;
        try
        {
            succeeded = _executeAction(cityMap, _session.Stockpile);
        }
        catch
        {
            cityMap.RestoreSnapshot(beforeCity);
            _session.Stockpile.SetBalances(beforeStockpile);
            throw;
        }

        if (!succeeded)
        {
            cityMap.RestoreSnapshot(beforeCity);
            _session.Stockpile.SetBalances(beforeStockpile);
            return false;
        }

        _beforeCity = beforeCity;
        _beforeStockpile = beforeStockpile;
        _afterCity = cityMap.CaptureSnapshot();
        _afterStockpile = _session.Stockpile.ToYield();
        return true;
    }

    /// <inheritdoc />
    public void Undo()
    {
        if (_beforeCity is null)
        {
            return;
        }

        CityMap cityMap = _session.GetOrCreateCityMap(_settlementCoord);
        cityMap.RestoreSnapshot(_beforeCity);
        _session.Stockpile.SetBalances(_beforeStockpile);
    }
}
