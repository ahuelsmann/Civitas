using Civitas.Application.Presentation;
using Civitas.Application.Settings;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and caches the multi-surface PBR <see cref="ArrayMesh"/> for the Stage-1 Ur-Siedlung
/// (irregular mossy fieldstone Steinkreis, hand-daubed mud and bundled-thatch/hide-draped
/// prehistoric round hut with protruding roof poles and antler totem, plus stone-ringed hearth).
/// </summary>
internal static class UrSiedlungMeshBuilder
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<bool, ArrayMesh> Cache = new();

    private static ShaderMaterial? _thatchMaterial;
    private static ShaderMaterial? _daubMaterial;
    private static ShaderMaterial? _barkMaterial;
    private static ShaderMaterial? _mossyStoneMaterial;
    private static ShaderMaterial? _graniteMaterial;
    private static StandardMaterial3D? _matteHideMaterial;

    private static readonly Color CyanFaction = Color.FromHtml("#3D8E9B");
    private static readonly Color CyanDarkRim = Color.FromHtml("#265963");
    private static readonly Color BarkWarm = Color.FromHtml("#6E4F35");
    private static readonly Color BarkDark = Color.FromHtml("#412B1A");
    private static readonly Color EmberRed = Color.FromHtml("#B83512");
    private static readonly Color FlameOrange = Color.FromHtml("#FF5E10");
    private static readonly Color FlameGold = Color.FromHtml("#FFAF38");

    public static readonly Vector3 CampfireLocalOffset = new(0.15f, 0.0f, 0.14f);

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

            _thatchMaterial?.Dispose();
            _thatchMaterial = null;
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
        }
    }

    private sealed class CampMeshBatch : IDisposable
    {
        public SurfaceTool Thatch { get; } = CreateTool();
        public SurfaceTool Daub { get; } = CreateTool();
        public SurfaceTool Wood { get; } = CreateTool();
        public SurfaceTool MossyStone { get; } = CreateTool();
        public SurfaceTool Granite { get; } = CreateTool();
        public SurfaceTool Hide { get; } = CreateTool();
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
            int idx = 0;

            Thatch.Commit(mesh);
            mesh.SurfaceSetMaterial(idx++, _thatchMaterial!);

            Daub.Commit(mesh);
            mesh.SurfaceSetMaterial(idx++, _daubMaterial!);

            Wood.Commit(mesh);
            mesh.SurfaceSetMaterial(idx++, _barkMaterial!);

            MossyStone.Commit(mesh);
            mesh.SurfaceSetMaterial(idx++, _mossyStoneMaterial!);

            Granite.Commit(mesh);
            mesh.SurfaceSetMaterial(idx++, _graniteMaterial!);

            Hide.Commit(mesh);
            mesh.SurfaceSetMaterial(idx++, _matteHideMaterial!);

            Emissive.Commit(mesh);
            mesh.SurfaceSetMaterial(idx, UnitPbrMaterialLibrary.GetEmissiveMaterial(1.18f));
            return mesh;
        }

        public void Dispose()
        {
            Thatch.Dispose();
            Daub.Dispose();
            Wood.Dispose();
            MossyStone.Dispose();
            Granite.Dispose();
            Hide.Dispose();
            Emissive.Dispose();
        }
    }

    private static void EnsureMaterials()
    {
        _thatchMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.ThatchStraw,
            defaultUvScale: 9.0f,
            minRoughness: 0.91f,
            maxSpecular: 0.06f);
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
            minRoughness: 0.86f,
            maxSpecular: 0.09f);
        _graniteMaterial ??= PropPbrShaderFactory.CreatePropPbrMaterial(
            UserSettings.TerrainSurfacePbrTextured,
            PropPbrLayer.GraniteRock,
            defaultUvScale: 5.5f,
            minRoughness: 0.86f,
            maxSpecular: 0.09f);

        if (_matteHideMaterial is null)
        {
            UnitPbrMaterialLibrary.UnitGpuTextureSet grain = UnitPbrMaterialLibrary.GetTextureSet(UnitMaterialClass.CarvedStone);
            _matteHideMaterial = new StandardMaterial3D
            {
                VertexColorUseAsAlbedo = true,
                VertexColorIsSrgb = true,
                NormalEnabled = true,
                NormalTexture = grain.Normal,
                NormalScale = 0.50f,
                Roughness = 0.95f,
                Metallic = 0.0f,
                MetallicSpecular = 0.03f,
                DiffuseMode = BaseMaterial3D.DiffuseModeEnum.Burley,
                Uv1Triplanar = true,
                Uv1WorldTriplanar = false,
                Uv1Scale = Vector3.One * 12.0f,
                Uv1TriplanarSharpness = 6.0f,
            };
        }
    }

    private static ArrayMesh BuildUrSiedlungMesh(bool hasFireTech)
    {
        using var b = new CampMeshBatch();

        HexMeshBuilder.AddFlatRing(b.Emissive, new Vector3(0.0f, 0.002f, 0.0f), 0.41f, 0.46f, 0.022f, 24, CyanFaction);
        HexMeshBuilder.AddFlatRing(b.Granite, new Vector3(0.0f, 0.002f, 0.0f), 0.37f, 0.41f, 0.022f, 24, CyanDarkRim);

        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(
            b.Daub,
            CampfireLocalOffset + new Vector3(0.0f, 0.008f, 0.0f),
            new Vector3(0.155f, 0.012f, 0.145f),
            Color.FromHtml("#554434"),
            Color.FromHtml("#3C2F24"),
            rings: 4,
            slices: 12,
            wobbleAmp: 0.014f,
            wobbleFreq: 5.0f,
            mottleAmp: 0.12f);

        AddSteinkreis(b.MossyStone, b.Granite);
        AddPrehistoricHut(b, new Vector3(-0.12f, 0.018f, -0.10f));
        AddTribalAntlerTotem(b, new Vector3(-0.30f, 0.018f, 0.06f));
        AddLagerfeuer(b, CampfireLocalOffset + new Vector3(0.0f, 0.018f, 0.0f), hasFireTech);

        return b.Commit();
    }

    private static void AddSteinkreis(SurfaceTool mossyStone, SurfaceTool granite)
    {
        Color mossTop = Color.FromHtml("#687852");
        Color graniteTop = Color.FromHtml("#7D776D");
        Color stoneDark = Color.FromHtml("#47433C");

        ReadOnlySpan<(float Deg, float Rad, float Rx, float Ry, float Rz, float Tilt, bool Tall, bool Mossy)> stones =
        [
            (34.0f,  0.40f, 0.044f, 0.036f, 0.038f,  0.12f, false, true),
            (68.0f,  0.41f, 0.042f, 0.088f, 0.036f, -0.16f, true,  true),
            (104.0f, 0.38f, 0.052f, 0.040f, 0.046f,  0.08f, false, false),
            (138.0f, 0.41f, 0.046f, 0.098f, 0.040f,  0.18f, true,  true),
            (174.0f, 0.39f, 0.048f, 0.048f, 0.042f, -0.10f, false, false),
            (210.0f, 0.41f, 0.044f, 0.082f, 0.038f,  0.14f, true,  true),
            (246.0f, 0.39f, 0.056f, 0.042f, 0.048f, -0.06f, false, false),
            (282.0f, 0.41f, 0.045f, 0.092f, 0.038f, -0.14f, true,  true),
            (318.0f, 0.38f, 0.042f, 0.038f, 0.040f,  0.10f, false, true),
            (348.0f, 0.40f, 0.048f, 0.046f, 0.042f, -0.08f, false, false),
        ];

        for (int i = 0; i < stones.Length; i++)
        {
            (float deg, float rad, float rx, float ry, float rz, float tilt, bool tall, bool mossy) = stones[i];
            float a = deg * MathF.PI / 180.0f;
            var pos = new Vector3(MathF.Cos(a) * rad, 0.016f + (ry * 0.46f), MathF.Sin(a) * rad);
            AddFacetedBoulder(mossy ? mossyStone : granite, pos, new Vector3(rx, ry, rz), a + (i * 0.7f), tilt, mossy ? mossTop : graniteTop, stoneDark, tall);

            if ((i % 3) == 0)
            {
                float pAng = a + 0.16f;
                Vector3 pPos = new(MathF.Cos(pAng) * (rad - 0.048f), 0.024f, MathF.Sin(pAng) * (rad - 0.048f));
                AddFacetedBoulder(granite, pPos, new Vector3(0.024f, 0.016f, 0.020f), pAng, 0.0f, graniteTop, stoneDark, false);
            }
        }
    }

    private static void AddPrehistoricHut(CampMeshBatch b, Vector3 hutPos)
    {
        Color earthDark = Color.FromHtml("#58422F");
        Color daubWall = Color.FromHtml("#9B724A");
        Color daubShade = Color.FromHtml("#6E4E33");
        Color thatchLight = Color.FromHtml("#9E8C68");
        Color thatchMid = Color.FromHtml("#78684B");
        Color thatchDark = Color.FromHtml("#4E432E");
        Color hidePelt = Color.FromHtml("#784F32");
        Color hideRim = Color.FromHtml("#4A301D");
        Color clayPot = Color.FromHtml("#944C30");

        // Cobble-and-earth base + taller hand-daubed wattle-and-mud wall
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Daub, hutPos + new Vector3(0.0f, 0.012f, 0.0f), new Vector3(0.220f, 0.028f, 0.210f), earthDark, earthDark, 0.2f, 0.0f, 4, 14, wobbleAmp: 0.016f, wobbleFreq: 6.0f, mottleAmp: 0.14f);
        AddWobbledWall(b.Daub, hutPos + new Vector3(0.0f, 0.020f, 0.0f), 0.200f, 0.172f, 0.152f, daubWall, daubShade);

        // Stooping timber doorway + rolled hide flap clearly visible toward +X/+Z
        const float doorAngle = 0.92f;
        float dx = MathF.Cos(doorAngle);
        float dz = MathF.Sin(doorAngle);
        Vector3 doorCenter = hutPos + new Vector3(dx * 0.184f, 0.076f, dz * 0.184f);
        Vector3 doorSide = new(-dz, 0.0f, dx);

        HexMeshBuilder.AddBox(b.Granite, doorCenter, new Vector3(0.068f, 0.110f, 0.068f), Color.FromHtml("#1A130E"), Color.FromHtml("#1A130E"));
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, doorCenter - (doorSide * 0.044f) + new Vector3(0.0f, -0.058f, 0.0f), doorCenter - (doorSide * 0.036f) + new Vector3(0.0f, 0.068f, 0.0f), 0.012f, 0.010f, BarkWarm, BarkDark, 0.005f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, doorCenter + (doorSide * 0.044f) + new Vector3(0.0f, -0.058f, 0.0f), doorCenter + (doorSide * 0.036f) + new Vector3(0.0f, 0.068f, 0.0f), 0.012f, 0.010f, BarkWarm, BarkDark, -0.005f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, doorCenter - (doorSide * 0.058f) + new Vector3(0.0f, 0.064f, 0.0f), doorCenter + (doorSide * 0.058f) + new Vector3(0.0f, 0.066f, 0.0f), 0.013f, 0.011f, BarkWarm, BarkDark, 0.004f);

        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, doorCenter - (doorSide * 0.022f) + new Vector3(dx * 0.024f, 0.054f, dz * 0.024f), doorCenter - (doorSide * 0.032f) + new Vector3(dx * 0.032f, -0.044f, dz * 0.032f), 0.026f, 0.030f, hidePelt, hideRim, 7, 0.35f);

        // Hand-coiled clay pot + stacked firewood
        Vector3 potPos = hutPos + new Vector3(dx * 0.22f, 0.0f, dz * 0.22f) + (doorSide * 0.098f);
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Hide, potPos + new Vector3(0.0f, 0.028f, 0.0f), new Vector3(0.028f, 0.032f, 0.028f), clayPot, daubShade, 0.0f, 0.0f, 6, 10, wobbleAmp: 0.002f);
        Vector3 woodPile = hutPos + new Vector3(dx * 0.21f, 0.014f, dz * 0.21f) - (doorSide * 0.112f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, woodPile - (doorSide * 0.044f), woodPile + (doorSide * 0.044f), 0.011f, 0.010f, BarkWarm, BarkDark, 0.003f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, woodPile - (doorSide * 0.038f) + new Vector3(0.016f, 0.012f, 0.01f), woodPile + (doorSide * 0.040f) + new Vector3(0.016f, 0.012f, 0.01f), 0.010f, 0.009f, BarkWarm, BarkDark, -0.003f);

        // Layered rough-bundled thatch dome with radial reed ridges (faceted per-bundle, NOT a smooth lamp cone!)
        Vector3 roofBase = hutPos + new Vector3(0.0f, 0.160f, 0.0f);
        AddOrganicThatchTier(b.Thatch, roofBase, 0.246f, 0.175f, 0.088f, 0.022f, thatchMid, thatchDark, 14, phase: 0.2f);
        AddOrganicThatchTier(b.Thatch, roofBase + new Vector3(0.005f, 0.068f, -0.004f), 0.190f, 0.105f, 0.082f, 0.016f, thatchLight, thatchMid, 12, phase: 1.4f);
        AddOrganicThatchTier(b.Thatch, roofBase + new Vector3(-0.004f, 0.130f, 0.004f), 0.118f, 0.034f, 0.060f, 0.010f, thatchLight, thatchMid, 10, phase: 2.3f);

        // Radial bundled reed ribs sitting visibly atop dome + crooked roof poles poking out of smoke vent
        Vector3 apex = roofBase + new Vector3(0.0f, 0.180f, 0.0f);
        for (int r = 0; r < 12; r++)
        {
            float ra = (MathF.Tau * r / 12.0f) + 0.15f;
            Vector3 rBot = roofBase + new Vector3(MathF.Cos(ra) * 0.248f, -0.006f, MathF.Sin(ra) * 0.248f);
            Vector3 rTop = apex + new Vector3(MathF.Cos(ra) * 0.036f, -0.006f, MathF.Sin(ra) * 0.036f);
            SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Thatch, rBot, rTop, 0.020f, 0.010f, thatchDark, thatchLight, sides: 6);
        }

        for (int p = 0; p < 5; p++)
        {
            float pa = (MathF.Tau * p / 5.0f) + 0.35f;
            Vector3 pStart = apex + new Vector3(-MathF.Cos(pa) * 0.035f, -0.045f, -MathF.Sin(pa) * 0.035f);
            Vector3 pEnd = apex + new Vector3(MathF.Cos(pa) * 0.052f, 0.072f + ((p % 2) * 0.018f), MathF.Sin(pa) * 0.052f);
            SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, pStart, pEnd, 0.008f, 0.005f, BarkWarm, BarkDark, 0.004f);
        }

        // Solid 3D tanned animal hides draped visibly over the roof slopes
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, roofBase + new Vector3(-0.082f, 0.082f, 0.062f), roofBase + new Vector3(-0.188f, 0.002f, 0.132f), 0.038f, 0.052f, hidePelt, hideRim, 8, 0.28f);
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, roofBase + new Vector3(0.062f, 0.118f, -0.042f), roofBase + new Vector3(0.168f, 0.032f, -0.092f), 0.034f, 0.048f, Color.FromHtml("#8B6542"), hidePelt, 8, 0.28f);
    }

    private static void AddTribalAntlerTotem(CampMeshBatch b, Vector3 poleBase)
    {
        Color boneCol = Color.FromHtml("#DCD2BA");
        Color boneDark = Color.FromHtml("#988A71");
        Color dyedHide = CyanFaction.Lerp(Color.FromHtml("#6E543B"), 0.28f);

        Vector3 poleTop = poleBase + new Vector3(0.012f, 0.34f, -0.008f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, poleBase, poleTop, 0.014f, 0.009f, BarkWarm, BarkDark, 0.010f);

        // Branching deer antlers
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Hide, poleTop + new Vector3(0.0f, -0.018f, 0.0f), poleTop + new Vector3(-0.052f, 0.052f, 0.018f), 0.007f, 0.003f, boneCol, boneDark, 0.008f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Hide, poleTop + new Vector3(-0.024f, 0.016f, 0.008f), poleTop + new Vector3(-0.018f, 0.062f, 0.022f), 0.005f, 0.002f, boneCol, boneDark, 0.003f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Hide, poleTop + new Vector3(0.0f, -0.018f, 0.0f), poleTop + new Vector3(0.052f, 0.052f, -0.016f), 0.007f, 0.003f, boneCol, boneDark, -0.008f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Hide, poleTop + new Vector3(0.024f, 0.016f, -0.006f), poleTop + new Vector3(0.020f, 0.062f, -0.018f), 0.005f, 0.002f, boneCol, boneDark, -0.003f);

        // Matte weathered tribal hide-shield disk (NO glowing neon!) + ragged rawhide streamers
        SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Hide, poleTop + new Vector3(0.0f, -0.032f, 0.0f), new Vector3(0.022f, 0.022f, 0.010f), dyedHide, CyanDarkRim, 0.3f, 0.0f, 4, 8);
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, poleTop + new Vector3(0.006f, -0.048f, 0.004f), poleTop + new Vector3(0.036f, -0.150f, 0.018f), 0.015f, 0.004f, dyedHide, BarkDark, 6, 0.35f);
        SettlerFamilyMeshBuilder.AddSmoothTaperedSegment(b.Hide, poleTop + new Vector3(-0.006f, -0.052f, -0.004f), poleTop + new Vector3(0.018f, -0.130f, -0.016f), 0.012f, 0.003f, Color.FromHtml("#965536"), BarkDark, 6, 0.35f);
    }

    private static void AddLagerfeuer(CampMeshBatch b, Vector3 firePos, bool hasFireTech)
    {
        Color hearthTop = Color.FromHtml("#746E65");
        Color hearthDark = Color.FromHtml("#45413B");
        Color coldAsh = Color.FromHtml("#302D2A");

        for (int i = 0; i < 9; i++)
        {
            float a = MathF.Tau * i / 9;
            float r = 0.090f + (0.008f * MathF.Sin(i * 2.3f));
            Vector3 sp = firePos + new Vector3(MathF.Cos(a) * r, 0.014f, MathF.Sin(a) * r);
            AddFacetedBoulder(b.Granite, sp, new Vector3(0.026f, 0.018f, 0.022f), a, 0.1f, hearthTop, hearthDark, false);
        }

        if (hasFireTech)
        {
            SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Emissive, firePos + new Vector3(0.0f, 0.006f, 0.0f), new Vector3(0.062f, 0.014f, 0.062f), FlameOrange, EmberRed, 0.0f, 0.0f, 4, 10, wobbleAmp: 0.005f);
        }
        else
        {
            SettlerFamilyMeshBuilder.AddSmoothEllipsoid(b.Granite, firePos + new Vector3(0.0f, 0.006f, 0.0f), new Vector3(0.064f, 0.012f, 0.064f), coldAsh, coldAsh, 0.0f, 0.0f, 4, 10, wobbleAmp: 0.004f);
        }

        Color logCol = hasFireTech ? Color.FromHtml("#381F11") : BarkWarm;
        Color logEnd = hasFireTech ? Color.FromHtml("#1E1008") : BarkDark;
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, firePos + new Vector3(-0.070f, 0.012f, -0.045f), firePos + new Vector3(0.068f, 0.044f, 0.042f), 0.014f, 0.011f, logCol, logEnd, 0.005f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, firePos + new Vector3(0.068f, 0.012f, -0.045f), firePos + new Vector3(-0.068f, 0.046f, 0.042f), 0.014f, 0.011f, logCol, logEnd, -0.005f);
        SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, firePos + new Vector3(0.002f, 0.012f, -0.075f), firePos + new Vector3(-0.004f, 0.052f, 0.066f), 0.013f, 0.010f, logCol, logEnd, 0.004f);

        // Slim asymmetric cooking tripod straddling hearth
        Vector3 tripodApex = firePos + new Vector3(-0.008f, 0.195f, -0.006f);
        for (int t = 0; t < 3; t++)
        {
            float ta = (MathF.Tau * t / 3.0f) + 0.55f;
            Vector3 foot = firePos + new Vector3(MathF.Cos(ta) * 0.118f, 0.004f, MathF.Sin(ta) * 0.118f);
            Vector3 tip = tripodApex + new Vector3(-MathF.Cos(ta) * 0.018f, 0.026f, -MathF.Sin(ta) * 0.018f);
            SettlerFamilyMeshBuilder.AddGnarledBranch(b.Wood, foot, tip, 0.007f, 0.004f, BarkWarm, BarkDark, 0.005f);
        }

        if (!hasFireTech)
        {
            return;
        }

        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(0.0f, 0.020f, 0.0f), 0.042f, 0.125f, new Vector3(0.012f, 0.0f, -0.008f), FlameOrange);
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(-0.020f, 0.022f, 0.014f), 0.026f, 0.090f, new Vector3(-0.014f, 0.0f, 0.010f), FlameOrange);
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(0.020f, 0.022f, -0.014f), 0.025f, 0.085f, new Vector3(0.010f, 0.0f, 0.012f), FlameOrange);
        SettlerFamilyMeshBuilder.AddFlameTongue(b.Emissive, firePos + new Vector3(0.004f, 0.026f, 0.004f), 0.024f, 0.092f, new Vector3(-0.006f, 0.0f, -0.006f), FlameGold);
    }

    private static void AddWobbledWall(
        SurfaceTool surf, Vector3 bottom, float botRad, float topRad, float height, Color topCol, Color botCol)
    {
        const int slices = 14, rings = 3;
        Vector3 RingPt(int r, int s)
        {
            float t = (float)r / rings;
            float a = MathF.Tau * (s % slices) / slices;
            float rad = Mathf.Lerp(botRad, topRad, t) + (0.012f * MathF.Sin((a * 5.0f) + (t * 3.0f)));
            return bottom + new Vector3(MathF.Cos(a) * rad, height * t, MathF.Sin(a) * rad);
        }

        for (int r = 0; r < rings; r++)
        {
            Color c0 = botCol.Lerp(topCol, (float)r / rings);
            Color c1 = botCol.Lerp(topCol, (float)(r + 1) / rings);
            for (int s = 0; s < slices; s++)
            {
                Vector3 p00 = RingPt(r, s), p10 = RingPt(r, s + 1), p01 = RingPt(r + 1, s), p11 = RingPt(r + 1, s + 1);
                HexMeshBuilder.AddFlatTriangle(surf, p11, p01, p00, c1);
                HexMeshBuilder.AddFlatTriangle(surf, p11, p00, p10, c0);
            }
        }
    }

    private static void AddOrganicThatchTier(
        SurfaceTool surf, Vector3 bottom, float botRad, float topRad, float height, float jagAmp,
        Color topCol, Color botCol, int slices, float phase)
    {
        for (int s = 0; s < slices; s++)
        {
            float a0 = MathF.Tau * s / slices, a1 = MathF.Tau * ((s + 1) % slices) / slices;
            float j0 = (MathF.Sin((a0 * 6.0f) + phase) * 0.6f) + (MathF.Cos((a0 * 3.0f) - phase) * 0.4f);
            float j1 = (MathF.Sin((a1 * 6.0f) + phase) * 0.6f) + (MathF.Cos((a1 * 3.0f) - phase) * 0.4f);
            float rB0 = botRad * (1.0f + (0.07f * j0)), rB1 = botRad * (1.0f + (0.07f * j1));
            float rT0 = topRad * (1.0f + (0.05f * MathF.Cos((a0 * 4.0f) + phase)));
            float rT1 = topRad * (1.0f + (0.05f * MathF.Cos((a1 * 4.0f) + phase)));

            Vector3 b0 = bottom + new Vector3(MathF.Cos(a0) * rB0, jagAmp * j0 * 0.55f, MathF.Sin(a0) * rB0);
            Vector3 b1 = bottom + new Vector3(MathF.Cos(a1) * rB1, jagAmp * j1 * 0.55f, MathF.Sin(a1) * rB1);
            Vector3 t0 = bottom + new Vector3(MathF.Cos(a0) * rT0, height, MathF.Sin(a0) * rT0);
            Vector3 t1 = bottom + new Vector3(MathF.Cos(a1) * rT1, height, MathF.Sin(a1) * rT1);

            Color c = (s & 1) == 0 ? botCol.Lerp(topCol, 0.55f) : botCol.Lerp(topCol, 0.38f);
            HexMeshBuilder.AddFlatTriangle(surf, t1, t0, b0, c);
            HexMeshBuilder.AddFlatTriangle(surf, t1, b0, b1, c);
        }
    }

    private static void AddFacetedBoulder(
        SurfaceTool surf, Vector3 center, Vector3 radii, float yaw, float tilt, Color topCol, Color botCol, bool tall)
    {
        float cy = MathF.Cos(yaw), sy = MathF.Sin(yaw), ct = MathF.Cos(tilt), st = MathF.Sin(tilt);
        Vector3 Pt(float phi, float theta)
        {
            float cp = MathF.Cos(phi), sp = MathF.Sin(phi);
            float jag = 1.0f + (0.22f * MathF.Sin((theta * 3.0f) + yaw)) + (0.14f * MathF.Cos((phi * 4.0f) - theta));
            float taper = tall ? (1.0f - (0.30f * MathF.Max(0.0f, sp))) : 1.0f;
            var local = new Vector3(cp * MathF.Cos(theta) * radii.X * taper, sp * radii.Y, cp * MathF.Sin(theta) * radii.Z * taper) * jag;
            return center + new Vector3((local.X * cy) + (((local.Y * st) + (local.Z * ct)) * sy), (local.Y * ct) - (local.Z * st), (-local.X * sy) + (((local.Y * st) + (local.Z * ct)) * cy));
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
