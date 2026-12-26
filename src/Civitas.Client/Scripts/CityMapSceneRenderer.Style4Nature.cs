using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class CityMapSceneRenderer
{
    private static readonly Color DirtShoulderTop = Color.FromHtml("#44422E");
    private static readonly Color DirtShoulderSide = Color.FromHtml("#2F3021");
    private static readonly Color DirtTrailTop = Color.FromHtml("#7D6143");
    private static readonly Color DirtTrailSide = Color.FromHtml("#5B452E");
    private static readonly Color DirtFootpathCore = Color.FromHtml("#967A58");
    private static readonly Color DirtPebbleLight = Color.FromHtml("#7A756B");
    private static readonly Color DirtPebbleDark = Color.FromHtml("#524E46");
    private static readonly Color DirtTrail2D = Color.FromHtml("#866949");
    private static readonly Color DirtClearingPadTop = Color.FromHtml("#68533B");
    private static readonly Color DirtClearingPadSide = Color.FromHtml("#4A3A28");

    private static void AddPreIndustrialDirtTrailGeometry(
        SurfaceTool surface,
        Vector3 tileTop,
        HexEdgeMask connections,
        int seed,
        float elevationOffset,
        float thickness,
        bool is2D)
    {
        float y = tileTop.Y + elevationOffset;
        uint hash = unchecked((uint)seed);
        float hubWobbleX = is2D ? 0.0f : ((((hash & 0x0Fu) / 15.0f) - 0.5f) * 0.09f);
        float hubWobbleZ = is2D ? 0.0f : (((((hash >> 4) & 0x0Fu) / 15.0f) - 0.5f) * 0.09f);
        var hub = new Vector3(tileTop.X + hubWobbleX, y, tileTop.Z + hubWobbleZ);

        if (is2D)
        {
            HexMeshBuilder.AddHexCap(surface, hub, radius: 0.24f, y, y + thickness, DirtTrail2D, DirtTrailSide);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!connections.HasEdge(dir))
                {
                    continue;
                }

                Vector3 edgeMid = tileTop + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
                var end = new Vector3(edgeMid.X, y, edgeMid.Z);
                HexMeshBuilder.AddRibbonSegment(surface, hub, end, halfWidth: 0.20f, thickness, DirtTrail2D, DirtTrailSide);
            }

            return;
        }

        // Soft damp mossy-loam outer shoulder blending into the Nordic ground
        float shoulderY = y - 0.004f;
        float shoulderH = thickness * 0.62f;
        HexMeshBuilder.AddHexCap(surface, hub with { Y = shoulderY }, radius: 0.39f, shoulderY, shoulderY + shoulderH, DirtShoulderTop, DirtShoulderSide);
        // Main warm trodden damp-earth clearing hub
        HexMeshBuilder.AddHexCap(surface, hub, radius: 0.31f, y, y + thickness, DirtTrailTop, DirtTrailSide);
        // Subtle compacted sandy-ochre central footpath patch
        HexMeshBuilder.AddHexCap(surface, hub, radius: 0.175f, y + thickness, y + thickness + 0.004f, DirtFootpathCore, DirtTrailTop);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = tileTop + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
            var end = new Vector3(edgeMid.X, y, edgeMid.Z);
            Vector3 mid = hub.Lerp(end, 0.52f);
            Vector3 segDir = (end - hub);
            segDir.Y = 0.0f;
            float segLen = segDir.Length();
            if (segLen > 0.001f)
            {
                Vector3 perp = new(-segDir.Z / segLen, 0.0f, segDir.X / segLen);
                int dirBit = (int)dir;
                float bend = ((((hash >> (8 + dirBit * 3)) & 0x07u) / 7.0f) - 0.5f) * 0.095f;
                mid += perp * bend;
            }

            Vector3 midShoulder = mid with { Y = shoulderY };
            Vector3 endShoulder = end with { Y = shoulderY };
            HexMeshBuilder.AddRibbonSegment(surface, hub with { Y = shoulderY }, midShoulder, halfWidth: 0.33f, shoulderH, DirtShoulderTop, DirtShoulderSide);
            HexMeshBuilder.AddRibbonSegment(surface, midShoulder, endShoulder, halfWidth: 0.31f, shoulderH, DirtShoulderTop, DirtShoulderSide);

            HexMeshBuilder.AddRibbonSegment(surface, hub, mid, halfWidth: 0.25f, thickness, DirtTrailTop, DirtTrailSide);
            HexMeshBuilder.AddRibbonSegment(surface, mid, end, halfWidth: 0.24f, thickness, DirtTrailTop, DirtTrailSide);

            float coreY = y + thickness + 0.001f;
            HexMeshBuilder.AddRibbonSegment(surface, hub with { Y = coreY }, mid with { Y = coreY }, halfWidth: 0.125f, 0.003f, DirtFootpathCore, DirtTrailTop);
            HexMeshBuilder.AddRibbonSegment(surface, mid with { Y = coreY }, end with { Y = coreY }, halfWidth: 0.115f, 0.003f, DirtFootpathCore, DirtTrailTop);
        }

        // Small weathered stepping pebbles along the mossy trail verge
        int pebbleCount = 2 + (int)(hash & 1u);
        for (int i = 0; i < pebbleCount; i++)
        {
            float angle = (((hash >> (16 + i * 5)) & 0x1Fu) / 31.0f) * MathF.Tau;
            float dist = 0.30f + ((((hash >> (6 + i * 4)) & 0x0Fu) / 15.0f) * 0.18f);
            float sx = 0.045f + ((((hash >> (i * 3)) & 0x07u) / 7.0f) * 0.035f);
            float sy = 0.022f + ((((hash >> (3 + i * 3)) & 0x07u) / 7.0f) * 0.018f);
            Vector3 p = new(tileTop.X + MathF.Cos(angle) * dist, y + (sy * 0.35f), tileTop.Z + MathF.Sin(angle) * dist);
            HexMeshBuilder.AddBox(surface, p, new Vector3(sx, sy, sx * 0.82f), DirtPebbleLight, DirtPebbleDark);
        }
    }

    private static void AddPreIndustrialClearingPad3D(SurfaceTool surface, Vector3 tileTop)
    {
        float y = tileTop.Y + 0.004f;
        HexMeshBuilder.AddHexCap(surface, tileTop with { Y = y }, radius: CityHexRadius * 0.92f, y, y + 0.010f, DirtShoulderTop, DirtShoulderSide);
        HexMeshBuilder.AddHexCap(surface, tileTop with { Y = y + 0.010f }, radius: CityHexRadius * 0.74f, y + 0.010f, y + 0.018f, DirtClearingPadTop, DirtClearingPadSide);
    }

    /// <summary>
    /// Frames the City clearing with real CC0 Style 4 Nordic spruces (<c>cc0_style4_nordic_pine.glb</c>)
    /// and mossy granite boulders (<c>cc0_style4_mossy_boulder.glb</c>) via GPU <see cref="MultiMeshInstance3D"/>.
    /// Returns <see langword="true"/> if native CC0 spruces were attached.
    /// </summary>
    private static bool PopulateStyle4NatureFraming(Node3D natureRoot, CityMap cityMap)
    {
        bool hasPine = PropGlbMeshLibrary.TryGetNativePbrVariant("cc0_style4_nordic_pine", out Mesh pineMesh) &&
                       pineMesh.GetSurfaceCount() > 0;
        bool hasBoulder = PropGlbMeshLibrary.TryGetNativePbrVariant("cc0_style4_mossy_boulder", out Mesh boulderMesh) &&
                          boulderMesh.GetSurfaceCount() > 0;
        if (!hasPine && !hasBoulder)
        {
            return false;
        }

        Vector3 townCenter = HexGridLayout.GetHexCenter(cityMap.TownHallCoord, CityHexRadius);
        var pineTransforms = new List<Transform3D>();
        var pineColors = new List<Color>();
        var boulderTransforms = new List<Transform3D>();
        var boulderColors = new List<Color>();

        Aabb pineAabb = hasPine ? pineMesh.GetAabb() : default;
        float pineRawH = MathF.Max(0.1f, pineAabb.Size.Y);
        Aabb boulderAabb = hasBoulder ? boulderMesh.GetAabb() : default;
        float boulderRawH = MathF.Max(0.1f, boulderAabb.Size.Y);

        int width = cityMap.Dimensions.Width;
        int height = cityMap.Dimensions.Height;
        int margin = ApronMargin + 1;

        for (int row = -margin; row < height + margin; row++)
        {
            for (int col = -margin; col < width + margin; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, CityHexRadius);
                bool inBounds = cityMap.Dimensions.IsOffsetInBounds(col, row);
                uint rng = unchecked((uint)((col * 83492791) ^ (row * unchecked((int)2971215073U)) ^ unchecked((int)cityMap.CitySeed.Value)));
                if (rng == 0u) rng = 0x9E3779B9u;

                float baseY = inBounds ? GroundElevation3D : 0.09f;

                if (inBounds)
                {
                    CityTileState tile = cityMap.GetTile(col, row);
                    if (tile.HasRoad ||
                        tile.Zone != CityZoneKind.None ||
                        tile.Landmark != CityLandmarkKind.None ||
                        cityMap.HasQueuedItemAt(coord))
                    {
                        continue;
                    }
                }

                float dx = center.X - townCenter.X;
                float dz = center.Z - townCenter.Z;
                float distFromCenter = MathF.Sqrt((dx * dx) + (dz * dz));

                // Keep inner village clearing open for the Ur-Siedlung + dirt trail + early districts
                if (distFromCenter < 3.05f)
                {
                    continue;
                }

                // Keep south-facing camera sightline corridor right in front of the Ur-Siedlung clean
                bool inCameraCorridor = MathF.Abs(dx) < 2.6f && dz > 0.5f && dz < 6.4f;

                // Place mossy granite boulders near the clearing perimeter and outer woods
                if (hasBoulder)
                {
                    float boulderChance = !inBounds ? 0.42f : (distFromCenter < 5.2f ? 0.36f : 0.24f);
                    if (!inCameraCorridor && NextUnitFloat(ref rng) < boulderChance)
                    {
                        float ox = (NextUnitFloat(ref rng) - 0.5f) * 0.92f;
                        float oz = (NextUnitFloat(ref rng) - 0.5f) * 0.92f;
                        float targetH = 0.26f + (NextUnitFloat(ref rng) * 0.36f);
                        float s = targetH / boulderRawH;
                        float sy = s * (0.76f + (NextUnitFloat(ref rng) * 0.32f));
                        float yaw = NextUnitFloat(ref rng) * MathF.Tau;
                        float tiltX = (NextUnitFloat(ref rng) - 0.5f) * 0.14f;
                        float tiltZ = (NextUnitFloat(ref rng) - 0.5f) * 0.14f;
                        Basis basis = Basis.FromEuler(new Vector3(tiltX, yaw, tiltZ)).Scaled(new Vector3(s, sy, s));
                        float y = baseY - (boulderAabb.Position.Y * sy) - 0.04f;
                        boulderTransforms.Add(new Transform3D(basis, new Vector3(center.X + ox, y, center.Z + oz)));
                        float shade = 0.80f + (NextUnitFloat(ref rng) * 0.20f);
                        boulderColors.Add(new Color(shade * 0.94f, shade * 0.98f, shade * 0.92f));
                    }
                }

                // Place Nordic spruces framing the clearing and filling the outer forest apron
                if (hasPine && !inCameraCorridor)
                {
                    int treeCount;
                    if (!inBounds)
                    {
                        treeCount = 2 + (NextUnitFloat(ref rng) < 0.55f ? 1 : 0);
                    }
                    else if (distFromCenter < 4.55f)
                    {
                        treeCount = NextUnitFloat(ref rng) < 0.26f ? 1 : 0;
                    }
                    else if (distFromCenter < 6.40f)
                    {
                        treeCount = NextUnitFloat(ref rng) < 0.65f ? 1 : 0;
                    }
                    else
                    {
                        treeCount = 1 + (NextUnitFloat(ref rng) < 0.62f ? 1 : 0);
                    }

                    for (int t = 0; t < treeCount; t++)
                    {
                        float ox = (NextUnitFloat(ref rng) - 0.5f) * 1.15f;
                        float oz = (NextUnitFloat(ref rng) - 0.5f) * 1.15f;
                        float wx = center.X + ox;
                        float wz = center.Z + oz;

                        // Never let a jittered tree intrude on the central clearing
                        float treeDist = MathF.Sqrt(((wx - townCenter.X) * (wx - townCenter.X)) + ((wz - townCenter.Z) * (wz - townCenter.Z)));
                        if (treeDist < 3.15f)
                        {
                            continue;
                        }

                        float targetH = (!inBounds ? 1.48f : 1.18f) + (NextUnitFloat(ref rng) * 0.78f);
                        float s = targetH / pineRawH;
                        float sy = s * (0.92f + (NextUnitFloat(ref rng) * 0.22f));
                        float yaw = NextUnitFloat(ref rng) * MathF.Tau;
                        float tiltX = (NextUnitFloat(ref rng) - 0.5f) * 0.06f;
                        float tiltZ = (NextUnitFloat(ref rng) - 0.5f) * 0.06f;
                        Basis basis = Basis.FromEuler(new Vector3(tiltX, yaw, tiltZ)).Scaled(new Vector3(s, sy, s));
                        float y = baseY - (pineAabb.Position.Y * sy) - 0.04f;
                        pineTransforms.Add(new Transform3D(basis, new Vector3(wx, y, wz)));

                        float shade = 0.74f + (NextUnitFloat(ref rng) * 0.24f);
                        pineColors.Add(new Color(shade * 0.86f, shade * 0.96f, shade * 0.86f));
                    }
                }
            }
        }

        if (hasPine && pineTransforms.Count > 0)
        {
            natureRoot.AddChild(CreateNatureMultiMesh("CityNordicSpruceForest", pineMesh, pineTransforms, pineColors));
        }

        if (hasBoulder && boulderTransforms.Count > 0)
        {
            natureRoot.AddChild(CreateNatureMultiMesh("CityMossyBoulders", boulderMesh, boulderTransforms, boulderColors));
        }

        return hasPine && pineTransforms.Count > 0;
    }

    private static MultiMeshInstance3D CreateNatureMultiMesh(
        string name,
        Mesh mesh,
        List<Transform3D> transforms,
        List<Color> colors)
    {
        var mm = new MultiMesh
        {
            Mesh = mesh,
            TransformFormat = MultiMesh.TransformFormatEnum.Transform3D,
            UseColors = true,
            InstanceCount = transforms.Count,
        };

        var minB = new Vector3(float.PositiveInfinity, float.PositiveInfinity, float.PositiveInfinity);
        var maxB = new Vector3(float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity);

        for (int i = 0; i < transforms.Count; i++)
        {
            mm.SetInstanceTransform(i, transforms[i]);
            mm.SetInstanceColor(i, colors[i]);
            Vector3 o = transforms[i].Origin;
            minB = new Vector3(MathF.Min(minB.X, o.X), MathF.Min(minB.Y, o.Y), MathF.Min(minB.Z, o.Z));
            maxB = new Vector3(MathF.Max(maxB.X, o.X), MathF.Max(maxB.Y, o.Y), MathF.Max(maxB.Z, o.Z));
        }

        return new MultiMeshInstance3D
        {
            Name = name,
            Multimesh = mm,
            CustomAabb = new Aabb(minB - new Vector3(2.0f, 1.0f, 2.0f), (maxB - minB) + new Vector3(4.0f, 4.5f, 4.0f)),
            CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
        };
    }

    private static float NextUnitFloat(ref uint state)
    {
        state ^= state << 13;
        state ^= state >> 17;
        state ^= state << 5;
        return (state & 0x00FFFFFFu) / 16777216.0f;
    }
}
