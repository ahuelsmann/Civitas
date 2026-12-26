using Civitas.Application.Presentation;
using Civitas.Core.Space;
using Civitas.Core.Units;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Builds and caches multi-surface PBR <see cref="ArrayMesh"/> prototypes for all procedural
/// planetary unit figures (<see cref="UnitKind"/>) and orbital spacecraft (<see cref="SpaceUnitKind"/>),
/// assigning distinct <see cref="UnitMaterialClass"/> textures and materials per equipment surface plus emissive accents.
/// </summary>
internal static partial class UnitFigureMeshBuilder
{
    private static readonly object CacheLock = new();
    private static readonly Dictionary<(UnitKind Kind, bool IsPlayer), ArrayMesh> MeshCache = new();
    private static readonly Dictionary<(SpaceUnitKind Kind, bool IsDeployed), ArrayMesh> SpaceMeshCache = new();

    private static readonly Color CyanFaction = Color.FromHtml("#3D8E9B");
    private static readonly Color CyanDarkRim = Color.FromHtml("#265963");
    private static readonly Color RivalFaction = Color.FromHtml("#A64C44");
    private static readonly Color RivalDarkRim = Color.FromHtml("#662D28");
    private static readonly Color WoodWarm = Color.FromHtml("#7A5638");
    private static readonly Color WoodDark = Color.FromHtml("#543A25");
    private static readonly Color CreamLight = Color.FromHtml("#C4BDA9");
    private static readonly Color CreamShade = Color.FromHtml("#A8A08B");

    internal sealed class MultiSurfacePbrMesh : IDisposable
    {
        private readonly Dictionary<UnitMaterialClass, SurfaceTool> _pbrSurfaces = new();
        private SurfaceTool? _emissiveSurface;

        public SurfaceTool GetSurface(UnitMaterialClass materialClass)
        {
            if (!_pbrSurfaces.TryGetValue(materialClass, out SurfaceTool? tool))
            {
                tool = new SurfaceTool();
                tool.Begin(Mesh.PrimitiveType.Triangles);
                _pbrSurfaces[materialClass] = tool;
            }

            return tool;
        }

        public SurfaceTool Emissive
        {
            get
            {
                if (_emissiveSurface is null)
                {
                    _emissiveSurface = new SurfaceTool();
                    _emissiveSurface.Begin(Mesh.PrimitiveType.Triangles);
                }

                return _emissiveSurface;
            }
        }

        public ArrayMesh Commit(float uvScale = 2.8f, float emissiveEnergy = 1.45f)
        {
            var mesh = new ArrayMesh();
            int surfaceIndex = 0;

            foreach ((UnitMaterialClass materialClass, SurfaceTool tool) in _pbrSurfaces)
            {
                tool.Commit(mesh);
                mesh.SurfaceSetMaterial(surfaceIndex++, UnitPbrMaterialLibrary.GetSurfaceMaterial(materialClass, uvScale));
            }

            if (_emissiveSurface is not null)
            {
                _emissiveSurface.Commit(mesh);
                mesh.SurfaceSetMaterial(surfaceIndex, UnitPbrMaterialLibrary.GetEmissiveMaterial(emissiveEnergy));
            }

            return mesh;
        }

        public void Dispose()
        {
            foreach (SurfaceTool tool in _pbrSurfaces.Values)
            {
                tool.Dispose();
            }

            _pbrSurfaces.Clear();
            _emissiveSurface?.Dispose();
            _emissiveSurface = null;
        }
    }

    public static ArrayMesh GetUnitMesh(UnitKind kind, bool isPlayerUnit)
    {
        lock (CacheLock)
        {
            if (MeshCache.TryGetValue((kind, isPlayerUnit), out ArrayMesh? cached))
            {
                return cached;
            }

            ArrayMesh created = BuildUnitMesh(kind, isPlayerUnit);
            MeshCache[(kind, isPlayerUnit)] = created;
            return created;
        }
    }

