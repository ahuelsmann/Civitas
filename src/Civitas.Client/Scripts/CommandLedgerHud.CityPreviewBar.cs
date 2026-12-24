using Civitas.Application.City;
using Civitas.Application.Localization;
using Civitas.Core.City;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

public partial class CommandLedgerHud
{
    private PanelContainer _cityPreviewPanel = null!;
    private Label _cityPreviewSummaryLabel = null!;
    private Button _cityPreviewConfirmButton = null!;
    private Button _cityPreviewCancelButton = null!;
    private string? _lastPreviewSummary;
    private bool? _lastPreviewCanConfirm;
    private CivitasLanguage? _lastPreviewLanguage;

    private void BuildCityPreviewBar(Control root)
    {
        _cityPreviewPanel = new PanelContainer
        {
            Name = "CityBatchPreviewBar",
            AnchorLeft = 0.08f,
            AnchorRight = 0.92f,
            AnchorTop = 0.0f,
            AnchorBottom = 0.0f,
            OffsetTop = 104.0f,
            Visible = false,
            SizeFlagsHorizontal = Control.SizeFlags.ShrinkCenter,
            MouseFilter = Control.MouseFilterEnum.Stop,
            MouseForcePassScrollEvents = false,
        };
        _cityPreviewPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 10, marginV: 5));

        var row = new HBoxContainer
        {
            Alignment = BoxContainer.AlignmentMode.Center,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        row.AddThemeConstantOverride("separation", 8);

        _cityPreviewSummaryLabel = new Label
        {
            Text = string.Empty,
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _cityPreviewSummaryLabel.AddThemeFontSizeOverride("font_size", 13);
        _cityPreviewSummaryLabel.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);

        _cityPreviewConfirmButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.city.preview_confirm"),
            "Enter",
            KeycapAccent.Cyan,
            isActive: true,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "CityPreviewConfirmButton",
            tooltipText: Loc.Get("hud.city.preview_confirm_tooltip"));
        _cityPreviewConfirmButton.Pressed += () => _callbacks?.ConfirmCityBatchPreview();

        _cityPreviewCancelButton = HudKeycapFactory.CreateKeycapButton(
            Loc.Get("hud.city.preview_cancel"),
            "Esc",
            KeycapAccent.Amber,
            isActive: false,
            placement: KeycapPlacement.Trailing,
            padH: 9,
            padV: 3,
            fontSize: 13,
            keycapFontSize: 11,
            name: "CityPreviewCancelButton",
            tooltipText: Loc.Get("hud.city.preview_cancel_tooltip"));
        _cityPreviewCancelButton.Pressed += () => _callbacks?.CancelCityBatchPreview();

        row.AddChild(_cityPreviewSummaryLabel);
        row.AddChild(_cityPreviewConfirmButton);
        row.AddChild(_cityPreviewCancelButton);
        _cityPreviewPanel.AddChild(row);
        root.AddChild(_cityPreviewPanel);
    }

    internal void UpdateCityPreviewBar(MapScale scale, CityBatchPlacementSession batchSession)
    {
        if (_cityPreviewPanel is null)
        {
            return;
        }

        bool show = scale == MapScale.City &&
            batchSession.ActiveMode != CityBatchToolMode.None &&
            (batchSession.IsDragging || batchSession.IsStaged) &&
            batchSession.HasPreview &&
            !IsLedgerOpen;

        _cityPreviewPanel.Visible = show;
        SyncCityBuildQueueTopOffset();
        if (!show)
        {
            return;
        }

        float toolbarBottom = _cityToolbarPanel is { Visible: true }
            ? _cityToolbarPanel.OffsetTop + MathF.Max(36.0f, _cityToolbarPanel.Size.Y)
            : GetTopBarBottomEdge();
        if (toolbarBottom > 0.0f)
        {
            _cityPreviewPanel.OffsetTop = MathF.Max(_isCompactViewport ? 148.0f : 104.0f, toolbarBottom + 6.0f);
            SyncCityBuildQueueTopOffset();
        }

        string summaryText = FormatCityPreviewSummary(batchSession);
        bool canConfirm = batchSession.IsStaged && batchSession.CanConfirm;
        CivitasLanguage currentLanguage = Loc.CurrentLanguage;
        if (string.Equals(summaryText, _lastPreviewSummary, StringComparison.Ordinal) &&
            _lastPreviewCanConfirm == canConfirm &&
            _lastPreviewLanguage == currentLanguage)
        {
            return;
        }

        _lastPreviewSummary = summaryText;
        _lastPreviewCanConfirm = canConfirm;
        _lastPreviewLanguage = currentLanguage;

        _cityPreviewSummaryLabel.Text = summaryText;
        _cityPreviewSummaryLabel.AddThemeColorOverride(
            "font_color",
            canConfirm ? CivitasUiTheme.TextPrimary : CivitasUiTheme.BrassAccent);

        HudKeycapFactory.SetButtonLabel(_cityPreviewConfirmButton, Loc.Get("hud.city.preview_confirm"));
        _cityPreviewConfirmButton.TooltipText = Loc.Get("hud.city.preview_confirm_tooltip");
        HudKeycapFactory.SetButtonDisabled(_cityPreviewConfirmButton, !canConfirm);
        CivitasUiTheme.ApplyPillButtonTheme(_cityPreviewConfirmButton, isActive: canConfirm, brassAccent: false, padH: 9, padV: 3, fontSize: 13);

        HudKeycapFactory.SetButtonLabel(_cityPreviewCancelButton, Loc.Get("hud.city.preview_cancel"));
        _cityPreviewCancelButton.TooltipText = Loc.Get("hud.city.preview_cancel_tooltip");
        CivitasUiTheme.ApplyPillButtonTheme(_cityPreviewCancelButton, isActive: false, brassAccent: true, padH: 9, padV: 3, fontSize: 13);
    }

    private string FormatCityPreviewSummary(CityBatchPlacementSession batchSession)
    {
        if (batchSession.ActiveMode == CityBatchToolMode.Road && batchSession.RoadPreview is { } road)
        {
            if (!road.IsValid && road.BlockedCoords.Count > 0 && road.PlannedCoords.Count == 0)
            {
                return Loc.Format("hud.city.preview_blocked", road.BlockedCoords.Count);
            }

            string text = Loc.Format(
                "hud.city.preview_road_summary",
                road.PlannedCoords.Count,
                road.TotalCost.Materials,
                road.TotalCost.Credits);
            if (road.FormsJunction)
            {
                text += Loc.Get("hud.city.preview_road_junction");
            }

            text += Loc.Get(road.ConnectsToTownHall ? "hud.city.preview_road_linked" : "hud.city.preview_road_unlinked");
            if (!road.CanAfford)
            {
                text += Loc.Get("hud.city.preview_insufficient");
            }

            return text;
        }

        if (batchSession.ZonePreview is { } zone)
        {
            if (!zone.IsValid)
            {
                return Loc.Format("hud.city.preview_blocked", Math.Max(1, zone.BlockedCoords.Count));
            }

            string zoneName = Loc.GetCityZoneName(zone.Zone);
            string text = Loc.Format(
                "hud.city.preview_zone_summary",
                zoneName,
                zone.PlannedCoords.Count,
                zone.TotalCost.Credits);

            if (zone.UnconnectedCoords.Count == 0)
            {
                text += Loc.Get("hud.city.preview_zone_linked");
            }
            else if (zone.ConnectedToRoadCoords.Count > 0)
            {
                text += Loc.Format("hud.city.preview_zone_partial_link", zone.UnconnectedCoords.Count);
            }
            else
            {
                text += Loc.Get("hud.city.preview_zone_unlinked");
            }

            if (!zone.CanAfford)
            {
                text += Loc.Get("hud.city.preview_insufficient");
            }

            return text;
        }

        return string.Empty;
    }

    private void ApplyCityPreviewBarTheme()
    {
        if (_cityPreviewPanel is null)
        {
            return;
        }

        _cityPreviewPanel.AddThemeStyleboxOverride("panel", CivitasUiTheme.CreateGlassPanelStyle(CivitasUiTheme.CyanBorder, marginH: 10, marginV: 5));
        _lastPreviewSummary = null;
        _cityPreviewSummaryLabel?.AddThemeColorOverride("font_color", CivitasUiTheme.TextPrimary);
        CivitasUiTheme.ApplyPillButtonTheme(_cityPreviewConfirmButton, isActive: !_cityPreviewConfirmButton.Disabled, brassAccent: false, padH: 9, padV: 3, fontSize: 13);
        CivitasUiTheme.ApplyPillButtonTheme(_cityPreviewCancelButton, isActive: false, brassAccent: true, padH: 9, padV: 3, fontSize: 13);
    }
}
