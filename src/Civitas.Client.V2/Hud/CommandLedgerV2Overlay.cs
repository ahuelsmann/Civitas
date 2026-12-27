using System.Globalization;
using Civitas.Client.V2.World;
using Civitas.Core.AI;
using Civitas.Core.Economy;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.Hud;

internal enum LedgerTabV2
{
    Units = 0,
    Settlements = 1,
    ResourcesAndEras = 2,
    RivalsAndWorld = 3,
}

internal sealed partial class CommandLedgerV2Overlay : CanvasLayer
{
    private CoreWorldAdapterV2? _adapter;
    private UiSettingsStateV2 _settings = new();
    private LedgerTabV2 _activeTab = LedgerTabV2.Units;

    private ColorRect _backdrop = null!;
    private PanelContainer _frame = null!;
    private Label _titleLabel = null!;
    private Label _summaryLabel = null!;
    private Button _closeButton = null!;
    private HBoxContainer _tabBar = null!;
    private VBoxContainer _contentList = null!;

    public event Action<int, HexCoordV2>? UnitFocusRequested;
    public event Action<HexCoordV2, bool>? SettlementFocusRequested;
    public event Action<WorldThemeV2>? PlanetFocusRequested;
    public event Action? Closed;

    public bool IsOpen => _backdrop is not null && _backdrop.Visible;

    public override void _Ready()
    {
        Name = "CommandLedgerV2Overlay";
        Layer = 24;
        BuildShell();
        SetOpen(false);
    }

