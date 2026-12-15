using Civitas.Application.Presentation;
using Civitas.Core.Space;
using Godot;

namespace Civitas.Client;

internal static partial class UnitFigureMeshBuilder
{
    public static ArrayMesh GetSpaceUnitMesh(SpaceUnitKind kind, bool isDeployed = false)
    {
        lock (CacheLock)
        {
            if (SpaceMeshCache.TryGetValue((kind, isDeployed), out ArrayMesh? cached))
            {
                return cached;
            }

            ArrayMesh created = BuildSpaceUnitMesh(kind, isDeployed);
            SpaceMeshCache[(kind, isDeployed)] = created;
            return created;
        }
    }

    private static ArrayMesh BuildSpaceUnitMesh(SpaceUnitKind kind, bool isDeployed)
    {
        using var builder = new MultiSurfacePbrMesh();
        switch (kind)
        {
            case SpaceUnitKind.SensorBuoy:
                BuildSensorBuoyFigure(builder, isDeployed);
                break;
            case SpaceUnitKind.MiningVessel:
                BuildMiningVesselFigure(builder);
                break;
            default:
                BuildSensorBuoyFigure(builder, isDeployed: false);
                break;
        }

        return builder.Commit(uvScale: 3.2f, emissiveEnergy: isDeployed ? 1.85f : 1.50f);
    }

