using Godot;

namespace Civitas.Client;

public partial class PauseGameMenuOverlay
{
    private bool _isThemeSubscribed;

    private void SubscribeToThemeChanges()
    {
        if (_isThemeSubscribed)
        {
            return;
        }

        CivitasUiTheme.ThemeChanged += OnThemeChanged;
        _isThemeSubscribed = true;
    }

    private void UnsubscribeFromThemeChanges()
    {
        if (!_isThemeSubscribed)
        {
            return;
        }

        CivitasUiTheme.ThemeChanged -= OnThemeChanged;
        _isThemeSubscribed = false;
    }

    private void OnThemeChanged()
    {
        if (!IsInsideTree() || IsQueuedForDeletion())
        {
            return;
        }

        if (OS.GetThreadCallerId() == OS.GetMainThreadId())
        {
            ApplyActiveTheme();
            return;
        }

        Callable.From(ApplyActiveThemeIfInsideTree).CallDeferred();
    }

    private void ApplyActiveThemeIfInsideTree()
    {
        if (IsInsideTree() && !IsQueuedForDeletion())
        {
            ApplyActiveTheme();
        }
    }

    private void ApplyActiveTheme()
    {
        if (_overlayRoot is null)
        {
            return;
        }

        if (_backdrop is not null)
        {
            _backdrop.Color = CivitasUiTheme.ObsidianBackdrop with { A = MathF.Min(0.82f, CivitasUiTheme.ObsidianBackdrop.A + 0.16f) };
        }

        _modalPanel?.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorderStrong,
                marginH: 20,
                marginV: 16,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 6,
                shadowSize: 16));

        foreach (ColorRect divider in _modalDividers)
        {
            divider.Color = CivitasUiTheme.HairlineDivider;
        }

        _titleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _contextLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        if (_resumeButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_resumeButton, isActive: true, brassAccent: false, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_quickSaveButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_quickLoadButton, isActive: false, brassAccent: true, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_loadSampleButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_newGameButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_settingsButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_languageButton, isActive: false, brassAccent: false, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_quitButton, isActive: false, brassAccent: true, padH: 12, padV: 7, fontSize: 14, preserveFocus: true);
            EnableKeyboardFocus(_resumeButton);
            EnableKeyboardFocus(_quickSaveButton);
            EnableKeyboardFocus(_quickLoadButton);
            EnableKeyboardFocus(_loadSampleButton);
            EnableKeyboardFocus(_newGameButton);
            EnableKeyboardFocus(_settingsButton);
            EnableKeyboardFocus(_languageButton);
            EnableKeyboardFocus(_quitButton);
        }

        if (_settingsTitleLabel is not null)
        {
            _settingsTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
            _settingsSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
            ApplySettingsLabelsTheme();
            StyleOptionButton(_languageOption);
            StyleOptionButton(_uiThemeOption);
            StyleOptionButton(_viewModeOption);
            StyleOptionButton(_terrainStyleOption);
            StyleOptionButton(_dayNightOption);
            StyleOptionButton(_windowModeOption);
            StyleSlider(_uiScaleSlider);
            StyleSlider(_zoomSpeedSlider);
            StyleSlider(_panSpeedSlider);
            StyleSlider(_masterVolumeSlider);
            StyleSlider(_musicVolumeSlider);
            StyleSlider(_sfxVolumeSlider);
            StyleDurationSpinBox(_dayDurationSpinBox);
            StyleDurationSpinBox(_duskDurationSpinBox);
            StyleDurationSpinBox(_nightDurationSpinBox);
            StyleDurationSpinBox(_dawnDurationSpinBox);
            _cycleTotalValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
            CivitasUiTheme.ApplyPillButtonTheme(_resetSettingsButton, isActive: false, brassAccent: true, padH: 12, padV: 6, fontSize: 14, preserveFocus: true);
            CivitasUiTheme.ApplyPillButtonTheme(_settingsBackButton, isActive: true, brassAccent: false, padH: 12, padV: 6, fontSize: 14, preserveFocus: true);
            EnableKeyboardFocus(_resetSettingsButton);
            EnableKeyboardFocus(_settingsBackButton);
        }

        if (_statusFormatter is not null)
        {
            ApplyStatusVisuals(_statusFormatter(Loc), _statusIsError, _statusIsSuccess);
        }
        else
        {
            _statusLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        }
    }

    private void ApplySettingsLabelsTheme()
    {
        Label[] settingLabels =
        [
            _languageSettingLabel,
            _uiThemeSettingLabel,
            _uiScaleSettingLabel,
            _viewModeSettingLabel,
            _terrainStyleSettingLabel,
            _zoomSpeedSettingLabel,
            _panSpeedSettingLabel,
            _dayNightSettingLabel,
            _dayDurationSettingLabel,
            _duskDurationSettingLabel,
            _nightDurationSettingLabel,
            _dawnDurationSettingLabel,
            _cycleTotalSettingLabel,
            _masterVolumeSettingLabel,
            _musicVolumeSettingLabel,
            _sfxVolumeSettingLabel,
            _windowModeSettingLabel,
        ];
        foreach (Label label in settingLabels)
        {
            label?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        }

        Label[] valueLabels =
        [
            _uiScaleValueLabel,
            _zoomSpeedValueLabel,
            _panSpeedValueLabel,
            _masterVolumeValueLabel,
            _musicVolumeValueLabel,
            _sfxVolumeValueLabel,
        ];
        foreach (Label label in valueLabels)
        {
            label?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        }
    }

    private static void StyleOptionButton(OptionButton option)
    {
        CivitasUiTheme.ApplyPillButtonTheme(option, isActive: false, brassAccent: false, padH: 9, padV: 3, fontSize: 13, preserveFocus: true);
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
                shadowSize: 10));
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
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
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
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
        };

        slider.AddThemeStyleboxOverride("slider", rail);
        slider.AddThemeStyleboxOverride("grabber_area", fill);
        slider.AddThemeStyleboxOverride("grabber_area_highlight", fillHighlight);
        if (!slider.HasMeta("civitas_focus_wired"))
        {
            slider.SetMeta("civitas_focus_wired", true);
            slider.FocusEntered += () => slider.AddThemeStyleboxOverride("slider", CreateSliderRailStyle(CivitasUiTheme.CyanAccent, borderWidth: 2));
            slider.FocusExited += () => slider.AddThemeStyleboxOverride("slider", CreateSliderRailStyle(CivitasUiTheme.CyanBorder, borderWidth: 1));
        }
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
            ContentMarginTop = 3,
            ContentMarginBottom = 3,
        };

    private static void EnableKeyboardFocus(Control control)
    {
        control.FocusMode = Control.FocusModeEnum.All;
        control.MouseForcePassScrollEvents = true;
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
                CornerRadiusTopLeft = 4,
                CornerRadiusTopRight = 4,
                CornerRadiusBottomLeft = 4,
                CornerRadiusBottomRight = 4,
            });
    }
}