    public void Bind(CoreWorldAdapterV2 adapter, UiSettingsStateV2 settings)
    {
        _adapter = adapter;
        _settings = settings;
        ApplyThemeAndRebuild();
    }

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (_backdrop is null) return;
        _backdrop.Visible = open;
        if (open)
        {
            ApplyThemeAndRebuild();
        }
    }

    public void ApplyThemeAndRebuild()
    {
        if (_backdrop is null) return;
        UiThemeModeV2 theme = _settings.Theme;
        _backdrop.Color = UiStyleV2.BackdropColor(theme);
        _frame.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme, elevated: true));
        _titleLabel.Text = _settings.T("KOMMANDOBUCH [F1] — REICHSÜBERSICHT", "COMMAND LEDGER [F1] — EMPIRE OVERVIEW");
        _titleLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        _summaryLabel.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));
        _closeButton.Text = _settings.T("  Schließen [F1 / ESC]  ", "  Close [F1 / ESC]  ");
        UiStyleV2.ApplyButtonStyle(_closeButton, theme, isPrimary: false);

        RebuildTabs();
        RebuildContent();
    }

    private void BuildShell()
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

        _frame = new PanelContainer
        {
            AnchorLeft = 0.08f,
            AnchorRight = 0.92f,
            AnchorTop = 0.09f,
            AnchorBottom = 0.87f,
        };
        _frame.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(UiThemeModeV2.Dark, elevated: true));
        _backdrop.AddChild(_frame);

        var rootVbox = new VBoxContainer();
        rootVbox.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(rootVbox);

        var header = new HBoxContainer();
        header.AddThemeConstantOverride("separation", 12);
        rootVbox.AddChild(header);

        _titleLabel = new Label
        {
            Text = "KOMMANDOBUCH [F1] — REICHSÜBERSICHT",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _titleLabel.AddThemeFontSizeOverride("font_size", 17);
        header.AddChild(_titleLabel);

        _summaryLabel = new Label { Text = string.Empty };
        _summaryLabel.AddThemeFontSizeOverride("font_size", 13);
        header.AddChild(_summaryLabel);

        _closeButton = UiStyleV2.CreateButton("  Schließen [F1 / ESC]  ", UiThemeModeV2.Dark);
        _closeButton.Pressed += () =>
        {
            SetOpen(false);
            Closed?.Invoke();
        };
        header.AddChild(_closeButton);

        _tabBar = new HBoxContainer();
        _tabBar.AddThemeConstantOverride("separation", 8);
        rootVbox.AddChild(_tabBar);

        var scroll = new ScrollContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        rootVbox.AddChild(scroll);

        _contentList = new VBoxContainer
        {
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _contentList.AddThemeConstantOverride("separation", 8);
        scroll.AddChild(_contentList);
    }

    private void RebuildTabs()
    {
        foreach (Node child in _tabBar.GetChildren()) child.QueueFree();

        AddTabButton(LedgerTabV2.Units, _settings.T("Einheiten", "Units"));
        AddTabButton(LedgerTabV2.Settlements, _settings.T("Siedlungen", "Settlements"));
        AddTabButton(LedgerTabV2.ResourcesAndEras, _settings.T("Ressourcen & Epochen", "Resources & Eras"));
        AddTabButton(LedgerTabV2.RivalsAndWorld, _settings.T("Rivalen & Welt", "Rivals & World"));
    }

    private void AddTabButton(LedgerTabV2 tab, string text)
    {
        Button btn = UiStyleV2.CreateButton(text, _settings.Theme, isPrimary: false, fontSize: 13);
        UiStyleV2.ApplyButtonStyle(btn, _settings.Theme, isPrimary: false, isActive: _activeTab == tab);
        btn.Pressed += () =>
        {
            _activeTab = tab;
            RebuildTabs();
            RebuildContent();
        };
        _tabBar.AddChild(btn);
    }

    private void RebuildContent()
    {
        foreach (Node child in _contentList.GetChildren()) child.QueueFree();
        if (_adapter is null) return;

        PlanetTurnSession session = _adapter.ActiveSession;
        _summaryLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"{_settings.T("Runde", "Turn")} {_adapter.TurnNumber}  |  {_adapter.PlanetName}  |  {_settings.T("Siedlungen", "Settlements")}: {session.Settlements.Count}   ");

        switch (_activeTab)
        {
            case LedgerTabV2.Units:
                BuildUnitsTab(session);
                break;
            case LedgerTabV2.Settlements:
                BuildSettlementsTab(session);
                break;
            case LedgerTabV2.ResourcesAndEras:
                BuildResourcesAndErasTab(session);
                break;
            case LedgerTabV2.RivalsAndWorld:
                BuildRivalsAndWorldTab(session);
                break;
        }
    }

    private void BuildUnitsTab(PlanetTurnSession session)
    {
        List<PlanetaryUnitState> playerUnits = [.. session.Units.Where(u =>
            u.IsAlive && string.Equals(u.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))];

        if (playerUnits.Count == 0)
        {
            AddEmptyNotice(_settings.T(
                "Keine aktiven Einheiten auf diesem Planeten. Rekrutiere neue Einheiten über die Kontextkarte.",
                "No active units on this planet. Recruit new units via the Context Card."));
            return;
        }

        foreach (PlanetaryUnitState u in playerUnits)
        {
            (int col, int row) = u.Position.ToOffset();
            HexCoordV2 hex = HexCoordV2.FromCore(u.Position);
            string title = $"{CoreWorldAdapterV2.GetGermanUnitName(u.Kind)} #{u.Id}";
            string details = string.Create(
                CultureInfo.InvariantCulture,
                $"MP {u.MovementPoints}/{u.MaxMovementPoints}  ·  HP {u.Health}/{PlanetaryUnitState.MaxHealth}  ·  Hex ({col}, {row})");

            AddActionRow(
                title,
                details,
                _settings.T("Fokussieren", "Focus"),
                () =>
                {
                    SetOpen(false);
                    UnitFocusRequested?.Invoke(u.Id, hex);
                });
        }
    }

    private void BuildSettlementsTab(PlanetTurnSession session)
    {
        int w = session.Dimensions.Width;
        List<(HexCoordV2 Hex, int Col, int Row, SettlementStage Stage)> list = [];
        foreach ((int tileIdx, SettlementStage stage) in session.Settlements)
        {
            if (stage == SettlementStage.None) continue;
            int col = tileIdx % w;
            int row = tileIdx / w;
            list.Add((HexCoordV2.FromCore(HexCoord.FromOffset(col, row)), col, row, stage));
        }

        if (list.Count == 0)
        {
            AddEmptyNotice(_settings.T(
                "Noch keine Siedlung gegründet. Nutze [B] mit der Siedler-Familie für deine erste Ur-Siedlung.",
                "No settlement founded yet. Press [B] with your Settler family to found your first camp."));
            return;
        }

        foreach ((HexCoordV2 hex, int col, int row, SettlementStage stage) in list)
        {
            TileYieldInfoV2 y = _adapter!.GetTileYield(hex);
            string stageName = stage == SettlementStage.City
                ? _settings.T("Stadt", "City")
                : _settings.T("Pionierlager", "Pioneer Camp");
            int queueCount = session.TryGetCityMap(hex.ToCore(), out var cityMap) ? cityMap.BuildQueue.Count : 0;
            string details = string.Create(
                CultureInfo.InvariantCulture,
                $"Hex ({col}, {row})  ·  +{y.Food} Nahrung, +{y.Materials} Mat, +{y.Credits} Cr  ·  Bauwarteschlange: {queueCount}");

            AddDualActionRow(
                $"{stageName} ({col},{row})",
                details,
                _settings.T("Kamera", "Focus"),
                () =>
                {
                    SetOpen(false);
                    SettlementFocusRequested?.Invoke(hex, false);
                },
                _settings.T("0 Stadt öffnen", "Enter 0-City"),
                () =>
                {
                    SetOpen(false);
                    SettlementFocusRequested?.Invoke(hex, true);
                });
        }
    }

    private void BuildResourcesAndErasTab(PlanetTurnSession session)
    {
        ResourceYield perTurn = _adapter!.Campaign.CalculateCombinedTurnYield();
        ResourceStockpile stock = session.Stockpile;

        AddMetricCard(
            _settings.T("Reichs-Vorräte & Rundenertrag", "Empire Stockpile & Turn Yield"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"{_settings.T("Nahrung", "Food")}: {stock.Get(ResourceKind.Food)} (+{perTurn.Food}/R)   ·   " +
                $"{_settings.T("Material", "Materials")}: {stock.Get(ResourceKind.Materials)} (+{perTurn.Materials}/R)   ·   " +
                $"{_settings.T("Energie", "Energy")}: {stock.Get(ResourceKind.Energy)} (+{perTurn.Energy}/R)   ·   " +
                $"Credits: {stock.Get(ResourceKind.Credits)} (+{perTurn.Credits}/R)"));

        AddMetricCard(
            _settings.T("Raumfahrt-Ressourcen & Status", "Space Resources & Operations"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"Raummetall: {stock.Get(ResourceKind.SpaceMetals)} (+{perTurn.SpaceMetals}/R)   ·   " +
                $"Fusionsstoff: {stock.Get(ResourceKind.FusionFuel)} (+{perTurn.FusionFuel}/R)   ·   " +
                $"Exotik: {stock.Get(ResourceKind.Exotics)} (+{perTurn.Exotics}/R)\n" +
                $"{_settings.T("Raumhafen", "Spaceport")}: {(session.HasSpaceport ? _settings.T("Aktiv", "Active") : _settings.T("Nicht gebaut [K]", "Not built [K]"))}   ·   " +
                $"{_settings.T("Raumfahrt-Epoche", "Space Era")}: {(session.HasSpaceEraUnlocked() ? _settings.T("Freigeschaltet", "Unlocked") : _settings.T("Gesperrt [F6]", "Locked [F6]"))}"));

        ProgressionState prog = session.Progression;
        int totalTech = prog.Graph.Nodes.Count(n => n.Tree == ProgressionTreeKind.Technology);
        int unlockedTech = prog.Graph.Nodes.Count(n => n.Tree == ProgressionTreeKind.Technology && prog.IsUnlocked(n.Id));
        AddMetricCard(
            _settings.T("Forschungsfortschritt [F6]", "Research Progress [F6]"),
            string.Create(
                CultureInfo.InvariantCulture,
                $"{_settings.T("Erforschte Technologien", "Unlocked Technologies")}: {unlockedTech} / {totalTech}   ·   " +
                $"{_settings.T("Siedlungen", "Settlements")}: {session.Settlements.Count}   ·   " +
                $"{_settings.T("Einheiten", "Units")}: {session.Units.Count(u => u.IsAlive)}"));
    }

    private void BuildRivalsAndWorldTab(PlanetTurnSession session)
    {
        IReadOnlyList<RivalNationState> rivals = session.RivalNations;
        if (rivals.Count == 0)
        {
            AddMetricCard(
                _settings.T("Rivalen auf diesem Planeten", "Rivals on this Planet"),
                _settings.T("Keine aktiven KI-Rivalen in dieser Sitzung.", "No active AI rivals in this session."));
        }
        else
        {
            foreach (RivalNationState rival in rivals)
            {
                string stanceText = rival.Diplomacy.TryGetValue(PlanetTurnSession.PlayerCivilizationId, out DiplomaticRelation rel)
                    ? $"{rel.Stance} ({rel.RelationScore})"
                    : rival.Strategy.ToString();
                AddMetricCard(
                    $"{rival.Name}  ·  {stanceText}",
                    string.Create(
                        CultureInfo.InvariantCulture,
                        $"{_settings.T("Siedlungen", "Settlements")}: {rival.TotalSettlements}   ·   " +
                        $"{_settings.T("Territorium", "Territory")}: {rival.OwnedBorderCoords.Count} Hex   ·   " +
                        $"{_settings.T("Raumhafen", "Spaceport")}: {(rival.HasSpaceport ? "Ja" : "Nein")}"));
            }
        }

        // Planetary overview (quick jump to Earth / Mars / Moon / Exoplanet)
        AddActionRow(
            "Erde (Heimatwelt)",
            _settings.T("Gemäßigte Biosphäre · Nordische Täler & Kontinente", "Temperate biosphere · Nordic valleys & continents"),
            _settings.T("Anfliegen", "Visit"),
            () => { SetOpen(false); PlanetFocusRequested?.Invoke(WorldThemeV2.Earth); });
        AddActionRow(
            "Mars (Kolonie)",
            _settings.T("Rote Canyons, Eiskappen & Eisenoxid-Lagerstätten", "Red canyons, ice caps & iron oxide deposits"),
            _settings.T("Anfliegen", "Visit"),
            () => { SetOpen(false); PlanetFocusRequested?.Invoke(WorldThemeV2.Mars); });
        AddActionRow(
            "Mond (Luna)",
            _settings.T("Kraterbecken, Regolith & Wassereis-Außenposten", "Crater basins, regolith & water-ice outpost"),
            _settings.T("Anfliegen", "Visit"),
            () => { SetOpen(false); PlanetFocusRequested?.Invoke(WorldThemeV2.Moon); });
        AddActionRow(
            "Exoplanet Kepler-B2",
            _settings.T("Biolumineszente Meere, Kristallwälder & Exotik", "Bioluminescent seas, crystal forests & exotics"),
            _settings.T("Anfliegen", "Visit"),
            () => { SetOpen(false); PlanetFocusRequested?.Invoke(WorldThemeV2.Exoplanet); });
    }

    private void AddMetricCard(string title, string body)
    {
        UiThemeModeV2 theme = _settings.Theme;
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", UiStyleV2.CreateCardStyle(theme));
        _contentList.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 4);
        panel.AddChild(vbox);

        var tLbl = new Label { Text = title };
        tLbl.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        tLbl.AddThemeFontSizeOverride("font_size", 14);
        vbox.AddChild(tLbl);

        var bLbl = new Label { Text = body, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        bLbl.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        bLbl.AddThemeFontSizeOverride("font_size", 12);
        vbox.AddChild(bLbl);
    }

    private void AddActionRow(string title, string details, string btnText, Action onClick)
    {
        AddDualActionRow(title, details, btnText, onClick, null, null);
    }

    private void AddDualActionRow(string title, string details, string btn1Text, Action onClick1, string? btn2Text, Action? onClick2)
    {
        UiThemeModeV2 theme = _settings.Theme;
        var panel = new PanelContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        panel.AddThemeStyleboxOverride("panel", UiStyleV2.CreateCardStyle(theme));
        _contentList.AddChild(panel);

        var hbox = new HBoxContainer();
        hbox.AddThemeConstantOverride("separation", 10);
        panel.AddChild(hbox);

        var info = new VBoxContainer { SizeFlagsHorizontal = Control.SizeFlags.ExpandFill };
        hbox.AddChild(info);

        var tLbl = new Label { Text = title };
        tLbl.AddThemeColorOverride("font_color", UiStyleV2.TextPrimary(theme));
        tLbl.AddThemeFontSizeOverride("font_size", 13);
        info.AddChild(tLbl);

        var dLbl = new Label { Text = details };
        dLbl.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));
        dLbl.AddThemeFontSizeOverride("font_size", 11);
        info.AddChild(dLbl);

        Button b1 = UiStyleV2.CreateButton(btn1Text, theme, isPrimary: true, fontSize: 12);
        b1.Pressed += onClick1;
        hbox.AddChild(b1);

        if (!string.IsNullOrEmpty(btn2Text) && onClick2 is not null)
        {
            Button b2 = UiStyleV2.CreateButton(btn2Text, theme, isPrimary: false, fontSize: 12);
            b2.Pressed += onClick2;
            hbox.AddChild(b2);
        }
    }

    private void AddEmptyNotice(string text)
    {
        var lbl = new Label { Text = text, AutowrapMode = TextServer.AutowrapMode.WordSmart };
        lbl.AddThemeColorOverride("font_color", UiStyleV2.TextMuted(_settings.Theme));
        lbl.AddThemeFontSizeOverride("font_size", 13);
        _contentList.AddChild(lbl);
    }
}
