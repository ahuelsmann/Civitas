using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class DayNightWeatherController
{
    public void RefreshCityNightLights(PlanetTurnSession session, CityMap? cityMap, bool isSymbolic2DMode)
    {
        ArgumentNullException.ThrowIfNull(session);

        _cityOmniLights.Clear();
        _cityFlameVisuals.Clear();
        ClearChildren(_cityNightLights3DRoot);

        if (_cityNightLights3DRoot is null || cityMap is null)
        {
            return;
        }

        bool isModernCity = session.HasSpaceEraUnlocked()
            || cityMap.HasLandmark(CityLandmarkKind.PowerPlant)
            || cityMap.HasSpaceport;

        using var propSurf = new SurfaceTool();
        propSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var flameOrBulbSurf = new SurfaceTool();
        flameOrBulbSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var skylineSurf = new SurfaceTool();
        skylineSurf.Begin(Mesh.PrimitiveType.Triangles);

        var omniCandidates = new List<(Vector3 Pos, float Energy, float Phase, bool Flickers)>();

        for (int row = 0; row < cityMap.Dimensions.Height; row++)
        {
            for (int col = 0; col < cityMap.Dimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                CityTileState tile = cityMap.GetTile(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, CityMapSceneRenderer.CityHexRadius, 0.22f);
                float phase = ComputeCoordPhase(col, row);

                if (isModernCity)
                {
                    if (tile.HasRoad)
                    {
                        AddCityStreetlightPair(propSurf, flameOrBulbSurf, center, col, row);
                        if (((col + row) & 1) == 0)
                        {
                            omniCandidates.Add((center + new Vector3(0.0f, 0.56f, 0.0f), 1.35f, phase, false));
                        }
                    }

                    if (tile.Landmark != CityLandmarkKind.None)
                    {
                        omniCandidates.Add((center + new Vector3(0.0f, 0.65f, 0.0f), 1.75f, phase, false));
                    }
                    else if (tile.Zone != CityZoneKind.None && tile.DevelopmentLevel >= 2)
                    {
                        AddCitySkylineBeacons(skylineSurf, center, tile.Zone, tile.DevelopmentLevel);
                    }
                }
                else if (session.HasFireTechUnlocked)
                {
                    if (tile.Landmark == CityLandmarkKind.TownHall)
                    {
                        AddAncientTorchCluster(propSurf, flameOrBulbSurf, _cityNightLights3DRoot, _cityFlameVisuals, center, count: 4, radius: 0.64f, phase);
                        omniCandidates.Add((center + new Vector3(0.0f, 0.68f, 0.0f), 1.85f, phase, true));
                    }
                    else if (tile.Landmark != CityLandmarkKind.None)
                    {
                        AddAncientTorchCluster(propSurf, flameOrBulbSurf, _cityNightLights3DRoot, _cityFlameVisuals, center, count: 2, radius: 0.46f, phase);
                        omniCandidates.Add((center + new Vector3(0.0f, 0.50f, 0.0f), 1.35f, phase, true));
                    }
                    else if (tile.Zone != CityZoneKind.None && tile.DevelopmentLevel >= 1)
                    {
                        AddAncientCampfire(propSurf, flameOrBulbSurf, _cityNightLights3DRoot, _cityFlameVisuals, center + new Vector3(0.32f, 0.026f, 0.26f), scale: 0.72f, phase);
                        if (((col + row) & 1) == 0)
                        {
                            omniCandidates.Add((center + new Vector3(0.32f, 0.34f, 0.26f), 0.95f, phase, true));
                        }
                    }
                }
            }
        }

        _cityNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = "CityNightLightPosts",
            Mesh = propSurf.Commit(),
            MaterialOverride = _nightPropShadedMaterial,
        });

        _cityNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = isModernCity ? "CityStreetlightBulbs" : "CityTorchesAndFlames",
            Mesh = flameOrBulbSurf.Commit(),
            MaterialOverride = isModernCity ? _streetLightGlowMaterial : _ancientFlameMaterial,
        });

        if (isModernCity)
        {
            _cityNightLights3DRoot.AddChild(new MeshInstance3D
            {
                Name = "CitySkylineBeacons",
                Mesh = skylineSurf.Commit(),
                MaterialOverride = _modernSkylineGlowMaterial,
            });
        }

        int lightBudget = Math.Min(MaxCityOmniLights, omniCandidates.Count);
        Color lightCol = isModernCity ? StreetlightBulbColor : CampfireColor;
        for (int i = 0; i < lightBudget; i++)
        {
            (Vector3 pos, float energy, float phase, bool flickers) = omniCandidates[i];
            var omni = new OmniLight3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"CityNightOmni_{i}"),
                Position = pos,
                LightColor = lightCol,
                LightEnergy = 0.0f,
                OmniRange = isModernCity ? 3.2f : 2.8f,
                OmniAttenuation = 1.45f,
                ShadowEnabled = false,
            };
            _cityNightLights3DRoot.AddChild(omni);
            _cityOmniLights.Add(new OmniLightEntry
            {
                Light = omni,
                BaseEnergy = energy,
                PhaseOffset = phase,
                Flickers = flickers,
            });
        }

        ApplyPresentationVisibility(isSymbolic2DMode);
    }

    private void RefreshPlanetNightLights(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver,
        HexCoord? crossingCoord)
    {
        _planetFlameVisuals.Clear();
        _planetOmniLights.Clear();
        ClearChildren(_planetNightLights3DRoot);

        if (_planetNightLights3DRoot is null)
        {
            return;
        }

        bool isModernEra = session.HasSpaceEraUnlocked();

        using var propSurf = new SurfaceTool();
        propSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var flameOrBulbSurf = new SurfaceTool();
        flameOrBulbSurf.Begin(Mesh.PrimitiveType.Triangles);

        using var skylineSurf = new SurfaceTool();
        skylineSurf.Begin(Mesh.PrimitiveType.Triangles);

        var omniCandidates = new List<(Vector3 Pos, float Energy, float Phase, bool Flickers)>();

        // 1. Classic player settlements (PioneerCamp & AncientCity)
        foreach ((int tileIndex, SettlementStage stage) in session.Settlements)
        {
            HexCoord canon = HexCoord.FromOffset(tileIndex % session.Dimensions.Width, tileIndex / session.Dimensions.Width);
            if (visualVisibilityResolver(canon) == VisibilityState.Unexplored)
            {
                continue;
            }

            foreach (HexCoord visual in wrapEnumerator(canon))
            {
                Vector3 top = tileTopResolver(visual);
                float phase = ComputeCoordPhase(visual.Q, visual.R);
                if (isModernEra)
                {
                    AddPlanetModernCityLights(propSurf, flameOrBulbSurf, skylineSurf, top, isLarge: stage == SettlementStage.City);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.56f, 0.0f), stage == SettlementStage.City ? 1.85f : 1.35f, phase, false));
                }
                else if (session.HasFireTechUnlocked)
                {
                    if (stage == SettlementStage.PioneerCamp)
                    {
                        Vector3 firePos = top + UrSiedlungMeshBuilder.CampfireLocalOffset;
                        AddAncientCampfire(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, firePos, scale: 0.44f, phase);
                        omniCandidates.Add((firePos + new Vector3(0.0f, 0.34f, 0.0f), 1.35f, phase, true));
                    }
                    else
                    {
                        int torchCount = stage == SettlementStage.City ? 4 : 2;
                        AddAncientCampfire(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top + new Vector3(0.30f, 0.0f, 0.28f), scale: 0.52f, phase);
                        AddAncientTorchCluster(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top, torchCount, radius: 0.46f, phase, scale: 0.54f);
                        omniCandidates.Add((top + new Vector3(0.0f, 0.45f, 0.0f), stage == SettlementStage.City ? 1.65f : 1.25f, phase, true));
                    }
                }
            }
        }

        // 2. Specialized sites (Outpost, SmallCity, LargeCity, BorderPost, Industrial, Military, Area 51)
        foreach (SpecializedSiteState site in session.Sites.AllSites)
        {
            if (visualVisibilityResolver(site.Position) == VisibilityState.Unexplored)
            {
                continue;
            }

            foreach (HexCoord visual in wrapEnumerator(site.Position))
            {
                Vector3 top = tileTopResolver(visual);
                float phase = ComputeCoordPhase(visual.Q, visual.R);
                if (isModernEra)
                {
                    bool isCity = site.Kind is SpecializedSiteKind.SmallCity or SpecializedSiteKind.LargeCity or SpecializedSiteKind.IndustrialDistrict;
                    AddPlanetModernCityLights(propSurf, flameOrBulbSurf, skylineSurf, top, isLarge: isCity);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.52f, 0.0f), 1.45f, phase, false));
                }
                else if (session.HasFireTechUnlocked)
                {
                    AddAncientCampfire(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top + new Vector3(-0.28f, 0.0f, 0.24f), scale: 0.48f, phase);
                    omniCandidates.Add((top + new Vector3(0.0f, 0.42f, 0.0f), 1.15f, phase, true));
                }
            }
        }

        // 3. Settler campfires (Ancient Era, only once Fire technology is unlocked)
        if (!isModernEra && session.HasFireTechUnlocked)
        {
            foreach (PlanetaryUnitState unit in session.Units)
            {
                if (!unit.IsAlive || unit.Kind != UnitKind.Settler)
                {
                    continue;
                }

                bool isPlayer = string.Equals(unit.OwnerCivId, PlanetaryUnitState.DefaultPlayerCivId, StringComparison.Ordinal);
                if (!isPlayer && visualVisibilityResolver(unit.Position) != VisibilityState.Visible)
                {
                    continue;
                }

                foreach (HexCoord visual in wrapEnumerator(unit.Position))
                {
                    Vector3 top = tileTopResolver(visual);
                    float phase = ComputeCoordPhase(visual.Q, visual.R);
                    // Settler-Family already carries sculpted burning torches + TorchGlow light;
                    // add only night-time warm fill without spawning a separate ground campfire cone.
                    omniCandidates.Add((top + new Vector3(0.0f, 0.38f, 0.14f), 0.72f, phase, true));
                }
            }
        }

        // 4. Planet Roads (Modern Era streetlights) & Border Crossing watchfires/streetlights
        if (isModernEra)
        {
            foreach (HexCoord roadCoord in session.RoadTiles)
            {
                if (visualVisibilityResolver(roadCoord) == VisibilityState.Unexplored)
                {
                    continue;
                }

                foreach (HexCoord visual in wrapEnumerator(roadCoord))
                {
                    Vector3 top = tileTopResolver(visual);
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(0.18f, 0.0f, -0.16f));
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(-0.18f, 0.0f, 0.16f));
                    if (((roadCoord.Q + roadCoord.R) & 1) == 0)
                    {
                        omniCandidates.Add((top + new Vector3(0.0f, 0.40f, 0.0f), 0.90f, ComputeCoordPhase(visual.Q, visual.R), false));
                    }
                }
            }
        }

        if (crossingCoord.HasValue && visualVisibilityResolver(crossingCoord.Value) != VisibilityState.Unexplored)
        {
            foreach (HexCoord visual in wrapEnumerator(crossingCoord.Value))
            {
                Vector3 top = tileTopResolver(visual);
                float phase = ComputeCoordPhase(visual.Q, visual.R);
                if (isModernEra)
                {
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(-0.28f, 0.0f, -0.26f));
                    AddPlanetStreetlight(propSurf, flameOrBulbSurf, top + new Vector3(0.28f, 0.0f, 0.26f));
                }
                else
                {
                    AddAncientTorchCluster(propSurf, flameOrBulbSurf, _planetNightLights3DRoot, _planetFlameVisuals, top, count: 2, radius: 0.36f, phase, scale: 0.48f);
                }
            }
        }

        _planetNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = "PlanetNightLightPosts",
            Mesh = propSurf.Commit(),
            MaterialOverride = _nightPropShadedMaterial,
        });

        _planetNightLights3DRoot.AddChild(new MeshInstance3D
        {
            Name = isModernEra ? "PlanetStreetlightBulbs" : "PlanetCampfiresAndTorches",
            Mesh = flameOrBulbSurf.Commit(),
            MaterialOverride = isModernEra ? _streetLightGlowMaterial : _ancientFlameMaterial,
        });

        if (isModernEra)
        {
            _planetNightLights3DRoot.AddChild(new MeshInstance3D
            {
                Name = "PlanetSkylineWindows",
                Mesh = skylineSurf.Commit(),
                MaterialOverride = _modernSkylineGlowMaterial,
            });
        }

        int lightBudget = Math.Min(MaxPlanetOmniLights, omniCandidates.Count);
        Color omniCol = isModernEra ? StreetlightBulbColor : CampfireColor;
        for (int i = 0; i < lightBudget; i++)
        {
            (Vector3 pos, float energy, float phase, bool flickers) = omniCandidates[i];
            var omni = new OmniLight3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"PlanetNightOmni_{i}"),
                Position = pos,
                LightColor = omniCol,
                LightEnergy = 0.0f,
                OmniRange = isModernEra ? 2.8f : 2.5f,
                OmniAttenuation = 1.50f,
                ShadowEnabled = false,
            };
            _planetNightLights3DRoot.AddChild(omni);
            _planetOmniLights.Add(new OmniLightEntry
            {
                Light = omni,
                BaseEnergy = energy,
                PhaseOffset = phase,
                Flickers = flickers,
            });
        }
    }

    private void AddAncientCampfire(
        SurfaceTool propSurf,
        SurfaceTool flameSurf,
        Node3D? rootForAnim,
        List<FlameVisual> flameTarget,
        Vector3 pos,
        float scale,
        float phase)
    {
        Color log = Color.FromHtml("#5C3A21");
        Color ember = Color.FromHtml("#7C2D12");
        HexMeshBuilder.AddBox(propSurf, pos + new Vector3(0.0f, 0.03f * scale, 0.0f), new Vector3(0.24f, 0.05f, 0.07f) * scale, log, ember);
        HexMeshBuilder.AddBox(propSurf, pos + new Vector3(0.0f, 0.03f * scale, 0.0f), new Vector3(0.07f, 0.05f, 0.24f) * scale, log, ember);

        HexMeshBuilder.AddCone(flameSurf, pos + new Vector3(0.0f, 0.04f * scale, 0.0f), 0.09f * scale, 0.22f * scale, 5, CampfireColor);
        HexMeshBuilder.AddCone(flameSurf, pos + new Vector3(0.02f * scale, 0.05f * scale, -0.01f * scale), 0.05f * scale, 0.15f * scale, 4, CampfireFlameCore);

        if (rootForAnim is not null && flameTarget.Count < 48)
        {
            using var singleFlameSurf = new SurfaceTool();
            singleFlameSurf.Begin(Mesh.PrimitiveType.Triangles);
            HexMeshBuilder.AddCone(singleFlameSurf, Vector3.Zero, 0.06f * scale, 0.16f * scale, 4, CampfireFlameCore);
            var flameNode = new MeshInstance3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"FlickerTip_{flameTarget.Count}"),
                Position = pos + new Vector3(0.0f, 0.05f * scale, 0.0f),
                Mesh = singleFlameSurf.Commit(),
                MaterialOverride = _ancientFlameMaterial,
            };
            rootForAnim.AddChild(flameNode);
            flameTarget.Add(new FlameVisual { FlameNode = flameNode, PhaseOffset = phase });
        }
    }

    private void AddAncientTorchCluster(
        SurfaceTool propSurf,
        SurfaceTool flameSurf,
        Node3D rootForAnim,
        List<FlameVisual> flameTarget,
        Vector3 center,
        int count,
        float radius,
        float phase,
        float scale = 1.0f)
    {
        Color pole = Color.FromHtml("#4B3321");
        Color brazier = Color.FromHtml("#78350F");
        for (int i = 0; i < count; i++)
        {
            float angle = (MathF.Tau * i / count) + 0.35f;
            Vector3 torchPos = center + new Vector3(MathF.Cos(angle) * radius, 0.0f, MathF.Sin(angle) * radius);
            HexMeshBuilder.AddPrism(propSurf, torchPos, 0.024f * scale, 0.22f * scale, 5, pole, brazier);
            HexMeshBuilder.AddCone(flameSurf, torchPos + new Vector3(0.0f, 0.21f * scale, 0.0f), 0.055f * scale, 0.12f * scale, 4, CampfireFlameCore);

            if (i == 0 && flameTarget.Count < 48)
            {
                using var tipSurf = new SurfaceTool();
                tipSurf.Begin(Mesh.PrimitiveType.Triangles);
                HexMeshBuilder.AddCone(tipSurf, Vector3.Zero, 0.04f * scale, 0.10f * scale, 4, CampfireColor);
                var tipNode = new MeshInstance3D
                {
                    Name = string.Create(CultureInfo.InvariantCulture, $"TorchTip_{flameTarget.Count}"),
                    Position = torchPos + new Vector3(0.0f, 0.22f * scale, 0.0f),
                    Mesh = tipSurf.Commit(),
                    MaterialOverride = _ancientFlameMaterial,
                };
                rootForAnim.AddChild(tipNode);
                flameTarget.Add(new FlameVisual { FlameNode = tipNode, PhaseOffset = phase + i });
            }
        }
    }

    private static void AddPlanetStreetlight(SurfaceTool propSurf, SurfaceTool bulbSurf, Vector3 pos)
    {
        Color iron = Color.FromHtml("#1E293B");
        Color cap = Color.FromHtml("#475569");
        HexMeshBuilder.AddPrism(propSurf, pos, 0.018f, 0.24f, 5, cap, iron);
        HexMeshBuilder.AddBox(bulbSurf, pos + new Vector3(0.0f, 0.25f, 0.0f), new Vector3(0.055f, 0.045f, 0.055f), StreetlightBulbColor, StreetlightBulbColor);
    }

    private static void AddCityStreetlightPair(SurfaceTool propSurf, SurfaceTool bulbSurf, Vector3 center, int col, int row)
    {
        Color iron = Color.FromHtml("#1E293B");
        Color cap = Color.FromHtml("#64748B");
        float flip = ((col + row) & 1) == 0 ? 1.0f : -1.0f;
        ReadOnlySpan<Vector3> offsets =
        [
            new Vector3(0.28f * flip, 0.02f, -0.26f),
            new Vector3(-0.28f * flip, 0.02f, 0.26f),
        ];

        foreach (Vector3 off in offsets)
        {
            Vector3 basePos = center + off;
            HexMeshBuilder.AddPrism(propSurf, basePos, 0.022f, 0.34f, 6, cap, iron);
            HexMeshBuilder.AddBox(propSurf, basePos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.09f, 0.025f, 0.04f), cap, iron);
            HexMeshBuilder.AddBox(bulbSurf, basePos + new Vector3(0.0f, 0.32f, 0.0f), new Vector3(0.065f, 0.045f, 0.065f), StreetlightBulbColor, StreetlightBulbColor);
        }
    }

    private static void AddPlanetModernCityLights(
        SurfaceTool propSurf,
        SurfaceTool bulbSurf,
        SurfaceTool skylineSurf,
        Vector3 center,
        bool isLarge)
    {
        AddPlanetStreetlight(propSurf, bulbSurf, center + new Vector3(-0.34f, 0.0f, 0.28f));
        AddPlanetStreetlight(propSurf, bulbSurf, center + new Vector3(0.34f, 0.0f, -0.28f));

        Color towerBody = Color.FromHtml("#334155");
        Color towerRoof = Color.FromHtml("#64748B");
        int count = isLarge ? 3 : 2;
        for (int i = 0; i < count; i++)
        {
            float angle = (i * 2.1f) + 0.4f;
            Vector3 p = center + new Vector3(MathF.Cos(angle) * 0.24f, 0.0f, MathF.Sin(angle) * 0.24f);
            float h = isLarge ? 0.32f + (i * 0.08f) : 0.22f + (i * 0.05f);
            HexMeshBuilder.AddBox(propSurf, p + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(0.11f, h, 0.11f), towerRoof, towerBody);
            Color winCol = (i & 1) == 0 ? SkylineWindowWarm : SkylineWindowCyan;
            HexMeshBuilder.AddBox(skylineSurf, p + new Vector3(0.0f, h * 0.52f, 0.0f), new Vector3(0.118f, 0.045f, 0.118f), winCol, winCol);
            HexMeshBuilder.AddBox(skylineSurf, p + new Vector3(0.0f, h * 0.80f, 0.0f), new Vector3(0.118f, 0.040f, 0.118f), winCol, winCol);
        }
    }

    private static void AddCitySkylineBeacons(SurfaceTool skylineSurf, Vector3 center, CityZoneKind zone, int devLevel)
    {
        Color col = zone == CityZoneKind.Commercial ? SkylineWindowCyan : SkylineWindowWarm;
        float h = devLevel >= 3 ? 0.96f : 0.48f;
        HexMeshBuilder.AddBox(skylineSurf, center + new Vector3(0.0f, h + 0.06f, 0.0f), new Vector3(0.06f, 0.08f, 0.06f), col, col);
    }

}
