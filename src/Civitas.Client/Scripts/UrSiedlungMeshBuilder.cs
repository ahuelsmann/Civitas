using Civitas.Application.Presentation;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and caches the multi-surface PBR <see cref="ArrayMesh"/> for the Stage-1 Ur-Siedlung
/// in Style 4 (Rau-Prähistorisch Nordisch): a megalithic mossy stone circle with a towering stone
/// trilithon archway, an A-frame dark-timber and animal-hide mud hut with ridge antlers, pottery,
/// drying rack, and soft rising hearth smoke, plus a blazing stone-ringed campfire.
/// </summary>
internal static class UrSiedlungMeshBuilder
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<bool, ArrayMesh> Cache = new();

    private static ShaderMaterial? _daubMaterial;
    private static ShaderMaterial? _barkMaterial;
    private static ShaderMaterial? _mossyStoneMaterial;
    private static ShaderMaterial? _graniteMaterial;
    private static StandardMaterial3D? _matteHideMaterial;
    private static StandardMaterial3D? _smokeMaterial;

    private static readonly Color BronzeCurb = Color.FromHtml("#635B49");
    private static readonly Color BronzeCurbShade = Color.FromHtml("#3D392F");
    private static readonly Color TimberDark = Color.FromHtml("#3B2B1E");
    private static readonly Color TimberDeep = Color.FromHtml("#221810");
    private static readonly Color EmberRed = Color.FromHtml("#B83512");
    private static readonly Color FlameOrange = Color.FromHtml("#FF4D08");
    private static readonly Color FlameMid = Color.FromHtml("#FF7D16");
    private static readonly Color FlameGold = Color.FromHtml("#FFC444");

    public static readonly Vector3 CampfireLocalOffset = new(0.11f, 0.0f, 0.14f);
    public static readonly Vector3 HutCenterLocalOffset = new(-0.15f, 0.018f, -0.05f);
    public static readonly Vector3 HutDoorLocalOffset = new(-0.04f, 0.018f, 0.06f);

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

            _daubMaterial?.Dispose();
            _daubMaterial = null;
            _barkMaterial?.Dispose();
            _barkMaterial = null;
            _mossyStoneMaterial?.Dispose();
            _mossyStoneMaterial = null;
            _graniteMaterial?.Dispose();
            _graniteMaterial = null;
            _matteHideMaterial?.Dispose();
            _matteHideMaterial = null;
            _smokeMaterial?.Dispose();
            _smokeMaterial = null;
        }
    }

    private sealed class CampMeshBatch : IDisposable
    {
        public SurfaceTool Daub { get; } = CreateTool();
        public SurfaceTool Wood { get; } = CreateTool();
        public SurfaceTool MossyStone { get; } = CreateTool();
        public SurfaceTool Granite { get; } = CreateTool();
        public SurfaceTool Hide { get; } = CreateTool();
        public SurfaceTool Emissive { get; } = CreateTool();
        public SurfaceTool Smoke { get; } = CreateTool();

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

            CommitSurfaceIfNonEmpty(Daub, mesh, _daubMaterial!);
            CommitSurfaceIfNonEmpty(Wood, mesh, _barkMaterial!);
            CommitSurfaceIfNonEmpty(MossyStone, mesh, _mossyStoneMaterial!);
            CommitSurfaceIfNonEmpty(Granite, mesh, _graniteMaterial!);
            CommitSurfaceIfNonEmpty(Hide, mesh, _matteHideMaterial!);
            CommitSurfaceIfNonEmpty(Emissive, mesh, UnitPbrMaterialLibrary.GetEmissiveMaterial(1.48f));
            CommitSurfaceIfNonEmpty(Smoke, mesh, _smokeMaterial!);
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
            Daub.Dispose();
            Wood.Dispose();
            MossyStone.Dispose();
            Granite.Dispose();
            Hide.Dispose();
            Emissive.Dispose();
            Smoke.Dispose();
        }
    }

    private static void EnsureMaterials()
    {
        _daubMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.FertileSoil,
            defaultUvScale: 7.0f,
            minRoughness: 0.92f,
            maxSpecular: 0.05f);
        _barkMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.TreeBark,
            defaultUvScale: 6.5f,
            minRoughness: 0.90f,
            maxSpecular: 0.06f);
        _mossyStoneMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.MossyBoulder,
            defaultUvScale: 4.5f,
            minRoughness: 0.88f,
            maxSpecular: 0.08f);
        _graniteMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.GraniteRock,
            defaultUvScale: 5.5f,
            minRoughness: 0.88f,
            maxSpecular: 0.08f);

        if (_matteHideMaterial is null)
        {
            UnitPbrMaterialLibrary.UnitGpuTextureSet grain = UnitPbrMaterialLibrary.GetTextureSet(UnitMaterialClass.CarvedStone);
            _matteHideMaterial = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                NormalEnabled = true,
                NormalTexture = grain.Normal,
                NormalScale = 0.54f,
                Roughness = 0.96f,
                Metallic = 0.0f,
                MetallicSpecular = 0.03f,
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
                Uv1Triplanar = true,
                Uv1WorldTriplanar = false,
                Uv1Scale = Vector3.One * 12.0f,
                Uv1TriplanarSharpness = 6.0f,
            };
        }

        _smokeMaterial ??= new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            VertexColorIsSrgb = true,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
            NoDepthTest = false,
        };
    }

    private static ArrayMesh BuildUrSiedlungMesh(bool hasFireTech)
    {
        using var b = new CampMeshBatch();

        // Subtle weathered bronze/slate tactical perimeter curb (no neon cyan!)
        HexMeshBuilder.AddFlatRing(b.Granite, new Vector3(0.0f, 0.004f, 0.0f), 0.425f, 0.448f, 0.018f, 24, BronzeCurb);
        HexMeshBuilder.AddFlatRing(b.Granite, new Vector3(0.0f, 0.004f, 0.0f), 0.405f, 0.425f, 0.018f, 24, BronzeCurbShade);

        // Damp dark earth & mossy clearing pads beneath hut, fire, and stone circle
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(
            b.Daub,
            new Vector3(0.0f, 0.008f, 0.01f),
            new Vector3(0.39f, 0.012f, 0.37f),
            Color.FromHtml("#3C332B"),
            Color.FromHtml("#29231D"),
            rings: 4,
            slices: 16,
            wobbleAmp: 0.018f,
            wobbleFreq: 5.0f,
            mottleAmp: 0.16f);

        AddMegalithicStoneCircle(b.MossyStone, b.Granite);
        AddAFrameHideHut(b, HutCenterLocalOffset, hasFireTech);
        AddDryingRackAndProps(b);
        AddLagerfeuer(b, CampfireLocalOffset + new Vector3(0.0f, 0.018f, 0.0f), hasFireTech);

        return b.Commit();
    }

    private static void AddMegalithicStoneCircle(SurfaceTool mossyStone, SurfaceTool granite)
    {
        Color mossDark = Color.FromHtml("#3C4C31");
        Color graniteMid = Color.FromHtml("#64696D");
        Color graniteDark = Color.FromHtml("#3D4144");
        Color cobbleCol = Color.FromHtml("#585C5E");

        // Iconic Style-4 Stone Trilithon Archway standing in back-right (2 tall monoliths + heavy lintel slab)
        Vector3 archCenter = new(0.18f, 0.018f, -0.21f);
        const float archYaw = -0.62f;
        Vector3 archRight = new(MathF.Cos(archYaw), 0.0f, -MathF.Sin(archYaw));
        Vector3 leftPillarPos = archCenter - (archRight * 0.068f);
        Vector3 rightPillarPos = archCenter + (archRight * 0.068f);

        AddMenhir(mossyStone, leftPillarPos, new Vector3(0.036f, 0.245f, 0.032f), archYaw + 0.12f, 0.04f, graniteMid, mossDark);
        AddMenhir(mossyStone, rightPillarPos, new Vector3(0.038f, 0.250f, 0.033f), archYaw - 0.18f, -0.05f, graniteMid, mossDark);

        Vector3 lintelCenter = archCenter + new Vector3(0.0f, 0.242f, 0.0f);
        AddFacetedBoulder(mossyStone, lintelCenter, new Vector3(0.126f, 0.034f, 0.044f), archYaw, 0.02f, graniteMid, mossDark, tall: false);
        AddFacetedBoulder(granite, lintelCenter + new Vector3(0.0f, 0.012f, 0.0f), new Vector3(0.095f, 0.018f, 0.030f), archYaw + 0.05f, 0.0f, graniteMid, graniteDark, tall: false);

        // Tall standing menhirs & mossy fieldstones curving around the sacred clearing
        ReadOnlySpan<(float X, float Z, float Rx, float Ry, float Rz, float Yaw, float Tilt, bool Tall, bool Mossy)> stones =
        [
            (0.02f, -0.34f, 0.034f, 0.195f, 0.030f, 0.4f,  0.08f, true,  true),
            (0.32f, -0.14f, 0.035f, 0.215f, 0.031f, 1.1f, -0.09f, true,  true),
            (0.35f,  0.04f, 0.032f, 0.165f, 0.029f, 2.2f,  0.07f, true,  true),
            (0.28f,  0.22f, 0.036f, 0.130f, 0.032f, 0.8f, -0.06f, true,  false),
            (0.04f, -0.16f, 0.028f, 0.145f, 0.026f, 1.7f,  0.05f, true,  true),
            (-0.34f, -0.22f, 0.038f, 0.115f, 0.032f, 0.3f,  0.08f, true,  true),
            (-0.38f, -0.04f, 0.044f, 0.046f, 0.038f, 1.4f,  0.0f,  false, true),
            (-0.30f,  0.26f, 0.042f, 0.042f, 0.036f, 2.5f,  0.0f,  false, false),
            (0.14f,  0.34f, 0.038f, 0.036f, 0.034f, 0.9f,  0.0f,  false, true),
        ];

        for (int i = 0; i < stones.Length; i++)
        {
            (float x, float z, float rx, float ry, float rz, float yaw, float tilt, bool tall, bool mossy) = stones[i];
            if (tall)
            {
                AddMenhir(mossy ? mossyStone : granite, new Vector3(x, 0.014f, z), new Vector3(rx, ry, rz), yaw, tilt, graniteMid, mossy ? mossDark : graniteDark);
            }
            else
            {
                AddFacetedBoulder(mossy ? mossyStone : granite, new Vector3(x, 0.014f + (ry * 0.45f), z), new Vector3(rx, ry, rz), yaw, tilt, mossy ? mossDark.Lerp(graniteMid, 0.55f) : graniteMid, graniteDark, tall: false);
            }
        }

        // Stepping-stone cobble path leading from the trilithon toward the campfire
        for (int c = 0; c < 5; c++)
        {
            float t = c / 4.0f;
            Vector3 cp = archCenter.Lerp(CampfireLocalOffset + new Vector3(0.02f, 0.018f, -0.08f), t);
            cp.X += 0.022f * MathF.Sin(c * 2.1f);
            cp.Y = 0.016f;
            AddFacetedBoulder(granite, cp, new Vector3(0.028f, 0.008f, 0.024f), c * 0.9f, 0.0f, cobbleCol, graniteDark, tall: false);
        }
    }

    private static void AddAFrameHideHut(CampMeshBatch b, Vector3 hutPos, bool hasFireTech)
    {
        const float hutYaw = 0.72f; // Front gable faces (+X, +Z) directly toward the campfire
        Vector3 P(float lx, float ly, float lz)
        {
            float c = MathF.Cos(hutYaw);
            float s = MathF.Sin(hutYaw);
            return hutPos + new Vector3((lx * c) + (lz * s), ly, (-lx * s) + (lz * c));
        }

        Color daubWall = Color.FromHtml("#6E5C4A");
        Color daubShade = Color.FromHtml("#4A3D31");
        Color hideMid = Color.FromHtml("#4F4236");
        Color hideDark = Color.FromHtml("#332B23");
        Color hideLight = Color.FromHtml("#68594A");
        Color clayPot = Color.FromHtml("#7D4932");
        Color boneCol = Color.FromHtml("#C8BCA2");
        Color boneDark = Color.FromHtml("#7D725D");

        const float halfW = 0.135f;
        const float halfL = 0.155f;
        const float ridgeH = 0.255f;

        // Low daubed mud side-curbs and rear/front mud gable walls
        HexMeshBuilder.AddFlatQuad(b.Daub, P(-halfW, 0.0f, -halfL), P(halfW, 0.0f, -halfL), P(0.0f, ridgeH - 0.015f, -halfL), P(0.0f, ridgeH - 0.015f, -halfL), daubWall);
        HexMeshBuilder.AddFlatQuad(b.Daub, P(-halfW, 0.0f, halfL), P(-0.042f, 0.0f, halfL), P(-0.036f, 0.125f, halfL), P(-halfW, 0.02f, halfL), daubWall);
        HexMeshBuilder.AddFlatQuad(b.Daub, P(0.042f, 0.0f, halfL), P(halfW, 0.0f, halfL), P(halfW, 0.02f, halfL), P(0.036f, 0.125f, halfL), daubWall);
        HexMeshBuilder.AddFlatTriangle(b.Daub, P(-0.046f, 0.118f, halfL), P(0.046f, 0.118f, halfL), P(0.0f, ridgeH - 0.012f, halfL), daubShade);

        // Dark doorway interior & subtle warm interior hearth glow
        Color interiorDark = Color.FromHtml("#120C08");
        HexMeshBuilder.AddFlatQuad(b.Granite, P(-0.040f, 0.0f, halfL - 0.010f), P(0.040f, 0.0f, halfL - 0.010f), P(0.034f, 0.116f, halfL - 0.010f), P(-0.034f, 0.116f, halfL - 0.010f), interiorDark);
        if (hasFireTech)
        {
            Color doorwayGlow = Color.FromHtml("#C85A18");
            HexMeshBuilder.AddFlatQuad(b.Emissive, P(-0.026f, 0.008f, halfL - 0.026f), P(0.026f, 0.008f, halfL - 0.026f), P(0.022f, 0.068f, halfL - 0.026f), P(-0.022f, 0.068f, halfL - 0.026f), doorwayGlow);
        }

        // Solid A-frame hide-draped roof slopes (left & right slopes)
        AddHideSlope(b.Hide, P(-halfW, 0.0f, -halfL), P(-halfW, 0.0f, halfL), P(0.0f, ridgeH, halfL), P(0.0f, ridgeH, -halfL), hideMid, hideDark, -1.0f);
        AddHideSlope(b.Hide, P(halfW, 0.0f, halfL), P(halfW, 0.0f, -halfL), P(0.0f, ridgeH, -halfL), P(0.0f, ridgeH, halfL), hideLight, hideDark, 1.0f);

        // Layered irregular mottled pelt patches draped over the A-frame slopes
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, P(-0.012f, ridgeH - 0.01f, 0.02f), P(-0.118f, 0.045f, 0.04f), 0.036f, 0.056f, hideLight, hideDark, 7, 0.24f);
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, P(0.010f, ridgeH - 0.01f, -0.03f), P(0.116f, 0.042f, -0.01f), 0.034f, 0.054f, hideMid, hideDark, 7, 0.24f);
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, P(0.008f, ridgeH - 0.02f, 0.08f), P(0.110f, 0.048f, 0.09f), 0.030f, 0.046f, hideDark, hideMid, 7, 0.24f);

        // Steeply pitched dark-timber A-frame rafters crossing visibly at the ridge + ridge pole
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, P(0.0f, ridgeH - 0.004f, -halfL - 0.025f), P(0.0f, ridgeH - 0.004f, halfL + 0.025f), 0.012f, 0.011f, TimberDark, TimberDeep, 0.003f);
        for (int i = 0; i < 4; i++)
        {
            float rz = Mathf.Lerp(-halfL + 0.006f, halfL - 0.006f, i / 3.0f);
            SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, P(-halfW - 0.016f, -0.004f, rz), P(0.032f, ridgeH + 0.048f, rz), 0.010f, 0.007f, TimberDark, TimberDeep, 0.004f);
            SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, P(halfW + 0.016f, -0.004f, rz), P(-0.032f, ridgeH + 0.048f, rz), 0.010f, 0.007f, TimberDark, TimberDeep, -0.004f);
        }

        // Front doorway timber lintel & side posts
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, P(-0.044f, 0.0f, halfL + 0.004f), P(-0.038f, 0.122f, halfL + 0.004f), 0.009f, 0.008f, TimberDark, TimberDeep, 0.002f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, P(0.044f, 0.0f, halfL + 0.004f), P(0.038f, 0.122f, halfL + 0.004f), 0.009f, 0.008f, TimberDark, TimberDeep, -0.002f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, P(-0.050f, 0.120f, halfL + 0.006f), P(0.050f, 0.120f, halfL + 0.006f), 0.010f, 0.009f, TimberDark, TimberDeep, 0.002f);

        // Antler ornaments mounted at front gable apex and mid-ridge (signature Style-4 silhouette!)
        AddRidgeAntlers(b.Hide, P(0.0f, ridgeH + 0.018f, halfL - 0.008f), hutYaw, boneCol, boneDark);
        AddRidgeAntlers(b.Hide, P(0.0f, ridgeH + 0.016f, -0.01f), hutYaw + 0.25f, boneCol, boneDark, scale: 0.82f);

        // Hand-coiled clay pots & basket beside the doorway
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Hide, P(0.072f, 0.024f, halfL + 0.026f), new Vector3(0.022f, 0.026f, 0.022f), clayPot, daubShade, 0.0f, 0.0f, 5, 8);
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Hide, P(0.106f, 0.018f, halfL + 0.012f), new Vector3(0.017f, 0.020f, 0.017f), clayPot.Darkened(0.12f), daubShade, 0.0f, 0.0f, 5, 8);

        // Soft rising white-grey hearth smoke from the rear ridge vent
        if (hasFireTech)
        {
            Vector3 ventPos = P(0.0f, ridgeH + 0.024f, -0.065f);
            AddRisingSmokeWisps(b.Smoke, ventPos);
        }
    }

    private static void AddDryingRackAndProps(CampMeshBatch b)
    {
        // Wooden A-frame hide drying rack on front-left of clearing (just like Style 4!)
        Vector3 rackCenter = new(-0.20f, 0.018f, 0.16f);
        const float yaw = 0.45f;
        Vector3 R(float lx, float ly, float lz)
        {
            float c = MathF.Cos(yaw);
            float s = MathF.Sin(yaw);
            return rackCenter + new Vector3((lx * c) + (lz * s), ly, (-lx * s) + (lz * c));
        }

        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, R(-0.055f, 0.0f, -0.028f), R(-0.050f, 0.105f, 0.0f), 0.006f, 0.004f, TimberDark, TimberDeep, 0.002f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, R(-0.055f, 0.0f, 0.028f), R(-0.050f, 0.105f, 0.0f), 0.006f, 0.004f, TimberDark, TimberDeep, -0.002f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, R(0.055f, 0.0f, -0.028f), R(0.050f, 0.105f, 0.0f), 0.006f, 0.004f, TimberDark, TimberDeep, 0.002f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, R(0.055f, 0.0f, 0.028f), R(0.050f, 0.105f, 0.0f), 0.006f, 0.004f, TimberDark, TimberDeep, -0.002f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, R(-0.068f, 0.100f, 0.0f), R(0.068f, 0.100f, 0.0f), 0.006f, 0.005f, TimberDark, TimberDeep, 0.002f);
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, R(0.0f, 0.098f, 0.0f), R(0.002f, 0.026f, 0.008f), 0.028f, 0.034f, Color.FromHtml("#73624D"), Color.FromHtml("#4A3D2F"), 6, 0.18f);

        // Woven basket + ceramic pot near front-right edge
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Hide, new Vector3(0.24f, 0.034f, 0.19f), new Vector3(0.024f, 0.022f, 0.024f), Color.FromHtml("#6E593F"), Color.FromHtml("#473826"), 0.0f, 0.0f, 5, 8);
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Hide, new Vector3(0.28f, 0.030f, 0.15f), new Vector3(0.018f, 0.022f, 0.018f), Color.FromHtml("#7D4932"), Color.FromHtml("#4F2E1E"), 0.0f, 0.0f, 5, 8);
    }

    private static void AddLagerfeuer(CampMeshBatch b, Vector3 firePos, bool hasFireTech)
    {
        Color hearthTop = Color.FromHtml("#5D6164");
        Color hearthDark = Color.FromHtml("#333638");
        Color coldAsh = Color.FromHtml("#262422");

        for (int i = 0; i < 10; i++)
        {
            float a = MathF.Tau * i / 10;
            float r = 0.088f + (0.008f * MathF.Sin(i * 2.3f));
            Vector3 sp = firePos + new Vector3(MathF.Cos(a) * r, 0.012f, MathF.Sin(a) * r);
            AddFacetedBoulder(b.Granite, sp, new Vector3(0.025f, 0.017f, 0.022f), a, 0.1f, hearthTop, hearthDark, tall: false);
        }

        if (hasFireTech)
        {
            SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Emissive, firePos + new Vector3(0.0f, 0.008f, 0.0f), new Vector3(0.064f, 0.015f, 0.064f), FlameOrange, EmberRed, 0.0f, 0.0f, 4, 10, wobbleAmp: 0.005f);
        }
        else
        {
            SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Granite, firePos + new Vector3(0.0f, 0.006f, 0.0f), new Vector3(0.064f, 0.012f, 0.064f), coldAsh, coldAsh, 0.0f, 0.0f, 4, 10, wobbleAmp: 0.004f);
        }

        Color logCol = hasFireTech ? Color.FromHtml("#2E1A0E") : TimberDark;
        Color logEnd = hasFireTech ? Color.FromHtml("#180D06") : TimberDeep;
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, firePos + new Vector3(-0.072f, 0.012f, -0.045f), firePos + new Vector3(0.070f, 0.048f, 0.042f), 0.014f, 0.011f, logCol, logEnd, 0.005f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, firePos + new Vector3(0.070f, 0.012f, -0.045f), firePos + new Vector3(-0.070f, 0.050f, 0.042f), 0.014f, 0.011f, logCol, logEnd, -0.005f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, firePos + new Vector3(0.002f, 0.012f, -0.076f), firePos + new Vector3(-0.004f, 0.056f, 0.068f), 0.013f, 0.010f, logCol, logEnd, 0.004f);

        if (!hasFireTech)
        {
            return;
        }

        // Vivid multi-layered flames + rising sparks
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(0.0f, 0.020f, 0.0f), 0.046f, 0.145f, new Vector3(0.012f, 0.0f, -0.008f), FlameOrange);
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(-0.022f, 0.022f, 0.014f), 0.028f, 0.105f, new Vector3(-0.014f, 0.0f, 0.010f), FlameOrange);
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(0.022f, 0.022f, -0.014f), 0.027f, 0.098f, new Vector3(0.010f, 0.0f, 0.012f), FlameMid);
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(0.002f, 0.026f, 0.004f), 0.025f, 0.108f, new Vector3(-0.006f, 0.0f, -0.006f), FlameGold);

        ReadOnlySpan<Vector3> sparks =
        [
            new(-0.016f, 0.165f, 0.012f),
            new(0.022f, 0.190f, -0.014f),
            new(0.004f, 0.220f, 0.006f),
            new(-0.028f, 0.205f, -0.008f),
        ];
        for (int s = 0; s < sparks.Length; s++)
        {
            HexMeshBuilder.AddBox(b.Emissive, firePos + sparks[s], new Vector3(0.007f, 0.009f, 0.007f), FlameGold, FlameOrange);
        }
    }

    private static void AddHideSlope(
        SurfaceTool hide, Vector3 b0, Vector3 b1, Vector3 t1, Vector3 t0, Color lightCol, Color darkCol, float sideSign)
    {
        Color cMid = darkCol.Lerp(lightCol, 0.65f);
        HexMeshBuilder.AddFlatTriangle(hide, b0, b1, t1, cMid);
        HexMeshBuilder.AddFlatTriangle(hide, b0, t1, t0, darkCol.Lerp(lightCol, 0.45f));
        // Inside backface so open gable angles stay solid
        HexMeshBuilder.AddFlatTriangle(hide, b1, b0, t1, darkCol);
        HexMeshBuilder.AddFlatTriangle(hide, t1, b0, t0, darkCol);
        _ = sideSign;
    }

    private static void AddRidgeAntlers(
        SurfaceTool surf, Vector3 origin, float yaw, Color lightCol, Color darkCol, float scale = 1.0f)
    {
        Vector3 R(float lx, float ly, float lz)
        {
            float c = MathF.Cos(yaw);
            float s = MathF.Sin(yaw);
            return origin + (new Vector3((lx * c) + (lz * s), ly, (-lx * s) + (lz * c)) * scale);
        }

        SettlerFamilyMeshBuilder.AddGnarledBranch(surf, R(0.0f, -0.010f, 0.0f), R(-0.056f, 0.042f, 0.012f), 0.006f * scale, 0.002f * scale, lightCol, darkCol, 0.006f * scale);
        SettlerFamilyMeshBuilder.AddGnarledBranch(surf, R(-0.026f, 0.016f, 0.006f), R(-0.024f, 0.052f, 0.018f), 0.004f * scale, 0.002f * scale, lightCol, darkCol, 0.002f * scale);
        SettlerFamilyMeshBuilder.AddGnarledBranch(surf, R(0.0f, -0.010f, 0.0f), R(0.056f, 0.042f, -0.012f), 0.006f * scale, 0.002f * scale, lightCol, darkCol, -0.006f * scale);
        SettlerFamilyMeshBuilder.AddGnarledBranch(surf, R(0.026f, 0.016f, -0.006f), R(0.024f, 0.052f, -0.018f), 0.004f * scale, 0.002f * scale, lightCol, darkCol, -0.002f * scale);
    }

    private static void AddRisingSmokeWisps(SurfaceTool smoke, Vector3 ventPos)
    {
        ReadOnlySpan<(Vector3 Offset, Vector3 Radii, float Alpha)> puffs =
        [
            (new(0.000f, 0.022f, 0.000f), new(0.022f, 0.015f, 0.020f), 0.16f),
            (new(0.014f, 0.052f, -0.008f), new(0.030f, 0.020f, 0.026f), 0.13f),
            (new(-0.006f, 0.068f, -0.012f), new(0.024f, 0.018f, 0.024f), 0.11f),
            (new(0.028f, 0.095f, -0.020f), new(0.038f, 0.024f, 0.034f), 0.08f),
            (new(0.048f, 0.138f, -0.032f), new(0.048f, 0.028f, 0.042f), 0.05f),
        ];

        for (int i = 0; i < puffs.Length; i++)
        {
            (Vector3 off, Vector3 rad, float alpha) = puffs[i];
            Color topCol = new(0.76f, 0.81f, 0.86f, alpha * 0.65f);
            Color botCol = new(0.64f, 0.70f, 0.76f, alpha);
            SettlerFamilyMeshBuilder.AddSmoothEllipsoid(smoke, ventPos + off, rad, topCol, botCol, i * 1.1f, 0.25f, 5, 8, wobbleAmp: 0.007f);
        }
    }

    private static void AddMenhir(
        SurfaceTool surf, Vector3 basePos, Vector3 size, float yaw, float tilt, Color stoneCol, Color mossCol)
    {
        float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw), ct = MathF.Cos(tilt), st = MathF.Sin(tilt);
        const int rings = 5, slices = 7;

        Vector3 Pt(int r, int s)
        {
            float t = (float)r / rings;
            float a = MathF.Tau * (s % slices) / slices;
            float taper = 1.0f - (0.32f * MathF.Pow(t, 1.35f));
            float jag = 1.0f + (0.16f * MathF.Sin((a * 3.0f) + yaw)) + (0.10f * MathF.Cos((t * 5.0f) - a));
            float rx = size.X * taper * jag;
            float rz = size.Z * taper * jag;
            var local = new Vector3(MathF.Cos(a) * rx, t * size.Y, MathF.Sin(a) * rz);
            return basePos + new Vector3(
                (local.X * cy) + (((local.Y * st) + (local.Z * ct)) * sy),
                (local.Y * ct) - (local.Z * st),
                (-local.X * sy) + (((local.Y * st) + (local.Z * ct)) * cy));
        }

        for (int r = 0; r < rings; r++)
        {
            float tMid = (r + 0.5f) / rings;
            Color col = mossCol.Lerp(stoneCol, Math.Clamp((tMid - 0.12f) * 1.45f, 0.0f, 1.0f));
            for (int s = 0; s < slices; s++)
            {
                Vector3 p00 = Pt(r, s), p10 = Pt(r, s + 1), p01 = Pt(r + 1, s), p11 = Pt(r + 1, s + 1);
                HexMeshBuilder.AddFlatTriangle(surf, p11, p01, p00, col);
                HexMeshBuilder.AddFlatTriangle(surf, p11, p00, p10, col);
            }
        }

        Vector3 topCap = basePos + new Vector3((size.Y * st * sy), size.Y * ct, (size.Y * st * cy));
        Color capCol = stoneCol.Lerp(mossCol, 0.35f);
        for (int s = 0; s < slices; s++)
        {
            HexMeshBuilder.AddFlatTriangle(surf, topCap, Pt(rings, s), Pt(rings, s + 1), capCol);
        }
    }

    private static void AddFacetedBoulder(
        SurfaceTool surf, Vector3 center, Vector3 radii, float yaw, float tilt, Color topCol, Color botCol, bool tall)
    {
        float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw), ct = MathF.Cos(tilt), st = MathF.Sin(tilt);
        Vector3 Pt(float phi, float theta)
        {
            float cp = MathF.Cos(phi), sp = MathF.Sin(phi);
            float jag = 1.0f + (0.20f * MathF.Sin((theta * 3.0f) + yaw)) + (0.12f * MathF.Cos((phi * 4.0f) - theta));
            float taper = tall ? (1.0f - (0.30f * MathF.Max(0.0f, sp))) : 1.0f;
            var local = new Vector3(cp * MathF.Cos(theta) * radii.X * taper, sp * radii.Y, cp * MathF.Sin(theta) * radii.Z * taper) * jag;
            return center + new Vector3(
                (local.X * cy) + (((local.Y * st) + (local.Z * ct)) * sy),
                (local.Y * ct) - (local.Z * st),
                (-local.X * sy) + (((local.Y * st) + (local.Z * ct)) * cy));
        }

        const int rings = 4, slices = 6;
        for (int r = 0; r < rings; r++)
        {
            float phi0 = (MathF.PI * r / rings) - (MathF.PI * 0.5f), phi1 = (MathF.PI * (r + 1) / rings) - (MathF.PI * 0.5f);
            Color col = botCol.Lerp(topCol, (r + 0.5f) / rings);
            for (int s = 0; s < slices; s++)
            {
                float t0 = MathF.Tau * s / slices, t1 = MathF.Tau * ((s + 1) % slices) / slices;
                Vector3 p00 = Pt(phi0, t0), p10 = Pt(phi0, t1), p01 = Pt(phi1, t0), p11 = Pt(phi1, t1);
                if (r == 0)
                {
                    HexMeshBuilder.AddFlatTriangle(surf, p00, p11, p01, col);
                }
                else if (r == rings - 1)
                {
                    HexMeshBuilder.AddFlatTriangle(surf, p00, p10, p11, col);
                }
                else
                {
                    HexMeshBuilder.AddFlatQuad(surf, p00, p10, p11, p01, col);
                }
            }
        }
    }
}
