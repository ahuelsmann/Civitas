using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct PauseMenuCallbacks(
    Action Resume,
    Action QuickSave,
    Action QuickLoad,
    Action LoadSample,
    Action NewGame,
    Action Quit);

/// <summary>
/// Obsidian-Slate, Brass, and Cyan centered modal Pause / Game Menu overlay toggled by <c>[Esc]</c>.
/// </summary>
public partial class PauseGameMenuOverlay : CanvasLayer
{
    private PauseMenuCallbacks? _callbacks;

    private Control _overlayRoot = null!;
    private Label _contextLabel = null!;
    private Label _statusLabel = null!;
    private Button _resumeButton = null!;
    private Button _quickSaveButton = null!;
    private Button _quickLoadButton = null!;
    private Button _loadSampleButton = null!;
    private Button _newGameButton = null!;
    private Button _quitButton = null!;

    private bool _hasQuickSave;
    private bool _hasSampleUniverse;
    private bool _isBusy;

    public bool IsOpen => _overlayRoot is not null && _overlayRoot.Visible;

    public bool IsBusy => _isBusy;

    internal void Initialize(PauseMenuCallbacks callbacks)
    {
        _callbacks = callbacks;
    }

    public override void _Ready()
    {
        Layer = 20;

        _overlayRoot = new Control
        {
            Name = "PauseOverlayRoot",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _overlayRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var backdrop = new ColorRect
        {
            Name = "PauseBackdrop",
            Color = CivitasUiTheme.ObsidianBackdrop with { A = 0.72f },
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var center = new CenterContainer
        {
            Name = "PauseModalCenter",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var modalPanel = new PanelContainer
        {
            Name = "PauseMenuPanel",
            CustomMinimumSize = new Vector2(440.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        modalPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorderStrong,
                marginH: 26,
                marginV: 22,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 6,
                borderWidth: 1,
                shadowSize: 20));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 10);

        var titleLabel = new Label
        {
            Name = "PauseMenuTitle",
            Text = "GAME MENU",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        titleLabel.AddThemeFontSizeOverride("font_size", 22);
        titleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _contextLabel = new Label
        {
            Name = "PauseMenuContext",
            Text = "Turn 1 · Seed -- · Earth",
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextLabel.AddThemeFontSizeOverride("font_size", 13);
        _contextLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _resumeButton = HudKeycapFactory.CreateKeycapButton(
            "Resume",
            "Esc",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 9,
            fontSize: 15,
            keycapFontSize: 11,
            name: "PauseResumeButton",
            tooltipText: "Resume active campaign [Esc]");
        CivitasUiTheme.ApplyPillButtonTheme(_resumeButton, isActive: true, brassAccent: false, padH: 14, padV: 9, fontSize: 15);
        _resumeButton.Pressed += () => _callbacks?.Resume();

        _quickSaveButton = HudKeycapFactory.CreateKeycapButton(
            "Quick Save",
            "S",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 9,
            fontSize: 15,
            keycapFontSize: 11,
            name: "PauseQuickSaveButton",
            tooltipText: "Save current campaign asynchronously to user://saves/quicksave.json [S]");
        CivitasUiTheme.ApplyPillButtonTheme(_quickSaveButton, isActive: false, brassAccent: false, padH: 14, padV: 9, fontSize: 15);
        _quickSaveButton.Pressed += () => _callbacks?.QuickSave();

        _quickLoadButton = HudKeycapFactory.CreateKeycapButton(
            "Quick Load",
            "L",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 9,
            fontSize: 15,
            keycapFontSize: 11,
            name: "PauseQuickLoadButton",
            tooltipText: "Load saved campaign from user://saves/quicksave.json [L]");
        CivitasUiTheme.ApplyPillButtonTheme(_quickLoadButton, isActive: false, brassAccent: true, padH: 14, padV: 9, fontSize: 15);
        _quickLoadButton.Pressed += () => _callbacks?.QuickLoad();

        _loadSampleButton = new Button
        {
            Name = "PauseLoadSampleButton",
            Text = "Load Sample (universe.json)",
            CustomMinimumSize = new Vector2(0.0f, 38.0f),
            TooltipText = "Load the bundled Turn-3 sample campaign from samples/universe.json",
        };
        CivitasUiTheme.ApplyPillButtonTheme(_loadSampleButton, isActive: false, brassAccent: false, padH: 14, padV: 8, fontSize: 14);
        _loadSampleButton.Pressed += () => _callbacks?.LoadSample();

        _newGameButton = new Button
        {
            Name = "PauseNewGameButton",
            Text = "New Game",
            CustomMinimumSize = new Vector2(0.0f, 40.0f),
            TooltipText = "Generate a fresh random 64-bit world seed and start a new campaign",
        };
        CivitasUiTheme.ApplyPillButtonTheme(_newGameButton, isActive: false, brassAccent: false, padH: 14, padV: 9, fontSize: 15);
        _newGameButton.Pressed += () => _callbacks?.NewGame();

        _quitButton = new Button
        {
            Name = "PauseQuitButton",
            Text = "Quit",
            CustomMinimumSize = new Vector2(0.0f, 40.0f),
            TooltipText = "Cancel background tasks and exit Civitas",
        };
        CivitasUiTheme.ApplyPillButtonTheme(_quitButton, isActive: false, brassAccent: true, padH: 14, padV: 9, fontSize: 15);
        _quitButton.Pressed += () => _callbacks?.Quit();

        _statusLabel = new Label
        {
            Name = "PauseMenuStatus",
            Text = "Press [Esc] to resume or choose an action.",
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(360.0f, 22.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        _statusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        vbox.AddChild(titleLabel);
        vbox.AddChild(_contextLabel);
        vbox.AddChild(CreateHorizontalDivider());
        vbox.AddChild(_resumeButton);
        vbox.AddChild(_quickSaveButton);
        vbox.AddChild(_quickLoadButton);
        vbox.AddChild(_loadSampleButton);
        vbox.AddChild(_newGameButton);
        vbox.AddChild(_quitButton);
        vbox.AddChild(CreateHorizontalDivider());
        vbox.AddChild(_statusLabel);

        modalPanel.AddChild(vbox);
        center.AddChild(modalPanel);
        _overlayRoot.AddChild(backdrop);
        _overlayRoot.AddChild(center);
        AddChild(_overlayRoot);
    }

    internal void Open(
        int turnNumber,
        WorldSeed seed,
        string activePlanetName,
        MapScale activeScale,
        bool hasQuickSave,
        bool hasSampleUniverse,
        string? statusMessage = null)
    {
        UpdateContext(turnNumber, seed, activePlanetName, activeScale, hasQuickSave, hasSampleUniverse);
        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            SetStatus(statusMessage, isError: false);
        }
        else if (string.IsNullOrWhiteSpace(_statusLabel.Text))
        {
            SetStatus("Press [Esc] to resume or choose an action.", isError: false);
        }

        _overlayRoot.Visible = true;
    }

    internal void UpdateContext(
        int turnNumber,
        WorldSeed seed,
        string activePlanetName,
        MapScale activeScale,
        bool hasQuickSave,
        bool hasSampleUniverse)
    {
        _hasQuickSave = hasQuickSave;
        _hasSampleUniverse = hasSampleUniverse;
        if (_contextLabel is not null)
        {
            string planet = string.IsNullOrWhiteSpace(activePlanetName) ? "Earth" : activePlanetName;
            _contextLabel.Text = string.Create(
                CultureInfo.InvariantCulture,
                $"Turn {turnNumber} · Seed {seed} · {planet} ({activeScale})");
        }

        SyncButtonStates();
    }

    public void Close()
    {
        if (_overlayRoot is not null)
        {
            _overlayRoot.Visible = false;
        }
    }

    public void SetBusy(bool isBusy, string? statusMessage = null)
    {
        _isBusy = isBusy;
        if (!string.IsNullOrWhiteSpace(statusMessage))
        {
            SetStatus(statusMessage, isError: false);
        }

        SyncButtonStates();
    }

    public void SetStatus(string message, bool isError = false, bool isSuccess = false)
    {
        if (_statusLabel is null)
        {
            return;
        }

        _statusLabel.Text = message;
        Color color = isError
            ? CivitasUiTheme.MaterialsAccent
            : (isSuccess ? CivitasUiTheme.CyanAccent : CivitasUiTheme.TextSecondary);
        _statusLabel.AddThemeColorOverride("font_color", color);
    }

    private void SyncButtonStates()
    {
        if (_resumeButton is null)
        {
            return;
        }

        HudKeycapFactory.SetButtonDisabled(_resumeButton, _isBusy);
        HudKeycapFactory.SetButtonDisabled(_quickSaveButton, _isBusy);
        HudKeycapFactory.SetButtonDisabled(_quickLoadButton, _isBusy || !_hasQuickSave);
        _quickLoadButton.TooltipText = _hasQuickSave
            ? "Load saved campaign from user://saves/quicksave.json [L]"
            : "No quicksave found yet — Quick Save [S] first";
        _loadSampleButton.Disabled = _isBusy || !_hasSampleUniverse;
        _newGameButton.Disabled = _isBusy;
        _quitButton.Disabled = false;
    }

    private static ColorRect CreateHorizontalDivider()
    {
        return new ColorRect
        {
            CustomMinimumSize = new Vector2(0.0f, 1.0f),
            Color = CivitasUiTheme.HairlineDivider,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
    }
}