    public static void DisposeAll()
    {
        lock (CacheLock)
        {
            foreach (ArrayMesh mesh in MeshCache.Values)
            {
                mesh.Dispose();
            }

            MeshCache.Clear();

            foreach (ArrayMesh mesh in SpaceMeshCache.Values)
            {
                mesh.Dispose();
            }

            SpaceMeshCache.Clear();
        }

        SettlerFamilyMeshBuilder.DisposeAll();
        UrSiedlungMeshBuilder.DisposeAll();
    }

    private static ArrayMesh BuildUnitMesh(UnitKind kind, bool isPlayerUnit)
    {
        using var builder = new MultiSurfacePbrMesh();

        Color factionAccent = isPlayerUnit ? CyanFaction : RivalFaction;
        Color factionDark = isPlayerUnit ? CyanDarkRim : RivalDarkRim;

        // Grounded faction ring base (skip mid-air ring on hovering airship; ExplorerShip uses water wake ring)
        if (kind == UnitKind.ExplorerShip)
        {
            HexMeshBuilder.AddFlatRing(builder.Emissive, Vector3.Zero, 0.30f, 0.38f, 0.012f, 20, factionAccent);
        }
        else if (kind != UnitKind.ReconAirship)
        {
            HexMeshBuilder.AddFlatRing(builder.Emissive, Vector3.Zero, 0.28f, 0.37f, 0.022f, 20, factionAccent);
            HexMeshBuilder.AddFlatRing(builder.GetSurface(UnitMaterialClass.CarvedStone), Vector3.Zero, 0.24f, 0.28f, 0.022f, 20, factionDark);
        }

        switch (kind)
        {
            case UnitKind.Warrior:
                BuildWarriorFigure(builder, isPlayerUnit, factionAccent);
                break;
            case UnitKind.SecretAgent:
                BuildSecretAgentFigure(builder, factionAccent);
                break;
            case UnitKind.SecretPolice:
                BuildSecretPoliceFigure(builder, factionAccent);
                break;
            case UnitKind.BorderGuard:
                BuildBorderGuardFigure(builder, factionAccent);
                break;
            case UnitKind.RoadBuilder:
                BuildRoadBuilderFigure(builder);
                break;
            case UnitKind.Scout:
                BuildScoutFigure(builder, factionAccent);
                break;
            case UnitKind.ExplorerShip:
                BuildExplorerShipFigure(builder, isPlayerUnit, factionAccent);
                break;
            case UnitKind.Envoy:
                BuildEnvoyFigure(builder, isPlayerUnit, factionAccent);
                break;
            case UnitKind.ReconAirship:
                BuildReconAirshipFigure(builder, factionAccent);
                break;
            default:
                BuildSettlerFallbackWagon(builder, factionAccent);
                break;
        }

        return builder.Commit(uvScale: 3.0f, emissiveEnergy: 1.45f);
    }

