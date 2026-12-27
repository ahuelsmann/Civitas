using System.Globalization;
using Civitas.Client.V2.Rendering;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class PauseMenuV2Overlay : CanvasLayer
{
    private UiSettingsStateV2 _settings = new();

    private ColorRect _backdrop = null!;
    private PanelContainer _frame = null!;
    private Label _titleLabel = null!;
    private Label _statusLabel = null!;

    private Button _btnResume = null!;
    private Button _btnSave = null!;
    private Button _btnLoad = null!;
    private Button _btnNewGame = null!;

    private Label _lblSettingsHeader = null!;
    private Label _lblLanguage = null!;
    private Button _btnLangDe = null!;
    private Button _btnLangEn = null!;

    private Label _lblTheme = null!;
    private Button _btnThemeDark = null!;
    private Button _btnThemeLight = null!;

    private Label _lblTimeOfDay = null!;
    private Button _btnDay = null!;
    private Button _btnSunset = null!;
    private Button _btnDusk = null!;
    private Button _btnNight = null!;

    private Label _lblWeather = null!;
    private Button _btnClear = null!;
    private Button _btnFog = null!;
    private Button _btnRain = null!;
    private Button _btnSnow = null!;

    private Label _lblAudio = null!;
    private Button _btnMute = null!;
    private HSlider _volumeSlider = null!;
    private Label _lblVolumeVal = null!;

    public event Action? ResumeRequested;
    public event Action? SaveGameRequested;
    public event Action? LoadGameRequested;
    public event Action? NewGameRequested;
    public event Action? SettingsChanged;

    public bool IsOpen => _backdrop is not null && _backdrop.Visible;

    public override void _Ready()
    {
        Name = "PauseMenuV2Overlay";
        Layer = 26;
        BuildUi();
        SetOpen(false);
    }

    public void Bind(UiSettingsStateV2 settings)
    {
        _settings = settings;
        RefreshVisuals();
    }

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (_backdrop is null) return;
        _backdrop.Visible = open;
        if (open)
        {
            RefreshVisuals();
        }
    }

    public void SetStatusMessage(string message)
    {
        if (_statusLabel is not null)
        {
            _statusLabel.Text = message;
        }
    }

    public void RefreshVisuals()
    {
        if (_backdrop is null) return;
        UiThemeModeV2 theme = _settings.Theme;

        _backdrop.Color = UiStyleV2.BackdropColor(theme);
        _frame.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme, elevated: true));
        _titleLabel.Text = _settings.T("CIVITAS V2 — SPIELMENÜ [ESC]", "CIVITAS V2 — PAUSE MENU [ESC]");
        _titleLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        _statusLabel.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));

        _btnResume.Text = _settings.T("Fortsetzen [Esc]", "Resume [Esc]");
        _btnSave.Text = _settings.T("Spiel speichern (QuickSave)", "Save Game (QuickSave)");
        _btnLoad.Text = _settings.T("Spiel laden (QuickSave)", "Load Game (QuickSave)");
        _btnNewGame.Text = _settings.T("Neues Spiel starten", "Start New Game");

        UiStyleV2.ApplyButtonStyle(_btnResume, theme, isPrimary: true);
        UiStyleV2.ApplyButtonStyle(_btnSave, theme, isPrimary: true);
        UiStyleV2.ApplyButtonStyle(_btnLoad, theme, isPrimary: false);
        UiStyleV2.ApplyButtonStyle(_btnNewGame, theme, isPrimary: false);

        _lblSettingsHeader.Text = _settings.T("EINSTELLUNGEN", "SETTINGS");
        _lblSettingsHeader.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));

        _lblLanguage.Text = _settings.T("Sprache:", "Language:");
        _lblLanguage.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        UiStyleV2.ApplyButtonStyle(_btnLangDe, theme, isActive: _settings.Language == UiLanguageV2.De);
        UiStyleV2.ApplyButtonStyle(_btnLangEn, theme, isActive: _settings.Language == UiLanguageV2.En);

        _lblTheme.Text = _settings.T("UI-Theme:", "UI Theme:");
        _lblTheme.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        _btnThemeDark.Text = _settings.T("Dunkel (Dark)", "Dark");
        _btnThemeLight.Text = _settings.T("Hell (Light)", "Light");
        UiStyleV2.ApplyButtonStyle(_btnThemeDark, theme, isActive: _settings.Theme == UiThemeModeV2.Dark);
        UiStyleV2.ApplyButtonStyle(_btnThemeLight, theme, isActive: _settings.Theme == UiThemeModeV2.Light);

        _lblTimeOfDay.Text = _settings.T("Tag / Nacht:", "Day / Night:");
        _lblTimeOfDay.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        _btnDay.Text = _settings.T("Morgen", "Morning");
        _btnSunset.Text = _settings.T("Sonnenuntergang", "Sunset");
        _btnDusk.Text = _settings.T("Dämmerung", "Dusk");
        _btnNight.Text = _settings.T("Nacht", "Night");
        UiStyleV2.ApplyButtonStyle(_btnDay, theme, isActive: _settings.DayTimeMode == AtmosphereModeV2.NordicDay);
        UiStyleV2.ApplyButtonStyle(_btnSunset, theme, isActive: _settings.DayTimeMode == AtmosphereModeV2.NordicSunset);
        UiStyleV2.ApplyButtonStyle(_btnDusk, theme, isActive: _settings.DayTimeMode == AtmosphereModeV2.NordicDusk);
        UiStyleV2.ApplyButtonStyle(_btnNight, theme, isActive: _settings.DayTimeMode == AtmosphereModeV2.NordicNight);

        _lblWeather.Text = _settings.T("Wetter (Zero-VolumetricFog):", "Weather (Zero-VolumetricFog):");
        _lblWeather.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        _btnClear.Text = _settings.T("Klar", "Clear");
        _btnFog.Text = _settings.T("Nordischer Nebel", "Nordic Fog");
        _btnRain.Text = _settings.T("Leichter Regen", "Light Rain");
        _btnSnow.Text = _settings.T("Schneefall", "Snowfall");
        UiStyleV2.ApplyButtonStyle(_btnClear, theme, isActive: _settings.Weather == WeatherModeV2.Clear);
        UiStyleV2.ApplyButtonStyle(_btnFog, theme, isActive: _settings.Weather == WeatherModeV2.NordicFog);
        UiStyleV2.ApplyButtonStyle(_btnRain, theme, isActive: _settings.Weather == WeatherModeV2.LightRain);
        UiStyleV2.ApplyButtonStyle(_btnSnow, theme, isActive: _settings.Weather == WeatherModeV2.Snowfall);

        _lblAudio.Text = _settings.T("Audio-Lautstärke:", "Audio Volume:");
        _lblAudio.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        _btnMute.Text = _settings.AudioMuted
            ? _settings.T("Stumm: AN", "Muted: ON")
            : _settings.T("Stumm: AUS", "Muted: OFF");
        UiStyleV2.ApplyButtonStyle(_btnMute, theme, isActive: _settings.AudioMuted);
        _volumeSlider.SetValueNoSignal(_settings.AudioVolume * 100.0);
        _lblVolumeVal.Text = string.Create(CultureInfo.InvariantCulture, $"{Mathf.RoundToInt(_settings.AudioVolume * 100f)}%");
        _lblVolumeVal.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));
    }

    private void BuildUi()
    {
        _backdrop = new ColorRect
        {
            Color = UiStyleV2.BackdropColor(UiThemeModeV2.Dark),
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
        };
        AddChild(_backdrop);

        var center = new CenterContainer
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
        };
        _backdrop.AddChild(center);

        _frame = new PanelContainer
        {
            CustomMinimumSize = new Vector2(820, 440),
        };
        _frame.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(UiThemeModeV2.Dark, elevated: true));
        center.AddChild(_frame);

        var rootVbox = new VBoxContainer();
        rootVbox.AddThemeConstantOverride("separation", 14);
        _frame.AddChild(rootVbox);

        _titleLabel = new Label { Text = "CIVITAS V2 — SPIELMENÜ [ESC]" };
        _titleLabel.AddThemeFontSizeOverride("font_size", 19);
        rootVbox.AddChild(_titleLabel);

        var columns = new HBoxContainer();
        columns.AddThemeConstantOverride("separation", 24);
        columns.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        rootVbox.AddChild(columns);

        // Left column: Save / Load / Resume / New Game
        var leftCol = new VBoxContainer { CustomMinimumSize = new Vector2(250, 0) };
        leftCol.AddThemeConstantOverride("separation", 10);
        columns.AddChild(leftCol);

        _btnResume = AddMenuBtn(leftCol, "Fortsetzen [Esc]", () => ResumeRequested?.Invoke());
        _btnSave = AddMenuBtn(leftCol, "Spiel speichern", () => SaveGameRequested?.Invoke());
        _btnLoad = AddMenuBtn(leftCol, "Spiel laden", () => LoadGameRequested?.Invoke());
        _btnNewGame = AddMenuBtn(leftCol, "Neues Spiel starten", () => NewGameRequested?.Invoke());

        _statusLabel = new Label
        {
            Text = "Speicherort: user://saves/civitas_v2_quicksave.json",
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
        };
        _statusLabel.AddThemeFontSizeOverride("font_size", 11);
        leftCol.AddChild(_statusLabel);

        // Right column: Settings
        var rightCol = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        rightCol.AddThemeConstantOverride("separation", 10);
        columns.AddChild(rightCol);

        _lblSettingsHeader = new Label { Text = "EINSTELLUNGEN" };
        _lblSettingsHeader.AddThemeFontSizeOverride("font_size", 14);
        rightCol.AddChild(_lblSettingsHeader);

        // Language
        _lblLanguage = new Label { Text = "Sprache:" };
        _lblLanguage.AddThemeFontSizeOverride("font_size", 12);
        rightCol.AddChild(_lblLanguage);
        var langRow = new HBoxContainer();
        langRow.AddThemeConstantOverride("separation", 8);
        rightCol.AddChild(langRow);
        _btnLangDe = AddOptionBtn(langRow, "Deutsch", () => { _settings.Language = UiLanguageV2.De; NotifySettings(); });
        _btnLangEn = AddOptionBtn(langRow, "English", () => { _settings.Language = UiLanguageV2.En; NotifySettings(); });

        // Theme
        _lblTheme = new Label { Text = "UI-Theme:" };
        _lblTheme.AddThemeFontSizeOverride("font_size", 12);
        rightCol.AddChild(_lblTheme);
        var themeRow = new HBoxContainer();
        themeRow.AddThemeConstantOverride("separation", 8);
        rightCol.AddChild(themeRow);
        _btnThemeDark = AddOptionBtn(themeRow, "Dunkel (Dark)", () => { _settings.Theme = UiThemeModeV2.Dark; NotifySettings(); });
        _btnThemeLight = AddOptionBtn(themeRow, "Hell (Light)", () => { _settings.Theme = UiThemeModeV2.Light; NotifySettings(); });

        // Day/Night
        _lblTimeOfDay = new Label { Text = "Tag / Nacht:" };
        _lblTimeOfDay.AddThemeFontSizeOverride("font_size", 12);
        rightCol.AddChild(_lblTimeOfDay);
        var timeRow = new HBoxContainer();
        timeRow.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(timeRow);
        _btnDay = AddOptionBtn(timeRow, "Morgen", () => { _settings.DayTimeMode = AtmosphereModeV2.NordicDay; NotifySettings(); });
        _btnSunset = AddOptionBtn(timeRow, "Sonnenuntergang", () => { _settings.DayTimeMode = AtmosphereModeV2.NordicSunset; NotifySettings(); });
        _btnDusk = AddOptionBtn(timeRow, "Dämmerung", () => { _settings.DayTimeMode = AtmosphereModeV2.NordicDusk; NotifySettings(); });
        _btnNight = AddOptionBtn(timeRow, "Nacht", () => { _settings.DayTimeMode = AtmosphereModeV2.NordicNight; NotifySettings(); });

        // Weather
        _lblWeather = new Label { Text = "Wetter:" };
        _lblWeather.AddThemeFontSizeOverride("font_size", 12);
        rightCol.AddChild(_lblWeather);
        var weatherRow = new HBoxContainer();
        weatherRow.AddThemeConstantOverride("separation", 6);
        rightCol.AddChild(weatherRow);
        _btnClear = AddOptionBtn(weatherRow, "Klar", () => { _settings.Weather = WeatherModeV2.Clear; NotifySettings(); });
        _btnFog = AddOptionBtn(weatherRow, "Nordischer Nebel", () => { _settings.Weather = WeatherModeV2.NordicFog; NotifySettings(); });
        _btnRain = AddOptionBtn(weatherRow, "Leichter Regen", () => { _settings.Weather = WeatherModeV2.LightRain; NotifySettings(); });
        _btnSnow = AddOptionBtn(weatherRow, "Schneefall", () => { _settings.Weather = WeatherModeV2.Snowfall; NotifySettings(); });

        // Audio
        _lblAudio = new Label { Text = "Audio-Lautstärke:" };
        _lblAudio.AddThemeFontSizeOverride("font_size", 12);
        rightCol.AddChild(_lblAudio);
        var audioRow = new HBoxContainer();
        audioRow.AddThemeConstantOverride("separation", 10);
        rightCol.AddChild(audioRow);

        _btnMute = AddOptionBtn(audioRow, "Stumm: AUS", () => { _settings.AudioMuted = !_settings.AudioMuted; NotifySettings(); });
        _volumeSlider = new HSlider
        {
            MinValue = 0,
            MaxValue = 100,
            Step = 5,
            Value = 55,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(180, 24),
        };
        _volumeSlider.ValueChanged += val =>
        {
            _settings.AudioVolume = (float)(val / 100.0);
            NotifySettings();
        };
        audioRow.AddChild(_volumeSlider);

        _lblVolumeVal = new Label { Text = "55%", CustomMinimumSize = new Vector2(40, 0) };
        _lblVolumeVal.AddThemeFontSizeOverride("font_size", 12);
        audioRow.AddChild(_lblVolumeVal);
    }

    private void NotifySettings()
    {
        RefreshVisuals();
        SettingsChanged?.Invoke();
    }

    private static Button AddMenuBtn(VBoxContainer parent, string text, Action onClick)
    {
        Button btn = UiStyleV2.CreateButton(text, UiThemeModeV2.Dark, isPrimary: false, fontSize: 13);
        btn.CustomMinimumSize = new Vector2(0, 38);
        btn.Pressed += onClick;
        parent.AddChild(btn);
        return btn;
    }

    private static Button AddOptionBtn(HBoxContainer parent, string text, Action onClick)
    {
        Button btn = UiStyleV2.CreateButton(text, UiThemeModeV2.Dark, isPrimary: false, fontSize: 12);
        btn.Pressed += onClick;
        parent.AddChild(btn);
        return btn;
    }
}
