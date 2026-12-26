using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and caches the multi-surface PBR <see cref="ArrayMesh"/> for the Stage-1 Ur-Siedlung
/// (Steinkreis of mossy granite boulders, warm mud-brick and thatch round Lehmhütte, and
/// central Lagerfeuer that remains unlit before <c>tech_fire</c> and burns brightly afterward).
/// </summary>
internal static class UrSiedlungMeshBuilder
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<bool, ArrayMesh> Cache = new();

    private static readonly Color CyanFaction = Color.FromHtml("#3D8E9B");
    private static readonly Color CyanDarkRim = Color.FromHtml("#265963");
    private static readonly Color WoodWarm = Color.FromHtml("#7A5638");
    private static readonly Color WoodDark = Color.FromHtml("#4B321E");
    private static readonly Color EmberRed = Color.FromHtml("#B83B14");
    private static readonly Color FlameOrange = Color.FromHtml("#FF831F");
    private static readonly Color FlameGold = Color.FromHtml("#FFD166");

    public static readonly Vector3 CampfireLocalOffset = new(0.14f, 0.0f, 0.14f);

    public static ArrayMesh GetMesh(bool hasFireTech)
    {
        lock (CacheLock)
        {
            if (Cache.TryGetValue(hasFireTech, out ArrayMesh? cached))
            {
                return cached;
            }

            ArrayMesh created = BuildUrSiedlungMesh(hasFireTech);
            Cache[hasFireTech] = created;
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

    private static ArrayMesh BuildUrSiedlungMesh(bool hasFireTech)
    {
        using var b = new UnitFigureMeshBuilder.MultiSurfacePbrMesh();

        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool thatch = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);

        // Subtle cyan settlement perimeter + natural warm hearth clearing (no tiled stone slab)
        HexMeshBuilder.AddFlatRing(b.Emissive, Vector3.Zero, 0.44f, 0.51f, 0.020f, 24, CyanFaction);
        HexMeshBuilder.AddFlatRing(stone, Vector3.Zero, 0.40f, 0.44f, 0.020f, 24, CyanDarkRim);
        HexMeshBuilder.AddTaperedFrustum(cloth, CampfireLocalOffset + new Vector3(0.0f, 0.004f, 0.0f), 0.145f, 0.125f, 0.012f, 12, Color.FromHtml("#5B4A38"), Color.FromHtml("#44372A"));

        AddSteinkreis(stone);
        AddLehmhuette(stone, wood, thatch, cloth, b.Emissive, new Vector3(-0.12f, 0.014f, -0.10f));
        AddLagerfeuer(stone, wood, b.Emissive, CampfireLocalOffset + new Vector3(0.0f, 0.014f, 0.0f), hasFireTech);

        return b.Commit(uvScale: 3.4f, emissiveEnergy: 1.65f);
    }

    private static void AddSteinkreis(SurfaceTool stone)
    {
        Color graniteTop = Color.FromHtml("#837E75");
        Color graniteSide = Color.FromHtml("#59554E");
        Color mossCap = Color.FromHtml("#5C7348");

        // 10 varied standing/seated stones forming a natural circle with a front entrance gap
        ReadOnlySpan<(float AngleDeg, float Radius, float Rx, float Ry, float Rz, bool Mossy)> boulders =
        [
            (40.0f,  0.40f, 0.056f, 0.054f, 0.048f, true),
            (72.0f,  0.41f, 0.064f, 0.072f, 0.050f, true),
            (108.0f, 0.39f, 0.052f, 0.046f, 0.054f, false),
            (142.0f, 0.41f, 0.068f, 0.080f, 0.055f, true),
            (176.0f, 0.40f, 0.054f, 0.058f, 0.048f, false),
            (212.0f, 0.41f, 0.062f, 0.070f, 0.052f, true),
            (248.0f, 0.40f, 0.058f, 0.050f, 0.056f, false),
            (284.0f, 0.41f, 0.066f, 0.076f, 0.050f, true),
            (318.0f, 0.39f, 0.050f, 0.048f, 0.046f, true),
            (350.0f, 0.40f, 0.054f, 0.052f, 0.048f, false),
        ];

        for (int i = 0; i < boulders.Length; i++)
        {
            (float deg, float rad, float rx, float ry, float rz, bool mossy) = boulders[i];
            float a = deg * MathF.PI / 180.0f;
            var pos = new Vector3(MathF.Cos(a) * rad, 0.016f + (ry * 0.55f), MathF.Sin(a) * rad);
            Color top = mossy ? graniteTop.Lerp(mossCap, 0.52f) : graniteTop;
            SettlerFamilyMeshBuilder.AddEllipsoid(stone, pos, new Vector3(rx, ry, rz), top, graniteSide, rings: 4, slices: 7);

            if ((i & 1) == 0)
            {
                float pAng = a + 0.14f;
                var pebblePos = new Vector3(MathF.Cos(pAng) * (rad - 0.045f), 0.022f, MathF.Sin(pAng) * (rad - 0.045f));
                SettlerFamilyMeshBuilder.AddEllipsoid(stone, pebblePos, new Vector3(0.026f, 0.018f, 0.024f), graniteTop, graniteSide, rings: 3, slices: 6);
            }
        }
    }

    private static void AddLehmhuette(
        SurfaceTool stone,
        SurfaceTool wood,
        SurfaceTool thatch,
        SurfaceTool cloth,
        SurfaceTool emissive,
        Vector3 hutPos)
    {
        Color stoneBase = Color.FromHtml("#6B5A49");
        Color adobeWall = Color.FromHtml("#B88557");
        Color adobeShade = Color.FromHtml("#8F623C");
        Color doorwayDark = Color.FromHtml("#221913");
        Color strawLight = Color.FromHtml("#C8A75D");
        Color strawMid = Color.FromHtml("#A68642");
        Color strawDark = Color.FromHtml("#7F642E");
        Color clayPot = Color.FromHtml("#A95736");

        // Cobblestone foundation + warm sun-baked mud-brick round wall (using smooth woven-clay texture to avoid harsh block seams)
        HexMeshBuilder.AddTaperedFrustum(stone, hutPos, 0.215f, 0.205f, 0.032f, 12, stoneBase, stoneBase);
        HexMeshBuilder.AddTaperedFrustum(thatch, hutPos + new Vector3(0.0f, 0.032f, 0.0f), 0.200f, 0.184f, 0.168f, 12, adobeWall, adobeShade);

        // Timber-framed arched doorway facing +X / +Z toward the campfire
        const float doorAngle = 0.78f;
        float dx = MathF.Cos(doorAngle);
        float dz = MathF.Sin(doorAngle);
        Vector3 doorCenter = hutPos + new Vector3(dx * 0.185f, 0.088f, dz * 0.185f);
        Vector3 doorSide = new(-dz, 0.0f, dx);

        HexMeshBuilder.AddBox(stone, doorCenter, new Vector3(0.072f, 0.118f, 0.072f), doorwayDark, doorwayDark);
        SettlerFamilyMeshBuilder.AddLimb(wood, doorCenter - (doorSide * 0.044f) + new Vector3(0.0f, -0.06f, 0.0f), doorCenter - (doorSide * 0.044f) + new Vector3(0.0f, 0.068f, 0.0f), 0.012f, 0.011f, WoodWarm, WoodDark);
        SettlerFamilyMeshBuilder.AddLimb(wood, doorCenter + (doorSide * 0.044f) + new Vector3(0.0f, -0.06f, 0.0f), doorCenter + (doorSide * 0.044f) + new Vector3(0.0f, 0.068f, 0.0f), 0.012f, 0.011f, WoodWarm, WoodDark);
        SettlerFamilyMeshBuilder.AddLimb(wood, doorCenter - (doorSide * 0.056f) + new Vector3(0.0f, 0.066f, 0.0f), doorCenter + (doorSide * 0.056f) + new Vector3(0.0f, 0.066f, 0.0f), 0.014f, 0.014f, WoodWarm, WoodDark);

        // Clay amphora/water pot beside doorway
        Vector3 potPos = hutPos + new Vector3(dx * 0.21f, 0.0f, dz * 0.21f) + (doorSide * 0.095f);
        HexMeshBuilder.AddTaperedFrustum(stone, potPos, 0.022f, 0.032f, 0.042f, 8, clayPot, clayPot);
        HexMeshBuilder.AddTaperedFrustum(stone, potPos + new Vector3(0.0f, 0.042f, 0.0f), 0.032f, 0.018f, 0.022f, 8, clayPot, adobeShade);

        // 2-tier overhanging conical golden-straw thatch roof + wooden roof smoke-crown
        Vector3 roofBase = hutPos + new Vector3(0.0f, 0.188f, 0.0f);
        HexMeshBuilder.AddTaperedFrustum(thatch, roofBase, 0.258f, 0.165f, 0.095f, 12, strawMid, strawDark);
        HexMeshBuilder.AddCone(thatch, roofBase + new Vector3(0.0f, 0.088f, 0.0f), 0.182f, 0.135f, 12, strawLight);
        HexMeshBuilder.AddTaperedFrustum(wood, roofBase + new Vector3(0.0f, 0.205f, 0.0f), 0.026f, 0.014f, 0.042f, 6, WoodWarm, WoodDark);

        // Small pioneer clan banner pole beside the mud hut
        Vector3 poleBase = hutPos + new Vector3(-0.19f, 0.0f, 0.13f);
        SettlerFamilyMeshBuilder.AddLimb(wood, poleBase, poleBase + new Vector3(0.0f, 0.44f, 0.0f), 0.013f, 0.010f, WoodWarm, WoodDark);
        Vector3 fTop = poleBase + new Vector3(0.0f, 0.43f, 0.0f);
        Vector3 fBot = poleBase + new Vector3(0.0f, 0.30f, 0.0f);
        Vector3 fTip = poleBase + new Vector3(0.15f, 0.365f, 0.0f);
        HexMeshBuilder.AddFlatTriangle(emissive, fTop, fTip, fBot, CyanFaction);
        HexMeshBuilder.AddFlatTriangle(emissive, fTop, fBot, fTip, CyanFaction);
        HexMeshBuilder.AddBox(cloth, poleBase + new Vector3(0.0f, 0.445f, 0.0f), new Vector3(0.024f, 0.020f, 0.024f), Color.FromHtml("#C49648"), WoodDark);
    }

    private static void AddLagerfeuer(
        SurfaceTool stone,
        SurfaceTool wood,
        SurfaceTool emissive,
        Vector3 firePos,
        bool hasFireTech)
    {
        Color hearthTop = Color.FromHtml("#747068");
        Color hearthSide = Color.FromHtml("#4B4842");
        Color coldAsh = Color.FromHtml("#34312E");

        // 8 hearth stones around the firepit
        const int stoneCount = 8;
        for (int i = 0; i < stoneCount; i++)
        {
            float a = MathF.Tau * i / stoneCount;
            Vector3 sp = firePos + new Vector3(MathF.Cos(a) * 0.088f, 0.016f, MathF.Sin(a) * 0.088f);
            SettlerFamilyMeshBuilder.AddEllipsoid(stone, sp, new Vector3(0.025f, 0.018f, 0.022f), hearthTop, hearthSide, rings: 3, slices: 6);
        }

        // Firepit bed (cold ash before Fire tech; glowing embers after Fire tech)
        if (hasFireTech)
        {
            HexMeshBuilder.AddTaperedFrustum(emissive, firePos, 0.068f, 0.056f, 0.018f, 8, EmberRed, EmberRed);
        }
        else
        {
            HexMeshBuilder.AddTaperedFrustum(stone, firePos, 0.066f, 0.054f, 0.014f, 8, coldAsh, coldAsh);
        }

        // Crossed firewood logs
        Color logCol = hasFireTech ? Color.FromHtml("#4A2B18") : WoodWarm;
        Color logEnd = hasFireTech ? Color.FromHtml("#2B190E") : WoodDark;
        SettlerFamilyMeshBuilder.AddLimb(wood, firePos + new Vector3(-0.065f, 0.015f, -0.045f), firePos + new Vector3(0.065f, 0.048f, 0.045f), 0.014f, 0.012f, logCol, logEnd);
        SettlerFamilyMeshBuilder.AddLimb(wood, firePos + new Vector3(0.065f, 0.015f, -0.045f), firePos + new Vector3(-0.065f, 0.048f, 0.045f), 0.014f, 0.012f, logCol, logEnd);
        SettlerFamilyMeshBuilder.AddLimb(wood, firePos + new Vector3(0.0f, 0.016f, -0.070f), firePos + new Vector3(0.0f, 0.056f, 0.065f), 0.013f, 0.011f, logCol, logEnd);

        if (!hasFireTech)
        {
            return;
        }

        // Warm sculpted flames + glowing rising embers
        HexMeshBuilder.AddCone(emissive, firePos + new Vector3(0.0f, 0.024f, 0.0f), 0.052f, 0.135f, 6, FlameOrange);
        HexMeshBuilder.AddCone(emissive, firePos + new Vector3(-0.022f, 0.024f, 0.016f), 0.032f, 0.095f, 5, FlameOrange);
        HexMeshBuilder.AddCone(emissive, firePos + new Vector3(0.024f, 0.024f, -0.014f), 0.030f, 0.090f, 5, FlameOrange);
        HexMeshBuilder.AddCone(emissive, firePos + new Vector3(0.004f, 0.032f, 0.004f), 0.028f, 0.098f, 5, FlameGold);

        HexMeshBuilder.AddBox(emissive, firePos + new Vector3(-0.018f, 0.175f, 0.012f), new Vector3(0.014f, 0.018f, 0.014f), FlameGold, FlameOrange);
        HexMeshBuilder.AddBox(emissive, firePos + new Vector3(0.020f, 0.195f, -0.010f), new Vector3(0.012f, 0.016f, 0.012f), FlameGold, FlameOrange);
    }
}
