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
    private long _deltaFood;
    private long _deltaMaterials;
    private long _deltaEnergy;
    private long _deltaCredits;
    private long _deltaSpaceMetals;
    private long _deltaFusionFuel;
    private long _deltaExotics;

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

    /// <summary>
    /// Creates a reversible command paving a connected asphalt road segment along <paramref name="roadCoords"/>
    /// as a single undoable action. When <paramref name="expectedPlannedCoords"/> is supplied, confirmation
    /// succeeds only if the newly paved hexes match the exact previewed set.
    /// </summary>
    public static CityEditCommand BuildRoadSegment(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        IReadOnlyList<HexCoord> roadCoords,
        IReadOnlyList<HexCoord>? expectedPlannedCoords = null)
    {
        ArgumentNullException.ThrowIfNull(roadCoords);
        HexCoord[] captured = [.. roadCoords];
        HexCoord[]? capturedPlanned = expectedPlannedCoords is null ? null : [.. expectedPlannedCoords];
        int labelCount = capturedPlanned?.Length ?? captured.Length;
        return labelCount == 1
            ? new(session, settlementCoord, (map, stock) => ExecuteRoadSegment(map, stock, captured, capturedPlanned), "undo.action.city_road")
            : new(session, settlementCoord, (map, stock) => ExecuteRoadSegment(map, stock, captured, capturedPlanned), "undo.action.city_road_segment", labelCount);
    }

    private static bool ExecuteRoadSegment(
        CityMap map,
        ResourceStockpile stock,
        HexCoord[] roadCoords,
        HexCoord[]? expectedPlannedCoords)
    {
        if (expectedPlannedCoords is not null)
        {
            CityRoadPreview check = map.PreviewRoadSelection(roadCoords, stock);
            if (!check.CanConfirm || !check.PlannedCoords.SequenceEqual(expectedPlannedCoords))
            {
                return false;
            }
        }

        return map.TryBuildRoadSegment(roadCoords, stock);
    }

    /// <summary>Creates a reversible command assigning <paramref name="zone"/> at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand AssignZone(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        HexCoord tileCoord,
        CityZoneKind zone) =>
        new(session, settlementCoord, (map, stock) => map.TryAssignZone(tileCoord, zone, stock), "undo.action.city_zone", zone);

    /// <summary>
    /// Creates a reversible command assigning <paramref name="zone"/> across a contiguous parcel
    /// <paramref name="parcelCoords"/> as a single undoable action.
    /// </summary>
    public static CityEditCommand AssignZoneParcel(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        IReadOnlyList<HexCoord> parcelCoords,
        CityZoneKind zone)
    {
        ArgumentNullException.ThrowIfNull(parcelCoords);
        if (!Enum.IsDefined(zone))
        {
            throw new ArgumentOutOfRangeException(nameof(zone), zone, "CityZoneKind must be a defined enum value.");
        }

        HexCoord[] captured = [.. parcelCoords];
        return captured.Length == 1
            ? new(session, settlementCoord, (map, stock) => map.TryAssignZoneParcel(captured, zone, stock), "undo.action.city_zone", zone)
            : new(session, settlementCoord, (map, stock) => map.TryAssignZoneParcel(captured, zone, stock), "undo.action.city_zone_parcel", zone, captured.Length);
    }

    /// <summary>Creates a reversible command constructing <paramref name="landmark"/> at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand BuildLandmark(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        HexCoord tileCoord,
        CityLandmarkKind landmark) =>
        new(session, settlementCoord, (map, stock) => map.TryBuildLandmark(tileCoord, landmark, stock, session.ContentCatalog), "undo.action.city_landmark", landmark);

    /// <summary>Creates a reversible command enqueueing <paramref name="landmark"/> in the city build queue at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand EnqueueBuilding(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        HexCoord tileCoord,
        CityLandmarkKind landmark) =>
        new(session, settlementCoord, (_, _) => session.TryEnqueueCityBuilding(settlementCoord, tileCoord, landmark), "undo.action.city_queue_add", landmark);

    /// <summary>Creates a reversible command cancelling and refunding the queued building matching <paramref name="landmark"/> and <paramref name="targetCoord"/> at <paramref name="queueIndex"/>.</summary>
    public static CityEditCommand CancelQueuedBuilding(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        int queueIndex,
        CityLandmarkKind landmark,
        HexCoord targetCoord) =>
        new(session, settlementCoord, (_, _) => session.TryCancelQueuedCityBuilding(settlementCoord, queueIndex, landmark, targetCoord), "undo.action.city_queue_cancel", landmark);

    /// <summary>Creates a reversible command reordering a queued building inside the city build queue.</summary>
    public static CityEditCommand MoveQueuedBuilding(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        int fromIndex,
        int toIndex,
        CityLandmarkKind landmark,
        HexCoord targetCoord) =>
        new(session, settlementCoord, (_, _) => session.TryMoveQueuedCityBuilding(settlementCoord, fromIndex, toIndex, landmark, targetCoord), "undo.action.city_queue_move", landmark);

    /// <summary>Creates a reversible command clearing a road, zone, or non-TownHall landmark at <paramref name="tileCoord"/>.</summary>
    public static CityEditCommand Demolish(PlanetTurnSession session, HexCoord settlementCoord, HexCoord tileCoord) =>
        new(session, settlementCoord, (map, _) => map.TryClearTile(tileCoord, session.ContentCatalog), "undo.action.city_clear");

    /// <inheritdoc />
    public bool Execute()
    {
        CityMap cityMap = _session.GetOrCreateCityMap(_settlementCoord);
        if (_afterCity is not null && _beforeCity is not null)
        {
            if (!cityMap.CaptureSnapshot().StructuralEquals(_beforeCity))
            {
                return false;
            }

            if (!TryApplyStockpileDelta(_session.Stockpile, sign: 1))
            {
                return false;
            }

            cityMap.RestoreSnapshot(_afterCity);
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
        _deltaFood = (long)_afterStockpile.Food - _beforeStockpile.Food;
        _deltaMaterials = (long)_afterStockpile.Materials - _beforeStockpile.Materials;
        _deltaEnergy = (long)_afterStockpile.Energy - _beforeStockpile.Energy;
        _deltaCredits = (long)_afterStockpile.Credits - _beforeStockpile.Credits;
        _deltaSpaceMetals = (long)_afterStockpile.SpaceMetals - _beforeStockpile.SpaceMetals;
        _deltaFusionFuel = (long)_afterStockpile.FusionFuel - _beforeStockpile.FusionFuel;
        _deltaExotics = (long)_afterStockpile.Exotics - _beforeStockpile.Exotics;
        return true;
    }

    /// <inheritdoc />
    public void Undo()
    {
        if (_beforeCity is null || _afterCity is null)
        {
            return;
        }

        CityMap cityMap = _session.GetOrCreateCityMap(_settlementCoord);
        if (!cityMap.CaptureSnapshot().StructuralEquals(_afterCity))
        {
            throw new InvalidOperationException("Cannot undo city edit because the city state changed outside the undo stack.");
        }

        if (!TryApplyStockpileDelta(_session.Stockpile, sign: -1))
        {
            throw new InvalidOperationException("Cannot undo city edit because the required resource balance is no longer available.");
        }

        cityMap.RestoreSnapshot(_beforeCity);
    }

    private bool TryApplyStockpileDelta(ResourceStockpile stockpile, int sign)
    {
        long f = sign * _deltaFood;
        long m = sign * _deltaMaterials;
        long e = sign * _deltaEnergy;
        long c = sign * _deltaCredits;
        long sm = sign * _deltaSpaceMetals;
        long ff = sign * _deltaFusionFuel;
        long ex = sign * _deltaExotics;

        int spendF = f < 0 ? checked((int)-f) : 0;
        int spendM = m < 0 ? checked((int)-m) : 0;
        int spendE = e < 0 ? checked((int)-e) : 0;
        int spendC = c < 0 ? checked((int)-c) : 0;
        int spendSm = sm < 0 ? checked((int)-sm) : 0;
        int spendFf = ff < 0 ? checked((int)-ff) : 0;
        int spendEx = ex < 0 ? checked((int)-ex) : 0;

        long gainF = Math.Max(0L, f);
        long gainM = Math.Max(0L, m);
        long gainE = Math.Max(0L, e);
        long gainC = Math.Max(0L, c);
        long gainSm = Math.Max(0L, sm);
        long gainFf = Math.Max(0L, ff);
        long gainEx = Math.Max(0L, ex);

        if (gainF > 0 || gainM > 0 || gainE > 0 || gainC > 0 || gainSm > 0 || gainFf > 0 || gainEx > 0)
        {
            if ((long)stockpile.Get(ResourceKind.Food) + gainF > int.MaxValue ||
                (long)stockpile.Get(ResourceKind.Materials) + gainM > int.MaxValue ||
                (long)stockpile.Get(ResourceKind.Energy) + gainE > int.MaxValue ||
                (long)stockpile.Get(ResourceKind.Credits) + gainC > int.MaxValue ||
                (long)stockpile.Get(ResourceKind.SpaceMetals) + gainSm > int.MaxValue ||
                (long)stockpile.Get(ResourceKind.FusionFuel) + gainFf > int.MaxValue ||
                (long)stockpile.Get(ResourceKind.Exotics) + gainEx > int.MaxValue)
            {
                return false;
            }
        }

        if (spendF > 0 || spendM > 0 || spendE > 0 || spendC > 0 || spendSm > 0 || spendFf > 0 || spendEx > 0)
        {
            var cost = new ResourceYield(spendF, spendM, spendE, spendC, spendSm, spendFf, spendEx);
            if (!stockpile.TrySpend(cost))
            {
                return false;
            }
        }

        if (gainF > 0 || gainM > 0 || gainE > 0 || gainC > 0 || gainSm > 0 || gainFf > 0 || gainEx > 0)
        {
            stockpile.AddYields(new ResourceYield(
                (int)gainF,
                (int)gainM,
                (int)gainE,
                (int)gainC,
                (int)gainSm,
                (int)gainFf,
                (int)gainEx));
        }

        return true;
    }
}
