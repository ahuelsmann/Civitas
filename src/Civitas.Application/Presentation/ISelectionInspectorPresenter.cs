using Civitas.Core.City;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Engine-free presenter building structured <see cref="SelectionInspectorSnapshot"/> view models
/// for any clicked tile, unit, settlement, celestial body, star system, or city parcel across all four map scales.
/// </summary>
[CLSCompliant(false)]
public interface ISelectionInspectorPresenter
{
    /// <summary>
    /// Builds a <see cref="SelectionInspectorSnapshot"/> for the active <paramref name="scale"/> and target coordinate.
    /// </summary>
    SelectionInspectorSnapshot Inspect(
        MultiScaleCampaignSession campaign,
        MapScale scale,
        HexCoord? selectedCoord,
        bool isFogEnabled = true,
        int? selectedPlanetUnitId = null,
        bool isSettlerSelected = false,
        int? selectedSpaceUnitId = null,
        CityMap? activeCityMap = null,
        string? activeCityToolName = null,
        string? statusNotice = null);
}
