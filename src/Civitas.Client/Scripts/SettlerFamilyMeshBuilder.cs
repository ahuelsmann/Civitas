using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and caches multi-surface PBR <see cref="ArrayMesh"/> dioramas for the ancient-era
/// 3D Settler-Family (Mutter, Vater, Kind, Esel, Schaf), dynamically equipping burning torches
/// once <c>tech_fire</c> is unlocked.
/// </summary>
internal static class SettlerFamilyMeshBuilder
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<(bool HasFireTech, bool IsPlayer), ArrayMesh> Cache = new();

    private static readonly Color CyanFaction = Color.FromHtml("#3D8E9B");
    private static readonly Color CyanDarkRim = Color.FromHtml("#265963");
    private static readonly Color RivalFaction = Color.FromHtml("#A64C44");
    private static readonly Color RivalDarkRim = Color.FromHtml("#662D28");

    private static readonly Color SkinWarm = Color.FromHtml("#DBA986");
    private static readonly Color SkinShade = Color.FromHtml("#BC8867");
    private static readonly Color WoodWarm = Color.FromHtml("#7A5638");
    private static readonly Color WoodDark = Color.FromHtml("#4F3520");
    private static readonly Color TorchFlameOuter = Color.FromHtml("#FF7B1C");
    private static readonly Color TorchFlameCore = Color.FromHtml("#FFD166");

    public static ArrayMesh GetMesh(bool hasFireTech, bool isPlayerUnit)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue((hasFireTech, isPlayerUnit), out ArrayMesh? cached))
            {
                return cached;
            }

            ArrayMesh created = BuildFamilyMesh(hasFireTech, isPlayerUnit);
            Cache[(hasFireTech, isPlayerUnit)] = created;
            return created;
        }
    }

    public static void DisposeAll()
    {
        lock (CacheLock)
        {
            foreach (ArrayMesh mesh in Cache.Values)
            {
                mesh.Dispose();
            }

            Cache.Clear();
        }
    }

    private static ArrayMesh BuildFamilyMesh(bool hasFireTech, bool isPlayerUnit)
    {
        using var b = new UnitFigureMeshBuilder.MultiSurfacePbrMesh();

        Color factionAccent = isPlayerUnit ? CyanFaction : RivalFaction;
        Color factionDark = isPlayerUnit ? CyanDarkRim : RivalDarkRim;

        HexMeshBuilder.AddFlatRing(b.Emissive, Vector3.Zero, 0.42f, 0.49f, 0.020f, 24, factionAccent);
        HexMeshBuilder.AddFlatRing(b.GetSurface(UnitMaterialClass.CarvedStone), Vector3.Zero, 0.38f, 0.42f, 0.020f, 24, factionDark);

        BuildFather(b, new Vector3(-0.07f, 0.015f, 0.14f), hasFireTech, factionAccent);
        BuildMother(b, new Vector3(0.09f, 0.015f, 0.17f), hasFireTech, isPlayerUnit);
        BuildChild(b, new Vector3(0.22f, 0.015f, 0.19f), factionAccent);
        BuildDonkey(b, new Vector3(-0.22f, 0.015f, -0.04f), factionAccent);
        BuildSheep(b, new Vector3(0.18f, 0.015f, -0.10f));

        return b.Commit(uvScale: 3.6f, emissiveEnergy: 1.55f);
    }

    private static void BuildFather(
        UnitFigureMeshBuilder.MultiSurfacePbrMesh b,
        Vector3 origin,
        bool hasFireTech,
        Color factionAccent)
    {
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);

        Color boots = Color.FromHtml("#4B3626");
        Color trousers = Color.FromHtml("#5E4836");
        Color tunic = Color.FromHtml("#A65B3A");
        Color cloak = Color.FromHtml("#4E6244");
        Color hair = Color.FromHtml("#472F20");
        Color leather = Color.FromHtml("#5C3A21");
        Color buckle = Color.FromHtml("#C49648");

        // Legs & sturdy travel boots
        AddLimb(cloth, origin + new Vector3(-0.028f, 0.0f, 0.0f), origin + new Vector3(-0.024f, 0.11f, 0.0f), 0.019f, 0.018f, boots, trousers);
        AddLimb(cloth, origin + new Vector3(0.028f, 0.0f, 0.008f), origin + new Vector3(0.024f, 0.11f, 0.01f), 0.019f, 0.018f, boots, trousers);

        // Belted pioneer tunic + moss-green travel cloak + backpack
        AddEllipsoid(canvas, origin + new Vector3(0.0f, 0.18f, 0.0f), new Vector3(0.056f, 0.088f, 0.044f), tunic, Color.FromHtml("#824328"), rings: 7, slices: 12);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.22f, -0.022f), new Vector3(0.062f, 0.072f, 0.036f), cloak, Color.FromHtml("#3A4A32"), rings: 7, slices: 12);
        HexMeshBuilder.AddBox(brass, origin + new Vector3(0.0f, 0.145f, 0.0f), new Vector3(0.112f, 0.018f, 0.088f), leather, leather);
        HexMeshBuilder.AddBox(brass, origin + new Vector3(0.0f, 0.145f, 0.046f), new Vector3(0.024f, 0.022f, 0.010f), buckle, buckle);
        HexMeshBuilder.AddBox(canvas, origin + new Vector3(0.0f, 0.20f, -0.052f), new Vector3(0.072f, 0.085f, 0.042f), Color.FromHtml("#8C6D46"), leather);

        // Head, chestnut hair, eyes & beard
        AddEllipsoid(canvas, origin + new Vector3(0.0f, 0.305f, 0.005f), new Vector3(0.038f, 0.042f, 0.038f), SkinWarm, SkinShade, rings: 8, slices: 12);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.326f, -0.004f), new Vector3(0.041f, 0.029f, 0.040f), hair, hair, rings: 7, slices: 12);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.282f, 0.022f), new Vector3(0.026f, 0.022f, 0.022f), hair, hair, rings: 6, slices: 10);
        AddEllipsoid(cloth, origin + new Vector3(-0.013f, 0.308f, 0.039f), new Vector3(0.005f, 0.005f, 0.004f), Color.FromHtml("#231914"), Color.FromHtml("#231914"), rings: 4, slices: 6);
        AddEllipsoid(cloth, origin + new Vector3(0.013f, 0.308f, 0.039f), new Vector3(0.005f, 0.005f, 0.004f), Color.FromHtml("#231914"), Color.FromHtml("#231914"), rings: 4, slices: 6);

        // Left arm resting at side with faction band
        AddLimb(canvas, origin + new Vector3(0.056f, 0.235f, 0.0f), origin + new Vector3(0.072f, 0.145f, 0.02f), 0.016f, 0.014f, tunic, SkinWarm);
        AddEllipsoid(canvas, origin + new Vector3(0.072f, 0.142f, 0.02f), new Vector3(0.015f, 0.015f, 0.015f), SkinWarm, SkinShade);
        HexMeshBuilder.AddBox(cloth, origin + new Vector3(0.064f, 0.19f, 0.01f), new Vector3(0.026f, 0.018f, 0.026f), factionAccent, factionAccent);

        // Right arm holding walking staff or raised burning torch
        if (hasFireTech)
        {
            Vector3 handPos = origin + new Vector3(-0.086f, 0.268f, 0.058f);
            AddLimb(canvas, origin + new Vector3(-0.056f, 0.235f, 0.0f), handPos, 0.016f, 0.014f, tunic, SkinWarm);
            AddEllipsoid(canvas, handPos, new Vector3(0.015f, 0.015f, 0.015f), SkinWarm, SkinShade);
            AddTorch(wood, canvas, b.Emissive, handPos + new Vector3(-0.010f, -0.01f, 0.012f), length: 0.145f);
        }
        else
        {
            Vector3 handPos = origin + new Vector3(-0.072f, 0.175f, 0.032f);
            AddLimb(canvas, origin + new Vector3(-0.056f, 0.235f, 0.0f), handPos, 0.016f, 0.014f, tunic, SkinWarm);
            AddEllipsoid(canvas, handPos, new Vector3(0.015f, 0.015f, 0.015f), SkinWarm, SkinShade);
            AddLimb(wood, origin + new Vector3(-0.080f, 0.0f, 0.035f), origin + new Vector3(-0.072f, 0.36f, 0.030f), 0.011f, 0.009f, WoodWarm, WoodDark);
        }
    }

    private static void BuildMother(
        UnitFigureMeshBuilder.MultiSurfacePbrMesh b,
        Vector3 origin,
        bool hasFireTech,
        bool isPlayerUnit)
    {
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);

        Color skirtCol = isPlayerUnit ? Color.FromHtml("#3D6E75") : Color.FromHtml("#7D3B38");
        Color skirtDark = isPlayerUnit ? Color.FromHtml("#284C52") : Color.FromHtml("#592724");
        Color blouse = Color.FromHtml("#C9B596");
        Color shawl = Color.FromHtml("#9E503B");
        Color hair = Color.FromHtml("#5A3324");

        // Long draped skirt + blouse + warm shawl
        HexMeshBuilder.AddTaperedFrustum(cloth, origin, 0.058f, 0.038f, 0.165f, 10, skirtCol, skirtDark);
        AddEllipsoid(canvas, origin + new Vector3(0.0f, 0.205f, 0.0f), new Vector3(0.044f, 0.064f, 0.036f), blouse, Color.FromHtml("#A89578"));
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.235f, -0.008f), new Vector3(0.052f, 0.032f, 0.042f), shawl, Color.FromHtml("#783B2A"));

        // Head + braided bun + warm eyes
        AddEllipsoid(canvas, origin + new Vector3(0.0f, 0.292f, 0.004f), new Vector3(0.034f, 0.038f, 0.034f), SkinWarm, SkinShade, rings: 8, slices: 12);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.312f, -0.004f), new Vector3(0.037f, 0.026f, 0.036f), hair, hair, rings: 7, slices: 12);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.296f, -0.036f), new Vector3(0.020f, 0.020f, 0.020f), hair, hair, rings: 6, slices: 10);
        AddEllipsoid(cloth, origin + new Vector3(-0.011f, 0.295f, 0.035f), new Vector3(0.004f, 0.004f, 0.004f), Color.FromHtml("#231914"), Color.FromHtml("#231914"), rings: 4, slices: 6);
        AddEllipsoid(cloth, origin + new Vector3(0.011f, 0.295f, 0.035f), new Vector3(0.004f, 0.004f, 0.004f), Color.FromHtml("#231914"), Color.FromHtml("#231914"), rings: 4, slices: 6);

        // Right arm holding Kind's hand
        AddLimb(canvas, origin + new Vector3(0.044f, 0.228f, 0.0f), origin + new Vector3(0.078f, 0.155f, 0.02f), 0.014f, 0.012f, blouse, SkinWarm);
        AddEllipsoid(canvas, origin + new Vector3(0.078f, 0.152f, 0.02f), new Vector3(0.013f, 0.013f, 0.013f), SkinWarm, SkinShade);

        // Left arm carrying woven basket (and burning torch held cleanly outward when tech_fire unlocked!)
        if (hasFireTech)
        {
            Vector3 handPos = origin + new Vector3(-0.078f, 0.248f, 0.052f);
            AddLimb(canvas, origin + new Vector3(-0.042f, 0.228f, 0.0f), handPos, 0.014f, 0.012f, blouse, SkinWarm);
            AddEllipsoid(canvas, handPos, new Vector3(0.013f, 0.013f, 0.013f), SkinWarm, SkinShade);
            HexMeshBuilder.AddTaperedFrustum(wood, origin + new Vector3(-0.058f, 0.112f, 0.028f), 0.022f, 0.028f, 0.045f, 8, Color.FromHtml("#B8925A"), WoodWarm);
            AddTorch(wood, canvas, b.Emissive, handPos + new Vector3(-0.006f, -0.01f, 0.010f), length: 0.125f);
        }
        else
        {
            Vector3 basketHand = origin + new Vector3(-0.052f, 0.162f, 0.028f);
            AddLimb(canvas, origin + new Vector3(-0.042f, 0.228f, 0.0f), basketHand, 0.014f, 0.012f, blouse, SkinWarm);
            AddEllipsoid(canvas, basketHand, new Vector3(0.013f, 0.013f, 0.013f), SkinWarm, SkinShade);
            HexMeshBuilder.AddTaperedFrustum(wood, origin + new Vector3(-0.068f, 0.118f, 0.034f), 0.024f, 0.030f, 0.048f, 8, Color.FromHtml("#B8925A"), WoodWarm);
        }
    }

    private static void BuildChild(
        UnitFigureMeshBuilder.MultiSurfacePbrMesh b,
        Vector3 origin,
        Color factionAccent)
    {
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);

        Color trousers = Color.FromHtml("#52453A");
        Color tunic = Color.FromHtml("#C88E3A");
        Color tunicShade = Color.FromHtml("#9E6D28");
        Color hair = Color.FromHtml("#835836");

        // Little legs
        AddLimb(cloth, origin + new Vector3(-0.016f, 0.0f, 0.0f), origin + new Vector3(-0.016f, 0.072f, 0.0f), 0.015f, 0.014f, trousers, trousers);
        AddLimb(cloth, origin + new Vector3(0.016f, 0.0f, 0.0f), origin + new Vector3(0.016f, 0.072f, 0.008f), 0.015f, 0.014f, trousers, trousers);

        // Warm ochre tunic & cyan neck scarf
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.115f, 0.0f), new Vector3(0.038f, 0.052f, 0.030f), tunic, tunicShade);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.158f, 0.002f), new Vector3(0.030f, 0.014f, 0.028f), factionAccent, factionAccent);

        // Round child head & tousled hair
        AddEllipsoid(canvas, origin + new Vector3(0.0f, 0.198f, 0.004f), new Vector3(0.029f, 0.031f, 0.029f), SkinWarm, SkinShade);
        AddEllipsoid(cloth, origin + new Vector3(0.0f, 0.214f, -0.002f), new Vector3(0.032f, 0.022f, 0.031f), hair, hair);

        // Left arm reaching toward Mutter's hand, right arm swinging gently
        AddLimb(cloth, origin + new Vector3(-0.034f, 0.145f, 0.0f), origin + new Vector3(-0.052f, 0.152f, -0.01f), 0.011f, 0.010f, tunic, SkinWarm);
        AddLimb(cloth, origin + new Vector3(0.034f, 0.145f, 0.0f), origin + new Vector3(0.048f, 0.105f, 0.015f), 0.011f, 0.010f, tunic, SkinWarm);
    }

    private static void BuildDonkey(
        UnitFigureMeshBuilder.MultiSurfacePbrMesh b,
        Vector3 origin,
        Color factionAccent)
    {
        SurfaceTool coat = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);

        Color greyCoat = Color.FromHtml("#7E7972");
        Color greyDark = Color.FromHtml("#5B5650");
        Color paleMuzzle = Color.FromHtml("#B8B0A4");
        Color hoof = Color.FromHtml("#332E2A");
        Color packLeather = Color.FromHtml("#8C6742");
        Color bedroll = Color.FromHtml("#C7C0AC");

        // Oriented facing -X / +Z (clearly visible to the left of Vater)
        const float cosA = -0.819f;
        const float sinA = 0.574f;
        Vector3 Local(float lx, float ly, float lz) =>
            origin + new Vector3((lx * cosA) - (lz * sinA), ly, (lx * sinA) + (lz * cosA));

        // 4 legs + hooves
        ReadOnlySpan<(float Lx, float Lz)> legs =
        [
            (0.068f, -0.030f),
            (0.068f, 0.030f),
            (-0.068f, -0.030f),
            (-0.068f, 0.030f),
        ];
        foreach ((float lx, float lz) in legs)
        {
            AddLimb(coat, Local(lx, 0.018f, lz), Local(lx, 0.115f, lz), 0.015f, 0.018f, greyCoat, greyDark);
            AddEllipsoid(stone, Local(lx, 0.010f, lz), new Vector3(0.017f, 0.012f, 0.017f), hoof, hoof);
        }

        // Barrel torso
        AddEllipsoid(coat, Local(0.0f, 0.145f, 0.0f), new Vector3(0.112f, 0.056f, 0.052f), greyCoat, greyDark);

        // Neck, mane & elongated donkey head with pale muzzle
        AddLimb(coat, Local(0.075f, 0.155f, 0.0f), Local(0.128f, 0.228f, 0.0f), 0.030f, 0.022f, greyCoat, greyDark);
        AddLimb(cloth, Local(0.065f, 0.175f, 0.0f), Local(0.118f, 0.242f, 0.0f), 0.012f, 0.010f, hoof, hoof);
        AddEllipsoid(coat, Local(0.142f, 0.236f, 0.0f), new Vector3(0.044f, 0.028f, 0.026f), greyCoat, greyDark);
        AddEllipsoid(coat, Local(0.178f, 0.226f, 0.0f), new Vector3(0.026f, 0.020f, 0.020f), paleMuzzle, greyCoat);

        // Characteristic long donkey ears!
        AddLimb(coat, Local(0.124f, 0.252f, -0.016f), Local(0.108f, 0.326f, -0.028f), 0.012f, 0.005f, greyCoat, paleMuzzle);
        AddLimb(coat, Local(0.124f, 0.252f, 0.016f), Local(0.108f, 0.326f, 0.028f), 0.012f, 0.005f, greyCoat, paleMuzzle);

        // Tail
        AddLimb(coat, Local(-0.102f, 0.155f, 0.0f), Local(-0.132f, 0.095f, 0.0f), 0.008f, 0.006f, greyDark, hoof);

        // Wooden pack saddle + twin saddlebags + rolled pioneer bedroll
        HexMeshBuilder.AddBox(wood, Local(-0.005f, 0.195f, 0.0f), new Vector3(0.085f, 0.022f, 0.088f), WoodWarm, WoodDark);
        AddEllipsoid(coat, Local(-0.010f, 0.158f, -0.056f), new Vector3(0.042f, 0.036f, 0.024f), packLeather, WoodDark);
        AddEllipsoid(coat, Local(-0.010f, 0.158f, 0.056f), new Vector3(0.042f, 0.036f, 0.024f), packLeather, WoodDark);
        AddEllipsoid(coat, Local(-0.015f, 0.218f, 0.0f), new Vector3(0.028f, 0.024f, 0.052f), bedroll, greyCoat);
        HexMeshBuilder.AddBox(cloth, Local(-0.015f, 0.218f, 0.0f), new Vector3(0.032f, 0.032f, 0.018f), factionAccent, factionAccent);
    }

    private static void BuildSheep(UnitFigureMeshBuilder.MultiSurfacePbrMesh b, Vector3 origin)
    {
        SurfaceTool fleece = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool dark = b.GetSurface(UnitMaterialClass.CarvedStone);

        Color woolLight = Color.FromHtml("#EFE8D8");
        Color woolShade = Color.FromHtml("#D2C8B2");
        Color faceDark = Color.FromHtml("#3B322C");

        const float cosA = 0.866f;
        const float sinA = -0.500f;
        Vector3 Local(float lx, float ly, float lz) =>
            origin + new Vector3((lx * cosA) - (lz * sinA), ly, (lx * sinA) + (lz * cosA));

        // 4 little dark legs
        ReadOnlySpan<(float Lx, float Lz)> legs =
        [
            (0.038f, -0.020f),
            (0.038f, 0.020f),
            (-0.038f, -0.020f),
            (-0.038f, 0.020f),
        ];
        foreach ((float lx, float lz) in legs)
        {
            AddLimb(dark, Local(lx, 0.0f, lz), Local(lx, 0.058f, lz), 0.010f, 0.011f, faceDark, faceDark);
        }

        // Plump multi-lobe fluffy wool fleece
        AddEllipsoid(fleece, Local(0.0f, 0.088f, 0.0f), new Vector3(0.072f, 0.050f, 0.052f), woolLight, woolShade);
        AddEllipsoid(fleece, Local(0.025f, 0.098f, 0.016f), new Vector3(0.042f, 0.038f, 0.036f), woolLight, woolShade);
        AddEllipsoid(fleece, Local(-0.028f, 0.094f, -0.015f), new Vector3(0.044f, 0.038f, 0.038f), woolLight, woolShade);
        AddEllipsoid(fleece, Local(-0.068f, 0.092f, 0.0f), new Vector3(0.022f, 0.020f, 0.020f), woolLight, woolShade);

        // Dark sheep head, wool crown puff & cute drooping ears
        AddEllipsoid(dark, Local(0.074f, 0.114f, 0.0f), new Vector3(0.028f, 0.024f, 0.022f), faceDark, faceDark);
        AddEllipsoid(fleece, Local(0.064f, 0.132f, 0.0f), new Vector3(0.022f, 0.015f, 0.020f), woolLight, woolShade);
        AddLimb(dark, Local(0.065f, 0.120f, -0.018f), Local(0.058f, 0.096f, -0.032f), 0.008f, 0.005f, faceDark, faceDark);
        AddLimb(dark, Local(0.065f, 0.120f, 0.018f), Local(0.058f, 0.096f, 0.032f), 0.008f, 0.005f, faceDark, faceDark);
    }

    private static void AddTorch(
        SurfaceTool wood,
        SurfaceTool canvas,
        SurfaceTool emissive,
        Vector3 handleBottom,
        float length)
    {
        Vector3 headTop = handleBottom + new Vector3(0.0f, length, 0.0f);
        AddLimb(wood, handleBottom, headTop, 0.008f, 0.011f, WoodWarm, WoodDark);
        AddEllipsoid(canvas, headTop + new Vector3(0.0f, 0.004f, 0.0f), new Vector3(0.015f, 0.018f, 0.015f), Color.FromHtml("#5C3F28"), WoodDark);
        HexMeshBuilder.AddCone(emissive, headTop + new Vector3(0.0f, 0.012f, 0.0f), 0.022f, 0.052f, 6, TorchFlameOuter);
        HexMeshBuilder.AddCone(emissive, headTop + new Vector3(0.0f, 0.018f, 0.0f), 0.012f, 0.036f, 5, TorchFlameCore);
    }

    internal static void AddEllipsoid(
        SurfaceTool surface,
        Vector3 center,
        Vector3 radii,
        Color topColor,
        Color bottomColor,
        int rings = 6,
        int slices = 10)
    {
        for (int r = 0; r < rings; r++)
        {
            float phi0 = (MathF.PI * r / rings) - (MathF.PI * 0.5f);
            float phi1 = (MathF.PI * (r + 1) / rings) - (MathF.PI * 0.5f);
            float y0 = MathF.Sin(phi0) * radii.Y;
            float y1 = MathF.Sin(phi1) * radii.Y;
            float cos0 = MathF.Cos(phi0);
            float cos1 = MathF.Cos(phi1);
            float tMid = (r + 0.5f) / rings;
            Color col = bottomColor.Lerp(topColor, tMid);

            for (int s = 0; s < slices; s++)
            {
                float a0 = MathF.Tau * s / slices;
                float a1 = MathF.Tau * ((s + 1) % slices) / slices;

                var v00 = center + new Vector3(cos0 * MathF.Cos(a0) * radii.X, y0, cos0 * MathF.Sin(a0) * radii.Z);
                var v10 = center + new Vector3(cos0 * MathF.Cos(a1) * radii.X, y0, cos0 * MathF.Sin(a1) * radii.Z);
                var v01 = center + new Vector3(cos1 * MathF.Cos(a0) * radii.X, y1, cos1 * MathF.Sin(a0) * radii.Z);
                var v11 = center + new Vector3(cos1 * MathF.Cos(a1) * radii.X, y1, cos1 * MathF.Sin(a1) * radii.Z);

                if (r == 0)
                {
                    HexMeshBuilder.AddFlatTriangle(surface, v00, v11, v01, col);
                }
                else if (r == rings - 1)
                {
                    HexMeshBuilder.AddFlatTriangle(surface, v00, v10, v11, col);
                }
                else
                {
                    HexMeshBuilder.AddFlatQuad(surface, v00, v10, v11, v01, col);
                }
            }
        }
    }

    internal static void AddLimb(
        SurfaceTool surface,
        Vector3 start,
        Vector3 end,
        float startRadius,
        float endRadius,
        Color startColor,
        Color endColor,
        int sides = 7)
    {
        Vector3 axis = end - start;
        float len = axis.Length();
        if (len < 1e-5f)
        {
            return;
        }

        Vector3 dir = axis / len;
        Vector3 upRef = MathF.Abs(dir.Y) < 0.92f ? Vector3.Up : Vector3.Right;
        Vector3 right = dir.Cross(upRef).Normalized();
        Vector3 forward = right.Cross(dir).Normalized();
        Color midColor = startColor.Lerp(endColor, 0.5f);

        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;
            Vector3 radial0 = (right * MathF.Cos(a0)) + (forward * MathF.Sin(a0));
            Vector3 radial1 = (right * MathF.Cos(a1)) + (forward * MathF.Sin(a1));

            Vector3 b0 = start + (radial0 * startRadius);
            Vector3 b1 = start + (radial1 * startRadius);
            Vector3 t0 = end + (radial0 * endRadius);
            Vector3 t1 = end + (radial1 * endRadius);

            HexMeshBuilder.AddFlatQuad(surface, t1, t0, b0, b1, midColor);
            HexMeshBuilder.AddFlatTriangle(surface, end, t0, t1, endColor);
            HexMeshBuilder.AddFlatTriangle(surface, start, b1, b0, startColor);
        }
    }
}
