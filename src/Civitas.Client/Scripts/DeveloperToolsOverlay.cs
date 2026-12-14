#if DEBUG
using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct DeveloperToolsCallbacks(
    Action RegenerateSeed,
    Action ToggleFog,
    Action ToggleFigureToolbox);

/// <summary>
/// Sleek, compact DEBUG-only Developer Tools overlay toggled via <c>[F12]</c> or the top-bar Dev pill.
/// Strictly compiled out in Release builds.
/// </summary>
public partial class DeveloperToolsOverlay : CanvasLayer
{
    private const float PanelWidth = 340.0f;
    private const float LeftOffset = HudOverlayDockLayoutCalculator.PanelEdgeMargin;

    private DeveloperToolsCallbacks? _callbacks;
    private ILocalizationService? _localization;
    private ILocalizationService? _subscribedLocalization;

    private Control _overlayRoot = null!;
    private PanelContainer _panel = null!;
    private Label _titleLabel = null!;
    private Label _subtitleLabel = null!;
    private Button _closeButton = null!;

    private Label _seedHeaderLabel = null!;
    private Label _seedValueLabel = null!;
    private Label _diagHeaderLabel = null!;
    private Label _diagValueLabel = null!;

    private Button _newSeedButton = null!;
    private Button _fogToggleButton = null!;
    private Button _toolboxToggleButton = null!;

    private bool _isOpen;
    private bool _isAvailable = true;

    private WorldSeed? _renderedSeed;
    private bool? _renderedFogEnabled;
    private bool? _renderedToolboxOpen;
    private MapScale? _renderedScale;
    private string? _renderedPlanetName;
    private int _renderedFps = -1;
    private float _topBarBottomEdge;
    private float _rightObstacleLeft;
    private float _rightObstacleBottom;
    private float _appliedTopOffset = HudOverlayDockLayoutCalculator.DefaultTopOffset;

    private ILocalizationService Loc => _localization ??= new EmbeddedJsonLocalizationService(CivitasLanguage.English);

    public bool IsOpen => _isOpen && _isAvailable && _panel is not null && _panel.Visible;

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

    internal void Initialize(DeveloperToolsCallbacks callbacks)
    {
        _callbacks = callbacks;
    }

    public void Toggle()
    {
        if (!_isAvailable)
        {
            return;
        }

        if (_isOpen)
        {
            Close();
        }
        else
        {
            Open();
        }
    }

    public void Open()
    {
        if (!_isAvailable)
        {
            return;
        }

        _isOpen = true;
        _renderedSeed = null;
        _renderedFogEnabled = null;
        _renderedToolboxOpen = null;
        _renderedFps = -1;
        if (_panel is not null)
        {
            _panel.Visible = true;
        }
    }

    public void Close()
    {
        _isOpen = false;
        if (_panel is not null)
        {
            _panel.Visible = false;
        }
    }

    public void SetAvailable(bool available)
    {
        _isAvailable = available;
        if (_panel is not null)
        {
            _panel.Visible = _isOpen && _isAvailable;
        }
    }

    public bool ContainsPoint(Vector2 screenPosition) =>
        IsOpen && _panel.GetGlobalRect().HasPoint(screenPosition);

    internal void SetDockBounds(float topBarBottomEdge, float rightObstacleLeft, float rightObstacleBottom)
    {
        float sanitizedTop = float.IsFinite(topBarBottomEdge) && topBarBottomEdge > 0.0f ? topBarBottomEdge : 0.0f;
        float sanitizedRightLeft = float.IsFinite(rightObstacleLeft) ? rightObstacleLeft : 0.0f;
        float sanitizedRightBottom = float.IsFinite(rightObstacleBottom) && rightObstacleBottom > 0.0f ? rightObstacleBottom : 0.0f;

        if (MathF.Abs(sanitizedTop - _topBarBottomEdge) < 0.5f &&
            MathF.Abs(sanitizedRightLeft - _rightObstacleLeft) < 0.5f &&
            MathF.Abs(sanitizedRightBottom - _rightObstacleBottom) < 0.5f)
        {
            return;
        }

        _topBarBottomEdge = sanitizedTop;
        _rightObstacleLeft = sanitizedRightLeft;
        _rightObstacleBottom = sanitizedRightBottom;
        UpdatePanelTopOffset();
    }

    internal void UpdateDiagnostics(
        WorldSeed activeSeed,
        bool isFogEnabled,
        bool isToolboxOpen,
        MapScale activeScale,
        string activePlanetName,
        double framesPerSecond)
    {
        if (_panel is null || !IsOpen)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(activePlanetName))
        {
            activePlanetName = string.Empty;
        }

        int roundedFps = Math.Max(0, (int)Math.Round(framesPerSecond));