    private static void BuildScoutFigure(MultiSurfacePbrMesh b, Color factionAccent)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);

        Color stoneTop = Color.FromHtml("#7D8074");
        Color stoneSide = Color.FromHtml("#4F5249");
        Color tunicTop = Color.FromHtml("#4B7248");
        Color tunicDark = Color.FromHtml("#2E472D");
        Color leather = Color.FromHtml("#7A5230");
        Color brassTrim = Color.FromHtml("#B8914E");
        Color steelTip = Color.FromHtml("#9AA4B2");

        // Forest-trail stone plinth + brass compass ring
        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.21f, 0.17f, 0.036f, 8, stoneTop, stoneSide);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(0.0f, 0.046f, 0.0f), 0.17f, 0.16f, 0.010f, 8, brassTrim, leather);

        // Agile hooded ranger torso & traveling cloak
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.056f, 0.0f), 0.135f, 0.095f, 0.22f, 6, tunicTop, tunicDark);
        HexMeshBuilder.AddBox(cloth, new Vector3(0.0f, 0.19f, -0.075f), new Vector3(0.16f, 0.18f, 0.055f), tunicTop, tunicDark);

        // Rolled bedroll pack + satchel
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.26f, -0.105f), new Vector3(0.17f, 0.068f, 0.068f), CreamLight, CreamShade);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.15f, 0.0f), new Vector3(0.18f, 0.025f, 0.14f), leather, brassTrim);

        // Hooded head & forward brass spyglass
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.28f, 0.0f), 0.088f, 0.068f, 0.095f, 8, tunicTop, tunicDark);
        HexMeshBuilder.AddCone(cloth, new Vector3(0.0f, 0.375f, -0.01f), 0.095f, 0.085f, 8, tunicTop);
        HexMeshBuilder.AddBox(brass, new Vector3(0.03f, 0.31f, 0.09f), new Vector3(0.032f, 0.032f, 0.13f), brassTrim, steelTip);

        // Long timber explorer staff + recurve bow silhouette
        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.14f, 0.05f, 0.02f), 0.016f, 0.012f, 0.44f, 6, WoodWarm, WoodDark);
        HexMeshBuilder.AddCone(steel, new Vector3(0.14f, 0.49f, 0.02f), 0.026f, 0.065f, 4, steelTip);
        HexMeshBuilder.AddBox(wood, new Vector3(-0.135f, 0.23f, -0.02f), new Vector3(0.022f, 0.24f, 0.035f), WoodWarm, WoodDark);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.14f, 0.44f, 0.02f), new Vector3(0.038f, 0.038f, 0.038f), factionAccent, factionAccent);
    }

    private static void BuildExplorerShipFigure(MultiSurfacePbrMesh b, bool isPlayerUnit, Color factionAccent)
    {
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);

        Color hullLight = WoodWarm;
        Color hullDark = WoodDark;
        Color deckTan = Color.FromHtml("#9A754D");
        Color sailLight = CreamLight;
        Color sailAccent = isPlayerUnit ? Color.FromHtml("#3C7B87") : Color.FromHtml("#8E423C");
        Color brassGold = Color.FromHtml("#C2974E");
        Color ironTrim = Color.FromHtml("#4B5563");

        // Sweeping caravel hull, forecastle, raised stern quarterdeck & bowsprit
        HexMeshBuilder.AddBox(wood, new Vector3(0.0f, 0.055f, 0.0f), new Vector3(0.18f, 0.085f, 0.44f), hullLight, hullDark);
        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.0f, 0.035f, 0.23f), 0.095f, 0.022f, 0.09f, 4, hullLight, hullDark);
        HexMeshBuilder.AddBox(wood, new Vector3(0.0f, 0.115f, -0.14f), new Vector3(0.165f, 0.055f, 0.15f), deckTan, hullDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.102f, 0.0f), new Vector3(0.19f, 0.018f, 0.445f), brassGold, hullDark);
        HexMeshBuilder.AddBox(wood, new Vector3(0.0f, 0.105f, 0.285f), new Vector3(0.022f, 0.022f, 0.17f), hullLight, hullDark);

        // Mainmast & foremast
        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.0f, 0.095f, 0.02f), 0.020f, 0.013f, 0.44f, 6, hullLight, hullDark);
        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.0f, 0.095f, 0.15f), 0.016f, 0.011f, 0.31f, 6, hullLight, hullDark);
        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.0f, 0.135f, -0.15f), 0.014f, 0.010f, 0.24f, 6, hullLight, hullDark);

        // Billowing canvas square sails + crimson/cyan exploration stripe + brass yardarms
        HexMeshBuilder.AddBox(wood, new Vector3(0.0f, 0.365f, 0.02f), new Vector3(0.28f, 0.016f, 0.016f), hullDark, hullDark);
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.275f, 0.035f), new Vector3(0.25f, 0.17f, 0.026f), sailLight, CreamShade);
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.275f, 0.049f), new Vector3(0.06f, 0.15f, 0.008f), sailAccent, sailAccent);

        HexMeshBuilder.AddBox(wood, new Vector3(0.0f, 0.29f, 0.15f), new Vector3(0.20f, 0.014f, 0.014f), hullDark, hullDark);
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.225f, 0.162f), new Vector3(0.18f, 0.12f, 0.022f), sailLight, CreamShade);

        // Lateen mizzen sail at stern + anchor & stern brass lantern
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.25f, -0.15f), new Vector3(0.022f, 0.13f, 0.12f), sailLight, CreamShade);
        HexMeshBuilder.AddBox(steel, new Vector3(0.10f, 0.075f, 0.16f), new Vector3(0.020f, 0.055f, 0.045f), ironTrim, ironTrim);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.16f, -0.225f), new Vector3(0.040f, 0.040f, 0.040f), Color.FromHtml("#FBBF24"), brassGold);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.545f, 0.02f), new Vector3(0.035f, 0.035f, 0.075f), factionAccent, factionAccent);
    }

    private static void BuildEnvoyFigure(MultiSurfacePbrMesh b, bool isPlayerUnit, Color factionAccent)
    {
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool cloth = b.GetSurface(UnitMaterialClass.UniformCloth);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool wood = b.GetSurface(UnitMaterialClass.WeatheredWood);

        Color marbleTop = Color.FromHtml("#B8B4AA");
        Color marbleSide = Color.FromHtml("#7B776F");
        Color robeMain = isPlayerUnit ? Color.FromHtml("#2F5A82") : Color.FromHtml("#7D3C46");
        Color robeTrim = Color.FromHtml("#9E3F3A");
        Color brassGold = Color.FromHtml("#C89D4E");

        // Ceremonial marble plinth + gold collar
        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.01f, 0.0f), 0.22f, 0.18f, 0.042f, 8, marbleTop, marbleSide);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(0.0f, 0.052f, 0.0f), 0.18f, 0.17f, 0.012f, 8, brassGold, marbleSide);

        // Diplomatic formal coat, golden sash & collar mantle
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.064f, 0.0f), 0.165f, 0.11f, 0.25f, 8, robeMain, marbleSide);
        HexMeshBuilder.AddBox(cloth, new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.23f, 0.065f, 0.15f), robeTrim, robeMain);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.18f, 0.0f), new Vector3(0.20f, 0.028f, 0.16f), brassGold, brassGold);

        // Ceremonial plumed envoy hat / circlet
        HexMeshBuilder.AddTaperedFrustum(cloth, new Vector3(0.0f, 0.31f, 0.0f), 0.088f, 0.075f, 0.095f, 8, robeMain, marbleSide);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.21f, 0.045f, 0.10f), brassGold, robeTrim);
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.415f, -0.02f), new Vector3(0.036f, 0.075f, 0.12f), CreamLight, CreamShade);

        // Rolled diplomatic treaty scroll in left hand + tall golden heraldic caduceus/orb staff on right
        HexMeshBuilder.AddBox(canvas, new Vector3(-0.14f, 0.22f, 0.06f), new Vector3(0.045f, 0.045f, 0.15f), CreamLight, CreamShade);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.14f, 0.22f, 0.06f), new Vector3(0.050f, 0.050f, 0.030f), robeTrim, brassGold);

        HexMeshBuilder.AddTaperedFrustum(wood, new Vector3(0.15f, 0.055f, 0.0f), 0.016f, 0.014f, 0.42f, 6, WoodWarm, WoodDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.15f, 0.475f, 0.0f), new Vector3(0.075f, 0.055f, 0.028f), brassGold, brassGold);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.15f, 0.515f, 0.0f), new Vector3(0.055f, 0.055f, 0.055f), factionAccent, brassGold);
    }

    private static void BuildReconAirshipFigure(MultiSurfacePbrMesh b, Color factionAccent)
    {
        SurfaceTool canvas = b.GetSurface(UnitMaterialClass.WovenCanvas);
        SurfaceTool stealth = b.GetSurface(UnitMaterialClass.StealthComposite);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool armor = b.GetSurface(UnitMaterialClass.ArmoredHull);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);

        Color hullLight = CreamLight;
        Color hullShade = Color.FromHtml("#9B9584");
        Color finSlate = Color.FromHtml("#334155");
        Color gondolaDark = Color.FromHtml("#3B4756");
        Color brassGold = Color.FromHtml("#C2974E");
        Color propSteel = Color.FromHtml("#8B95A3");

        // Streamlined zeppelin gas envelope (tapered fore & aft)
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.20f, 0.19f, 0.34f), hullLight, hullShade);
        HexMeshBuilder.AddTaperedFrustum(canvas, new Vector3(0.0f, 0.20f, 0.17f), 0.125f, 0.045f, 0.14f, 8, hullLight, hullShade);
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.20f, 0.22f), new Vector3(0.14f, 0.14f, 0.13f), hullLight, hullShade);
        HexMeshBuilder.AddBox(canvas, new Vector3(0.0f, 0.20f, -0.21f), new Vector3(0.13f, 0.13f, 0.12f), hullShade, finSlate);

        // Brass structural ribs & nose mooring cap
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.20f, 0.07f), new Vector3(0.21f, 0.20f, 0.024f), brassGold, hullShade);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.20f, -0.08f), new Vector3(0.21f, 0.20f, 0.024f), brassGold, hullShade);
        HexMeshBuilder.AddBox(brass, new Vector3(0.0f, 0.20f, 0.295f), new Vector3(0.055f, 0.055f, 0.035f), brassGold, brassGold);

        // Cruciform tail fins
        HexMeshBuilder.AddBox(stealth, new Vector3(0.0f, 0.20f, -0.24f), new Vector3(0.29f, 0.018f, 0.10f), finSlate, gondolaDark);
        HexMeshBuilder.AddBox(stealth, new Vector3(0.0f, 0.21f, -0.24f), new Vector3(0.018f, 0.27f, 0.10f), finSlate, gondolaDark);

        // Suspended observation gondola + twin brass propeller outriggers + ventral recon lens
        HexMeshBuilder.AddBox(armor, new Vector3(0.0f, 0.065f, 0.03f), new Vector3(0.085f, 0.070f, 0.22f), gondolaDark, finSlate);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.085f, 0.085f, -0.02f), new Vector3(0.085f, 0.024f, 0.035f), brassGold, gondolaDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.085f, 0.085f, -0.02f), new Vector3(0.085f, 0.024f, 0.035f), brassGold, gondolaDark);
        HexMeshBuilder.AddBox(steel, new Vector3(-0.125f, 0.085f, -0.055f), new Vector3(0.055f, 0.055f, 0.014f), propSteel, finSlate);
        HexMeshBuilder.AddBox(steel, new Vector3(0.125f, 0.085f, -0.055f), new Vector3(0.055f, 0.055f, 0.014f), propSteel, finSlate);

        // Glowing forward cockpit & downward aerial scanner optics
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.068f, 0.142f), new Vector3(0.062f, 0.032f, 0.028f), factionAccent, factionAccent);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.020f, 0.03f), new Vector3(0.052f, 0.025f, 0.052f), factionAccent, factionAccent);
    }

    private static void BuildSensorBuoyFigure(MultiSurfacePbrMesh b, bool isDeployed)
    {
        SurfaceTool armor = b.GetSurface(UnitMaterialClass.ArmoredHull);
        SurfaceTool stealth = b.GetSurface(UnitMaterialClass.StealthComposite);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);

        Color coreLight = Color.FromHtml("#566A80");
        Color coreDark = Color.FromHtml("#293440");
        Color panelBlue = Color.FromHtml("#244872");
        Color panelDark = Color.FromHtml("#16283E");
        Color brassRing = Color.FromHtml("#C49648");
        Color mastSteel = Color.FromHtml("#9AA4B2");
        Color beaconGlow = isDeployed ? Color.FromHtml("#34D399") : Color.FromHtml("#38BDF8");

        // Hexagonal telemetry core & brass gyro ring
        HexMeshBuilder.AddTaperedFrustum(armor, new Vector3(0.0f, -0.06f, 0.0f), 0.14f, 0.14f, 0.16f, 6, coreLight, coreDark);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(0.0f, 0.00f, 0.0f), 0.185f, 0.185f, 0.028f, 12, brassRing, coreDark);

        // Four deployed phased-array / solar sensor fins
        float armLen = isDeployed ? 0.34f : 0.25f;
        HexMeshBuilder.AddBox(stealth, new Vector3(0.0f, 0.02f, 0.0f), new Vector3(armLen * 2.0f, 0.018f, 0.095f), panelBlue, panelDark);
        HexMeshBuilder.AddBox(stealth, new Vector3(0.0f, 0.02f, 0.0f), new Vector3(0.095f, 0.018f, armLen * 2.0f), panelBlue, panelDark);

        // Tall dorsal & ventral antenna masts + glowing sensor beacon sphere/crystal
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.0f, 0.10f, 0.0f), 0.024f, 0.012f, 0.26f, 6, mastSteel, coreDark);
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.0f, -0.22f, 0.0f), 0.014f, 0.022f, 0.16f, 6, mastSteel, coreDark);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.38f, 0.0f), new Vector3(0.088f, 0.088f, 0.088f), beaconGlow, Color.FromHtml("#E0F2FE"));
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.02f, 0.0f), new Vector3(0.16f, 0.04f, 0.16f), beaconGlow, beaconGlow);
    }

    private static void BuildMiningVesselFigure(MultiSurfacePbrMesh b)
    {
        SurfaceTool armor = b.GetSurface(UnitMaterialClass.ArmoredHull);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool stealth = b.GetSurface(UnitMaterialClass.StealthComposite);

        Color hullTop = Color.FromHtml("#5A6573");
        Color hullDark = Color.FromHtml("#2F3640");
        Color hazardAmber = Color.FromHtml("#D68536");
        Color gantryDark = Color.FromHtml("#734419");
        Color drillSteel = Color.FromHtml("#A2ACB8");
        Color trussDark = Color.FromHtml("#252D38");
        Color plasmaAmber = Color.FromHtml("#FB923C");
        Color thrusterCyan = Color.FromHtml("#38BDF8");

        // Heavy central industrial chassis & dorsal ore hoppers
        HexMeshBuilder.AddBox(armor, new Vector3(0.0f, 0.02f, -0.02f), new Vector3(0.22f, 0.12f, 0.42f), hullTop, hullDark);
        HexMeshBuilder.AddBox(brass, new Vector3(-0.075f, 0.105f, -0.06f), new Vector3(0.085f, 0.075f, 0.20f), hazardAmber, gantryDark);
        HexMeshBuilder.AddBox(brass, new Vector3(0.075f, 0.105f, -0.06f), new Vector3(0.085f, 0.075f, 0.20f), hazardAmber, gantryDark);

        // Twin side outrigger engine pods & bridge deck
        HexMeshBuilder.AddBox(stealth, new Vector3(-0.155f, 0.02f, -0.10f), new Vector3(0.075f, 0.095f, 0.26f), hullTop, trussDark);
        HexMeshBuilder.AddBox(stealth, new Vector3(0.155f, 0.02f, -0.10f), new Vector3(0.075f, 0.095f, 0.26f), hullTop, trussDark);
        HexMeshBuilder.AddBox(armor, new Vector3(0.0f, 0.12f, 0.11f), new Vector3(0.13f, 0.065f, 0.10f), hullTop, hullDark);

        // Forward twin rotary asteroid cutter mandibles + glowing mining laser emitter
        HexMeshBuilder.AddBox(steel, new Vector3(-0.085f, 0.015f, 0.24f), new Vector3(0.045f, 0.045f, 0.18f), drillSteel, hullDark);
        HexMeshBuilder.AddBox(steel, new Vector3(0.085f, 0.015f, 0.24f), new Vector3(0.045f, 0.045f, 0.18f), drillSteel, hullDark);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.015f, 0.24f), new Vector3(0.042f, 0.042f, 0.12f), plasmaAmber, Color.FromHtml("#FEF08A"));

        // Bridge window & twin aft fusion thruster nozzles
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.128f, 0.165f), new Vector3(0.095f, 0.025f, 0.022f), thrusterCyan, thrusterCyan);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(-0.155f, 0.02f, -0.245f), new Vector3(0.055f, 0.055f, 0.032f), thrusterCyan, Color.FromHtml("#E0F2FE"));
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.155f, 0.02f, -0.245f), new Vector3(0.055f, 0.055f, 0.032f), thrusterCyan, Color.FromHtml("#E0F2FE"));
    }
}
