using System.Globalization;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.Weather;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class DayNightWeatherController
{
    private const int MaxSnowfallInstances = 1200;

    private static ArrayMesh BuildRainbowArcMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        const int segments = 24;
        const float innerR = 0.62f;
        const float outerR = 0.92f;
        const float startAngle = 0.06f * MathF.PI;
        const float endAngle = 0.94f * MathF.PI;

        for (int i = 0; i < segments; i++)
        {
            float v0 = i / (float)segments;
            float v1 = (i + 1) / (float)segments;
            float a0 = Mathf.Lerp(startAngle, endAngle, v0);
            float a1 = Mathf.Lerp(startAngle, endAngle, v1);

            float c0 = MathF.Cos(a0);
            float s0 = MathF.Sin(a0);
            float c1 = MathF.Cos(a1);
            float s1 = MathF.Sin(a1);

            var i0 = new Vector3(c0 * innerR, s0 * innerR, 0.0f);
            var o0 = new Vector3(c0 * outerR, s0 * outerR, 0.0f);
            var o1 = new Vector3(c1 * outerR, s1 * outerR, 0.0f);
            var i1 = new Vector3(c1 * innerR, s1 * innerR, 0.0f);

            AddTexturedTriangle(surf, i0, o0, o1, new Vector2(0.0f, v0), new Vector2(1.0f, v0), new Vector2(1.0f, v1));
            AddTexturedTriangle(surf, i0, o1, i1, new Vector2(0.0f, v0), new Vector2(1.0f, v1), new Vector2(0.0f, v1));
        }

        return surf.Commit();
    }

    private static ArrayMesh BuildSnowCurtainMesh()
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        const float halfW = 0.78f;
        const float height = 2.15f;
        ReadOnlySpan<float> angles = [0.0f, MathF.PI / 3.0f, 2.0f * MathF.PI / 3.0f];

        foreach (float angle in angles)
        {
            float c = MathF.Cos(angle);
            float s = MathF.Sin(angle);
            var bl = new Vector3(-c * halfW, 0.0f, -s * halfW);
            var br = new Vector3(c * halfW, 0.0f, s * halfW);
            var tr = new Vector3(c * halfW, height, s * halfW);
            var tl = new Vector3(-c * halfW, height, -s * halfW);

            AddTexturedTriangle(surf, bl, br, tr, new Vector2(0.0f, 0.0f), new Vector2(1.0f, 0.0f), new Vector2(1.0f, 1.0f));
            AddTexturedTriangle(surf, bl, tr, tl, new Vector2(0.0f, 0.0f), new Vector2(1.0f, 1.0f), new Vector2(0.0f, 1.0f));
        }

        return surf.Commit();
    }

    private static void AddTexturedTriangle(
        SurfaceTool surf,
        Vector3 p0,
        Vector3 p1,
        Vector3 p2,
        Vector2 uv0,
        Vector2 uv1,
        Vector2 uv2)
    {
        surf.SetNormal(Vector3.Up);
        surf.SetColor(Colors.White);
        surf.SetUV(uv0);
        surf.AddVertex(p0);

        surf.SetNormal(Vector3.Up);
        surf.SetColor(Colors.White);
        surf.SetUV(uv1);
        surf.AddVertex(p1);

        surf.SetNormal(Vector3.Up);
        surf.SetColor(Colors.White);
        surf.SetUV(uv2);
        surf.AddVertex(p2);
    }

    private HashSet<HexCoord> UpdatePostRainTracking(PlanetTurnSession session)
    {
        if (!_rainHistoryBySession.TryGetValue(session, out SessionRainHistory? history))
        {
            history = new SessionRainHistory { LastTurn = session.TurnNumber };
            _rainHistoryBySession[session] = history;
        }

        if (session.BodyKind != PlanetBodyKind.Terrestrial)
        {
            history.PreviousRainCoords.Clear();
            history.PostRainRainbowCoords.Clear();
            history.LastTurn = session.TurnNumber;
            return history.PostRainRainbowCoords;
        }

        var currentRain = new HashSet<HexCoord>();
        IReadOnlyList<WeatherCell> activeCells = session.Weather.GetActiveCells();
        for (int i = 0; i < activeCells.Count; i++)
        {
            if (activeCells[i].Kind == WeatherKind.RainCloud)
            {
                currentRain.Add(activeCells[i].Coord);
            }
        }

        if (session.TurnNumber != history.LastTurn)
        {
            history.PostRainRainbowCoords.Clear();
            if (session.TurnNumber == history.LastTurn + 1)
            {
                foreach (HexCoord prevCoord in history.PreviousRainCoords)
                {
                    if (!currentRain.Contains(prevCoord) &&
                        session.Weather.GetWeatherAt(prevCoord) == WeatherKind.Clear &&
                        !HasAdjacentRainCloud(session, prevCoord))
                    {
                        history.PostRainRainbowCoords.Add(prevCoord);
                    }
                }
            }

            history.LastTurn = session.TurnNumber;
        }

        history.PreviousRainCoords.Clear();
        foreach (HexCoord c in currentRain)
        {
            history.PreviousRainCoords.Add(c);
        }

        return history.PostRainRainbowCoords;
    }

    private static bool HasAdjacentRainCloud(PlanetTurnSession session, HexCoord coord)
    {
        for (int d = 0; d < 6; d++)
        {
            if (session.Dimensions.TryResolveNeighbor(coord, (HexDirection)d, out HexCoord neighbor) &&
                session.Weather.GetWeatherAt(neighbor) == WeatherKind.RainCloud)
            {
                return true;
            }
        }

        return false;
    }

    private static ulong ComputeWeatherSignature(
        PlanetTurnSession session,
        ulong fogSignature,
        HashSet<HexCoord> postRainCoords)
    {
        const ulong fnvPrime = 1099511628211UL;
        ulong hash = 14695981039346656037UL;
        hash = unchecked((hash ^ (ulong)session.GetHashCode()) * fnvPrime);
        hash = unchecked((hash ^ (ulong)session.TurnNumber) * fnvPrime);
        hash = unchecked((hash ^ (ulong)session.BodyKind) * fnvPrime);
        hash = unchecked((hash ^ fogSignature) * fnvPrime);

        IReadOnlyList<WeatherCell> activeCells = session.Weather.GetActiveCells();
        hash = unchecked((hash ^ (ulong)activeCells.Count) * fnvPrime);
        for (int i = 0; i < activeCells.Count; i++)
        {
            WeatherCell cell = activeCells[i];
            hash = unchecked((hash ^ (ulong)(uint)cell.Coord.Q) * fnvPrime);
            hash = unchecked((hash ^ (ulong)(uint)cell.Coord.R) * fnvPrime);
            hash = unchecked((hash ^ (ulong)cell.Kind) * fnvPrime);
        }

        hash = unchecked((hash ^ (ulong)postRainCoords.Count) * fnvPrime);
        foreach (HexCoord postCoord in postRainCoords)
        {
            hash = unchecked((hash ^ (ulong)(uint)postCoord.Q) * fnvPrime);
            hash = unchecked((hash ^ (ulong)(uint)postCoord.R) * fnvPrime);
        }

        return hash;
    }

    private void SpawnRainbowArc(HexCoord visualCoord, Vector3 tileTop, float phase, bool isPostRain)
    {
        if (_planetWeather3DRoot is null)
        {
            return;
        }

        // Place rainbow on the anti-solar side opposite the sun direction so sun elevation/direction drive placement.
        float antiSunX = -_sunDirXz.X;
        float antiSunZ = -_sunDirXz.Y;
        float offsetDist = isPostRain ? 0.34f : 0.72f;
        float ox = (antiSunX * offsetDist) + (MathF.Sin(phase) * 0.14f);
        float oz = (antiSunZ * offsetDist) + (MathF.Cos(phase) * 0.14f);
        float yaw = MathF.Atan2(antiSunX, antiSunZ) * 0.35f - 0.28f;

        var rainbowNode = new MeshInstance3D
        {
            Name = string.Create(CultureInfo.InvariantCulture, $"RainbowArc_{visualCoord.Q}_{visualCoord.R}"),
            Position = new Vector3(tileTop.X + ox, tileTop.Y + 0.04f, tileTop.Z + oz),
            Rotation = new Vector3(0.0f, yaw, 0.0f),
            Scale = isPostRain ? new Vector3(1.05f, 1.05f, 1.0f) : new Vector3(0.95f, 0.95f, 1.0f),
            Mesh = _rainbowArcMesh,
            MaterialOverride = _rainbowMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
            Visible = _rainbowSunFactor > 0.01f,
        };

        _planetWeather3DRoot.AddChild(rainbowNode);
        _rainbowVisuals.Add(rainbowNode);
    }

    private void PopulateSnowfallMultiMesh(
        PlanetTurnSession session,
        Func<HexCoord, IEnumerable<HexCoord>> wrapEnumerator,
        Func<HexCoord, Vector3> tileTopResolver,
        Func<HexCoord, VisibilityState> visualVisibilityResolver)
    {
        if (_planetWeather3DRoot is null)
        {
            return;
        }

        bool isEarth = session.BodyKind == PlanetBodyKind.Terrestrial;
        bool allowBlizzards = session.BodyKind.SupportsBlizzards();
        if (!isEarth && !allowBlizzards)
        {
            return;
        }

        var instances = new List<(Transform3D Transform, Vector4 Custom)>(256);

        // 1. Dense wind-driven snow curtains for active visible Blizzard cells.
        if (allowBlizzards)
        {
            IReadOnlyList<WeatherCell> activeCells = session.Weather.GetActiveCells();
            for (int i = 0; i < activeCells.Count; i++)
            {
                WeatherCell cell = activeCells[i];
                if (cell.Kind != WeatherKind.Blizzard ||
                    visualVisibilityResolver(cell.Coord) != VisibilityState.Visible)
                {
                    continue;
                }

                float phase = ComputeCoordPhase(cell.Coord.Q, cell.Coord.R);
                foreach (HexCoord visualCoord in wrapEnumerator(cell.Coord))
                {
                    if (instances.Count >= MaxSnowfallInstances)
                    {
                        break;
                    }

                    Vector3 tileTop = tileTopResolver(visualCoord);
                    Transform3D xform = new(
                        Basis.Identity.Rotated(Vector3.Up, phase).Scaled(new Vector3(1.18f, 1.10f, 1.18f)),
                        new Vector3(tileTop.X, tileTop.Y + 0.05f, tileTop.Z));
                    instances.Add((xform, new Vector4(phase, 1.0f, 1.55f, 0.62f)));
                }
            }
        }

        // 2. Gentle ambient polar snowfall strictly over visible Snow/Glacier zones on Earth (never Moon/Mars).
        if (isEarth)
        {
            HexMapDimensions dims = session.Dimensions;
            for (int row = 0; row < dims.Height && instances.Count < MaxSnowfallInstances; row++)
            {
                for (int col = 0; col < dims.Width && instances.Count < MaxSnowfallInstances; col++)
                {
                    TerrainKind terrain = session.GetTerrain(col, row);
                    if (terrain is not (TerrainKind.Snow or TerrainKind.Glacier))
                    {
                        continue;
                    }

                    uint hash = ComputeCoordHash(col, row);
                    if ((hash & 7U) != 0U)
                    {
                        continue;
                    }

                    HexCoord canon = HexCoord.FromOffset(col, row);
                    if (visualVisibilityResolver(canon) != VisibilityState.Visible ||
                        session.Weather.GetWeatherAt(col, row) == WeatherKind.Blizzard)
                    {
                        continue;
                    }

                    float phase = (hash & 0xFFU) / 255.0f * MathF.Tau;
                    float intensity = terrain == TerrainKind.Glacier ? 0.52f : 0.40f;
                    float slant = 0.16f + (((hash >> 8) & 0xFU) / 15.0f * 0.12f);

                    foreach (HexCoord visualCoord in wrapEnumerator(canon))
                    {
                        if (instances.Count >= MaxSnowfallInstances)
                        {
                            break;
                        }

                        Vector3 tileTop = tileTopResolver(visualCoord);
                        Transform3D xform = new(
                            Basis.Identity.Rotated(Vector3.Up, phase).Scaled(new Vector3(1.12f, 0.96f, 1.12f)),
                            new Vector3(tileTop.X, tileTop.Y + 0.04f, tileTop.Z));
                        instances.Add((xform, new Vector4(phase, intensity, 0.85f, slant)));
                    }
                }
            }
        }

        if (instances.Count == 0)
        {
            return;
        }

        var multiMesh = new MultiMesh
        {
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseCustomData = true,
            Mesh = _snowCurtainMesh,
            InstanceCount = instances.Count,
        };

        for (int i = 0; i < instances.Count; i++)
        {
            (Transform3D transform, Vector4 custom) = instances[i];
            multiMesh.SetInstanceTransform(i, transform);
            multiMesh.SetInstanceCustomData(i, new Color(custom.X, custom.Y, custom.Z, custom.W));
        }

        var snowMultiMeshNode = new MultiMeshInstance3D
        {
            Name = "EarthSnowfallCurtains",
            Multimesh = multiMesh,
            MaterialOverride = _snowfallCurtainMaterial,
            CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
        };
        _planetWeather3DRoot.AddChild(snowMultiMeshNode);
    }
}
