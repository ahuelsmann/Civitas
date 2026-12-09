using Civitas.Core.City;
using Civitas.Core.Space;
using Civitas.Core.World;

namespace Civitas.Application.Presentation;

/// <summary>
/// Translates <see cref="MultiScaleCampaignSession"/> state into engine-free ledger rows and economy snapshots.
/// </summary>
[CLSCompliant(false)]
public interface ICampaignLedgerPresenter
{
    /// <summary>
    /// Computes the combined empire stockpile and per-turn yield across all scales.
    /// </summary>
    CampaignEconomySnapshot ComputeEconomy(MultiScaleCampaignSession campaign);

    /// <summary>
    /// Builds the ordered <see cref="LedgerRowViewModel"/> entries for <paramref name="tab"/>.
    /// </summary>
    IReadOnlyList<LedgerRowViewModel> BuildLedgerRows(
        MultiScaleCampaignSession campaign,
        LedgerTabKind tab,
        MapScale activeScale,
        bool isGridVisible,
        bool isFogEnabled,
        HexCoord? selectedCoord,
        CityMap? activeCityMap = null);
}
