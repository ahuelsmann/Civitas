using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Core.Economy;
using Civitas.Core.Progression;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client.V2.Hud;

internal sealed partial class TechTreeOverlayV2 : CanvasLayer
{
    private sealed partial class TechConnectorCanvas : Control
    {
        private readonly List<(Vector2 From, Vector2 To, Color LineColor)> _links = [];

        public void SetLinks(List<(Vector2 From, Vector2 To, Color LineColor)> links)
        {
            _links.Clear();
            _links.AddRange(links);
            QueueRedraw();
        }

        public override void _Draw()
        {
            foreach ((Vector2 from, Vector2 to, Color col) in _links)
            {
                float midX = (from.X + to.X) * 0.5f;
                Vector2 p1 = new(midX, from.Y);
                Vector2 p2 = new(midX, to.Y);
                DrawLine(from, p1, col, 2.4f, antialiased: true);
                DrawLine(p1, p2, col, 2.4f, antialiased: true);
                DrawLine(p2, to, col, 2.4f, antialiased: true);
                DrawCircle(to, 3.5f, col);
            }
        }
    }

    private const float CardWidth = 204f;
    private const float CardHeight = 104f;
    private const float ColGap = 54f;
    private const float RowGap = 24f;
    private const float OriginX = 28f;
    private const float OriginY = 58f;

    private readonly EmbeddedJsonLocalizationService _localization = new();
    private UiSettingsStateV2 _settings = new();
    private PlanetTurnSession? _session;
    private ColorRect _backdrop = null!;
    private PanelContainer _frame = null!;
    private Label _titleLabel = null!;
    private Label _headerCreditsLabel = null!;
    private Button _closeBtn = null!;
    private Control _graphCanvas = null!;
    private TechConnectorCanvas _connectorCanvas = null!;

    public event Action? TechUnlocked;
    public event Action? Closed;

    public bool IsOpen => _backdrop is not null && _backdrop.Visible;

    public override void _Ready()
    {
        Name = "TechTreeOverlayV2";
        Layer = 25;
        BuildShell();
        SetOpen(false);
    }

    public void BindSession(PlanetTurnSession session)
    {
        _session = session;
        RebuildGraph();
    }

