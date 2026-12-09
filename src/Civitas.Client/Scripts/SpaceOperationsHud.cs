using System.Globalization;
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
    Action SwitchToHomeSystem);

/// <summary>
/// Compact Obsidian-Slate, Warm-Brass, and Cyan space operations panel anchored below the scale switcher,
/// surfacing Spaceport construction, Probe/Colony Ship launches, unit Auto-Explore/Landing/Jump-Gate commands,
/// space resource balances, and colonized planet switching without altering <see cref="CommandLedgerHud"/>.
/// </summary>
public partial class SpaceOperationsHud : CanvasLayer
{
    private SpaceHudCallbacks? _callbacks;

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
    private HBoxContainer _unitActionRow = null!;
    private Button _autoExploreButton = null!;
    private Button _landColonyButton = null!;
    private Button _jumpGateButton = null!;
    private HFlowContainer _planetSwitcherFlow = null!;
    private Button _returnHomeSystemButton = null!;

    private string _renderedSignature = string.Empty;

    internal void Initialize(SpaceHudCallbacks callbacks)
    {
        _callbacks = callbacks;
    }

    public override void _Ready()
    {
        var root = new Control
        {
            Name = "SpaceHudRoot",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        root.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(root);

        _panel = new PanelContainer
        {
            Name = "SpaceOperationsPanel",
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = -396.0f,
            OffsetRight = -14.0f,
            OffsetTop = 74.0f,
            GrowHorizontal = Control.GrowDirection.Begin,
            CustomMinimumSize = new Vector2(382.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _panel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 12, marginV: 9));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 6);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        _headerTitleLabel = new Label
        {
            Text = "Earth (Homeworld)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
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

        var resourceRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        resourceRow.AddThemeConstantOverride("separation", 10);
        _spaceMetalsLabel = CreateResourceLabel(CivitasUiTheme.CyanAccent);
        _fusionFuelLabel = CreateResourceLabel(CivitasUiTheme.BrassAccent);
        _exoticsLabel = CreateResourceLabel(new Color(0.75f, 0.52f, 0.99f));
        resourceRow.AddChild(_spaceMetalsLabel);
        resourceRow.AddChild(_fusionFuelLabel);
        resourceRow.AddChild(_exoticsLabel);

        var launchRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        launchRow.AddThemeConstantOverride("separation", 6);

        _buildSpaceportButton = HudKeycapFactory.CreateKeycapButton(
            "Spaceport",
            "K",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            name: "BuildSpaceportButton",
            tooltipText: "Build orbital Spaceport on settled planet (Cost: 8 Materials, 4 Energy) [K]");
        _buildSpaceportButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_buildSpaceportButton, isActive: false, brassAccent: true, padH: 8, padV: 4, fontSize: 13);
        _buildSpaceportButton.Pressed += () => _callbacks?.BuildSpaceport();

        _launchProbeButton = HudKeycapFactory.CreateKeycapButton(
            "Probe",
            "P",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            name: "LaunchProbeButton",
            tooltipText: "Launch Space Probe into Earth orbit (Cost: 6 Mat, 3 Eng, 8 Cr) [P]");
        _launchProbeButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_launchProbeButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13);
        _launchProbeButton.Pressed += () => _callbacks?.LaunchProbe();

