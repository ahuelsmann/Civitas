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
    private readonly HexEdgeMask[] _borderWalls = new HexEdgeMask[PreviewColumns * PreviewRows];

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

        IsMouseVisible = true;
        Window.AllowUserResizing = true;
    }

    protected override void Initialize()
    {
        BuildSampleFortifiedFrontier();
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

    private static int GetTileIndex(int col, int row) => (row * PreviewColumns) + col;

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

    private void BuildSampleFortifiedFrontier()
    {
        // Carve a tangible fortified state border down the middle of the preview continent using reciprocal HexEdgeMask walls.
        ReadOnlySpan<(int Col, int Row, HexDirection Edge)> frontierSegments =
        [
            (9, 3, HexDirection.East),
            (9, 4, HexDirection.SouthEast),
            (10, 5, HexDirection.East),
            (10, 5, HexDirection.SouthEast),
            (10, 6, HexDirection.East),
            (10, 7, HexDirection.NorthEast),
            (10, 7, HexDirection.East),
            (10, 8, HexDirection.East),
        ];

        foreach ((int col, int row, HexDirection edge) in frontierSegments)
        {
            HexCoord tile = HexCoord.FromOffset(col, row);
            if (!_previewDimensions.TryResolveNeighbor(tile, edge, out HexCoord neighbor))
            {
                continue;
            }

            (int nCol, int nRow) = neighbor.ToOffset();
            int tileIndex = GetTileIndex(col, row);
            int neighborIndex = GetTileIndex(nCol, nRow);
            (HexEdgeMask updatedTile, HexEdgeMask updatedNeighbor) = HexEdgeMask.WithSharedEdge(
                _borderWalls[tileIndex],
                _borderWalls[neighborIndex],
                edge);

            _borderWalls[tileIndex] = updatedTile;
            _borderWalls[neighborIndex] = updatedNeighbor;
        }
    }

    private void BuildPreviewGeometry()
    {
        var fills = new List<VertexPositionColor>(PreviewColumns * PreviewRows * 24);
        var lines = new List<VertexPositionColor>(PreviewColumns * PreviewRows * 16);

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

                    // Tangible hex-edge fortification wall (rendered once per canonical edge or slightly inset per side)
                    var direction = (HexDirection)dirIndex;
                    if (_borderWalls[GetTileIndex(col, row)].HasEdge(direction))
                    {
                        AddFortifiedBorderEdge(fills, lines, center2D, c0, c1, elevation);
                    }
                }
            }
        }

        // Manual tile-by-tile imperial road corridor connecting two frontier settlements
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
            float hA = ClassifyPreviewTerrain(cA, rA).Elevation + 0.6f;
            float hB = ClassifyPreviewTerrain(cB, rB).Elevation + 0.6f;

            Color roadColor = new(216, 189, 128);
            lines.Add(new VertexPositionColor(new Vector3(pA.X, hA, pA.Y), roadColor));
            lines.Add(new VertexPositionColor(new Vector3(pB.X, hB, pB.Y), roadColor));
        }

        _fillVertices = [.. fills];
        _lineVertices = [.. lines];
    }

    private static void AddFortifiedBorderEdge(
        List<VertexPositionColor> fills,
        List<VertexPositionColor> lines,
        Vector2 hexCenter,
        Vector2 c0,
        Vector2 c1,
        float baseElevation)
    {
        const float wallHeight = 9.5f;
        Vector2 inner0 = Vector2.Lerp(c0, hexCenter, 0.10f);
        Vector2 inner1 = Vector2.Lerp(c1, hexCenter, 0.10f);

        float yBottom = baseElevation + 0.2f;
        float yTop = baseElevation + wallHeight;

        var outerBottom0 = new Vector3(c0.X, yBottom, c0.Y);
        var outerBottom1 = new Vector3(c1.X, yBottom, c1.Y);
        var outerTop0 = new Vector3(c0.X, yTop, c0.Y);
        var outerTop1 = new Vector3(c1.X, yTop, c1.Y);
        var innerTop0 = new Vector3(inner0.X, yTop, inner0.Y);
        var innerTop1 = new Vector3(inner1.X, yTop, inner1.Y);

        Color wallTopColor = new(226, 98, 74);
        Color wallFaceColor = new(158, 56, 42);
        Color wallCrestLine = new(255, 210, 140);

        AddQuad(fills, innerTop0, innerTop1, outerTop1, outerTop0, wallTopColor);
        AddQuad(fills, outerBottom0, outerBottom1, outerTop1, outerTop0, wallFaceColor);

        lines.Add(new VertexPositionColor(outerTop0 + new Vector3(0.0f, 0.2f, 0.0f), wallCrestLine));
        lines.Add(new VertexPositionColor(outerTop1 + new Vector3(0.0f, 0.2f, 0.0f), wallCrestLine));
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
}
