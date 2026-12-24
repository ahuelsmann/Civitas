using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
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
        if (_hudRoot is null)
        {
            return;
        }

        _pipFilledStyle = CivitasUiTheme.CreateMovementPipStyle(filled: true);
        _pipEmptyStyle = CivitasUiTheme.CreateMovementPipStyle(filled: false);

        ApplyTopBarTheme();
        ApplyToolbarsTheme();
        ApplyCityBuildQueueTheme();
        ApplyContextCardTheme();
        ApplyLedgerOverlayTheme();

        bool hadSnapshot = _hasRenderedSnapshot;
        _hasRenderedSnapshot = false;
        _renderedScale = null;
        _renderedGridVisible = null;
        _renderedOrbitsVisible = null;
        _renderedViewMode = null;
        _renderedTimeMode = null;
        _renderedYieldOverlayActive = null;
        _renderedYieldOverlayScale = null;
        _renderedCanSettle = null;
        _renderedCanUpgrade = null;
        _renderedShowControlsInCard = null;
        _hasRenderedUnitStats = false;
        _undoRedoDirty = true;
#if DEBUG
        _renderedDevToolsOpen = null;
#endif
        SyncUndoRedoButtons();
        if (hadSnapshot)
        {
            SyncCameraToggleButtons(_lastSnapshot.GridVisible, _lastSnapshot.OrbitsVisible, _lastSnapshot.Scale, _lastSnapshot.ViewMode, _lastSnapshot.TimeMode);
        }

        if (_currentScale == MapScale.City && _cityToolbarPanel is { Visible: true })
        {
            UpdateCityToolbar(_currentScale, null, _lastSnapshot.ActiveCityTool);
        }

        if (IsLedgerOpen)
        {
            RenderSortedEntries();
        }
    }

    private void ApplyTopBarTheme()
    {
        _resourcePanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 11, marginV: 5));
        _eraPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 11, marginV: 5));
        _scalePanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 8, marginV: 4));

        foreach (Control divider in _topBarDividers)
        {
            if (divider is ColorRect rect)
            {
                rect.Color = CivitasUiTheme.HairlineDivider;
            }
        }

        foreach (Control icon in _topBarIcons)
        {
            icon.QueueRedraw();
        }

        ApplyResourceChipTheme(_foodNameLabel, _foodValueLabel, _foodRateLabel, CivitasUiTheme.FoodAccent);
        ApplyResourceChipTheme(_materialsNameLabel, _materialsValueLabel, _materialsRateLabel, CivitasUiTheme.MaterialsAccent);
        ApplyResourceChipTheme(_energyNameLabel, _energyValueLabel, _energyRateLabel, CivitasUiTheme.EnergyAccent);
        ApplyResourceChipTheme(_creditsNameLabel, _creditsValueLabel, _creditsRateLabel, CivitasUiTheme.CreditsAccent);

        _eraLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _turnLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        foreach ((MapScale scale, Button button) in _scaleButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: scale == _lastSnapshot.Scale, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        }

        if (_menuButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_menuButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        }

#if DEBUG
        if (_devToolsButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_devToolsButton, isActive: _renderedDevToolsOpen == true, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        }
