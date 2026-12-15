using Godot;

namespace Civitas.Client;

public partial class SpaceOperationsHud
{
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
        if (_panel is null)
        {
            return;
        }

        _panel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 10, marginV: 7));
        _headerTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        _spaceMetalsLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        _fusionFuelLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _exoticsLabel.AddThemeColorOverride("font_color", CivitasUiTheme.ExoticsAccent);
        _unitStatusLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        CivitasUiTheme.ApplyPillButtonTheme(_buildSpaceportButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        CivitasUiTheme.ApplyPillButtonTheme(_launchProbeButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        CivitasUiTheme.ApplyPillButtonTheme(_launchColonyButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        CivitasUiTheme.ApplyPillButtonTheme(_landColonyButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        CivitasUiTheme.ApplyPillButtonTheme(_jumpGateButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        CivitasUiTheme.ApplyPillButtonTheme(_returnHomeSystemButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        if (_launchBuoyButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_launchBuoyButton, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        }

        if (_launchMinerButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_launchMinerButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        }

        if (_deployBuoyButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_deployBuoyButton, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        }

        _renderedSignature = string.Empty;
    }
}
