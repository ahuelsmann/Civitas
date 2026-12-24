using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Catalogs;
using Civitas.Core.City;
using Civitas.Core.Economy;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private PanelContainer _cityBuildQueuePanel = null!;
    private Label _cityQueueTitleLabel = null!;
    private Label _cityQueueCountLabel = null!;
    private Label _cityQueueStatsLabel = null!;
    private Label _cityQueueEmptyLabel = null!;
    private ScrollContainer _cityQueueScrollContainer = null!;
    private VBoxContainer _cityQueueRowsContainer = null!;
    private readonly List<Control> _cityQueueRowControls = [];
    private CityMap? _lastCityQueueMap;
    private IGameContentCatalog? _lastCityContentCatalog;

    private void BuildCityBuildQueuePanel(Control root)
    {
        _cityBuildQueuePanel = new PanelContainer
        {
            Name = "CityBuildQueuePanel",
            AnchorLeft = 1.0f,
            AnchorRight = 1.0f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetLeft = -348.0f,
            OffsetRight = -10.0f,
            OffsetTop = 104.0f,
            CustomMinimumSize = new Vector2(338.0f, 0.0f),
            Visible = false,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _cityBuildQueuePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 10, marginV: 8));

        var vbox = new VBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        vbox.AddThemeConstantOverride("separation", 6);

        var headerRow = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
        headerRow.AddThemeConstantOverride("separation", 6);

        _cityQueueTitleLabel = new Label
        {
            Text = Loc.Get("hud.city.queue_title"),
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cityQueueTitleLabel.AddThemeFontSizeOverride("font_size", 13);
        _cityQueueTitleLabel.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);

        _cityQueueCountLabel = new Label
        {
            Text = Loc.Format("hud.city.queue_count", 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cityQueueCountLabel.AddThemeFontSizeOverride("font_size", 12);
        _cityQueueCountLabel.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);

        headerRow.AddChild(_cityQueueTitleLabel);
        headerRow.AddChild(_cityQueueCountLabel);

        _cityQueueStatsLabel = new Label
        {
            Text = string.Empty,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cityQueueStatsLabel.AddThemeFontSizeOverride("font_size", 12);
        _cityQueueStatsLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

        _cityQueueEmptyLabel = new Label
        {
            Text = Loc.Get("hud.city.queue_empty"),
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cityQueueEmptyLabel.AddThemeFontSizeOverride("font_size", 12);
        _cityQueueEmptyLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);

        _cityQueueRowsContainer = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cityQueueRowsContainer.AddThemeConstantOverride("separation", 4);

        _cityQueueScrollContainer = new ScrollContainer
        {
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            CustomMinimumSize = new Vector2(0.0f, 0.0f),
            MouseFilter = Control.MouseFilterEnum.Pass,
        };
        _cityQueueScrollContainer.AddChild(_cityQueueRowsContainer);

        vbox.AddChild(headerRow);
        vbox.AddChild(_cityQueueStatsLabel);
        vbox.AddChild(_cityQueueEmptyLabel);
        vbox.AddChild(_cityQueueScrollContainer);
        _cityBuildQueuePanel.AddChild(vbox);
        root.AddChild(_cityBuildQueuePanel);
    }

    private void UpdateCityBuildQueuePanel(MapScale scale, CityMap? cityMap, IGameContentCatalog? contentCatalog)
    {
        if (_cityBuildQueuePanel is null)
        {
            return;
        }

        _cityBuildQueuePanel.Visible = scale == MapScale.City && cityMap is not null && !IsLedgerOpen;
        _lastCityQueueMap = cityMap;
        _lastCityContentCatalog = contentCatalog;
        if (!_cityBuildQueuePanel.Visible || cityMap is null)
        {
            return;
        }

        SyncCityBuildQueueTopOffset();

        float availableViewportHeight = _hudRoot is not null && _hudRoot.Size.Y > 0.0f
            ? _hudRoot.Size.Y
            : GetViewport().GetVisibleRect().Size.Y;
        float maxPanelHeight = MathF.Max(0.0f, availableViewportHeight - _cityBuildQueuePanel.OffsetTop - 8.0f);

        ResourceYield cityYield = cityMap.CalculateTurnYield(contentCatalog);
        int defenseBonus = cityMap.CalculateDefenseBonus(contentCatalog);
        _cityQueueTitleLabel.Text = Loc.Get("hud.city.queue_title");
        _cityQueueCountLabel.Text = Loc.Format("hud.city.queue_count", cityMap.BuildQueue.Count);
        _cityQueueStatsLabel.Text = Loc.Format(
            "hud.city.queue_stats",
            cityMap.Population,
            defenseBonus,
            cityYield.Food,
            cityYield.Materials,
            cityYield.Energy,
            cityYield.Credits);

        RebuildCityQueueRows(cityMap, contentCatalog, maxPanelHeight);
    }

    private void RebuildCityQueueRows(CityMap cityMap, IGameContentCatalog? contentCatalog, float maxPanelHeight)
    {
        foreach (Control row in _cityQueueRowControls)
        {
            row.GetParent()?.RemoveChild(row);
            row.QueueFree();
        }

        _cityQueueRowControls.Clear();
        IReadOnlyList<CityBuildQueueEntryPresentation> entries =
            CityBuildQueuePresenter.BuildEntries(cityMap, contentCatalog, Loc);
        _cityQueueEmptyLabel.Visible = entries.Count == 0;
        if (entries.Count == 0)
        {
            _cityQueueEmptyLabel.Text = Loc.Get("hud.city.queue_empty");
            _cityQueueScrollContainer.Visible = false;
            _cityQueueScrollContainer.CustomMinimumSize = new Vector2(0.0f, 0.0f);
            return;
        }

        _cityQueueScrollContainer.Visible = true;
        float estimatedContentHeight = entries.Count * 54.0f;
        float maxScrollHeight = MathF.Max(0.0f, maxPanelHeight - 76.0f);
        _cityQueueScrollContainer.CustomMinimumSize = new Vector2(0.0f, MathF.Min(estimatedContentHeight, maxScrollHeight));

        for (int i = 0; i < entries.Count; i++)
        {
            CityBuildQueueEntryPresentation entry = entries[i];
            bool isActive = i == 0;

            var rowPanel = new PanelContainer
            {
                MouseFilter = Control.MouseFilterEnum.Stop,
                TooltipText = entry.TooltipText,
            };
            rowPanel.AddThemeStyleboxOverride(
                "panel",
                CivitasUiTheme.CreateButtonBox(
                    CivitasUiTheme.InsetCardBg,
                    isActive ? CivitasUiTheme.CyanBorderActive : CivitasUiTheme.BrassBorder,
                    padH: 7,
                    padV: 4,
                    cornerRadius: 4));

            var hbox = new HBoxContainer { MouseFilter = Control.MouseFilterEnum.Ignore };
            hbox.AddThemeConstantOverride("separation", 4);

            var textCol = new VBoxContainer
            {
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            textCol.AddThemeConstantOverride("separation", 1);

            var itemLabel = new Label
            {
                Text = entry.RowSummaryText,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            itemLabel.AddThemeFontSizeOverride("font_size", 12);
            itemLabel.AddThemeColorOverride("font_color", isActive ? CivitasUiTheme.CyanAccent : CivitasUiTheme.TextPrimary);

            var detailLabel = new Label
            {
                Text = entry.RowDetailText,
                SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
                AutowrapMode = TextServer.AutowrapMode.WordSmart,
                MouseFilter = Control.MouseFilterEnum.Ignore,
            };
            detailLabel.AddThemeFontSizeOverride("font_size", 10);
            detailLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);

            textCol.AddChild(itemLabel);
            textCol.AddChild(detailLabel);
            hbox.AddChild(textCol);

            int capturedIndex = entry.Index;
            CityLandmarkKind capturedLandmark = entry.Landmark;
            HexCoord capturedTarget = entry.TargetCoord;

            var upBtn = new Button
            {
                Text = "^",
                Disabled = i == 0,
                TooltipText = Loc.Get("hud.city.queue_up_tooltip"),
            };
            CivitasUiTheme.ApplyPillButtonTheme(upBtn, isActive: false, brassAccent: false, padH: 5, padV: 1, fontSize: 11);
            upBtn.Pressed += () => _callbacks?.MoveCityQueueItem(capturedIndex, capturedIndex - 1, capturedLandmark, capturedTarget);
            hbox.AddChild(upBtn);

            var downBtn = new Button
            {
                Text = "v",
                Disabled = i == entries.Count - 1,
                TooltipText = Loc.Get("hud.city.queue_down_tooltip"),
            };
            CivitasUiTheme.ApplyPillButtonTheme(downBtn, isActive: false, brassAccent: false, padH: 5, padV: 1, fontSize: 11);
            downBtn.Pressed += () => _callbacks?.MoveCityQueueItem(capturedIndex, capturedIndex + 1, capturedLandmark, capturedTarget);
            hbox.AddChild(downBtn);

            var cancelBtn = new Button
            {
                Text = "x",
                TooltipText = Loc.Get("hud.city.queue_cancel_tooltip"),
            };
            CivitasUiTheme.ApplyPillButtonTheme(cancelBtn, isActive: false, brassAccent: true, padH: 5, padV: 1, fontSize: 11);
            cancelBtn.Pressed += () => _callbacks?.CancelCityQueueItem(capturedIndex, capturedLandmark, capturedTarget);
            hbox.AddChild(cancelBtn);

            rowPanel.AddChild(hbox);
            _cityQueueRowsContainer.AddChild(rowPanel);
            _cityQueueRowControls.Add(rowPanel);
        }
    }

    private void SyncCityBuildQueueTopOffset()
    {
        if (_cityBuildQueuePanel is null || !_cityBuildQueuePanel.Visible)
        {
            return;
        }

        float obstacleBottom = _cityToolbarPanel is { Visible: true }
            ? _cityToolbarPanel.OffsetTop + MathF.Max(36.0f, _cityToolbarPanel.Size.Y)
            : GetTopBarBottomEdge();
        if (_cityPreviewPanel is { Visible: true })
        {
            obstacleBottom = MathF.Max(
                obstacleBottom,
                _cityPreviewPanel.OffsetTop + MathF.Max(34.0f, _cityPreviewPanel.Size.Y));
        }

        if (obstacleBottom > 0.0f)
        {
            _cityBuildQueuePanel.OffsetTop = MathF.Max(104.0f, obstacleBottom + 8.0f);
        }
    }

    private void ApplyCityBuildQueueTheme()
    {
        if (_cityBuildQueuePanel is null)
        {
            return;
        }

        _cityBuildQueuePanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.BrassBorder, marginH: 10, marginV: 8));
        _cityQueueTitleLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.BrassAccent);
        _cityQueueCountLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.CyanAccent);
        _cityQueueStatsLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextSecondary);
        _cityQueueEmptyLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextMuted);
    }
}
