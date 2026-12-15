using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Catalogs;
using Civitas.Core.Economy;
using Civitas.Core.Space;
using Godot;

namespace Civitas.Client;

public partial class SpaceOperationsHud
{
    private Button? _launchBuoyButton;
    private Button? _launchMinerButton;
    private Button? _deployBuoyButton;

    private void BuildExpandedLaunchButtons(HFlowContainer launchRow)
    {
        _launchBuoyButton = new Button
        {
            Name = "LaunchSensorBuoyButton",
            Text = Loc.Get("space.btn_buoy"),
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        CivitasUiTheme.ApplyPillButtonTheme(_launchBuoyButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        _launchBuoyButton.Pressed += () => _callbacks?.LaunchSensorBuoy?.Invoke();

        _launchMinerButton = new Button
        {
            Name = "LaunchMiningVesselButton",
            Text = Loc.Get("space.btn_miner"),
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        CivitasUiTheme.ApplyPillButtonTheme(_launchMinerButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        _launchMinerButton.Pressed += () => _callbacks?.LaunchMiningVessel?.Invoke();

        launchRow.AddChild(_launchBuoyButton);
        launchRow.AddChild(_launchMinerButton);
    }

    private void BuildExpandedUnitActionButtons(HFlowContainer unitActionRow)
    {
        _deployBuoyButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("space.btn_deploy"),
            "E",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 7,
            padV: 3,
            fontSize: 12,
            keycapFontSize: 11,
            name: "DeploySensorBuoyButton",
            tooltipText: Loc.Get("space.btn_deploy_tooltip"));
        _deployBuoyButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        _deployBuoyButton.Visible = false;
        CivitasUiTheme.ApplyPillButtonTheme(_deployBuoyButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        _deployBuoyButton.Pressed += () => _callbacks?.DeploySensorBuoy?.Invoke();

        unitActionRow.AddChild(_deployBuoyButton);
    }

    private void ApplyExpandedLocalization()
    {
        if (_launchBuoyButton is not null)
        {
            _launchBuoyButton.Text = Loc.Get("space.btn_buoy");
        }

        if (_launchMinerButton is not null)
        {
            _launchMinerButton.Text = Loc.Get("space.btn_miner");
        }

        if (_deployBuoyButton is not null)
        {
            HudKeycapFactory.SetButtonLabel(_deployBuoyButton, _isUltraNarrow ? string.Empty : Loc.Get("space.btn_deploy"));
            _deployBuoyButton.TooltipText = Loc.Get("space.btn_deploy_tooltip");
        }
    }

    private void UpdateExpandedSpaceButtons(
        IGameContentCatalog spaceCatalog,
        bool canLaunchBuoy,
        bool canLaunchMiner,
        SpaceUnitState? selectedUnit,
        bool canDeploy)
    {
        if (_launchBuoyButton is not null)
        {
            ResourceYield buoyCost = GameContentCatalog.TryResolveSpaceUnit(spaceCatalog, SpaceUnitKind.SensorBuoy, out UnitDefinition? buoyDef)
                ? buoyDef.RecruitmentCost
                : SpaceUnitCostsAndSpecs.SensorBuoyLaunchCost;
            _launchBuoyButton.Disabled = !canLaunchBuoy;
            _launchBuoyButton.TooltipText = FormatSpaceLaunchTooltip(Loc.GetSpaceUnitName(SpaceUnitKind.SensorBuoy), "4", buoyCost);
        }

        if (_launchMinerButton is not null)
        {
            ResourceYield minerCost = GameContentCatalog.TryResolveSpaceUnit(spaceCatalog, SpaceUnitKind.MiningVessel, out UnitDefinition? minerDef)
                ? minerDef.RecruitmentCost
                : SpaceUnitCostsAndSpecs.MiningVesselLaunchCost;
            _launchMinerButton.Disabled = !canLaunchMiner;
            _launchMinerButton.TooltipText = FormatSpaceLaunchTooltip(Loc.GetSpaceUnitName(SpaceUnitKind.MiningVessel), "5", minerCost);
        }

        if (_deployBuoyButton is not null)
        {
            _deployBuoyButton.Visible = selectedUnit is { Kind: SpaceUnitKind.SensorBuoy };
            HudKeycapFactory.SetButtonDisabled(_deployBuoyButton, !canDeploy);
        }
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

    private string FormatSpaceLaunchTooltip(string label, string keycap, ResourceYield cost)
    {
        var parts = new List<string>(7);
        if (cost.Food > 0) parts.Add(Loc.Format("hud.sites.cost_food", cost.Food));
        if (cost.Materials > 0) parts.Add(Loc.Format("hud.sites.cost_mat", cost.Materials));
        if (cost.Energy > 0) parts.Add(Loc.Format("hud.sites.cost_eng", cost.Energy));
        if (cost.SpaceMetals > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.SpaceMetals} {Loc.GetResourceName(ResourceKind.SpaceMetals)}"));
        if (cost.FusionFuel > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.FusionFuel} {Loc.GetResourceName(ResourceKind.FusionFuel)}"));
        if (cost.Exotics > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"{cost.Exotics} {Loc.GetResourceName(ResourceKind.Exotics)}"));
        if (cost.Credits > 0) parts.Add(Loc.Format("hud.sites.cost_cr", cost.Credits));
        string costText = parts.Count > 0 ? string.Join(", ", parts) : "0";
        return Loc.Format("space.btn_launch_tooltip_format", label, costText, keycap);
    }
}
