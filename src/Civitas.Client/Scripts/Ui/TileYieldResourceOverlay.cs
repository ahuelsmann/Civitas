using System.Globalization;
using Civitas.Application.Localization;
using Civitas.Application.Presentation;
using Civitas.Core.Economy;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Lightweight, viewport-culled 2D HUD overlay (off by default; toggled via [Y] or HUD button)
/// displaying resource icon pills, compact yield pips (Food/Materials/Energy/Credits),
/// and top-ranked Settler city-founding site rings and badges on the planetary map.
/// </summary>
public partial class TileYieldResourceOverlay : CanvasLayer
{
    private const int MaxVisibleBadges = 44;
    private const int MaxSettlerRecommendations = 5;
    private const float HexSqrt3 = 1.7320508f;

    private readonly record struct OverlayBadgeEntry(
        HexCoord CanonicalCoord,
        HexCoord VisualCoord,
        Vector2 ScreenPos,
        ResourceYield Yield,
        TileResourceDeposit? Deposit,
        bool HasRiver,
        int SettlerRank,
        SettlerSiteCandidate? SettlerSite,
        long Priority);

    private OverlayCanvas _canvas = null!;
    private ILocalizationService _localization = new EmbeddedJsonLocalizationService(CivitasLanguage.English);
    private ILocalizationService? _subscribedLocalization;
    private WorldMapSceneBuilder? _sceneBuilder;
    private Camera3D? _camera;

    private bool _isActive;
    private bool _showSettlerSites;
    private bool _settlerSitesDirty = true;
    private PlanetTurnSession? _cachedSession;
    private bool _cachedRespectFog = true;
    private readonly List<SettlerSiteCandidate> _cachedTopSites = new(MaxSettlerRecommendations);
    private readonly Dictionary<HexCoord, (int Rank, SettlerSiteCandidate Candidate)> _topSiteByCoord = [];
    private readonly List<OverlayBadgeEntry> _visibleEntries = new(MaxVisibleBadges * 2);
    private readonly List<OverlayBadgeEntry> _renderEntries = new(MaxVisibleBadges);

    public bool IsOverlayActive => _isActive;

    public override void _EnterTree()
    {
        SubscribeToLocalization();
    }

    public override void _ExitTree()
    {
        UnsubscribeFromLocalization();
    }

    public override void _Ready()
    {
        Layer = 0;
        _canvas = new OverlayCanvas(this)
        {
            Name = "TileYieldOverlayCanvas",
            MouseFilter = Control.MouseFilterEnum.Ignore,
        };
        _canvas.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        AddChild(_canvas);
        Visible = false;
    }

    internal void SetLocalizationService(ILocalizationService localization)
    {
        ArgumentNullException.ThrowIfNull(localization);
        if (ReferenceEquals(_localization, localization) && _subscribedLocalization is not null)
        {
            return;
        }

        UnsubscribeFromLocalization();
        _localization = localization;
        if (IsInsideTree())
        {
            SubscribeToLocalization();
        }
    }

    internal void BindScene(WorldMapSceneBuilder sceneBuilder, Camera3D camera)
    {
        ArgumentNullException.ThrowIfNull(sceneBuilder);
        ArgumentNullException.ThrowIfNull(camera);
        _sceneBuilder = sceneBuilder;
        _camera = camera;
        _settlerSitesDirty = true;
    }

    internal void MarkSettlerSitesDirty()
    {
        _settlerSitesDirty = true;
    }

    internal void UpdateState(bool isActive, bool showSettlerSites, double elapsedSeconds)
    {
        _isActive = isActive;
        _showSettlerSites = showSettlerSites;

        if (!isActive || _sceneBuilder is null || _camera is null)
        {
            if (Visible)
            {
                Visible = false;
            }

            return;
        }

        if (!Visible)
        {
            Visible = true;
        }

        _canvas.ElapsedSeconds = elapsedSeconds;
        _canvas.QueueRedraw();
    }

    private void SubscribeToLocalization()
    {
        if (ReferenceEquals(_subscribedLocalization, _localization))
        {
            return;
        }

        UnsubscribeFromLocalization();
        _subscribedLocalization = _localization;
        _subscribedLocalization.LanguageChanged += OnLanguageChanged;
    }

    private void UnsubscribeFromLocalization()
    {
        if (_subscribedLocalization is not null)
        {
            _subscribedLocalization.LanguageChanged -= OnLanguageChanged;
            _subscribedLocalization = null;
        }
    }

