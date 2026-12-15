using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct SpaceHudCallbacks(
    Action BuildSpaceport,
    Action LaunchProbe,
    Action LaunchColonyShip,
    Action ToggleAutoExplore,
    Action LandColonyShip,
    Action TransitJumpGate,
    Action<HexCoord> SwitchToPlanet,
    Action SwitchToHomeSystem,
    Action? LaunchSensorBuoy = null,
    Action? LaunchMiningVessel = null,
    Action? DeploySensorBuoy = null);

/// <summary>
/// Compact Obsidian-Slate, Warm-Brass, and Cyan space operations panel anchored below the scale switcher,
/// surfacing Spaceport construction, Probe/Colony Ship launches, unit Auto-Explore/Landing/Jump-Gate commands,
/// space resource balances, and colonized planet switching without altering <see cref="CommandLedgerHud"/>.
/// </summary>
public partial class SpaceOperationsHud : CanvasLayer
{
    private SpaceHudCallbacks? _callbacks;
    private ILocalizationService? _localization;
    private ILocalizationService? _subscribedLocalization;

    private ILocalizationService Loc => _localization ??= new EmbeddedJsonLocalizationService(CivitasLanguage.English);

    private Control? _root;
    private PanelContainer _panel = null!;
    private Label _headerTitleLabel = null!;
    private Label _headerStatusLabel = null!;
    private Label _spaceMetalsLabel = null!;
    private Label _fusionFuelLabel = null!;
    private Label _exoticsLabel = null!;
    private Label _unitStatusLabel = null!;

    private Button _buildSpaceportButton = null!;
    private Button _launchProbeButton = null!;
    private Button _launchColonyButton = null!;
    private HFlowContainer _unitActionRow = null!;
    private Button _autoExploreButton = null!;
    private Button _landColonyButton = null!;
    private Button _jumpGateButton = null!;
    private HFlowContainer _planetSwitcherFlow = null!;
    private Button _returnHomeSystemButton = null!;

    private string _renderedSignature = string.Empty;
    private float _appliedTopOffset = 58.0f;
    private bool _isUltraNarrow;
    private bool _isThemeSubscribed;

    public bool ContainsPoint(Vector2 screenPosition) =>
        _panel is { Visible: true } && _panel.GetGlobalRect().HasPoint(screenPosition);

    internal Rect2? GetVisiblePanelRect() =>
        _panel is { Visible: true } && _panel.Size.Y > 0.0f
            ? _panel.GetGlobalRect()
            : null;

    internal void SetTopOffset(float topOffset)
    {
        if (_panel is null || !float.IsFinite(topOffset))
        {
            return;
        }

        if (MathF.Abs(topOffset - _appliedTopOffset) < 0.5f &&
            MathF.Abs(_panel.OffsetTop - topOffset) < 0.5f)
        {
            return;
        }

        _appliedTopOffset = topOffset;
        _panel.OffsetTop = topOffset;
    }

    internal void SetLocalizationService(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (ReferenceEquals(_localization, localization) && _subscribedLocalization is not null)
        {
            return;
        }

        UnsubscribeFromLocalization();
        _localization = localization;
        if (IsInsideTree())
        {
            SubscribeToLocalization();
            ApplyLocalization();
        }
    }

    internal void Initialize(SpaceHudCallbacks callbacks)
    {
        _callbacks = callbacks;
    }

    public override void _EnterTree()
    {
        SubscribeToLocalization();
        SubscribeToThemeChanges();
        ApplyLocalization();
    }

    public override void _ExitTree()
    {
        UnsubscribeFromLocalization();
        UnsubscribeFromThemeChanges();
    }

    private void SubscribeToLocalization()
    {
        ILocalizationService target = Loc;
        if (ReferenceEquals(_subscribedLocalization, target))
        {
            return;
        }

        UnsubscribeFromLocalization();
        _subscribedLocalization = target;
        _subscribedLocalization.LanguageChanged += OnLanguageChanged;
    }

    private void UnsubscribeFromLocalization()
    {
        if (_subscribedLocalization is not null)
        {
            _subscribedLocalization.LanguageChanged -= OnLanguageChanged;
            _subscribedLocalization = null;
        }
    }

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
        _renderedSignature = string.Empty;
        if (_panel is null)
        {
            return;
        }

