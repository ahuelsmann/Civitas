using Civitas.Core.Simulation;
using Civitas.Core.World;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace Civitas.Client;

internal sealed class CivitasGame : Game
{
    private const int DefaultViewportWidth = 1280;
    private const int DefaultViewportHeight = 720;
    private const int PreviewColumns = 20;
    private const int PreviewRows = 12;
    private const float HexRadius = 30.0f;
    private const float TopDownPitchDegrees = 90.0f;
    private const float IsometricPitchDegrees = 32.0f;
    private const float PitchTransitionSpeed = 8.5f;
    private const float CameraDistance = 600.0f;
    private const float PanSpeedUnitsPerSecond = 340.0f;

    private static readonly float Sqrt3 = MathF.Sqrt(3.0f);

    private readonly GraphicsDeviceManager _graphics;
    private readonly HexMapDimensions _previewDimensions = new(PreviewColumns, PreviewRows, wrapsEastWest: true);
    private readonly BorderGrid _borderGrid;

    private BasicEffect? _basicEffect;
    private VertexPositionColor[] _fillVertices = [];
    private VertexPositionColor[] _lineVertices = [];
    private CameraViewMode _targetViewMode = CameraViewMode.TopDown2D;
    private CameraViewMode _lastTitledViewMode = (CameraViewMode)(-1);
    private float _currentPitchDegrees = TopDownPitchDegrees;
    private float _orthoScale = 1.0f;
    private Vector2 _cameraPan;
    private KeyboardState _previousKeyboard;
    private int _previousScrollWheelValue;

    public CivitasGame()
    {
        _graphics = new GraphicsDeviceManager(this)
        {
            PreferredBackBufferWidth = DefaultViewportWidth,
            PreferredBackBufferHeight = DefaultViewportHeight,
            PreferMultiSampling = true,
        };

        _borderGrid = new BorderGrid(_previewDimensions);
        IsMouseVisible = true;
        Window.AllowUserResizing = true;
    }

    protected override void Initialize()
    {
        BuildSampleTileBorders();
        BuildPreviewGeometry();
        CenterCameraOnMap();
        UpdateWindowTitle();

        _previousKeyboard = Keyboard.GetState();
        _previousScrollWheelValue = Mouse.GetState().ScrollWheelValue;

        base.Initialize();
    }

    protected override void LoadContent()
    {
        _basicEffect = new BasicEffect(GraphicsDevice)
        {
            VertexColorEnabled = true,
            LightingEnabled = false,
        };
    }

