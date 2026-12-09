using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Sites;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client;

internal sealed partial class Symbolic2DBadgeLibrary
{
    private static Color SampleResourceBadge(float x, float y, float aa, Color accent, ResourceKind kind)
    {
        float r = MathF.Sqrt((x * x) + (y * y));
        var result = new Color(0.0f, 0.0f, 0.0f, 0.0f);

        float haloT = MathF.Max(0.0f, 1.0f - MathF.Abs(r - 0.74f) / 0.16f);
        result = BlendOver(result, new Color(accent.R, accent.G, accent.B, haloT * haloT * 0.42f));

        float fillMask = SmoothCoverage(r - 0.68f, aa);
        result = BlendOver(result, new Color(MedallionCore.R, MedallionCore.G, MedallionCore.B, fillMask * 0.94f));

        float ringMask = SmoothCoverage(MathF.Abs(r - 0.69f) - 0.055f, aa);
        result = BlendOver(result, new Color(accent.R, accent.G, accent.B, ringMask));

        float glyphMask = kind switch
        {
            ResourceKind.Food => MathF.Max(
                SmoothCoverage(SdSegment(x, y, 0.0f, 0.34f, 0.0f, -0.34f) - 0.045f, aa),
                MathF.Max(
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, -0.22f, -0.02f, 0.0f, 0.14f), aa),
                    SmoothCoverage(SdTriangle(x, y, 0.0f, -0.36f, 0.22f, -0.02f, 0.0f, 0.14f), aa))),
            ResourceKind.Materials => MathF.Max(
                SmoothCoverage(SdSegment(x, y, -0.24f, 0.28f, 0.22f, -0.18f) - 0.055f, aa),
                SmoothCoverage(SdSegment(x, y, -0.08f, -0.30f, 0.30f, 0.08f) - 0.065f, aa)),
            ResourceKind.Energy => MathF.Max(
                SmoothCoverage(SdTriangle(x, y, 0.08f, -0.36f, -0.22f, 0.04f, 0.06f, 0.04f), aa),
                SmoothCoverage(SdTriangle(x, y, -0.06f, 0.0f, 0.22f, 0.0f, -0.08f, 0.36f), aa)),
            ResourceKind.SpaceMetals => SmoothCoverage(SdDiamond(x, y, 0.32f, 0.32f), aa),
            ResourceKind.FusionFuel => MathF.Max(
                SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.14f), aa),
                SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.34f)) - 0.04f, aa)),
            _ => MathF.Max(
                SmoothCoverage(SdDiamond(x, y, 0.36f, 0.16f), aa),
                SmoothCoverage(SdDiamond(x, y, 0.16f, 0.36f), aa)),
        };

        if (glyphMask > 0.0f)
        {
            result = BlendOver(result, new Color(IconWhite.R, IconWhite.G, IconWhite.B, glyphMask));
        }

        return result;
    }

    private static float MaskSettlerWagon(float x, float y, float aa)
    {
        // Wagon wheel centered slightly left-low + mast and flag rising upper-right
        float cx = -0.05f;
        float cy = 0.08f;
        float distWheel = MathF.Sqrt(((x - cx) * (x - cx)) + ((y - cy) * (y - cy)));
        float rim = SmoothCoverage(MathF.Abs(distWheel - 0.33f) - 0.052f, aa);
        float hub = SmoothCoverage(distWheel - 0.095f, aa);

        float spokes = 0.0f;
        for (int i = 0; i < 4; i++)
        {
            float a = i * (MathF.PI * 0.25f);
            float dx = MathF.Cos(a) * 0.32f;
            float dy = MathF.Sin(a) * 0.32f;
            spokes = MathF.Max(spokes, SmoothCoverage(SdSegment(x, y, cx - dx, cy - dy, cx + dx, cy + dy) - 0.032f, aa));
        }

        // Flag mast + pennant on upper right
        float mast = SmoothCoverage(SdSegment(x, y, 0.26f, -0.44f, 0.26f, 0.34f) - 0.036f, aa);
        float flag = SmoothCoverage(SdTriangle(x, y, 0.26f, -0.44f, 0.50f, -0.32f, 0.26f, -0.20f), aa);

        return MathF.Max(MathF.Max(rim, hub), MathF.Max(spokes, MathF.Max(mast, flag)));
    }

    private static float MaskPioneerCamp(float x, float y, float aa)
    {
        // Tent outer silhouette minus triangular doorway cutout + peak pole/flag
        float tentOuter = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.22f, -0.42f, 0.36f, 0.42f, 0.36f), aa);
        float doorCutout = SmoothCoverage(SdTriangle(x, y, 0.0f, 0.06f, -0.15f, 0.38f, 0.15f, 0.38f), aa);
        float tentBody = Math.Clamp(tentOuter - doorCutout, 0.0f, 1.0f);

        float pole = SmoothCoverage(SdSegment(x, y, 0.0f, -0.46f, 0.0f, -0.18f) - 0.032f, aa);
        float flag = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, 0.26f, -0.36f, 0.0f, -0.26f), aa);
        float baseLine = SmoothCoverage(SdSegment(x, y, -0.46f, 0.36f, 0.46f, 0.36f) - 0.032f, aa);

        return MathF.Max(MathF.Max(tentBody, baseLine), MathF.Max(pole, flag));
    }

    private static float MaskAncientCity(float x, float y, float aa)
    {
        // 8-tooth citadel gear ring with hollow ring and 5-pointed star core
        float r = MathF.Sqrt((x * x) + (y * y));
        float angle = MathF.Atan2(y, x);
        float teeth = 0.0f;
        for (int i = 0; i < 8; i++)
        {
            float a = i * (MathF.Tau / 8.0f);
            float tx = MathF.Cos(a) * 0.40f;
            float ty = MathF.Sin(a) * 0.40f;
            teeth = MathF.Max(teeth, SmoothCoverage(SdCircle(x, y, tx, ty, 0.105f), aa));
        }

        float gearOuter = SmoothCoverage(r - 0.39f, aa);
        float gearInnerCut = SmoothCoverage(r - 0.24f, aa);
        float gearRing = Math.Clamp(MathF.Max(gearOuter, teeth) - gearInnerCut, 0.0f, 1.0f);

        // 5-pointed star in the center
        float starAngle = MathF.Abs(((angle + MathF.PI * 0.5f) % (MathF.Tau / 5.0f)) - (MathF.PI / 5.0f));
        float starBound = 0.145f + (0.085f * MathF.Cos(starAngle * 2.5f));
        float star = SmoothCoverage(r - starBound, aa);

        return MathF.Max(gearRing, star);
    }

    private static float MaskBorderCrossing(float x, float y, float aa)
    {
        // Central checkpoint gate line | flanked by >> and << chevrons
        float centerBar = SmoothCoverage(SdSegment(x, y, 0.0f, -0.38f, 0.0f, 0.38f) - 0.042f, aa);

        float leftOuter = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.44f, -0.22f, -0.24f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, -0.44f, 0.22f, -0.24f, 0.0f) - 0.042f, aa));
        float leftInner = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.26f, -0.22f, -0.09f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, -0.26f, 0.22f, -0.09f, 0.0f) - 0.042f, aa));

        float rightOuter = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.44f, -0.22f, 0.24f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.44f, 0.22f, 0.24f, 0.0f) - 0.042f, aa));
        float rightInner = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.26f, -0.22f, 0.09f, 0.0f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.26f, 0.22f, 0.09f, 0.0f) - 0.042f, aa));

        return MathF.Max(centerBar, MathF.Max(MathF.Max(leftOuter, leftInner), MathF.Max(rightOuter, rightInner)));
    }

    private static float MaskSpaceProbe(float x, float y, float aa)
    {
        // Tilted satellite dish facing upper-right + tripod stand + 2 signal wave arcs
        float dish = SmoothCoverage(SdCircle(x, y, -0.06f, 0.06f, 0.29f), aa);
        float dishCut = SmoothCoverage(SdCircle(x, y, 0.14f, -0.14f, 0.30f), aa);
        float dishBowl = Math.Clamp(dish - dishCut, 0.0f, 1.0f);

        float stem = SmoothCoverage(SdSegment(x, y, -0.06f, 0.06f, 0.14f, -0.14f) - 0.032f, aa);
        float tip = SmoothCoverage(SdCircle(x, y, 0.15f, -0.15f, 0.055f), aa);
        float baseStand = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.14f, 0.24f, -0.28f, 0.42f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, -0.02f, 0.24f, 0.08f, 0.42f) - 0.036f, aa));

        float rWave = MathF.Sqrt(((x - 0.15f) * (x - 0.15f)) + ((y + 0.15f) * (y + 0.15f)));
        float upperRightSector = (x > 0.05f && y < -0.02f) ? 1.0f : 0.0f;
        float arc1 = SmoothCoverage(MathF.Abs(rWave - 0.16f) - 0.028f, aa) * upperRightSector;
        float arc2 = SmoothCoverage(MathF.Abs(rWave - 0.30f) - 0.028f, aa) * upperRightSector;

        return MathF.Max(MathF.Max(dishBowl, baseStand), MathF.Max(MathF.Max(stem, tip), MathF.Max(arc1, arc2)));
    }

    private static float MaskSpaceport(float x, float y, float aa)
    {
        float nose = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, -0.14f, -0.12f, 0.14f, -0.12f), aa);
        float body = SmoothCoverage(SdBox(x, y - 0.08f, 0.13f, 0.22f), aa);
        float leftFin = SmoothCoverage(SdTriangle(x, y, -0.13f, 0.08f, -0.32f, 0.36f, -0.13f, 0.30f), aa);
        float rightFin = SmoothCoverage(SdTriangle(x, y, 0.13f, 0.08f, 0.32f, 0.36f, 0.13f, 0.30f), aa);
        float pad = SmoothCoverage(SdSegment(x, y, -0.38f, 0.38f, 0.38f, 0.38f) - 0.035f, aa);
        return MathF.Max(MathF.Max(nose, body), MathF.Max(MathF.Max(leftFin, rightFin), pad));
    }

    private static float MaskJumpGate(float x, float y, float aa)
    {
        float r = MathF.Sqrt((x * x) + (y * y));
        float ring = SmoothCoverage(MathF.Abs(r - 0.28f) - 0.045f, aa);

        float top = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.12f, -0.36f, 0.0f, -0.48f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, 0.12f, -0.36f, 0.0f, -0.48f) - 0.036f, aa));
        float bottom = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.12f, 0.36f, 0.0f, 0.48f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, 0.12f, 0.36f, 0.0f, 0.48f) - 0.036f, aa));
        float left = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.36f, -0.12f, -0.48f, 0.0f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, -0.36f, 0.12f, -0.48f, 0.0f) - 0.036f, aa));
        float right = MathF.Max(
            SmoothCoverage(SdSegment(x, y, 0.36f, -0.12f, 0.48f, 0.0f) - 0.036f, aa),
            SmoothCoverage(SdSegment(x, y, 0.36f, 0.12f, 0.48f, 0.0f) - 0.036f, aa));

        return MathF.Max(ring, MathF.Max(MathF.Max(top, bottom), MathF.Max(left, right)));
    }

    private static float MaskColonyShip(float x, float y, float aa)
    {
        float hull = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, -0.24f, 0.32f, 0.24f, 0.32f), aa);
        float notch = SmoothCoverage(SdTriangle(x, y, 0.0f, 0.14f, -0.12f, 0.36f, 0.12f, 0.36f), aa);
        float leftWing = SmoothCoverage(SdTriangle(x, y, -0.16f, -0.02f, -0.42f, 0.38f, -0.20f, 0.30f), aa);
        float rightWing = SmoothCoverage(SdTriangle(x, y, 0.16f, -0.02f, 0.42f, 0.38f, 0.20f, 0.30f), aa);
        return MathF.Max(Math.Clamp(hull - notch, 0.0f, 1.0f), MathF.Max(leftWing, rightWing));
    }

    private static float MaskCityTownHall(float x, float y, float aa)
    {
        float dome = SmoothCoverage(SdCircle(x, y, 0.0f, -0.08f, 0.24f), aa);
        float body = SmoothCoverage(SdBox(x, y - 0.16f, 0.36f, 0.18f), aa);
        float baseStep = SmoothCoverage(SdBox(x, y - 0.36f, 0.44f, 0.06f), aa);
        float spire = SmoothCoverage(SdSegment(x, y, 0.0f, -0.46f, 0.0f, -0.26f) - 0.032f, aa);
        return MathF.Max(MathF.Max(dome, body), MathF.Max(baseStep, spire));
    }

    private static float MaskCityGranary(float x, float y, float aa)
    {
        float leftSilo = SmoothCoverage(SdBox(x + 0.18f, y - 0.08f, 0.12f, 0.26f), aa);
        float rightSilo = SmoothCoverage(SdBox(x - 0.18f, y - 0.08f, 0.12f, 0.26f), aa);
        float leftCap = SmoothCoverage(SdCircle(x, y, -0.18f, -0.18f, 0.12f), aa);
        float rightCap = SmoothCoverage(SdCircle(x, y, 0.18f, -0.18f, 0.12f), aa);
        float barn = SmoothCoverage(SdBox(x, y - 0.20f, 0.20f, 0.14f), aa);
        return MathF.Max(MathF.Max(leftSilo, rightSilo), MathF.Max(MathF.Max(leftCap, rightCap), barn));
    }

    private static float MaskCityMarketplace(float x, float y, float aa)
    {
        float roof = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.34f, -0.42f, -0.04f, 0.42f, -0.04f), aa);
        float stall = SmoothCoverage(SdBox(x, y - 0.16f, 0.34f, 0.18f), aa);
        float coin = SmoothCoverage(SdCircle(x, y, 0.0f, 0.16f, 0.10f), aa);
        return MathF.Max(roof, Math.Clamp(stall - coin, 0.0f, 1.0f));
    }

    private static float MaskCityBarracks(float x, float y, float aa)
    {
        float shield = SmoothCoverage(SdBox(x, y - 0.02f, 0.30f, 0.24f), aa);
        float leftTower = SmoothCoverage(SdBox(x + 0.28f, y + 0.14f, 0.10f, 0.18f), aa);
        float rightTower = SmoothCoverage(SdBox(x - 0.28f, y + 0.14f, 0.10f, 0.18f), aa);
        return MathF.Max(shield, MathF.Max(leftTower, rightTower));
    }

    private static float MaskCityUniversity(float x, float y, float aa)
    {
        float cap = SmoothCoverage(SdDiamond(x, y + 0.14f, 0.42f, 0.20f), aa);
        float stem = SmoothCoverage(SdBox(x, y - 0.14f, 0.22f, 0.18f), aa);
        float tassel = SmoothCoverage(SdSegment(x, y, 0.32f, -0.14f, 0.36f, 0.14f) - 0.03f, aa);
        return MathF.Max(cap, MathF.Max(stem, tassel));
    }

    private static float MaskCityPowerPlant(float x, float y, float aa)
    {
        float towerL = SmoothCoverage(SdBox(x + 0.20f, y - 0.12f, 0.12f, 0.24f), aa);
        float towerR = SmoothCoverage(SdBox(x - 0.20f, y - 0.12f, 0.12f, 0.24f), aa);
        float bolt = MathF.Max(
            SmoothCoverage(SdTriangle(x, y, 0.08f, -0.44f, -0.16f, -0.06f, 0.06f, -0.06f), aa),
            SmoothCoverage(SdTriangle(x, y, -0.06f, -0.10f, 0.16f, -0.10f, -0.08f, 0.28f), aa));
        return MathF.Max(bolt, MathF.Max(towerL, towerR));
    }

    private static float MaskSiteOutpost(float x, float y, float aa)
    {
        float tower = SmoothCoverage(SdBox(x + 0.08f, y - 0.06f, 0.12f, 0.28f), aa);
        float roof = SmoothCoverage(SdTriangle(x, y, -0.08f, -0.40f, -0.26f, -0.20f, 0.10f, -0.20f), aa);
        float mast = SmoothCoverage(SdSegment(x, y, 0.22f, -0.38f, 0.22f, 0.34f) - 0.030f, aa);
        float flag = SmoothCoverage(SdTriangle(x, y, 0.22f, -0.38f, 0.44f, -0.28f, 0.22f, -0.18f), aa);
        float baseLine = SmoothCoverage(SdSegment(x, y, -0.38f, 0.36f, 0.38f, 0.36f) - 0.032f, aa);
        return MathF.Max(MathF.Max(tower, roof), MathF.Max(MathF.Max(mast, flag), baseLine));
    }

    private static float MaskSiteSmallCity(float x, float y, float aa)
    {
        float leftTower = SmoothCoverage(SdBox(x + 0.16f, y - 0.08f, 0.12f, 0.26f), aa);
        float rightTower = SmoothCoverage(SdBox(x - 0.16f, y - 0.14f, 0.12f, 0.20f), aa);
        float leftRoof = SmoothCoverage(SdTriangle(x, y, -0.16f, -0.34f, -0.32f, -0.16f, 0.0f, -0.16f), aa);
        float rightRoof = SmoothCoverage(SdTriangle(x, y, 0.16f, -0.24f, 0.0f, -0.06f, 0.32f, -0.06f), aa);
        float plinth = SmoothCoverage(SdSegment(x, y, -0.40f, 0.36f, 0.40f, 0.36f) - 0.034f, aa);
        return MathF.Max(MathF.Max(leftTower, rightTower), MathF.Max(MathF.Max(leftRoof, rightRoof), plinth));
    }

    private static float MaskSiteLargeCity(float x, float y, float aa)
    {
        float centerTower = SmoothCoverage(SdBox(x, y - 0.04f, 0.14f, 0.30f), aa);
        float spire = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.46f, -0.14f, -0.24f, 0.14f, -0.24f), aa);
        float leftWing = SmoothCoverage(SdBox(x + 0.26f, y - 0.14f, 0.10f, 0.20f), aa);
        float rightWing = SmoothCoverage(SdBox(x - 0.26f, y - 0.14f, 0.10f, 0.20f), aa);
        float plinth = SmoothCoverage(SdSegment(x, y, -0.44f, 0.36f, 0.44f, 0.36f) - 0.036f, aa);
        return MathF.Max(MathF.Max(centerTower, spire), MathF.Max(MathF.Max(leftWing, rightWing), plinth));
    }

    private static float MaskSiteBorderPost(float x, float y, float aa)
    {
        float gateL = SmoothCoverage(SdBox(x + 0.24f, y - 0.04f, 0.08f, 0.30f), aa);
        float gateR = SmoothCoverage(SdBox(x - 0.24f, y - 0.04f, 0.08f, 0.30f), aa);
        float lintel = SmoothCoverage(SdBox(x, y + 0.24f, 0.34f, 0.07f), aa);
        float barrier = SmoothCoverage(SdSegment(x, y, -0.38f, 0.08f, 0.38f, -0.04f) - 0.038f, aa);
        return MathF.Max(MathF.Max(gateL, gateR), MathF.Max(lintel, barrier));
    }

    private static float MaskSiteIndustrialDistrict(float x, float y, float aa)
    {
        float hall = SmoothCoverage(SdBox(x, y - 0.18f, 0.36f, 0.16f), aa);
        float sawL = SmoothCoverage(SdTriangle(x, y, -0.22f, -0.14f, -0.36f, 0.04f, 0.0f, 0.04f), aa);
        float sawR = SmoothCoverage(SdTriangle(x, y, 0.06f, -0.14f, -0.06f, 0.04f, 0.24f, 0.04f), aa);
        float stack1 = SmoothCoverage(SdBox(x - 0.22f, y + 0.18f, 0.055f, 0.20f), aa);
        float stack2 = SmoothCoverage(SdBox(x - 0.34f, y + 0.14f, 0.055f, 0.16f), aa);
        return MathF.Max(MathF.Max(hall, MathF.Max(sawL, sawR)), MathF.Max(stack1, stack2));
    }

    private static float MaskSiteSecretResearchFacility(float x, float y, float aa)
    {
        // Area 51: stealth geodesic dome + orbital ring + central beacon core
        float dome = SmoothCoverage(SdCircle(x, y, 0.0f, 0.10f, 0.24f), aa);
        float baseBar = SmoothCoverage(SdBox(x, y - 0.26f, 0.38f, 0.07f), aa);
        float rOrbit = MathF.Sqrt((x * x) + ((y + 0.08f) * (y + 0.08f) * 2.4f));
        float orbitRing = SmoothCoverage(MathF.Abs(rOrbit - 0.40f) - 0.035f, aa);
        float needle = SmoothCoverage(SdSegment(x, y, 0.0f, -0.44f, 0.0f, -0.12f) - 0.028f, aa);
        return MathF.Max(MathF.Max(dome, baseBar), MathF.Max(orbitRing, needle));
    }

    private static float MaskSiteIntelligenceHeadquarters(float x, float y, float aa)
    {
        // Surveillance diamond + iris ring + pupil dot
        float outerDiamond = SmoothCoverage(MathF.Abs(SdDiamond(x, y, 0.44f, 0.28f)) - 0.042f, aa);
        float iris = SmoothCoverage(MathF.Abs(SdCircle(x, y, 0.0f, 0.0f, 0.17f)) - 0.038f, aa);
        float pupil = SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.075f), aa);
        return MathF.Max(outerDiamond, MathF.Max(iris, pupil));
    }

    private static float MaskSiteMilitaryZone(float x, float y, float aa)
    {
        // Fortified shield + twin crossed chevrons
        float shield = SmoothCoverage(MathF.Abs(SdDiamond(x, y, 0.38f, 0.42f)) - 0.045f, aa);
        float chevTop = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.22f, -0.02f, 0.0f, -0.20f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.22f, -0.02f, 0.0f, -0.20f) - 0.042f, aa));
        float chevBot = MathF.Max(
            SmoothCoverage(SdSegment(x, y, -0.22f, 0.18f, 0.0f, 0.00f) - 0.042f, aa),
            SmoothCoverage(SdSegment(x, y, 0.22f, 0.18f, 0.0f, 0.00f) - 0.042f, aa));
        return MathF.Max(shield, MathF.Max(chevTop, chevBot));
    }

    private static float MaskUnitWarrior(float x, float y, float aa)
    {
        // Crossed twin blades + central shield diamond
        float bladeA = SmoothCoverage(SdSegment(x, y, -0.38f, 0.38f, 0.36f, -0.36f) - 0.044f, aa);
        float bladeB = SmoothCoverage(SdSegment(x, y, 0.38f, 0.38f, -0.36f, -0.36f) - 0.044f, aa);
        float guardA = SmoothCoverage(SdSegment(x, y, -0.34f, 0.14f, -0.14f, 0.34f) - 0.036f, aa);
        float guardB = SmoothCoverage(SdSegment(x, y, 0.34f, 0.14f, 0.14f, 0.34f) - 0.036f, aa);
        float shield = SmoothCoverage(SdDiamond(x, y + 0.02f, 0.20f, 0.26f), aa);
        return MathF.Max(MathF.Max(bladeA, bladeB), MathF.Max(MathF.Max(guardA, guardB), shield));
    }

    private static float MaskUnitSecretAgent(float x, float y, float aa)
    {
        // Hooded stealth silhouette + sharp recon eye
        float hood = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.44f, -0.38f, 0.36f, 0.38f, 0.36f), aa);
        float cowlCut = SmoothCoverage(SdCircle(x, y, 0.0f, 0.02f, 0.19f), aa);
        float body = Math.Clamp(hood - cowlCut, 0.0f, 1.0f);
        float eye = SmoothCoverage(SdDiamond(x, y - 0.02f, 0.16f, 0.075f), aa);
        return MathF.Max(body, eye);
    }

    private static float MaskUnitSecretPolice(float x, float y, float aa)
    {
        // Hex/star security badge + inner chevron
        float badgeOuter = SmoothCoverage(SdDiamond(x, y, 0.38f, 0.42f), aa);
        float badgeInner = SmoothCoverage(SdDiamond(x, y, 0.24f, 0.27f), aa);
        float ring = Math.Clamp(badgeOuter - badgeInner, 0.0f, 1.0f);
        float core = SmoothCoverage(SdCircle(x, y, 0.0f, 0.0f, 0.13f), aa);
        float topBar = SmoothCoverage(SdBox(x, y + 0.30f, 0.24f, 0.05f), aa);
        return MathF.Max(MathF.Max(ring, core), topBar);
    }

    private static float MaskUnitBorderGuard(float x, float y, float aa)
    {
        // Crenellated watchtower + gate arch
        float tower = SmoothCoverage(SdBox(x, y - 0.10f, 0.26f, 0.28f), aa);
        float door = SmoothCoverage(SdBox(x, y - 0.28f, 0.09f, 0.14f), aa);
        float body = Math.Clamp(tower - door, 0.0f, 1.0f);
        float merlonL = SmoothCoverage(SdBox(x + 0.22f, y + 0.24f, 0.08f, 0.10f), aa);
        float merlonC = SmoothCoverage(SdBox(x, y + 0.26f, 0.08f, 0.12f), aa);
        float merlonR = SmoothCoverage(SdBox(x - 0.22f, y + 0.24f, 0.08f, 0.10f), aa);
        return MathF.Max(MathF.Max(body, merlonC), MathF.Max(merlonL, merlonR));
    }

    private static float MaskUnitRoadBuilder(float x, float y, float aa)
    {
        // Tapered road chevron + construction mallet
        float roadLeft = SmoothCoverage(SdSegment(x, y, -0.38f, 0.38f, -0.10f, -0.34f) - 0.048f, aa);
        float roadRight = SmoothCoverage(SdSegment(x, y, 0.38f, 0.38f, 0.10f, -0.34f) - 0.048f, aa);
        float dash1 = SmoothCoverage(SdSegment(x, y, 0.0f, -0.26f, 0.0f, -0.06f) - 0.036f, aa);
        float dash2 = SmoothCoverage(SdSegment(x, y, 0.0f, 0.10f, 0.0f, 0.34f) - 0.042f, aa);
        float malletHead = SmoothCoverage(SdBox(x, y + 0.34f, 0.22f, 0.07f), aa);
        return MathF.Max(MathF.Max(roadLeft, roadRight), MathF.Max(MathF.Max(dash1, dash2), malletHead));
    }

    private static float MaskImprovementMine(float x, float y, float aa)
    {
        float handle = SmoothCoverage(SdSegment(x, y, -0.34f, 0.36f, 0.24f, -0.22f) - 0.044f, aa);
        float headA = SmoothCoverage(SdSegment(x, y, -0.02f, -0.38f, 0.36f, 0.00f) - 0.052f, aa);
        float headTip = SmoothCoverage(SdTriangle(x, y, 0.24f, -0.24f, 0.44f, -0.04f, 0.36f, 0.08f), aa);
        float cart = SmoothCoverage(SdBox(x - 0.14f, y - 0.24f, 0.18f, 0.12f), aa);
        return MathF.Max(MathF.Max(handle, headA), MathF.Max(headTip, cart));
    }

    private static float MaskImprovementFarm(float x, float y, float aa)
    {
        float barn = SmoothCoverage(SdBox(x + 0.12f, y - 0.08f, 0.22f, 0.20f), aa);
        float roof = SmoothCoverage(SdTriangle(x, y, -0.12f, -0.36f, -0.38f, -0.10f, 0.14f, -0.10f), aa);
        float row1 = SmoothCoverage(SdSegment(x, y, -0.40f, 0.34f, 0.40f, 0.34f) - 0.036f, aa);
        float row2 = SmoothCoverage(SdSegment(x, y, 0.16f, 0.18f, 0.42f, 0.18f) - 0.036f, aa);
        return MathF.Max(MathF.Max(barn, roof), MathF.Max(row1, row2));
    }

    private static float MaskImprovementPlantation(float x, float y, float aa)
    {
        float canopyL = SmoothCoverage(SdCircle(x, y, -0.16f, -0.10f, 0.18f), aa);
        float canopyR = SmoothCoverage(SdCircle(x, y, 0.16f, -0.10f, 0.18f), aa);
        float canopyTop = SmoothCoverage(SdCircle(x, y, 0.0f, -0.26f, 0.18f), aa);
        float trunk = SmoothCoverage(SdBox(x, y - 0.20f, 0.06f, 0.20f), aa);
        float crate = SmoothCoverage(SdBox(x, y - 0.34f, 0.34f, 0.045f), aa);
        return MathF.Max(MathF.Max(canopyL, canopyR), MathF.Max(canopyTop, MathF.Max(trunk, crate)));
    }

    private static float MaskImprovementOilWell(float x, float y, float aa)
    {
        float post = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.16f, -0.18f, 0.36f, 0.18f, 0.36f), aa);
        float beam = SmoothCoverage(SdSegment(x, y, -0.36f, -0.26f, 0.36f, -0.06f) - 0.052f, aa);
        float head = SmoothCoverage(SdBox(x + 0.34f, y + 0.22f, 0.06f, 0.14f), aa);
        float rod = SmoothCoverage(SdSegment(x, y, -0.34f, -0.08f, -0.34f, 0.36f) - 0.030f, aa);
        return MathF.Max(MathF.Max(post, beam), MathF.Max(head, rod));
    }

    private static float MaskImprovementFishingBoats(float x, float y, float aa)
    {
        float hull = SmoothCoverage(SdBox(x, y - 0.22f, 0.34f, 0.09f), aa);
        float sail = SmoothCoverage(SdTriangle(x, y, 0.0f, -0.40f, -0.24f, 0.08f, 0.04f, 0.08f), aa);
        float cabin = SmoothCoverage(SdBox(x - 0.16f, y - 0.06f, 0.10f, 0.10f), aa);
        float wave = SmoothCoverage(SdSegment(x, y, -0.42f, 0.38f, 0.42f, 0.38f) - 0.032f, aa);
        return MathF.Max(MathF.Max(hull, sail), MathF.Max(cabin, wave));
    }

}
