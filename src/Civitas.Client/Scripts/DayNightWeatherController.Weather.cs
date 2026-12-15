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
    private static (float Dx, float Dz) ComputeCloudDriftOffset(float t, float phase, float radiusX, float radiusZ)
    {
        float dx = (MathF.Sin((t * 0.25f) + phase) * radiusX) + (MathF.Cos((t * 0.14f) + (phase * 1.6f)) * (radiusX * 0.34f));
        float dz = (MathF.Cos((t * 0.20f) + (phase * 0.85f)) * radiusZ) + (MathF.Sin((t * 0.12f) + (phase * 2.1f)) * (radiusZ * 0.32f));
        return (dx, dz);
    }

    private void UpdateAnimatedWeather(float dt, float nightFactor)
    {
        float t = (float)_elapsedSeconds;

        for (int i = 0; i < _rainVisuals.Count; i++)
        {
            RainCloudVisual rain = _rainVisuals[i];
            (float dx, float dz) = ComputeCloudDriftOffset(t, rain.PhaseOffset, radiusX: 0.42f, radiusZ: 0.34f);
            float bob = MathF.Sin((t * 1.45f) + rain.PhaseOffset) * 0.045f;
            rain.CloudNode.Position = new Vector3(rain.BaseX + dx, rain.BaseCloudY + bob, rain.BaseZ + dz);

            float dropCycle = ((t * 1.65f) + (rain.PhaseOffset * 0.25f)) % 1.0f;
            rain.DropsNode.Position = new Vector3(rain.BaseX + dx, rain.BaseCloudY - 0.14f - (dropCycle * 0.42f), rain.BaseZ + dz);
        }

        int flashLightIndex = 0;
        for (int i = 0; i < _stormFlashPool.Count; i++)
        {
            _stormFlashPool[i].Visible = false;
        }

        for (int i = 0; i < _stormVisuals.Count; i++)
        {
            StormCloudVisual storm = _stormVisuals[i];
            (float dx, float dz) = ComputeCloudDriftOffset(t, storm.PhaseOffset, radiusX: 0.48f, radiusZ: 0.38f);
            float bob = MathF.Sin((t * 1.85f) + storm.PhaseOffset) * 0.055f;
            storm.CloudNode.Position = new Vector3(storm.BaseX + dx, storm.BaseCloudY + bob, storm.BaseZ + dz);
            storm.BoltNode.Position = new Vector3(storm.BaseX + dx, storm.BoltBaseY, storm.BaseZ + dz);

            // Periodic crisp double-flicker lightning flash (~every 3.4s per storm cloud).
            float cycle = ((t * 0.30f) + (storm.PhaseOffset * 0.17f)) % 1.0f;
            bool primaryFlash = cycle < 0.036f;
            bool secondaryFlash = cycle >= 0.054f && cycle < 0.084f;
            bool isFlashing = primaryFlash || secondaryFlash;
            storm.BoltNode.Visible = isFlashing;
            storm.CloudNode.SetInstanceShaderParameter("lightning_boost", primaryFlash ? 0.96f : secondaryFlash ? 0.64f : 0.0f);
            if (isFlashing && flashLightIndex < _stormFlashPool.Count)
            {
                OmniLight3D flashLight = _stormFlashPool[flashLightIndex++];
                flashLight.Position = new Vector3(storm.BaseX + dx, storm.BoltBaseY + 0.48f, storm.BaseZ + dz);
                flashLight.LightEnergy = (primaryFlash ? 2.8f : 1.9f) + (nightFactor * 2.1f);
                flashLight.Visible = true;
            }
        }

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
            (float dx, float dz) = ComputeCloudDriftOffset(t * 1.35f, blizzard.PhaseOffset, radiusX: 0.32f, radiusZ: 0.26f);
            blizzard.HazeNode.RotateY(dt * 0.65f);
            float gustY = MathF.Sin((t * 1.9f) + blizzard.PhaseOffset) * 0.035f;
            blizzard.HazeNode.Position = new Vector3(blizzard.BaseX + dx, blizzard.BaseY + gustY, blizzard.BaseZ + dz);
        }
    }

    private void RefreshPlanetWeather(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver,
        ulong fogSignature = 0UL)
    {
        if (_planetWeather3DRoot is null ||
            _planetWeather2DRoot is null ||
            !session.HasAtmosphere)
        {
            _rainVisuals.Clear();
            _stormVisuals.Clear();
            _tornadoVisuals.Clear();
            _blizzardVisuals.Clear();
            _rainbowVisuals.Clear();
            _stormFlashPool.Clear();
            _lastWeatherRoot = null;
            _lastWeatherSignature = 0UL;
            ClearChildren(_planetWeather3DRoot);
            ClearChildren(_planetWeather2DRoot);
            return;
        }

        HashSet<HexCoord> postRainCoords = UpdatePostRainTracking(session);
        ulong weatherSig = ComputeWeatherSignature(session, fogSignature, postRainCoords);
        if (ReferenceEquals(_lastWeatherRoot, _planetWeather3DRoot) &&
            _lastWeatherSignature == weatherSig)
        {
            return;
        }

        _rainVisuals.Clear();
        _stormVisuals.Clear();
        _tornadoVisuals.Clear();
        _blizzardVisuals.Clear();
        _rainbowVisuals.Clear();
        _stormFlashPool.Clear();
        ClearChildren(_planetWeather3DRoot);
        ClearChildren(_planetWeather2DRoot);

        _lastWeatherRoot = _planetWeather3DRoot;
        _lastWeatherSignature = weatherSig;

        bool isEarth = session.BodyKind == PlanetBodyKind.Terrestrial;
        bool supportsRainAndStormVisuals = isEarth ||
            (SupportsExoticWeatherTintTheme() && _activePlanetTheme?.Archetype is not (PlanetVisualArchetype.VolcanicMoon or PlanetVisualArchetype.IceWorld));
        IReadOnlyList<WeatherCell> activeCells = session.Weather.GetActiveCells();

        if (activeCells.Count > 0 && supportsRainAndStormVisuals)
        {
            for (int i = 0; i < MaxStormFlashLights; i++)
            {
                var flash = new OmniLight3D
                {
                    Name = string.Create(CultureInfo.InvariantCulture, $"StormLightningFlash_{i}"),
                    LightColor = LightningFlashColor,
                    LightEnergy = 0.0f,
                    OmniRange = 3.8f,
                    OmniAttenuation = 1.35f,
                    ShadowEnabled = false,
                    Visible = false,
                };
                _planetWeather3DRoot.AddChild(flash);
                _stormFlashPool.Add(flash);
            }
        }

        for (int i = 0; i < activeCells.Count; i++)
        {
            WeatherCell cell = activeCells[i];
            if (visualVisibilityResolver(cell.Coord) != VisibilityState.Visible)
            {
                continue;
            }

            if ((cell.Kind is WeatherKind.RainCloud or WeatherKind.StormCloud) && !supportsRainAndStormVisuals)
            {
                continue;
            }

            if (cell.Kind == WeatherKind.Blizzard && !session.BodyKind.SupportsBlizzards())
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
                                BaseX = tileTop.X,
                                BaseZ = tileTop.Z,
                                BaseCloudY = cloudY,
                                PhaseOffset = phase,
                            });

                            SpawnRainbowArc(visualCoord, tileTop, phase, isPostRain: false);
                            break;
                        }
                    case WeatherKind.StormCloud:
                        {
                            float cloudY = tileTop.Y + 2.90f;
                            float boltBaseY = tileTop.Y + 0.06f;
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
                                Position = new Vector3(tileTop.X, boltBaseY, tileTop.Z),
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
                                BaseX = tileTop.X,
                                BaseZ = tileTop.Z,
                                BoltBaseY = boltBaseY,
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
                            float baseY = tileTop.Y + 0.62f;
                            var hazeNode = new MeshInstance3D
                            {
                                Name = string.Create(CultureInfo.InvariantCulture, $"BlizzardHaze_{visualCoord.Q}_{visualCoord.R}"),
                                Position = new Vector3(tileTop.X, baseY, tileTop.Z),
                                Mesh = _blizzardHazeMesh,
                                MaterialOverride = _blizzardCloudMaterial,
                                CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                            };
                            _planetWeather3DRoot.AddChild(hazeNode);
                            _blizzardVisuals.Add(new BlizzardVisual
                            {
                                HazeNode = hazeNode,
                                BaseX = tileTop.X,
                                BaseZ = tileTop.Z,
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

        if (isEarth)
        {
            foreach (HexCoord postCoord in postRainCoords)
            {
                if (visualVisibilityResolver(postCoord) != VisibilityState.Visible ||
                    session.Weather.GetWeatherAt(postCoord) != WeatherKind.Clear)
                {
                    continue;
                }

                float phase = ComputeCoordPhase(postCoord.Q, postCoord.R);
                foreach (HexCoord visualCoord in wrapEnumerator(postCoord))
                {
                    SpawnRainbowArc(visualCoord, tileTopResolver(visualCoord), phase, isPostRain: true);
                }
            }
        }

        PopulateSnowfallMultiMesh(session, wrapEnumerator, tileTopResolver, visualVisibilityResolver);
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

        // Towering dark slate-charcoal cumulonimbus thunderhead:
        // broad dark convective rain-base + tall surging tower + brighter anvil crown.
        Color bellyTop = new(0.24f, 0.28f, 0.34f, 0.98f);
        Color bellyLow = new(0.10f, 0.13f, 0.18f, 0.94f);
        Color towerTop = new(0.56f, 0.62f, 0.70f, 0.94f);
        Color towerLow = new(0.20f, 0.25f, 0.32f, 0.88f);
        Color anvilTop = new(0.88f, 0.92f, 0.96f, 0.88f);
        Color anvilLow = new(0.36f, 0.42f, 0.50f, 0.76f);

        // Broad dark storm belly
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.0f, -0.02f, 0.0f), new Vector3(0.68f, 0.24f, 0.56f), 2, bellyTop, bellyLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.42f, -0.06f, 0.14f), new Vector3(0.46f, 0.20f, 0.40f), 2, bellyTop, bellyLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.42f, -0.04f, -0.14f), new Vector3(0.48f, 0.21f, 0.42f), 2, bellyTop, bellyLow);

        // Towering convective column
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.02f, 0.24f, 0.02f), new Vector3(0.46f, 0.28f, 0.40f), 2, towerTop, towerLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.16f, 0.42f, 0.08f), new Vector3(0.36f, 0.24f, 0.32f), 2, towerTop, towerLow);

        // Brighter upper anvil shelf
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(0.08f, 0.62f, -0.04f), new Vector3(0.54f, 0.18f, 0.42f), 2, anvilTop, anvilLow);
        HexMeshBuilder.AddSmoothCloudEllipsoid(surf, new Vector3(-0.18f, 0.60f, 0.10f), new Vector3(0.38f, 0.15f, 0.32f), 2, anvilTop, anvilLow);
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