    protected override void Update(GameTime gameTime)
    {
        ArgumentNullException.ThrowIfNull(gameTime);

        KeyboardState keyboard = Keyboard.GetState();
        MouseState mouse = Mouse.GetState();
        float dt = (float)gameTime.ElapsedGameTime.TotalSeconds;

        if (keyboard.IsKeyDown(Keys.Escape))
        {
            Exit();
            return;
        }

        if (IsNewlyPressed(keyboard, Keys.Tab))
        {
            _targetViewMode = NextCameraViewMode(_targetViewMode);
            UpdateWindowTitle();
        }

        if (IsNewlyPressed(keyboard, Keys.R))
        {
            _orthoScale = 1.0f;
            CenterCameraOnMap();
        }

        Vector2 panInput = Vector2.Zero;
        if (keyboard.IsKeyDown(Keys.Left) || keyboard.IsKeyDown(Keys.A))
        {
            panInput.X -= 1.0f;
        }

        if (keyboard.IsKeyDown(Keys.Right) || keyboard.IsKeyDown(Keys.D))
        {
            panInput.X += 1.0f;
        }

        if (keyboard.IsKeyDown(Keys.Up) || keyboard.IsKeyDown(Keys.W))
        {
            panInput.Y -= 1.0f;
        }

        if (keyboard.IsKeyDown(Keys.Down) || keyboard.IsKeyDown(Keys.S))
        {
            panInput.Y += 1.0f;
        }

        if (panInput.LengthSquared() > 0.0f)
        {
            panInput.Normalize();
            _cameraPan += panInput * (PanSpeedUnitsPerSecond * _orthoScale * dt);
        }

        int wheelDelta = mouse.ScrollWheelValue - _previousScrollWheelValue;
        if (wheelDelta != 0)
        {
            float zoomFactor = MathF.Pow(0.9f, wheelDelta / 120.0f);
            _orthoScale = Math.Clamp(_orthoScale * zoomFactor, 0.45f, 2.5f);
        }

        float targetPitch = _targetViewMode == CameraViewMode.TopDown2D
            ? TopDownPitchDegrees
            : IsometricPitchDegrees;
        float blend = 1.0f - MathF.Exp(-PitchTransitionSpeed * dt);
        _currentPitchDegrees = MathHelper.Lerp(_currentPitchDegrees, targetPitch, blend);

        _previousKeyboard = keyboard;
        _previousScrollWheelValue = mouse.ScrollWheelValue;

        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(new Color(16, 22, 30));

        if (_basicEffect is null)
        {
            base.Draw(gameTime);
            return;
        }

        GraphicsDevice.DepthStencilState = DepthStencilState.Default;
        GraphicsDevice.RasterizerState = RasterizerState.CullNone;

        Viewport viewport = GraphicsDevice.Viewport;
        float viewWidth = MathF.Max(1.0f, viewport.Width) * _orthoScale;
        float viewHeight = MathF.Max(1.0f, viewport.Height) * _orthoScale;

        float pitchRadians = MathHelper.ToRadians(_currentPitchDegrees);
        float sinPitch = MathF.Sin(pitchRadians);
        float cosPitch = MathF.Cos(pitchRadians);

        var target = new Vector3(_cameraPan.X, 0.0f, _cameraPan.Y);
        var cameraPosition = target + new Vector3(0.0f, CameraDistance * sinPitch, CameraDistance * cosPitch);
        var cameraUp = new Vector3(0.0f, cosPitch, -sinPitch);

        _basicEffect.World = Matrix.Identity;
        _basicEffect.View = Matrix.CreateLookAt(cameraPosition, target, cameraUp);
        _basicEffect.Projection = Matrix.CreateOrthographic(viewWidth, viewHeight, 1.0f, 2000.0f);

        foreach (EffectPass pass in _basicEffect.CurrentTechnique.Passes)
        {
            pass.Apply();

            if (_fillVertices.Length >= 3)
            {
                GraphicsDevice.DrawUserPrimitives(
                    PrimitiveType.TriangleList,
                    _fillVertices,
                    0,
                    _fillVertices.Length / 3);
            }

            if (_lineVertices.Length >= 2)
            {
                GraphicsDevice.DrawUserPrimitives(
                    PrimitiveType.LineList,
                    _lineVertices,
                    0,
                    _lineVertices.Length / 2);
            }
        }

        base.Draw(gameTime);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _basicEffect?.Dispose();
            _graphics.Dispose();
        }