        HudKeycapFactory.SetButtonLabel(_buildSpaceportButton, _isUltraNarrow ? string.Empty : Loc.Get("space.btn_spaceport"));
        _buildSpaceportButton.TooltipText = Loc.Get("space.btn_spaceport_tooltip");
        HudKeycapFactory.SetButtonLabel(_launchProbeButton, _isUltraNarrow ? string.Empty : Loc.Get("space.btn_probe"));
        _launchProbeButton.TooltipText = Loc.Get("space.btn_probe_tooltip");
        HudKeycapFactory.SetButtonLabel(_launchColonyButton, _isUltraNarrow ? string.Empty : Loc.Get("space.btn_colony"));
        _launchColonyButton.TooltipText = Loc.Get("space.btn_colony_tooltip");
        _autoExploreButton.TooltipText = Loc.Get("space.btn_auto_tooltip");
        HudKeycapFactory.SetButtonLabel(_landColonyButton, _isUltraNarrow ? string.Empty : Loc.Get("space.btn_land"));
        _landColonyButton.TooltipText = Loc.Get("space.btn_land_tooltip");
        _jumpGateButton.TooltipText = Loc.Get("space.btn_gate_tooltip");
        _returnHomeSystemButton.Text = Loc.Get("space.btn_sol_system");
        _returnHomeSystemButton.TooltipText = Loc.Get("space.btn_sol_system_tooltip");
        ApplyExpandedLocalization();
    }

    public override void _Ready()
    {
        var root = new Control
        {
            Name = "SpaceHudRoot",
            Theme = CivitasUiTheme.SharedHudTheme,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _root = root;
        root.Resized += UpdateResponsiveWidth;
        AddChild(root);

        _panel = new PanelContainer
        {
            Name = "SpaceOperationsPanel",
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = -340.0f,
            OffsetRight = -10.0f,
            OffsetTop = 58.0f,
            GrowHorizontal = Control.GrowDirection.Begin,
            CustomMinimumSize = new Vector2(330.0f, 0.0f),
            ClipContents = true,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _panel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 10, marginV: 7));

        var vbox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        vbox.AddThemeConstantOverride("separation", 5);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _headerTitleLabel = new Label
        {
            Text = "Earth (Homeworld)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _headerTitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _headerTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _headerStatusLabel = new Label
        {
            Text = "No Spaceport",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _headerStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        _headerStatusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        headerRow.AddChild(_headerTitleLabel);
        headerRow.AddChild(_headerStatusLabel);

        var resourceRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        resourceRow.AddThemeConstantOverride("h_separation", 8);
        resourceRow.AddThemeConstantOverride("v_separation", 2);
        _spaceMetalsLabel = CreateResourceLabel(CivitasUiTheme.CyanAccent);
        _fusionFuelLabel = CreateResourceLabel(CivitasUiTheme.BrassAccent);
        _exoticsLabel = CreateResourceLabel(CivitasUiTheme.ExoticsAccent);
        resourceRow.AddChild(_spaceMetalsLabel);
        resourceRow.AddChild(_fusionFuelLabel);
        resourceRow.AddChild(_exoticsLabel);

        var launchRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        launchRow.AddThemeConstantOverride("h_separation", 5);
        launchRow.AddThemeConstantOverride("v_separation", 4);

        _buildSpaceportButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_spaceport"),
            "K",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "BuildSpaceportButton",
            tooltipText: Loc.Get("space.btn_spaceport_tooltip"));
        _buildSpaceportButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_buildSpaceportButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        _buildSpaceportButton.Pressed += () => _callbacks?.BuildSpaceport();

        _launchProbeButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_probe"),
            "P",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "LaunchProbeButton",
            tooltipText: Loc.Get("space.btn_probe_tooltip"));
        _launchProbeButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_launchProbeButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        _launchProbeButton.Pressed += () => _callbacks?.LaunchProbe();

        _launchColonyButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_colony"),
            "C",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "LaunchColonyButton",
            tooltipText: Loc.Get("space.btn_colony_tooltip"));
        _launchColonyButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_launchColonyButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        _launchColonyButton.Pressed += () => _callbacks?.LaunchColonyShip();

        launchRow.AddChild(_buildSpaceportButton);
        launchRow.AddChild(_launchProbeButton);
        launchRow.AddChild(_launchColonyButton);
        BuildExpandedLaunchButtons(launchRow);

        _unitStatusLabel = new Label
        {
            Text = string.Empty,
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitStatusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _unitActionRow = new HFlowContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitActionRow.AddThemeConstantOverride("h_separation", 5);
        _unitActionRow.AddThemeConstantOverride("v_separation", 4);

        _autoExploreButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_auto"),
            "X",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "AutoExploreButton",
            tooltipText: Loc.Get("space.btn_auto_tooltip"));
        _autoExploreButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _autoExploreButton.Pressed += () => _callbacks?.ToggleAutoExplore();

        _landColonyButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_land"),
            "L",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "LandColonyButton",
            tooltipText: Loc.Get("space.btn_land_tooltip"));
        _landColonyButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_landColonyButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        _landColonyButton.Pressed += () => _callbacks?.LandColonyShip();

        _jumpGateButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_gate"),
            "J",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "JumpGateButton",
            tooltipText: Loc.Get("space.btn_gate_tooltip"));
        _jumpGateButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_jumpGateButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        _jumpGateButton.Pressed += () => _callbacks?.TransitJumpGate();

        _unitActionRow.AddChild(_autoExploreButton);
        _unitActionRow.AddChild(_landColonyButton);
        _unitActionRow.AddChild(_jumpGateButton);
        BuildExpandedUnitActionButtons(_unitActionRow);

        _planetSwitcherFlow = new HFlowContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _planetSwitcherFlow.AddThemeConstantOverride("h_separation", 4);
        _planetSwitcherFlow.AddThemeConstantOverride("v_separation", 3);

        _returnHomeSystemButton = new Button
        {
            Name = "ReturnHomeSystemButton",
            Text = Loc.Get("space.btn_sol_system"),
            Visible = false,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            TooltipText = Loc.Get("space.btn_sol_system_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_returnHomeSystemButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        _returnHomeSystemButton.Pressed += () => _callbacks?.SwitchToHomeSystem();

        vbox.AddChild(headerRow);
        vbox.AddChild(resourceRow);
        vbox.AddChild(launchRow);
        vbox.AddChild(_unitStatusLabel);
        vbox.AddChild(_unitActionRow);
        vbox.AddChild(_planetSwitcherFlow);
        vbox.AddChild(_returnHomeSystemButton);

        var scroll = new ScrollContainer
        {
            Name = "SpaceHudScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Disabled,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        scroll.AddChild(vbox);
        _panel.AddChild(scroll);
        root.AddChild(_panel);
        UpdateResponsiveWidth();
    }

    private void UpdateResponsiveWidth()
    {
        if (_panel is null)
        {
            return;
        }

        float viewportWidth = _root?.Size.X > 0.0f
            ? _root.Size.X
            : GetViewport().GetVisibleRect().Size.X;
        float width = viewportWidth > 0.0f
            ? MathF.Max(0.0f, MathF.Min(330.0f, viewportWidth - 20.0f))
            : 330.0f;
        bool ultraNarrow = viewportWidth > 0.0f && viewportWidth < 260.0f;
        if (_isUltraNarrow != ultraNarrow)
        {
            _isUltraNarrow = ultraNarrow;
            ApplyLocalization();
        }

        _panel.CustomMinimumSize = new Vector2(width, 0.0f);
        _panel.OffsetLeft = -(width + 10.0f);
        _panel.OffsetRight = -10.0f;
    }

    internal void UpdateState(
        MultiScaleCampaignSession campaign,
        MapScale activeScale,
        int? selectedSpaceUnitId,
        bool isLedgerOpen)
    {
        if (_panel is null)
        {
            return;
        }

        _panel.Visible = !isLedgerOpen && activeScale != MapScale.City;
        if (!_panel.Visible)
        {
            return;
        }

        ResourceYield stock = campaign.EmpireStockpile.ToYield();
        ResourceYield yield = campaign.CalculateCombinedTurnYield();
        bool hasSettlementOnActive =
            campaign.ActivePlanetSession.CountSettlements(SettlementStage.PioneerCamp) +
            campaign.ActivePlanetSession.CountSettlements(SettlementStage.City) > 0;
        bool canBuildSpaceport =
            !campaign.ActivePlanetSession.HasSpaceport &&
            hasSettlementOnActive &&
            SpaceUnitCostsAndSpecs.CanAfford(campaign.EmpireStockpile, SpaceUnitCostsAndSpecs.SpaceportBuildCost);
        bool homeHasSpaceport = campaign.HomePlanetSession.HasSpaceport || campaign.HomeStarSystemSession.HasSpaceport;
        IGameContentCatalog spaceCatalog = campaign.HomeStarSystemSession.ContentCatalog;
        ResourceYield probeCost = GameContentCatalog.TryResolveSpaceUnit(spaceCatalog, SpaceUnitKind.SpaceProbe, out UnitDefinition? probeDef)
            ? probeDef.RecruitmentCost
            : SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost;
        ResourceYield colonyCost = GameContentCatalog.TryResolveSpaceUnit(spaceCatalog, SpaceUnitKind.ColonyShip, out UnitDefinition? colonyDef)
            ? colonyDef.RecruitmentCost
            : SpaceUnitCostsAndSpecs.ColonyShipLaunchCost;
        bool canLaunchProbe = campaign.CanLaunchSpaceUnit(SpaceUnitKind.SpaceProbe);
        bool canLaunchColony = campaign.CanLaunchSpaceUnit(SpaceUnitKind.ColonyShip);
        bool canLaunchBuoy = campaign.CanLaunchSpaceUnit(SpaceUnitKind.SensorBuoy);
        bool canLaunchMiner = campaign.CanLaunchSpaceUnit(SpaceUnitKind.MiningVessel);

        SpaceUnitState? selectedUnit = ResolveSelectedUnit(campaign, activeScale, selectedSpaceUnitId);
        bool canLand = activeScale == MapScale.StarSystem &&
                       selectedUnit is not null &&
                       campaign.ActiveStarSystemSession.CanLandColonyShip(selectedUnit.Id);
        bool canDeploy = selectedUnit is not null &&
                         (activeScale == MapScale.StarSystem
                             ? campaign.ActiveStarSystemSession.CanDeploySensorBuoy(selectedUnit.Id)
                             : activeScale == MapScale.Galaxy && campaign.GalaxySession.CanDeploySensorBuoy(selectedUnit.Id));
        bool canJumpGate = CanUseJumpGate(campaign, activeScale, selectedUnit);
        IReadOnlyList<AvailablePlanetSummary> planets = campaign.GetAvailablePlanets();
        bool isOuterSystem = campaign.ActiveStarSystemCoord != campaign.GalaxySession.Map.HomeSystemCoord;

        string signature = string.Create(
            CultureInfo.InvariantCulture,
            $"{activeScale}|{campaign.ActivePlanetDescriptor.Name}|{campaign.IsOnHomePlanet}|{campaign.ActivePlanetSession.HasSpaceport}|{homeHasSpaceport}|{stock.SpaceMetals}/{yield.SpaceMetals}|{stock.FusionFuel}/{yield.FusionFuel}|{stock.Exotics}/{yield.Exotics}|{canBuildSpaceport}|{canLaunchProbe}|{canLaunchColony}|{canLaunchBuoy}|{canLaunchMiner}|{probeCost.Materials}/{probeCost.Energy}/{probeCost.Credits}/{probeCost.FusionFuel}/{probeCost.SpaceMetals}/{probeCost.Exotics}|{colonyCost.Materials}/{colonyCost.Energy}/{colonyCost.Credits}/{colonyCost.FusionFuel}/{colonyCost.SpaceMetals}/{colonyCost.Exotics}|{selectedUnit?.Id ?? -1}|{selectedUnit?.Position.Q ?? 0},{selectedUnit?.Position.R ?? 0}|{selectedUnit?.MovementPoints ?? -1}|{selectedUnit?.AutoExplore ?? false}|{selectedUnit?.IsDeployed ?? false}|{canLand}|{canDeploy}|{canJumpGate}|{planets.Count}|{campaign.ActivePlanetCoord.Q},{campaign.ActivePlanetCoord.R}|{isOuterSystem}");

        if (string.Equals(signature, _renderedSignature, StringComparison.Ordinal))
        {
            return;
        }

        _renderedSignature = signature;

        string activeSystemName = campaign.Universe.FindStarSystem(campaign.ActiveStarSystemCoord)?.Name ?? (isOuterSystem ? Loc.Get("space.header_outer_system") : "Sol");
        bool isColonizedBody = campaign.ActiveStarSystemSession.ColonizedPlanets.ContainsKey(campaign.ActivePlanetCoord);
        _headerTitleLabel.Text = activeScale switch
        {
            MapScale.Planet => campaign.IsOnHomePlanet
                ? Loc.Get("space.header_homeworld")
                : Loc.Format(
                    "space.header_planet",
                    Loc.GetCelestialBodyName(campaign.ActivePlanetDescriptor.Name),
                    Loc.Get(isColonizedBody ? "space.header_colony" : "space.header_surface")),
            MapScale.StarSystem => Loc.Format("space.header_starsystem", activeSystemName),
            _ => Loc.Get("space.header_galaxy"),
        };
        _headerStatusLabel.Text = Loc.Get(homeHasSpaceport ? "space.status_online" : "space.status_offline");
        _headerStatusLabel.AddThemeColorOverride(
            "font_color",
            homeHasSpaceport ? CivitasUiTheme.CyanAccent : CivitasUiTheme.BrassAccent);

        _spaceMetalsLabel.Text = Loc.Format("space.metals", stock.SpaceMetals, yield.SpaceMetals);
        _fusionFuelLabel.Text = Loc.Format("space.fuel", stock.FusionFuel, yield.FusionFuel);
        _exoticsLabel.Text = Loc.Format("space.exotics", stock.Exotics, yield.Exotics);

        HudKeycapFactory.SetButtonDisabled(_buildSpaceportButton, !canBuildSpaceport);
        HudKeycapFactory.SetButtonDisabled(_launchProbeButton, !canLaunchProbe);
        HudKeycapFactory.SetButtonDisabled(_launchColonyButton, !canLaunchColony);
        UpdateExpandedSpaceButtons(spaceCatalog, canLaunchBuoy, canLaunchMiner, selectedUnit, canDeploy);
        _launchProbeButton.TooltipText = probeCost == SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost
            ? Loc.Get("space.btn_probe_tooltip")
            : FormatSpaceLaunchTooltip(Loc.Get("space.btn_probe"), "P", probeCost);
        _launchColonyButton.TooltipText = colonyCost == SpaceUnitCostsAndSpecs.ColonyShipLaunchCost
            ? Loc.Get("space.btn_colony_tooltip")
            : FormatSpaceLaunchTooltip(Loc.Get("space.btn_colony"), "C", colonyCost);

        if (selectedUnit is not null)
        {
            (int uCol, int uRow) = selectedUnit.Position.ToOffset();
            _unitStatusLabel.Visible = true;
            _unitStatusLabel.Text = Loc.Format(
                "space.unit_status",
                Loc.GetSpaceUnitName(campaign.ContentCatalog, selectedUnit.Kind, selectedUnit.OwnerCivId, selectedUnit.Scale),
                uCol,
                uRow,
                selectedUnit.MovementPoints,
                selectedUnit.MaxMovementPoints);
            _unitActionRow.Visible = true;

            HudKeycapFactory.SetButtonDisabled(_autoExploreButton, selectedUnit.IsDeployed);
            HudKeycapFactory.SetButtonLabel(_autoExploreButton, _isUltraNarrow ? string.Empty : Loc.Get(selectedUnit.AutoExplore ? "space.btn_auto_on" : "space.btn_auto"));
            CivitasUiTheme.ApplyPillButtonTheme(
                _autoExploreButton,
                isActive: selectedUnit.AutoExplore,
                brassAccent: false,
                padH: 7,
                padV: 3,
                fontSize: 12);
            HudKeycapFactory.SetButtonDisabled(_landColonyButton, !canLand);
            HudKeycapFactory.SetButtonDisabled(_jumpGateButton, !canJumpGate);
            HudKeycapFactory.SetButtonLabel(_jumpGateButton, _isUltraNarrow ? string.Empty : Loc.Get(activeScale == MapScale.Galaxy ? "space.btn_enter" : "space.btn_gate"));
        }
        else
        {
            _unitStatusLabel.Visible = activeScale != MapScale.Planet;
            if (activeScale != MapScale.Planet)
            {
                int unitCount = activeScale == MapScale.StarSystem
                    ? campaign.ActiveStarSystemSession.Units.Count
                    : campaign.GalaxySession.Units.Count;
                _unitStatusLabel.Text = unitCount > 0
                    ? Loc.Format("space.active_craft", unitCount)
                    : Loc.Get("space.launch_prompt");
            }

            _unitActionRow.Visible = false;
        }

        RebuildPlanetSwitcher(campaign, activeScale, planets);
        _returnHomeSystemButton.Visible = isOuterSystem;
    }

    private void RebuildPlanetSwitcher(
        MultiScaleCampaignSession campaign,
        MapScale activeScale,
        IReadOnlyList<AvailablePlanetSummary> planets)
    {
        foreach (Node child in _planetSwitcherFlow.GetChildren())
        {
            _planetSwitcherFlow.RemoveChild(child);
            child.QueueFree();
        }

        if (planets.Count <= 1)
        {
            _planetSwitcherFlow.Visible = false;
            return;
        }

        _planetSwitcherFlow.Visible = true;
        foreach (AvailablePlanetSummary planet in planets)
        {
            bool isSelected = activeScale == MapScale.Planet && planet.SystemCoord == campaign.ActivePlanetCoord;
            var btn = new Button
            {
                Text = planet.Descriptor.Name,
                TooltipText = Loc.Format(
                    "space.switch_planet_tooltip",
                    planet.Descriptor.Name,
                    Loc.GetPlanetArchetypeName(
                        planet.Session.ContentCatalog,
                        planet.Descriptor.Kind,
                        planet.Descriptor.BodyKind ?? planet.Session.BodyKind,
                        planet.Descriptor.ArchetypeId ?? planet.Session.PlanetArchetypeId)),
            };
            CivitasUiTheme.ApplyPillButtonTheme(btn, isActive: isSelected, brassAccent: !planet.IsHomeworld, padH: 7, padV: 3, fontSize: 12);
            HexCoord capturedCoord = planet.SystemCoord;
            btn.Pressed += () => _callbacks?.SwitchToPlanet(capturedCoord);
            _planetSwitcherFlow.AddChild(btn);
        }
    }

    private static SpaceUnitState? ResolveSelectedUnit(
        MultiScaleCampaignSession campaign,
        MapScale activeScale,
        int? selectedUnitId)
    {
        if (!selectedUnitId.HasValue)
        {
            return null;
        }

        return activeScale switch
        {
            MapScale.StarSystem => campaign.ActiveStarSystemSession.TryGetUnit(selectedUnitId.Value, out SpaceUnitState? sysUnit) ? sysUnit : null,
            MapScale.Galaxy => campaign.GalaxySession.TryGetUnit(selectedUnitId.Value, out SpaceUnitState? galUnit) ? galUnit : null,
            _ => null,
        };
    }

    private static bool CanUseJumpGate(MultiScaleCampaignSession campaign, MapScale activeScale, SpaceUnitState? unit)
    {
        if (unit is null || unit.IsDeployed)
        {
            return false;
        }

        if (activeScale == MapScale.StarSystem)
        {
            return campaign.ActiveStarSystemSession.Fog.GetVisibility(unit.Position) != VisibilityState.Unexplored &&
                   campaign.ActiveStarSystemSession.Map.GetObject(unit.Position) == SpaceObjectKind.JumpGate;
        }

        if (activeScale == MapScale.Galaxy)
        {
            return campaign.GalaxySession.Fog.GetVisibility(unit.Position) != VisibilityState.Unexplored &&
                   campaign.GalaxySession.Map.GetObject(unit.Position) == SpaceObjectKind.StarSystem;
        }

        return false;
    }
}
