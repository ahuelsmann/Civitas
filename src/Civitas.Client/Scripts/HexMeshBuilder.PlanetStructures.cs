using Civitas.Core.Simulation;
using Civitas.Core.Sites;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddHexOutline(
        SurfaceTool lineSurface,
        Vector3 center,
        float radius,
        float y,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(lineSurface);

        for (int i = 0; i < 6; i++)
        {
            Vector3 c0 = center + HexGridLayout.GetCornerOffset(i, radius);
            Vector3 c1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, radius);
            AddLineSegment(lineSurface, new Vector3(c0.X, y, c0.Z), new Vector3(c1.X, y, c1.Z), color);
        }
    }

    public static void AddHexHighlightRing(
        SurfaceTool surface,
        Vector3 center,
        float outerRadius,
        float innerRadius,
        float y,
        Color color)
    {
        ArgumentNullException.ThrowIfNull(surface);

        for (int i = 0; i < 6; i++)
        {
            Vector3 o0 = center + HexGridLayout.GetCornerOffset(i, outerRadius);
            Vector3 o1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, outerRadius);
            Vector3 i0 = center + HexGridLayout.GetCornerOffset(i, innerRadius);
            Vector3 i1 = center + HexGridLayout.GetCornerOffset((i + 1) % 6, innerRadius);

            AddFlatQuad(
                surface,
                new Vector3(i1.X, y, i1.Z),
                new Vector3(i0.X, y, i0.Z),
                new Vector3(o0.X, y, o0.Z),
                new Vector3(o1.X, y, o1.Z),
                color);
        }
    }

    public static void AddSettlerWagon(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        var metalWheel = new Color(0.28f, 0.24f, 0.21f);
        var brassHub = Color.FromHtml("#A8834B");
        var oxHide = Color.FromHtml("#6E4B32");
        var oxDark = Color.FromHtml("#4B3221");
        var oxHorn = Color.FromHtml("#BFB69E");
        var crateWood = Color.FromHtml("#8B6543");
        var lanternWarm = Color.FromHtml("#C89D4A");

        // Muted sea-teal faction base ring clearly readable in 2D and 3D across 360 rotation
        AddFlatRing(emissiveSurface, tileTopCenter, 0.34f, 0.45f, tileTopCenter.Y + 0.025f, 20, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.30f, 0.34f, tileTopCenter.Y + 0.025f, 20, CyanDarkRim);

        // Four chunky spoked wheels with tarnished brass hubs (shifted slightly West so oxen fit cleanly on +X)
        Vector3 wagonOrigin = tileTopCenter + new Vector3(-0.10f, 0.0f, 0.0f);
        ReadOnlySpan<(float Dx, float Dz)> wheelOffsets =
        [
            (-0.14f, -0.14f),
            (0.14f, -0.14f),
            (-0.14f, 0.14f),
            (0.14f, 0.14f),
        ];
        foreach ((float wx, float wz) in wheelOffsets)
        {
            Vector3 wPos = wagonOrigin + new Vector3(wx, 0.08f, wz);
            AddBox(shadedSurface, wPos, new Vector3(0.115f, 0.12f, 0.048f), WoodDark, metalWheel);
            AddBox(shadedSurface, wPos + new Vector3(0.0f, 0.0f, wz > 0 ? 0.015f : -0.015f), new Vector3(0.045f, 0.045f, 0.030f), brassHub, WoodDark);
        }

        // Wooden wagon bed, side cargo crate + brass lantern, and hitch tongue pointing East (+X)
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.45f, 0.07f, 0.25f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(-0.08f, 0.17f, 0.145f), new Vector3(0.10f, 0.07f, 0.05f), crateWood, WoodDark);
        AddBox(emissiveSurface, wagonOrigin + new Vector3(0.19f, 0.21f, 0.145f), new Vector3(0.036f, 0.046f, 0.036f), lanternWarm, lanternWarm);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.32f, 0.12f, 0.0f), new Vector3(0.26f, 0.03f, 0.04f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.42f, 0.13f, 0.0f), new Vector3(0.04f, 0.04f, 0.24f), brassHub, WoodDark);

        // Pair of low-poly oxen silhouettes with brass yoke hitched ahead of the wagon
        ReadOnlySpan<float> oxenZ = [-0.09f, 0.09f];
        foreach (float oz in oxenZ)
        {
            Vector3 oxCenter = wagonOrigin + new Vector3(0.42f, 0.0f, oz);
            AddBox(shadedSurface, oxCenter + new Vector3(0.0f, 0.11f, 0.0f), new Vector3(0.18f, 0.11f, 0.09f), oxHide, oxDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.04f, 0.15f, 0.0f), new Vector3(0.03f, 0.05f, 0.10f), brassHub, WoodDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.11f, 0.13f, 0.0f), new Vector3(0.08f, 0.08f, 0.07f), oxHide, oxDark);
            AddBox(shadedSurface, oxCenter + new Vector3(0.13f, 0.18f, -0.04f), new Vector3(0.02f, 0.04f, 0.02f), oxHorn, oxHorn);
            AddBox(shadedSurface, oxCenter + new Vector3(0.13f, 0.18f, 0.04f), new Vector3(0.02f, 0.04f, 0.02f), oxHorn, oxHorn);
        }

        // Arched low-poly pioneer canvas canopy
        float baseY = wagonOrigin.Y + 0.175f;
        float midY = wagonOrigin.Y + 0.33f;
        float ridgeY = wagonOrigin.Y + 0.41f;
        float x0 = wagonOrigin.X - 0.20f;
        float x1 = wagonOrigin.X + 0.20f;
        const float zW = 0.125f;
        const float zMid = 0.105f;

        var flB = new Vector3(x1, baseY, wagonOrigin.Z - zW);
        var frB = new Vector3(x1, baseY, wagonOrigin.Z + zW);
        var blB = new Vector3(x0, baseY, wagonOrigin.Z - zW);
        var brB = new Vector3(x0, baseY, wagonOrigin.Z + zW);

        var flM = new Vector3(x1, midY, wagonOrigin.Z - zMid);
        var frM = new Vector3(x1, midY, wagonOrigin.Z + zMid);
        var blM = new Vector3(x0, midY, wagonOrigin.Z - zMid);
        var brM = new Vector3(x0, midY, wagonOrigin.Z + zMid);

        var fRidge = new Vector3(x1, ridgeY, wagonOrigin.Z);
        var bRidge = new Vector3(x0, ridgeY, wagonOrigin.Z);

        // Canopy sides & roof slopes (clockwise from outside)
        AddFlatQuad(shadedSurface, flM, blM, blB, flB, CreamShade);
        AddFlatQuad(shadedSurface, brM, frM, frB, brB, CreamShade);
        AddFlatQuad(shadedSurface, fRidge, bRidge, blM, flM, CreamLight);
        AddFlatQuad(shadedSurface, bRidge, fRidge, frM, brM, CreamLight);

        // Arched canvas hoop ribs across unbleached linen canopy
        AddBox(shadedSurface, wagonOrigin + new Vector3(-0.10f, 0.35f, 0.0f), new Vector3(0.020f, 0.14f, 0.22f), WoodWarm, WoodDark);
        AddBox(shadedSurface, wagonOrigin + new Vector3(0.08f, 0.35f, 0.0f), new Vector3(0.020f, 0.14f, 0.22f), WoodWarm, WoodDark);

        // Front (+X) & Back (-X) canvas caps
        AddFlatQuad(shadedSurface, frM, flM, flB, frB, WoodDark);
        AddFlatTriangle(shadedSurface, frM, fRidge, flM, WoodDark);
        AddFlatQuad(shadedSurface, blM, brM, brB, blB, CreamShade);
        AddFlatTriangle(shadedSurface, blM, bRidge, brM, CreamLight);

        // Survey flag mast with brass finial + muted sea-teal pennant on rear-left corner
        Vector3 flagBase = wagonOrigin + new Vector3(-0.18f, 0.17f, -0.14f);
        AddBox(shadedSurface, flagBase + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.025f, 0.44f, 0.025f), WoodWarm, WoodDark);
        AddBox(shadedSurface, flagBase + new Vector3(0.0f, 0.45f, 0.0f), new Vector3(0.036f, 0.030f, 0.036f), brassHub, WoodDark);
        Vector3 p0 = flagBase + new Vector3(0.0f, 0.43f, 0.0f);
        Vector3 p1 = flagBase + new Vector3(0.0f, 0.30f, 0.0f);
        Vector3 p2 = flagBase + new Vector3(-0.19f, 0.365f, 0.0f);
        AddFlatTriangle(emissiveSurface, p0, p1, p2, CyanFaction);
        AddFlatTriangle(emissiveSurface, p0, p2, p1, CyanFaction);
    }

    public static void AddPioneerCamp(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter,
        bool hasFireTech = true)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        Color stoneRing = Color.FromHtml("#837E73");
        Color emberGlow = Color.FromHtml("#C8682B");
        Color brassFinial = Color.FromHtml("#A8834B");

        // Muted sea-teal camp perimeter ring
        AddFlatRing(emissiveSurface, tileTopCenter, 0.38f, 0.48f, tileTopCenter.Y + 0.024f, 20, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.34f, 0.38f, tileTopCenter.Y + 0.024f, 20, CyanDarkRim);

        // Unbleached linen A-frame pioneer tent with timber ridge pole & guy-posts
        Vector3 tentCenter = tileTopCenter + new Vector3(-0.12f, 0.0f, -0.04f);
        float baseY = tentCenter.Y + 0.01f;
        float peakY = tentCenter.Y + 0.34f;
        float x0 = tentCenter.X - 0.22f;
        float x1 = tentCenter.X + 0.22f;
        float z0 = tentCenter.Z - 0.18f;
        float z1 = tentCenter.Z + 0.18f;

        var n0 = new Vector3(x0, baseY, z0);
        var n1 = new Vector3(x1, baseY, z0);
        var s0 = new Vector3(x0, baseY, z1);
        var s1 = new Vector3(x1, baseY, z1);
        var r0 = new Vector3(x0, peakY, tentCenter.Z);
        var r1 = new Vector3(x1, peakY, tentCenter.Z);

        AddFlatQuad(shadedSurface, r1, r0, n0, n1, CreamLight);
        AddFlatQuad(shadedSurface, r0, r1, s1, s0, CreamShade);
        AddFlatTriangle(shadedSurface, s1, r1, n1, WoodDark);
        AddFlatTriangle(shadedSurface, n0, r0, s0, CreamShade);
        AddBox(shadedSurface, tentCenter + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.48f, 0.03f, 0.03f), WoodWarm, WoodDark);
        AddBox(shadedSurface, tentCenter + new Vector3(-0.22f, 0.17f, 0.0f), new Vector3(0.028f, 0.34f, 0.028f), WoodWarm, WoodDark);
        AddBox(shadedSurface, tentCenter + new Vector3(0.22f, 0.17f, 0.0f), new Vector3(0.028f, 0.34f, 0.028f), WoodWarm, WoodDark);

        // Stone-ringed campfire hearth beside tent (cold ash before Fire tech; warm ember glow afterward)
        Vector3 firePos = tileTopCenter + new Vector3(0.02f, 0.0f, 0.22f);
        AddTaperedFrustum(shadedSurface, firePos, 0.085f, 0.068f, 0.032f, 7, stoneRing, WoodDark);
        if (hasFireTech)
        {
            AddCone(emissiveSurface, firePos + new Vector3(0.0f, 0.028f, 0.0f), 0.042f, 0.065f, 5, emberGlow);
        }
        else
        {
            AddTaperedFrustum(shadedSurface, firePos + new Vector3(0.0f, 0.028f, 0.0f), 0.044f, 0.032f, 0.012f, 6, Color.FromHtml("#3A3632"), WoodDark);
        }

        // Stacked timber logs + wooden palisade corner stakes
        Vector3 logBase = tileTopCenter + new Vector3(0.22f, 0.04f, 0.14f);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.0f, -0.05f), new Vector3(0.22f, 0.06f, 0.06f), WoodWarm, WoodDark);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.0f, 0.04f), new Vector3(0.22f, 0.06f, 0.06f), WoodWarm, WoodDark);
        AddBox(shadedSurface, logBase + new Vector3(0.0f, 0.055f, -0.005f), new Vector3(0.20f, 0.06f, 0.06f), WoodWarm, WoodDark);

        ReadOnlySpan<(float Dx, float Dz)> stakes = [(-0.34f, -0.22f), (-0.34f, 0.20f), (0.34f, -0.02f)];
        foreach ((float sx, float sz) in stakes)
        {
            AddTaperedFrustum(shadedSurface, tileTopCenter + new Vector3(sx, 0.0f, sz), 0.026f, 0.016f, 0.16f, 5, WoodWarm, WoodDark);
        }

        // Tall muted sea-teal banner flagpole with brass finial
        Vector3 poleBase = tileTopCenter + new Vector3(0.22f, 0.01f, -0.18f);
        AddBox(shadedSurface, poleBase + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.035f, 0.68f, 0.035f), WoodWarm, WoodDark);
        AddBox(shadedSurface, poleBase + new Vector3(0.0f, 0.69f, 0.0f), new Vector3(0.045f, 0.035f, 0.045f), brassFinial, WoodDark);
        Vector3 bTop = poleBase + new Vector3(0.0f, 0.67f, 0.0f);
        Vector3 bBot = poleBase + new Vector3(0.0f, 0.45f, 0.0f);
        Vector3 bTip = poleBase + new Vector3(0.26f, 0.56f, 0.0f);
        AddFlatTriangle(emissiveSurface, bTop, bTip, bBot, CyanFaction);
        AddFlatTriangle(emissiveSurface, bTop, bBot, bTip, CyanFaction);
    }

    public static void AddCity(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        Color stoneLight = Color.FromHtml("#9E9B92");
        Color stoneDark = Color.FromHtml("#747169");
        Color roofTerra = Color.FromHtml("#9B5342");
        Color roofShade = Color.FromHtml("#7D4234");
        Color brass = Color.FromHtml("#A8834B");

        // Muted sea-teal city ring
        AddFlatRing(emissiveSurface, tileTopCenter, 0.44f, 0.55f, tileTopCenter.Y + 0.025f, 24, CyanFaction);
        AddFlatRing(shadedSurface, tileTopCenter, 0.39f, 0.44f, tileTopCenter.Y + 0.025f, 24, CyanDarkRim);

        // Central weathered-stone Citadel Keep + terracotta spire roof
        Vector3 keepCenter = tileTopCenter + new Vector3(0.0f, 0.0f, -0.04f);
        AddBox(shadedSurface, keepCenter + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.32f, 0.44f, 0.32f), stoneLight, stoneDark);
        AddBox(shadedSurface, keepCenter + new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.36f, 0.06f, 0.36f), stoneLight, stoneDark);
        AddCone(shadedSurface, keepCenter + new Vector3(0.0f, 0.49f, 0.0f), 0.24f, 0.26f, sides: 4, roofTerra);

        // Surrounding low-poly townhouses with unbleached plaster walls & terracotta roofs
        ReadOnlySpan<(float Dx, float Dz, float W, float H, float D)> houses =
        [
            (-0.30f, 0.16f, 0.18f, 0.18f, 0.16f),
            (0.28f, 0.18f, 0.20f, 0.16f, 0.16f),
            (-0.26f, -0.22f, 0.16f, 0.15f, 0.15f),
            (0.28f, -0.18f, 0.17f, 0.17f, 0.15f),
        ];

        foreach ((float hx, float hz, float w, float h, float d) in houses)
        {
            Vector3 hc = tileTopCenter + new Vector3(hx, 0.0f, hz);
            AddBox(shadedSurface, hc + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(w, h, d), CreamLight, CreamShade);
            AddCone(shadedSurface, hc + new Vector3(0.0f, h, 0.0f), MathF.Max(w, d) * 0.72f, 0.12f, sides: 4, roofShade);
        }

        // Tall muted sea-teal citadel banner above keep with brass finial
        Vector3 mastBase = keepCenter + new Vector3(0.0f, 0.74f, 0.0f);
        AddBox(shadedSurface, mastBase + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.03f, 0.32f, 0.03f), WoodWarm, WoodDark);
        AddBox(shadedSurface, mastBase + new Vector3(0.0f, 0.33f, 0.0f), new Vector3(0.042f, 0.032f, 0.042f), brass, WoodDark);
        Vector3 f0 = mastBase + new Vector3(0.0f, 0.31f, 0.0f);
        Vector3 f1 = mastBase + new Vector3(0.0f, 0.13f, 0.0f);
        Vector3 f2 = mastBase + new Vector3(0.26f, 0.22f, 0.0f);
        AddFlatTriangle(emissiveSurface, f0, f2, f1, CyanFaction);
        AddFlatTriangle(emissiveSurface, f0, f1, f2, CyanFaction);
    }

    public static void AddSpecializedSite(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        Vector3 tileTopCenter,
        SpecializedSiteKind kind)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        switch (kind)
        {
            case SpecializedSiteKind.Outpost:
                AddOutpostSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.SmallCity:
                AddCity(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.LargeCity:
                AddLargeCitySite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.BorderPost:
                AddBorderPostSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.IndustrialDistrict:
                AddIndustrialDistrictSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.SecretResearchFacility:
                AddSecretResearchFacilitySite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.IntelligenceHeadquarters:
                AddIntelligenceHqSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
            case SpecializedSiteKind.MilitaryZone:
                AddMilitaryZoneSite(shadedSurface, emissiveSurface, tileTopCenter);
                break;
        }
    }

    private static void AddOutpostSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        AddFlatRing(emissive, pos, 0.36f, 0.45f, pos.Y + 0.024f, 18, CyanFaction);
        AddFlatRing(shaded, pos, 0.32f, 0.36f, pos.Y + 0.024f, 18, CyanDarkRim);

        // Timber watchtower + palisade corners
        AddBox(shaded, pos + new Vector3(-0.04f, 0.24f, 0.0f), new Vector3(0.20f, 0.48f, 0.20f), WoodWarm, WoodDark);
        AddBox(shaded, pos + new Vector3(-0.04f, 0.50f, 0.0f), new Vector3(0.26f, 0.06f, 0.26f), WoodWarm, WoodDark);
        AddCone(shaded, pos + new Vector3(-0.04f, 0.53f, 0.0f), 0.20f, 0.16f, 4, CreamLight);

        ReadOnlySpan<(float Dx, float Dz)> posts = [(-0.26f, -0.22f), (0.24f, -0.22f), (-0.26f, 0.22f), (0.24f, 0.22f)];
        foreach ((float px, float pz) in posts)
        {
            AddBox(shaded, pos + new Vector3(px, 0.10f, pz), new Vector3(0.06f, 0.20f, 0.06f), WoodWarm, WoodDark);
        }

        Vector3 mast = pos + new Vector3(0.22f, 0.0f, 0.18f);
        AddBox(shaded, mast + new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.03f, 0.56f, 0.03f), WoodWarm, WoodDark);
        AddFlatTriangle(emissive, mast + new Vector3(0.0f, 0.55f, 0.0f), mast + new Vector3(0.22f, 0.46f, 0.0f), mast + new Vector3(0.0f, 0.37f, 0.0f), CyanFaction);
        AddFlatTriangle(emissive, mast + new Vector3(0.0f, 0.55f, 0.0f), mast + new Vector3(0.0f, 0.37f, 0.0f), mast + new Vector3(0.22f, 0.46f, 0.0f), CyanFaction);
    }

    private static void AddLargeCitySite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color brassRing = Color.FromHtml("#B38B4B");
        Color steelLight = Color.FromHtml("#98A1AC");
        Color steelDark = Color.FromHtml("#646D78");
        Color towerGlass = Color.FromHtml("#446A80");

        AddFlatRing(emissive, pos, 0.48f, 0.60f, pos.Y + 0.026f, 24, brassRing);
        AddFlatRing(emissive, pos, 0.41f, 0.46f, pos.Y + 0.025f, 24, CyanFaction);

        // Grand central metropolis spire
        AddBox(shaded, pos + new Vector3(0.0f, 0.40f, 0.0f), new Vector3(0.28f, 0.80f, 0.28f), steelLight, towerGlass);
        AddBox(shaded, pos + new Vector3(0.0f, 0.84f, 0.0f), new Vector3(0.18f, 0.14f, 0.18f), steelLight, steelDark);
        AddCone(emissive, pos + new Vector3(0.0f, 0.91f, 0.0f), 0.12f, 0.24f, 4, brassRing);

        // Four urban district towers
        ReadOnlySpan<(float Dx, float Dz, float H)> blocks =
        [
            (-0.32f, -0.20f, 0.44f),
            (0.32f, -0.22f, 0.38f),
            (-0.30f, 0.26f, 0.36f),
            (0.30f, 0.24f, 0.48f),
        ];
        foreach ((float bx, float bz, float bh) in blocks)
        {
            AddBox(shaded, pos + new Vector3(bx, bh * 0.5f, bz), new Vector3(0.20f, bh, 0.20f), steelLight, steelDark);
        }
    }

    private static void AddBorderPostSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color jadeBeacon = Color.FromHtml("#479973");
        Color stoneLight = Color.FromHtml("#96938A");
        Color stoneDark = Color.FromHtml("#68655E");
        Color brassTrim = Color.FromHtml("#A8834B");

        // Twin buttressed weathered-stone gatehouse bastions + timber bridge + bronze portcullis
        AddFlatRing(emissive, pos, 0.38f, 0.48f, pos.Y + 0.024f, 20, jadeBeacon);
        AddTaperedFrustum(shaded, pos + new Vector3(-0.24f, 0.0f, 0.0f), 0.15f, 0.11f, 0.44f, 6, stoneLight, stoneDark);
        AddTaperedFrustum(shaded, pos + new Vector3(0.24f, 0.0f, 0.0f), 0.15f, 0.11f, 0.44f, 6, stoneLight, stoneDark);
        AddBox(shaded, pos + new Vector3(-0.24f, 0.46f, 0.0f), new Vector3(0.22f, 0.06f, 0.22f), stoneLight, stoneDark);
        AddBox(shaded, pos + new Vector3(0.24f, 0.46f, 0.0f), new Vector3(0.22f, 0.06f, 0.22f), stoneLight, stoneDark);
        AddCone(shaded, pos + new Vector3(-0.24f, 0.49f, 0.0f), 0.13f, 0.12f, 4, WoodWarm);
        AddCone(shaded, pos + new Vector3(0.24f, 0.49f, 0.0f), 0.13f, 0.12f, 4, WoodWarm);
        AddBox(shaded, pos + new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.54f, 0.09f, 0.16f), WoodWarm, WoodDark);
        AddBox(shaded, pos + new Vector3(0.0f, 0.30f, 0.0f), new Vector3(0.36f, 0.045f, 0.045f), brassTrim, WoodDark);
        AddBox(emissive, pos + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.32f, 0.05f, 0.05f), jadeBeacon, jadeBeacon);
    }

    private static void AddIndustrialDistrictSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color amber = Color.FromHtml("#B3823D");
        Color brick = Color.FromHtml("#8B5342");
        Color brickDark = Color.FromHtml("#62392D");
        Color steel = Color.FromHtml("#686F78");

        AddFlatRing(emissive, pos, 0.40f, 0.50f, pos.Y + 0.024f, 20, amber);
        AddBox(shaded, pos + new Vector3(-0.08f, 0.15f, 0.04f), new Vector3(0.46f, 0.30f, 0.36f), steel, brick);
        AddBox(shaded, pos + new Vector3(0.22f, 0.34f, -0.18f), new Vector3(0.10f, 0.68f, 0.10f), brick, brickDark);
        AddBox(shaded, pos + new Vector3(0.06f, 0.29f, -0.22f), new Vector3(0.10f, 0.58f, 0.10f), brick, brickDark);
        AddBox(emissive, pos + new Vector3(0.22f, 0.69f, -0.18f), new Vector3(0.08f, 0.05f, 0.08f), amber, amber);
        AddBox(emissive, pos + new Vector3(-0.08f, 0.14f, 0.23f), new Vector3(0.28f, 0.08f, 0.04f), amber, amber);
    }

    private static void AddSecretResearchFacilitySite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        // Area 51: stealth slate dome + perimeter beacons + muted amethyst ring
        Color violet = Color.FromHtml("#7D5D9E");
        Color stealthDark = Color.FromHtml("#2E3440");
        Color stealthPlate = Color.FromHtml("#4B5362");

        AddFlatRing(emissive, pos, 0.40f, 0.52f, pos.Y + 0.025f, 24, violet);
        AddFlatRing(emissive, pos, 0.28f, 0.33f, pos.Y + 0.025f, 24, CyanFaction);

        AddPrism(shaded, pos + new Vector3(0.0f, 0.02f, 0.0f), 0.34f, 0.10f, 8, stealthPlate, stealthDark);
        AddCone(shaded, pos + new Vector3(0.0f, 0.12f, 0.0f), 0.28f, 0.26f, 8, stealthPlate);
        AddBox(shaded, pos + new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.04f, 0.22f, 0.04f), stealthPlate, stealthDark);
        AddBox(emissive, pos + new Vector3(0.0f, 0.54f, 0.0f), new Vector3(0.09f, 0.07f, 0.09f), violet, violet);
    }

    private static void AddIntelligenceHqSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color obsidianTop = Color.FromHtml("#404D5E");
        Color obsidianSide = Color.FromHtml("#28313E");

        AddFlatRing(emissive, pos, 0.38f, 0.49f, pos.Y + 0.024f, 20, CyanFaction);
        AddBox(shaded, pos + new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.30f, 0.56f, 0.30f), obsidianTop, obsidianSide);
        AddBox(shaded, pos + new Vector3(-0.22f, 0.14f, 0.16f), new Vector3(0.16f, 0.28f, 0.16f), obsidianTop, obsidianSide);
        AddBox(shaded, pos + new Vector3(0.22f, 0.14f, -0.16f), new Vector3(0.16f, 0.28f, 0.16f), obsidianTop, obsidianSide);
        AddBox(emissive, pos + new Vector3(0.0f, 0.59f, 0.0f), new Vector3(0.18f, 0.07f, 0.18f), CyanFaction, CyanFaction);
    }

    private static void AddMilitaryZoneSite(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color tacticalTerra = Color.FromHtml("#A6544A");
        Color armorLight = Color.FromHtml("#646A62");
        Color armorDark = Color.FromHtml("#454B43");

        AddFlatRing(emissive, pos, 0.42f, 0.52f, pos.Y + 0.025f, 16, tacticalTerra);
        AddBox(shaded, pos + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.36f, 0.32f, 0.36f), armorLight, armorDark);

        ReadOnlySpan<(float Dx, float Dz)> turrets = [(-0.24f, -0.24f), (0.24f, -0.24f), (-0.24f, 0.24f), (0.24f, 0.24f)];
        foreach ((float tx, float tz) in turrets)
        {
            AddBox(shaded, pos + new Vector3(tx, 0.20f, tz), new Vector3(0.14f, 0.40f, 0.14f), armorLight, armorDark);
        }

        AddBox(emissive, pos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.16f, 0.05f, 0.16f), tacticalTerra, tacticalTerra);
    }

}