    private static void BuildWarriorFigure(MultiSurfacePbrMesh b, bool isPlayerUnit, Color factionAccent)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);

        Color stoneTop = Color.FromHtml("#8C877D");
        Color stoneDark = Color.FromHtml("#5B5750");
        Color steelLight = Color.FromHtml("#9AA3B0");
        Color steelDark = Color.FromHtml("#5B636E");
        Color brassGold = Color.FromHtml("#B8914E");
        Color cloakCol = isPlayerUnit ? Color.FromHtml("#8E423C") : Color.FromHtml("#733430");
        Color shieldFace = isPlayerUnit ? Color.FromHtml("#3C7B87") : Color.FromHtml("#8E423C");

        // Chamfered stone plinth + brass collar ring
        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.23f, 0.20f, 0.042f, 8, stoneTop, stoneDark);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(0.0f, 0.052f, 0.0f), 0.19f, 0.18f, 0.012f, 8, brassGold, brassGold);

        // Armored legs/tassets, breastplate, cape & layered shoulder pauldrons
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.0f, 0.064f, 0.0f), 0.135f, 0.105f, 0.22f, 6, steelLight, steelDark);
        HexMeshBuilder.AddBox(cloth, new Vector3(-0.02f, 0.17f, -0.095f), new Vector3(0.16f, 0.19f, 0.045f), cloakCol, cloakCol);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.22f, 0.032f, 0.15f), brassGold, brassGold);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.26f, 0.0f), new Vector3(0.26f, 0.058f, 0.145f), brassGold, steelDark);

        // Crested sentinel helm + cheek guards + plume
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.0f, 0.285f, 0.0f), 0.105f, 0.088f, 0.115f, 8, steelLight, steelDark);
        HexMeshBuilder.AddCone(steel, new Vector3(0.0f, 0.395f, 0.0f), 0.095f, 0.075f, 8, steelLight);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.455f, 0.0f), new Vector3(0.036f, 0.065f, 0.16f), brassGold, cloakCol);
        HexMeshBuilder.AddBox(cloth, new Vector3(0.0f, 0.49f, -0.01f), new Vector3(0.032f, 0.045f, 0.17f), cloakCol, cloakCol);

        // Multi-layer kite shield (left flank) with forged rim & brass boss
        HexMeshBuilder.AddBox(steel, new Vector3(-0.145f, 0.195f, 0.04f), new Vector3(0.035f, 0.22f, 0.175f), steelLight, steelDark);
        HexMeshBuilder.AddBox(cloth, new Vector3(-0.162f, 0.195f, 0.04f), new Vector3(0.018f, 0.185f, 0.14f), shieldFace, shieldFace);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.176f, 0.195f, 0.04f), new Vector3(0.020f, 0.056f, 0.056f), brassGold, brassGold);

        // Timber spear shaft, brass ferrule, forged leaf-blade & faction pennant
        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.155f, 0.055f, -0.02f), 0.018f, 0.014f, 0.45f, 6, WoodWarm, WoodDark);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(0.155f, 0.475f, -0.02f), 0.022f, 0.020f, 0.035f, 6, brassGold, brassGold);
        HexMeshBuilder.AddCone(steel, new Vector3(0.155f, 0.51f, -0.02f), 0.034f, 0.105f, 4, steelLight);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.515f, 0.04f), new Vector3(0.036f, 0.036f, 0.036f), factionAccent, factionAccent);
    }

    private static void BuildSecretAgentFigure(MultiSurfacePbrMesh b, Color factionAccent)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);

        Color plinthDark = Color.FromHtml("#3A3B48");
        Color cloakTop = Color.FromHtml("#4A4863");
        Color cloakDark = Color.FromHtml("#2B2A3A");
        Color steelGun = Color.FromHtml("#56606E");
        Color brassClasp = Color.FromHtml("#B38C4D");
        Color visor = Color.FromHtml("#8C68BD");

        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.21f, 0.17f, 0.036f, 8, plinthDark, cloakDark);

        // Flowing tailored trenchcoat, upturned collar & capelet
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.046f, 0.0f), 0.18f, 0.115f, 0.24f, 8, cloakTop, cloakDark);
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.22f, 0.0f), 0.155f, 0.095f, 0.12f, 8, cloakTop, cloakDark);
        HexMeshBuilder.AddBox(cloth, new Vector3(0.0f, 0.34f, -0.03f), new Vector3(0.16f, 0.075f, 0.10f), cloakTop, cloakDark);

        // Fedora / hooded spy crown + glowing recon visor
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.365f, 0.0f), 0.085f, 0.068f, 0.09f, 8, cloakDark, cloakDark);
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.372f, 0.0f), 0.135f, 0.125f, 0.015f, 8, cloakTop, cloakDark);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.348f, 0.055f), new Vector3(0.11f, 0.032f, 0.045f), visor, visor);

        // Brass belt clasp + cipher satchel + slung suppressed carbine
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.19f, 0.0f), new Vector3(0.21f, 0.025f, 0.17f), brassClasp, brassClasp);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.12f, 0.16f, 0.04f), new Vector3(0.055f, 0.085f, 0.075f), WoodWarm, brassClasp);
        HexMeshBuilder.AddBox(steel, new Vector3(0.11f, 0.22f, 0.06f), new Vector3(0.035f, 0.045f, 0.18f), steelGun, cloakDark);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.47f, 0.0f), new Vector3(0.032f, 0.032f, 0.032f), factionAccent, factionAccent);
    }

    private static void BuildSecretPoliceFigure(MultiSurfacePbrMesh b, Color factionAccent)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);

        Color plinth = Color.FromHtml("#4A505A");
        Color coatTop = Color.FromHtml("#3B4859");
        Color coatDark = Color.FromHtml("#232B36");
        Color brassGold = Color.FromHtml("#B8914E");
        Color steelBadge = Color.FromHtml("#8B95A3");

        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.22f, 0.18f, 0.040f, 6, plinth, coatDark);

        // Officer greatcoat + belt + double shoulder epaulets
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.050f, 0.0f), 0.175f, 0.135f, 0.27f, 6, coatTop, coatDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.18f, 0.0f), new Vector3(0.24f, 0.030f, 0.18f), brassGold, brassGold);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.12f, 0.305f, 0.0f), new Vector3(0.075f, 0.028f, 0.11f), brassGold, coatDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.12f, 0.305f, 0.0f), new Vector3(0.075f, 0.028f, 0.11f), brassGold, coatDark);

        // Chest crest + peaked officer cap with brass visor & scanner gem
        HexMeshBuilder.AddBox(steel, new Vector3(0.04f, 0.255f, 0.11f), new Vector3(0.055f, 0.055f, 0.022f), steelBadge, brassGold);
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.32f, 0.0f), 0.095f, 0.125f, 0.085f, 8, coatTop, coatDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.345f, 0.075f), new Vector3(0.14f, 0.018f, 0.075f), brassGold, coatDark);

        // Tactical baton/carbine on right flank + emissive authority beacon
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.15f, 0.13f, 0.05f), 0.020f, 0.016f, 0.24f, 6, steelBadge, coatDark);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.425f, 0.02f), new Vector3(0.075f, 0.048f, 0.075f), brassGold, factionAccent);
    }

    private static void BuildBorderGuardFigure(MultiSurfacePbrMesh b, Color factionAccent)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool armor = b.GetSurface(UnitMaterialClass.ArmoredHull);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);

        Color stoneTop = Color.FromHtml("#96938A");
        Color stoneSide = Color.FromHtml("#68655E");
        Color plateLight = Color.FromHtml("#7B848E");
        Color plateDark = Color.FromHtml("#4A5159");
        Color brassTrim = Color.FromHtml("#B58E4D");

        // Buttressed stone bastion plinth with corner bollards
        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.24f, 0.20f, 0.055f, 6, stoneTop, stoneSide);
        HexMeshBuilder.AddBox(stone, new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.28f, 0.045f, 0.28f), stoneTop, stoneSide);

        // Heavy garrison armor cuirass, shoulder bastion plates & visored helm
        HexMeshBuilder.AddTaperedFrustum(armor, new Vector3(0.0f, 0.10f, 0.0f), 0.15f, 0.125f, 0.24f, 6, plateLight, plateDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.25f, 0.055f, 0.18f), brassTrim, plateDark);
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.0f, 0.365f, 0.0f), 0.105f, 0.092f, 0.11f, 6, plateLight, plateDark);

        // Heavy tower pavise shield planted forward-left
        HexMeshBuilder.AddBox(armor, new Vector3(-0.16f, 0.22f, 0.06f), new Vector3(0.055f, 0.29f, 0.19f), plateLight, plateDark);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.188f, 0.22f, 0.06f), new Vector3(0.018f, 0.22f, 0.04f), brassTrim, brassTrim);

        // Tall frontier halberd + glowing watch beacon
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.165f, 0.08f, -0.02f), 0.018f, 0.016f, 0.45f, 6, plateLight, plateDark);
        HexMeshBuilder.AddBox(steel, new Vector3(0.165f, 0.49f, 0.02f), new Vector3(0.025f, 0.11f, 0.085f), plateLight, brassTrim);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.495f, 0.0f), new Vector3(0.09f, 0.062f, 0.09f), factionAccent, factionAccent);
    }

    private static void BuildRoadBuilderFigure(MultiSurfacePbrMesh b)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);

        Color cobbleTop = Color.FromHtml("#8F887A");
        Color cobbleSide = Color.FromHtml("#5E584D");
        Color brassTrim = Color.FromHtml("#B8914E");
        Color darkIron = Color.FromHtml("#4A4F57");
        Color apronCloth = Color.FromHtml("#5A6875");
        Color lanternAmber = Color.FromHtml("#E0AC48");

        // Cobblestone roadwork plinth
        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.24f, 0.21f, 0.036f, 8, cobbleTop, cobbleSide);

        // Wheeled timber & iron pioneer engineering cart
        HexMeshBuilder.AddBox(wood, new Vector3(-0.04f, 0.115f, 0.0f), new Vector3(0.28f, 0.11f, 0.18f), WoodWarm, WoodDark);
        HexMeshBuilder.AddBox(steel, new Vector3(0.14f, 0.10f, 0.0f), new Vector3(0.11f, 0.12f, 0.24f), darkIron, darkIron);
        ReadOnlySpan<(float Wx, float Wz)> wheelPos = [(-0.12f, -0.11f), (0.06f, -0.11f), (-0.12f, 0.11f), (0.06f, 0.11f)];
        foreach ((float wx, float wz) in wheelPos)
        {
            HexMeshBuilder.AddBox(steel, new Vector3(wx, 0.075f, wz), new Vector3(0.085f, 0.085f, 0.032f), darkIron, WoodDark);
            HexMeshBuilder.AddBox(brass, new Vector3(wx, 0.075f, wz + (wz > 0 ? 0.012f : -0.012f)), new Vector3(0.035f, 0.035f, 0.018f), brassTrim, brassTrim);
        }

        // Engineer figure with work apron, brass helmet & survey theodolite/lantern
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(-0.06f, 0.17f, 0.0f), 0.095f, 0.075f, 0.16f, 6, apronCloth, cobbleSide);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(-0.06f, 0.33f, 0.0f), 0.082f, 0.068f, 0.065f, 8, brassTrim, darkIron);
        HexMeshBuilder.AddBox(brass, new Vector3(0.06f, 0.22f, -0.05f), new Vector3(0.045f, 0.12f, 0.045f), brassTrim, darkIron);
        HexMeshBuilder.AddBox(wood, new Vector3(-0.06f, 0.19f, 0.105f), new Vector3(0.20f, 0.024f, 0.024f), WoodWarm, WoodDark);
        HexMeshBuilder.AddBox(steel, new Vector3(0.04f, 0.19f, 0.105f), new Vector3(0.035f, 0.085f, 0.028f), darkIron, darkIron);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.06f, 0.305f, -0.05f), new Vector3(0.065f, 0.060f, 0.065f), lanternAmber, brassTrim);
    }

    private static void BuildSettlerFallbackWagon(MultiSurfacePbrMesh b, Color factionAccent)
    {
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);

        Color brassHub = Color.FromHtml("#B38C4D");
        Color steelRim = Color.FromHtml("#4A5058");

        HexMeshBuilder.AddBox(wood, new Vector3(-0.04f, 0.13f, 0.0f), new Vector3(0.42f, 0.07f, 0.24f), WoodWarm, WoodDark);
        HexMeshBuilder.AddBox(canvas, new Vector3(-0.04f, 0.26f, 0.0f), new Vector3(0.38f, 0.19f, 0.22f), CreamLight, CreamShade);
        HexMeshBuilder.AddBox(steel, new Vector3(-0.16f, 0.08f, -0.14f), new Vector3(0.11f, 0.11f, 0.04f), steelRim, steelRim);
        HexMeshBuilder.AddBox(steel, new Vector3(0.08f, 0.08f, -0.14f), new Vector3(0.11f, 0.11f, 0.04f), steelRim, steelRim);
        HexMeshBuilder.AddBox(steel, new Vector3(-0.16f, 0.08f, 0.14f), new Vector3(0.11f, 0.11f, 0.04f), steelRim, steelRim);
        HexMeshBuilder.AddBox(steel, new Vector3(0.08f, 0.08f, 0.14f), new Vector3(0.11f, 0.11f, 0.04f), steelRim, steelRim);
        HexMeshBuilder.AddBox(brass, new Vector3(0.24f, 0.13f, 0.0f), new Vector3(0.04f, 0.04f, 0.20f), brassHub, brassHub);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.14f, 0.21f, 0.13f), new Vector3(0.04f, 0.05f, 0.04f), factionAccent, factionAccent);
    }
}
