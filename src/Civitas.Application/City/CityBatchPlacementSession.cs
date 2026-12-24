using Civitas.Application.UndoRedo;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;

namespace Civitas.Application.City;

/// <summary>
/// Interactive batch placement mode for connected streets and contiguous district zoning.
/// </summary>
public enum CityBatchToolMode
{
    /// <summary>No batch placement tool active.</summary>
    None = 0,

    /// <summary>Connected street segment drawing mode.</summary>
    Road = 1,

    /// <summary>Contiguous residential parcel zoning mode.</summary>
    Residential = 2,

    /// <summary>Contiguous commercial/trade parcel zoning mode.</summary>
    Commercial = 3,

    /// <summary>Contiguous industrial/workshop parcel zoning mode.</summary>
    Industrial = 4,
}

/// <summary>
/// Pure stateful coordinator for previewing, staging, cancelling, and confirming connected road segments
/// and contiguous district parcels before committing a single reversible <see cref="CityEditCommand"/>.
/// Never mutates <see cref="CityMap"/> or <see cref="ResourceStockpile"/> during hover/drag preview.
/// </summary>
public sealed class CityBatchPlacementSession
{
    /// <summary>Gets the active batch placement mode.</summary>
    public CityBatchToolMode ActiveMode { get; private set; }

    /// <summary>Gets whether the user is actively dragging a road or parcel selection.</summary>
    public bool IsDragging { get; private set; }

    /// <summary>Gets whether a dragged/clicked selection is staged and awaiting confirmation or cancellation.</summary>
    public bool IsStaged { get; private set; }

    /// <summary>Gets the anchor hex coordinate of the active hover, drag, or staged preview.</summary>
    public HexCoord? AnchorCoord { get; private set; }

    /// <summary>Gets the current cursor/end hex coordinate of the active hover, drag, or staged preview.</summary>
    public HexCoord? CursorCoord { get; private set; }

    /// <summary>Gets the active road preview when <see cref="ActiveMode"/> is <see cref="CityBatchToolMode.Road"/>.</summary>
    public CityRoadPreview? RoadPreview { get; private set; }

    /// <summary>Gets the active zone parcel preview when zoning a district.</summary>
    public CityZonePreview? ZonePreview { get; private set; }

    /// <summary>Gets whether any preview (hover, drag, or staged) is currently active.</summary>
    public bool HasPreview => ActiveMode != CityBatchToolMode.None && (RoadPreview is not null || ZonePreview is not null);

    /// <summary>Gets whether the current preview is valid and structurally confirmable.</summary>
    public bool IsValidPreview => ActiveMode switch
    {
        CityBatchToolMode.Road => RoadPreview is { IsValid: true },
        CityBatchToolMode.Residential or CityBatchToolMode.Commercial or CityBatchToolMode.Industrial => ZonePreview is { IsValid: true },
        _ => false,
    };

    /// <summary>Gets whether the current preview is valid and affordable to confirm.</summary>
    public bool CanConfirm => ActiveMode switch
    {
        CityBatchToolMode.Road => RoadPreview is { CanConfirm: true },
        CityBatchToolMode.Residential or CityBatchToolMode.Commercial or CityBatchToolMode.Industrial => ZonePreview is { CanConfirm: true },
        _ => false,
    };

    /// <summary>Gets the number of new hexes that will be modified if the current preview is confirmed.</summary>
    public int PlannedHexCount => ActiveMode switch
    {
        CityBatchToolMode.Road => RoadPreview?.PlannedCoords.Count ?? 0,
        CityBatchToolMode.Residential or CityBatchToolMode.Commercial or CityBatchToolMode.Industrial => ZonePreview?.PlannedCoords.Count ?? 0,
        _ => 0,
    };

    /// <summary>Gets the number of blocked or excluded hexes in the current preview.</summary>
    public int BlockedHexCount => ActiveMode switch
    {
        CityBatchToolMode.Road => RoadPreview?.BlockedCoords.Count ?? 0,
        CityBatchToolMode.Residential or CityBatchToolMode.Commercial or CityBatchToolMode.Industrial => ZonePreview?.BlockedCoords.Count ?? 0,
        _ => 0,
    };

    /// <summary>Gets the total resource cost of the current preview.</summary>
    public ResourceYield PreviewCost => ActiveMode switch
    {
        CityBatchToolMode.Road => RoadPreview?.TotalCost ?? ResourceYield.Zero,
        CityBatchToolMode.Residential or CityBatchToolMode.Commercial or CityBatchToolMode.Industrial => ZonePreview?.TotalCost ?? ResourceYield.Zero,
        _ => ResourceYield.Zero,
    };

    /// <summary>Switches <see cref="ActiveMode"/>, discarding any active preview or drag.</summary>
    public void SetMode(CityBatchToolMode mode)
    {
        if (!Enum.IsDefined(mode))
        {
            throw new ArgumentOutOfRangeException(nameof(mode), mode, "CityBatchToolMode must be a defined enum value.");
        }

        Cancel();
        ActiveMode = mode;
    }

    /// <summary>Updates the transient single-hex hover preview when neither dragging nor staged.</summary>
    public void UpdateHover(CityMap cityMap, HexCoord hoveredCoord, ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(cityMap);

        if (ActiveMode == CityBatchToolMode.None || IsDragging || IsStaged)
        {
            return;
        }

        if (AnchorCoord == hoveredCoord && CursorCoord == hoveredCoord && HasPreview)
        {
            return;
        }

        AnchorCoord = hoveredCoord;
        CursorCoord = hoveredCoord;
        ComputePreview(cityMap, hoveredCoord, hoveredCoord, stockpile);
    }

