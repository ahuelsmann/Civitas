using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void CollectJungleTileFlora(
        List<TreePlacement> jungleCanopyTarget,
        List<TreePlacement> jungleEmergentTarget,
        List<TreePlacement> junglePalmTarget,
        List<TreePlacement> jungleFernTarget,
        ContinuousTerrainField field,
        Vector3 hexCenter,
        float hexRadius,
        int seed,
        bool leaveCenterClear,
        ReadOnlySpan<bool> neighborIsWoodland,
        bool hasWoodlandNeighbor,
        TerrainVariant variant)
    {
        uint rng = unchecked((uint)(seed ^ 0x3A17)) | 1u;
        int canopyCount = leaveCenterClear ? 22 : (hasWoodlandNeighbor ? 28 : 22);
        float maxR = hasWoodlandNeighbor ? hexRadius * 1.04f : hexRadius * 0.76f;
        float baseAngle = ((rng & 0xFF) / 255.0f) * MathF.Tau;

        for (int i = 0; i < canopyCount; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 747796405u));
            float frac = (i + 0.35f) / canopyCount;
            float r = maxR * MathF.Sqrt(frac);
            if (leaveCenterClear && r < hexRadius * 0.36f)
            {
                continue;
            }

            float angleJitter = ((((rng >> 8) & 0xFF) / 255.0f) - 0.5f) * 0.40f;
            float angle = baseAngle + (i * 2.3999632f) + angleJitter;
            float dx = MathF.Cos(angle) * r;
            float dz = MathF.Sin(angle) * r;
            if (hasWoodlandNeighbor && r > hexRadius * 0.72f && !IsWoodlandBoundaryDirection(dx, dz, neighborIsWoodland))
            {
                continue;
            }

            float wx = hexCenter.X + dx;
            float wz = hexCenter.Z + dz;
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 1.45f)
            {
                continue;
            }

            float worldHeight = MathF.Max(1.0f, (field.Dimensions.Height - 1) * field.RowSpacing);
            ContinuousTerrainField.EarthWoodlandSample wInfo = ContinuousTerrainField.EvaluateEarthWoodlandInfo(
                wx, wz, field.WrapPeriodX, worldHeight, wy);
            if (hasWoodlandNeighbor && (((rng >> 24) & 0xFFu) / 255.0f) < (wInfo.ClearingMask * 0.94f))
            {
                continue;
            }

            bool isEmergentKapok = ((i + variant.Index) % 6 == 0) && ((rng & 3u) != 0u);
            bool isPalm = !isEmergentKapok && (((i + variant.Index) % 4 == 0) || ((rng & 7u) == 0u));
            float baseH = isEmergentKapok ? 1.22f : 0.70f;
            const float spanH = 0.76f;
            float scaleH = baseH + (((rng >> 16) & 0x3F) / 63.0f * spanH);
            float scaleW = 0.82f + (((rng >> 22) & 0x3F) / 63.0f * 0.58f);
            float yaw = ((rng >> 10) & 0xFF) / 255.0f * MathF.Tau;
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(scaleW, scaleH, scaleW));
            var xform = new Transform3D(basis, new Vector3(wx, wy - 0.018f, wz));

            Color canopyColor = isEmergentKapok
                ? ((rng & 1u) == 0u ? Color.FromHtml("#BFA33A") : Color.FromHtml("#8EAD3C"))
                : isPalm
                    ? ResolveJunglePalmTint(rng)
                    : ResolveBroadleafTint(rng, isJungle: true, wInfo.AutumnBias);
            var placement = new TreePlacement
            {
                Transform = xform,
                FoliageColor = canopyColor,
                TrunkColor = ResolveTrunkTint(rng),
            };

            if (isEmergentKapok)
            {
                jungleEmergentTarget.Add(placement);
            }
            else if (isPalm)
            {
                junglePalmTarget.Add(placement);
            }
            else
            {
                jungleCanopyTarget.Add(placement);
            }
        }

        // Giant tropical undergrowth ferns carpeting the jungle floor.
        int fernCount = leaveCenterClear ? 8 : 13;
        for (int i = 0; i < fernCount; i++)
        {
            rng = NextHash(rng ^ ((uint)i * 2246822519u));
            float r = hexRadius * (0.14f + (0.64f * MathF.Sqrt((i + 0.5f) / fernCount)));
            if (leaveCenterClear && r < hexRadius * 0.36f)
            {
                continue;
            }

            float angle = baseAngle + (i * 2.3999632f) + 0.7f;
            float wx = hexCenter.X + (MathF.Cos(angle) * r);
            float wz = hexCenter.Z + (MathF.Sin(angle) * r);
            if (!field.IsDryLand(wx, wz))
            {
                continue;
            }

            float wy = field.SampleSurfaceHeight(wx, wz);
            if (wy > 1.45f)
            {
                continue;
            }

            float fScale = 0.85f + (((rng >> 12) & 0x3F) / 63.0f * 0.55f);
            float yaw = ((rng >> 4) & 0xFF) / 255.0f * MathF.Tau;
            var basis = Basis.Identity.Rotated(Vector3.Up, yaw).Scaled(new Vector3(fScale, fScale, fScale));
            jungleFernTarget.Add(new TreePlacement
            {
                Transform = new Transform3D(basis, new Vector3(wx, wy - 0.010f, wz)),
                FoliageColor = ResolveJungleFernTint(rng),
                TrunkColor = Color.FromHtml("#2E5C27"),
            });
        }
    }

    private static Color ResolveJunglePalmTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#4B9436"),
            1 => Color.FromHtml("#5CA13D"),
            2 => Color.FromHtml("#3A7D2E"),
            _ => Color.FromHtml("#68A642"),
        };

    private static Color ResolveJungleFernTint(uint rng) =>
        (rng & 3) switch
        {
            0 => Color.FromHtml("#33802D"),
            1 => Color.FromHtml("#459436"),
            2 => Color.FromHtml("#296A26"),
            _ => Color.FromHtml("#58A23B"),
        };
}