    private void OnLanguageChanged(object? sender, CivitasLanguage language)
    {
        if (_isActive && GodotObject.IsInstanceValid(_canvas))
        {
            _canvas.QueueRedraw();
        }
    }

    private void EnsureSettlerSitesCached(PlanetTurnSession session, bool respectFog)
    {
        if (!_settlerSitesDirty &&
            ReferenceEquals(_cachedSession, session) &&
            _cachedRespectFog == respectFog)
        {
            return;
        }

        _settlerSitesDirty = false;
        _cachedSession = session;
        _cachedRespectFog = respectFog;
        _cachedTopSites.Clear();
        _topSiteByCoord.Clear();

        if (!HasAnyAlivePlayerSettler(session))
        {
            return;
        }

        IReadOnlyList<SettlerSiteCandidate> top = SettlerSiteEvaluator.FindTopSites(
            session,
            maxResults: MaxSettlerRecommendations,
            respectFogOfWar: respectFog,
            minScoreThreshold: 12,
            minSpacingBetweenSites: 3);

        for (int i = 0; i < top.Count; i++)
        {
            SettlerSiteCandidate site = top[i];
            _cachedTopSites.Add(site);
            _topSiteByCoord[site.Coord] = (i + 1, site);
        }
    }

    private void DrawOverlay(Control canvas, double elapsedSeconds)
    {
        if (!_isActive || _sceneBuilder is null || _camera is null || !_camera.IsInsideTree())
        {
            return;
        }

        Viewport? viewport = GetViewport();
        if (viewport is null)
        {
            return;
        }

        Vector2 viewSize = viewport.GetVisibleRect().Size;
        if (viewSize.X < 64.0f || viewSize.Y < 64.0f)
        {
            return;
        }

        PlanetTurnSession session = _sceneBuilder.Session;
        HexMapDimensions dims = session.Dimensions;
        bool respectFog = _sceneBuilder.IsFogEnabled;

        if (_showSettlerSites)
        {
            EnsureSettlerSitesCached(session, respectFog);
        }

        if (!TryComputeVisibleTileWindow(_camera, viewSize, dims, _sceneBuilder.PlanetWrapMarginColumns, out int minCol, out int maxCol, out int minRow, out int maxRow))
        {
            return;
        }

        _visibleEntries.Clear();
        _renderEntries.Clear();

        const float padX = 46.0f;
        const float topSafeY = 66.0f;
        const float bottomSafeY = 48.0f;

        for (int row = minRow; row <= maxRow; row++)
        {
            for (int col = minCol; col <= maxCol; col++)
            {
                int canonicalCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : col;
                if (!dims.IsOffsetInBounds(canonicalCol, row))
                {
                    continue;
                }

                if (_sceneBuilder.GetPlanetTileVisualVisibility(canonicalCol, row) == VisibilityState.Unexplored)
                {
                    continue;
                }

                HexCoord canonicalCoord = HexCoord.FromOffset(canonicalCol, row);
                HexCoord visualCoord = HexCoord.FromOffset(col, row);

                (int Rank, SettlerSiteCandidate Candidate) siteInfo = default;
                bool isSettlerTop = _showSettlerSites &&
                    _topSiteByCoord.TryGetValue(canonicalCoord, out siteInfo);
                TileResourceDeposit? deposit = session.GetResourceDeposit(canonicalCol, row);

                ResourceYield yield = SettlerSiteEvaluator.CalculateTileYield(session, canonicalCoord, respectFog);
                bool hasRiver = session.HasRiver(canonicalCoord);
                long totalYield = (long)yield.Food + yield.Materials + yield.Energy + yield.Credits +
                                  yield.SpaceMetals + yield.FusionFuel + yield.Exotics;

                if (!isSettlerTop && deposit is null && !hasRiver && totalYield < 2L)
                {
                    continue;
                }

                Vector3 worldPos = _sceneBuilder.GetPlanetTileSurfacePosition(visualCoord) + new Vector3(0.0f, 0.08f, 0.0f);
                if (_camera.IsPositionBehind(worldPos))
                {
                    continue;
                }

                Vector2 screenPos = _camera.UnprojectPosition(worldPos);
                if (screenPos.X < padX || screenPos.X > viewSize.X - padX ||
                    screenPos.Y < topSafeY || screenPos.Y > viewSize.Y - bottomSafeY)
                {
                    continue;
                }

                long priority = isSettlerTop
                    ? 1_000_000_000_000L - siteInfo.Rank
                    : deposit.HasValue
                        ? 1_000_000_000L + totalYield
                        : totalYield + (hasRiver ? 1L : 0L);

                _visibleEntries.Add(new OverlayBadgeEntry(
                    canonicalCoord,
                    visualCoord,
                    screenPos,
                    yield,
                    deposit,
                    hasRiver,
                    isSettlerTop ? siteInfo.Rank : 0,
                    isSettlerTop ? siteInfo.Candidate : null,
                    priority));
            }
        }

        if (_visibleEntries.Count == 0)
        {
            return;
        }

        _visibleEntries.Sort(static (a, b) => b.Priority.CompareTo(a.Priority));
        int renderCount = Math.Min(MaxVisibleBadges, _visibleEntries.Count);
        for (int i = 0; i < renderCount; i++)
        {
            _renderEntries.Add(_visibleEntries[i]);
        }

        Font font = ThemeDB.FallbackFont;
        float pulse = 0.5f + (0.5f * MathF.Sin((float)elapsedSeconds * 3.6f));

        // Draw settler recommendation hex rings behind pills first.
        for (int i = 0; i < _renderEntries.Count; i++)
        {
            OverlayBadgeEntry entry = _renderEntries[i];
            if (entry.SettlerRank > 0)
            {
                DrawSettlerHexHighlight(canvas, _sceneBuilder, _camera, entry.VisualCoord, pulse);
            }
        }

        // Draw all regular tile resource/yield pills first so Top-Siedlungsplatz badges always render cleanly on top.
        for (int i = 0; i < _renderEntries.Count; i++)
        {
            OverlayBadgeEntry entry = _renderEntries[i];
            if (entry.SettlerRank <= 0 || entry.SettlerSite is not { } candidateSite)
            {
                DrawTileYieldPill(canvas, font, entry);
            }
            else if (HasTileYieldPillContent(entry))
            {
                (_, _, _, Rect2 badgeRect) = ComputeSettlerBadgeLayout(canvas, font, entry, candidateSite);
                float pillY = MathF.Max(entry.ScreenPos.Y + 14.0f, badgeRect.End.Y + 14.0f);
                DrawTileYieldPill(canvas, font, entry with { ScreenPos = new Vector2(entry.ScreenPos.X, pillY) });
            }
        }

        for (int i = 0; i < _renderEntries.Count; i++)
        {
            OverlayBadgeEntry entry = _renderEntries[i];
            if (entry.SettlerRank > 0 && entry.SettlerSite is { } site)
            {
                DrawSettlerBadge(canvas, font, entry, site, pulse);
            }
        }
    }

