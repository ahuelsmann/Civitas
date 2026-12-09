using Civitas.Application.Localization;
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
    Action ToggleLanguage,
    Action Quit);

/// <summary>
/// Obsidian-Slate, Brass, and Cyan centered modal Pause / Game Menu overlay toggled by <c>[Esc]</c>.
/// </summary>
public partial class PauseGameMenuOverlay : CanvasLayer
{
    private PauseMenuCallbacks? _callbacks;
    private ILocalizationService? _localization;
    private ILocalizationService? _subscribedLocalization;

    private Control _overlayRoot = null!;
    private Label _titleLabel = null!;
    private Label _contextLabel = null!;
    private Label _statusLabel = null!;
    private Button _resumeButton = null!;
    private Button _quickSaveButton = null!;
    private Button _quickLoadButton = null!;
    private Button _loadSampleButton = null!;
    private Button _newGameButton = null!;
    private Button _languageButton = null!;
    private Button _quitButton = null!;

    private bool _hasQuickSave;
    private bool _hasSampleUniverse;
    private bool _isBusy;
    private int _lastTurnNumber = 1;
    private WorldSeed _lastSeed = WorldSeed.Default;
    private string _lastPlanetName = "Earth";
    private MapScale _lastScale = MapScale.Planet;
    private Func<ILocalizationService, string>? _statusFormatter;
    private bool _isDefaultOrLanguageStatus;
    private bool _statusIsError;
    private bool _statusIsSuccess;

    private ILocalizationService Loc => _localization ??= new EmbeddedJsonLocalizationService(CivitasLanguage.English);

    public bool IsOpen => _overlayRoot is not null && _overlayRoot.Visible;

    public bool IsBusy => _isBusy;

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

