using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddSpaceNebulaFogSurface(
        SurfaceTool nebulaSurface,
        HexMapDimensions dimensions,
        float radius,
        int apronMargin,
        float y,
        Func<int, int, VisibilityState> getVisibility)
    {
        ArgumentNullException.ThrowIfNull(nebulaSurface);
        ArgumentNullException.ThrowIfNull(dimensions);
        ArgumentNullException.ThrowIfNull(getVisibility);

        bool IsUnexplored(HexCoord coord)
        {
            (int c, int r) = coord.ToOffset();
            return !dimensions.IsOffsetInBounds(c, r) || getVisibility(c, r) == VisibilityState.Unexplored;
        }

        bool TouchesRevealed(HexCoord coord)
        {
            for (int d = 0; d < 6; d++)
            {
                if (!IsUnexplored(coord.Neighbor((HexDirection)d)))
                {
                    return true;
                }
            }

            return false;
        }

        Span<float> cornerAlpha = stackalloc float[6];
        Span<Vector3> corners = stackalloc Vector3[6];

        for (int row = -apronMargin; row < dimensions.Height + apronMargin; row++)
        {
            for (int col = -apronMargin; col < dimensions.Width + apronMargin; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                bool selfUnexplored = IsUnexplored(coord);
                bool selfTouchesRevealed = selfUnexplored && TouchesRevealed(coord);

                float centerAlpha = !selfUnexplored
                    ? 0.0f
                    : (selfTouchesRevealed ? 0.48f : 1.0f);

                for (int k = 0; k < 6; k++)
                {
                    HexCoord nPrev = coord.Neighbor((HexDirection)((k + 5) % 6));
                    HexCoord nNext = coord.Neighbor((HexDirection)k);

                    int unexploredTouching =
                        (selfUnexplored ? 1 : 0) +
                        (IsUnexplored(nPrev) ? 1 : 0) +
                        (IsUnexplored(nNext) ? 1 : 0);

                    if (unexploredTouching == 0)
                    {
                        cornerAlpha[k] = 0.0f;
                    }
                    else if (unexploredTouching < 3)
                    {
                        cornerAlpha[k] = unexploredTouching == 1 ? 0.14f : 0.28f;
                    }
                    else if (selfTouchesRevealed || TouchesRevealed(nPrev) || TouchesRevealed(nNext))
                    {
                        cornerAlpha[k] = 0.90f;
                    }
                    else
                    {
                        cornerAlpha[k] = 1.0f;
                    }
                }

                Vector3 center = HexGridLayout.GetHexCenter(coord, radius, y);
                for (int k = 0; k < 6; k++)
                {
                    Vector3 offset = HexGridLayout.GetCornerOffset(k, radius);
                    corners[k] = new Vector3(center.X + offset.X, y, center.Z + offset.Z);
                }

                for (int i = 0; i < 6; i++)
                {
                    int nextIdx = (i + 1) % 6;
                    float a0 = cornerAlpha[i];
                    float a1 = cornerAlpha[nextIdx];
                    if (centerAlpha <= 0.0f && a0 <= 0.0f && a1 <= 0.0f)
                    {
                        continue;
                    }

                    AddAlphaVertexTriangle(
                        nebulaSurface,
                        center,
                        corners[i],
                        corners[nextIdx],
                        centerAlpha,
                        a0,
                        a1);
                }
            }
        }
    }

    private static void AddAlphaVertexTriangle(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        float a0,
        float a1,
        float a2)
    {
        surface.SetNormal(Vector3.Up);
        surface.SetColor(new Color(1.0f, 1.0f, 1.0f, a0));
        surface.AddVertex(v0);

        surface.SetNormal(Vector3.Up);
        surface.SetColor(new Color(1.0f, 1.0f, 1.0f, a1));
        surface.AddVertex(v1);

        surface.SetNormal(Vector3.Up);
        surface.SetColor(new Color(1.0f, 1.0f, 1.0f, a2));
        surface.AddVertex(v2);
    }

    public static void AddStarfield(
        SurfaceTool surface,
        Vector3 minBounds,
        Vector3 maxBounds,
        float y,
        int starCount,
        int seed,
        bool galacticDustBand = false)
    {
        ArgumentNullException.ThrowIfNull(surface);

        uint state = unchecked((uint)seed) | 1u;
        float spanX = maxBounds.X - minBounds.X;
        float spanZ = maxBounds.Z - minBounds.Z;

        Color[] starPalette =
        [
            Color.FromHtml("#FFFFFF"),
            Color.FromHtml("#BAE6FD"),
            Color.FromHtml("#FEF08A"),
            Color.FromHtml("#A5C8FF"),
            Color.FromHtml("#FDBA74"),
            Color.FromHtml("#E0E7FF"),
        ];

        for (int i = 0; i < starCount; i++)
        {
            state = NextHash(state);
            float u = (state & 0xFFFF) / 65535.0f;
            state = NextHash(state);
            float v = (state & 0xFFFF) / 65535.0f;
            if (galacticDustBand && (i % 3 == 0))
            {
                // Concentrate a subtle luminous spiral dust-band diagonally across the sector
                v = Math.Clamp((u * 0.62f) + 0.19f + ((v - 0.5f) * 0.34f), 0.02f, 0.98f);
            }

            state = NextHash(state);
            float size = 0.052f + (((state & 0xFF) / 255.0f) * 0.088f);
            float brightness = 0.58f + ((((state >> 8) & 0xFF) / 255.0f) * 0.42f);
            float twinklePhase = 0.08f + ((((state >> 24) & 0xFF) / 255.0f) * 0.90f);
            Color baseCol = starPalette[(state >> 16) % (uint)starPalette.Length];
            Color col = new(baseCol.R * brightness, baseCol.G * brightness, baseCol.B * brightness, twinklePhase);

            float sx = minBounds.X + (u * spanX);
            float sz = minBounds.Z + (v * spanZ);

            var nw = new Vector3(sx - size, y, sz - size);
            var ne = new Vector3(sx + size, y, sz - size);
            var se = new Vector3(sx + size, y, sz + size);
            var sw = new Vector3(sx - size, y, sz + size);
            AddUvQuad(
                surface,
                nw,
                ne,
                se,
                sw,
                new Vector2(-1.0f, -1.0f),
                new Vector2(1.0f, -1.0f),
                new Vector2(1.0f, 1.0f),
                new Vector2(-1.0f, 1.0f),
                col);

            // Occasional 4-point hero sparkle cross for brightest stars
            if (brightness > 0.90f && (i % 17 == 0))
            {
                float arm = size * 2.4f;
                float thin = size * 0.36f;
                Color sparkle = baseCol with { A = twinklePhase };
                AddUvQuad(
                    surface,
                    new(sx, y, sz - arm),
                    new(sx + thin, y, sz),
                    new(sx, y, sz + arm),
                    new(sx - thin, y, sz),
                    new Vector2(0.0f, -1.0f),
                    new Vector2(0.38f, 0.0f),
                    new Vector2(0.0f, 1.0f),
                    new Vector2(-0.38f, 0.0f),
                    sparkle);
                AddUvQuad(
                    surface,
                    new(sx - arm, y, sz),
                    new(sx, y, sz - thin),
                    new(sx + arm, y, sz),
                    new(sx, y, sz + thin),
                    new Vector2(-1.0f, 0.0f),
                    new Vector2(0.0f, -0.38f),
                    new Vector2(1.0f, 0.0f),
                    new Vector2(0.0f, 0.38f),
                    sparkle);
            }
        }
    }

    private static void AddUvQuad(
        SurfaceTool surface,
        Vector3 v0,
        Vector3 v1,
        Vector3 v2,
        Vector3 v3,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2,
        Vector2 uv3,
        Color color)
    {
        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv0);
        surface.SetColor(color);
        surface.AddVertex(v0);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv1);
        surface.SetColor(color);
        surface.AddVertex(v1);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv2);
        surface.SetColor(color);
        surface.AddVertex(v2);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv0);
        surface.SetColor(color);
        surface.AddVertex(v0);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv2);
        surface.SetColor(color);
        surface.AddVertex(v2);

        surface.SetNormal(Vector3.Up);
        surface.SetUV(uv3);
        surface.SetColor(color);
        surface.AddVertex(v3);
    }

    public static ArrayMesh CreateUvDiscMesh(float radius, int segments)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        for (int i = 0; i < segments; i++)
        {
            float a0 = MathF.Tau * i / segments;
            float a1 = MathF.Tau * ((i + 1) % segments) / segments;
            var uv0 = new Vector2(MathF.Cos(a0), MathF.Sin(a0));
            var uv1 = new Vector2(MathF.Cos(a1), MathF.Sin(a1));

            var v0 = Vector3.Zero;
            var v1 = new Vector3(uv0.X * radius, 0.0f, uv0.Y * radius);
            var v2 = new Vector3(uv1.X * radius, 0.0f, uv1.Y * radius);

            surface.SetNormal(Vector3.Up);
            surface.SetUV(Vector2.Zero);
            surface.AddVertex(v0);

            surface.SetNormal(Vector3.Up);
            surface.SetUV(uv1);
            surface.AddVertex(v2);

            surface.SetNormal(Vector3.Up);
            surface.SetUV(uv0);
            surface.AddVertex(v1);
        }

        return surface.Commit();
    }

    public static ArrayMesh CreateCenteredUvQuadMesh(
        Vector3 minBounds,
        Vector3 maxBounds,
        float y,
        Vector3 uvCenter,
        float uvRadius) =>
        CreateCenteredUvQuadMesh(minBounds, maxBounds, y, uvCenter, uvRadius, uvRadius);

    public static ArrayMesh CreateCenteredUvQuadMesh(
        Vector3 minBounds,
        Vector3 maxBounds,
        float y,
        Vector3 uvCenter,
        float uvRadiusX,
        float uvRadiusZ)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        float invRx = uvRadiusX > 0.001f ? 1.0f / uvRadiusX : 1.0f;
        float invRz = uvRadiusZ > 0.001f ? 1.0f / uvRadiusZ : 1.0f;
        Vector2 ToUv(float x, float z) => new((x - uvCenter.X) * invRx, (z - uvCenter.Z) * invRz);

        var v0 = new Vector3(minBounds.X, y, minBounds.Z);
        var v1 = new Vector3(maxBounds.X, y, minBounds.Z);
        var v2 = new Vector3(maxBounds.X, y, maxBounds.Z);
        var v3 = new Vector3(minBounds.X, y, maxBounds.Z);

        AddUvQuad(
            surface,
            v0,
            v1,
            v2,
            v3,
            ToUv(v0.X, v0.Z),
            ToUv(v1.X, v1.Z),
            ToUv(v2.X, v2.Z),
            ToUv(v3.X, v3.Z),
            Colors.White);

        return surface.Commit();
    }

    public static void AddHyperlaneRibbonSegment(
        SurfaceTool surface,
        Vector3 start,
        Vector3 end,
        float halfWidth,
        Color tintWithPhase,
        float phaseIndex)
    {
        ArgumentNullException.ThrowIfNull(surface);

        Vector3 delta = end - start;
        delta.Y = 0.0f;
        float len = delta.Length();
        if (len < 0.001f)
        {
            return;
        }

        Vector3 forward = delta / len;
        Vector3 right = new(-forward.Z, 0.0f, forward.X);

        Vector3 sL = start + (right * halfWidth);
        Vector3 sR = start - (right * halfWidth);
        Vector3 eR = end - (right * halfWidth);
        Vector3 eL = end + (right * halfWidth);

        float uStart = phaseIndex * 1.7f;
        float uEnd = uStart + len;

        AddUvQuad(
            surface,
            sR,
            eR,
            eL,
            sL,
            new Vector2(uStart, -1.0f),
            new Vector2(uEnd, -1.0f),
            new Vector2(uEnd, 1.0f),
            new Vector2(uStart, 1.0f),
            tintWithPhase);
    }

    public static void AddStarGlowQuad(
        SurfaceTool surface,
        Vector3 center,
        float halfSize,
        Color colorWithPhase)
    {
        ArgumentNullException.ThrowIfNull(surface);

        AddUvQuad(
            surface,
            new Vector3(center.X - halfSize, center.Y, center.Z - halfSize),
            new Vector3(center.X + halfSize, center.Y, center.Z - halfSize),
            new Vector3(center.X + halfSize, center.Y, center.Z + halfSize),
            new Vector3(center.X - halfSize, center.Y, center.Z + halfSize),
            new Vector2(-1.0f, -1.0f),
            new Vector2(1.0f, -1.0f),
            new Vector2(1.0f, 1.0f),
            new Vector2(-1.0f, 1.0f),
            colorWithPhase);
    }

    public static Node3D CreateGalaxyStarSystemNode(
        string name,
        Vector3 position,
        Color starAlbedo,
        float starEmissive,
        float radius,
        int seed)
    {
        var root = new Node3D { Name = name, Position = position };

        var starMat = new StandardMaterial3D
        {
            AlbedoColor = starAlbedo,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            EmissionEnabled = true,
            Emission = starAlbedo,
            EmissionEnergyMultiplier = starEmissive,
        };
        root.AddChild(new MeshInstance3D
        {
            Name = "StarCore",
            Mesh = new SphereMesh { Radius = radius, Height = radius * 2.0f, Rings = 14, RadialSegments = 20 },
            MaterialOverride = starMat,
        });

        uint h = unchecked((uint)seed);
        int planetCount = 1 + (int)(h & 1u);
        Color[] planetPalette =
        [
            Color.FromHtml("#38BDF8"),
            Color.FromHtml("#34D399"),
            Color.FromHtml("#FBBF24"),
            Color.FromHtml("#FB7185"),
            Color.FromHtml("#A78BFA"),
        ];

        float minOrbit = MathF.Max(0.46f, radius + 0.26f);
        for (int p = 0; p < planetCount; p++)
        {
            float orbitRadius = p == 0 ? minOrbit : minOrbit + 0.22f;
            float dotRadius = radius >= 0.80f ? (p == 0 ? 0.088f : 0.068f) : (p == 0 ? 0.068f : 0.052f);
            float startAngle = (((h >> (p * 8)) & 0xFF) / 255.0f) * MathF.Tau;
            Color pColor = planetPalette[(int)((h >> (p * 4 + 2)) % (uint)planetPalette.Length)];

            var pivot = new Node3D
            {
                Name = $"OrbitPivot_{p}",
                Rotation = new Vector3(0.0f, startAngle, 0.0f),
            };
            var planetMat = new StandardMaterial3D
            {
                AlbedoColor = pColor,
                Roughness = 0.45f,
                EmissionEnabled = true,
                Emission = pColor,
                EmissionEnergyMultiplier = 1.15f,
            };
            pivot.AddChild(new MeshInstance3D
            {
                Name = $"MiniPlanet_{p}",
                Position = new Vector3(orbitRadius, -0.06f, 0.0f),
                Mesh = new SphereMesh { Radius = dotRadius, Height = dotRadius * 2.0f, Rings = 8, RadialSegments = 12 },
                MaterialOverride = planetMat,
            });
            root.AddChild(pivot);
        }

        return root;
    }

    private static List<(Vector3 A, Vector3 B, Vector3 C)> BuildIcosphereTriangles(int subdivisions)
    {
        float t = (1.0f + MathF.Sqrt(5.0f)) * 0.5f;
        Vector3[] baseVerts =
        [
            new Vector3(-1, t, 0).Normalized(), new Vector3(1, t, 0).Normalized(),
            new Vector3(-1, -t, 0).Normalized(), new Vector3(1, -t, 0).Normalized(),
            new Vector3(0, -1, t).Normalized(), new Vector3(0, 1, t).Normalized(),
            new Vector3(0, -1, -t).Normalized(), new Vector3(0, 1, -t).Normalized(),
            new Vector3(t, 0, -1).Normalized(), new Vector3(t, 0, 1).Normalized(),
            new Vector3(-t, 0, -1).Normalized(), new Vector3(-t, 0, 1).Normalized(),
        ];

        var tris = new List<(Vector3 A, Vector3 B, Vector3 C)>
        {
            (baseVerts[0], baseVerts[11], baseVerts[5]),
            (baseVerts[0], baseVerts[5], baseVerts[1]),
            (baseVerts[0], baseVerts[1], baseVerts[7]),
            (baseVerts[0], baseVerts[7], baseVerts[10]),
            (baseVerts[0], baseVerts[10], baseVerts[11]),
            (baseVerts[1], baseVerts[5], baseVerts[9]),
            (baseVerts[5], baseVerts[11], baseVerts[4]),
            (baseVerts[11], baseVerts[10], baseVerts[2]),
            (baseVerts[10], baseVerts[7], baseVerts[6]),
            (baseVerts[7], baseVerts[1], baseVerts[8]),
            (baseVerts[3], baseVerts[9], baseVerts[4]),
            (baseVerts[3], baseVerts[4], baseVerts[2]),
            (baseVerts[3], baseVerts[2], baseVerts[6]),
            (baseVerts[3], baseVerts[6], baseVerts[8]),
            (baseVerts[3], baseVerts[8], baseVerts[9]),
            (baseVerts[4], baseVerts[9], baseVerts[5]),
            (baseVerts[2], baseVerts[4], baseVerts[11]),
            (baseVerts[6], baseVerts[2], baseVerts[10]),
            (baseVerts[8], baseVerts[6], baseVerts[7]),
            (baseVerts[9], baseVerts[8], baseVerts[1]),
        };

        for (int s = 0; s < subdivisions; s++)
        {
            var next = new List<(Vector3 A, Vector3 B, Vector3 C)>(tris.Count * 4);
            foreach ((Vector3 a, Vector3 b, Vector3 c) in tris)
            {
                Vector3 ab = (a + b).Normalized();
                Vector3 bc = (b + c).Normalized();
                Vector3 ca = (c + a).Normalized();
                next.Add((a, ab, ca));
                next.Add((b, bc, ab));
                next.Add((c, ca, bc));
                next.Add((ab, bc, ca));
            }

            tris = next;
        }

        return tris;
    }

}