#endif
        ApplyZoomProgressBarTheme();
    }

    private static void ApplyResourceChipTheme(Label? nameLabel, Label? valueLabel, Label? rateLabel, Color accent)
    {
        nameLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        valueLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        rateLabel?.AddThemeColorOverride("font_color", accent);
    }

    private void ApplyToolbarsTheme()
    {
        _undoRedoPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 6, marginV: 4));
        _cameraPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 6, marginV: 4));
        _dockPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 6, marginV: 4));

        foreach (Control divider in _bottomHubDividers)
        {
            if (divider is ColorRect rect)
            {
                rect.Color = CivitasUiTheme.HairlineDivider;
            }
        }

        if (_cityToolbarPanel is not null)
        {
            _cityToolbarPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 4));
            if (_cityToolbarDivider is ColorRect cityDiv)
            {
                cityDiv.Color = CivitasUiTheme.HairlineDivider;
            }

            CivitasUiTheme.ApplyPillButtonTheme(_cityBackToPlanetButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        }

        ApplyCityPreviewBarTheme();

        if (_planetSiteToolbarPanel is not null)
        {
            _planetSiteToolbarPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 8, marginV: 4));
            if (_planetSiteToolbarDivider is ColorRect siteDiv)
            {
                siteDiv.Color = CivitasUiTheme.HairlineDivider;
            }

            CivitasUiTheme.ApplyPillButtonTheme(_planetSiteCloseButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
        }

        if (_endTurnButton is not null)
        {
            CivitasUiTheme.RefreshChamferedEndTurnTheme(_endTurnButton);
        }

        ApplyCompassButtonTheme();
        SyncLedgerTabButtons(IsLedgerOpen, _activeLedgerTab);
    }

    private void ApplyContextCardTheme()
    {
        _contextCardPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 11, marginV: 8));
        _contextTitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        _contextSubtitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        _contextCoordBadge?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 6, padV: 2, cornerRadius: 4));
        _contextCoordLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _contextDetailLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        if (_contextHelpButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_contextHelpButton, isActive: _showControlsInCard, brassAccent: false, padH: 6, padV: 1, fontSize: 12, preserveFocus: true);
            _contextHelpButton.AddThemeStyleboxOverride("focus", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.ObsidianButtonHover, CivitasUiTheme.CyanBorderActive, padH: 6, padV: 1, cornerRadius: 4, borderWidth: 2));
        }

        foreach (InspectorPropertyChip chip in _propertyChips)
        {
            chip.RenderedTone = null;
        }

        _mpPillPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.CyanActiveFill, CivitasUiTheme.CyanBorder, padH: 7, padV: 2, cornerRadius: 4));
        _apPillPanel?.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateButtonBox(CivitasUiTheme.BrassActiveFill, CivitasUiTheme.BrassBorder, padH: 7, padV: 2, cornerRadius: 4));
        _unitHealthLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        _settlementSummaryLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        _unitStatsLineLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        if (_primaryUnitActionButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_primaryUnitActionButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
            CivitasUiTheme.ApplyPillButtonTheme(_fortifyUnitButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
            CivitasUiTheme.ApplyPillButtonTheme(_improveTileButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
            CivitasUiTheme.ApplyPillButtonTheme(_terraformTileButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
            CivitasUiTheme.ApplyPillButtonTheme(_settleButton, isActive: false, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
            CivitasUiTheme.ApplyPillButtonTheme(_upgradeButton, isActive: false, brassAccent: false, padH: 8, padV: 3, fontSize: 13);
            CivitasUiTheme.ApplyPillButtonTheme(_buildSiteToggleButton, isActive: _isSitePaletteOpen, brassAccent: true, padH: 8, padV: 3, fontSize: 13);
        }

        foreach (Button button in _recruitButtons.Values)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: false, padH: 7, padV: 3, fontSize: 12);
        }

        foreach (Button button in _catalogRecruitButtons.Values)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: false, brassAccent: true, padH: 7, padV: 3, fontSize: 12);
        }
    }

    private void ApplyLedgerOverlayTheme()
    {
        if (_ledgerBackdrop is not null)
        {
            _ledgerBackdrop.Color = CivitasUiTheme.ObsidianBackdrop;
        }

        _ledgerPanel?.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorderStrong,
                marginH: 14,
                marginV: 11,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 5,
                shadowSize: 14));
        _ledgerTitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _ledgerSubtitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        if (_ledgerCloseButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_ledgerCloseButton, isActive: false, brassAccent: true, padH: 10, padV: 4, fontSize: 13);
        }

        if (_ledgerTree is not null)
        {
            CivitasUiTheme.StyleLedgerTree(_ledgerTree);
        }

        _progressionPreviewPanel?.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 11, marginV: 8));
        _progressionPreviewTitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        _progressionPreviewImpactLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        if (_progressionUnlockButton is not null)
        {
            CivitasUiTheme.ApplyPillButtonTheme(_progressionUnlockButton, isActive: false, brassAccent: true, padH: 10, padV: 4, fontSize: 13);
        }
    }
}
