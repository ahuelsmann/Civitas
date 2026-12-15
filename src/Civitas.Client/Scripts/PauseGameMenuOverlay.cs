using Civitas.Application.Localization;
using Civitas.Application.Settings;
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

internal readonly record struct PauseSettingsCallbacks(
    Func<UserSettings> GetCurrentSettings,
    Action<UserSettings> PreviewSettings,
    Action<Func<UserSettings, UserSettings>> UpdateSettings,
    Action ResetSettings);

/// <summary>
/// Obsidian-Slate, Brass, and Cyan centered modal Pause / Game Menu overlay toggled by <c>[Esc]</c>.
/// </summary>
public partial class PauseGameMenuOverlay : CanvasLayer
{
    private const float MainMenuMinWidth = 420.0f;
    private const float SettingsMinWidth = 540.0f;

    private PauseMenuCallbacks? _callbacks;
    private PauseSettingsCallbacks? _settingsCallbacks;
    private ILocalizationService? _localization;
    private ILocalizationService? _subscribedLocalization;

    private Control _overlayRoot = null!;
    private ColorRect _backdrop = null!;
    private PanelContainer _modalPanel = null!;
    private readonly List<ColorRect> _modalDividers = [];
    private ScrollContainer _modalScroll = null!;
    private VBoxContainer _rootVBox = null!;
    private VBoxContainer _mainMenuContainer = null!;
    private Label _titleLabel = null!;
    private Label _contextLabel = null!;
    private Label _statusLabel = null!;
    private Button _resumeButton = null!;
    private Button _quickSaveButton = null!;
    private Button _quickLoadButton = null!;
    private Button _loadSampleButton = null!;
    private Button _newGameButton = null!;
    private Button _settingsButton = null!;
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

    public bool IsSettingsOpen => IsOpen && _settingsContainer is not null && _settingsContainer.Visible;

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