    public void ApplySettings(UiSettingsStateV2 settings)
    {
        _settings = settings;
        if (_backdrop is null || _frame is null) return;
        UiThemeModeV2 theme = _settings.Theme;
        _backdrop.Color = UiStyleV2.BackdropColor(theme);
        _frame.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(theme, elevated: true));
        _titleLabel.Text = _settings.T(
            "FORSCHUNGSBAUM [F6] — HORIZONTALE EPOCHEN (CIVITAS.CORE)",
            "TECH TREE [F6] — HORIZONTAL ERAS (CIVITAS.CORE)");
        _titleLabel.AddThemeColorOverride("font_color", UiStyleV2.TextAccent(theme));
        _headerCreditsLabel.AddThemeColorOverride("font_color", UiStyleV2.TextSecondary(theme));
        _closeBtn.Text = _settings.T("  Schließen [F6 / ESC]  ", "  Close [F6 / ESC]  ");
        UiStyleV2.ApplyButtonStyle(_closeBtn, theme, isPrimary: false);
    }

    public void Toggle() => SetOpen(!IsOpen);

    public void SetOpen(bool open)
    {
        if (_backdrop is null) return;
        _backdrop.Visible = open;
        if (open)
        {
            RebuildGraph();
        }
    }

    private void BuildShell()
    {
        _backdrop = new ColorRect
        {
            Color = new Color(0.03f, 0.05f, 0.09f, 0.72f),
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
        };
        AddChild(_backdrop);

        _frame = new PanelContainer
        {
            AnchorLeft = 0.04f,
            AnchorRight = 0.96f,
            AnchorTop = 0.08f,
            AnchorBottom = 0.90f,
        };
        _frame.AddThemeStyleboxOverride("panel", UiStyleV2.CreatePanelStyle(UiThemeModeV2.Dark, elevated: true));
        _backdrop.AddChild(_frame);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 10);
        _frame.AddChild(vbox);

        // Header bar
        var header = new HBoxContainer();
        vbox.AddChild(header);

        _titleLabel = new Label
        {
            Text = "FORSCHUNGSBAUM [F6] — HORIZONTALE EPOCHEN (CIVITAS.CORE)",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        _titleLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.85f, 0.56f));
        _titleLabel.AddThemeFontSizeOverride("font_size", 17);
        header.AddChild(_titleLabel);

        _headerCreditsLabel = new Label { Text = "Credits: 40" };
        _headerCreditsLabel.AddThemeColorOverride("font_color", new Color(0.74f, 0.92f, 0.98f));
        _headerCreditsLabel.AddThemeFontSizeOverride("font_size", 14);
        header.AddChild(_headerCreditsLabel);

        _closeBtn = UiStyleV2.CreateButton("  Schließen [F6 / ESC]  ", UiThemeModeV2.Dark);
        _closeBtn.Pressed += () =>
        {
            SetOpen(false);
            Closed?.Invoke();
        };
        header.AddChild(_closeBtn);

        // Horizontal scroll container for the left-to-right era tech tree
        var scroll = new ScrollContainer
        {
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Auto,
            VerticalScrollMode = ScrollContainer.ScrollMode.Auto,
        };
        vbox.AddChild(scroll);

        _graphCanvas = new Control { Name = "TechGraphCanvas" };
        scroll.AddChild(_graphCanvas);

        _connectorCanvas = new TechConnectorCanvas
        {
            Name = "TechConnectorCanvas",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _graphCanvas.AddChild(_connectorCanvas);
    }

    private void RebuildGraph()
    {
        if (_session is null || _graphCanvas is null)
        {
            return;
        }

        foreach (Node child in _graphCanvas.GetChildren())
        {
            if (child != _connectorCanvas)
            {
                child.QueueFree();
            }
        }

        ProgressionState prog = _session.Progression;
        List<ProgressionNode> techNodes = [.. prog.Graph.Nodes.Where(n => n.Tree == ProgressionTreeKind.Technology)];
        var nodeById = techNodes.ToDictionary(n => n.Id, StringComparer.Ordinal);

        int credits = _session.Stockpile.Get(ResourceKind.Credits);
        int unlockedCount = techNodes.Count(n => prog.IsUnlocked(n.Id));
        _headerCreditsLabel.Text = string.Create(
            CultureInfo.InvariantCulture,
            $"Credits: {credits}  |  Erforscht: {unlockedCount}/{techNodes.Count}   ");

        // Compute horizontal topological column depth (Ancient first, then Space Era)
        var depthById = new Dictionary<string, int>(StringComparer.Ordinal);
        int ComputeDepth(ProgressionNode node)
        {
            if (depthById.TryGetValue(node.Id, out int cached)) return cached;
            int maxPrereq = -1;
            foreach (string req in node.RequiresNodeIds)
            {
                if (nodeById.TryGetValue(req, out ProgressionNode? parent))
                {
                    maxPrereq = Math.Max(maxPrereq, ComputeDepth(parent));
                }
            }

            int d = maxPrereq + 1;
            if (node.Era == ProgressionEra.Space && d < 3)
            {
                d = 3;
            }

            depthById[node.Id] = d;
            return d;
        }

        foreach (ProgressionNode n in techNodes) _ = ComputeDepth(n);

        var columns = techNodes
            .GroupBy(n => depthById[n.Id])
            .OrderBy(g => g.Key)
            .ToList();

        int maxCol = columns.Count > 0 ? columns[^1].Key : 0;
        int maxRows = columns.Count > 0 ? columns.Max(g => g.Count()) : 1;

        float totalW = OriginX + ((maxCol + 1) * (CardWidth + ColGap)) + 40f;
        float totalH = OriginY + (maxRows * (CardHeight + RowGap)) + 40f;
        _graphCanvas.CustomMinimumSize = new Vector2(totalW, totalH);
        _connectorCanvas.Size = new Vector2(totalW, totalH);

        // Era section headers
        AddEraHeader("EPOCHE I — ANTIKE", OriginX, 12f, new Color(0.95f, 0.80f, 0.44f));
        AddEraHeader("EPOCHE II — RAUMFAHRT & EXOPLANETEN", OriginX + (3 * (CardWidth + ColGap)), 12f, new Color(0.46f, 0.88f, 0.98f));

        var cardRects = new Dictionary<string, Rect2>(StringComparer.Ordinal);

        foreach (IGrouping<int, ProgressionNode> colGroup in columns)
        {
            int colIdx = colGroup.Key;
            float x = OriginX + (colIdx * (CardWidth + ColGap));
            int rowIdx = 0;

            foreach (ProgressionNode node in colGroup)
            {
                float y = OriginY + (rowIdx * (CardHeight + RowGap));
                var rect = new Rect2(x, y, CardWidth, CardHeight);
                cardRects[node.Id] = rect;
                AddTechCard(node, prog.EvaluateNode(node.Id), rect);
                rowIdx++;
            }
        }

        // Build horizontal prerequisite connector links
        var links = new List<(Vector2 From, Vector2 To, Color LineColor)>();
        foreach (ProgressionNode node in techNodes)
        {
            if (!cardRects.TryGetValue(node.Id, out Rect2 dstRect)) continue;
            ProgressionNodeStatus dstStatus = prog.EvaluateNode(node.Id);
            foreach (string reqId in node.RequiresNodeIds)
            {
                if (!cardRects.TryGetValue(reqId, out Rect2 srcRect)) continue;
                Vector2 from = new(srcRect.End.X, srcRect.Position.Y + (srcRect.Size.Y * 0.5f));
                Vector2 to = new(dstRect.Position.X, dstRect.Position.Y + (dstRect.Size.Y * 0.5f));
                Color linkCol = dstStatus == ProgressionNodeStatus.Unlocked
                    ? new Color(0.95f, 0.82f, 0.42f, 0.95f)
                    : (dstStatus == ProgressionNodeStatus.Available
                        ? new Color(0.38f, 0.88f, 0.96f, 0.90f)
                        : new Color(0.42f, 0.50f, 0.60f, 0.55f));
                links.Add((from, to, linkCol));
            }
        }

        _connectorCanvas.SetLinks(links);
    }

    private void AddEraHeader(string text, float x, float y, Color color)
    {
        var lbl = new Label
        {
            Text = text,
            Position = new Vector2(x, y),
        };
        lbl.AddThemeColorOverride("font_color", color);
        lbl.AddThemeFontSizeOverride("font_size", 14);
        _graphCanvas.AddChild(lbl);
    }

    private void AddTechCard(ProgressionNode node, ProgressionNodeStatus status, Rect2 rect)
    {
        bool unlocked = status == ProgressionNodeStatus.Unlocked;
        bool available = status == ProgressionNodeStatus.Available;

        Color bg = unlocked
            ? new Color(0.16f, 0.27f, 0.22f, 0.96f)
            : (available ? new Color(0.12f, 0.22f, 0.34f, 0.96f) : new Color(0.10f, 0.13f, 0.18f, 0.92f));
        Color border = unlocked
            ? new Color(0.94f, 0.80f, 0.40f, 0.95f)
            : (available ? new Color(0.38f, 0.88f, 0.98f, 0.95f) : new Color(0.36f, 0.44f, 0.54f, 0.55f));

        var panel = new PanelContainer
        {
            Position = rect.Position,
            CustomMinimumSize = rect.Size,
            Size = rect.Size,
        };
        panel.AddThemeStyleboxOverride("panel", new StyleBoxFlat
        {
            BgColor = bg,
            BorderColor = border,
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 7,
            CornerRadiusTopRight = 7,
            CornerRadiusBottomLeft = 7,
            CornerRadiusBottomRight = 7,
            ContentMarginLeft = 10,
            ContentMarginRight = 10,
            ContentMarginTop = 7,
            ContentMarginBottom = 7,
        });
        _graphCanvas.AddChild(panel);

        var vbox = new VBoxContainer();
        vbox.AddThemeConstantOverride("separation", 3);
        panel.AddChild(vbox);

        string displayName = node.Name.Contains('.', StringComparison.Ordinal)
            ? _localization.Get(node.Name)
            : node.Name;
        var titleLbl = new Label
        {
            Text = displayName,
            ClipText = true,
        };
        titleLbl.AddThemeColorOverride("font_color", unlocked ? new Color(0.98f, 0.90f, 0.62f) : Colors.White);
        titleLbl.AddThemeFontSizeOverride("font_size", 13);
        vbox.AddChild(titleLbl);

        var summaryLbl = new Label
        {
            Text = node.Summary,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            MaxLinesVisible = 2,
            ClipText = true,
            SizeFlagsVertical = Control.SizeFlags.ExpandFill,
        };
        summaryLbl.AddThemeColorOverride("font_color", new Color(0.76f, 0.84f, 0.90f));
        summaryLbl.AddThemeFontSizeOverride("font_size", 10);
        vbox.AddChild(summaryLbl);

        var footer = new HBoxContainer();
        vbox.AddChild(footer);

        string badgeText = unlocked
            ? "Erforscht"
            : string.Create(CultureInfo.InvariantCulture, $"{node.CreditCost} Credits");
        var costLbl = new Label
        {
            Text = badgeText,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill,
        };
        costLbl.AddThemeColorOverride("font_color", unlocked ? new Color(0.62f, 0.94f, 0.68f) : new Color(0.95f, 0.82f, 0.46f));
        costLbl.AddThemeFontSizeOverride("font_size", 11);
        footer.AddChild(costLbl);

        if (available)
        {
            var btn = new Button
            {
                Text = "Erforschen",
                FocusMode = Control.FocusModeEnum.None,
            };
            btn.AddThemeFontSizeOverride("font_size", 11);
            string id = node.Id;
            btn.Pressed += () =>
            {
                if (_session is not null && _session.TryUnlockProgressionNode(id))
                {
                    RebuildGraph();
                    TechUnlocked?.Invoke();
                }
            };
            footer.AddChild(btn);
        }
    }
}