    /// <summary>Clears any transient hover preview without disturbing a staged preview.</summary>
    public void ClearHover()
    {
        if (IsDragging || IsStaged)
        {
            return;
        }

        AnchorCoord = null;
        CursorCoord = null;
        RoadPreview = null;
        ZonePreview = null;
    }

    /// <summary>Starts a drag selection anchored at <paramref name="anchorCoord"/>.</summary>
    public void BeginDrag(CityMap cityMap, HexCoord anchorCoord, ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(cityMap);

        if (ActiveMode == CityBatchToolMode.None)
        {
            return;
        }

        IsDragging = true;
        IsStaged = false;
        AnchorCoord = anchorCoord;
        CursorCoord = anchorCoord;
        ComputePreview(cityMap, anchorCoord, anchorCoord, stockpile);
    }

    /// <summary>Updates an active drag selection to <paramref name="cursorCoord"/>.</summary>
    public void UpdateDrag(CityMap cityMap, HexCoord cursorCoord, ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(cityMap);

        if (!IsDragging || !AnchorCoord.HasValue)
        {
            return;
        }

        if (CursorCoord == cursorCoord && HasPreview)
        {
            return;
        }

        CursorCoord = cursorCoord;
        ComputePreview(cityMap, AnchorCoord.Value, cursorCoord, stockpile);
    }

    /// <summary>
    /// Completes an active drag at <paramref name="releaseCoord"/> and stages the preview for confirmation,
    /// returning <see langword="true"/> if a preview remains staged.
    /// </summary>
    public bool EndDrag(CityMap cityMap, HexCoord releaseCoord, ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(cityMap);

        if (!IsDragging || !AnchorCoord.HasValue)
        {
            return false;
        }

        CursorCoord = releaseCoord;
        ComputePreview(cityMap, AnchorCoord.Value, releaseCoord, stockpile);
        IsDragging = false;

        if (PlannedHexCount > 0 || BlockedHexCount > 0)
        {
            IsStaged = true;
            return true;
        }

        Cancel();
        return false;
    }

    /// <summary>Re-evaluates the current preview against updated <paramref name="cityMap"/> and <paramref name="stockpile"/>.</summary>
    public void RefreshPreview(CityMap cityMap, ResourceStockpile? stockpile = null)
    {
        ArgumentNullException.ThrowIfNull(cityMap);

        if (ActiveMode == CityBatchToolMode.None || !AnchorCoord.HasValue || !CursorCoord.HasValue)
        {
            return;
        }

        ComputePreview(cityMap, AnchorCoord.Value, CursorCoord.Value, stockpile);
    }

    /// <summary>Cancels and discards any active or staged preview with zero state mutation.</summary>
    public void Cancel()
    {
        IsDragging = false;
        IsStaged = false;
        AnchorCoord = null;
        CursorCoord = null;
        RoadPreview = null;
        ZonePreview = null;
    }

    /// <summary>
    /// Builds a single reversible <see cref="CityEditCommand"/> for the currently staged preview
    /// when <see cref="IsStaged"/> and <see cref="CanConfirm"/> are <see langword="true"/>.
    /// </summary>
    public bool TryBuildConfirmCommand(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        out CityEditCommand? command)
    {
        ArgumentNullException.ThrowIfNull(session);

        if (!IsStaged || !CanConfirm)
        {
            command = null;
            return false;
        }

        if (ActiveMode == CityBatchToolMode.Road && RoadPreview is { CanConfirm: true } road)
        {
            command = CityEditCommand.BuildRoadSegment(
                session,
                settlementCoord,
                road.PathCoords,
                road.PlannedCoords);
            return true;
        }

        if (ZonePreview is { CanConfirm: true } zone)
        {
            command = CityEditCommand.AssignZoneParcel(
                session,
                settlementCoord,
                zone.PlannedCoords,
                zone.Zone);
            return true;
        }

        command = null;
        return false;
    }

    /// <summary>
    /// Confirms the active preview by executing a single reversible <see cref="CityEditCommand"/>
    /// via <paramref name="undoRedo"/>, clearing the preview only on success.
    /// </summary>
    public bool TryConfirm(
        PlanetTurnSession session,
        HexCoord settlementCoord,
        IUndoRedoService undoRedo)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(undoRedo);

        if (!TryBuildConfirmCommand(session, settlementCoord, out CityEditCommand? command) || command is null)
        {
            return false;
        }

        if (!undoRedo.Execute(command))
        {
            return false;
        }

        Cancel();
        return true;
    }

    private void ComputePreview(
        CityMap cityMap,
        HexCoord anchor,
        HexCoord cursor,
        ResourceStockpile? stockpile)
    {
        if (ActiveMode == CityBatchToolMode.Road)
        {
            ZonePreview = null;
            RoadPreview = cityMap.PreviewRoadSegment(anchor, cursor, stockpile);
            return;
        }

        RoadPreview = null;
        CityZoneKind zone = ActiveMode switch
        {
            CityBatchToolMode.Residential => CityZoneKind.Residential,
            CityBatchToolMode.Commercial => CityZoneKind.Commercial,
            CityBatchToolMode.Industrial => CityZoneKind.Industrial,
            _ => CityZoneKind.None,
        };
        ZonePreview = zone == CityZoneKind.None
            ? null
            : cityMap.PreviewZoneParcel(anchor, cursor, zone, stockpile);
    }
}
