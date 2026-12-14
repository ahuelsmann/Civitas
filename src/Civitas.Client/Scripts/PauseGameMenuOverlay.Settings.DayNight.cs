using Civitas.Application.Presentation;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

public partial class PauseGameMenuOverlay
{
    private Label _dayNightSettingLabel = null!;
    private OptionButton _dayNightOption = null!;

    private Label _dayDurationSettingLabel = null!;
    private SpinBox _dayDurationSpinBox = null!;

    private Label _duskDurationSettingLabel = null!;
    private SpinBox _duskDurationSpinBox = null!;

    private Label _nightDurationSettingLabel = null!;
    private SpinBox _nightDurationSpinBox = null!;

    private Label _dawnDurationSettingLabel = null!;
    private SpinBox _dawnDurationSpinBox = null!;

    private Label _cycleTotalSettingLabel = null!;
    private Label _cycleTotalValueLabel = null!;
    private DayNightCycleDurations _displayedDurations = DayNightCycleDurations.Default;

    private void BuildDayNightSettingsRows(VBoxContainer rows)
    {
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

        (_dayDurationSettingLabel, _dayDurationSpinBox) = AddDurationSpinBoxRow(
            rows,
            "SettingsDayDurationSpinBox",
            "pause.settings.day_duration",
            UserSettings.MinDayDurationSeconds,
            UserSettings.MaxDayDurationSeconds,
            UserSettings.ClampDayDurationSeconds,
            static (d, value) => d with { DaySeconds = value },
            static (s, value) => s with { DayDurationSeconds = value });

        (_duskDurationSettingLabel, _duskDurationSpinBox) = AddDurationSpinBoxRow(
            rows,
            "SettingsDuskDurationSpinBox",
            "pause.settings.dusk_duration",
            UserSettings.MinDuskDurationSeconds,
            UserSettings.MaxDuskDurationSeconds,
            UserSettings.ClampDuskDurationSeconds,
            static (d, value) => d with { DuskSeconds = value },
            static (s, value) => s with { DuskDurationSeconds = value });

        (_nightDurationSettingLabel, _nightDurationSpinBox) = AddDurationSpinBoxRow(
            rows,
            "SettingsNightDurationSpinBox",
            "pause.settings.night_duration",
            UserSettings.MinNightDurationSeconds,
            UserSettings.MaxNightDurationSeconds,
            UserSettings.ClampNightDurationSeconds,
            static (d, value) => d with { NightSeconds = value },
            static (s, value) => s with { NightDurationSeconds = value });

        (_dawnDurationSettingLabel, _dawnDurationSpinBox) = AddDurationSpinBoxRow(
            rows,
            "SettingsDawnDurationSpinBox",
            "pause.settings.dawn_duration",
            UserSettings.MinDawnDurationSeconds,
            UserSettings.MaxDawnDurationSeconds,
            UserSettings.ClampDawnDurationSeconds,
            static (d, value) => d with { DawnSeconds = value },
            static (s, value) => s with { DawnDurationSeconds = value });

        HBoxContainer totalRow = CreateSettingsRow();
        _cycleTotalSettingLabel = CreateSettingsLabel(Loc.Get("pause.settings.cycle_total_label"));
        _cycleTotalValueLabel = new Label
        {
            Name = "SettingsCycleTotalValue",
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cycleTotalValueLabel.AddThemeFontSizeOverride("font_size", 15);
        _cycleTotalValueLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        totalRow.AddChild(_cycleTotalSettingLabel);
        totalRow.AddChild(_cycleTotalValueLabel);
        rows.AddChild(totalRow);

        UpdateCycleTotalLabel();
    }

    private (Label Label, SpinBox SpinBox) AddDurationSpinBoxRow(
        VBoxContainer rows,
        string spinBoxName,
        string labelKey,
        float minSeconds,
        float maxSeconds,
        Func<float, float> clampSeconds,
        Func<DayNightCycleDurations, float, DayNightCycleDurations> applyDisplayed,
        Func<UserSettings, float, UserSettings> applyDuration)
    {
        HBoxContainer row = CreateSettingsRow();
        string labelText = Loc.Get(labelKey);
        Label label = CreateSettingsLabel(labelText);

        var spinBox = new SpinBox
        {
            Name = spinBoxName,
            MinValue = minSeconds,
            MaxValue = maxSeconds,
            Step = 0.1,
            CustomArrowStep = 1.0,
            CustomArrowRound = true,
            Suffix = " s",
            Alignment = HorizontalAlignment.Right,
            SelectAllOnFocus = true,
            UpdateOnTextChanged = false,
            AccessibilityName = labelText,
            TooltipText = labelText,
            CustomMinimumSize = new Vector2(0.0f, 36.0f),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        StyleDurationSpinBox(spinBox);
        spinBox.MouseForcePassScrollEvents = true;
        spinBox.GuiInput += ev => ForwardWheelToModalScroll(spinBox, ev);

        LineEdit lineEdit = spinBox.GetLineEdit();
        lineEdit.AccessibilityName = labelText;
        lineEdit.TooltipText = labelText;
        lineEdit.GuiInput += ev => ForwardWheelToModalScroll(lineEdit, ev);
        lineEdit.TextChanged += text =>
        {
            if (text.Contains(',', StringComparison.Ordinal))
            {
                int caret = lineEdit.CaretColumn;
                lineEdit.Text = text.Replace(',', '.');
                lineEdit.CaretColumn = Math.Clamp(caret, 0, lineEdit.Text.Length);
            }
        };

        spinBox.ValueChanged += value =>
        {
            if (_suppressSettingsEvents)
            {
                return;
            }

            float nextSeconds = clampSeconds((float)value);
            if (!double.IsFinite(value))
            {
                _suppressSettingsEvents = true;
                try
                {
                    spinBox.Value = Math.Round((double)nextSeconds, 1);
                }
                finally
                {
                    _suppressSettingsEvents = false;
                }
            }

            _displayedDurations = applyDisplayed(_displayedDurations, nextSeconds).Normalize();
            UpdateCycleTotalLabel();
            CommitSettingsUpdate(s => applyDuration(s, nextSeconds));
        };

        row.AddChild(label);
        row.AddChild(spinBox);
        rows.AddChild(row);
        return (label, spinBox);
    }

    private void SyncDayNightSettingsValues(UserSettings normalized, bool preserveActiveSlider)
    {
        _ = preserveActiveSlider;
        _dayNightOption.Selected = FindOptionIndex(UserSettings.SupportedDayNightModes, normalized.DayNightCycleMode);
        _displayedDurations = normalized.GetDayNightCycleDurations();

        _dayDurationSpinBox.Value = Math.Round((double)_displayedDurations.DaySeconds, 1);
        _duskDurationSpinBox.Value = Math.Round((double)_displayedDurations.DuskSeconds, 1);
        _nightDurationSpinBox.Value = Math.Round((double)_displayedDurations.NightSeconds, 1);
        _dawnDurationSpinBox.Value = Math.Round((double)_displayedDurations.DawnSeconds, 1);
        UpdateCycleTotalLabel();
    }

    private void ApplyDayNightSettingsLocalization()
    {
        _dayNightSettingLabel.Text = Loc.Get("pause.settings.day_night");
        UpdateOptionItems(_dayNightOption, GetLocalizedDayNightLabels());

        ApplySpinBoxLocalization(_dayDurationSettingLabel, _dayDurationSpinBox, "pause.settings.day_duration");
        ApplySpinBoxLocalization(_duskDurationSettingLabel, _duskDurationSpinBox, "pause.settings.dusk_duration");
        ApplySpinBoxLocalization(_nightDurationSettingLabel, _nightDurationSpinBox, "pause.settings.night_duration");
        ApplySpinBoxLocalization(_dawnDurationSettingLabel, _dawnDurationSpinBox, "pause.settings.dawn_duration");
        _cycleTotalSettingLabel.Text = Loc.Get("pause.settings.cycle_total_label");
        UpdateCycleTotalLabel();
    }

    private void ApplySpinBoxLocalization(Label label, SpinBox spinBox, string key)
    {
        string text = Loc.Get(key);
        label.Text = text;
        spinBox.AccessibilityName = text;
        spinBox.TooltipText = text;
        LineEdit lineEdit = spinBox.GetLineEdit();
        lineEdit.AccessibilityName = text;
        lineEdit.TooltipText = text;
    }

    private void SyncDayNightSettingsDisabledState()
    {
        _dayNightOption.Disabled = _isBusy;
        _dayDurationSpinBox.Editable = !_isBusy;
        _duskDurationSpinBox.Editable = !_isBusy;
        _nightDurationSpinBox.Editable = !_isBusy;
        _dawnDurationSpinBox.Editable = !_isBusy;
    }

    private void UpdateCycleTotalLabel()
    {
        if (_cycleTotalValueLabel is null)
        {
            return;
        }

        _cycleTotalValueLabel.Text = Loc.Format("pause.settings.cycle_total_format", _displayedDurations.TotalSeconds);
    }

    private static void StyleDurationSpinBox(SpinBox spinBox)
    {
        LineEdit lineEdit = spinBox.GetLineEdit();
        lineEdit.AddThemeStyleboxOverride("normal", CreateSliderRailStyle(CivitasUiTheme.CyanBorder, borderWidth: 1));
        lineEdit.AddThemeStyleboxOverride("focus", CreateSliderRailStyle(CivitasUiTheme.CyanAccent, borderWidth: 2));
        lineEdit.AddThemeStyleboxOverride("read_only", CreateSliderRailStyle(CivitasUiTheme.HairlineDivider, borderWidth: 1));
        lineEdit.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        lineEdit.AddThemeColorOverride("font_uneditable_color", CivitasUiTheme.TextSecondary);
        lineEdit.MouseForcePassScrollEvents = true;
        lineEdit.AddThemeFontSizeOverride("font_size", 15);
    }

    private void ForwardWheelToModalScroll(Control source, InputEvent ev)
    {
        if (ev is not InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.WheelUp or MouseButton.WheelDown } wheel)
        {
            return;
        }

        source.AcceptEvent();
        if (_modalScroll is not null)
        {
            float factor = wheel.Factor > 0.0f ? wheel.Factor : 1.0f;
            int delta = Mathf.RoundToInt(42.0f * factor);
            _modalScroll.ScrollVertical += wheel.ButtonIndex == MouseButton.WheelUp ? -delta : delta;
        }
    }

    private string[] GetLocalizedDayNightLabels() =>
    [
        Loc.Get("pause.settings.day_night_auto"),
        Loc.Get("pause.settings.day_night_day"),
        Loc.Get("pause.settings.day_night_dusk"),
        Loc.Get("pause.settings.day_night_night"),
        Loc.Get("pause.settings.day_night_dawn"),
    ];
}
