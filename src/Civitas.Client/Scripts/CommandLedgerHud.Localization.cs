using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private void OnLanguageChanged(object? sender, CivitasLanguage language)
    {
        if (!IsInsideTree())
        {
            return;
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            ApplyLocalization();
            return;
        }

        Callable.From(ApplyLocalizationIfInsideTree).CallDeferred();
    }

    private void ApplyLocalizationIfInsideTree()
    {
        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            ApplyLocalization();
        }
    }

    private void ApplyLocalization()
    {
        if (_hudRoot is null)
        {
            return;
        }

        ApplyTopBarLocalization();
        ApplyToolbarsLocalization();
        ApplyContextCardLocalization();
        ApplyLedgerLocalization();

        _hasRenderedSnapshot = false;
        _renderedScale = null;
        _renderedGridVisible = null;
        _renderedOrbitsVisible = null;
        _renderedViewMode = null;
        _renderedTimeMode = null;
        _renderedCanSettle = null;
        _renderedCanUpgrade = null;
        _hasRenderedUnitStats = false;
#if DEBUG
        _renderedDevToolsOpen = null;
#endif
    }

    private void ApplyTopBarLocalization()
    {
        if (_foodNameLabel is not null)
        {
            _foodNameLabel.Text = Loc.Get(_isCompactViewport ? "hud.top.food_short" : "hud.top.food");
            _materialsNameLabel.Text = Loc.Get(_isCompactViewport ? "hud.top.materials_short" : "hud.top.materials");
            _energyNameLabel.Text = Loc.Get(_isCompactViewport ? "hud.top.energy_short" : "hud.top.energy");
            _creditsNameLabel.Text = Loc.Get(_isCompactViewport ? "hud.top.credits_short" : "hud.top.credits");
            _eraLabel.Text = _isSpaceEra
                ? Loc.Get(_isCompactViewport ? "hud.top.era_space_short" : "hud.top.era_space")
                : Loc.Get(_isCompactViewport ? "hud.top.era_ancient_short" : "hud.top.era_ancient");
        }

        if (_scaleButtons.TryGetValue(MapScale.City, out Button? cityButton))
        {
            HudKeycapFactory.SetButtonLabel(cityButton, Loc.Get("hud.top.scale_city"));
        }

        if (_scaleButtons.TryGetValue(MapScale.StarSystem, out Button? systemButton))
        {
            HudKeycapFactory.SetButtonLabel(systemButton, Loc.Get("hud.top.scale_starsystem"));
            systemButton.TooltipText = Loc.Get("hud.top.scale_starsystem_tooltip");
        }

        if (_scaleButtons.TryGetValue(MapScale.Galaxy, out Button? galaxyButton))
        {
            HudKeycapFactory.SetButtonLabel(galaxyButton, Loc.Get("hud.top.scale_galaxy"));
            galaxyButton.TooltipText = Loc.Get("hud.top.scale_galaxy_tooltip");
        }

        if (_menuButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_menuButton, _isCompactViewport ? string.Empty : Loc.Get("hud.top.menu"));
            _menuButton.TooltipText = Loc.Get("hud.top.menu_tooltip");
        }

#if DEBUG
        if (_devToolsButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_devToolsButton, _isCompactViewport ? string.Empty : Loc.Get("devtools.pill_label"));
            _devToolsButton.TooltipText = Loc.Get("devtools.pill_tooltip");
        }
