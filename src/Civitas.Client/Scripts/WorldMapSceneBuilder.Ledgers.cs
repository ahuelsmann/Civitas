using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;

namespace Civitas.Client;

internal sealed partial class WorldMapSceneBuilder
{
    public CampaignEconomySnapshot ComputeEconomy() =>
        _ledgerPresenter.ComputeEconomy(Campaign);

    public IReadOnlyList<LedgerRowViewModel> BuildLedgerEntries(
        MapScale activeScale,
        bool isGridVisible,
        HexCoord? selectedCoord) =>
        BuildLedgerEntries(LedgerTabKind.Overview, activeScale, isGridVisible, selectedCoord);

    public IReadOnlyList<LedgerRowViewModel> BuildLedgerEntries(
        LedgerTabKind tab,
        MapScale activeScale,
        bool isGridVisible,
        HexCoord? selectedCoord) =>
        _ledgerPresenter.BuildLedgerRows(
            Campaign,
            tab,
            activeScale,
            isGridVisible,
            _isFogEnabled,
            selectedCoord,
            ActiveCityMap);

    public void SetGridVisible(bool visible)
    {
        _isGridVisible = visible;
        ApplyPresentationVisibility();
    }

    public void SetFogEnabled(
        bool enabled,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedSpaceUnitId = null,
        int? selectedPlanetUnitId = null)
    {
        if (_isFogEnabled == enabled)
        {
            return;
        }

        _isFogEnabled = enabled;
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedPlanetUnitId);
        RefreshStarSystemDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshGalaxyDynamicVisuals(selectedCoord, selectedSpaceUnitId);
    }

    public void SetSymbolic2DMode(
        bool isSymbolic2D,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedSpaceUnitId = null,
        HexCoord? citySelectedCoord = null,
        int? selectedPlanetUnitId = null)
    {
        if (_isSymbolic2DMode == isSymbolic2D)
        {
            return;
        }

        _isSymbolic2DMode = isSymbolic2D;
        ApplyPresentationVisibility();
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedPlanetUnitId);
        RefreshStarSystemDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshGalaxyDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshCityVisuals(citySelectedCoord);
    }

    public void Set2DSkin(
        VisualSkin2DId skin,
        HexCoord? selectedCoord,
        bool isSettlerSelected,
        int? selectedSpaceUnitId = null,
        HexCoord? citySelectedCoord = null,
        int? selectedPlanetUnitId = null)
    {
        if (_badges2D.ActiveSkin == skin)
        {
            return;
        }

        _badges2D.ActiveSkin = skin;
        RefreshPlanetDynamicVisuals(selectedCoord, isSettlerSelected, selectedPlanetUnitId);
        RefreshStarSystemDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshGalaxyDynamicVisuals(selectedCoord, selectedSpaceUnitId);
        RefreshCityVisuals(citySelectedCoord);
    }

    public bool CanUpgradeAnyCamp(HexCoord? selectedCoord)
    {
        if (selectedCoord.HasValue)
        {
            if (Session.GetSettlementStage(selectedCoord.Value) == SettlementStage.PioneerCamp)
            {
                return true;
            }

            if (CanUpgradeSpecializedSiteAt(selectedCoord.Value))
            {
                return true;
            }
        }

        if (Session.CountSettlements(SettlementStage.PioneerCamp) > 0)
        {
            return true;
        }

        foreach (SpecializedSiteState site in Session.Sites.GetSitesByOwner(PlanetTurnSession.PlayerCivilizationId))
        {
            if (CanUpgradeSpecializedSiteAt(site.Position))
            {
                return true;
            }
        }

        return false;
    }

    public bool CanUpgradeSpecializedSiteAt(HexCoord coord)
    {
        if (!Session.Sites.TryGetSiteAt(coord, out SpecializedSiteState? site) ||
            !string.Equals(site.OwnerCivId, PlanetTurnSession.PlayerCivilizationId, StringComparison.Ordinal))
        {
            return false;
        }

        if (!SpecializedSiteCatalog.TryGetUpgradeCost(site.Kind, out ResourceYield upgradeCost))
        {
            return false;
        }

        foreach (ResourceKind resourceKind in ResourceKindExtensions.All)
        {
            if (Session.Stockpile.Get(resourceKind) < upgradeCost.Get(resourceKind))
            {
                return false;
            }
        }

        return true;
    }

    private VisibilityState GetVisualVisibility(FogGrid fog, int col, int row) =>
        _isFogEnabled ? fog.GetVisibility(col, row) : VisibilityState.Visible;

    private bool TryGetVisualVisibility(FogGrid fog, HexCoord coord, out VisibilityState vis)
    {
        if (!fog.TryGetVisibility(coord, out VisibilityState actual))
        {
            vis = VisibilityState.Unexplored;
            return false;
        }

        vis = _isFogEnabled ? actual : VisibilityState.Visible;
        return true;
    }
}
