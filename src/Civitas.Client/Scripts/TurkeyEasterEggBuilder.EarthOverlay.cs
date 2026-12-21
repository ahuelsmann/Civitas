using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class TurkeyEasterEggBuilder
{
    private const double TurkeyMinLonDeg = 26.2;
    private const double TurkeyMaxLonDeg = 44.8;
    private const double TurkeyMinLatDeg = 35.9;
    private const double TurkeyMaxLatDeg = 42.0;

    private const double TurkeyEmblemLonDeg = 33.8;
    private const double TurkeyEmblemLatDeg = 39.1;
    private const float TurkeyOverlayLiftY = 0.035f;

    private const int EarthOverlayGridCols = 96;
    private const int EarthOverlayGridRows = 48;
    private const int EarthTextureWidth = 512;
    private const int EarthTextureHeight = 256;

    // Modern Turkey polygon in real-world geographic (lon, lat) coordinates (26.2E..44.8E, 35.9N..42.0N).
    private static readonly (double LonDeg, double LatDeg)[] TurkeyOutlineLonLat =
    [
        (26.2, 41.7), // NW Eastern Thrace (Edirne)
        (29.1, 41.2), // Istanbul / Bosporus
        (35.1, 42.0), // Sinop (Black Sea cape)
        (40.5, 41.1), // Trabzon / Rize
        (43.4, 41.5), // Ardahan (NE border)
        (44.8, 39.7), // Mount Ararat / Igdir (E tip)
        (44.3, 37.2), // Hakkari (SE border)
        (39.8, 36.8), // Mardin / Sanliurfa
        (37.4, 36.8), // Gaziantep
        (36.1, 35.9), // Hatay (S tip)
        (34.6, 36.6), // Adana / Mersin
        (30.8, 36.4), // Antalya Gulf / Anamur
        (27.4, 36.8), // Mugla / SW Aegean
        (26.8, 38.5), // Izmir / Aegean coast
        (26.3, 40.3), // Canakkale / Gallipoli
    ];

    private static void AttachEarthTurkey3DOverlay(
        Node3D terrain3DRoot,
        PlanetTurnSession session,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        int wrapMarginCols,
        float hexRadius)
    {
        HexMapDimensions dims = session.Dimensions;
        (float minX, float maxX, float minZ, float maxZ, Vector2[] worldPoly) = ComputeTurkeyWorldBounds(dims, hexRadius);

        ImageTexture turkeyTexture = CreateEarthTurkeyOverlayTexture(minX, maxX, minZ, maxZ, worldPoly, session, terrainField, hexRadius);
        ArrayMesh overlayMesh = BuildEarthTurkey3DMesh(
            minX,
            maxX,
            minZ,
            maxZ,
            worldPoly,
            session,
            terrainField,
            fallbackHeightResolver,
            hexRadius);

        if (overlayMesh.GetSurfaceCount() == 0)
        {
            return;
        }

        var material = new StandardMaterial3D
        {
            AlbedoTexture = turkeyTexture,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.PerPixel,
            CullMode = BaseMaterial3D.CullModeEnum.Back,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
            Roughness = 0.80f,
            Metallic = 0.0f,
            MetallicSpecular = 0.10f,
        };

        float colSpacing = MathF.Sqrt(3.0f) * hexRadius;
        float wrapPeriodX = dims.WrapsEastWest ? dims.Width * colSpacing : 0.0f;
        (double minPolyCol, _) = PlanetMapGenerator.ProjectEarthLonLatToOffset(TurkeyMinLonDeg, TurkeyMaxLatDeg, dims);
        (double maxPolyCol, _) = PlanetMapGenerator.ProjectEarthLonLatToOffset(TurkeyMaxLonDeg, TurkeyMinLatDeg, dims);

        foreach (int wrapShift in EnumerateWrapShifts(dims, (float)minPolyCol, (float)maxPolyCol, wrapMarginCols))
        {
            terrain3DRoot.AddChild(new MeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"TurkeyEarthOverlay3D_{wrapShift}"),
                Mesh = overlayMesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(wrapShift * wrapPeriodX, 0.0f, 0.0f),
            });
        }
    }

    private static void AttachEarthTurkey2DOverlay(
        Node3D decals2DRoot,
        PlanetTurnSession session,
        int wrapMarginCols,
        float hexRadius)
    {
        HexMapDimensions dims = session.Dimensions;
        (float minX, float maxX, float minZ, float maxZ, Vector2[] worldPoly) = ComputeTurkeyWorldBounds(dims, hexRadius);
        ImageTexture turkeyTexture = CreateEarthTurkeyOverlayTexture(minX, maxX, minZ, maxZ, worldPoly, session, terrainField: null, hexRadius);

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        const float y2D = 0.049f;

        AddTexturedQuad(
            surface,
            new Vector3(minX, y2D, minZ),
            new Vector3(maxX, y2D, minZ),
            new Vector3(maxX, y2D, maxZ),
            new Vector3(minX, y2D, maxZ),
            new Vector2(0.0f, 0.0f),
            new Vector2(1.0f, 0.0f),
            new Vector2(1.0f, 1.0f),
            new Vector2(0.0f, 1.0f),
            Vector3.Up);

        ArrayMesh mesh = surface.Commit();
        var material = new StandardMaterial3D
        {
            AlbedoTexture = turkeyTexture,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };

        float colSpacing = MathF.Sqrt(3.0f) * hexRadius;
        float wrapPeriodX = dims.WrapsEastWest ? dims.Width * colSpacing : 0.0f;
        (double minPolyCol, _) = PlanetMapGenerator.ProjectEarthLonLatToOffset(TurkeyMinLonDeg, TurkeyMaxLatDeg, dims);
        (double maxPolyCol, _) = PlanetMapGenerator.ProjectEarthLonLatToOffset(TurkeyMaxLonDeg, TurkeyMinLatDeg, dims);

        foreach (int wrapShift in EnumerateWrapShifts(dims, (float)minPolyCol, (float)maxPolyCol, wrapMarginCols))
        {
            decals2DRoot.AddChild(new MeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"TurkeyEarthOverlay2D_{wrapShift}"),
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(wrapShift * wrapPeriodX, 0.0f, 0.0f),
            });
        }
    }

    private static (float MinX, float MaxX, float MinZ, float MaxZ, Vector2[] WorldPolygon) ComputeTurkeyWorldBounds(
        HexMapDimensions dims,
        float hexRadius)
    {
        float colSpacing = MathF.Sqrt(3.0f) * hexRadius;
        float rowSpacing = 1.5f * hexRadius;

        var worldPoly = new Vector2[TurkeyOutlineLonLat.Length];
        float minX = float.MaxValue;
        float maxX = float.MinValue;
        float minZ = float.MaxValue;
        float maxZ = float.MinValue;

        for (int i = 0; i < TurkeyOutlineLonLat.Length; i++)
        {
            (double col, double row) = PlanetMapGenerator.ProjectEarthLonLatToOffset(
                TurkeyOutlineLonLat[i].LonDeg,
                TurkeyOutlineLonLat[i].LatDeg,
                dims);
            float wx = (float)col * colSpacing;
            float wz = (float)row * rowSpacing;
            worldPoly[i] = new Vector2(wx, wz);

            minX = MathF.Min(minX, wx);
            maxX = MathF.Max(maxX, wx);
            minZ = MathF.Min(minZ, wz);
            maxZ = MathF.Max(maxZ, wz);
        }

        const float padding = 0.65f;
        return (minX - padding, maxX + padding, minZ - padding, maxZ + padding, worldPoly);
    }

    private static ArrayMesh BuildEarthTurkey3DMesh(
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        Vector2[] worldPoly,
        PlanetTurnSession session,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        float hexRadius)
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        const int nx = EarthOverlayGridCols;
        const int nz = EarthOverlayGridRows;
        var positions = new Vector3[(nx + 1) * (nz + 1)];
        var normals = new Vector3[(nx + 1) * (nz + 1)];
        var uvs = new Vector2[(nx + 1) * (nz + 1)];
        var activeVert = new bool[(nx + 1) * (nz + 1)];

        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;

        for (int iz = 0; iz <= nz; iz++)
        {
            float v = iz / (float)nz;
            float wz = minZ + (v * spanZ);
            for (int ix = 0; ix <= nx; ix++)
            {
                float u = ix / (float)nx;
                float wx = minX + (u * spanX);
                int idx = (iz * (nx + 1)) + ix;

                float polyDist = ComputePolygonSignedDistance(new Vector2(wx, wz), worldPoly);
                bool nearPoly = polyDist <= 0.45f;
                bool nearDryLand;
                float h;
                Vector3 normal;

                if (terrainField is not null)
                {
                    float bedY = terrainField.SampleTerrainBedHeight(wx, wz);
                    nearDryLand = bedY > ContinuousTerrainField.WaterLevel - 0.14f;
                    h = terrainField.SampleSurfaceHeight(wx, wz) + TurkeyOverlayLiftY;
                    normal = SampleContinuousNormal(terrainField, wx, wz);
                }
                else
                {
                    HexCoord hex = HexGridLayout.WorldToHex(new Vector3(wx, 0.0f, wz), hexRadius);
                    (int hexCol, int hexRow) = hex.ToOffset();
                    TerrainKind terrain = session.Dimensions.IsRowInBounds(hexRow) &&
                        (session.Dimensions.WrapsEastWest || session.Dimensions.IsOffsetInBounds(hexCol, hexRow))
                        ? session.GetTerrain(hex)
                        : TerrainKind.Plains;
                    nearDryLand = !terrain.IsWaterTerrain();
                    h = fallbackHeightResolver(terrain) + TurkeyOverlayLiftY;
                    normal = Vector3.Up;
                }

                activeVert[idx] = nearPoly && nearDryLand;
                positions[idx] = new Vector3(wx, h, wz);
                normals[idx] = normal;
                uvs[idx] = new Vector2(u, v);
            }
        }

        for (int iz = 0; iz < nz; iz++)
        {
            for (int ix = 0; ix < nx; ix++)
            {
                int i00 = (iz * (nx + 1)) + ix;
                int i10 = i00 + 1;
                int i01 = i00 + (nx + 1);
                int i11 = i01 + 1;

                if (!activeVert[i00] && !activeVert[i10] && !activeVert[i01] && !activeVert[i11])
                {
                    continue;
                }

                AddOverlayTriangle(surface, positions[i00], positions[i10], positions[i11], normals[i00], normals[i10], normals[i11], uvs[i00], uvs[i10], uvs[i11]);
                AddOverlayTriangle(surface, positions[i00], positions[i11], positions[i01], normals[i00], normals[i11], normals[i01], uvs[i00], uvs[i11], uvs[i01]);
            }
        }

        return surface.Commit();
    }

    private static void AddOverlayTriangle(
        SurfaceTool surface,
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        Vector3 n0,
        Vector3 n1,
        Vector3 n2,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2)
    {
        surface.SetNormal(n0);
        surface.SetUV(uv0);
        surface.AddVertex(p0);
        surface.SetNormal(n1);
        surface.SetUV(uv1);
        surface.AddVertex(p1);
        surface.SetNormal(n2);
        surface.SetUV(uv2);
        surface.AddVertex(p2);
    }

    private static Vector3 SampleContinuousNormal(ContinuousTerrainField field, float wx, float wz)
    {
        const float eps = 0.16f;
        float hL = field.SampleSurfaceHeight(wx - eps, wz);
        float hR = field.SampleSurfaceHeight(wx + eps, wz);
        float hD = field.SampleSurfaceHeight(wx, wz - eps);
        float hU = field.SampleSurfaceHeight(wx, wz + eps);
        return new Vector3(-(hR - hL) / (2.0f * eps), 1.0f, -(hU - hD) / (2.0f * eps)).Normalized();
    }

    private static ImageTexture CreateEarthTurkeyOverlayTexture(
        float minX,
        float maxX,
        float minZ,
        float maxZ,
        Vector2[] worldPoly,
        PlanetTurnSession session,
        ContinuousTerrainField? terrainField,
        float hexRadius)
    {
        const int width = EarthTextureWidth;
        const int height = EarthTextureHeight;
        byte[] rgba = new byte[width * height * 4];

        HexMapDimensions dims = session.Dimensions;
        float spanX = maxX - minX;
        float spanZ = maxZ - minZ;
        float colSpacing = MathF.Sqrt(3.0f) * hexRadius;
        float rowSpacing = 1.5f * hexRadius;
        (double emblemCol, double emblemRow) = PlanetMapGenerator.ProjectEarthLonLatToOffset(
            TurkeyEmblemLonDeg,
            TurkeyEmblemLatDeg,
            dims);
        float emblemCenterX = (float)emblemCol * colSpacing;
        float emblemCenterZ = (float)emblemRow * rowSpacing;
        float polySpanX = MathF.Max(1.0f, spanX - 1.30f);
        float emblemScaleG = polySpanX * 0.29f;

        for (int py = 0; py < height; py++)
        {
            float wz = minZ + (((py + 0.5f) / height) * spanZ);
            for (int px = 0; px < width; px++)
            {
                float wx = minX + (((px + 0.5f) / width) * spanX);
                float polyDist = ComputePolygonSignedDistance(new Vector2(wx, wz), worldPoly);
                float polyMask = SmoothStep(0.14f, -0.05f, polyDist);
                int idx = ((py * width) + px) * 4;

                // Pre-fill crimson RGB on alpha=0 texels so bilinear filtering never bleeds dark fringes.
                if (polyMask <= 0.002f)
                {
                    WriteTransparentCrimson(rgba, idx);
                    continue;
                }

                float landMask;
                if (terrainField is not null)
                {
                    landMask = SmoothStep(ContinuousTerrainField.WaterLevel - 0.004f, ContinuousTerrainField.WaterLevel + 0.020f, terrainField.SampleTerrainBedHeight(wx, wz));
                }
                else
                {
                    HexCoord hex = HexGridLayout.WorldToHex(new Vector3(wx, 0.0f, wz), hexRadius);
                    (int hexCol, int hexRow) = hex.ToOffset();
                    bool inBounds = dims.IsRowInBounds(hexRow) && (dims.WrapsEastWest || dims.IsOffsetInBounds(hexCol, hexRow));
                    landMask = inBounds && !session.GetTerrain(hex).IsWaterTerrain() ? 1.0f : 0.0f;
                }

                float coverage = polyMask * landMask;
                if (coverage <= 0.002f)
                {
                    WriteTransparentCrimson(rgba, idx);
                    continue;
                }

                float borderFactor = SmoothStep(-0.18f, -0.02f, polyDist);
                float emblemAlpha = SampleTurkishCrescentAndStar(wx - emblemCenterX, wz - emblemCenterZ, emblemScaleG);

                Color baseRed = TurkishFlagCrimson.Lerp(TurkishFlagBorderCrimson, borderFactor * 0.45f);
                rgba[idx] = ToByte(Mathf.Lerp(baseRed.R, 1.0f, emblemAlpha));
                rgba[idx + 1] = ToByte(Mathf.Lerp(baseRed.G, 1.0f, emblemAlpha));
                rgba[idx + 2] = ToByte(Mathf.Lerp(baseRed.B, 1.0f, emblemAlpha));
                rgba[idx + 3] = ToByte(Mathf.Lerp(0.81f, 0.97f, emblemAlpha) * coverage);
            }
        }

        using Image image = Image.CreateFromData(width, height, useMipmaps: false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static void WriteTransparentCrimson(byte[] rgba, int idx)
    {
        rgba[idx] = ToByte(TurkishFlagBorderCrimson.R);
        rgba[idx + 1] = ToByte(TurkishFlagBorderCrimson.G);
        rgba[idx + 2] = ToByte(TurkishFlagBorderCrimson.B);
        rgba[idx + 3] = 0;
    }
}