#endif
    }

    private void ApplyToolbarsLocalization()
    {
        if (_gridToggleButton is not null)
        {
            _gridToggleButton.TooltipText = Loc.Get("hud.toolbar.grid_tooltip");
            _orbitToggleButton.TooltipText = Loc.Get("hud.toolbar.orbits_tooltip");
            _viewModeToggleButton.TooltipText = Loc.Get("hud.toolbar.view_tooltip");
            _timeCycleToggleButton.TooltipText = Loc.Get("hud.toolbar.cycle_tooltip");
        }

        ApplyYieldToggleLocalization();
        ApplyCompassLocalization();

        _undoRedoDirty = true;
        SyncUndoRedoButtons();

        if (_endTurnButton is not null)
        {
            CivitasUiTheme.UpdateChamferedEndTurnButton(
                _endTurnButton,
                Loc.Get("hud.toolbar.turn"),
                Loc.Get("hud.toolbar.turn_tooltip"));
        }

        foreach ((CityBuildTool tool, Button button) in _cityToolButtons)
        {
            HudKeycapFactory.SetButtonLabel(button, Loc.Get(GetCityToolLabelKey(tool)));
            if (TryMapToolToLandmark(tool, out CityLandmarkKind landmark, out string keycap))
            {
                IGameContentCatalog catalog = _lastCityContentCatalog ?? GameContentCatalog.Default;
                button.TooltipText = Civitas.Application.Presentation.CityBuildQueuePresenter.FormatLandmarkToolTooltip(
                    landmark,
                    keycap,
                    catalog,
                    Loc);
            }
            else
            {
                button.TooltipText = Loc.Get(GetCityToolTooltipKey(tool));
            }
        }

        if (_hasRenderedSnapshot && _currentScale == MapScale.City)
        {
            UpdateCityBuildQueuePanel(_currentScale, _lastCityQueueMap, _lastCityContentCatalog);
        }

        if (_cityBackToPlanetButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_cityBackToPlanetButton, Loc.Get("hud.city.back_to_planet"));
            _cityBackToPlanetButton.TooltipText = Loc.Get("hud.city.back_to_planet_tooltip");
        }

        foreach ((SpecializedSiteKind kind, Button button) in _planetSiteButtons)
        {
            button.Text = Loc.Get(GetSiteShortLabelKey(kind));
        }

        if (_planetSiteCloseButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_planetSiteCloseButton, Loc.Get("hud.sites.hide"));
            _planetSiteCloseButton.TooltipText = Loc.Get("hud.sites.hide_tooltip");
        }
    }

    private void ApplyContextCardLocalization()
    {
        if (_settleButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_settleButton, Loc.Get("hud.context.settle"));
            _settleButton.TooltipText = Loc.Get("hud.context.settle_tooltip");
            HudKeycapFactory.SetButtonLabel(_upgradeButton, Loc.Get("hud.context.upgrade"));
            _upgradeButton.TooltipText = Loc.Get("hud.context.upgrade_tooltip");
            HudKeycapFactory.SetButtonLabel(_buildSiteToggleButton, Loc.Get("hud.context.sites"));
            _buildSiteToggleButton.TooltipText = Loc.Get("hud.context.sites_tooltip");
            HudKeycapFactory.SetButtonLabel(_fortifyUnitButton, Loc.Get("hud.context.fortify"));
            _fortifyUnitButton.TooltipText = Loc.Get("hud.context.fortify_tooltip");
        }

        foreach ((UnitKind kind, Button button) in _recruitButtons)
        {
            button.Text = Loc.Get($"hud.context.recruit.{kind}");
            button.TooltipText = FormatRecruitButtonTooltip(kind);
        }

        foreach ((string id, Button button) in _catalogRecruitButtons)
        {
            if (_catalogRecruitMetadata.TryGetValue(id, out (UnitKind Kind, string DisplayNameKey, ResourceYield Cost) meta))
            {
                string displayName = Loc.TryGet(meta.DisplayNameKey, out string localized) ? localized : id;
                button.Text = string.Create(CultureInfo.InvariantCulture, $"+ {displayName}");
                button.TooltipText = FormatRecruitButtonTooltip(meta.Kind, meta.Cost, displayName);
            }
        }
    }

    private void ApplyLedgerLocalization()
    {
        foreach (var (tab, _, slug) in LedgerTabDefinitions)
        {
            string shortText = Loc.Get($"hud.tabs.{slug}_short");
            string fullText = Loc.Get($"hud.tabs.{slug}_full");

            if (_dockTabButtons.TryGetValue(tab, out Button? dockButton))
            {
                HudKeycapFactory.SetButtonLabel(dockButton, _isCompactDock ? string.Empty : shortText);
                dockButton.TooltipText = fullText;
            }

            if (_overlayTabButtons.TryGetValue(tab, out Button? overlayButton))
            {
                HudKeycapFactory.SetButtonLabel(overlayButton, shortText);
                overlayButton.TooltipText = fullText;
            }
        }

        if (_ledgerCloseButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_ledgerCloseButton, Loc.Get("hud.ledger.close"));
            _ledgerCloseButton.TooltipText = Loc.Get("hud.ledger.close_tooltip");
        }

        if (_ledgerHintSort is not null)
        {
            HudKeycapFactory.SetKeycapHintText(_ledgerHintSort, Loc.Get("hud.ledger.hint_sort"));
            HudKeycapFactory.SetKeycapHintText(_ledgerHintFlip, Loc.Get("hud.ledger.hint_flip"));
            HudKeycapFactory.SetKeycapHintText(_ledgerHintSwitch, Loc.Get("hud.ledger.hint_switch"));
            HudKeycapFactory.SetKeycapHintText(_ledgerHintClose, Loc.Get("hud.ledger.hint_close"));
        }

        if (_ledgerTree is not null)
        {
            _ledgerTree.SetColumnTitle(0, Loc.Get("hud.ledger.col_category"));
            _ledgerTree.SetColumnTitle(1, Loc.Get("hud.ledger.col_entity"));
            _ledgerTree.SetColumnTitle(2, Loc.Get("hud.ledger.col_location"));
            _ledgerTree.SetColumnTitle(3, Loc.Get("hud.ledger.col_status"));
        }

        if (_progressionUnlockButton is not null)
        {
            _progressionUnlockButton.TooltipText = Loc.Get("hud.ledger.unlock_tooltip");
        }

        if (IsLedgerOpen)
        {
            _ledgerTitleLabel.Text = GetTabFullTitle(_activeLedgerTab);
            RenderSortedEntries();
        }
        else if (_progressionPreviewTitleLabel is not null)
        {
            _progressionPreviewTitleLabel.Text = Loc.Get("hud.ledger.preview_placeholder");
            if (_progressionUnlockButton is not null)
            {
                _progressionUnlockButton.Text = Loc.Get("hud.ledger.unlock_node");
            }
        }
    }

    private static string GetCityToolLabelKey(CityBuildTool tool) =>
        tool switch
        {
            CityBuildTool.Inspect => "hud.city.inspect",
            CityBuildTool.Road => "hud.city.road",
            CityBuildTool.Residential => "hud.city.residential",
            CityBuildTool.Commercial => "hud.city.commercial",
            CityBuildTool.Industrial => "hud.city.industrial",
            CityBuildTool.Granary => "hud.city.granary",
            CityBuildTool.Marketplace => "hud.city.market",
            CityBuildTool.Workshop => "hud.city.workshop",
            CityBuildTool.Library => "hud.city.library",
            CityBuildTool.Barracks => "hud.city.barracks",
            CityBuildTool.CityWall => "hud.city.city_wall",
            CityBuildTool.University => "hud.city.univ",
            CityBuildTool.PowerPlant => "hud.city.power_plant",
            CityBuildTool.Spaceport => "hud.city.spaceport",
            CityBuildTool.Demolish => "hud.city.clear",
            _ => "hud.city.inspect",
        };

    private static string GetCityToolTooltipKey(CityBuildTool tool) =>
        tool switch
        {
            CityBuildTool.Inspect => "hud.city.inspect_tooltip",
            CityBuildTool.Road => "hud.city.road_tooltip",
            CityBuildTool.Residential => "hud.city.residential_tooltip",
            CityBuildTool.Commercial => "hud.city.commercial_tooltip",
            CityBuildTool.Industrial => "hud.city.industrial_tooltip",
            CityBuildTool.Granary => "hud.city.granary_tooltip",
            CityBuildTool.Marketplace => "hud.city.market_tooltip",
            CityBuildTool.Workshop => "hud.city.workshop_tooltip",
            CityBuildTool.Library => "hud.city.library_tooltip",
            CityBuildTool.Barracks => "hud.city.barracks_tooltip",
            CityBuildTool.CityWall => "hud.city.city_wall_tooltip",
            CityBuildTool.University => "hud.city.univ_tooltip",
            CityBuildTool.PowerPlant => "hud.city.power_plant_tooltip",
            CityBuildTool.Spaceport => "hud.city.spaceport_tooltip",
            CityBuildTool.Demolish => "hud.city.clear_tooltip",
            _ => "hud.city.inspect_tooltip",
        };

    private static string GetSiteShortLabelKey(SpecializedSiteKind kind) =>
        kind switch
        {
            SpecializedSiteKind.Outpost => "hud.sites.outpost",
            SpecializedSiteKind.SmallCity => "hud.sites.small_city",
            SpecializedSiteKind.LargeCity => "hud.sites.large_city",
            SpecializedSiteKind.BorderPost => "hud.sites.border_post",
            SpecializedSiteKind.IndustrialDistrict => "hud.sites.industrial",
            SpecializedSiteKind.SecretResearchFacility => "hud.sites.area51",
            SpecializedSiteKind.IntelligenceHeadquarters => "hud.sites.intel_hq",
            SpecializedSiteKind.MilitaryZone => "hud.sites.military_zone",
            _ => "hud.sites.outpost",
        };
}