    private static bool TryComputeVisibleTileWindow(
        Camera3D camera,
        Vector2 viewSize,
        HexMapDimensions dims,
        int wrapMarginCols,
        out int minCol,
        out int maxCol,
        out int minRow,
        out int maxRow)
    {
        Span<Vector2> corners =
        [
            Vector2.Zero,
            new(viewSize.X, 0.0f),
            new(0.0f, viewSize.Y),
            viewSize,
        ];

        float minX = float.PositiveInfinity;
        float maxX = float.NegativeInfinity;
        float minZ = float.PositiveInfinity;
        float maxZ = float.NegativeInfinity;
        int hitCount = 0;

        for (int i = 0; i < corners.Length; i++)
        {
            Vector3 origin = camera.ProjectRayOrigin(corners[i]);
            Vector3 dir = camera.ProjectRayNormal(corners[i]);
            if (MathF.Abs(dir.Y) < 1e-4f)
            {
                continue;
            }

            float t = -origin.Y / dir.Y;
            if (t < 0.0f)
            {
                continue;
            }

            Vector3 hit = origin + (dir * t);
            minX = MathF.Min(minX, hit.X);
            maxX = MathF.Max(maxX, hit.X);
            minZ = MathF.Min(minZ, hit.Z);
            maxZ = MathF.Max(maxZ, hit.Z);
            hitCount++;
        }

        if (hitCount == 0)
        {
            minCol = maxCol = minRow = maxRow = 0;
            return false;
        }

        float hexRadius = WorldMapSceneBuilder.PlanetHexRadius;
        float colStep = HexSqrt3 * hexRadius;
        float rowStep = 1.5f * hexRadius;

        minRow = Math.Clamp((int)MathF.Floor(minZ / rowStep) - 2, 0, dims.Height - 1);
        maxRow = Math.Clamp((int)MathF.Ceiling(maxZ / rowStep) + 2, 0, dims.Height - 1);

        int rawMinCol = (int)MathF.Floor(minX / colStep) - 2;
        int rawMaxCol = (int)MathF.Ceiling(maxX / colStep) + 2;

        if (!dims.WrapsEastWest)
        {
            minCol = Math.Clamp(rawMinCol, 0, dims.Width - 1);
            maxCol = Math.Clamp(rawMaxCol, 0, dims.Width - 1);
        }
        else
        {
            int margin = Math.Max(0, wrapMarginCols);
            minCol = Math.Clamp(rawMinCol, -margin, dims.Width + margin - 1);
            maxCol = Math.Clamp(rawMaxCol, -margin, dims.Width + margin - 1);
        }

        return minCol <= maxCol && minRow <= maxRow;
    }