        base.Dispose(disposing);
    }

    internal static CameraViewMode NextCameraViewMode(CameraViewMode current) =>
        current == CameraViewMode.TopDown2D ? CameraViewMode.Isometric25D : CameraViewMode.TopDown2D;

    private bool IsNewlyPressed(KeyboardState current, Keys key) =>
        current.IsKeyDown(key) && !_previousKeyboard.IsKeyDown(key);

    private void UpdateWindowTitle()
    {
        if (_lastTitledViewMode == _targetViewMode)
        {
            return;
        }

        _lastTitledViewMode = _targetViewMode;
        string modeLabel = _targetViewMode == CameraViewMode.TopDown2D
            ? "90° Top-Down 2D"
            : "32° Isometric 2.5D";
        Window.Title = $"Civitas — Prototype Shell [{modeLabel} | Tab: Toggle Camera | WASD/Arrows: Pan | Wheel: Zoom]";
    }

    private void CenterCameraOnMap()
    {
        Vector2 first = GetHexWorldCenter(HexCoord.FromOffset(0, 0));
        Vector2 last = GetHexWorldCenter(HexCoord.FromOffset(PreviewColumns - 1, PreviewRows - 1));
        _cameraPan = (first + last) * 0.5f;
    }

    private void BuildSampleTileBorders()
    {
        _borderGrid.Clear();

        // Carve a contiguous tile-owned state border down the preview continent with a Customs BorderCrossing on the road corridor.
        ReadOnlySpan<(int Col, int Row, TileBorderState State)> frontierTiles =
        [
            (10, 1, TileBorderState.ForStructure(BorderTileKind.Fence)),
            (10, 2, TileBorderState.ForStructure(BorderTileKind.Wall)),
            (10, 3, TileBorderState.ForStructure(BorderTileKind.FortifiedLine)),
            (10, 4, TileBorderState.ForStructure(BorderTileKind.FortifiedLine)),
            (10, 5, TileBorderState.ForCrossing(BorderCrossingRegime.Customs)),
            (10, 6, TileBorderState.ForStructure(BorderTileKind.FortifiedLine)),
            (10, 7, TileBorderState.ForStructure(BorderTileKind.Wall)),
            (10, 8, TileBorderState.ForStructure(BorderTileKind.Wall)),
            (10, 9, TileBorderState.ForStructure(BorderTileKind.Fence)),
            (10, 10, TileBorderState.ForStructure(BorderTileKind.Fence)),
        ];

        foreach ((int col, int row, TileBorderState state) in frontierTiles)
        {
            _borderGrid.SetTile(col, row, state);
        }
    }

    private void BuildPreviewGeometry()
    {
        var fills = new List<VertexPositionColor>(PreviewColumns * PreviewRows * 28);
        var lines = new List<VertexPositionColor>(PreviewColumns * PreviewRows * 18);

        for (int row = 0; row < PreviewRows; row++)
        {
            for (int col = 0; col < PreviewColumns; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector2 center2D = GetHexWorldCenter(coord);
                (Color topColor, Color sideColor, float elevation) = ClassifyPreviewTerrain(col, row);

                var centerTop = new Vector3(center2D.X, elevation, center2D.Y);

                for (int dirIndex = 0; dirIndex < 6; dirIndex++)
                {
                    Vector2 c0 = center2D + GetCornerOffset(dirIndex);
                    Vector2 c1 = center2D + GetCornerOffset((dirIndex + 1) % 6);

                    var v0Top = new Vector3(c0.X, elevation, c0.Y);
                    var v1Top = new Vector3(c1.X, elevation, c1.Y);

                    // Top hex face triangle
                    fills.Add(new VertexPositionColor(centerTop, topColor));
                    fills.Add(new VertexPositionColor(v0Top, topColor));
                    fills.Add(new VertexPositionColor(v1Top, topColor));

                    // Subtle 2.5D terrain skirt for elevated land hexes
                    if (elevation > 0.1f)
                    {
                        var v0Base = new Vector3(c0.X, 0.0f, c0.Y);
                        var v1Base = new Vector3(c1.X, 0.0f, c1.Y);
                        AddQuad(fills, v0Base, v1Base, v1Top, v0Top, sideColor);
                    }

                    // Crisp tactical hex grid outline
                    Color gridColor = new(34, 46, 58);
                    lines.Add(new VertexPositionColor(v0Top + new Vector3(0.0f, 0.15f, 0.0f), gridColor));
                    lines.Add(new VertexPositionColor(v1Top + new Vector3(0.0f, 0.15f, 0.0f), gridColor));
                }

                TileBorderState borderState = _borderGrid.GetTile(col, row);
                if (borderState.IsBorderTile)
                {
                    HexEdgeMask connections = _borderGrid.GetConnectionMask(coord);
                    if (borderState.IsCrossing)
                    {
                        AddBorderCrossingTile(fills, lines, center2D, elevation, connections);
                    }
                    else
                    {
                        AddTileOwnedBorderStructure(fills, lines, center2D, elevation, borderState.Kind, connections);
                    }
                }
            }
        }

        // Manual tile-by-tile imperial road corridor connecting two frontier settlements through the BorderCrossing at (10, 5)
        ReadOnlySpan<(int Col, int Row)> roadCorridor =
        [
            (5, 5),
            (6, 5),
            (7, 5),
            (8, 5),
            (9, 5),
            (10, 5),
            (11, 5),
            (12, 5),
            (13, 6),
        ];

        for (int i = 0; i < roadCorridor.Length - 1; i++)
        {
            (int cA, int rA) = roadCorridor[i];
            (int cB, int rB) = roadCorridor[i + 1];
            Vector2 pA = GetHexWorldCenter(HexCoord.FromOffset(cA, rA));
            Vector2 pB = GetHexWorldCenter(HexCoord.FromOffset(cB, rB));
            float hA = ClassifyPreviewTerrain(cA, rA).Elevation + 0.65f;
            float hB = ClassifyPreviewTerrain(cB, rB).Elevation + 0.65f;

            Color roadColor = new(216, 189, 128);
            lines.Add(new VertexPositionColor(new Vector3(pA.X, hA, pA.Y), roadColor));
            lines.Add(new VertexPositionColor(new Vector3(pB.X, hB, pB.Y), roadColor));
        }

        _fillVertices = [.. fills];
        _lineVertices = [.. lines];
    }

    private static void AddTileOwnedBorderStructure(
        List<VertexPositionColor> fills,
        List<VertexPositionColor> lines,
        Vector2 hexCenter,
        float baseElevation,
        BorderTileKind kind,
        HexEdgeMask connections)
    {
        (float halfWidth, float height, float hubRadius, Color topColor, Color sideColor, Color crestColor) = kind switch
        {
            BorderTileKind.Fence => (
                2.4f,
                3.8f,
                4.5f,
                new Color(196, 154, 96),
                new Color(132, 98, 56),
                new Color(238, 206, 152)),
            BorderTileKind.Wall => (
                4.2f,
                7.2f,
                6.8f,
                new Color(216, 94, 72),
                new Color(150, 56, 42),
                new Color(252, 204, 142)),
            _ => (
                5.6f,
                9.8f,
                9.2f,
                new Color(194, 68, 58),
                new Color(128, 38, 34),
                new Color(255, 224, 140)),
        };

        float yBottom = baseElevation + 0.15f;
        float yTop = baseElevation + height;

        AddHexPrism(fills, lines, hexCenter, hubRadius, yBottom, yTop, topColor, sideColor, crestColor);

        foreach (HexDirection direction in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(direction))
            {
                continue;
            }

            Vector2 edgeMidpoint = hexCenter + GetEdgeMidpointOffset(direction);
            AddWallSegment(
                fills,
                lines,
                hexCenter,
                edgeMidpoint,
                halfWidth,
                yBottom,
                yTop,
                topColor,
                sideColor,
                crestColor);
        }
    }

    private static void AddBorderCrossingTile(
        List<VertexPositionColor> fills,
        List<VertexPositionColor> lines,
        Vector2 hexCenter,
        float baseElevation,
        HexEdgeMask connections)
    {
        // Distinct checkpoint plaza pad seated directly on the hex tile
        Color plazaTop = new(62, 96, 128);
        Color plazaSide = new(38, 62, 86);
        Color plazaTrim = new(132, 214, 245);
        AddHexPrism(
            fills,
            lines,
            hexCenter,
            HexRadius * 0.56f,
            baseElevation + 0.15f,
            baseElevation + 0.55f,
            plazaTop,
            plazaSide,
            plazaTrim);

        // Connect adjacent border tiles smoothly up to the checkpoint plaza perimeter
        Color stubTop = new(196, 86, 68);
        Color stubSide = new(138, 48, 38);
        Color stubCrest = new(255, 210, 140);
        foreach (HexDirection direction in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(direction))
            {
                continue;
            }

            Vector2 edgeMidpoint = hexCenter + GetEdgeMidpointOffset(direction);
            Vector2 stubStart = Vector2.Lerp(hexCenter, edgeMidpoint, 0.45f);
            AddWallSegment(
                fills,
                lines,
                stubStart,
                edgeMidpoint,
                halfWidth: 4.2f,
                baseElevation + 0.15f,
                baseElevation + 7.2f,
                stubTop,
                stubSide,
                stubCrest);
        }

        // Twin gatehouse pylons flanking the East-West transit lane + overhead amber-gold gate bar
        Color pylonTop = new(244, 198, 72);
        Color pylonSide = new(46, 118, 158);
        Color pylonTrim = new(255, 242, 186);

        Vector2 northPylon = hexCenter + new Vector2(0.0f, -9.5f);
        Vector2 southPylon = hexCenter + new Vector2(0.0f, 9.5f);

        AddHexPrism(
            fills,
            lines,
            northPylon,
            radius: 4.6f,
            baseElevation + 0.55f,
            baseElevation + 11.8f,
            pylonTop,
            pylonSide,
            pylonTrim);
        AddHexPrism(
            fills,
            lines,
            southPylon,
            radius: 4.6f,
            baseElevation + 0.55f,
            baseElevation + 11.8f,
            pylonTop,
            pylonSide,
            pylonTrim);

        // Overhead checkpoint gate beam spanning the twin pylons above the road lane
        AddWallSegment(
            fills,
            lines,
            northPylon,
            southPylon,
            halfWidth: 2.0f,
            baseElevation + 9.2f,
            baseElevation + 11.2f,
            pylonTop,
            new Color(188, 138, 38),
            pylonTrim);
    }

    private static void AddHexPrism(
        List<VertexPositionColor> fills,
        List<VertexPositionColor> lines,
        Vector2 center,
        float radius,
        float yBottom,
        float yTop,
        Color topColor,
        Color sideColor,
        Color crestColor)
    {
        float scale = radius / HexRadius;
        var centerTop = new Vector3(center.X, yTop, center.Y);

        for (int i = 0; i < 6; i++)
        {
            Vector2 c0 = center + (GetCornerOffset(i) * scale);
            Vector2 c1 = center + (GetCornerOffset((i + 1) % 6) * scale);

            var v0Top = new Vector3(c0.X, yTop, c0.Y);
            var v1Top = new Vector3(c1.X, yTop, c1.Y);
            var v0Base = new Vector3(c0.X, yBottom, c0.Y);
            var v1Base = new Vector3(c1.X, yBottom, c1.Y);

            fills.Add(new VertexPositionColor(centerTop, topColor));
            fills.Add(new VertexPositionColor(v0Top, topColor));
            fills.Add(new VertexPositionColor(v1Top, topColor));

            AddQuad(fills, v0Base, v1Base, v1Top, v0Top, sideColor);

            lines.Add(new VertexPositionColor(v0Top + new Vector3(0.0f, 0.15f, 0.0f), crestColor));
            lines.Add(new VertexPositionColor(v1Top + new Vector3(0.0f, 0.15f, 0.0f), crestColor));
        }
    }

    private static void AddWallSegment(
        List<VertexPositionColor> fills,
        List<VertexPositionColor> lines,
        Vector2 start,
        Vector2 end,
        float halfWidth,
        float yBottom,
        float yTop,
        Color topColor,
        Color sideColor,
        Color crestColor)
    {
        Vector2 delta = end - start;
        if (delta.LengthSquared() <= 0.0001f)
        {
            return;
        }

        Vector2 axis = Vector2.Normalize(delta);
        Vector2 perp = new Vector2(-axis.Y, axis.X) * halfWidth;

        Vector2 sL = start + perp;
        Vector2 sR = start - perp;
        Vector2 eR = end - perp;
        Vector2 eL = end + perp;

        var sLTop = new Vector3(sL.X, yTop, sL.Y);
        var sRTop = new Vector3(sR.X, yTop, sR.Y);
        var eRTop = new Vector3(eR.X, yTop, eR.Y);
        var eLTop = new Vector3(eL.X, yTop, eL.Y);

        var sLBot = new Vector3(sL.X, yBottom, sL.Y);
        var sRBot = new Vector3(sR.X, yBottom, sR.Y);
        var eRBot = new Vector3(eR.X, yBottom, eR.Y);
        var eLBot = new Vector3(eL.X, yBottom, eL.Y);

        AddQuad(fills, sLTop, sRTop, eRTop, eLTop, topColor);
        AddQuad(fills, sLBot, eLBot, eLTop, sLTop, sideColor);
        AddQuad(fills, sRBot, eRBot, eRTop, sRTop, sideColor);
        AddQuad(fills, sLBot, sRBot, sRTop, sLTop, sideColor);
        AddQuad(fills, eLBot, eRBot, eRTop, eLTop, sideColor);

        lines.Add(new VertexPositionColor(new Vector3(start.X, yTop + 0.15f, start.Y), crestColor));
        lines.Add(new VertexPositionColor(new Vector3(end.X, yTop + 0.15f, end.Y), crestColor));
    }

    private static void AddQuad(
        List<VertexPositionColor> buffer,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Color color)
    {
        buffer.Add(new VertexPositionColor(v0, color));
        buffer.Add(new VertexPositionColor(v1, color));
        buffer.Add(new VertexPositionColor(v2, color));

        buffer.Add(new VertexPositionColor(v0, color));
        buffer.Add(new VertexPositionColor(v2, color));
        buffer.Add(new VertexPositionColor(v3, color));
    }

    private static (Color Top, Color Side, float Elevation) ClassifyPreviewTerrain(int col, int row)
    {
        bool isOceanMargin = row == 0 || row == PreviewRows - 1 || col <= 1 || col >= PreviewColumns - 2;
        if (isOceanMargin)
        {
            return (new Color(28, 66, 98), new Color(20, 48, 72), 0.0f);
        }

        int hash = ((col * 37) ^ (row * 53)) & 0x7;
        if ((col == 5 && row == 5) || (col == 13 && row == 6))
        {
            // Frontier settlement hexes
            return (new Color(188, 152, 92), new Color(128, 98, 54), 6.5f);
        }

        return hash switch
        {
            0 or 1 => (new Color(108, 116, 122), new Color(74, 80, 86), 11.0f), // Highlands
            2 or 3 => (new Color(54, 102, 68), new Color(36, 72, 48), 5.0f),    // Forest
            _ => (new Color(86, 126, 78), new Color(58, 88, 52), 3.5f),         // Plains
        };
    }

    private static Vector2 GetHexWorldCenter(HexCoord coord)
    {
        float x = HexRadius * Sqrt3 * (coord.Q + (0.5f * coord.R));
        float z = HexRadius * 1.5f * coord.R;
        return new Vector2(x, z);
    }

    private static Vector2 GetCornerOffset(int cornerIndex)
    {
        // Pointy-Top corners ordered clockwise starting at North apex (-90 deg) so edge i faces HexDirection i.
        float angleRadians = MathHelper.ToRadians(-90.0f + (60.0f * cornerIndex));
        return new Vector2(HexRadius * MathF.Cos(angleRadians), HexRadius * MathF.Sin(angleRadians));
    }

    private static Vector2 GetEdgeMidpointOffset(HexDirection direction)
    {
        int dirIndex = (int)direction;
        return (GetCornerOffset(dirIndex) + GetCornerOffset((dirIndex + 1) % 6)) * 0.5f;
    }
}
