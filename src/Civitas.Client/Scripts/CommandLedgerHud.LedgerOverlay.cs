using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Progression;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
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
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: isOpen && tab == activeTab, brassAccent: true, padH: 9, padV: 5, fontSize: 14);
        }

        foreach ((LedgerTabKind tab, Button button) in _overlayTabButtons)
        {
            CivitasUiTheme.ApplyPillButtonTheme(button, isActive: isOpen && tab == activeTab, brassAccent: true, padH: 11, padV: 5, fontSize: 14);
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
            ? "Grouped (Tree · Era)"
            : string.Create(CultureInfo.InvariantCulture, $"{_ledgerTree.GetColumnTitle(_sortColumn)} ({(_sortAscending ? "ASC" : "DESC")})");
        _ledgerSubtitleLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Scale: {_currentScale}  |  Rows: {_currentEntries.Count}  |  Sort: {sortText}");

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
            row.SetText(3, entry.Status);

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

        var backdrop = new ColorRect
        {
            Name = "LedgerBackdrop",
            Color = CivitasUiTheme.ObsidianBackdrop,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        backdrop.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        backdrop.GuiInput += OnLedgerBackdropGuiInput;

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
                marginH: 18,
                marginV: 14,
                bgOverride: CivitasUiTheme.ObsidianOverlay,
                cornerRadius: 5,
                borderWidth: 1,
                shadowSize: 16));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 10);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 10);

        _ledgerTitleLabel = new Label
        {
            Text = LedgerTabDefinitions[0].FullTitle,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerTitleLabel.AddThemeFontSizeOverride("font_size", 19);
        _ledgerTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        Button closeButton = HudKeycapFactory.CreateKeycapButton(
            "Close",
            "Esc",
            KeycapAccent.Cyan,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 12,
            padV: 5,
            fontSize: 14,
            name: "LedgerCloseButton",
            tooltipText: "Close Command Ledger [Esc]");
        CivitasUiTheme.ApplyPillButtonTheme(closeButton, isActive: false, brassAccent: true, padH: 12, padV: 5, fontSize: 14);
        closeButton.Pressed += () => _callbacks?.CloseLedger();

        headerRow.AddChild(_ledgerTitleLabel);
        headerRow.AddChild(closeButton);

        var overlayTabsRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        overlayTabsRow.AddThemeConstantOverride("h_separation", 6);
        overlayTabsRow.AddThemeConstantOverride("v_separation", 6);
        foreach (var (tab, keyText, shortName, fullTitle) in LedgerTabDefinitions)
        {
            Button overlayTabButton = HudKeycapFactory.CreateKeycapButton(
                shortName,
                keyText,
                KeycapAccent.Amber,
                isActive: false,
                placement: KeycapPlacement.Leading,
                padH: 11,
                padV: 5,
                fontSize: 14,
                keycapFontSize: 11,
                name: string.Create(CultureInfo.InvariantCulture, $"OverlayTab_{tab}"),
                tooltipText: fullTitle);
            LedgerTabKind capturedTab = tab;
            overlayTabButton.Pressed += () => _callbacks?.OpenOrSwitchLedger(capturedTab);
            _overlayTabButtons[tab] = overlayTabButton;
            overlayTabsRow.AddChild(overlayTabButton);
        }

        var subtitleRow = new HFlowContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        subtitleRow.AddThemeConstantOverride("h_separation", 14);
        subtitleRow.AddThemeConstantOverride("v_separation", 4);

        _ledgerSubtitleLabel = new Label
        {
            Text = "Scale: Planet",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _ledgerSubtitleLabel.AddThemeFontSizeOverride("font_size", 14);
        _ledgerSubtitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        var ledgerKeyLegend = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        ledgerKeyLegend.AddThemeConstantOverride("separation", 10);
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("1-4", "Sort", KeycapAccent.Cyan));
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("Space", "Flip", KeycapAccent.Amber));
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("F1-F7", "Switch Tab", KeycapAccent.Amber));
        ledgerKeyLegend.AddChild(HudKeycapFactory.CreateKeycapHint("Esc", "Close", KeycapAccent.Cyan));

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
        _ledgerTree.SetColumnTitle(0, "Category");
        _ledgerTree.SetColumnTitle(1, "Entity / Structure");
        _ledgerTree.SetColumnTitle(2, "Location / Scope");
        _ledgerTree.SetColumnTitle(3, "Status / Details");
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

        _ledgerOverlayRoot.AddChild(backdrop);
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

    private static string GetTabFullTitle(LedgerTabKind tab)
    {
        foreach (var (candidate, _, _, fullTitle) in LedgerTabDefinitions)
        {
            if (candidate == tab)
            {
                return fullTitle;
            }
        }

        return LedgerTabDefinitions[0].FullTitle;
    }
}
