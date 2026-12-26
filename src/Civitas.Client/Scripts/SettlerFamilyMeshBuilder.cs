using Civitas.Application.Presentation;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and caches multi-surface PBR <see cref="ArrayMesh"/> dioramas for the Stone-Age
/// Settler-Family (rugged wildling Father, Mother, Child, shaggy Pack Donkey, and wild Mouflon),
/// dynamically equipping burning pitch torches once <c>tech_fire</c> is unlocked.
/// </summary>
internal static class SettlerFamilyMeshBuilder
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<(bool HasFireTech, bool IsPlayer), ArrayMesh> Cache = new();

    private static StandardMaterial3D? _matteSkinMaterial;
    private static StandardMaterial3D? _matteFurMaterial;
    private static ShaderMaterial? _barkWoodMaterial;
    private static ShaderMaterial? _flintStoneMaterial;

    private static readonly Color PlayerRing = Color.FromHtml("#5C5444");
    private static readonly Color PlayerRingDark = Color.FromHtml("#3A352C");
    private static readonly Color RivalFaction = Color.FromHtml("#7E3D36");
    private static readonly Color RivalDarkRim = Color.FromHtml("#4A231F");

    private static readonly Color SkinSun = Color.FromHtml("#B88664");
    private static readonly Color SkinShade = Color.FromHtml("#8A5E42");
    private static readonly Color BarkWarm = Color.FromHtml("#4F3B2B");
    private static readonly Color BarkDark = Color.FromHtml("#2E2016");
    private static readonly Color TorchFlameOuter = Color.FromHtml("#FF4D08");
    private static readonly Color TorchFlameMid = Color.FromHtml("#FF7D16");
    private static readonly Color TorchFlameCore = Color.FromHtml("#FFC444");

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

            _matteSkinMaterial?.Dispose();
            _matteSkinMaterial = null;
            _matteFurMaterial?.Dispose();
            _matteFurMaterial = null;
            _barkWoodMaterial?.Dispose();
            _barkWoodMaterial = null;
            _flintStoneMaterial?.Dispose();
            _flintStoneMaterial = null;
        }
    }

    private sealed class WildlingMeshBatch : IDisposable
    {
        public SurfaceTool Skin { get; } = CreateTool();
        public SurfaceTool Fur { get; } = CreateTool();
        public SurfaceTool Wood { get; } = CreateTool();
        public SurfaceTool Stone { get; } = CreateTool();
        public SurfaceTool Emissive { get; } = CreateTool();

        private static SurfaceTool CreateTool()
        {
            var tool = new SurfaceTool();
            tool.Begin(Mesh.PrimitiveType.Triangles);
            return tool;
        }

        public ArrayMesh Commit()
        {
            EnsureMaterials();
            var mesh = new ArrayMesh();

            CommitSurfaceIfNonEmpty(Skin, mesh, _matteSkinMaterial!);
            CommitSurfaceIfNonEmpty(Fur, mesh, _matteFurMaterial!);
            CommitSurfaceIfNonEmpty(Wood, mesh, _barkWoodMaterial!);
            CommitSurfaceIfNonEmpty(Stone, mesh, _flintStoneMaterial!);
            CommitSurfaceIfNonEmpty(Emissive, mesh, UnitPbrMaterialLibrary.GetEmissiveMaterial(1.50f));
            return mesh;
        }

        private static void CommitSurfaceIfNonEmpty(SurfaceTool tool, ArrayMesh mesh, Material material)
        {
            int index = mesh.GetSurfaceCount();
            tool.Commit(mesh);
            if (mesh.GetSurfaceCount() > index)
            {
                mesh.SurfaceSetMaterial(index, material);
            }
        }

        public void Dispose()
        {
            Skin.Dispose();
            Fur.Dispose();
            Wood.Dispose();
            Stone.Dispose();
            Emissive.Dispose();
        }
    }

    private static void EnsureMaterials()
    {
        _matteSkinMaterial ??= new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            Roughness = 0.90f,
            Metallic = 0.0f,
            MetallicSpecular = 0.05f,
            DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
        };

        if (_matteFurMaterial is null)
        {
            UnitPbrMaterialLibrary.UnitGpuTextureSet grain = UnitPbrMaterialLibrary.GetTextureSet(UnitMaterialClass.CarvedStone);
            _matteFurMaterial = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                NormalEnabled = true,
                NormalTexture = grain.Normal,
                NormalScale = 0.58f,
                Roughness = 0.96f,
                Metallic = 0.0f,
                MetallicSpecular = 0.03f,
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
                Uv1Triplanar = true,
                Uv1WorldTriplanar = false,
                Uv1Scale = Vector3.One * 14.0f,
                Uv1TriplanarSharpness = 6.0f,
            };
        }

        _barkWoodMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.TreeBark,
            defaultUvScale: 6.5f,
            minRoughness: 0.90f,
            maxSpecular: 0.06f);

        _flintStoneMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.GraniteRock,
            defaultUvScale: 6.0f,
            minRoughness: 0.86f,
            maxSpecular: 0.10f);
    }

    private static ArrayMesh BuildFamilyMesh(bool hasFireTech, bool isPlayerUnit)
    {
        using var b = new WildlingMeshBatch();

        Color factionAccent = isPlayerUnit ? PlayerRing : RivalFaction;
        Color factionDark = isPlayerUnit ? PlayerRingDark : RivalDarkRim;

        HexMeshBuilder.AddFlatRing(b.Stone, new Vector3(0.0f, 0.008f, 0.0f), 0.39f, 0.42f, 0.018f, 24, factionAccent);
        HexMeshBuilder.AddFlatRing(b.Stone, new Vector3(0.0f, 0.008f, 0.0f), 0.365f, 0.39f, 0.018f, 24, factionDark);

        BuildFather(b, new Vector3(-0.09f, 0.020f, 0.13f), hasFireTech, factionAccent);
        BuildMother(b, new Vector3(0.10f, 0.020f, 0.06f), hasFireTech, factionAccent);
        BuildChild(b, new Vector3(0.22f, 0.020f, 0.15f), factionAccent);
        BuildWildDonkey(b, new Vector3(-0.22f, 0.020f, -0.09f), factionAccent);
        BuildWildMouflon(b, new Vector3(0.19f, 0.020f, -0.08f));

        return b.Commit();
    }

    private static void BuildFather(WildlingMeshBatch b, Vector3 origin, bool hasFireTech, Color factionAccent)
    {
        const float yaw = 0.28f;
        Vector3 Local(float lx, float ly, float lz) => RotateYaw(origin, yaw, lx, ly, lz);

        Color rawhide = Color.FromHtml("#4A3D31");
        Color rawhideDark = Color.FromHtml("#2B231C");
        Color wolfFur = Color.FromHtml("#2D2926");
        Color wolfTips = Color.FromHtml("#686159");
        Color legWrap = Color.FromHtml("#594E43");
        Color leather = Color.FromHtml("#271F18");
        Color hair = Color.FromHtml("#211914");
        Color dyedHide = factionAccent.Lerp(rawhide, 0.45f);

        // Striding legs with fur-rimmed rawhide leg wraps & moccasins
        AddArticulatedLimb(b.Skin, Local(-0.028f, 0.155f, 0.006f), Local(-0.032f, 0.082f, 0.034f), Local(-0.030f, 0.004f, 0.024f), 0.020f, 0.016f, 0.013f, SkinShade, legWrap, leather);
        AddArticulatedLimb(b.Skin, Local(0.028f, 0.155f, -0.006f), Local(0.032f, 0.080f, -0.014f), Local(0.030f, 0.004f, -0.044f), 0.020f, 0.016f, 0.013f, SkinShade, legWrap, leather);
        AddSmoothEllipsoid(b.Fur, Local(-0.030f, 0.034f, 0.028f), new Vector3(0.020f, 0.030f, 0.022f), legWrap, leather, yaw, 0.0f, 5, 8, wobbleAmp: 0.003f, mottleAmp: 0.14f);
        AddSmoothEllipsoid(b.Fur, Local(0.030f, 0.032f, -0.032f), new Vector3(0.020f, 0.030f, 0.022f), legWrap, leather, yaw, 0.0f, 5, 8, wobbleAmp: 0.003f, mottleAmp: 0.14f);

        // Solid 3D ragged rawhide loin-kilt + shaggy wolf-pelt fur vest covering torso + shoulder pelt
        AddSolidFurTunic(b.Fur, Local(0.0f, 0.072f, 0.0f), 0.038f, 0.030f, 0.060f, 0.046f, 0.098f, yaw, 0.018f, rawhide, rawhideDark, wolfFur, 14);
        AddSmoothTaperedSegment(b.Fur, Local(0.0f, 0.160f, 0.0f), Local(0.0f, 0.270f, 0.012f), 0.040f, 0.052f, rawhideDark, wolfFur, sides: 10, flattenZ: 0.76f);
        AddSmoothEllipsoid(b.Fur, Local(-0.012f, 0.256f, -0.008f), new Vector3(0.066f, 0.044f, 0.050f), wolfTips, wolfFur, yaw + 0.18f, -0.15f, 7, 12, wobbleAmp: 0.014f, wobbleFreq: 9.0f, mottleAmp: 0.18f);
        AddSmoothEllipsoid(b.Fur, Local(-0.046f, 0.215f, -0.012f), new Vector3(0.026f, 0.048f, 0.032f), wolfTips, wolfFur, yaw, 0.15f, 5, 8, wobbleAmp: 0.008f, mottleAmp: 0.16f);
        AddGnarledBranch(b.Fur, Local(-0.044f, 0.280f, 0.028f), Local(0.036f, 0.185f, 0.036f), 0.008f, 0.007f, leather, leather, 0.004f);
        AddSmoothEllipsoid(b.Fur, Local(0.010f, 0.224f, 0.038f), new Vector3(0.012f, 0.014f, 0.007f), dyedHide, dyedHide, yaw, 0.0f, 4, 7);
        AddSmoothEllipsoid(b.Fur, Local(0.012f, 0.222f, -0.050f), new Vector3(0.034f, 0.046f, 0.026f), wolfTips, rawhideDark, yaw + 0.22f, 0.35f, 6, 10, wobbleAmp: 0.007f, mottleAmp: 0.14f);

        AddSculptedHead(b, Local(0.0f, 0.284f, 0.015f), yaw + 0.06f, 0.08f, 1.0f, SkinSun, SkinShade, hair, hasBeard: true, hairLen: 0.078f);

        if (hasFireTech)
        {
            Vector3 torchHand = Local(-0.074f, 0.278f, 0.044f);
            AddArticulatedLimb(b.Skin, Local(-0.048f, 0.268f, 0.008f), Local(-0.072f, 0.232f, 0.022f), torchHand, 0.017f, 0.013f, 0.012f, wolfFur, SkinSun, SkinShade);
            AddBurningTorch(b, torchHand + new Vector3(-0.006f, -0.014f, 0.006f), length: 0.145f, tiltX: -0.028f, tiltZ: 0.020f);

            Vector3 spearHand = Local(0.064f, 0.205f, 0.036f);
            AddArticulatedLimb(b.Skin, Local(0.048f, 0.268f, 0.014f), Local(0.070f, 0.224f, 0.014f), spearHand, 0.017f, 0.013f, 0.012f, wolfFur, dyedHide, SkinShade);
            AddFlintSpear(b, Local(0.060f, 0.006f, 0.056f), Local(0.072f, 0.372f, 0.016f));
        }
        else
        {
            Vector3 spearHand = Local(0.064f, 0.215f, 0.042f);
            AddArticulatedLimb(b.Skin, Local(0.048f, 0.268f, 0.014f), Local(0.072f, 0.228f, 0.018f), spearHand, 0.017f, 0.013f, 0.012f, wolfFur, dyedHide, SkinShade);
            AddFlintSpear(b, Local(0.062f, 0.006f, 0.062f), Local(0.074f, 0.382f, 0.020f));
            AddArticulatedLimb(b.Skin, Local(-0.048f, 0.268f, 0.008f), Local(-0.066f, 0.215f, -0.008f), Local(-0.058f, 0.162f, 0.016f), 0.017f, 0.013f, 0.012f, wolfFur, SkinSun, SkinShade);
        }
    }

    private static void BuildMother(WildlingMeshBatch b, Vector3 origin, bool hasFireTech, Color factionAccent)
    {
        const float yaw = -0.24f;
        Vector3 Local(float lx, float ly, float lz) => RotateYaw(origin, yaw, lx, ly, lz);

        Color deerskin = Color.FromHtml("#504337");
        Color deerskinDark = Color.FromHtml("#312922");
        Color foxMantle = Color.FromHtml("#3C332B");
        Color foxTips = Color.FromHtml("#786D61");
        Color hair = Color.FromHtml("#201814");
        Color leather = Color.FromHtml("#292019");
        Color dyedSash = factionAccent.Lerp(deerskinDark, 0.45f);

        AddArticulatedLimb(b.Skin, Local(-0.020f, 0.135f, 0.006f), Local(-0.022f, 0.068f, 0.026f), Local(-0.020f, 0.004f, 0.020f), 0.015f, 0.012f, 0.010f, SkinShade, deerskinDark, leather);
        AddArticulatedLimb(b.Skin, Local(0.020f, 0.135f, -0.006f), Local(0.022f, 0.068f, -0.014f), Local(0.020f, 0.004f, -0.032f), 0.015f, 0.012f, 0.010f, SkinShade, deerskinDark, leather);

        // Full solid 3D ragged deerskin dress + chunky shaggy fur shoulder mantle + dyed hide belt + sling-pack
        AddSolidFurTunic(b.Fur, Local(0.0f, 0.038f, 0.0f), 0.035f, 0.029f, 0.056f, 0.044f, 0.125f, yaw, 0.022f, deerskin, deerskinDark, foxMantle, 14);
        AddSmoothTaperedSegment(b.Fur, Local(0.0f, 0.155f, 0.0f), Local(0.0f, 0.252f, 0.008f), 0.034f, 0.044f, deerskinDark, deerskin, sides: 10, flattenZ: 0.78f);
        AddSmoothTaperedSegment(b.Fur, Local(0.0f, 0.154f, 0.0f), Local(0.0f, 0.174f, 0.002f), 0.039f, 0.036f, dyedSash, dyedSash, sides: 10, flattenZ: 0.80f);
        AddSmoothEllipsoid(b.Fur, Local(0.0f, 0.236f, 0.0f), new Vector3(0.056f, 0.034f, 0.044f), foxTips, foxMantle, yaw, -0.08f, 6, 10, wobbleAmp: 0.012f, wobbleFreq: 8.0f, mottleAmp: 0.18f);

        AddSmoothEllipsoid(b.Fur, Local(-0.010f, 0.205f, -0.046f), new Vector3(0.032f, 0.044f, 0.024f), deerskinDark, leather, yaw, 0.22f, 5, 9, wobbleAmp: 0.005f, mottleAmp: 0.14f);
        AddGnarledBranch(b.Wood, Local(-0.018f, 0.210f, -0.048f), Local(-0.032f, 0.285f, -0.068f), 0.005f, 0.003f, BarkWarm, BarkDark, 0.004f);
        AddSmoothEllipsoid(b.Fur, Local(-0.044f, 0.155f, 0.018f), new Vector3(0.020f, 0.030f, 0.024f), deerskinDark, leather, yaw + 0.3f, 0.15f, 5, 8, wobbleAmp: 0.004f);

        AddSculptedHead(b, Local(0.0f, 0.256f, 0.008f), yaw - 0.10f, 0.06f, 0.90f, SkinSun, SkinShade, hair, hasBeard: false, hairLen: 0.102f);

        AddArticulatedLimb(b.Skin, Local(0.040f, 0.240f, 0.006f), Local(0.058f, 0.195f, 0.020f), Local(0.072f, 0.158f, 0.042f), 0.013f, 0.010f, 0.009f, foxMantle, SkinSun, SkinShade);

        if (hasFireTech)
        {
            Vector3 torchHand = Local(-0.062f, 0.254f, 0.050f);
            AddArticulatedLimb(b.Skin, Local(-0.040f, 0.240f, 0.006f), Local(-0.060f, 0.205f, 0.028f), torchHand, 0.013f, 0.010f, 0.009f, foxMantle, SkinSun, SkinShade);
            AddBurningTorch(b, torchHand + new Vector3(0.002f, -0.012f, 0.006f), length: 0.125f, tiltX: 0.016f, tiltZ: 0.026f);
        }
        else
        {
            Vector3 stickHand = Local(-0.056f, 0.188f, 0.026f);
            AddArticulatedLimb(b.Skin, Local(-0.040f, 0.240f, 0.006f), Local(-0.058f, 0.212f, 0.008f), stickHand, 0.013f, 0.010f, 0.009f, foxMantle, SkinSun, SkinShade);
            AddGnarledBranch(b.Wood, Local(-0.062f, 0.006f, 0.044f), Local(-0.048f, 0.275f, 0.006f), 0.009f, 0.007f, BarkWarm, BarkDark, 0.007f);
        }
    }

    private static void BuildChild(WildlingMeshBatch b, Vector3 origin, Color factionAccent)
    {
        const float yaw = -0.38f;
        Vector3 Local(float lx, float ly, float lz) => RotateYaw(origin, yaw, lx, ly, lz);

        Color fawnPelt = Color.FromHtml("#584A3C");
        Color fawnDark = Color.FromHtml("#362D24");
        Color hair = Color.FromHtml("#3A2C21");
        Color dyedCord = factionAccent.Lerp(fawnPelt, 0.45f);

        AddArticulatedLimb(b.Skin, Local(-0.015f, 0.088f, 0.0f), Local(-0.016f, 0.052f, 0.024f), Local(-0.015f, 0.012f, 0.016f), 0.012f, 0.009f, 0.008f, SkinSun, SkinShade, SkinShade);
        AddArticulatedLimb(b.Skin, Local(0.015f, 0.088f, 0.0f), Local(0.016f, 0.048f, -0.010f), Local(0.015f, 0.004f, -0.028f), 0.012f, 0.009f, 0.008f, SkinSun, SkinShade, SkinShade);

        AddSolidFurTunic(b.Fur, Local(0.0f, 0.054f, 0.0f), 0.024f, 0.020f, 0.036f, 0.030f, 0.064f, yaw, 0.012f, fawnPelt, fawnDark, fawnDark, 10);
        AddSmoothTaperedSegment(b.Fur, Local(0.0f, 0.112f, 0.0f), Local(0.0f, 0.165f, 0.004f), 0.026f, 0.028f, fawnDark, fawnPelt, sides: 8, flattenZ: 0.78f);
        AddSmoothTaperedSegment(b.Fur, Local(0.0f, 0.158f, 0.004f), Local(0.0f, 0.168f, 0.005f), 0.022f, 0.019f, dyedCord, dyedCord, sides: 8);

        AddSculptedHead(b, Local(0.0f, 0.168f, 0.005f), yaw + 0.15f, 0.04f, 0.74f, SkinSun, SkinShade, hair, hasBeard: false, hairLen: 0.046f);

        AddArticulatedLimb(b.Skin, Local(-0.028f, 0.155f, 0.0f), Local(-0.044f, 0.140f, -0.012f), Local(-0.056f, 0.148f, -0.024f), 0.010f, 0.008f, 0.007f, fawnPelt, SkinSun, SkinShade);
        AddArticulatedLimb(b.Skin, Local(0.028f, 0.155f, 0.0f), Local(0.044f, 0.132f, 0.016f), Local(0.052f, 0.116f, 0.032f), 0.010f, 0.008f, 0.007f, fawnPelt, SkinSun, SkinShade);
        AddGnarledBranch(b.Wood, Local(0.048f, 0.112f, 0.026f), Local(0.072f, 0.155f, 0.072f), 0.005f, 0.004f, BarkWarm, BarkDark, 0.004f);
    }

    private static void BuildWildDonkey(WildlingMeshBatch b, Vector3 origin, Color factionAccent)
    {
        const float yaw = -2.02f;
        Vector3 Local(float lx, float ly, float lz) => RotateYaw(origin, yaw, lx, ly, lz);

        Color coatTop = Color.FromHtml("#57524C");
        Color coatDark = Color.FromHtml("#35312C");
        Color belly = Color.FromHtml("#7A7368");
        Color hoof = Color.FromHtml("#221F1B");
        Color hideBlanket = Color.FromHtml("#4A3B2E");
        Color furBundle = Color.FromHtml("#3A322A");
        Color dyedStrap = factionAccent.Lerp(hideBlanket, 0.45f);

        AddArticulatedLimb(b.Fur, Local(0.068f, 0.130f, -0.028f), Local(0.078f, 0.072f, -0.028f), Local(0.092f, 0.008f, -0.028f), 0.018f, 0.012f, 0.010f, coatTop, coatDark, coatDark);
        AddArticulatedLimb(b.Fur, Local(0.068f, 0.130f, 0.028f), Local(0.062f, 0.072f, 0.028f), Local(0.056f, 0.008f, 0.028f), 0.018f, 0.012f, 0.010f, coatTop, coatDark, coatDark);
        AddArticulatedLimb(b.Fur, Local(-0.068f, 0.132f, -0.028f), Local(-0.080f, 0.072f, -0.028f), Local(-0.068f, 0.008f, -0.028f), 0.020f, 0.013f, 0.010f, coatTop, coatDark, coatDark);
        AddArticulatedLimb(b.Fur, Local(-0.068f, 0.132f, 0.028f), Local(-0.066f, 0.072f, 0.028f), Local(-0.082f, 0.008f, 0.028f), 0.020f, 0.013f, 0.010f, coatTop, coatDark, coatDark);
        foreach ((float hx, float hz) in new[] { (0.092f, -0.028f), (0.056f, 0.028f), (-0.068f, -0.028f), (-0.082f, 0.028f) })
        {
            AddSmoothEllipsoid(b.Stone, Local(hx, 0.008f, hz), new Vector3(0.014f, 0.010f, 0.012f), hoof, hoof, yaw, 0.0f, 4, 7);
        }

        AddSmoothEllipsoid(b.Fur, Local(0.0f, 0.148f, 0.0f), new Vector3(0.112f, 0.052f, 0.048f), coatTop, belly, yaw, 0.0f, 7, 12, wobbleAmp: 0.005f, mottleAmp: 0.14f);
        AddSmoothEllipsoid(b.Fur, Local(0.058f, 0.155f, 0.0f), new Vector3(0.045f, 0.046f, 0.042f), coatTop, coatDark, yaw, 0.0f, 5, 9, mottleAmp: 0.12f);
        AddSmoothEllipsoid(b.Fur, Local(-0.072f, 0.152f, 0.0f), new Vector3(0.048f, 0.046f, 0.044f), coatTop, coatDark, yaw, 0.0f, 5, 9, mottleAmp: 0.12f);
        AddGnarledBranch(b.Fur, Local(-0.112f, 0.162f, 0.0f), Local(-0.142f, 0.090f, 0.010f), 0.007f, 0.005f, coatDark, hoof, 0.006f);

        AddSmoothTaperedSegment(b.Fur, Local(0.080f, 0.160f, 0.0f), Local(0.132f, 0.236f, 0.006f), 0.032f, 0.022f, coatTop, coatDark, sides: 9, flattenZ: 0.72f);
        for (int m = 0; m < 5; m++)
        {
            float t = m / 4.0f;
            AddSmoothEllipsoid(b.Fur, Local(0.074f + (t * 0.050f), 0.186f + (t * 0.058f), t * 0.005f), new Vector3(0.014f, 0.016f, 0.008f), hoof, coatDark, yaw, -0.4f, 4, 6, wobbleAmp: 0.005f);
        }

        AddSmoothTaperedSegment(b.Fur, Local(0.124f, 0.244f, 0.006f), Local(0.194f, 0.214f, 0.014f), 0.026f, 0.014f, coatTop, belly, sides: 9, flattenZ: 0.78f);
        AddSmoothEllipsoid(b.Fur, Local(0.134f, 0.234f, 0.006f), new Vector3(0.022f, 0.020f, 0.022f), coatTop, coatDark, yaw, 0.0f, 5, 8);
        AddSmoothTaperedSegment(b.Fur, Local(0.126f, 0.256f, -0.005f), Local(0.108f, 0.328f, -0.022f), 0.012f, 0.003f, coatTop, belly, sides: 7, flattenZ: 0.42f);
        AddSmoothTaperedSegment(b.Fur, Local(0.128f, 0.256f, 0.020f), Local(0.114f, 0.324f, 0.038f), 0.012f, 0.003f, coatTop, belly, sides: 7, flattenZ: 0.42f);

        // Solid draped hide saddle blanket + lashed fur packs + travois poles
        AddSolidFurTunic(b.Fur, Local(-0.005f, 0.132f, 0.0f), 0.050f, 0.044f, 0.068f, 0.058f, 0.068f, yaw, 0.012f, hideBlanket, coatDark, furBundle, 12);
        AddSmoothEllipsoid(b.Fur, Local(-0.012f, 0.168f, -0.054f), new Vector3(0.044f, 0.030f, 0.024f), furBundle, hideBlanket, yaw + 0.1f, 0.18f, 5, 9, wobbleAmp: 0.007f, mottleAmp: 0.16f);
        AddSmoothEllipsoid(b.Fur, Local(-0.012f, 0.168f, 0.054f), new Vector3(0.044f, 0.030f, 0.024f), furBundle, hideBlanket, yaw - 0.1f, -0.18f, 5, 9, wobbleAmp: 0.007f, mottleAmp: 0.16f);
        AddSmoothEllipsoid(b.Fur, Local(-0.012f, 0.212f, 0.0f), new Vector3(0.032f, 0.022f, 0.050f), belly, furBundle, yaw, 0.0f, 5, 9, wobbleAmp: 0.006f, mottleAmp: 0.14f);
        AddGnarledBranch(b.Wood, Local(0.035f, 0.215f, -0.045f), Local(-0.145f, 0.072f, -0.065f), 0.007f, 0.006f, BarkWarm, BarkDark, 0.005f);
        AddGnarledBranch(b.Wood, Local(0.035f, 0.215f, 0.045f), Local(-0.145f, 0.072f, 0.065f), 0.007f, 0.006f, BarkWarm, BarkDark, 0.005f);
        AddSmoothEllipsoid(b.Fur, Local(-0.012f, 0.218f, 0.0f), new Vector3(0.034f, 0.024f, 0.012f), dyedStrap, dyedStrap, yaw, 0.0f, 4, 8);
    }

    private static void BuildWildMouflon(WildlingMeshBatch b, Vector3 origin)
    {
        const float yaw = -0.82f;
        Vector3 Local(float lx, float ly, float lz) => RotateYaw(origin, yaw, lx, ly, lz);

        Color woolLight = Color.FromHtml("#B2ACA0");
        Color woolMid = Color.FromHtml("#8A8377");
        Color woolDark = Color.FromHtml("#59534A");
        Color faceDark = Color.FromHtml("#29241F");
        Color hornCol = Color.FromHtml("#665743");

        ReadOnlySpan<(float Lx, float Lz, float Stride)> legs =
        [
            (0.040f, -0.022f, 0.010f), (0.040f, 0.022f, -0.006f),
            (-0.040f, -0.022f, -0.008f), (-0.040f, 0.022f, 0.008f),
        ];
        foreach ((float lx, float lz, float st) in legs)
        {
            AddArticulatedLimb(b.Fur, Local(lx, 0.068f, lz), Local(lx + (st * 0.5f), 0.036f, lz), Local(lx + st, 0.004f, lz), 0.011f, 0.008f, 0.007f, faceDark, faceDark, faceDark);
        }

        AddSmoothEllipsoid(b.Fur, Local(0.0f, 0.092f, 0.0f), new Vector3(0.072f, 0.048f, 0.050f), woolLight, woolDark, yaw, 0.0f, 7, 12, wobbleAmp: 0.014f, wobbleFreq: 10.0f, mottleAmp: 0.18f);
        AddSmoothEllipsoid(b.Fur, Local(0.028f, 0.104f, 0.016f), new Vector3(0.044f, 0.038f, 0.036f), woolLight, woolMid, yaw, 0.0f, 6, 10, wobbleAmp: 0.012f, wobbleFreq: 11.0f, mottleAmp: 0.16f);
        AddSmoothEllipsoid(b.Fur, Local(-0.030f, 0.098f, -0.016f), new Vector3(0.046f, 0.038f, 0.038f), woolMid, woolDark, yaw, 0.0f, 6, 10, wobbleAmp: 0.012f, wobbleFreq: 11.0f, mottleAmp: 0.16f);
        AddSmoothEllipsoid(b.Fur, Local(-0.066f, 0.094f, 0.0f), new Vector3(0.022f, 0.020f, 0.020f), woolMid, woolDark, yaw, 0.0f, 5, 8, wobbleAmp: 0.008f);

        AddSmoothTaperedSegment(b.Fur, Local(0.058f, 0.122f, 0.0f), Local(0.102f, 0.106f, 0.0f), 0.022f, 0.013f, faceDark, faceDark, sides: 8, flattenZ: 0.78f);
        AddSmoothEllipsoid(b.Fur, Local(0.050f, 0.108f, 0.0f), new Vector3(0.026f, 0.024f, 0.024f), woolMid, woolDark, yaw, 0.0f, 5, 8, wobbleAmp: 0.008f);
        AddCurvedHorn(b.Fur, Local(0.066f, 0.134f, -0.014f), yaw, sideSign: -1.0f, hornCol);
        AddCurvedHorn(b.Fur, Local(0.066f, 0.134f, 0.014f), yaw, sideSign: 1.0f, hornCol);
    }

    private static void AddCurvedHorn(SurfaceTool surf, Vector3 basePos, float yaw, float sideSign, Color col)
    {
        Vector3 mid = basePos + RotateOffset(yaw, -0.016f, 0.026f, sideSign * 0.018f);
        Vector3 tip = basePos + RotateOffset(yaw, -0.036f, 0.008f, sideSign * 0.026f);
        AddGnarledBranch(surf, basePos, mid, 0.008f, 0.005f, col, col, 0.0f);
        AddGnarledBranch(surf, mid, tip, 0.005f, 0.002f, col, col * 0.78f, 0.0f);
    }

    private static void AddSculptedHead(
        WildlingMeshBatch b, Vector3 neckBase, float yaw, float tiltPitch, float scale,
        Color skinTop, Color skinBot, Color hairCol, bool hasBeard, float hairLen)
    {
        Vector3 L(float lx, float ly, float lz) => RotateYaw(neckBase, yaw, lx * scale, ly * scale, lz * scale);

        AddSmoothTaperedSegment(b.Skin, L(0.0f, -0.010f, 0.0f), L(0.0f, 0.024f, 0.004f), 0.015f * scale, 0.013f * scale, skinBot, skinTop, sides: 8);
        AddSmoothEllipsoid(b.Skin, L(0.0f, 0.044f, 0.006f), new Vector3(0.028f, 0.033f, 0.031f) * scale, skinTop, skinBot, yaw, tiltPitch, 7, 11);
        AddSmoothEllipsoid(b.Skin, L(0.0f, 0.028f, 0.014f), new Vector3(0.021f, 0.017f, 0.021f) * scale, skinTop, skinBot, yaw, tiltPitch, 5, 9);
        AddSmoothEllipsoid(b.Skin, L(0.0f, 0.046f, 0.033f), new Vector3(0.007f, 0.010f, 0.009f) * scale, skinTop, skinBot, yaw, tiltPitch, 4, 7);
        AddSmoothEllipsoid(b.Skin, L(0.0f, 0.055f, 0.027f), new Vector3(0.020f, 0.007f, 0.009f) * scale, skinBot, skinBot, yaw, tiltPitch, 4, 8);

        if (hasBeard)
        {
            Color beardTip = hairCol.Lerp(Color.FromHtml("#5B4638"), 0.30f);
            AddSmoothEllipsoid(b.Fur, L(0.0f, 0.022f, 0.024f), new Vector3(0.023f, 0.024f, 0.019f) * scale, hairCol, beardTip, yaw, 0.12f, 6, 9, wobbleAmp: 0.006f * scale, wobbleFreq: 9.0f, mottleAmp: 0.16f);
            AddSmoothTaperedSegment(b.Fur, L(-0.008f, 0.020f, 0.026f), L(-0.010f, -0.008f, 0.024f), 0.012f * scale, 0.003f * scale, hairCol, beardTip, sides: 6);
            AddSmoothTaperedSegment(b.Fur, L(0.008f, 0.020f, 0.026f), L(0.010f, -0.008f, 0.024f), 0.012f * scale, 0.003f * scale, hairCol, beardTip, sides: 6);
        }

        Color hairTip = hairCol.Lerp(Color.FromHtml("#5E4332"), 0.28f);
        AddSmoothEllipsoid(b.Fur, L(0.0f, 0.062f, -0.002f), new Vector3(0.034f, 0.025f, 0.036f) * scale, hairCol, hairTip, yaw, tiltPitch, 6, 10, wobbleAmp: 0.008f * scale, wobbleFreq: 10.0f, mottleAmp: 0.14f);
        for (int i = -2; i <= 2; i++)
        {
            float ang = i * 0.44f;
            float sx = MathF.Sin(ang) * 0.028f;
            float sz = -MathF.Cos(ang) * 0.026f;
            AddSmoothTaperedSegment(b.Fur, L(sx, 0.056f, sz), L(sx * 1.32f, 0.056f - hairLen, sz - (0.018f * MathF.Cos(ang))), 0.013f * scale, 0.003f * scale, hairCol, hairTip, sides: 6);
        }
    }

    internal static void AddSolidFurTunic(
        SurfaceTool surf, Vector3 bottomCenter, float topRx, float topRz, float botRx, float botRz,
        float height, float yaw, float jagAmp, Color topCol, Color botCol, Color trimCol, int slices = 14)
    {
        float cosY = MathF.Cos(yaw), sinY = MathF.Sin(yaw);
        Vector3 ToWorld(Vector3 v) => bottomCenter + new Vector3((v.X * cosY) + (v.Z * sinY), v.Y, (-v.X * sinY) + (v.Z * cosY));
        Vector3 topCap = ToWorld(new Vector3(0.0f, height, 0.0f));
        Vector3 botCap = ToWorld(new Vector3(0.0f, jagAmp * 0.4f, 0.0f));

        for (int s = 0; s < slices; s++)
        {
            float a0 = MathF.Tau * s / slices, a1 = MathF.Tau * ((s + 1) % slices) / slices;
            float j0 = (MathF.Sin((a0 * 5.0f) + 0.7f) * 0.55f) + (MathF.Cos(a0 * 3.0f) * 0.45f);
            float j1 = (MathF.Sin((a1 * 5.0f) + 0.7f) * 0.55f) + (MathF.Cos(a1 * 3.0f) * 0.45f);
            float rs0 = 1.0f + (0.14f * MathF.Sin(a0 * 4.0f)), rs1 = 1.0f + (0.14f * MathF.Sin(a1 * 4.0f));

            Vector3 t0 = ToWorld(new Vector3(MathF.Cos(a0) * topRx, height, MathF.Sin(a0) * topRz));
            Vector3 t1 = ToWorld(new Vector3(MathF.Cos(a1) * topRx, height, MathF.Sin(a1) * topRz));
            Vector3 b0 = ToWorld(new Vector3(MathF.Cos(a0) * botRx * rs0, jagAmp * 0.5f * (1.0f + j0), MathF.Sin(a0) * botRz * rs0));
            Vector3 b1 = ToWorld(new Vector3(MathF.Cos(a1) * botRx * rs1, jagAmp * 0.5f * (1.0f + j1), MathF.Sin(a1) * botRz * rs1));
            Vector3 n0 = (ToWorld(new Vector3(MathF.Cos(a0), 0.25f, MathF.Sin(a0))) - bottomCenter).Normalized();
            Vector3 n1 = (ToWorld(new Vector3(MathF.Cos(a1), 0.25f, MathF.Sin(a1))) - bottomCenter).Normalized();
            Color cb0 = botCol.Lerp(trimCol, 0.35f + (0.25f * j0)), cb1 = botCol.Lerp(trimCol, 0.35f + (0.25f * j1));

            // Outward-facing winding in XZ clockwise angle space: t1 -> t0 -> b0 and t1 -> b0 -> b1
            HexMeshBuilder.AddSmoothTriangle(surf, t1, t0, b0, n1, n0, n0, topCol, topCol, cb0);
            HexMeshBuilder.AddSmoothTriangle(surf, t1, b0, b1, n1, n0, n1, topCol, cb0, cb1);
            HexMeshBuilder.AddSmoothTriangle(surf, topCap, t0, t1, Vector3.Up, Vector3.Up, Vector3.Up, topCol, topCol, topCol);
            HexMeshBuilder.AddSmoothTriangle(surf, botCap, b1, b0, Vector3.Down, Vector3.Down, Vector3.Down, botCol, cb1, cb0);
        }
    }

    private static void AddFlintSpear(WildlingMeshBatch b, Vector3 butt, Vector3 tip)
    {
        AddGnarledBranch(b.Wood, butt, tip, 0.009f, 0.007f, BarkWarm, BarkDark, 0.009f);
        Vector3 dir = (tip - butt).Normalized();
        AddSmoothTaperedSegment(b.Fur, tip - (dir * 0.018f), tip + (dir * 0.004f), 0.011f, 0.009f, Color.FromHtml("#523623"), Color.FromHtml("#523623"), sides: 7);
        AddSmoothTaperedSegment(b.Stone, tip, tip + (dir * 0.052f), 0.012f, 0.001f, Color.FromHtml("#8B8A84"), Color.FromHtml("#565753"), sides: 5, flattenZ: 0.45f);
    }

    private static void AddBurningTorch(WildlingMeshBatch b, Vector3 handleBottom, float length, float tiltX, float tiltZ)
    {
        Vector3 headTop = handleBottom + new Vector3(tiltX, length, tiltZ);
        AddGnarledBranch(b.Wood, handleBottom, headTop, 0.008f, 0.011f, BarkWarm, BarkDark, 0.005f);
        AddSmoothEllipsoid(b.Fur, headTop, new Vector3(0.016f, 0.020f, 0.016f), Color.FromHtml("#4A301C"), Color.FromHtml("#2B1C10"), 0.0f, 0.0f, 5, 8, wobbleAmp: 0.003f);
        AddFlameTongue(b.Emissive, headTop + new Vector3(0.0f, 0.012f, 0.0f), 0.020f, 0.060f, new Vector3(0.006f, 0.0f, 0.004f), TorchFlameOuter);
        AddFlameTongue(b.Emissive, headTop + new Vector3(-0.006f, 0.014f, 0.004f), 0.014f, 0.044f, new Vector3(-0.008f, 0.0f, 0.006f), TorchFlameMid);
        AddFlameTongue(b.Emissive, headTop + new Vector3(0.002f, 0.016f, -0.002f), 0.010f, 0.034f, new Vector3(0.002f, 0.0f, -0.004f), TorchFlameCore);
    }

    internal static void AddFlameTongue(SurfaceTool emissive, Vector3 basePos, float radius, float height, Vector3 tipDrift, Color color)
    {
        const int rings = 4, sides = 6;
        for (int r = 0; r < rings; r++)
        {
            float t0 = (float)r / rings, t1 = (float)(r + 1) / rings;
            float rad0 = radius * (1.0f - (t0 * 0.85f)), rad1 = radius * (1.0f - (t1 * 0.98f));
            Vector3 c0 = basePos + new Vector3(0.0f, height * t0, 0.0f) + (tipDrift * (t0 * t0));
            Vector3 c1 = basePos + new Vector3(0.0f, height * t1, 0.0f) + (tipDrift * (t1 * t1));
            for (int s = 0; s < sides; s++)
            {
                float a0 = MathF.Tau * s / sides, a1 = MathF.Tau * ((s + 1) % sides) / sides;
                Vector3 b0 = c0 + new Vector3(MathF.Cos(a0) * rad0, 0.0f, MathF.Sin(a0) * rad0);
                Vector3 b1 = c0 + new Vector3(MathF.Cos(a1) * rad0, 0.0f, MathF.Sin(a1) * rad0);
                if (r == rings - 1)
                {
                    HexMeshBuilder.AddFlatTriangle(emissive, b1, b0, c1, color);
                }
                else
                {
                    Vector3 u0 = c1 + new Vector3(MathF.Cos(a0) * rad1, 0.0f, MathF.Sin(a0) * rad1);
                    Vector3 u1 = c1 + new Vector3(MathF.Cos(a1) * rad1, 0.0f, MathF.Sin(a1) * rad1);
                    HexMeshBuilder.AddFlatQuad(emissive, u1, u0, b0, b1, color);
                }
            }
        }
    }

    internal static void AddArticulatedLimb(
        SurfaceTool surf, Vector3 start, Vector3 joint, Vector3 end,
        float rStart, float rJoint, float rEnd, Color cStart, Color cJoint, Color cEnd, int sides = 8)
    {
        AddSmoothTaperedSegment(surf, start, joint, rStart, rJoint, cStart, cJoint, sides);
        AddSmoothTaperedSegment(surf, joint, end, rJoint, rEnd, cJoint, cEnd, sides);
        AddSmoothEllipsoid(surf, joint, Vector3.One * (rJoint * 1.04f), cJoint, cJoint, 0.0f, 0.0f, 4, sides);
    }

    internal static void AddGnarledBranch(
        SurfaceTool surf, Vector3 start, Vector3 end, float r0, float r1, Color c0, Color c1, float crookAmp = 0.006f)
    {
        Vector3 axis = end - start;
        if (axis.LengthSquared() < 1e-8f)
        {
            return;
        }

        Vector3 perp = axis.Cross(MathF.Abs(axis.Normalized().Y) < 0.9f ? Vector3.Up : Vector3.Right).Normalized();
        Vector3 mid = ((start + end) * 0.5f) + (perp * crookAmp);
        Color midCol = c0.Lerp(c1, 0.5f);
        float rMid = (r0 + r1) * 0.52f;
        AddSmoothTaperedSegment(surf, start, mid, r0, rMid, c0, midCol, 7);
        AddSmoothTaperedSegment(surf, mid, end, rMid, r1, midCol, c1, 7);
    }

    internal static void AddSmoothEllipsoid(
        SurfaceTool surf, Vector3 center, Vector3 radii, Color topColor, Color bottomColor,
        float yaw = 0.0f, float pitch = 0.0f, int rings = 6, int slices = 10,
        float wobbleAmp = 0.0f, float wobbleFreq = 7.0f, float mottleAmp = 0.0f)
    {
        float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw), cp = MathF.Cos(pitch), sp = MathF.Sin(pitch);
        Vector3 TransformDir(Vector3 local)
        {
            float py = (local.Y * cp) - (local.Z * sp), pz = (local.Y * sp) + (local.Z * cp);
            return new Vector3((local.X * cy) + (pz * sy), py, (-local.X * sy) + (pz * cy));
        }

        (Vector3 Pos, Vector3 Norm, Color Col) VertexAt(int r, int s)
        {
            float phi = (MathF.PI * r / rings) - (MathF.PI * 0.5f), theta = MathF.Tau * (s % slices) / slices;
            float cosP = MathF.Cos(phi), sinP = MathF.Sin(phi), cosT = MathF.Cos(theta), sinT = MathF.Sin(theta);
            float wobble = wobbleAmp > 0.0f
                ? 1.0f + (wobbleAmp / MathF.Max(0.01f, radii.X) * MathF.Sin((theta * wobbleFreq) + (phi * 5.0f)) * cosP)
                : 1.0f;
            var localPos = new Vector3(cosP * cosT * radii.X, sinP * radii.Y, cosP * sinT * radii.Z) * wobble;
            var localNorm = new Vector3(cosP * cosT / MathF.Max(1e-4f, radii.X), sinP / MathF.Max(1e-4f, radii.Y), cosP * sinT / MathF.Max(1e-4f, radii.Z)).Normalized();
            Color c = bottomColor.Lerp(topColor, (sinP * 0.5f) + 0.5f);
            if (mottleAmp > 0.0f)
            {
                float factor = 1.0f + (MathF.Sin((theta * 7.0f) + (phi * 11.0f)) * MathF.Cos((theta * 3.0f) - (phi * 5.0f)) * mottleAmp);
                c = new Color(Math.Clamp(c.R * factor, 0.02f, 0.95f), Math.Clamp(c.G * factor, 0.02f, 0.95f), Math.Clamp(c.B * factor, 0.02f, 0.95f), c.A);
            }

            return (center + TransformDir(localPos), TransformDir(localNorm).Normalized(), c);
        }

        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < slices; s++)
            {
                (Vector3 p00, Vector3 n00, Color c00) = VertexAt(r, s);
                (Vector3 p10, Vector3 n10, Color c10) = VertexAt(r, s + 1);
                (Vector3 p01, Vector3 n01, Color c01) = VertexAt(r + 1, s);
                (Vector3 p11, Vector3 n11, Color c11) = VertexAt(r + 1, s + 1);
                if (r > 0)
                {
                    HexMeshBuilder.AddSmoothTriangle(surf, p00, p10, p11, n00, n10, n11, c00, c10, c11);
                }

                if (r < rings - 1)
                {
                    HexMeshBuilder.AddSmoothTriangle(surf, p00, p11, p01, n00, n11, n01, c00, c11, c01);
                }
            }
        }
    }

    internal static void AddSmoothTaperedSegment(
        SurfaceTool surf, Vector3 start, Vector3 end, float startRadius, float endRadius,
        Color startColor, Color endColor, int sides = 8, float flattenZ = 1.0f)
    {
        Vector3 axis = end - start;
        float len = axis.Length();
        if (len < 1e-5f)
        {
            return;
        }

        Vector3 dir = axis / len;
        Vector3 right = dir.Cross(MathF.Abs(dir.Y) < 0.92f ? Vector3.Up : Vector3.Right).Normalized();
        Vector3 forward = right.Cross(dir).Normalized();
        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides, a1 = MathF.Tau * ((i + 1) % sides) / sides;
            Vector3 r0 = (right * MathF.Cos(a0)) + (forward * (MathF.Sin(a0) * flattenZ));
            Vector3 r1 = (right * MathF.Cos(a1)) + (forward * (MathF.Sin(a1) * flattenZ));
            Vector3 n0 = r0.Normalized(), n1 = r1.Normalized();
            Vector3 b0 = start + (r0 * startRadius), b1 = start + (r1 * startRadius);
            Vector3 t0 = end + (r0 * endRadius), t1 = end + (r1 * endRadius);
            HexMeshBuilder.AddSmoothTriangle(surf, t1, t0, b0, n1, n0, n0, endColor, endColor, startColor);
            HexMeshBuilder.AddSmoothTriangle(surf, t1, b0, b1, n1, n0, n1, endColor, startColor, startColor);
            HexMeshBuilder.AddSmoothTriangle(surf, end, t0, t1, dir, dir, dir, endColor, endColor, endColor);
            HexMeshBuilder.AddSmoothTriangle(surf, start, b1, b0, -dir, -dir, -dir, startColor, startColor, startColor);
        }
    }

    private static Vector3 RotateYaw(Vector3 origin, float yaw, float lx, float ly, float lz) =>
        origin + RotateOffset(yaw, lx, ly, lz);

    private static Vector3 RotateOffset(float yaw, float lx, float ly, float lz)
    {
        float c = MathF.Cos(yaw), s = MathF.Sin(yaw);
        return new Vector3((lx * c) + (lz * s), ly, (-lx * s) + (lz * c));
    }
}
