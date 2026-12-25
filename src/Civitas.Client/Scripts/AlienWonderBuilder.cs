using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and attaches sculpted high-fantasy 3D planetary wonders (floating islands,
/// sky-drifting spore jellyfish, half-sunken alien megastructures, rainbow crystal forests,
/// aurora ice arches, obsidian caldera arches, and monumental sandstone arches) using
/// curved lofted tubes, subdivided domes, and faceted spires (zero flat cubes).
/// </summary>
internal static partial class AlienWonderBuilder
{
    private readonly record struct WonderMeshPair(
        ArrayMesh? ShadedMesh,
        ArrayMesh? EmissiveMesh,
        ArrayMesh? TranslucentMesh,
        ArrayMesh? SpinnerEmissiveMesh);

    public static Node3D AttachPlanetWonders(
        PlanetMap planetMap,
        PlanetBodyKind bodyKind,
        PlanetVisualTheme visualTheme,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        int wrapMarginCols,
        float hexRadius,
        AlienWonderAnimator animator,
        IReadOnlyList<AlienWonderPlacement>? precomputedWonders = null,
        IReadOnlyList<TerrainKind>? terrainSnapshot = null)
    {
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(visualTheme);
        ArgumentNullException.ThrowIfNull(fallbackHeightResolver);
        ArgumentNullException.ThrowIfNull(animator);

        animator.Clear();
        var root = new Node3D { Name = "PlanetAlienWonders" };
        if (visualTheme.Archetype == PlanetVisualArchetype.Earth)
        {
            return root;
        }

        IReadOnlyList<AlienWonderPlacement> wonders = precomputedWonders
            ?? AlienWonderPlacementPlanner.PlanWonders(
                planetMap,
                bodyKind,
                visualTheme.ApplicationProfile,
                terrainSnapshot: terrainSnapshot);
        if (wonders.Count == 0)
        {
            return root;
        }

        HexMapDimensions dims = planetMap.Dimensions;
        int marginCols = dims.WrapsEastWest ? Math.Min(wrapMarginCols, dims.Width) : 0;
        Material stoneMat = UnitPbrMaterialLibrary.GetSurfaceMaterial(UnitMaterialClass.CarvedStone, uvScale: 1.5f);
        Material crystalMat = animator.GetCrystalGlossMaterial();
        Material emissiveMat = UnitPbrMaterialLibrary.GetEmissiveMaterial(1.75f);
        Material translucentMat = animator.GetTranslucentGlowMaterial();

        var meshCache = new Dictionary<AlienWonderKind, WonderMeshPair>();

        for (int i = 0; i < wonders.Count; i++)
        {
            AlienWonderPlacement w = wonders[i];
            AlienWonderKind effectiveKind = visualTheme.Archetype == PlanetVisualArchetype.Mars &&
                w.Kind == AlienWonderKind.DesertWhisperingMonolith
                ? AlienWonderKind.DesertSandstoneArch
                : w.Kind;
            if (!meshCache.TryGetValue(effectiveKind, out WonderMeshPair pair))
            {
                pair = BuildWonderMeshes(effectiveKind);
                meshCache[effectiveKind] = pair;
            }

            (int canonCol, int row) = w.Coord.ToOffset();
            foreach (int wrappedCol in EnumerateWrappedColumns(canonCol, dims.Width, marginCols, dims.WrapsEastWest))
            {
                HexCoord visualCoord = HexCoord.FromOffset(wrappedCol, row);
                Vector3 center = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
                TerrainKind canonTerrain = terrainSnapshot is not null && (uint)((row * dims.Width) + canonCol) < (uint)terrainSnapshot.Count
                    ? terrainSnapshot[(row * dims.Width) + canonCol]
                    : planetMap.GetTerrain(canonCol, row);
                AlienWonderExtentSpec extentSpec = AlienWonderExtentCatalog.GetSpec(effectiveKind);
                float groundY = terrainField is not null
                    ? terrainField.SampleSurfaceHeight(center.X, center.Z)
                    : fallbackHeightResolver(canonTerrain);
                if (w.IsSkyBorne && terrainField is not null)
                {
                    groundY = MathF.Max(groundY, terrainField.SampleTilePeakHeight(canonCol, row));
                    if (extentSpec.HorizontalDriftRadius > 0.40f)
                    {
                        float driftReach = extentSpec.HorizontalDriftRadius + (extentSpec.LocalHorizontalRadius * w.Scale * 0.5f);
                        for (int dir = 0; dir < 6; dir++)
                        {
                            float ang = MathF.Tau * dir / 6.0f;
                            groundY = MathF.Max(
                                groundY,
                                terrainField.SampleSurfaceHeight(
                                    center.X + (MathF.Cos(ang) * driftReach),
                                    center.Z + (MathF.Sin(ang) * driftReach)));
                        }
                    }
                }
                else if (w.IsWaterBorne && terrainField is not null)
                {
                    groundY = MathF.Max(ContinuousTerrainField.WaterLevel - 0.08f, groundY - 0.06f);
                }

                Vector3 worldPos = new(center.X, groundY + w.AltitudeOffset, center.Z);
                string nodePrefix = GetWonderNodePrefix(effectiveKind);
                string nodeName = string.Create(CultureInfo.InvariantCulture, $"{nodePrefix}{i}_{visualCoord.Q}_{visualCoord.R}");

                var wonderRoot = new Node3D
                {
                    Name = nodeName,
                    Position = worldPos,
                    Rotation = new Vector3(0.0f, w.YawRadians, 0.0f),
                    Scale = Vector3.One * w.Scale,
                };
                wonderRoot.SetMeta("canon_col", canonCol);
                wonderRoot.SetMeta("canon_row", row);
                wonderRoot.SetMeta("is_sky_borne", w.IsSkyBorne);
                wonderRoot.SetMeta("wonder_kind", (int)effectiveKind);
                wonderRoot.SetMeta("wonder_scale", w.Scale);

                bool isGlossy = IsCrystalOrIceWonder(effectiveKind);
                if (pair.ShadedMesh is { } shaded && shaded.GetSurfaceCount() > 0)
                {
                    wonderRoot.AddChild(new MeshInstance3D
                    {
                        Name = "Shaded",
                        Mesh = shaded,
                        MaterialOverride = isGlossy ? crystalMat : stoneMat,
                        CastShadow = w.IsSkyBorne
                            ? GeometryInstance3D.ShadowCastingSetting.On
                            : GeometryInstance3D.ShadowCastingSetting.On,
                    });
                }

                if (pair.EmissiveMesh is { } emissive && emissive.GetSurfaceCount() > 0 &&
                    !(visualTheme.Archetype == PlanetVisualArchetype.Mars && effectiveKind == AlienWonderKind.DesertSandstoneArch))
                {
                    wonderRoot.AddChild(new MeshInstance3D
                    {
                        Name = "Emissive",
                        Mesh = emissive,
                        MaterialOverride = emissiveMat,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                }

                if (pair.TranslucentMesh is { } translucent && translucent.GetSurfaceCount() > 0)
                {
                    wonderRoot.AddChild(new MeshInstance3D
                    {
                        Name = "Translucent",
                        Mesh = translucent,
                        MaterialOverride = translucentMat,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    });
                }

                float phase = (w.VariantSeed & 0xFF) / 255.0f * MathF.Tau;
                if (pair.SpinnerEmissiveMesh is { } spinnerMesh && spinnerMesh.GetSurfaceCount() > 0)
                {
                    var spinnerNode = new MeshInstance3D
                    {
                        Name = string.Create(CultureInfo.InvariantCulture, $"WonderSpinner_{i}_{visualCoord.Q}_{visualCoord.R}"),
                        Mesh = spinnerMesh,
                        MaterialOverride = emissiveMat,
                        CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                    };
                    wonderRoot.AddChild(spinnerNode);
                    animator.Register(spinnerNode, AlienWonderMotionKind.RotatingCapstone, phase);
                }

                root.AddChild(wonderRoot);
                AlienWonderMotionKind rootMotion = ResolveRootMotionKind(effectiveKind);
                if (rootMotion != AlienWonderMotionKind.StaticGround)
                {
                    animator.Register(wonderRoot, rootMotion, phase, extentSpec.HorizontalDriftRadius);
                }
            }
        }

        return root;
    }

    public static void UpdateFogVisibility(
        Node3D? wondersRoot,
        bool isFogEnabled,
        Func<int, int, Civitas.Core.Simulation.VisibilityState> getVisibility,
        IReadOnlySet<HexCoord>? occupiedCoords = null,
        HexMapDimensions? dimensions = null,
        float hexRadius = AlienWonderExtentCatalog.DefaultPlanetHexRadius)
    {
        if (wondersRoot is null || !GodotObject.IsInstanceValid(wondersRoot))
        {
            return;
        }

        ArgumentNullException.ThrowIfNull(getVisibility);
        foreach (Node child in wondersRoot.GetChildren())
        {
            if (child is not Node3D wonderNode)
            {
                continue;
            }

            if (wonderNode.HasMeta("canon_col") && wonderNode.HasMeta("canon_row"))
            {
                int col = wonderNode.GetMeta("canon_col").AsInt32();
                int row = wonderNode.GetMeta("canon_row").AsInt32();
                HexCoord coord = HexCoord.FromOffset(col, row);
                bool visibleByFog = !isFogEnabled || getVisibility(col, row) != Civitas.Core.Simulation.VisibilityState.Unexplored;
                bool isSkyBorne = wonderNode.HasMeta("is_sky_borne") && wonderNode.GetMeta("is_sky_borne").AsBool();
                bool isTileOccupied = occupiedCoords is not null && occupiedCoords.Contains(coord);
                bool hasOccupiedNeighborInReach = false;
                if (dimensions is not null &&
                    !isSkyBorne &&
                    occupiedCoords is not null &&
                    occupiedCoords.Count > 0 &&
                    wonderNode.HasMeta("wonder_kind") &&
                    wonderNode.HasMeta("wonder_scale"))
                {
                    var kind = (AlienWonderKind)wonderNode.GetMeta("wonder_kind").AsInt32();
                    float scale = (float)wonderNode.GetMeta("wonder_scale").AsDouble();
                    hasOccupiedNeighborInReach = AlienWonderOccupancyPolicy.HasOccupiedNeighborInReach(
                        dimensions,
                        coord,
                        kind,
                        scale,
                        occupiedCoords,
                        hexRadius);
                }

                wonderNode.Visible = AlienWonderOccupancyPolicy.ShouldRenderWonder(
                    visibleByFog,
                    isSkyBorne,
                    isTileOccupied,
                    hasOccupiedNeighborInReach);
            }
            else if (!isFogEnabled)
            {
                wonderNode.Visible = true;
            }
        }
    }

    private static IEnumerable<int> EnumerateWrappedColumns(int canonCol, int width, int marginCols, bool wrapsEastWest)
    {
        yield return canonCol;
        if (!wrapsEastWest || marginCols <= 0)
        {
            yield break;
        }

        if (canonCol < marginCols)
        {
            yield return canonCol + width;
        }

        if (canonCol >= width - marginCols)
        {
            yield return canonCol - width;
        }
    }

    private static string GetWonderNodePrefix(AlienWonderKind kind) =>
        kind switch
        {
            AlienWonderKind.BioSkySporeJellyfish => "WonderSkyJelly_",
            AlienWonderKind.CrystalFloatingIsland or AlienWonderKind.LavaFloatingEmberMonolith or AlienWonderKind.GasStormCitadelIsland => "WonderFloatingIsland_",
            _ => "WonderLandmark_",
        };

    private static AlienWonderMotionKind ResolveRootMotionKind(AlienWonderKind kind) =>
        kind switch
        {
            AlienWonderKind.BioSkySporeJellyfish => AlienWonderMotionKind.SkyJellyfishDrift,
            AlienWonderKind.CrystalFloatingIsland or AlienWonderKind.LavaFloatingEmberMonolith or AlienWonderKind.GasStormCitadelIsland => AlienWonderMotionKind.FloatingIslandHover,
            _ => AlienWonderMotionKind.StaticGround,
        };

    private static bool IsCrystalOrIceWonder(AlienWonderKind kind) =>
        kind is AlienWonderKind.CrystalRainbowGrove
            or AlienWonderKind.CrystalFloatingIsland
            or AlienWonderKind.CrystalPrismSpire
            or AlienWonderKind.CryoAuroraIceArch
            or AlienWonderKind.CryoAuroraObelisk;

    private static void AddSculptedArch(
        SurfaceTool surf,
        float spanRadius,
        float archHeight,
        float baseThickness,
        float crownThickness,
        int segments,
        int sides,
        Color baseColor,
        Color crownColor)
    {
        Vector3 prevCenter = Vector3.Zero;
        float prevRadius = baseThickness;
        for (int i = 0; i <= segments; i++)
        {
            float t = i / (float)segments;
            float angle = t * MathF.PI;
            float x = -MathF.Cos(angle) * spanRadius;
            float y = MathF.Sin(angle) * archHeight;
            Vector3 currCenter = new(x, y, 0.0f);
            float archMid = MathF.Sin(angle);
            float currRadius = Mathf.Lerp(baseThickness, crownThickness, archMid);

            if (i > 0)
            {
                Color segColA = baseColor.Lerp(crownColor, MathF.Sin(((i - 1) / (float)segments) * MathF.PI));
                Color segColB = baseColor.Lerp(crownColor, archMid);
                AddTaperedTubeSegment(surf, prevCenter, currCenter, prevRadius, currRadius, sides, segColB, segColA);
            }

            prevCenter = currCenter;
            prevRadius = currRadius;
        }
    }

    private static void AddTiltedSunkenRing(
        SurfaceTool surf,
        float majorRadius,
        float tubeRadius,
        float tiltAngleRad,
        int ringSegments,
        int tubeSides,
        Color colorA,
        Color colorB)
    {
        Vector3 prev = Vector3.Zero;
        float cosTilt = MathF.Cos(tiltAngleRad);
        float sinTilt = MathF.Sin(tiltAngleRad);

        for (int i = 0; i <= ringSegments; i++)
        {
            float t = i / (float)ringSegments;
            float a = (-0.28f * MathF.PI) + (t * 1.56f * MathF.PI);
            float localX = MathF.Cos(a) * majorRadius;
            float localY = MathF.Sin(a) * majorRadius;
            Vector3 curr = new(localX, (localY * cosTilt) + 0.14f, localY * sinTilt);
            if (i > 0)
            {
                Color col = (i & 1) == 0 ? colorA : colorB;
                AddTaperedTubeSegment(surf, prev, curr, tubeRadius, tubeRadius * 0.96f, tubeSides, col, colorB);
            }

            prev = curr;
        }
    }

    private static void AddTaperedTubeSegment(
        SurfaceTool surf,
        Vector3 p0,
        Vector3 p1,
        float r0,
        float r1,
        int sides,
        Color topColor,
        Color bottomColor)
    {
        Vector3 axis = p1 - p0;
        if (axis.LengthSquared() < 1e-6f)
        {
            return;
        }

        Vector3 w = axis.Normalized();
        Vector3 refVec = MathF.Abs(w.Y) < 0.92f ? Vector3.Up : Vector3.Right;
        Vector3 u = refVec.Cross(w).Normalized();
        Vector3 v = w.Cross(u);

        Span<Vector3> ring0 = stackalloc Vector3[sides];
        Span<Vector3> ring1 = stackalloc Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float ang = MathF.Tau * i / sides;
            Vector3 radial = (MathF.Cos(ang) * u) + (MathF.Sin(ang) * v);
            ring0[i] = p0 + (radial * r0);
            ring1[i] = p1 + (radial * r1);
        }

        for (int i = 0; i < sides; i++)
        {
            int j = (i + 1) % sides;
            if (r1 > 0.005f)
            {
                HexMeshBuilder.AddFlatQuad(surf, ring1[i], ring1[j], ring0[j], ring0[i], topColor.Lerp(bottomColor, 0.45f));
            }
            else
            {
                HexMeshBuilder.AddFlatTriangle(surf, ring0[i], p1, ring0[j], topColor);
            }
        }

        if (r1 > 0.005f)
        {
            for (int i = 0; i < sides; i++)
            {
                int j = (i + 1) % sides;
                HexMeshBuilder.AddFlatTriangle(surf, p1, ring1[j], ring1[i], topColor);
            }
        }
    }

    private static void AddSculptedSpire(
        SurfaceTool surf,
        Vector3 basePos,
        Vector3 axisDir,
        float baseRadius,
        float height,
        int sides,
        Color tipColor,
        Color baseColor)
    {
        Vector3 dir = axisDir.Normalized();
        Vector3 midPos = basePos + (dir * (height * 0.68f));
        Vector3 tipPos = basePos + (dir * height);
        AddTaperedTubeSegment(surf, basePos, midPos, baseRadius, baseRadius * 0.72f, sides, baseColor, baseColor);
        AddTaperedTubeSegment(surf, midPos, tipPos, baseRadius * 0.72f, 0.002f, sides, tipColor, tipColor);
    }

    private static void AddOctaCrystal(
        SurfaceTool surf,
        Vector3 center,
        float radius,
        float halfHeight,
        int sides,
        Color color)
    {
        Vector3 top = center + new Vector3(0.0f, halfHeight, 0.0f);
        Vector3 bot = center - new Vector3(0.0f, halfHeight, 0.0f);
        AddTaperedTubeSegment(surf, center, top, radius, 0.002f, sides, color, color);
        AddTaperedTubeSegment(surf, center, bot, radius, 0.002f, sides, color, color);
    }
}