        _launchColonyButton = HudKeycapFactory.CreateKeycapButton(
            "Colony",
            "C",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            name: "LaunchColonyButton",
            tooltipText: "Launch Colony Ship into Earth orbit (Cost: 10 Mat, 4 Eng, 2 Fuel, 15 Cr) [C]");
        _launchColonyButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_launchColonyButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13);
        _launchColonyButton.Pressed += () => _callbacks?.LaunchColonyShip();

        launchRow.AddChild(_buildSpaceportButton);
        launchRow.AddChild(_launchProbeButton);
        launchRow.AddChild(_launchColonyButton);

        _unitStatusLabel = new Label
        {
            Text = string.Empty,
            Visible = false,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitStatusLabel.AddThemeFontSizeOverride("font_size", 12);
        _unitStatusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _unitActionRow = new HBoxContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _unitActionRow.AddThemeConstantOverride("separation", 6);

        _autoExploreButton = HudKeycapFactory.CreateKeycapButton(
            "Auto",
            "X",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            name: "AutoExploreButton",
            tooltipText: "Toggle automatic Fog frontier exploration on End Turn [X]");
        _autoExploreButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _autoExploreButton.Pressed += () => _callbacks?.ToggleAutoExplore();

        _landColonyButton = HudKeycapFactory.CreateKeycapButton(
            "Land",
            "L",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            name: "LandColonyButton",
            tooltipText: "Land Colony Ship on revealed Moon or Planet to colonize it [L]");
        _landColonyButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_landColonyButton, isActive: false, brassAccent: true, padH: 8, padV: 4, fontSize: 13);
        _landColonyButton.Pressed += () => _callbacks?.LandColonyShip();

        _jumpGateButton = HudKeycapFactory.CreateKeycapButton(
            "Gate",
            "J",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 13,
            name: "JumpGateButton",
            tooltipText: "Transit Jump Gate between Star System and Galaxy [J]");
        _jumpGateButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_jumpGateButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 13);
        _jumpGateButton.Pressed += () => _callbacks?.TransitJumpGate();

        _unitActionRow.AddChild(_autoExploreButton);
        _unitActionRow.AddChild(_landColonyButton);
        _unitActionRow.AddChild(_jumpGateButton);

        _planetSwitcherFlow = new HFlowContainer
        {
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _planetSwitcherFlow.AddThemeConstantOverride("h_separation", 5);
        _planetSwitcherFlow.AddThemeConstantOverride("v_separation", 4);

        _returnHomeSystemButton = new Button
        {
            Name = "ReturnHomeSystemButton",
            Text = "Sol System",
            Visible = false,
            TooltipText = "Switch back to Sol Home Star System",
        };
        CivitasUiTheme.ApplyPillButtonTheme(_returnHomeSystemButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 12);
        _returnHomeSystemButton.Pressed += () => _callbacks?.SwitchToHomeSystem();

        vbox.AddChild(headerRow);
        vbox.AddChild(resourceRow);
        vbox.AddChild(launchRow);
        vbox.AddChild(_unitStatusLabel);
        vbox.AddChild(_unitActionRow);
        vbox.AddChild(_planetSwitcherFlow);
        vbox.AddChild(_returnHomeSystemButton);

        _panel.AddChild(vbox);
        root.AddChild(_panel);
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
        bool canLaunchProbe = homeHasSpaceport &&
                              SpaceUnitCostsAndSpecs.CanAfford(campaign.EmpireStockpile, SpaceUnitCostsAndSpecs.SpaceProbeLaunchCost);
        bool canLaunchColony = homeHasSpaceport &&
                               SpaceUnitCostsAndSpecs.CanAfford(campaign.EmpireStockpile, SpaceUnitCostsAndSpecs.ColonyShipLaunchCost);

        SpaceUnitState? selectedUnit = ResolveSelectedUnit(campaign, activeScale, selectedSpaceUnitId);
        bool canLand = activeScale == MapScale.StarSystem &&
                       selectedUnit is not null &&
                       campaign.ActiveStarSystemSession.CanLandColonyShip(selectedUnit.Id);
        bool canJumpGate = CanUseJumpGate(campaign, activeScale, selectedUnit);
        IReadOnlyList<AvailablePlanetSummary> planets = campaign.GetAvailablePlanets();
        bool isOuterSystem = campaign.ActiveStarSystemCoord != campaign.GalaxySession.Map.HomeSystemCoord;

        string signature = string.Create(
            CultureInfo.InvariantCulture,
            $"{activeScale}|{campaign.ActivePlanetDescriptor.Name}|{campaign.IsOnHomePlanet}|{campaign.ActivePlanetSession.HasSpaceport}|{homeHasSpaceport}|{stock.SpaceMetals}/{yield.SpaceMetals}|{stock.FusionFuel}/{yield.FusionFuel}|{stock.Exotics}/{yield.Exotics}|{canBuildSpaceport}|{canLaunchProbe}|{canLaunchColony}|{selectedUnit?.Id ?? -1}|{selectedUnit?.Position.Q ?? 0},{selectedUnit?.Position.R ?? 0}|{selectedUnit?.MovementPoints ?? -1}|{selectedUnit?.AutoExplore ?? false}|{canLand}|{canJumpGate}|{planets.Count}|{campaign.ActivePlanetCoord.Q},{campaign.ActivePlanetCoord.R}|{isOuterSystem}");

        if (string.Equals(signature, _renderedSignature, StringComparison.Ordinal))
        {
            return;
        }

        _renderedSignature = signature;

        string activeSystemName = campaign.Universe.FindStarSystem(campaign.ActiveStarSystemCoord)?.Name ?? (isOuterSystem ? "Outer Star System" : "Sol");
        bool isColonizedBody = campaign.ActiveStarSystemSession.ColonizedPlanets.ContainsKey(campaign.ActivePlanetCoord);
        _headerTitleLabel.Text = activeScale switch
        {
            MapScale.Planet => campaign.IsOnHomePlanet
                ? "Earth (Homeworld)"
                : string.Create(
                    CultureInfo.InvariantCulture,
                    $"{campaign.ActivePlanetDescriptor.Name} ({(isColonizedBody ? "Colony" : "Surface")})"),
            MapScale.StarSystem => string.Create(CultureInfo.InvariantCulture, $"{activeSystemName} Star System"),
            _ => "Galactic Sector",
        };
        _headerStatusLabel.Text = homeHasSpaceport ? "Spaceport Online" : "No Spaceport";
        _headerStatusLabel.AddThemeColorOverride(
            "font_color",
            homeHasSpaceport ? CivitasUiTheme.CyanAccent : CivitasUiTheme.BrassAccent);

        _spaceMetalsLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Metals {stock.SpaceMetals} (+{yield.SpaceMetals})");
        _fusionFuelLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Fuel {stock.FusionFuel} (+{yield.FusionFuel})");
        _exoticsLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Exotics {stock.Exotics} (+{yield.Exotics})");

        HudKeycapFactory.SetButtonDisabled(_buildSpaceportButton, !canBuildSpaceport);
        HudKeycapFactory.SetButtonDisabled(_launchProbeButton, !canLaunchProbe);
        HudKeycapFactory.SetButtonDisabled(_launchColonyButton, !canLaunchColony);

        if (selectedUnit is not null)
        {
            (int uCol, int uRow) = selectedUnit.Position.ToOffset();
            _unitStatusLabel.Visible = true;
            _unitStatusLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"{selectedUnit.Kind.GetDisplayName()} ({uCol}, {uRow}) · MP {selectedUnit.MovementPoints}/{selectedUnit.MaxMovementPoints} · Hold RMB Drag Move");
            _unitActionRow.Visible = true;

            HudKeycapFactory.SetButtonDisabled(_autoExploreButton, false);
            HudKeycapFactory.SetButtonLabel(_autoExploreButton, selectedUnit.AutoExplore ? "Auto: ON" : "Auto");
            CivitasUiTheme.ApplyPillButtonTheme(
                _autoExploreButton,
                isActive: selectedUnit.AutoExplore,
                brassAccent: false,
                padH: 8,
                padV: 4,
                fontSize: 13);
            HudKeycapFactory.SetButtonDisabled(_landColonyButton, !canLand);
            HudKeycapFactory.SetButtonDisabled(_jumpGateButton, !canJumpGate);
            HudKeycapFactory.SetButtonLabel(_jumpGateButton, activeScale == MapScale.Galaxy ? "Enter" : "Gate");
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
                    ? string.Create(CultureInfo.InvariantCulture, $"{unitCount} active spacecraft — LMB click a ship to command.")
                    : "Build Spaceport [K] & launch Probe [P] or Colony Ship [C].";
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
                TooltipText = string.Create(
                    CultureInfo.InvariantCulture,
                    $"Switch to {planet.Descriptor.Name} ({planet.Descriptor.Kind})"),
            };
            CivitasUiTheme.ApplyPillButtonTheme(btn, isActive: isSelected, brassAccent: !planet.IsHomeworld, padH: 8, padV: 3, fontSize: 12);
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
        if (unit is null)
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

    private static Label CreateResourceLabel(Color color)
    {
        var label = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 12);
        label.AddThemeColorOverride("font_color", color);
        return label;
    }
}