    internal void Initialize(PauseMenuCallbacks callbacks)
    {
        _callbacks = callbacks;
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

        _titleLabel = new Label
        {
            Name = "PauseMenuTitle",
            Text = Loc.Get("pause.title"),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 22);
        _titleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _contextLabel = new Label
        {
            Name = "PauseMenuContext",
            Text = Loc.Format("pause.context", _lastTurnNumber, "--", _lastPlanetName, Loc.GetScaleName(_lastScale)),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _contextLabel.AddThemeFontSizeOverride("font_size", 13);
        _contextLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _resumeButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("pause.resume"),
            "Esc",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 9,
            fontSize: 15,
            keycapFontSize: 11,
            name: "PauseResumeButton",
            tooltipText: Loc.Get("pause.resume_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_resumeButton, isActive: true, brassAccent: false, padH: 14, padV: 9, fontSize: 15);
        _resumeButton.Pressed += () => _callbacks?.Resume();

        _quickSaveButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("pause.quick_save"),
            "S",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 9,
            fontSize: 15,
            keycapFontSize: 11,
            name: "PauseQuickSaveButton",
            tooltipText: Loc.Get("pause.quick_save_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_quickSaveButton, isActive: false, brassAccent: false, padH: 14, padV: 9, fontSize: 15);
        _quickSaveButton.Pressed += () => _callbacks?.QuickSave();

        _quickLoadButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("pause.quick_load"),
            "L",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 9,
            fontSize: 15,
            keycapFontSize: 11,
            name: "PauseQuickLoadButton",
            tooltipText: Loc.Get("pause.quick_load_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_quickLoadButton, isActive: false, brassAccent: true, padH: 14, padV: 9, fontSize: 15);
        _quickLoadButton.Pressed += () => _callbacks?.QuickLoad();

        _loadSampleButton = new Button
        {
            Name = "PauseLoadSampleButton",
            Text = Loc.Get("pause.load_sample"),
            CustomMinimumSize = new Vector2(0.0f, 38.0f),
            TooltipText = Loc.Get("pause.load_sample_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_loadSampleButton, isActive: false, brassAccent: false, padH: 14, padV: 8, fontSize: 14);
        _loadSampleButton.Pressed += () => _callbacks?.LoadSample();

        _newGameButton = new Button
        {
            Name = "PauseNewGameButton",
            Text = Loc.Get("pause.new_game"),
            CustomMinimumSize = new Vector2(0.0f, 40.0f),
            TooltipText = Loc.Get("pause.new_game_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_newGameButton, isActive: false, brassAccent: false, padH: 14, padV: 9, fontSize: 15);
        _newGameButton.Pressed += () => _callbacks?.NewGame();

        _languageButton = new Button
        {
            Name = "PauseLanguageButton",
            Text = Loc.Get("pause.language_button"),
            CustomMinimumSize = new Vector2(0.0f, 38.0f),
            TooltipText = Loc.Get("pause.language_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_languageButton, isActive: false, brassAccent: false, padH: 14, padV: 8, fontSize: 14);
        _languageButton.Pressed += () => _callbacks?.ToggleLanguage();

        _quitButton = new Button
        {
            Name = "PauseQuitButton",
            Text = Loc.Get("pause.quit"),
            CustomMinimumSize = new Vector2(0.0f, 40.0f),
            TooltipText = Loc.Get("pause.quit_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_quitButton, isActive: false, brassAccent: true, padH: 14, padV: 9, fontSize: 15);
        _quitButton.Pressed += () => _callbacks?.Quit();

        _statusLabel = new Label
        {
            Name = "PauseMenuStatus",
            Text = Loc.Get("pause.status_default"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(360.0f, 22.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 13);
        _statusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        vbox.AddChild(_titleLabel);
        vbox.AddChild(_contextLabel);
        vbox.AddChild(CreateHorizontalDivider());
        vbox.AddChild(_resumeButton);
        vbox.AddChild(_quickSaveButton);
        vbox.AddChild(_quickLoadButton);
        vbox.AddChild(_loadSampleButton);
        vbox.AddChild(_newGameButton);
        vbox.AddChild(_languageButton);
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
        else if (_statusFormatter is null || string.IsNullOrWhiteSpace(_statusLabel.Text))
        {
            SetLocalizedStatus("pause.status_default", isError: false, isSuccess: false);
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
        _lastTurnNumber = turnNumber;
        _lastSeed = seed;
        _lastPlanetName = string.IsNullOrWhiteSpace(activePlanetName) ? "Earth" : activePlanetName;
        _lastScale = activeScale;
        _hasQuickSave = hasQuickSave;
        _hasSampleUniverse = hasSampleUniverse;
        RefreshContextLabel();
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

    public void SetBusyLocalized(bool isBusy, string statusKey, params object[] args)
    {
        _isBusy = isBusy;
        SetLocalizedStatus(statusKey, isError: false, isSuccess: false, args);
        SyncButtonStates();
    }

    public void SetBusyLocalizedWithResourceArg(bool isBusy, string statusKey, string argKey)
    {
        _isBusy = isBusy;
        SetLocalizedStatusWithResourceArg(statusKey, argKey, isError: false, isSuccess: false);
        SyncButtonStates();
    }

    public void SetLocalizedStatus(string key, bool isError = false, bool isSuccess = false, params object[] args)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        _statusFormatter = loc => loc.Format(key, args);
        _isDefaultOrLanguageStatus = string.Equals(key, "pause.status_default", StringComparison.Ordinal) ||
                                     string.Equals(key, "pause.status_language_switched", StringComparison.Ordinal);
        _statusIsError = isError;
        _statusIsSuccess = isSuccess;
        ApplyStatusVisuals(_statusFormatter(Loc), isError, isSuccess);
    }

    public void SetLocalizedStatusWithResourceArg(string key, string argKey, bool isError = false, bool isSuccess = false)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentException.ThrowIfNullOrWhiteSpace(argKey);
        _statusFormatter = loc => loc.Format(key, loc.Get(argKey));
        _isDefaultOrLanguageStatus = false;
        _statusIsError = isError;
        _statusIsSuccess = isSuccess;
        ApplyStatusVisuals(_statusFormatter(Loc), isError, isSuccess);
    }

    public void SetStatus(string message, bool isError = false, bool isSuccess = false)
    {
        _statusFormatter = _ => message;
        _isDefaultOrLanguageStatus = false;
        _statusIsError = isError;
        _statusIsSuccess = isSuccess;
        ApplyStatusVisuals(message, isError, isSuccess);
    }

    private void ApplyStatusVisuals(string message, bool isError, bool isSuccess)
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

    private void OnLanguageChanged(object? sender, CivitasLanguage language)
    {
        if (!IsInsideTree())
        {
            return;
        }

        void RefreshOnLanguageSwitch()
        {
            if (!IsInsideTree() || IsQueuedForDeletion())
            {
                return;
            }

            if (_statusFormatter is null || _isDefaultOrLanguageStatus)
            {
                _statusFormatter = static loc => loc.Get("pause.status_language_switched");
                _isDefaultOrLanguageStatus = true;
                _statusIsError = false;
                _statusIsSuccess = true;
            }

            ApplyLocalization();
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            RefreshOnLanguageSwitch();
            return;
        }

        Callable.From(RefreshOnLanguageSwitch).CallDeferred();
    }

    private void ApplyLocalization()
    {
        if (_titleLabel is null)
        {
            return;
        }

        _titleLabel.Text = Loc.Get("pause.title");
        RefreshContextLabel();

        HudKeycapFactory.SetButtonLabel(_resumeButton, Loc.Get("pause.resume"));
        _resumeButton.TooltipText = Loc.Get("pause.resume_tooltip");

        HudKeycapFactory.SetButtonLabel(_quickSaveButton, Loc.Get("pause.quick_save"));
        _quickSaveButton.TooltipText = Loc.Get("pause.quick_save_tooltip");

        HudKeycapFactory.SetButtonLabel(_quickLoadButton, Loc.Get("pause.quick_load"));

        _loadSampleButton.Text = Loc.Get("pause.load_sample");
        _loadSampleButton.TooltipText = Loc.Get("pause.load_sample_tooltip");

        _newGameButton.Text = Loc.Get("pause.new_game");
        _newGameButton.TooltipText = Loc.Get("pause.new_game_tooltip");

        _languageButton.Text = Loc.Get("pause.language_button");
        _languageButton.TooltipText = Loc.Get("pause.language_tooltip");

        _quitButton.Text = Loc.Get("pause.quit");
        _quitButton.TooltipText = Loc.Get("pause.quit_tooltip");

        if (_statusFormatter is not null)
        {
            ApplyStatusVisuals(_statusFormatter(Loc), _statusIsError, _statusIsSuccess);
        }

        SyncButtonStates();
    }

    private void RefreshContextLabel()
    {
        if (_contextLabel is not null)
        {
            _contextLabel.Text = Loc.Format(
                "pause.context",
                _lastTurnNumber,
                _lastSeed,
                _lastPlanetName,
                Loc.GetScaleName(_lastScale));
        }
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
            ? Loc.Get("pause.quick_load_tooltip")
            : Loc.Get("pause.quick_load_empty_tooltip");
        _loadSampleButton.Disabled = _isBusy || !_hasSampleUniverse;
        _newGameButton.Disabled = _isBusy;
        _languageButton.Disabled = _isBusy;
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
