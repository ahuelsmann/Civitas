using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private Control _cityToolbarDivider = null!;
    private Control _planetSiteToolbarDivider = null!;

    private void BuildCityBuildToolbar(Control root)
    {
        _cityToolbarPanel = new PanelContainer
        {
            Name = "CityBuildToolbar",
            AnchorLeft = 0.04f,
            AnchorRight = 0.96f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetTop = 60.0f,
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _cityToolbarPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 4));

        var flow = new HFlowContainer
        {
            Alignment = FlowContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        flow.AddThemeConstantOverride("h_separation", 5);
        flow.AddThemeConstantOverride("v_separation", 4);

        AddCityToolButton(flow, CityBuildTool.Inspect, Loc.Get("hud.city.inspect"), "V", Loc.Get("hud.city.inspect_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Road, Loc.Get("hud.city.road"), "4", Loc.Get("hud.city.road_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Residential, Loc.Get("hud.city.residential"), "5", Loc.Get("hud.city.residential_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Commercial, Loc.Get("hud.city.commercial"), "6", Loc.Get("hud.city.commercial_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Industrial, Loc.Get("hud.city.industrial"), "7", Loc.Get("hud.city.industrial_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Granary, Loc.Get("hud.city.granary"), "8", Loc.Get("hud.city.granary_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Marketplace, Loc.Get("hud.city.market"), "M", Loc.Get("hud.city.market_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Workshop, Loc.Get("hud.city.workshop"), "F", Loc.Get("hud.city.workshop_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Library, Loc.Get("hud.city.library"), "L", Loc.Get("hud.city.library_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Barracks, Loc.Get("hud.city.barracks"), "K", Loc.Get("hud.city.barracks_tooltip"));
        AddCityToolButton(flow, CityBuildTool.CityWall, Loc.Get("hud.city.city_wall"), "C", Loc.Get("hud.city.city_wall_tooltip"));
        AddCityToolButton(flow, CityBuildTool.University, Loc.Get("hud.city.univ"), "Y", Loc.Get("hud.city.univ_tooltip"));
        AddCityToolButton(flow, CityBuildTool.PowerPlant, Loc.Get("hud.city.power_plant"), "9", Loc.Get("hud.city.power_plant_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Spaceport, Loc.Get("hud.city.spaceport"), "P", Loc.Get("hud.city.spaceport_tooltip"));
        AddCityToolButton(flow, CityBuildTool.Demolish, Loc.Get("hud.city.clear"), "X", Loc.Get("hud.city.clear_tooltip"));

        _cityToolbarDivider = CivitasUiTheme.CreateVerticalDivider(18.0f);
        flow.AddChild(_cityToolbarDivider);

        _cityBackToPlanetButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.city.back_to_planet"),
            "1",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "CityBackToPlanetButton",
            tooltipText: Loc.Get("hud.city.back_to_planet_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_cityBackToPlanetButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        _cityBackToPlanetButton.Pressed += () => _callbacks?.JumpToScale(MapScale.Planet);
        flow.AddChild(_cityBackToPlanetButton);

        _cityToolbarPanel.AddChild(flow);
        root.AddChild(_cityToolbarPanel);
    }

    private void BuildPlanetSiteToolbar(Control root)
    {
        _planetSiteToolbarPanel = new PanelContainer
        {
            Name = "PlanetSiteBuildToolbar",
            AnchorLeft = 0.04f,
            AnchorRight = 0.96f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetTop = 60.0f,
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _planetSiteToolbarPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 4));

        var flow = new HFlowContainer
        {
            Alignment = FlowContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        flow.AddThemeConstantOverride("h_separation", 5);
        flow.AddThemeConstantOverride("v_separation", 4);

        foreach (SpecializedSiteKind kind in SpecializedSiteKindExtensions.All)
        {
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(kind);
            string shortLabel = Loc.Get(GetSiteShortLabelKey(kind));

            var button = new Button
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"PlanetSite_{kind}"),
                Text = shortLabel,
                TooltipText = FormatSiteBuildTooltip(spec, isUnlocked: true, canPlaceOnTile: true, canAfford: true),
            };
            SpecializedSiteKind capturedKind = kind;
            button.Pressed += () => _callbacks?.EstablishSpecializedSite(capturedKind);
            _planetSiteButtons[kind] = button;
            flow.AddChild(button);
        }

        _planetSiteToolbarDivider = CivitasUiTheme.CreateVerticalDivider(18.0f);
        flow.AddChild(_planetSiteToolbarDivider);

        _planetSiteCloseButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.sites.hide"),
            "Z",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "PlanetSiteCloseButton",
            tooltipText: Loc.Get("hud.sites.hide_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_planetSiteCloseButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        _planetSiteCloseButton.Pressed += ToggleSitePalette;
        flow.AddChild(_planetSiteCloseButton);

        _planetSiteToolbarPanel.AddChild(flow);
        root.AddChild(_planetSiteToolbarPanel);
    }

    private void UpdatePlanetSiteToolbar(MapScale scale, PlanetTurnSession session, HexCoord? selectedCoord)
    {
        if (_planetSiteToolbarPanel is null)
        {
            return;
        }

        _planetSiteToolbarPanel.Visible = scale == MapScale.Planet && _isSitePaletteOpen && !IsLedgerOpen;
        if (!_planetSiteToolbarPanel.Visible)
        {
            return;
        }

        float topBarBottom = GetTopBarBottomEdge();
        if (topBarBottom > 0.0f)
        {
            _planetSiteToolbarPanel.OffsetTop = MathF.Max(_isCompactViewport ? 104.0f : 60.0f, topBarBottom + 6.0f);
        }

        HexCoord targetCoord = selectedCoord ?? session.Settler.Position;
        foreach ((SpecializedSiteKind kind, Button button) in _planetSiteButtons)
        {
            SpecializedSiteSpec spec = SpecializedSiteCatalog.GetSpec(kind);
            if (session.ContentCatalog.TryGetSiteByKind(kind, out Civitas.Core.Catalogs.SiteDefinition? siteDef))
            {
                spec = new SpecializedSiteSpec(
                    kind,
                    spec.DisplayName,
                    siteDef.BuildCost,
                    siteDef.YieldBonus,
                    siteDef.WorkedTileRadius,
                    siteDef.VisionRadius,
                    siteDef.DefenseBonus,
                    siteDef.BorderTariffBonus,
                    siteDef.IsConcealed,
                    siteDef.IsRestrictedAccess,
                    spec.UpgradeTarget,
                    siteDef.MaintenanceCredits);
            }

            bool isUnlocked = session.IsSiteUnlocked(kind);
            bool canPlaceOnTile = session.CanEstablishSpecializedSite(targetCoord, kind, checkCost: false);
            bool canAfford = session.CanEstablishSpecializedSite(targetCoord, kind, checkCost: true);
            button.Text = siteDef is not null && !string.Equals(siteDef.DisplayNameKey, $"enum.site.{kind}", StringComparison.Ordinal)
                ? Loc.GetSiteName(session.ContentCatalog, kind)
                : Loc.Get(GetSiteShortLabelKey(kind));
            button.Disabled = !canAfford;
            button.TooltipText = FormatSiteBuildTooltip(spec, isUnlocked, canPlaceOnTile, canAfford, session.ContentCatalog);
            bool brass = kind is SpecializedSiteKind.SecretResearchFacility
                or SpecializedSiteKind.LargeCity
                or SpecializedSiteKind.MilitaryZone;
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: brass, padH: 8, padV: 3, fontSize: 12);
        }
    }

    private string FormatSiteBuildTooltip(SpecializedSiteSpec spec, bool isUnlocked, bool canPlaceOnTile, bool canAfford, Civitas.Core.Catalogs.IGameContentCatalog? contentCatalog = null)
    {
        var costParts = new List<string>(7);
        if (spec.BuildCost.Food > 0) costParts.Add(Loc.Format("hud.sites.cost_food", spec.BuildCost.Food));
        if (spec.BuildCost.Materials > 0) costParts.Add(Loc.Format("hud.sites.cost_mat", spec.BuildCost.Materials));
        if (spec.BuildCost.Energy > 0) costParts.Add(Loc.Format("hud.sites.cost_eng", spec.BuildCost.Energy));
        if (spec.BuildCost.SpaceMetals > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.SpaceMetals} {Loc.GetResourceName(Civitas.Core.Economy.ResourceKind.SpaceMetals)}"));
        if (spec.BuildCost.FusionFuel > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.FusionFuel} {Loc.GetResourceName(Civitas.Core.Economy.ResourceKind.FusionFuel)}"));
        if (spec.BuildCost.Exotics > 0) costParts.Add(string.Create(CultureInfo.InvariantCulture, $"{spec.BuildCost.Exotics} {Loc.GetResourceName(Civitas.Core.Economy.ResourceKind.Exotics)}"));
        if (spec.BuildCost.Credits > 0) costParts.Add(Loc.Format("hud.sites.cost_cr", spec.BuildCost.Credits));
        string costText = string.Join(", ", costParts);

        string statusNote = !isUnlocked
            ? Loc.Get("hud.sites.status_tech_locked")
            : !canPlaceOnTile
                ? Loc.Get("hud.sites.status_unoccupied")
                : !canAfford
                    ? Loc.Get("hud.sites.status_insufficient")
                    : Loc.Get("hud.sites.status_ready");
        string extra = spec.IsConcealed
            ? Loc.Get("hud.sites.extra_classified")
            : spec.BorderTariffBonus > 0
                ? Loc.Format("hud.sites.extra_tariff", spec.BorderTariffBonus)
                : spec.GarrisonUpkeepCredits > 0
                    ? Loc.Format("hud.sites.extra_upkeep", spec.GarrisonUpkeepCredits)
                    : string.Empty;

        return Loc.Format(
            "hud.sites.tooltip_format",
            Loc.GetSiteName(contentCatalog, spec.Kind),
            costText,
            spec.DefenseBonus,
            spec.VisionRadius,
            extra,
            statusNote);
    }

    private void AddCityToolButton(HFlowContainer parent, CityBuildTool tool, string label, string keycapText, string tooltip)
    {
        Button button = HudKeycapFactory.CreateKeycapButton(
            label,
            keycapText,
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: string.Create(CultureInfo.InvariantCulture, $"CityTool_{tool}"),
            tooltipText: tooltip);
        CityBuildTool captured = tool;
        button.Pressed += () => _callbacks?.SelectCityTool(captured);
        _cityToolButtons[tool] = button;
        parent.AddChild(button);
    }

    private void UpdateCityToolbar(MapScale scale, CityMap? cityMap, CityBuildTool activeTool, PlanetTurnSession? session = null)
    {
        if (_cityToolbarPanel is null)
        {
            return;
        }

        _cityToolbarPanel.Visible = scale == MapScale.City && !IsLedgerOpen;
        if (!_cityToolbarPanel.Visible)
        {
            return;
        }

        float topBarBottom = GetTopBarBottomEdge();
        if (topBarBottom > 0.0f)
        {
            _cityToolbarPanel.OffsetTop = MathF.Max(_isCompactViewport ? 104.0f : 60.0f, topBarBottom + 6.0f);
        }

        foreach ((CityBuildTool tool, Button button) in _cityToolButtons)
        {
            bool isLandmarkTool = TryMapToolToLandmark(tool, out CityLandmarkKind landmark, out string keycap);
            bool alreadyBuiltOrQueued = cityMap is not null && isLandmarkTool &&
                (cityMap.HasLandmark(landmark) || cityMap.IsLandmarkQueued(landmark));
            bool techLocked = session is not null && isLandmarkTool && !session.IsCityBuildingUnlocked(landmark);
            bool unavailableLandmark = alreadyBuiltOrQueued || techLocked;

            if (isLandmarkTool && session is not null)
            {
                string? lockedTechName = null;
                if (techLocked &&
                    session.ContentCatalog.TryGetCityBuildingByLandmark(landmark, out Civitas.Core.Catalogs.CityBuildingDefinition? def) &&
                    !string.IsNullOrWhiteSpace(def.UnlockTechId))
                {
                    lockedTechName = Loc.GetTechName(session.ContentCatalog, def.UnlockTechId);
                }

                button.TooltipText = Civitas.Application.Presentation.CityBuildQueuePresenter.FormatLandmarkToolTooltip(
                    landmark,
                    keycap,
                    session.ContentCatalog,
                    Loc,
                    lockedTechName);
            }

            HudKeycapFactory.SetButtonDisabled(button, unavailableLandmark);
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: tool == activeTool && !unavailableLandmark, brassAccent: isLandmarkTool, padH: 8, padV: 3, fontSize: 13);
        }
    }

    private static bool TryMapToolToLandmark(CityBuildTool tool, out CityLandmarkKind landmark, out string keycap)
    {
        switch (tool)
        {
            case CityBuildTool.Granary:
                landmark = CityLandmarkKind.Granary;
                keycap = "8";
                return true;
            case CityBuildTool.Marketplace:
                landmark = CityLandmarkKind.Marketplace;
                keycap = "M";
                return true;
            case CityBuildTool.Workshop:
                landmark = CityLandmarkKind.Workshop;
                keycap = "F";
                return true;
            case CityBuildTool.Library:
                landmark = CityLandmarkKind.Library;
                keycap = "L";
                return true;
            case CityBuildTool.Barracks:
                landmark = CityLandmarkKind.Barracks;
                keycap = "K";
                return true;
            case CityBuildTool.CityWall:
                landmark = CityLandmarkKind.CityWall;
                keycap = "C";
                return true;
            case CityBuildTool.University:
                landmark = CityLandmarkKind.University;
                keycap = "Y";
                return true;
            case CityBuildTool.PowerPlant:
                landmark = CityLandmarkKind.PowerPlant;
                keycap = "9";
                return true;
            case CityBuildTool.Spaceport:
                landmark = CityLandmarkKind.Spaceport;
                keycap = "P";
                return true;
            default:
                landmark = CityLandmarkKind.None;
                keycap = string.Empty;
                return false;
        }
    }

    private static int ComputeCityFingerprint(CityMap? cityMap)
    {
        if (cityMap is null)
        {
            return 0;
        }

        var hash = new HashCode();
        hash.Add(cityMap.PlanetCoord);
        hash.Add(cityMap.Population);
        hash.Add(cityMap.HasSpaceport);
        foreach (CityTileState tile in cityMap.Tiles)
        {
            if (!tile.IsEmpty)
            {
                hash.Add(tile.Coord);
                hash.Add(tile.HasRoad);
                hash.Add(tile.Zone);
                hash.Add(tile.Landmark);
                hash.Add(tile.DevelopmentLevel);
            }
        }

        hash.Add(cityMap.BuildQueue.Count);
        foreach (CityBuildQueueItem item in cityMap.BuildQueue)
        {
            hash.Add(item.Landmark);
            hash.Add(item.TargetCoord);
            hash.Add(item.RemainingTurns);
        }

        return hash.ToHashCode();
    }
}
