using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Generation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private void UpdateTopBar(WorldSeed activeSeed, MapScale scale, int turnNumber, CampaignEconomySnapshot eco, bool hasAnySettlement, bool isSpaceEra, string activePlanetName)
    {
        _eraLabel.Text = isSpaceEra
            ? (_isCompactViewport ? "SPACE" : "SPACE ERA")
            : (_isCompactViewport ? "ANCIENT" : "ANCIENT ERA");
        ResourceYield stock = eco.Stockpile;
        ResourceYield yield = eco.YieldPerTurn;

        _foodValueLabel.Text = stock.Food.ToString(CultureInfo.InvariantCulture);
        _foodRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Food}");
        _foodBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Food: {stock.Food} (+{yield.Food} / turn)");

        _materialsValueLabel.Text = stock.Materials.ToString(CultureInfo.InvariantCulture);
        _materialsRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Materials}");
        _materialsBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Materials: {stock.Materials} (+{yield.Materials} / turn)");

        _energyValueLabel.Text = stock.Energy.ToString(CultureInfo.InvariantCulture);
        _energyRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Energy}");
        _energyBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Energy: {stock.Energy} (+{yield.Energy} / turn)");

        _creditsValueLabel.Text = stock.Credits.ToString(CultureInfo.InvariantCulture);
        _creditsRateLabel.Text = string.Create(CultureInfo.InvariantCulture, $"+{yield.Credits}");
        _creditsBox.TooltipText = string.Create(CultureInfo.InvariantCulture, $"Credits: {stock.Credits} (+{yield.Credits} / turn)");

        _turnLabel.Text = string.Create(CultureInfo.InvariantCulture, $"Turn {turnNumber}");
        string seedText = activeSeed.ToString();
        _seedLabel.Text = _isCompactViewport && seedText.Length > 8
            ? string.Create(CultureInfo.InvariantCulture, $"Seed {seedText[..8]}…")
            : string.Create(CultureInfo.InvariantCulture, $"Seed {seedText}");
        string seedTooltip = string.Create(CultureInfo.InvariantCulture, $"Active World Seed: {seedText}");
        _seedLabel.TooltipText = seedTooltip;
        _eraPanel.TooltipText = seedTooltip;

        if (_scaleButtons.TryGetValue(MapScale.City, out Button? cityButton))
        {
            HudKeycapFactory.SetButtonDisabled(cityButton, !hasAnySettlement);
            cityButton.TooltipText = hasAnySettlement
                ? "Enter City Map [0]"
                : "Found a Pioneer Camp [B] or Ancient City first";
        }

        if (_scaleButtons.TryGetValue(MapScale.Planet, out Button? planetButton))
        {
            string planetLabel = string.IsNullOrWhiteSpace(activePlanetName) ? "Earth" : activePlanetName;
            HudKeycapFactory.SetButtonLabel(planetButton, planetLabel);
            planetButton.TooltipText = string.Create(
                CultureInfo.InvariantCulture,
                $"Jump to {planetLabel} Planetary Theater [1]");
        }

        SyncScaleButtons(scale);
    }

    private void SyncScaleButtons(MapScale activeScale)
    {
        if (_renderedScale == activeScale)
        {
            return;
        }

        _renderedScale = activeScale;
        foreach ((MapScale scale, Button button) in _scaleButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: scale == activeScale, brassAccent: false, padH: 10, padV: 5, fontSize: 14);
        }
    }

    private void BuildTopFloatingBar(Control root)
    {
        _topBarFlow = new HFlowContainer
        {
            Name = "TopFloatingBar",
            AnchorLeft = 0.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = 14.0f,
            OffsetRight = -14.0f,
            OffsetTop = 14.0f,
            OffsetBottom = 122.0f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _topBarFlow.AddThemeConstantOverride("h_separation", 12);
        _topBarFlow.AddThemeConstantOverride("v_separation", 8);

        var resourcePanel = new PanelContainer
        {
            Name = "ResourceStripPanel",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        resourcePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 14, marginV: 7));

        var resourceRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        resourceRow.AddThemeConstantOverride("separation", 10);

        (_foodBox, _foodNameLabel, _foodValueLabel, _foodRateLabel) = CreateResourceChip("Food", ResourceIconKind.Food, CivitasUiTheme.FoodAccent);
        (_materialsBox, _materialsNameLabel, _materialsValueLabel, _materialsRateLabel) = CreateResourceChip("Materials", ResourceIconKind.Materials, CivitasUiTheme.MaterialsAccent);
        (_energyBox, _energyNameLabel, _energyValueLabel, _energyRateLabel) = CreateResourceChip("Energy", ResourceIconKind.Energy, CivitasUiTheme.EnergyAccent);
        (_creditsBox, _creditsNameLabel, _creditsValueLabel, _creditsRateLabel) = CreateResourceChip("Credits", ResourceIconKind.Credits, CivitasUiTheme.CreditsAccent);

        resourceRow.AddChild(_foodBox);
        resourceRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        resourceRow.AddChild(_materialsBox);
        resourceRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        resourceRow.AddChild(_energyBox);
        resourceRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        resourceRow.AddChild(_creditsBox);
        resourcePanel.AddChild(resourceRow);

        _topLeftSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        _eraPanel = new PanelContainer
        {
            Name = "EraTurnSeedPlaque",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _eraPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 16, marginV: 7));

        var eraRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        eraRow.AddThemeConstantOverride("separation", 12);

        _eraLabel = new Label
        {
            Text = "ANCIENT ERA",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _eraLabel.AddThemeFontSizeOverride("font_size", 14);
        _eraLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _turnLabel = new Label
        {
            Text = "Turn 1",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _turnLabel.AddThemeFontSizeOverride("font_size", 16);
        _turnLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _seedLabel = new Label
        {
            Text = "Seed --",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _seedLabel.AddThemeFontSizeOverride("font_size", 14);
        _seedLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        eraRow.AddChild(_eraLabel);
        eraRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        eraRow.AddChild(_turnLabel);
        eraRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        eraRow.AddChild(_seedLabel);
        _eraPanel.AddChild(eraRow);

        _topRightSpacer = new Control
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

        var scalePanel = new PanelContainer
        {
            Name = "ScaleSwitcherPanel",
            CustomMinimumSize = new Vector2(0.0f, 48.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        scalePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 8, marginV: 6));

        var scaleRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        scaleRow.AddThemeConstantOverride("separation", 5);

        AddScaleButton(scaleRow, MapScale.City, "City", "0", "Enter City Map [0]");
        AddScaleButton(scaleRow, MapScale.Planet, "Earth", "1", "Jump to Planetary Theater [1]");
        AddScaleButton(scaleRow, MapScale.StarSystem, "Star System", "2", "Jump to Star System Theater [2]");
        AddScaleButton(scaleRow, MapScale.Galaxy, "Galaxy", "3", "Jump to Galactic Sector Theater [3]");
        scaleRow.AddChild(CivitasUiTheme.CreateVerticalDivider(20.0f));
        _menuButton = HudKeycapFactory.CreateKeycapButton(
            "Menu",
            "Esc",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Leading,
            padH: 9,
            padV: 5,
            fontSize: 13,
            keycapFontSize: 11,
            name: "TopBarMenuButton",
            tooltipText: "Open Pause / Game Menu (Save, Load, New Game, Quit) [Esc]");
        CivitasUiTheme.ApplyPillButtonTheme(_menuButton, isActive: false, brassAccent: true, padH: 9, padV: 5, fontSize: 13);
        _menuButton.Pressed += () => _callbacks?.OpenPauseMenu();
        scaleRow.AddChild(_menuButton);
        scalePanel.AddChild(scaleRow);

        _topBarFlow.AddChild(resourcePanel);
        _topBarFlow.AddChild(_topLeftSpacer);
        _topBarFlow.AddChild(_eraPanel);
        _topBarFlow.AddChild(_topRightSpacer);
        _topBarFlow.AddChild(scalePanel);

        root.AddChild(_topBarFlow);
    }

    private void AddScaleButton(HBoxContainer parent, MapScale scale, string label, string keycapText, string tooltip)
    {
        Button button = HudKeycapFactory.CreateKeycapButton(
            label,
            keycapText,
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Leading,
            padH: 10,
            padV: 5,
            fontSize: 14,
            keycapFontSize: 11,
            name: string.Create(CultureInfo.InvariantCulture, $"ScaleButton_{scale}"),
            tooltipText: tooltip);
        button.Pressed += () => _callbacks?.JumpToScale(scale);
        _scaleButtons[scale] = button;
        parent.AddChild(button);
    }

    private static (Control Container, Label NameLabel, Label ValueLabel, Label RateLabel) CreateResourceChip(
        string name,
        ResourceIconKind iconKind,
        Color accentColor)
    {
        var chip = new HBoxContainer
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"ResourceChip_{name}"),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        chip.AddThemeConstantOverride("separation", 5);

        Control icon = CivitasUiTheme.CreateVectorIcon(iconKind, accentColor, 16.0f);
        icon.SizeFlagsVertical = Control.SizeFlags.ShrinkCenter;

        var nameLabel = new Label
        {
            Text = name,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        nameLabel.AddThemeFontSizeOverride("font_size", 14);
        nameLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var valueLabel = new Label
        {
            Text = "0",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        valueLabel.AddThemeFontSizeOverride("font_size", 16);
        valueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        var rateLabel = new Label
        {
            Text = "+0",
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rateLabel.AddThemeFontSizeOverride("font_size", 14);
        rateLabel.AddThemeColorOverride("font_color", accentColor);

        chip.AddChild(icon);
        chip.AddChild(nameLabel);
        chip.AddChild(valueLabel);
        chip.AddChild(rateLabel);
        return (chip, nameLabel, valueLabel, rateLabel);
    }
}
