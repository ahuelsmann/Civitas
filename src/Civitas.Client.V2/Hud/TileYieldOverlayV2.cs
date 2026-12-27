using System.Globalization;
using Civitas.Client.V2.Camera;
using Civitas.Client.V2.World;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client.V2.Hud;

/// <summary>
/// Lightweight 2D projected Tile Yield badge overlay [Y]. Zero extra 3D draw calls.
/// </summary>
internal sealed partial class TileYieldOverlayV2 : CanvasLayer
{
    private sealed partial class YieldCanvas : Control
    {
        private readonly List<(Vector2 ScreenPos, string Text, bool HasSpecial)> _badges = [];
        private UiThemeModeV2 _theme = UiThemeModeV2.Dark;

        public void SetBadges(List<(Vector2 ScreenPos, string Text, bool HasSpecial)> badges, UiThemeModeV2 theme)
        {
            _badges.Clear();
            _badges.AddRange(badges);
            _theme = theme;
            QueueRedraw();
        }

        public override void _Draw()
        {
            Font font = ThemeDB.FallbackFont;
            const int fontSize = 11;
            bool light = _theme == UiThemeModeV2.Light;
            Vector2 pad = new(7f, 3f);

            Color bg = light
                ? new Color(0.95f, 0.96f, 0.98f, 0.86f)
                : new Color(0.06f, 0.10f, 0.15f, 0.84f);
            Color fg = light
                ? new Color(0.10f, 0.14f, 0.20f)
                : new Color(0.95f, 0.97f, 0.99f);

            var rects = new Rect2[_badges.Count];
            var textSizes = new Vector2[_badges.Count];

            // Pass 1: all solid fills (batched by Godot 2D renderer)
            for (int i = 0; i < _badges.Count; i++)
            {
                Vector2 ts = font.GetStringSize(_badges[i].Text, HorizontalAlignment.Left, -1, fontSize);
                textSizes[i] = ts;
                Vector2 boxSize = ts + (pad * 2f);
                rects[i] = new Rect2(_badges[i].ScreenPos - (boxSize * 0.5f), boxSize);
                DrawRect(rects[i], bg, filled: true);
            }

            // Pass 2: all outlines (batched)
            for (int i = 0; i < _badges.Count; i++)
            {
                Color border = _badges[i].HasSpecial
                    ? new Color(0.95f, 0.78f, 0.34f, 0.90f)
                    : (light ? new Color(0.42f, 0.54f, 0.66f, 0.75f) : new Color(0.48f, 0.68f, 0.82f, 0.65f));
                DrawRect(rects[i], border, filled: false, width: 1.3f);
            }

            // Pass 3: all strings (batched)
            for (int i = 0; i < _badges.Count; i++)
            {
                DrawString(
                    font,
                    new Vector2(rects[i].Position.X + pad.X, rects[i].Position.Y + pad.Y + textSizes[i].Y - 2f),
                    _badges[i].Text,
                    HorizontalAlignment.Left,
                    -1,
                    fontSize,
                    fg);
            }
        }
    }

    private YieldCanvas _canvas = null!;
    private bool _enabled;

    public bool IsEnabled => _enabled;

    public override void _Ready()
    {
        Name = "TileYieldOverlayV2";
        Layer = 8;
        _canvas = new YieldCanvas
        {
            AnchorLeft = 0f,
            AnchorRight = 1f,
            AnchorTop = 0f,
            AnchorBottom = 1f,
            MouseFilter = Control.MouseFilterEnum.Ignore,
            Visible = false,
        };
        AddChild(_canvas);
    }

    public void SetEnabled(bool enabled)
    {
        _enabled = enabled;
        if (_canvas is not null)
        {
            _canvas.Visible = enabled;
            if (!enabled)
            {
                _canvas.SetBadges([], UiThemeModeV2.Dark);
            }
        }
    }

    public void Toggle() => SetEnabled(!_enabled);

    public void UpdateBadges(
        CoreWorldAdapterV2? adapter,
        WorldRenderSnapshotV2? snapshot,
        CameraRigV2 cameraRig,
        SceneScaleV2 scale,
        UiSettingsStateV2 settings)
    {
        if (!_enabled || _canvas is null) return;
        if (adapter is null || snapshot is null || scale != SceneScaleV2.Planet || adapter.Theme != WorldThemeV2.Earth)
        {
            _canvas.SetBadges([], settings.Theme);
            return;
        }

        Vector3 target = cameraRig.TargetPosition;
        if (!snapshot.TryWorldXZToHex(new Vector2(target.X, target.Z), out HexCoordV2 centerHex))
        {
            _canvas.SetBadges([], settings.Theme);
            return;
        }

        (int cCol, int cRow) = centerHex.ToCore().ToOffset();
        Vector2 vpSize = GetViewport().GetVisibleRect().Size;
        var badges = new List<(Vector2 ScreenPos, string Text, bool HasSpecial)>(32);

        const int radius = 4;
        for (int dr = -radius; dr <= radius; dr++)
        {
            int r = cRow + dr;
            if (r < 0 || r >= snapshot.GridHeight) continue;

            for (int dc = -radius; dc <= radius; dc++)
            {
                int c = cCol + dc;
                if (c < 0 || c >= snapshot.GridWidth) continue;

                if (snapshot.GetVisibilityAtOffset(c, r) == VisibilityState.Unexplored) continue;

                HexCoordV2 hex = HexCoordV2.FromCore(HexCoord.FromOffset(c, r));
                TileYieldInfoV2 y = adapter.GetTileYield(hex);
                if (!y.HasAny) continue;

                Vector2 xz = snapshot.OffsetToWorldXZ(c, r);
                float h = snapshot.SampleHeight(xz.X, xz.Y);
                if (!cameraRig.TryProjectToScreen(new Vector3(xz.X, h + 0.55f, xz.Y), out Vector2 screenPos))
                {
                    continue;
                }

                // Keep badges clear of top HUD & bottom HUD bars
                if (screenPos.X < 64f || screenPos.X > vpSize.X - 64f ||
                    screenPos.Y < 165f || screenPos.Y > vpSize.Y - 120f)
                {
                    continue;
                }

                // Avoid overlapping badges in screen space
                bool overlaps = false;
                foreach ((Vector2 existing, _, _) in badges)
                {
                    if (MathF.Abs(existing.X - screenPos.X) < 92f && MathF.Abs(existing.Y - screenPos.Y) < 26f)
                    {
                        overlaps = true;
                        break;
                    }
                }

                if (overlaps) continue;

                string label = FormatYieldBadge(y, settings.Language);
                bool hasDep = snapshot.GetResourceDepositAtOffset(c, r).HasValue;
                badges.Add((screenPos, label, hasDep));
                if (badges.Count >= 26) break;
            }

            if (badges.Count >= 26) break;
        }

        _canvas.SetBadges(badges, settings.Theme);
    }

    private static string FormatYieldBadge(TileYieldInfoV2 y, UiLanguageV2 lang)
    {
        var parts = new List<string>(4);
        if (y.Food > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{y.Food} {(lang == UiLanguageV2.De ? "Nahrung" : "Food")}"));
        if (y.Materials > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{y.Materials} Mat"));
        if (y.Energy > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{y.Energy} En"));
        if (y.Credits > 0) parts.Add(string.Create(CultureInfo.InvariantCulture, $"+{y.Credits} Cr"));
        return string.Join(" · ", parts);
    }
}