    private static void DrawSettlerHexHighlight(
        Control canvas,
        WorldMapSceneBuilder sceneBuilder,
        Camera3D camera,
        HexCoord visualCoord,
        float pulse)
    {
        Vector3 centerWorld = sceneBuilder.GetPlanetTileSurfacePosition(visualCoord);
        Span<Vector2> poly = stackalloc Vector2[7];
        for (int i = 0; i < 6; i++)
        {
            Vector3 corner = centerWorld + HexGridLayout.GetCornerOffset(i, WorldMapSceneBuilder.PlanetHexRadius * 0.90f);
            corner.Y += 0.045f;
            if (camera.IsPositionBehind(corner))
            {
                return;
            }

            poly[i] = camera.UnprojectPosition(corner);
        }

        poly[6] = poly[0];
        Color glowColor = CivitasUiTheme.BrassAccent with { A = 0.55f + (pulse * 0.35f) };
        Color innerColor = CivitasUiTheme.CyanAccent with { A = 0.30f + (pulse * 0.25f) };

        Vector2[] pts = poly.ToArray();
        canvas.DrawPolyline(pts, innerColor, 5.0f, antialiased: true);
        canvas.DrawPolyline(pts, glowColor, 2.2f, antialiased: true);
    }

    private static bool HasTileYieldPillContent(in OverlayBadgeEntry entry) =>
        entry.Deposit.HasValue ||
        entry.Yield.Food > 0 ||
        entry.Yield.Materials > 0 ||
        entry.Yield.Energy > 0 ||
        entry.Yield.Credits > 0 ||
        entry.Yield.SpaceMetals > 0 ||
        entry.Yield.FusionFuel > 0 ||
        entry.Yield.Exotics > 0;

    private (string HeaderText, string RingText, int FontSize, Rect2 Rect) ComputeSettlerBadgeLayout(
        Control canvas,
        Font font,
        in OverlayBadgeEntry entry,
        in SettlerSiteCandidate site)
    {
        string rankText = string.Create(CultureInfo.InvariantCulture, $"#{entry.SettlerRank}");
        string ringText = YieldDisplayFormatter.FormatYield(
            site.RingYield,
            _localization,
            includeZero: false,
            separator: ", ",
            zeroFallback: "0");
        string headerText = site.HasFreshWater
            ? string.Create(CultureInfo.InvariantCulture, $"{rankText} · {_localization.Get("hud.yield_overlay.fresh_water")}")
            : string.Create(CultureInfo.InvariantCulture, $"{rankText} · {_localization.Get("hud.yield_overlay.settler_spot")}");

        const int fontSize = 11;
        Vector2 headerSize = font.GetStringSize(headerText, HorizontalAlignment.Left, -1, fontSize);
        Vector2 yieldSize = font.GetStringSize(ringText, HorizontalAlignment.Left, -1, fontSize);
        float pillW = MathF.Max(headerSize.X + 16.0f, yieldSize.X) + 20.0f;
        float pillH = 34.0f;

        Vector2 viewSize = canvas.GetViewportRect().Size;
        float clampedX = viewSize.X > pillW + 16.0f
            ? Math.Clamp(entry.ScreenPos.X - (pillW * 0.5f), 8.0f, viewSize.X - pillW - 8.0f)
            : entry.ScreenPos.X - (pillW * 0.5f);
        float clampedY = MathF.Max(66.0f, entry.ScreenPos.Y - pillH - 12.0f);
        var rect = new Rect2(new Vector2(clampedX, clampedY), new Vector2(pillW, pillH));
        return (headerText, ringText, fontSize, rect);
    }