        if (_renderedSeed != activeSeed)
        {
            _renderedSeed = activeSeed;
            string seedText = activeSeed.ToString();
            _seedValueLabel.Text = seedText;
            _seedValueLabel.TooltipText = Loc.Format("hud.top.seed_tooltip", seedText);
        }

        if (_renderedFogEnabled != isFogEnabled)
        {
            _renderedFogEnabled = isFogEnabled;
            HudKeycapFactory.SetButtonLabel(_fogToggleButton, Loc.Get(isFogEnabled ? "hud.toolbar.fog_on" : "hud.toolbar.fog_off"));
            CivitasUiTheme.ApplyPillButtonTheme(_fogToggleButton, isActive: isFogEnabled, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
        }

        bool canUseToolbox = activeScale == MapScale.Planet;
        if (_renderedToolboxOpen != isToolboxOpen || _renderedScale != activeScale)
        {
            _renderedToolboxOpen = isToolboxOpen;
            HudKeycapFactory.SetButtonDisabled(_toolboxToggleButton, !canUseToolbox);
            CivitasUiTheme.ApplyPillButtonTheme(_toolboxToggleButton, isActive: canUseToolbox && isToolboxOpen, brassAccent: true, padH: 10, padV: 5, fontSize: 15);
            _toolboxToggleButton.TooltipText = canUseToolbox
                ? Loc.Get("hud.toolbar.toolbox_tooltip")
                : Loc.Get("devtools.toolbox_planet_only");
        }

        if (_renderedFps != roundedFps ||
            _renderedScale != activeScale ||
            !string.Equals(_renderedPlanetName, activePlanetName, StringComparison.Ordinal))
        {
            _renderedFps = roundedFps;
            _renderedScale = activeScale;
            _renderedPlanetName = activePlanetName;
            string planetDisplay = string.IsNullOrWhiteSpace(activePlanetName)
                ? "--"
                : Loc.GetCelestialBodyName(activePlanetName);
            _diagValueLabel.Text = Loc.Format(
                "devtools.diag_format",
                roundedFps,
                Loc.GetScaleName(activeScale),
                planetDisplay);
        }
    }

    public override void _EnterTree()
    {
        SubscribeToLocalization();
        ApplyLocalization();
    }

    public override void _ExitTree()
    {
        UnsubscribeFromLocalization();
    }

    public override void _Ready()
    {
        Layer = 14;

        _overlayRoot = new Control
        {
            Name = "DeveloperToolsRoot",
            Theme = CivitasUiTheme.SharedHudTheme,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _overlayRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _overlayRoot.Resized += OnViewportResized;

        BuildPanel();

        _overlayRoot.AddChild(_panel);
        AddChild(_overlayRoot);
        ApplyLocalization();
        OnViewportResized();
    }

    private void OnViewportResized()
    {
        UpdatePanelTopOffset();
    }

    private void UpdatePanelTopOffset()
    {
        if (_overlayRoot is null || _panel is null)
        {
            return;
        }

        float width = _overlayRoot.Size.X;
        if (width <= 0.0f)
        {
            width = GetViewport().GetVisibleRect().Size.X;
        }

        float topOffset = HudOverlayDockLayoutCalculator.ComputeDeveloperToolsTopOffset(
            width,
            _topBarBottomEdge,
            _rightObstacleLeft,
            _rightObstacleBottom,
            LeftOffset,
            PanelWidth);

        if (MathF.Abs(topOffset - _appliedTopOffset) < 0.5f &&
            MathF.Abs(_panel.OffsetTop - topOffset) < 0.5f)
        {
            return;
        }

        _appliedTopOffset = topOffset;
        _panel.OffsetTop = topOffset;
    }

    private void BuildPanel()
    {
        _panel = new PanelContainer
        {
            Name = "DeveloperToolsPanel",
            Visible = false,
            AnchorLeft = 0.0f,
            AnchorRight = 0.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = LeftOffset,
            OffsetRight = LeftOffset + PanelWidth,
            OffsetTop = HudOverlayDockLayoutCalculator.DefaultTopOffset,
            CustomMinimumSize = new Vector2(PanelWidth, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _panel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.CyanBorder,
                marginH: 12,
                marginV: 10,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 6,
                borderWidth: 1,
                shadowSize: 14));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 7);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 8);

        var titleCol = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        titleCol.AddThemeConstantOverride("separation", 1);

