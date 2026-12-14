using Civitas.Application.Localization;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

public partial class PauseGameMenuOverlay
{
    private VBoxContainer _settingsContainer = null!;
    private Label _settingsTitleLabel = null!;
    private Label _settingsSubtitleLabel = null!;

    private Label _languageSettingLabel = null!;
    private OptionButton _languageOption = null!;

    private Label _viewModeSettingLabel = null!;
    private OptionButton _viewModeOption = null!;

    private Label _zoomSpeedSettingLabel = null!;
    private HSlider _zoomSpeedSlider = null!;
    private Label _zoomSpeedValueLabel = null!;

    private Label _panSpeedSettingLabel = null!;
    private HSlider _panSpeedSlider = null!;
    private Label _panSpeedValueLabel = null!;

    private Label _dayNightSettingLabel = null!;
    private OptionButton _dayNightOption = null!;

    private Label _masterVolumeSettingLabel = null!;
    private HSlider _masterVolumeSlider = null!;
    private Label _masterVolumeValueLabel = null!;

    private Label _musicVolumeSettingLabel = null!;
    private HSlider _musicVolumeSlider = null!;
    private Label _musicVolumeValueLabel = null!;

    private Label _sfxVolumeSettingLabel = null!;
    private HSlider _sfxVolumeSlider = null!;
    private Label _sfxVolumeValueLabel = null!;

    private Label _windowModeSettingLabel = null!;
    private OptionButton _windowModeOption = null!;

    private Button _resetSettingsButton = null!;
    private Button _settingsBackButton = null!;

    private bool _suppressSettingsEvents;
    private HSlider? _activeDraggingSlider;

    internal bool IsDraggingAnySlider => _activeDraggingSlider is not null;

    internal UserSettings ApplyActiveSliderValue(UserSettings baseline)
    {
        if (_activeDraggingSlider is null)
        {
            return baseline;
        }

        if (ReferenceEquals(_activeDraggingSlider, _zoomSpeedSlider))
        {
            return (baseline with { ZoomSpeed = (float)_zoomSpeedSlider.Value }).Normalize();
        }

        if (ReferenceEquals(_activeDraggingSlider, _panSpeedSlider))
        {
            return (baseline with { PanSpeed = (float)_panSpeedSlider.Value }).Normalize();
        }

        if (ReferenceEquals(_activeDraggingSlider, _masterVolumeSlider))
        {
            return (baseline with { MasterVolume = (float)(_masterVolumeSlider.Value / 100.0) }).Normalize();
        }

        if (ReferenceEquals(_activeDraggingSlider, _musicVolumeSlider))
        {
            return (baseline with { MusicVolume = (float)(_musicVolumeSlider.Value / 100.0) }).Normalize();
        }

        if (ReferenceEquals(_activeDraggingSlider, _sfxVolumeSlider))
        {
            return (baseline with { SfxVolume = (float)(_sfxVolumeSlider.Value / 100.0) }).Normalize();
        }

        return baseline;
    }