    internal void Initialize(PauseMenuCallbacks callbacks, PauseSettingsCallbacks? settingsCallbacks = null)
    {
        _callbacks = callbacks;
        _settingsCallbacks = settingsCallbacks;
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

    public override void _Ready()
    {
        Layer = 20;

        _overlayRoot = new Control
        {
            Name = "PauseOverlayRoot",
            Visible = false,
            Theme = CivitasUiTheme.SharedHudTheme,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _overlayRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _overlayRoot.Resized += UpdateModalScrollHeight;

        _backdrop = new ColorRect
        {
            Name = "PauseBackdrop",
            Color = CivitasUiTheme.ObsidianBackdrop with { A = MathF.Min(0.82f, CivitasUiTheme.ObsidianBackdrop.A + 0.16f) },
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        var center = new CenterContainer
        {
            Name = "PauseModalCenter",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        center.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        _modalPanel = new PanelContainer
        {
            Name = "PauseMenuPanel",
            CustomMinimumSize = new Vector2(MainMenuMinWidth, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _modalPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorderStrong,
                marginH: 20,
                marginV: 16,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 6,
                shadowSize: 16));

        _rootVBox = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _rootVBox.AddThemeConstantOverride("separation", 8);
        _rootVBox.MinimumSizeChanged += UpdateModalScrollHeight;

        _modalScroll = new ScrollContainer
        {
            Name = "PauseModalScroll",
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            FollowFocus = true,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Pass,
        };

        _mainMenuContainer = new VBoxContainer
        {
            Name = "PauseMainMenuContainer",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _mainMenuContainer.AddThemeConstantOverride("separation", 7);

        _titleLabel = new Label
        {
            Name = "PauseMenuTitle",
            Text = Loc.Get("pause.title"),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 18);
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
            padH: 12,
            padV: 7,
            fontSize: 14,
            keycapFontSize: 12,
            name: "PauseResumeButton",
            tooltipText: Loc.Get("pause.resume_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_resumeButton, isActive: true, brassAccent: false, padH: 12, padV: 7, fontSize: 14);
        _resumeButton.Pressed += () => _callbacks?.Resume();
        EnableKeyboardFocus(_resumeButton);

        _quickSaveButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("pause.quick_save"),
            "S",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 12,
            padV: 7,
            fontSize: 14,
            keycapFontSize: 12,
            name: "PauseQuickSaveButton",
            tooltipText: Loc.Get("pause.quick_save_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_quickSaveButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14);
        _quickSaveButton.Pressed += () => _callbacks?.QuickSave();
        EnableKeyboardFocus(_quickSaveButton);

        _quickLoadButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("pause.quick_load"),
            "L",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 12,
            padV: 7,
            fontSize: 14,
            keycapFontSize: 12,
            name: "PauseQuickLoadButton",
            tooltipText: Loc.Get("pause.quick_load_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_quickLoadButton, isActive: false, brassAccent: true, padH: 12, padV: 7, fontSize: 14);
        _quickLoadButton.Pressed += () => _callbacks?.QuickLoad();
        EnableKeyboardFocus(_quickLoadButton);

        _loadSampleButton = new Button
        {
            Name = "PauseLoadSampleButton",
            Text = Loc.Get("pause.load_sample"),
            CustomMinimumSize = new Vector2(0.0f, 36.0f),
            TooltipText = Loc.Get("pause.load_sample_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_loadSampleButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14);
        _loadSampleButton.Pressed += () => _callbacks?.LoadSample();
        EnableKeyboardFocus(_loadSampleButton);

        _newGameButton = new Button
        {
            Name = "PauseNewGameButton",
            Text = Loc.Get("pause.new_game"),
            CustomMinimumSize = new Vector2(0.0f, 36.0f),
            TooltipText = Loc.Get("pause.new_game_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_newGameButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14);
        _newGameButton.Pressed += () => _callbacks?.NewGame();
        EnableKeyboardFocus(_newGameButton);

        _settingsButton = new Button
        {
            Name = "PauseSettingsButton",
            Text = Loc.Get("pause.settings"),
            CustomMinimumSize = new Vector2(0.0f, 36.0f),
            TooltipText = Loc.Get("pause.settings_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_settingsButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14);
        EnableKeyboardFocus(_settingsButton);
        _settingsButton.Pressed += ShowSettingsView;

        _languageButton = new Button
        {
            Name = "PauseLanguageButton",
            Text = Loc.Get("pause.language_button"),
            CustomMinimumSize = new Vector2(0.0f, 36.0f),
            TooltipText = Loc.Get("pause.language_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_languageButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14);
        _languageButton.Pressed += () => _callbacks?.ToggleLanguage();
        EnableKeyboardFocus(_languageButton);

        _quitButton = new Button
        {
            Name = "PauseQuitButton",
            Text = Loc.Get("pause.quit"),
            CustomMinimumSize = new Vector2(0.0f, 36.0f),
            TooltipText = Loc.Get("pause.quit_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_quitButton, isActive: false, brassAccent: true, padH: 12, padV: 7, fontSize: 14);
        _quitButton.Pressed += () => _callbacks?.Quit();
        EnableKeyboardFocus(_quitButton);

        _statusLabel = new Label
        {
            Name = "PauseMenuStatus",
            Text = Loc.Get("pause.status_default"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            CustomMinimumSize = new Vector2(360.0f, 22.0f),
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 12);
        _statusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _mainMenuContainer.AddChild(_titleLabel);
        _mainMenuContainer.AddChild(_contextLabel);
        _mainMenuContainer.AddChild(CreateHorizontalDivider());
        _mainMenuContainer.AddChild(_resumeButton);
        _mainMenuContainer.AddChild(_quickSaveButton);
        _mainMenuContainer.AddChild(_quickLoadButton);
        _mainMenuContainer.AddChild(_loadSampleButton);
        _mainMenuContainer.AddChild(_newGameButton);
        _mainMenuContainer.AddChild(_settingsButton);
        _mainMenuContainer.AddChild(_languageButton);
        _mainMenuContainer.AddChild(_quitButton);

        _settingsContainer = BuildSettingsView();

        _rootVBox.AddChild(_mainMenuContainer);
        _rootVBox.AddChild(_settingsContainer);
        _rootVBox.AddChild(CreateHorizontalDivider());
        _rootVBox.AddChild(_statusLabel);

        _modalScroll.AddChild(_rootVBox);
        _modalPanel.AddChild(_modalScroll);
        center.AddChild(_modalPanel);
        _overlayRoot.AddChild(_backdrop);
        _overlayRoot.AddChild(center);
        AddChild(_overlayRoot);
        UpdateModalScrollHeight();
    }

    private void UpdateModalScrollHeight()
    {
        if (_modalScroll is null || _rootVBox is null || _overlayRoot is null)
        {
            return;
        }

        Vector2 viewportSize = _overlayRoot.Size.Y > 0.0f && _overlayRoot.Size.X > 0.0f
            ? _overlayRoot.Size
            : GetViewport().GetVisibleRect().Size;

        if (_modalPanel is not null)
        {
            float desiredWidth = _settingsContainer is { Visible: true } ? SettingsMinWidth : MainMenuMinWidth;
            float maxPanelWidth = viewportSize.X > 0.0f ? MathF.Max(280.0f, viewportSize.X - 32.0f) : desiredWidth;
            float targetWidth = MathF.Min(desiredWidth, maxPanelWidth);
            if (MathF.Abs(_modalPanel.CustomMinimumSize.X - targetWidth) > 0.5f)
            {
                _modalPanel.CustomMinimumSize = new Vector2(targetWidth, 0.0f);
            }
        }

        float contentHeight = _rootVBox.GetCombinedMinimumSize().Y;
        float maxScrollHeight = viewportSize.Y > 0.0f
            ? MathF.Max(160.0f, viewportSize.Y - 72.0f)
            : contentHeight;
        float targetHeight = MathF.Min(contentHeight, maxScrollHeight);
        if (MathF.Abs(_modalScroll.CustomMinimumSize.Y - targetHeight) > 0.5f)
        {
            _modalScroll.CustomMinimumSize = new Vector2(0.0f, targetHeight);
        }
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
        ShowMainMenuView(resetStatus: false);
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
        UpdateModalScrollHeight();
        if (IsInsideTree())
        {
            _resumeButton.GrabFocus();
        }
    }

    internal void ShowMainMenuView(bool resetStatus = true)
    {
        if (_mainMenuContainer is null || _settingsContainer is null || _modalPanel is null)
        {
            return;
        }

        bool returningFromSettings = _settingsContainer.Visible;
        _activeDraggingSlider = null;
        _settingsContainer.Visible = false;
        _mainMenuContainer.Visible = true;
        UpdateModalScrollHeight();
        if (resetStatus && !_isBusy)
        {
            SetLocalizedStatus("pause.status_default", isError: false, isSuccess: false);
        }

        if (returningFromSettings && _overlayRoot.Visible && IsInsideTree())
        {
            _settingsButton.GrabFocus();
        }
    }

    internal void ShowSettingsView()
    {
        if (_isBusy || _mainMenuContainer is null || _settingsContainer is null || _modalPanel is null)
        {
            return;
        }

        _mainMenuContainer.Visible = false;
        _settingsContainer.Visible = true;
        UpdateModalScrollHeight();
        SyncSettingsValues(_settingsCallbacks?.GetCurrentSettings() ?? UserSettings.Default);
        SetLocalizedStatus("pause.settings.status_ready", isError: false, isSuccess: false);
        if (IsInsideTree())
        {
            _languageOption.GrabFocus();
        }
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
        ShowMainMenuView(resetStatus: false);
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

        _settingsButton.Text = Loc.Get("pause.settings");
        _settingsButton.TooltipText = Loc.Get("pause.settings_tooltip");

        _languageButton.Text = Loc.Get("pause.language_button");
        _languageButton.TooltipText = Loc.Get("pause.language_tooltip");

        _quitButton.Text = Loc.Get("pause.quit");
        _quitButton.TooltipText = Loc.Get("pause.quit_tooltip");

        ApplySettingsLocalization();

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
        _settingsButton.Disabled = _isBusy;
        _languageButton.Disabled = _isBusy;
        _quitButton.Disabled = false;
        SyncSettingsDisabledState();
    }

    private ColorRect CreateHorizontalDivider()
    {
        var rect = new ColorRect
        {
            CustomMinimumSize = new Vector2(0.0f, 1.0f),
            Color = CivitasUiTheme.HairlineDivider,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _modalDividers.Add(rect);
        return rect;
    }
}