        _titleLabel = new Label
        {
            Name = "DeveloperToolsTitle",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 17);
        _titleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _subtitleLabel = new Label
        {
            Name = "DeveloperToolsSubtitle",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _subtitleLabel.AddThemeFontSizeOverride("font_size", 13);
        _subtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        titleCol.AddChild(_titleLabel);
        titleCol.AddChild(_subtitleLabel);

        _closeButton = HudKeycapFactory.CreateKeycapButton(
            string.Empty,
            "F12",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 8,
            padV: 4,
            fontSize: 14,
            keycapFontSize: 12,
            name: "DeveloperToolsCloseButton");
        CivitasUiTheme.ApplyPillButtonTheme(_closeButton, isActive: false, brassAccent: false, padH: 8, padV: 4, fontSize: 14);
        _closeButton.Pressed += Close;

        headerRow.AddChild(titleCol);
        headerRow.AddChild(_closeButton);
        vbox.AddChild(headerRow);

        vbox.AddChild(CreateDivider());

        (_seedHeaderLabel, _seedValueLabel, PanelContainer seedCard) = CreateReadoutRow("SeedReadoutCard", CivitasUiTheme.BrassAccent);
        vbox.AddChild(seedCard);

        (_diagHeaderLabel, _diagValueLabel, PanelContainer diagCard) = CreateReadoutRow("TelemetryReadoutCard", CivitasUiTheme.CyanAccent);
        vbox.AddChild(diagCard);

        var seedRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        seedRow.AddThemeConstantOverride("separation", 6);

        _newSeedButton = HudKeycapFactory.CreateKeycapButton(
            string.Empty,
            "N",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 12,
            name: "DevNewSeedButton");
        _newSeedButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_newSeedButton, isActive: false, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
        _newSeedButton.Pressed += () => _callbacks?.RegenerateSeed();

        _fogToggleButton = HudKeycapFactory.CreateKeycapButton(
            string.Empty,
            "O",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 12,
            name: "DevFogToggleButton");
        _fogToggleButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_fogToggleButton, isActive: true, brassAccent: false, padH: 10, padV: 5, fontSize: 15);
        _fogToggleButton.Pressed += () => _callbacks?.ToggleFog();

        seedRow.AddChild(_newSeedButton);
        seedRow.AddChild(_fogToggleButton);
        vbox.AddChild(seedRow);

        _toolboxToggleButton = HudKeycapFactory.CreateKeycapButton(
            string.Empty,
            "T",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 5,
            fontSize: 15,
            keycapFontSize: 12,
            name: "DevToolboxButton");
        CivitasUiTheme.ApplyPillButtonTheme(_toolboxToggleButton, isActive: false, brassAccent: true, padH: 10, padV: 5, fontSize: 15);
        _toolboxToggleButton.Pressed += () => _callbacks?.ToggleFigureToolbox();
        vbox.AddChild(_toolboxToggleButton);

        _panel.AddChild(vbox);
    }

    private static (Label HeaderLabel, Label ValueLabel, PanelContainer Card) CreateReadoutRow(string name, Color valueColor)
    {
        var card = new PanelContainer
        {
            Name = name,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        card.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateButtonBox(
                new Color(0.043f, 0.071f, 0.114f, 0.88f),
                CivitasUiTheme.CyanBorder with { A = 0.24f },
                padH: 8,
                padV: 4,
                cornerRadius: 4));

        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 8);

        var header = new Label
        {
            MouseFilter = Control.MouseFilterEnum.Ignore,
            VerticalAlignment = VerticalAlignment.Center,
        };
        header.AddThemeFontSizeOverride("font_size", 13);
        header.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        var value = new Label
        {
            Text = "--",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        value.AddThemeFontSizeOverride("font_size", 15);
        value.AddThemeColorOverride("font_color", valueColor);

        row.AddChild(header);
        row.AddChild(value);
        card.AddChild(row);
        return (header, value, card);
    }

    private static ColorRect CreateDivider() =>
        new()
        {
            CustomMinimumSize = new Vector2(0.0f, 1.0f),
            Color = CivitasUiTheme.HairlineDivider,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };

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
        if (_overlayRoot is null)
        {
            return;
        }

        _titleLabel.Text = Loc.Get("devtools.title");
        _subtitleLabel.Text = Loc.Get("devtools.subtitle");
        HudKeycapFactory.SetButtonLabel(_closeButton, Loc.Get("devtools.close"));
        _closeButton.TooltipText = Loc.Get("devtools.close_tooltip");

        _seedHeaderLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{Loc.Get("devtools.seed_label").ToUpperInvariant()}");
        _diagHeaderLabel.Text = string.Create(CultureInfo.InvariantCulture, $"{Loc.Get("devtools.diag_label").ToUpperInvariant()}");

        HudKeycapFactory.SetButtonLabel(_newSeedButton, Loc.Get("hud.context.new_seed"));
        _newSeedButton.TooltipText = Loc.Get("hud.context.new_seed_tooltip");
        _fogToggleButton.TooltipText = Loc.Get("hud.toolbar.fog_tooltip");
        HudKeycapFactory.SetButtonLabel(_toolboxToggleButton, Loc.Get("hud.toolbar.toolbox"));

        _renderedSeed = null;
        _renderedFogEnabled = null;
        _renderedToolboxOpen = null;
        _renderedFps = -1;
    }
}
#endif