    private VBoxContainer BuildSettingsView()
    {
        var container = new VBoxContainer
        {
            Name = "PauseSettingsContainer",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        container.AddThemeConstantOverride("separation", 8);

        _settingsTitleLabel = new Label
        {
            Name = "PauseSettingsTitle",
            Text = Loc.Get("pause.settings.title"),
            HorizontalAlignment = HorizontalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _settingsTitleLabel.AddThemeFontSizeOverride("font_size", 21);
        _settingsTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _settingsSubtitleLabel = new Label
        {
            Name = "PauseSettingsSubtitle",
            Text = Loc.Get("pause.settings.subtitle"),
            HorizontalAlignment = HorizontalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _settingsSubtitleLabel.AddThemeFontSizeOverride("font_size", 12);
        _settingsSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        container.AddChild(_settingsTitleLabel);
        container.AddChild(_settingsSubtitleLabel);
        container.AddChild(CreateHorizontalDivider());

        var rows = new VBoxContainer
        {
            Name = "PauseSettingsRows",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        rows.AddThemeConstantOverride("separation", 7);

        (_languageSettingLabel, _languageOption) = AddOptionRow(
            rows,
            "SettingsLanguageOption",
            Loc.Get("pause.settings.language"),
            [CivitasLanguage.German.GetNativeDisplayName(), CivitasLanguage.English.GetNativeDisplayName()],
            index =>
            {
                string code = index == 1 ? UserSettings.EnglishLanguageCode : UserSettings.DefaultLanguageCode;
                CommitSettingsUpdate(s => s with { LanguageCode = code });
            });

        (_viewModeSettingLabel, _viewModeOption) = AddOptionRow(
            rows,
            "SettingsViewModeOption",
            Loc.Get("pause.settings.view_mode"),
            [Loc.Get("pause.settings.view_3d"), Loc.Get("pause.settings.view_2d")],
            index =>
            {
                string mode = index == 1 ? UserSettings.ViewMode2D : UserSettings.ViewMode3D;
                CommitSettingsUpdate(s => s with { DefaultViewMode = mode });
            });

        (_zoomSpeedSettingLabel, _zoomSpeedSlider, _zoomSpeedValueLabel) = AddSliderRow(
            rows,
            "SettingsZoomSpeedSlider",
            Loc.Get("pause.settings.zoom_speed"),
            UserSettings.MinSpeed,
            UserSettings.MaxSpeed,
            step: 0.05,
            value => Loc.Format("pause.settings.speed_format", value),
            value => PreviewSettingsUpdate(s => s with { ZoomSpeed = (float)value }),
            value => CommitSettingsUpdate(s => s with { ZoomSpeed = (float)value }));

        (_panSpeedSettingLabel, _panSpeedSlider, _panSpeedValueLabel) = AddSliderRow(
            rows,
            "SettingsPanSpeedSlider",
            Loc.Get("pause.settings.pan_speed"),
            UserSettings.MinSpeed,
            UserSettings.MaxSpeed,
            step: 0.05,
            value => Loc.Format("pause.settings.speed_format", value),
            value => PreviewSettingsUpdate(s => s with { PanSpeed = (float)value }),
            value => CommitSettingsUpdate(s => s with { PanSpeed = (float)value }));

        (_dayNightSettingLabel, _dayNightOption) = AddOptionRow(
            rows,
            "SettingsDayNightOption",
            Loc.Get("pause.settings.day_night"),
            GetLocalizedDayNightLabels(),
            index =>
            {
                string mode = index >= 0 && index < UserSettings.SupportedDayNightModes.Count
                    ? UserSettings.SupportedDayNightModes[index]
                    : UserSettings.DayNightAuto;
                CommitSettingsUpdate(s => s with { DayNightCycleMode = mode });
            });

        (_masterVolumeSettingLabel, _masterVolumeSlider, _masterVolumeValueLabel) = AddSliderRow(
            rows,
            "SettingsMasterVolumeSlider",
            Loc.Get("pause.settings.master_volume"),
            minValue: 0.0,
            maxValue: 100.0,
            step: 1.0,
            value => Loc.Format("pause.settings.percent_format", (int)Math.Round(value)),
            value => PreviewSettingsUpdate(s => s with { MasterVolume = (float)(value / 100.0) }),
            value => CommitSettingsUpdate(s => s with { MasterVolume = (float)(value / 100.0) }));

        (_musicVolumeSettingLabel, _musicVolumeSlider, _musicVolumeValueLabel) = AddSliderRow(
            rows,
            "SettingsMusicVolumeSlider",
            Loc.Get("pause.settings.music_volume"),
            minValue: 0.0,
            maxValue: 100.0,
            step: 1.0,
            value => Loc.Format("pause.settings.percent_format", (int)Math.Round(value)),
            value => PreviewSettingsUpdate(s => s with { MusicVolume = (float)(value / 100.0) }),
            value => CommitSettingsUpdate(s => s with { MusicVolume = (float)(value / 100.0) }));

        (_sfxVolumeSettingLabel, _sfxVolumeSlider, _sfxVolumeValueLabel) = AddSliderRow(
            rows,
            "SettingsSfxVolumeSlider",
            Loc.Get("pause.settings.sfx_volume"),
            minValue: 0.0,
            maxValue: 100.0,
            step: 1.0,
            value => Loc.Format("pause.settings.percent_format", (int)Math.Round(value)),
            value => PreviewSettingsUpdate(s => s with { SfxVolume = (float)(value / 100.0) }),
            value => CommitSettingsUpdate(s => s with { SfxVolume = (float)(value / 100.0) }));

        (_windowModeSettingLabel, _windowModeOption) = AddOptionRow(
            rows,
            "SettingsWindowModeOption",
            Loc.Get("pause.settings.window_mode"),
            GetLocalizedWindowModeLabels(),
            index =>
            {
                string mode = index >= 0 && index < UserSettings.SupportedWindowStartModes.Count
                    ? UserSettings.SupportedWindowStartModes[index]
                    : UserSettings.WindowMaximized;
                CommitSettingsUpdate(s => s with { WindowStartMode = mode });
            });

        container.AddChild(rows);
        container.AddChild(CreateHorizontalDivider());

        var footer = new HBoxContainer
        {
            Name = "PauseSettingsFooter",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        footer.AddThemeConstantOverride("separation", 10);

        _resetSettingsButton = new Button
        {
            Name = "PauseSettingsResetButton",
            Text = Loc.Get("pause.settings.reset"),
            CustomMinimumSize = new Vector2(0.0f, 38.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            TooltipText = Loc.Get("pause.settings.reset_tooltip"),
        };
        CivitasUiTheme.ApplyPillButtonTheme(_resetSettingsButton, isActive: false, brassAccent: true, padH: 14, padV: 8, fontSize: 14);
        EnableKeyboardFocus(_resetSettingsButton);
        _resetSettingsButton.Pressed += () => _settingsCallbacks?.ResetSettings();

        _settingsBackButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("pause.settings.back"),
            "Esc",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 14,
            padV: 8,
            fontSize: 14,
            keycapFontSize: 11,
            name: "PauseSettingsBackButton",
            tooltipText: Loc.Get("pause.settings.back_tooltip"));
        _settingsBackButton.SizeFlagsHorizontal = Control.SizeFlags.ExpandFill;
        CivitasUiTheme.ApplyPillButtonTheme(_settingsBackButton, isActive: true, brassAccent: false, padH: 14, padV: 8, fontSize: 14);
        EnableKeyboardFocus(_settingsBackButton);
        _settingsBackButton.Pressed += () => ShowMainMenuView();

        footer.AddChild(_resetSettingsButton);
        footer.AddChild(_settingsBackButton);
        container.AddChild(footer);

        return container;
    }

    internal void SyncSettingsValues(UserSettings settings, bool preserveActiveSlider = false)
    {
        if (_languageOption is null)
        {
            return;
        }

        UserSettings normalized = settings.Normalize();
        _suppressSettingsEvents = true;
        try
        {
            _languageOption.Selected = string.Equals(normalized.LanguageCode, UserSettings.EnglishLanguageCode, StringComparison.Ordinal)
                ? 1
                : 0;
            _viewModeOption.Selected = string.Equals(normalized.DefaultViewMode, UserSettings.ViewMode2D, StringComparison.Ordinal)
                ? 1
                : 0;

            if (!preserveActiveSlider || !ReferenceEquals(_activeDraggingSlider, _zoomSpeedSlider))
            {
                _zoomSpeedSlider.Value = normalized.ZoomSpeed;
                _zoomSpeedValueLabel.Text = Loc.Format("pause.settings.speed_format", normalized.ZoomSpeed);
            }

            if (!preserveActiveSlider || !ReferenceEquals(_activeDraggingSlider, _panSpeedSlider))
            {
                _panSpeedSlider.Value = normalized.PanSpeed;
                _panSpeedValueLabel.Text = Loc.Format("pause.settings.speed_format", normalized.PanSpeed);
            }

            _dayNightOption.Selected = FindOptionIndex(UserSettings.SupportedDayNightModes, normalized.DayNightCycleMode);

            if (!preserveActiveSlider || !ReferenceEquals(_activeDraggingSlider, _masterVolumeSlider))
            {
                double masterPct = Math.Round(normalized.MasterVolume * 100.0);
                _masterVolumeSlider.Value = masterPct;
                _masterVolumeValueLabel.Text = Loc.Format("pause.settings.percent_format", (int)masterPct);
            }

            if (!preserveActiveSlider || !ReferenceEquals(_activeDraggingSlider, _musicVolumeSlider))
            {
                double musicPct = Math.Round(normalized.MusicVolume * 100.0);
                _musicVolumeSlider.Value = musicPct;
                _musicVolumeValueLabel.Text = Loc.Format("pause.settings.percent_format", (int)musicPct);
            }

            if (!preserveActiveSlider || !ReferenceEquals(_activeDraggingSlider, _sfxVolumeSlider))
            {
                double sfxPct = Math.Round(normalized.SfxVolume * 100.0);
                _sfxVolumeSlider.Value = sfxPct;
                _sfxVolumeValueLabel.Text = Loc.Format("pause.settings.percent_format", (int)sfxPct);
            }

            _windowModeOption.Selected = FindOptionIndex(UserSettings.SupportedWindowStartModes, normalized.WindowStartMode);
        }
        finally
        {
            _suppressSettingsEvents = false;
        }
    }

    private void ApplySettingsLocalization()
    {
        if (_settingsContainer is null)
        {
            return;
        }

        _settingsTitleLabel.Text = Loc.Get("pause.settings.title");
        _settingsSubtitleLabel.Text = Loc.Get("pause.settings.subtitle");

        _languageSettingLabel.Text = Loc.Get("pause.settings.language");
        _viewModeSettingLabel.Text = Loc.Get("pause.settings.view_mode");
        _zoomSpeedSettingLabel.Text = Loc.Get("pause.settings.zoom_speed");
        _panSpeedSettingLabel.Text = Loc.Get("pause.settings.pan_speed");
        _dayNightSettingLabel.Text = Loc.Get("pause.settings.day_night");
        _masterVolumeSettingLabel.Text = Loc.Get("pause.settings.master_volume");
        _musicVolumeSettingLabel.Text = Loc.Get("pause.settings.music_volume");
        _sfxVolumeSettingLabel.Text = Loc.Get("pause.settings.sfx_volume");
        _windowModeSettingLabel.Text = Loc.Get("pause.settings.window_mode");

        UpdateOptionItems(_viewModeOption, [Loc.Get("pause.settings.view_3d"), Loc.Get("pause.settings.view_2d")]);
        UpdateOptionItems(_dayNightOption, GetLocalizedDayNightLabels());
        UpdateOptionItems(_windowModeOption, GetLocalizedWindowModeLabels());

        _zoomSpeedValueLabel.Text = Loc.Format("pause.settings.speed_format", _zoomSpeedSlider.Value);
        _panSpeedValueLabel.Text = Loc.Format("pause.settings.speed_format", _panSpeedSlider.Value);
        _masterVolumeValueLabel.Text = Loc.Format("pause.settings.percent_format", (int)Math.Round(_masterVolumeSlider.Value));
        _musicVolumeValueLabel.Text = Loc.Format("pause.settings.percent_format", (int)Math.Round(_musicVolumeSlider.Value));
        _sfxVolumeValueLabel.Text = Loc.Format("pause.settings.percent_format", (int)Math.Round(_sfxVolumeSlider.Value));

        _resetSettingsButton.Text = Loc.Get("pause.settings.reset");
        _resetSettingsButton.TooltipText = Loc.Get("pause.settings.reset_tooltip");
        HudKeycapFactory.SetButtonLabel(_settingsBackButton, Loc.Get("pause.settings.back"));
        _settingsBackButton.TooltipText = Loc.Get("pause.settings.back_tooltip");
    }

    private void SyncSettingsDisabledState()
    {
        if (_settingsContainer is null)
        {
            return;
        }

        _languageOption.Disabled = _isBusy;
        _viewModeOption.Disabled = _isBusy;
        _zoomSpeedSlider.Editable = !_isBusy;
        _panSpeedSlider.Editable = !_isBusy;
        _dayNightOption.Disabled = _isBusy;
        _masterVolumeSlider.Editable = !_isBusy;
        _musicVolumeSlider.Editable = !_isBusy;
        _sfxVolumeSlider.Editable = !_isBusy;
        _windowModeOption.Disabled = _isBusy;
        _resetSettingsButton.Disabled = _isBusy;
        HudKeycapFactory.SetButtonDisabled(_settingsBackButton, _isBusy);
    }

    private void PreviewSettingsUpdate(Func<UserSettings, UserSettings> updater)
    {
        if (_suppressSettingsEvents || _settingsCallbacks is not { } callbacks)
        {
            return;
        }

        UserSettings preview = updater(callbacks.GetCurrentSettings()).Normalize();
        callbacks.PreviewSettings(preview);
    }

    private void CommitSettingsUpdate(Func<UserSettings, UserSettings> updater)
    {
        if (_suppressSettingsEvents || _settingsCallbacks is not { } callbacks)
        {
            return;
        }

        callbacks.UpdateSettings(updater);
    }

    private (Label Label, OptionButton Option) AddOptionRow(
        VBoxContainer parent,
        string optionName,
        string labelText,
        string[] items,
        Action<int> onSelected)
    {
        var row = CreateSettingsRow();
        Label label = CreateSettingsLabel(labelText);

        var option = new OptionButton
        {
            Name = optionName,
            CustomMinimumSize = new Vector2(0.0f, 32.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        for (int i = 0; i < items.Length; i++)
        {
            option.AddItem(items[i], i);
        }

        StyleOptionButton(option);
        option.ItemSelected += index =>
        {
            if (!_suppressSettingsEvents)
            {
                onSelected((int)index);
            }
        };

        row.AddChild(label);
        row.AddChild(option);
        parent.AddChild(row);
        return (label, option);
    }

    private (Label Label, HSlider Slider, Label ValueLabel) AddSliderRow(
        VBoxContainer parent,
        string sliderName,
        string labelText,
        double minValue,
        double maxValue,
        double step,
        Func<double, string> formatValue,
        Action<double> onLivePreview,
        Action<double> onCommit)
    {
        var row = CreateSettingsRow();
        Label label = CreateSettingsLabel(labelText);

        var sliderBox = new HBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        sliderBox.AddThemeConstantOverride("separation", 10);

        var slider = new HSlider
        {
            Name = sliderName,
            MinValue = minValue,
            MaxValue = maxValue,
            Step = step,
            CustomMinimumSize = new Vector2(180.0f, 24.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ShrinkCenter,
            FocusMode = Control.FocusModeEnum.All,
            MouseDefaultCursorShape = Control.CursorShape.PointingHand,
        };
        StyleSlider(slider);

        var valueLabel = new Label
        {
            Name = $"{sliderName}Value",
            Text = formatValue(minValue),
            CustomMinimumSize = new Vector2(58.0f, 0.0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        valueLabel.AddThemeFontSizeOverride("font_size", 13);
        valueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        bool isDragging = false;
        slider.DragStarted += () =>
        {
            isDragging = true;
            _activeDraggingSlider = slider;
        };
        slider.ValueChanged += value =>
        {
            valueLabel.Text = formatValue(value);
            if (_suppressSettingsEvents)
            {
                return;
            }

            if (isDragging)
            {
                onLivePreview(value);
            }
            else
            {
                onCommit(value);
            }
        };
        slider.DragEnded += _ =>
        {
            isDragging = false;
            if (ReferenceEquals(_activeDraggingSlider, slider))
            {
                _activeDraggingSlider = null;
            }

            if (!_suppressSettingsEvents)
            {
                onCommit(slider.Value);
            }
        };

        sliderBox.AddChild(slider);
        sliderBox.AddChild(valueLabel);
        row.AddChild(label);
        row.AddChild(sliderBox);
        parent.AddChild(row);
        return (label, slider, valueLabel);
    }

    private string[] GetLocalizedDayNightLabels() =>
    [
        Loc.Get("pause.settings.day_night_auto"),
        Loc.Get("pause.settings.day_night_day"),
        Loc.Get("pause.settings.day_night_dusk"),
        Loc.Get("pause.settings.day_night_night"),
        Loc.Get("pause.settings.day_night_dawn"),
    ];

    private string[] GetLocalizedWindowModeLabels() =>
    [
        Loc.Get("pause.settings.window_maximized"),
        Loc.Get("pause.settings.window_windowed"),
        Loc.Get("pause.settings.window_fullscreen"),
    ];

    private static HBoxContainer CreateSettingsRow()
    {
        var row = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 12);
        return row;
    }

    private static Label CreateSettingsLabel(string text)
    {
        var label = new Label
        {
            Text = text,
            CustomMinimumSize = new Vector2(165.0f, 0.0f),
            VerticalAlignment = VerticalAlignment.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        label.AddThemeFontSizeOverride("font_size", 14);
        label.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        return label;
    }

    private static void StyleOptionButton(OptionButton option)
    {
        CivitasUiTheme.ApplyPillButtonTheme(option, isActive: false, brassAccent: false, padH: 10, padV: 4, fontSize: 13);
        EnableKeyboardFocus(option);
        PopupMenu popup = option.GetPopup();
        popup.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.CyanBorder,
                marginH: 6,
                marginV: 6,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 5,
                borderWidth: 1,
                shadowSize: 12));
        popup.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        popup.AddThemeColorOverride("font_hover_color", CivitasUiTheme.CyanAccent);
        popup.AddThemeFontSizeOverride("font_size", 13);
    }

    private static void StyleSlider(HSlider slider)
    {
        var rail = CreateSliderRailStyle(CivitasUiTheme.CyanBorder, borderWidth: 1);
        var focusedRail = CreateSliderRailStyle(CivitasUiTheme.CyanAccent, borderWidth: 2);
        var fill = new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.CyanActiveFill,
            BorderColor = CivitasUiTheme.CyanBorderActive,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };
        var fillHighlight = new StyleBoxFlat
        {
            BgColor = CivitasUiTheme.CyanAccent with { A = 0.45f },
            BorderColor = CivitasUiTheme.CyanAccent,
            BorderWidthLeft = 1,
            BorderWidthTop = 1,
            BorderWidthBottom = 1,
            CornerRadiusTopLeft = 4,
            CornerRadiusBottomLeft = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

        slider.AddThemeStyleboxOverride("slider", rail);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fillHighlight);
        slider.FocusEntered += () => slider.AddThemeStyleboxOverride("slider", focusedRail);
        slider.FocusExited += () => slider.AddThemeStyleboxOverride("slider", rail);
    }

    private static StyleBoxFlat CreateSliderRailStyle(Color borderColor, int borderWidth) =>
        new()
        {
            BgColor = CivitasUiTheme.ObsidianButton,
            BorderColor = borderColor,
            BorderWidthLeft = borderWidth,
            BorderWidthTop = borderWidth,
            BorderWidthRight = borderWidth,
            BorderWidthBottom = borderWidth,
            CornerRadiusTopLeft = 4,
            CornerRadiusTopRight = 4,
            CornerRadiusBottomLeft = 4,
            CornerRadiusBottomRight = 4,
            ContentMarginTop = 4,
            ContentMarginBottom = 4,
        };

    private static void EnableKeyboardFocus(Control control)
    {
        control.FocusMode = Control.FocusModeEnum.All;
        control.AddThemeStyleboxOverride(
            "focus",
            new StyleBoxFlat
            {
                DrawCenter = false,
                BorderColor = CivitasUiTheme.CyanBorderActive,
                BorderWidthLeft = 2,
                BorderWidthTop = 2,
                BorderWidthRight = 2,
                BorderWidthBottom = 2,
                CornerRadiusTopLeft = 5,
                CornerRadiusTopRight = 5,
                CornerRadiusBottomLeft = 5,
                CornerRadiusBottomRight = 5,
            });
    }

    private static void UpdateOptionItems(OptionButton option, string[] labels)
    {
        int count = Math.Min(option.ItemCount, labels.Length);
        for (int i = 0; i < count; i++)
        {
            option.SetItemText(i, labels[i]);
        }
    }

    private static int FindOptionIndex(IReadOnlyList<string> options, string value)
    {
        for (int i = 0; i < options.Count; i++)
        {
            if (string.Equals(options[i], value, StringComparison.Ordinal))
            {
                return i;
            }
        }

        return 0;
    }
}