    private void DrawSettlerBadge(
        Control canvas,
        Font font,
        in OverlayBadgeEntry entry,
        in SettlerSiteCandidate site,
        float pulse)
    {
        (string headerText, string ringText, int fontSize, Rect2 rect) = ComputeSettlerBadgeLayout(canvas, font, entry, site);
        Vector2 topLeft = rect.Position;

        Color bg = new(0.05f, 0.08f, 0.13f, 0.92f);
        Color border = CivitasUiTheme.BrassAccent with { A = 0.72f + (pulse * 0.28f) };
        canvas.DrawRect(rect, bg, filled: true);
        canvas.DrawRect(rect, border, filled: false, width: 1.8f);

        DrawVectorStar(canvas, new Vector2(topLeft.X + 12.0f, topLeft.Y + 9.5f), outerR: 5.0f, innerR: 2.2f, CivitasUiTheme.BrassAccent);
        canvas.DrawString(font, new Vector2(topLeft.X + 21.0f, topLeft.Y + 13.0f), headerText, HorizontalAlignment.Left, -1, fontSize, CivitasUiTheme.BrassAccent);
        canvas.DrawString(font, new Vector2(topLeft.X + 8.0f, topLeft.Y + 28.0f), ringText, HorizontalAlignment.Left, -1, fontSize, CivitasUiTheme.TextPrimary);
    }

    private static void DrawVectorStar(Control canvas, Vector2 center, float outerR, float innerR, Color color)
    {
        Span<Vector2> pts = stackalloc Vector2[10];
        for (int i = 0; i < 10; i++)
        {
            float angle = -MathF.PI * 0.5f + (i * (MathF.PI / 5.0f));
            float r = (i & 1) == 0 ? outerR : innerR;
            pts[i] = new Vector2(center.X + (MathF.Cos(angle) * r), center.Y + (MathF.Sin(angle) * r));
        }

        canvas.DrawColoredPolygon(pts.ToArray(), color);
    }

    private void DrawTileYieldPill(Control canvas, Font font, in OverlayBadgeEntry entry)
    {
        bool hasDeposit = entry.Deposit is { } deposit;
        string? depositLabel = hasDeposit ? _localization.GetDepositFlavorName(entry.Deposit!.Value.Flavor) : null;

        const int fontSize = 10;
        float labelW = depositLabel is not null
            ? font.GetStringSize(depositLabel, HorizontalAlignment.Left, -1, fontSize).X + 16.0f
            : 0.0f;

        float pipsW = MeasureYieldPipsWidth(entry.Yield);
        float pillW = MathF.Max(labelW, pipsW + 12.0f);
        float pillH = depositLabel is not null ? (pipsW > 0.0f ? 29.0f : 18.0f) : 16.0f;

        if (pillW < 18.0f)
        {
            return;
        }

        Vector2 topLeft = new(entry.ScreenPos.X - (pillW * 0.5f), entry.ScreenPos.Y - (pillH * 0.5f));
        var rect = new Rect2(topLeft, new Vector2(pillW, pillH));

        Color borderColor = hasDeposit
            ? GetResourceAccent(entry.Deposit!.Value.Kind) with { A = 0.85f }
            : entry.HasRiver
                ? CivitasUiTheme.CyanBorderActive
                : new Color(0.45f, 0.56f, 0.68f, 0.45f);

        canvas.DrawRect(rect, new Color(0.045f, 0.072f, 0.118f, 0.86f), filled: true);
        canvas.DrawRect(rect, borderColor, filled: false, width: 1.2f);

        float cursorY = topLeft.Y + 12.0f;
        if (depositLabel is not null)
        {
            Color dotCol = GetResourceAccent(entry.Deposit!.Value.Kind);
            canvas.DrawCircle(new Vector2(topLeft.X + 7.5f, topLeft.Y + 9.0f), 3.4f, dotCol);
            canvas.DrawString(font, new Vector2(topLeft.X + 13.5f, cursorY), depositLabel, HorizontalAlignment.Left, -1, fontSize, CivitasUiTheme.TextPrimary);
            cursorY += 12.0f;
        }
        else
        {
            cursorY = topLeft.Y + (pillH * 0.5f);
        }

        if (pipsW > 0.0f)
        {
            float pipY = depositLabel is not null ? topLeft.Y + 21.5f : topLeft.Y + (pillH * 0.5f);
            float startX = entry.ScreenPos.X - (pipsW * 0.5f);
            DrawYieldPipsRow(canvas, font, entry.Yield, startX, pipY);
        }
    }

