using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Progression;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private ColorRect _ledgerBackdrop = null!;

    internal void OpenOrSwitchLedger(
        LedgerTabKind tab,
        IReadOnlyList<LedgerRowViewModel> entries,
        MapScale activeScale,
        ProgressionState? progressionState = null)
    {
        if (_ledgerOverlayRoot is null)
        {
            return;
        }

        if (_activeLedgerTab != tab)
        {
            _hasExplicitSort = false;
        }

        _activeLedgerTab = tab;
        _progressionState = progressionState;
        _ledgerOverlayRoot.Visible = true;
        if (_cityToolbarPanel is not null)
        {
            _cityToolbarPanel.Visible = false;
        }

        if (_planetSiteToolbarPanel is not null)
        {
            _planetSiteToolbarPanel.Visible = false;
        }

        PopulateLedger(entries, activeScale);
        SyncLedgerTabButtons(isOpen: true, tab);
        _ledgerTree.GrabFocus();
    }

    internal void RefreshLedgerIfOpen(
        IReadOnlyList<LedgerRowViewModel> entries,
        MapScale activeScale,
        ProgressionState? progressionState = null)
    {
        if (IsLedgerOpen)
        {
            _progressionState = progressionState;
            PopulateLedger(entries, activeScale);
        }
    }

    public void CloseLedger()
    {
        if (_ledgerOverlayRoot is not null)
        {
            _ledgerOverlayRoot.Visible = false;
        }

        _hasRenderedSnapshot = false;
        _ledgerTree?.ReleaseFocus();
        SyncLedgerTabButtons(isOpen: false, _activeLedgerTab);
    }

    private void SyncLedgerTabButtons(bool isOpen, LedgerTabKind activeTab)
    {
        foreach ((LedgerTabKind tab, Button button) in _dockTabButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: isOpen && tab == activeTab, brassAccent: true, padH: 6, padV: 3, fontSize: 12);
        }

        foreach ((LedgerTabKind tab, Button button) in _overlayTabButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: isOpen && tab == activeTab, brassAccent: true, padH: 10, padV: 4, fontSize: 13);
        }
    }

    private void PopulateLedger(IReadOnlyList<LedgerRowViewModel> entries, MapScale activeScale)
    {
        _currentEntries = [.. entries];
        _currentScale = activeScale;
        _ledgerTitleLabel.Text = GetTabFullTitle(_activeLedgerTab);
        RenderSortedEntries();
    }

    private void RenderSortedEntries()
    {
        bool preserveCatalogOrder = _activeLedgerTab == LedgerTabKind.Trees && !_hasExplicitSort;
        IEnumerable<LedgerRowViewModel> ordered = preserveCatalogOrder
            ? _currentEntries
            : _sortColumn switch
            {
                0 => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Category, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Category, StringComparer.OrdinalIgnoreCase),
                1 => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Item, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Item, StringComparer.OrdinalIgnoreCase),
                2 => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Location, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Location, StringComparer.OrdinalIgnoreCase),
                _ => _sortAscending
                    ? _currentEntries.OrderBy(static e => e.Status, StringComparer.OrdinalIgnoreCase)
                    : _currentEntries.OrderByDescending(static e => e.Status, StringComparer.OrdinalIgnoreCase),
            };

        string sortText = preserveCatalogOrder
            ? Loc.Get("hud.ledger.sort_grouped")
            : string.Create(
                CultureInfo.InvariantCulture,
                $"{_ledgerTree.GetColumnTitle(_sortColumn)} ({Loc.Get(_sortAscending ? "hud.ledger.sort_asc" : "hud.ledger.sort_desc")})");
        _ledgerSubtitleLabel.Text = Loc.Format("hud.ledger.subtitle", Loc.GetScaleName(_currentScale), _currentEntries.Count, sortText);

        _ledgerTree.Clear();
        _treeRowNodeIds.Clear();
        TreeItem root = _ledgerTree.CreateItem();
        TreeItem? firstRow = null;
        TreeItem? matchingSelectedRow = null;

        foreach (LedgerRowViewModel entry in ordered)
        {
            TreeItem row = _ledgerTree.CreateItem(root);
            row.SetText(0, entry.Category);
            row.SetText(1, entry.Item);
            row.SetText(2, entry.Location);
            string statusText = entry.ProgressionNodeId is null &&
                                !entry.Status.Contains("Seed", StringComparison.OrdinalIgnoreCase)
                ? YieldDisplayFormatter.ExpandCompactYieldTokens(entry.Status, Loc)
                : entry.Status;
            row.SetText(3, statusText);

            if (entry.NodeStatus.HasValue)
            {
                row.SetCustomColor(2, GetStatusBadgeColor(entry.NodeStatus.Value));
            }

            if (entry.ProgressionNodeId is not null)
            {
                _treeRowNodeIds[row] = entry.ProgressionNodeId;
                if (string.Equals(entry.ProgressionNodeId, _selectedProgressionNodeId, StringComparison.Ordinal))
                {
                    matchingSelectedRow = row;
                }
            }

            firstRow ??= row;
        }

        TreeItem? activeRow = matchingSelectedRow ?? firstRow;
        activeRow?.Select(0);
        if (activeRow is not null && _treeRowNodeIds.TryGetValue(activeRow, out string? activeNodeId))
        {
            _selectedProgressionNodeId = activeNodeId;
        }

        UpdateProgressionPreviewPanel();
    }

    private bool HandleLedgerSortKey(Key keycode)
    {
        if (!IsLedgerOpen)
        {
            return false;
        }

        int? targetCol = keycode switch
        {
            Key.Key1 => 0,
            Key.Key2 => 1,
            Key.Key3 => 2,
            Key.Key4 => 3,
            _ => null,
        };

        if (targetCol.HasValue)
        {
            SortByColumn(targetCol.Value);
            return true;
        }

        if (keycode == Key.Space)
        {
            Control? focused = GetViewport()?.GuiGetFocusOwner();
            if (focused is not null && focused != _ledgerTree)
            {
                return false;
            }

            _hasExplicitSort = true;
            _sortAscending = !_sortAscending;
            RenderSortedEntries();
            return true;
        }

        return false;
    }

    private void OnColumnTitleClicked(long column, long mouseButtonIndex)
    {
        if (mouseButtonIndex != (long)MouseButton.Left)
        {
            return;
        }

        SortByColumn((int)column);
    }

    private void SortByColumn(int colIndex)
    {
        if (_activeLedgerTab == LedgerTabKind.Trees && !_hasExplicitSort)
        {
            _hasExplicitSort = true;
            _sortColumn = colIndex;
            _sortAscending = true;
        }
        else if (_sortColumn == colIndex)
        {
            _sortAscending = !_sortAscending;
        }
        else
        {
            _hasExplicitSort = true;
            _sortColumn = colIndex;
            _sortAscending = true;
        }

        RenderSortedEntries();
    }

    private void BuildLedgerOverlay(Control root)
    {
        _ledgerOverlayRoot = new Control
        {
            Name = "LedgerOverlayRoot",
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerOverlayRoot.SetAnchorsPreset(Control.LayoutPreset.FullRect);

        _ledgerBackdrop = new ColorRect
        {
            Name = "LedgerBackdrop",
            Color = CivitasUiTheme.ObsidianBackdrop,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _ledgerBackdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _ledgerBackdrop.GuiInput += OnLedgerBackdropGuiInput;

        _ledgerPanel = new PanelContainer
        {
            Name = "CommandLedgerPanel",
            AnchorLeft = 0.08f,
            AnchorRight = 0.92f,
            AnchorTop = 0.11f,
            AnchorBottom = 0.85f,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _ledgerPanel.AddThemeStyleboxOverride(
            "panel",
            CivitasUiTheme.CreateGlassPanelStyle(
                CivitasUiTheme.BrassBorderStrong,
                marginH: 14,
                marginV: 11,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 5,
                shadowSize: 14));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 8);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 8);

        _ledgerTitleLabel = new Label
        {
            Text = Loc.Get($"hud.tabs.{LedgerTabDefinitions[0].LocalizationSlug}_full"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerTitleLabel.AddThemeFontSizeOverride("font_size", 18);
        _ledgerTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _ledgerCloseButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.ledger.close"),
            "Esc",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 10,
            padV: 4,
            fontSize: 13,
            keycapFontSize: 11,
            name: "LedgerCloseButton",
            tooltipText: Loc.Get("hud.ledger.close_tooltip"));
        CivitasUiTheme.ApplyPillButtonTheme(_ledgerCloseButton, isActive: false, brassAccent: true, padH: 10, padV: 4, fontSize: 13);
        _ledgerCloseButton.Pressed += () => _callbacks?.CloseLedger();

        headerRow.AddChild(_ledgerTitleLabel);
        headerRow.AddChild(_ledgerCloseButton);

        var overlayTabsRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlayTabsRow.AddThemeConstantOverride("h_separation", 5);
        overlayTabsRow.AddThemeConstantOverride("v_separation", 5);
        foreach (var (tab, keyText, slug) in LedgerTabDefinitions)
        {
            Button overlayTabButton = HudKeycapFactory.CreateKeycapButton(
                Loc.Get($"hud.tabs.{slug}_short"),
                keyText,
                KeycapAccent.Amber,
                isActive: false,
                placement: KeycapPlacement.Leading,
                padH: 10,
                padV: 4,
                fontSize: 13,
                keycapFontSize: 11,
                name: string.Create(CultureInfo.InvariantCulture, $"OverlayTab_{tab}"),
                tooltipText: Loc.Get($"hud.tabs.{slug}_full"));
            LedgerTabKind capturedTab = tab;
            overlayTabButton.Pressed += () => _callbacks?.OpenOrSwitchLedger(capturedTab);
            _overlayTabButtons[tab] = overlayTabButton;
            overlayTabsRow.AddChild(overlayTabButton);
        }

        var subtitleRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        subtitleRow.AddThemeConstantOverride("h_separation", 12);
        subtitleRow.AddThemeConstantOverride("v_separation", 4);

        _ledgerSubtitleLabel = new Label
        {
            Text = Loc.GetScaleName(MapScale.Planet),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerSubtitleLabel.AddThemeFontSizeOverride("font_size", 13);
        _ledgerSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var ledgerKeyLegend = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        ledgerKeyLegend.AddThemeConstantOverride("separation", 8);
        _ledgerHintSort = HudKeycapFactory.CreateKeycapHint("1-4", Loc.Get("hud.ledger.hint_sort"), KeycapAccent.Cyan);
        _ledgerHintFlip = HudKeycapFactory.CreateKeycapHint("Space", Loc.Get("hud.ledger.hint_flip"), KeycapAccent.Amber);
        _ledgerHintSwitch = HudKeycapFactory.CreateKeycapHint("F1-F7", Loc.Get("hud.ledger.hint_switch"), KeycapAccent.Amber);
        _ledgerHintClose = HudKeycapFactory.CreateKeycapHint("Esc", Loc.Get("hud.ledger.hint_close"), KeycapAccent.Cyan);
        ledgerKeyLegend.AddChild(_ledgerHintSort);
        ledgerKeyLegend.AddChild(_ledgerHintFlip);
        ledgerKeyLegend.AddChild(_ledgerHintSwitch);
        ledgerKeyLegend.AddChild(_ledgerHintClose);

        subtitleRow.AddChild(_ledgerSubtitleLabel);
        subtitleRow.AddChild(ledgerKeyLegend);

        _ledgerTree = new Tree
        {
            Columns = 4,
            ColumnTitlesVisible = true,
            HideRoot = true,
            FocusMode = Control.FocusModeEnum.All,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SelectMode = Tree.SelectModeEnum.Row,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _ledgerTree.SetColumnTitle(0, Loc.Get("hud.ledger.col_category"));
        _ledgerTree.SetColumnTitle(1, Loc.Get("hud.ledger.col_entity"));
        _ledgerTree.SetColumnTitle(2, Loc.Get("hud.ledger.col_location"));
        _ledgerTree.SetColumnTitle(3, Loc.Get("hud.ledger.col_status"));
        _ledgerTree.SetColumnExpandRatio(0, 1);
        _ledgerTree.SetColumnExpandRatio(1, 2);
        _ledgerTree.SetColumnExpandRatio(2, 1);
        _ledgerTree.SetColumnExpandRatio(3, 3);
        CivitasUiTheme.StyleLedgerTree(_ledgerTree);
        _ledgerTree.ColumnTitleClicked += OnColumnTitleClicked;
        _ledgerTree.ItemSelected += OnLedgerTreeItemSelected;

        BuildProgressionPreviewPanel();

        vbox.AddChild(headerRow);
        vbox.AddChild(overlayTabsRow);
        vbox.AddChild(subtitleRow);
        vbox.AddChild(_ledgerTree);
        vbox.AddChild(_progressionPreviewPanel);
        _ledgerPanel.AddChild(vbox);

        _ledgerOverlayRoot.AddChild(_ledgerBackdrop);
        _ledgerOverlayRoot.AddChild(_ledgerPanel);
        root.AddChild(_ledgerOverlayRoot);
    }

    private void OnLedgerBackdropGuiInput(InputEvent @event)
    {
        if (@event is InputEventMouseButton mouseButton &&
            mouseButton.Pressed &&
            mouseButton.ButtonIndex == MouseButton.Left)
        {
            _callbacks?.CloseLedger();
            GetViewport().SetInputAsHandled();
        }
    }

    private string GetTabFullTitle(LedgerTabKind tab)
    {
        foreach (var (candidate, _, slug) in LedgerTabDefinitions)
        {
            if (candidate == tab)
            {
                return Loc.Get($"hud.tabs.{slug}_full");
            }
        }

        return Loc.Get($"hud.tabs.{LedgerTabDefinitions[0].LocalizationSlug}_full");
    }
}
