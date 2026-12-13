using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class TurkeyEasterEggBuilder
{
    private const int MarsFlagTextureWidth = 256;
    private const int MarsFlagTextureHeight = 160;
    private const int FlagClothGridCols = 16;
    private const int FlagClothGridRows = 10;

    private const string WavingFlagShaderSource = """
        shader_type spatial;
        render_mode cull_disabled, specular_schlick_ggx;

        uniform sampler2D flag_tex : source_color, filter_linear_mipmap_anisotropic, repeat_disable;
        uniform float wind_speed = 3.2;
        uniform float wave_amp = 0.085;

        vec3 eval_cloth_displacement(vec2 uv, float t)
        {
            float pin = smoothstep(0.0, 0.16, uv.x);
            float flutter = pow(max(uv.x, 0.0), 1.35);
            float phase1 = uv.x * 7.5 - t * wind_speed + uv.y * 1.4;
            float phase2 = uv.x * 13.0 - t * (wind_speed * 1.55) - uv.y * 2.1;

            float wave_z = (sin(phase1) * 0.72 + sin(phase2) * 0.28) * wave_amp * flutter * pin;
            float droop_y = (-0.026 + cos(phase1 * 0.85) * 0.012) * flutter * pin;
            float pull_x = -0.022 * abs(sin(phase1)) * flutter * pin;
            return vec3(pull_x, droop_y, wave_z);
        }

        void vertex()
        {
            float t = mod(TIME, 3600.0);
            const float eps = 0.01;
            vec3 d0 = eval_cloth_displacement(UV, t);
            vec3 dx = eval_cloth_displacement(UV + vec2(eps, 0.0), t) - d0 + vec3(0.88 * eps, 0.0, 0.0);
            vec3 dy = eval_cloth_displacement(UV - vec2(0.0, eps), t) - d0 + vec3(0.0, 0.55 * eps, 0.0);

            VERTEX += d0;
            NORMAL = normalize(cross(dx, dy));
        }

        void fragment()
        {
            vec4 tex = texture(flag_tex, UV);
            ALBEDO = tex.rgb;
            ROUGHNESS = 0.78;
            SPECULAR = 0.12;
            METALLIC = 0.0;
            EMISSION = tex.rgb * 0.04;
        }
        """;

    public static HexCoord? FindMarsFlagpoleCoord(PlanetTurnSession session, PlanetMap planetMap)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);

        HexMapDimensions dims = session.Dimensions;
        HexCoord settlerCoord = planetMap.StartingSettlerCoord;

        ReadOnlySpan<HexDirection> preferredDirs =
        [
            HexDirection.East,
            HexDirection.NorthEast,
            HexDirection.SouthEast,
            HexDirection.NorthWest,
            HexDirection.SouthWest,
            HexDirection.West,
        ];

        HexCoord? hillsFallback = null;
        foreach (HexDirection dir in preferredDirs)
        {
            if (!dims.TryResolveNeighbor(settlerCoord, dir, out HexCoord neighbor))
            {
                continue;
            }

            if (!IsEligibleFlagpoleTile(session, planetMap, neighbor, allowHills: false))
            {
                if (hillsFallback is null && IsEligibleFlagpoleTile(session, planetMap, neighbor, allowHills: true))
                {
                    hillsFallback = neighbor;
                }

                continue;
            }

            return neighbor;
        }

        if (hillsFallback.HasValue)
        {
            return hillsFallback.Value;
        }

        foreach (HexDirection dirA in preferredDirs)
        {
            if (!dims.TryResolveNeighbor(settlerCoord, dirA, out HexCoord mid))
            {
                continue;
            }

            foreach (HexDirection dirB in preferredDirs)
            {
                if (!dims.TryResolveNeighbor(mid, dirB, out HexCoord candidate) || candidate == settlerCoord)
                {
                    continue;
                }

                if (IsEligibleFlagpoleTile(session, planetMap, candidate, allowHills: true))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static bool IsEligibleFlagpoleTile(PlanetTurnSession session, PlanetMap planetMap, HexCoord coord, bool allowHills)
    {
        if (planetMap.SampleCrossingCoord == coord)
        {
            return false;
        }

        (int col, int row) = coord.ToOffset();
        int tileIndex = (row * session.Dimensions.Width) + col;
        if (session.Settlements.ContainsKey(tileIndex) || session.Sites.TryGetSiteAt(coord, out _))
        {
            return false;
        }

        TerrainKind terrain = session.GetTerrain(coord);
        if (!terrain.IsPassableByLandUnit() || terrain is TerrainKind.Mountain or TerrainKind.Volcano or TerrainKind.Glacier)
        {
            return false;
        }

        return allowHills || terrain != TerrainKind.Hills;
    }

    private static HexCoord? AttachMarsTurkeyFlagpole3D(
        Node3D propModelsRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        int wrapMarginCols,
        float hexRadius)
    {
        if (FindMarsFlagpoleCoord(session, planetMap) is not { } flagCoord)
        {
            return null;
        }

        (int canonCol, int canonRow) = flagCoord.ToOffset();
        TerrainKind flagTerrain = session.GetTerrain(canonCol, canonRow);

        ArrayMesh poleMesh = BuildMarsFlagpoleMesh();
        ArrayMesh clothMesh = BuildMarsFlagClothMesh();

        var poleMaterial = new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Metallic = 0.72f,
            Roughness = 0.34f,
            MetallicSpecular = 0.65f,
        };

        ImageTexture flagTexture = CreateTurkishNationalFlagTexture(MarsFlagTextureWidth, MarsFlagTextureHeight);
        var flagMaterial = new ShaderMaterial
        {
            Shader = new Shader { Code = WavingFlagShaderSource },
        };
        flagMaterial.SetShaderParameter("flag_tex", flagTexture);
        flagMaterial.SetShaderParameter("wind_speed", 3.2f);
        flagMaterial.SetShaderParameter("wave_amp", 0.085f);

        foreach (HexCoord visualCoord in EnumerateWrappedCoords(flagCoord, session.Dimensions, wrapMarginCols))
        {
            Vector3 center = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
            float groundY = terrainField is not null
                ? terrainField.SampleSurfaceHeight(center.X, center.Z)
                : fallbackHeightResolver(flagTerrain);

            var poleRoot = new Node3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"MarsTurkishFlagpole_{visualCoord.Q}_{visualCoord.R}"),
                Position = new Vector3(center.X, groundY, center.Z),
            };

            poleRoot.AddChild(new MeshInstance3D
            {
                Name = "FlagpoleMetal",
                Mesh = poleMesh,
                MaterialOverride = poleMaterial,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });

            poleRoot.AddChild(new MeshInstance3D
            {
                Name = "TurkishFlagCloth",
                Mesh = clothMesh,
                MaterialOverride = flagMaterial,
                ExtraCullMargin = 0.25f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });

            propModelsRoot.AddChild(poleRoot);
        }

        return flagCoord;
    }

    private static void AttachMarsTurkeyFlag2D(
        Node3D decals2DRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        int wrapMarginCols,
        float hexRadius,
        HexCoord? marsFlagCoordOverride)
    {
        if ((marsFlagCoordOverride ?? FindMarsFlagpoleCoord(session, planetMap)) is not { } flagCoord)
        {
            return;
        }
        ImageTexture flagTexture = CreateTurkishNationalFlagTexture(MarsFlagTextureWidth, MarsFlagTextureHeight);

        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);
        const float y2D = 0.056f;
        const float halfW = 0.36f;
        const float halfH = 0.225f;
        AddTexturedQuad(
            surface,
            new Vector3(-halfW, y2D, -halfH),
            new Vector3(halfW, y2D, -halfH),
            new Vector3(halfW, y2D, halfH),
            new Vector3(-halfW, y2D, halfH),
            new Vector2(0.0f, 0.0f),
            new Vector2(1.0f, 0.0f),
            new Vector2(1.0f, 1.0f),
            new Vector2(0.0f, 1.0f),
            Vector3.Up);

        ArrayMesh mesh = surface.Commit();
        var material = new StandardMaterial3D
        {
            AlbedoTexture = flagTexture,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
        };

        foreach (HexCoord visualCoord in EnumerateWrappedCoords(flagCoord, session.Dimensions, wrapMarginCols))
        {
            Vector3 center = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
            decals2DRoot.AddChild(new MeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"MarsTurkishFlag2D_{visualCoord.Q}_{visualCoord.R}"),
                Mesh = mesh,
                MaterialOverride = material,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                Position = new Vector3(center.X, 0.0f, center.Z),
            });
        }
    }

    private static ArrayMesh BuildMarsFlagpoleMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color basePadColor = Color.FromHtml("#4A525C");
        Color collarColor = Color.FromHtml("#8B95A3");
        Color poleColor = Color.FromHtml("#B8C2CE");
        Color ringColor = Color.FromHtml("#D1DAE4");
        Color finialColor = Color.FromHtml("#D8B24A");

        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, -0.04f, 0.0f), 0.24f, 0.21f, 0.09f, 12, basePadColor, basePadColor);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.05f, 0.0f), 0.13f, 0.06f, 0.07f, 12, collarColor, collarColor);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.12f, 0.0f), 0.034f, 0.023f, 1.46f, 10, poleColor, poleColor);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.92f, 0.0f), 0.042f, 0.042f, 0.03f, 10, ringColor, ringColor);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 1.48f, 0.0f), 0.040f, 0.040f, 0.03f, 10, ringColor, ringColor);
        AddOctaSphere(surface, new Vector3(0.0f, 1.62f, 0.0f), radius: 0.056f, latSteps: 6, lonSteps: 10, finialColor);

        return surface.Commit();
    }

    private static ArrayMesh BuildMarsFlagClothMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        const float xStart = 0.026f;
        const float flagWidth = 0.88f;
        const float yBottom = 0.94f;
        const float flagHeight = 0.55f;

        for (int iy = 0; iy < FlagClothGridRows; iy++)
        {
            float v0 = iy / (float)FlagClothGridRows;
            float v1 = (iy + 1) / (float)FlagClothGridRows;
            float y0 = yBottom + ((1.0f - v0) * flagHeight);
            float y1 = yBottom + ((1.0f - v1) * flagHeight);

            for (int ix = 0; ix < FlagClothGridCols; ix++)
            {
                float u0 = ix / (float)FlagClothGridCols;
                float u1 = (ix + 1) / (float)FlagClothGridCols;
                float x0 = xStart + (u0 * flagWidth);
                float x1 = xStart + (u1 * flagWidth);

                AddTexturedQuad(
                    surface,
                    new Vector3(x0, y0, 0.0f),
                    new Vector3(x1, y0, 0.0f),
                    new Vector3(x1, y1, 0.0f),
                    new Vector3(x0, y1, 0.0f),
                    new Vector2(u0, v0),
                    new Vector2(u1, v0),
                    new Vector2(u1, v1),
                    new Vector2(u0, v1),
                    new Vector3(0.0f, 0.0f, 1.0f));
            }
        }

        return surface.Commit();
    }

    private static ImageTexture CreateTurkishNationalFlagTexture(int width, int height)
    {
        byte[] rgba = new byte[width * height * 4];
        float g = height;
        float outerCx = 0.50f * g;
        float cy = 0.50f * g;

        for (int py = 0; py < height; py++)
        {
            for (int px = 0; px < width; px++)
            {
                int hits = 0;
                const int subSamples = 4;
                for (int sy = 0; sy < subSamples; sy++)
                {
                    float y = py + ((sy + 0.5f) / subSamples);
                    for (int sx = 0; sx < subSamples; sx++)
                    {
                        float x = px + ((sx + 0.5f) / subSamples);
                        if (IsInsideTurkishCrescentOrStar(x - outerCx, y - cy, g))
                        {
                            hits++;
                        }
                    }
                }

                float whiteAlpha = hits / (float)(subSamples * subSamples);
                int idx = ((py * width) + px) * 4;
                rgba[idx] = ToByte(Mathf.Lerp(TurkishFlagCrimson.R, 1.0f, whiteAlpha));
                rgba[idx + 1] = ToByte(Mathf.Lerp(TurkishFlagCrimson.G, 1.0f, whiteAlpha));
                rgba[idx + 2] = ToByte(Mathf.Lerp(TurkishFlagCrimson.B, 1.0f, whiteAlpha));
                rgba[idx + 3] = 255;
            }
        }

        using Image image = Image.CreateFromData(width, height, useMipmaps: false, Image.Format.Rgba8, rgba);
        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }
}