    private static int SaturateSpaceSpecialYield(in ResourceYield yield)
    {
        long sum = (long)yield.SpaceMetals + yield.FusionFuel + yield.Exotics;
        return (int)Math.Clamp(sum, 0L, int.MaxValue);
    }

    private static float MeasureYieldPipsWidth(in ResourceYield yield)
    {
        float w = 0.0f;
        w = AccumulateGroupWidth(w, yield.Food);
        w = AccumulateGroupWidth(w, yield.Materials);
        w = AccumulateGroupWidth(w, yield.Energy);
        w = AccumulateGroupWidth(w, yield.Credits);
        w = AccumulateGroupWidth(w, SaturateSpaceSpecialYield(yield));
        return w;
    }

    private static float AccumulateGroupWidth(float currentWidth, int amount)
    {
        if (amount <= 0)
        {
            return currentWidth;
        }

        if (currentWidth > 0.0f)
        {
            currentWidth += 4.0f;
        }

        return currentWidth + (amount <= 3 ? amount * 7.0f : 16.0f);
    }

    private static void DrawYieldPipsRow(Control canvas, Font font, in ResourceYield yield, float x, float centerY)
    {
        x = DrawPipGroup(canvas, font, x, centerY, yield.Food, CivitasUiTheme.FoodAccent);
        x = DrawPipGroup(canvas, font, x, centerY, yield.Materials, CivitasUiTheme.MaterialsAccent);
        x = DrawPipGroup(canvas, font, x, centerY, yield.Energy, CivitasUiTheme.EnergyAccent);
        x = DrawPipGroup(canvas, font, x, centerY, yield.Credits, CivitasUiTheme.CreditsAccent);
        _ = DrawPipGroup(canvas, font, x, centerY, SaturateSpaceSpecialYield(yield), new Color(0.78f, 0.58f, 0.96f, 1.0f));
    }

    private static float DrawPipGroup(Control canvas, Font font, float x, float centerY, int amount, Color color)
    {
        if (amount <= 0)
        {
            return x;
        }

        if (amount <= 3)
        {
            for (int i = 0; i < amount; i++)
            {
                canvas.DrawCircle(new Vector2(x + 3.0f, centerY), 2.8f, color);
                x += 7.0f;
            }
        }
        else
        {
            canvas.DrawCircle(new Vector2(x + 3.0f, centerY), 2.8f, color);
            canvas.DrawString(
                font,
                new Vector2(x + 7.5f, centerY + 3.5f),
                amount.ToString(CultureInfo.InvariantCulture),
                HorizontalAlignment.Left,
                -1,
                9,
                color);
            x += 16.0f;
        }

        return x + 4.0f;
    }

    private static Color GetResourceAccent(ResourceKind kind) =>
        kind switch
        {
            ResourceKind.Food => CivitasUiTheme.FoodAccent,
            ResourceKind.Materials => CivitasUiTheme.MaterialsAccent,
            ResourceKind.Energy => CivitasUiTheme.EnergyAccent,
            ResourceKind.Credits => CivitasUiTheme.CreditsAccent,
            _ => new Color(0.76f, 0.58f, 0.96f, 1.0f),
        };

    private static bool HasAnyAlivePlayerSettler(PlanetTurnSession session)
    {
        if (session.Settler.IsAlive)
        {
            return true;
        }

        foreach (Civitas.Core.Units.PlanetaryUnitState unit in session.Units)
        {
            if (unit.IsAlive &&
                unit.Kind == Civitas.Core.Units.UnitKind.Settler &&
                string.Equals(unit.OwnerCivId, Civitas.Core.Units.PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private sealed partial class OverlayCanvas(TileYieldResourceOverlay owner) : Control
    {
        public double ElapsedSeconds { get; set; }

        public override void _Draw()
        {
            owner.DrawOverlay(this, ElapsedSeconds);
        }
    }
}
