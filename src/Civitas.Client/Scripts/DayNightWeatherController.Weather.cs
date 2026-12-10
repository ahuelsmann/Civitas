using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class DayNightWeatherController
{
    private void UpdateAnimatedWeather(float dt, float nightFactor)
    {
        float t = (float)_elapsedSeconds;

        for (int i = 0; i < _rainVisuals.Count; i++)
        {
            RainCloudVisual rain = _rainVisuals[i];
            float bob = MathF.Sin((t * 1.45f) + rain.PhaseOffset) * 0.045f;
            Vector3 cloudPos = rain.CloudNode.Position;
            rain.CloudNode.Position = new Vector3(cloudPos.X, rain.BaseCloudY + bob, cloudPos.Z);

            float dropCycle = ((t * 1.65f) + (rain.PhaseOffset * 0.25f)) % 1.0f;
            Vector3 dropPos = rain.DropsNode.Position;
            rain.DropsNode.Position = new Vector3(dropPos.X, rain.BaseCloudY - 0.14f - (dropCycle * 0.42f), dropPos.Z);
        }

        int flashLightIndex = 0;
        for (int i = 0; i < _stormFlashPool.Count; i++)
        {
            _stormFlashPool[i].Visible = false;
        }

        for (int i = 0; i < _stormVisuals.Count; i++)
        {
            StormCloudVisual storm = _stormVisuals[i];
            float bob = MathF.Sin((t * 1.85f) + storm.PhaseOffset) * 0.05f;
            Vector3 cloudPos = storm.CloudNode.Position;
            storm.CloudNode.Position = new Vector3(cloudPos.X, storm.BaseCloudY + bob, cloudPos.Z);

            // Periodic crisp double-flicker lightning flash (~every 3.4s per storm cloud).
            float cycle = ((t * 0.30f) + (storm.PhaseOffset * 0.17f)) % 1.0f;
            bool isFlashing = cycle < 0.032f || (cycle >= 0.052f && cycle < 0.078f);
            storm.BoltNode.Visible = isFlashing;
            storm.CloudNode.SetInstanceShaderParameter("lightning_boost", isFlashing ? 0.36f : 0.0f);
            if (isFlashing && flashLightIndex < _stormFlashPool.Count)
            {
                OmniLight3D flashLight = _stormFlashPool[flashLightIndex++];
                flashLight.Position = storm.BoltWorldPosition + new Vector3(0.0f, 0.48f, 0.0f);
                flashLight.LightEnergy = 2.4f + (nightFactor * 1.9f);
                flashLight.Visible = true;
            }
        }

        _rainCloudMaterial.SetShaderParameter("night_dim", nightFactor);
        _stormCloudMaterial.SetShaderParameter("night_dim", nightFactor);
        _blizzardCloudMaterial.SetShaderParameter("night_dim", nightFactor * 0.72f);

        for (int i = 0; i < _tornadoVisuals.Count; i++)
        {
            TornadoVisual tornado = _tornadoVisuals[i];
            tornado.FunnelNode.RotateY(dt * 5.6f);
            tornado.DebrisNode.RotateY(-dt * 8.4f);
            float swayX = MathF.Sin((t * 2.7f) + tornado.PhaseOffset) * 0.05f;
            float swayZ = MathF.Cos((t * 2.3f) + tornado.PhaseOffset) * 0.05f;
            tornado.FunnelNode.Rotation = new Vector3(swayX, tornado.FunnelNode.Rotation.Y, swayZ);
            tornado.FunnelNode.Position = new Vector3(
                tornado.FunnelNode.Position.X,
                tornado.BaseY + (MathF.Sin((t * 3.1f) + tornado.PhaseOffset) * 0.02f),
                tornado.FunnelNode.Position.Z);
        }

        for (int i = 0; i < _blizzardVisuals.Count; i++)
        {
            BlizzardVisual blizzard = _blizzardVisuals[i];
            blizzard.HazeNode.RotateY(dt * 0.65f);
            float gustY = MathF.Sin((t * 1.9f) + blizzard.PhaseOffset) * 0.03f;
            blizzard.HazeNode.Position = new Vector3(blizzard.BaseX, blizzard.BaseY + gustY, blizzard.HazeNode.Position.Z);

            // Slanted blowing snow sweeps laterally and downward continuously.
            float snowCycle = ((t * 1.35f) + (blizzard.PhaseOffset * 0.30f)) % 1.0f;
            float slantX = (snowCycle - 0.5f) * 0.34f;
            float dropY = -0.26f * snowCycle;
            blizzard.SnowNode.Position = new Vector3(
                blizzard.BaseX + slantX,
                blizzard.BaseY + 0.32f + dropY,
                blizzard.SnowNode.Position.Z);
            blizzard.SnowNode.RotateY(dt * 1.25f);
        }
    }

    private void RefreshPlanetWeather(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver)
    {
        _rainVisuals.Clear();
        _stormVisuals.Clear();
        _tornadoVisuals.Clear();
        _blizzardVisuals.Clear();
        _stormFlashPool.Clear();
        ClearChildren(_planetWeather3DRoot);
        ClearChildren(_planetWeather2DRoot);

        if (_planetWeather3DRoot is null ||
            _planetWeather2DRoot is null ||
            !session.BodyKind.SupportsWeather())
        {
            return;
        }

        IReadOnlyList<WeatherCell> activeCells = session.Weather.GetActiveCells();
        if (activeCells.Count == 0)
        {
            return;
        }

        for (int i = 0; i < MaxStormFlashLights; i++)
        {
            var flash = new OmniLight3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"StormLightningFlash_{i}"),
                LightColor = LightningFlashColor,
                LightEnergy = 0.0f,
                OmniRange = 3.6f,
                OmniAttenuation = 1.35f,
                ShadowEnabled = false,
                Visible = false,
            };
            _planetWeather3DRoot.AddChild(flash);
            _stormFlashPool.Add(flash);
        }

        for (int i = 0; i < activeCells.Count; i++)
        {
            WeatherCell cell = activeCells[i];
            if (visualVisibilityResolver(cell.Coord) != VisibilityState.Visible)
            {
                continue;
            }

            foreach (HexCoord visualCoord in wrapEnumerator(cell.Coord))
            {
                Vector3 tileTop = tileTopResolver(visualCoord);
                float phase = ComputeCoordPhase(cell.Coord.Q, cell.Coord.R);

                switch (cell.Kind)
                {
                    case WeatherKind.RainCloud:
                        {
                            float cloudY = tileTop.Y + 2.65f;
                            var cloudNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"RainCloud_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, cloudY, tileTop.Z),
                                Mesh = _rainCloudMesh,
                                MaterialOverride = _rainCloudMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            var dropsNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"RainDrops_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, cloudY - 0.16f, tileTop.Z),
                                Mesh = _rainDropsMesh,
                                MaterialOverride = _rainDropMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            _planetWeather3DRoot.AddChild(cloudNode);
                            _planetWeather3DRoot.AddChild(dropsNode);
                            _rainVisuals.Add(new RainCloudVisual
                            {
                                CloudNode = cloudNode,
                                DropsNode = dropsNode,
                                BaseCloudY = cloudY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                    case WeatherKind.StormCloud:
                        {
                            float cloudY = tileTop.Y + 2.85f;
                            var cloudNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"StormCloud_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, cloudY, tileTop.Z),
                                Mesh = _stormCloudMesh,
                                MaterialOverride = _stormCloudMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            var boltNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"StormLightning_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, tileTop.Y + 0.06f, tileTop.Z),
                                Mesh = _lightningBoltMesh,
                                MaterialOverride = _lightningBoltMaterial,
                                Visible = false,
                            };
                            _planetWeather3DRoot.AddChild(cloudNode);
                            _planetWeather3DRoot.AddChild(boltNode);
                            _stormVisuals.Add(new StormCloudVisual
                            {
                                CloudNode = cloudNode,
                                BoltNode = boltNode,
                                BoltWorldPosition = tileTop,
                                BaseCloudY = cloudY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                    case WeatherKind.Tornado:
                        {
                            float baseY = tileTop.Y + 0.04f;
                            var funnelNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"TornadoFunnel_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY, tileTop.Z),
                                Mesh = _tornadoFunnelMesh,
                                MaterialOverride = _tornadoFunnelMaterial,
                            };
                            var debrisNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"TornadoDebris_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY + 0.06f, tileTop.Z),
                                Mesh = _tornadoDebrisMesh,
                                MaterialOverride = _tornadoDebrisMaterial,
                            };
                            _planetWeather3DRoot.AddChild(funnelNode);
                            _planetWeather3DRoot.AddChild(debrisNode);
                            _tornadoVisuals.Add(new TornadoVisual
                            {
                                FunnelNode = funnelNode,
                                DebrisNode = debrisNode,
                                BaseY = baseY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                    case WeatherKind.Blizzard:
                        {
                            float baseY = tileTop.Y + 0.58f;
                            var hazeNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"BlizzardHaze_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY, tileTop.Z),
                                Mesh = _blizzardHazeMesh,
                                MaterialOverride = _blizzardCloudMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            var snowNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"BlizzardSnow_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY + 0.30f, tileTop.Z),
                                Mesh = _blizzardSnowMesh,
                                MaterialOverride = _blizzardSnowMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            _planetWeather3DRoot.AddChild(hazeNode);
                            _planetWeather3DRoot.AddChild(snowNode);
                            _blizzardVisuals.Add(new BlizzardVisual
                            {
                                HazeNode = hazeNode,
                                SnowNode = snowNode,
                                BaseX = tileTop.X,
                                BaseY = baseY,
                                PhaseOffset = phase,
                            });
                            break;
                        }
                }

                if (_weather2DTextures.TryGetValue(cell.Kind, out ImageTexture? tex))
                {
                    var sprite = new Sprite3D
                    {
                        Name = string.Create(CultureInfo.InvariantCulture, $"Weather2D_{cell.Kind}_{visualCoord.Q}_{visualCoord.R}"),
                        Position = new Vector3(tileTop.X + 0.36f, 0.72f, tileTop.Z - 0.36f),
                        Texture = tex,
                        PixelSize = 0.0046f,
                        Centered = true,
                        Axis = Vector3.Axis.Y,
                        Billboard = BaseMaterial3D.BillboardModeEnum.Disabled,
                        Shaded = false,
                        DoubleSided = true,
                        Transparent = true,
                        TextureFilter = BaseMaterial3D.TextureFilterEnum.LinearWithMipmapsAnisotropic,
                        RenderPriority = 11,
                    };
                    _planetWeather2DRoot.AddChild(sprite);
                }
            }
        }
    }

    private static ArrayMesh BuildRainCloudMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        // Smooth ellipsoid puffs driven by WeatherCloudShaderFactory FBM (zero faceted seams).
        Color coreTop = new(0.75f, 0.77f, 0.78f, 0.95f);
        Color coreLow = new(0.58f, 0.65f, 0.72f, 0.85f);
        Color wispTop = new(0.72f, 0.75f, 0.77f, 0.65f);
        Color wispLow = new(0.55f, 0.61f, 0.68f, 0.55f);

        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.52f, 0.25f, 0.42f), 2, coreTop, coreLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.32f, -0.02f, 0.10f), new Vector3(0.36f, 0.20f, 0.31f), 2, coreTop, coreLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.32f, 0.01f, -0.10f), new Vector3(0.38f, 0.21f, 0.33f), 2, coreTop, coreLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.06f, 0.03f, 0.26f), new Vector3(0.30f, 0.17f, 0.26f), 2, wispTop, wispLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.14f, 0.15f, -0.08f), new Vector3(0.32f, 0.18f, 0.28f), 2, wispTop, wispLow);
        return surf.Commit();
    }

    private static ArrayMesh BuildRainDropsMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        // Delicate crossed-quad translucent rain streaks visible from all camera angles & yaw 0.
        Color streakTop = new(0.58f, 0.68f, 0.76f, 0.48f);
        Color streakTip = new(0.48f, 0.60f, 0.70f, 0.08f);
        ReadOnlySpan<(float X, float Y, float Z)> drops =
        [
            (-0.30f, 0.00f, -0.12f), (-0.14f, -0.18f, 0.18f), (0.04f, -0.06f, -0.22f),
            (0.22f, -0.22f, 0.08f), (0.34f, -0.04f, -0.06f), (-0.20f, -0.28f, -0.02f),
            (0.14f, -0.32f, 0.22f), (-0.04f, -0.14f, 0.02f), (0.28f, -0.16f, -0.18f),
            (-0.10f, -0.04f, 0.10f), (0.18f, -0.10f, -0.10f), (-0.26f, -0.14f, 0.20f),
        ];

        const float hw = 0.007f;
        foreach ((float x, float y, float z) in drops)
        {
            var top = new Vector3(x + 0.015f, y + 0.11f, z);
            var bot = new Vector3(x - 0.015f, y - 0.11f, z);
            AddCrossedRainQuad(surf, top, bot, new Vector3(hw, 0.0f, 0.0f), streakTop, streakTip);
            AddCrossedRainQuad(surf, top, bot, new Vector3(0.0f, 0.0f, hw), streakTop, streakTip);
        }

        return surf.Commit();
    }

    private static void AddCrossedRainQuad(
        SurfaceTool surf,
        Vector3 top,
        Vector3 bot,
        Vector3 halfSpan,
        Color topCol,
        Color tipCol)
    {
        Vector3 tL = top - halfSpan;
        Vector3 tR = top + halfSpan;
        Vector3 bR = bot + halfSpan;
        Vector3 bL = bot - halfSpan;
        Vector3 n = halfSpan.X > 0.001f ? Vector3.Back : Vector3.Right;

        HexMeshBuilder.AddSmoothTriangle(surf, tL, tR, bR, n, n, n, topCol, topCol, tipCol);
        HexMeshBuilder.AddSmoothTriangle(surf, tL, bR, bL, n, n, n, topCol, tipCol, tipCol);
    }

    private static ArrayMesh BuildStormCloudMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color coreTop = new(0.62f, 0.68f, 0.76f, 0.96f);
        Color coreLow = new(0.36f, 0.42f, 0.50f, 0.88f);
        Color wispTop = new(0.56f, 0.62f, 0.70f, 0.70f);
        Color wispLow = new(0.32f, 0.38f, 0.46f, 0.60f);

        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.58f, 0.30f, 0.48f), 2, coreTop, coreLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.36f, -0.03f, 0.12f), new Vector3(0.40f, 0.24f, 0.36f), 2, coreTop, coreLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.36f, 0.01f, -0.12f), new Vector3(0.42f, 0.25f, 0.38f), 2, coreTop, coreLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.0f, 0.22f, 0.04f), new Vector3(0.38f, 0.24f, 0.34f), 2, wispTop, wispLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.14f, 0.04f, 0.28f), new Vector3(0.32f, 0.19f, 0.28f), 2, wispTop, wispLow);
        return surf.Commit();
    }

    private static ArrayMesh BuildLightningBoltMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color core = Color.FromHtml("#F0F9FF");
        Color edge = Color.FromHtml("#7DD3FC");
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(0.02f, 2.75f, 0.0f), new Vector3(-0.14f, 1.85f, 0.04f), 0.040f, 0.022f, core, edge);
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(-0.14f, 1.85f, 0.04f), new Vector3(0.11f, 0.96f, -0.02f), 0.036f, 0.020f, core, edge);
        HexMeshBuilder.AddRibbonSegment(surf, new Vector3(0.11f, 0.96f, -0.02f), new Vector3(-0.04f, 0.02f, 0.02f), 0.028f, 0.016f, core, edge);
        return surf.Commit();
    }

    private static ArrayMesh BuildTornadoFunnelMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        const float funnelAlpha = 0.78f;
        ReadOnlySpan<(float Y, float R, float Ox, float Oz, string TopHex, string SideHex)> tiers =
        [
            (0.00f, 0.07f, 0.00f, 0.00f, "#B6C0C6", "#A4B0BD"),
            (0.18f, 0.13f, 0.03f, -0.02f, "#A8B4C0", "#96A4B3"),
            (0.38f, 0.21f, -0.03f, 0.03f, "#A2AFBC", "#8392A2"),
            (0.60f, 0.32f, 0.02f, 0.02f, "#94A2B0", "#768696"),
            (0.84f, 0.46f, -0.02f, -0.02f, "#8392A2", "#6B7C8E"),
        ];

        for (int i = 0; i < tiers.Length; i++)
        {
            (float y, float r, float ox, float oz, string topHex, string sideHex) = tiers[i];
            float h = i == tiers.Length - 1 ? 0.16f : 0.24f;
            HexMeshBuilder.AddPrism(
                surf,
                new Vector3(ox, y, oz),
                r,
                h,
                sides: 7,
                Color.FromHtml(topHex) with { A = funnelAlpha },
                Color.FromHtml(sideHex) with { A = funnelAlpha });
        }

        // Swirling upper cloud collar (dusty silver-grey translucent)
        HexMeshBuilder.AddFacetedCloudSphere(
            surf,
            new Vector3(0.0f, 1.04f, 0.0f),
            new Vector3(0.52f, 0.16f, 0.48f),
            1,
            Color.FromHtml("#A4B0BD") with { A = funnelAlpha },
            Color.FromHtml("#768696") with { A = funnelAlpha });
        return surf.Commit();
    }

    private static ArrayMesh BuildTornadoDebrisMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color dustLight = Color.FromHtml("#BFA988");
        Color dustDark = Color.FromHtml("#8C7756");
        for (int i = 0; i < 8; i++)
        {
            float angle = MathF.Tau * i / 8.0f;
            float r = 0.24f + ((i & 1) * 0.12f);
            float y = 0.06f + ((i % 3) * 0.11f);
            HexMeshBuilder.AddBox(
                surf,
                new Vector3(MathF.Cos(angle) * r, y, MathF.Sin(angle) * r),
                new Vector3(0.055f, 0.045f, 0.055f),
                dustLight,
                dustDark);
        }

        return surf.Commit();
    }

    private static ArrayMesh BuildBlizzardHazeMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color topTint = new(0.86f, 0.93f, 0.98f, 0.72f);
        Color lowTint = new(0.68f, 0.80f, 0.90f, 0.58f);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.66f, 0.24f, 0.56f), 2, topTint, lowTint);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.32f, -0.02f, 0.16f), new Vector3(0.46f, 0.19f, 0.38f), 2, topTint, lowTint);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.32f, 0.02f, -0.14f), new Vector3(0.46f, 0.19f, 0.38f), 2, topTint, lowTint);
        return surf.Commit();
    }

    private static ArrayMesh BuildBlizzardSnowMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        Color flakeTop = new(0.92f, 0.96f, 1.00f, 0.82f);
        Color flakeTip = new(0.76f, 0.88f, 0.98f, 0.20f);
        ReadOnlySpan<(float X, float Y, float Z)> flakes =
        [
            (-0.34f, 0.12f, -0.18f), (-0.18f, -0.08f, 0.20f), (0.04f, 0.18f, -0.26f),
            (0.22f, -0.14f, 0.12f), (0.36f, 0.08f, -0.08f), (-0.26f, -0.22f, 0.04f),
            (0.14f, -0.24f, 0.24f), (-0.04f, 0.02f, 0.02f), (0.30f, 0.14f, -0.20f),
            (-0.12f, 0.22f, 0.12f), (0.18f, -0.02f, -0.12f), (-0.30f, 0.02f, 0.22f),
            (0.08f, 0.28f, 0.18f), (-0.22f, 0.16f, -0.06f), (0.26f, -0.18f, -0.22f),
        ];

        const float hw = 0.011f;
        foreach ((float x, float y, float z) in flakes)
        {
            // Slanted wind-driven snow streaks & flakes.
            var top = new Vector3(x + 0.055f, y + 0.065f, z);
            var bot = new Vector3(x - 0.055f, y - 0.065f, z);
            AddCrossedRainQuad(surf, top, bot, new Vector3(hw, 0.0f, 0.0f), flakeTop, flakeTip);
            AddCrossedRainQuad(surf, top, bot, new Vector3(0.0f, 0.0f, hw), flakeTop, flakeTip);
        }

        return surf.Commit();
    }

    private static ImageTexture CreateWeatherIconTexture(WeatherKind kind)
    {
        const int size = 128;
        using var image = Image.CreateEmpty(size, size, useMipmaps: true, Image.Format.Rgba8);
        image.Fill(Colors.Transparent);

        Color ringBg = new(0.03f, 0.09f, 0.16f, 0.86f);
        Color ringBorder = kind switch
        {
            WeatherKind.RainCloud => Color.FromHtml("#38BDF8"),
            WeatherKind.StormCloud => Color.FromHtml("#FBBF24"),
            WeatherKind.Blizzard => Color.FromHtml("#7DD3FC"),
            _ => Color.FromHtml("#F87171"),
        };

        DrawFilledCircle(image, 64.0f, 64.0f, 56.0f, ringBg);
        DrawCircleRing(image, 64.0f, 64.0f, 52.0f, 57.0f, ringBorder);

        if (kind == WeatherKind.RainCloud)
        {
            Color cloud = Color.FromHtml("#93C5FD");
            DrawFilledCircle(image, 52.0f, 52.0f, 16.0f, cloud);
            DrawFilledCircle(image, 72.0f, 50.0f, 18.0f, cloud);
            DrawFilledCircle(image, 42.0f, 58.0f, 12.0f, cloud);
            DrawFilledCircle(image, 84.0f, 58.0f, 12.0f, cloud);
            DrawFilledRect(image, 42, 52, 84, 68, cloud);

            Color drop = Color.FromHtml("#38BDF8");
            DrawLineSegment(image, 46.0f, 76.0f, 41.0f, 92.0f, 3.2f, drop);
            DrawLineSegment(image, 64.0f, 76.0f, 59.0f, 92.0f, 3.2f, drop);
            DrawLineSegment(image, 82.0f, 76.0f, 77.0f, 92.0f, 3.2f, drop);
        }
        else if (kind == WeatherKind.StormCloud)
        {
            Color cloud = Color.FromHtml("#64748B");
            DrawFilledCircle(image, 52.0f, 48.0f, 16.0f, cloud);
            DrawFilledCircle(image, 72.0f, 46.0f, 18.0f, cloud);
            DrawFilledCircle(image, 42.0f, 55.0f, 12.0f, cloud);
            DrawFilledCircle(image, 84.0f, 55.0f, 12.0f, cloud);
            DrawFilledRect(image, 42, 48, 84, 64, cloud);

            Color bolt = Color.FromHtml("#FDE047");
            DrawLineSegment(image, 68.0f, 62.0f, 55.0f, 80.0f, 4.2f, bolt);
            DrawLineSegment(image, 55.0f, 80.0f, 70.0f, 80.0f, 4.0f, bolt);
            DrawLineSegment(image, 70.0f, 80.0f, 58.0f, 99.0f, 3.8f, bolt);
        }
        else if (kind == WeatherKind.Blizzard)
        {
            Color crystal = Color.FromHtml("#E0F2FE");
            DrawLineSegment(image, 64.0f, 34.0f, 64.0f, 94.0f, 3.6f, crystal);
            DrawLineSegment(image, 38.0f, 49.0f, 90.0f, 79.0f, 3.6f, crystal);
            DrawLineSegment(image, 90.0f, 49.0f, 38.0f, 79.0f, 3.6f, crystal);
            Color flake = Color.FromHtml("#7DD3FC");
            DrawFilledCircle(image, 42.0f, 38.0f, 4.0f, flake);
            DrawFilledCircle(image, 86.0f, 88.0f, 4.0f, flake);
        }
        else
        {
            Color funnel = Color.FromHtml("#E2E8F0");
            Color accent = Color.FromHtml("#38BDF8");
            DrawLineSegment(image, 34.0f, 40.0f, 94.0f, 40.0f, 5.0f, funnel);
            DrawLineSegment(image, 42.0f, 55.0f, 84.0f, 55.0f, 4.5f, accent);
            DrawLineSegment(image, 50.0f, 70.0f, 76.0f, 70.0f, 4.0f, funnel);
            DrawLineSegment(image, 56.0f, 84.0f, 70.0f, 84.0f, 3.5f, accent);
            DrawLineSegment(image, 62.0f, 96.0f, 67.0f, 96.0f, 3.0f, funnel);
        }

        image.GenerateMipmaps();
        return ImageTexture.CreateFromImage(image);
    }

    private static void DrawFilledCircle(Image image, float cx, float cy, float radius, Color color)
    {
        float rSq = radius * radius;
        int minX = Math.Max(0, (int)MathF.Floor(cx - radius));
        int maxX = Math.Min(image.GetWidth() - 1, (int)MathF.Ceiling(cx + radius));
        int minY = Math.Max(0, (int)MathF.Floor(cy - radius));
        int maxY = Math.Min(image.GetHeight() - 1, (int)MathF.Ceiling(cy + radius));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                if ((dx * dx) + (dy * dy) <= rSq)
                {
                    image.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void DrawCircleRing(Image image, float cx, float cy, float innerR, float outerR, Color color)
    {
        float innerSq = innerR * innerR;
        float outerSq = outerR * outerR;
        int minX = Math.Max(0, (int)MathF.Floor(cx - outerR));
        int maxX = Math.Min(image.GetWidth() - 1, (int)MathF.Ceiling(cx + outerR));
        int minY = Math.Max(0, (int)MathF.Floor(cy - outerR));
        int maxY = Math.Min(image.GetHeight() - 1, (int)MathF.Ceiling(cy + outerR));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float dx = x - cx;
                float dy = y - cy;
                float dSq = (dx * dx) + (dy * dy);
                if (dSq >= innerSq && dSq <= outerSq)
                {
                    image.SetPixel(x, y, color);
                }
            }
        }
    }

    private static void DrawFilledRect(Image image, int x0, int y0, int x1, int y1, Color color)
    {
        int minX = Math.Clamp(x0, 0, image.GetWidth() - 1);
        int maxX = Math.Clamp(x1, 0, image.GetWidth() - 1);
        int minY = Math.Clamp(y0, 0, image.GetHeight() - 1);
        int maxY = Math.Clamp(y1, 0, image.GetHeight() - 1);
        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                image.SetPixel(x, y, color);
            }
        }
    }

    private static void DrawLineSegment(Image image, float x0, float y0, float x1, float y1, float halfWidth, Color color)
    {
        float dx = x1 - x0;
        float dy = y1 - y0;
        float lenSq = (dx * dx) + (dy * dy);
        if (lenSq < 0.0001f)
        {
            return;
        }

        float hwSq = halfWidth * halfWidth;
        int minX = Math.Max(0, (int)MathF.Floor(MathF.Min(x0, x1) - halfWidth));
        int maxX = Math.Min(image.GetWidth() - 1, (int)MathF.Ceiling(MathF.Max(x0, x1) + halfWidth));
        int minY = Math.Max(0, (int)MathF.Floor(MathF.Min(y0, y1) - halfWidth));
        int maxY = Math.Min(image.GetHeight() - 1, (int)MathF.Ceiling(MathF.Max(y0, y1) + halfWidth));

        for (int y = minY; y <= maxY; y++)
        {
            for (int x = minX; x <= maxX; x++)
            {
                float t = Math.Clamp((((x - x0) * dx) + ((y - y0) * dy)) / lenSq, 0.0f, 1.0f);
                float px = x0 + (t * dx);
                float py = y0 + (t * dy);
                float ddx = x - px;
                float ddy = y - py;
                if ((ddx * ddx) + (ddy * ddy) <= hwSq)
                {
                    image.SetPixel(x, y, color);
                }
            }
        }
    }

}
