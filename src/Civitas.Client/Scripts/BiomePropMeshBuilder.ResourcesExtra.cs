using Civitas.Core.Economy;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static bool TryAddExtraResourceDepositProps(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        ResourceDepositFlavor flavor,
        Vector3 pos,
        uint hash)
    {
        switch (flavor)
        {
            case ResourceDepositFlavor.Horses:
                AddHorsesHerd(shadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Deer:
                AddDeerResourceHerd(shadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Cacao:
                AddCacaoGrove(shadedSurface, pos);
                return true;
            case ResourceDepositFlavor.Copper:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#625951"), Color.FromHtml("#B86E43"), emissiveOre: false);
                return true;
            case ResourceDepositFlavor.Salt:
                AddSaltFlats(shadedSurface, pos);
                return true;
            case ResourceDepositFlavor.Quartz:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#C4BCC8"), Color.FromHtml("#9FB6C8"));
                return true;
            case ResourceDepositFlavor.Crabs:
                AddCrabsShoreCluster(shadedSurface, pos, hash);
                return true;
            case ResourceDepositFlavor.Furs:
                AddFursTrapperCamp(shadedSurface, pos);
                return true;
            case ResourceDepositFlavor.WaterIce:
                AddWaterIceBlocks(shadedSurface, emissiveSurface, pos);
                return true;
            case ResourceDepositFlavor.RareEarths:
                AddCrystalCluster(shadedSurface, emissiveSurface, pos, Color.FromHtml("#5B8E94"), Color.FromHtml("#7B9E70"));
                return true;
            case ResourceDepositFlavor.IronOxide:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#693B2F"), Color.FromHtml("#A64C35"), emissiveOre: false);
                return true;
            case ResourceDepositFlavor.IceCraters:
                AddIceCrater(shadedSurface, emissiveSurface, pos);
                return true;
            case ResourceDepositFlavor.Helium3Craters:
                AddHelium3Crater(shadedSurface, emissiveSurface, pos);
                return true;
            case ResourceDepositFlavor.TitaniumAsteroids:
                AddOreOutcrop(shadedSurface, emissiveSurface, pos, Color.FromHtml("#565E6A"), Color.FromHtml("#9CB2C9"), emissiveOre: false);
                return true;
            case ResourceDepositFlavor.AncientTreasure:
                AddAncientTreasureChest(shadedSurface, emissiveSurface, pos, hash);
                return true;
            default:
                return false;
        }
    }

    private static void AddHorsesHerd(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color bay = Color.FromHtml("#6E4328");
        Color maneDark = Color.FromHtml("#2E2219");
        Color whiteCoat = Color.FromHtml("#C2BBB0");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        AddSingleHorse(shaded, pos + new Vector3(-0.09f * flip, 0.0f, -0.06f), bay, maneDark);
        AddSingleHorse(shaded, pos + new Vector3(0.11f * flip, 0.0f, 0.08f), whiteCoat, bay);
    }

    private static void AddSingleHorse(SurfaceTool shaded, Vector3 p, Color coat, Color mane)
    {
        HexMeshBuilder.AddBox(shaded, p + new Vector3(0.0f, 0.075f, 0.0f), new Vector3(0.14f, 0.065f, 0.058f), coat, coat);
        HexMeshBuilder.AddBox(shaded, p + new Vector3(0.075f, 0.115f, 0.0f), new Vector3(0.045f, 0.065f, 0.040f), coat, mane);
        HexMeshBuilder.AddBox(shaded, p + new Vector3(0.105f, 0.140f, 0.0f), new Vector3(0.055f, 0.036f, 0.038f), coat, mane);
        HexMeshBuilder.AddBox(shaded, p + new Vector3(-0.080f, 0.068f, 0.0f), new Vector3(0.035f, 0.055f, 0.022f), mane, mane);
    }

    private static void AddDeerResourceHerd(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color russet = Color.FromHtml("#8C5E3A");
        Color belly = Color.FromHtml("#B8A58C");
        Color antler = Color.FromHtml("#A89A82");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        Vector3 stag = pos + new Vector3(-0.08f * flip, 0.0f, -0.05f);
        HexMeshBuilder.AddBox(shaded, stag + new Vector3(0.0f, 0.068f, 0.0f), new Vector3(0.12f, 0.055f, 0.050f), russet, belly);
        HexMeshBuilder.AddBox(shaded, stag + new Vector3(0.065f, 0.105f, 0.0f), new Vector3(0.038f, 0.055f, 0.035f), russet, russet);
        HexMeshBuilder.AddBox(shaded, stag + new Vector3(0.065f, 0.148f, -0.025f), new Vector3(0.020f, 0.048f, 0.016f), antler, antler);
        HexMeshBuilder.AddBox(shaded, stag + new Vector3(0.065f, 0.148f, 0.025f), new Vector3(0.020f, 0.048f, 0.016f), antler, antler);

        Vector3 doe = pos + new Vector3(0.10f * flip, 0.0f, 0.08f);
        HexMeshBuilder.AddBox(shaded, doe + new Vector3(0.0f, 0.058f, 0.0f), new Vector3(0.10f, 0.048f, 0.044f), russet, belly);
        HexMeshBuilder.AddBox(shaded, doe + new Vector3(0.055f, 0.090f, 0.0f), new Vector3(0.034f, 0.045f, 0.032f), russet, russet);
    }

    private static void AddCacaoGrove(SurfaceTool shaded, Vector3 pos)
    {
        Color bark = Color.FromHtml("#5B3D28");
        Color canopy = Color.FromHtml("#397332");
        Color canopyShade = Color.FromHtml("#285525");
        Color podGold = Color.FromHtml("#B37632");

        HexMeshBuilder.AddTaperedFrustum(shaded, pos, 0.035f, 0.020f, 0.16f, 5, bark, bark);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, pos + new Vector3(0.0f, 0.21f, 0.0f), new Vector3(0.14f, 0.10f, 0.14f), 1, canopy, canopyShade);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.042f, 0.12f, 0.025f), new Vector3(0.036f, 0.055f, 0.036f), podGold, podGold);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.038f, 0.11f, -0.025f), new Vector3(0.032f, 0.048f, 0.032f), podGold, podGold);
    }

    private static void AddSaltFlats(SurfaceTool shaded, Vector3 pos)
    {
        Color saltFlat = Color.FromHtml("#C4C2BC");
        Color saltPink = Color.FromHtml("#BFB1AE");
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.22f, pos.Y + 0.012f, 8, saltFlat);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.07f, 0.01f, -0.04f), 0.075f, 0.11f, 4, saltFlat);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.08f, 0.01f, 0.05f), 0.065f, 0.09f, 4, saltPink);
    }

    private static void AddCrabsShoreCluster(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color rock = Color.FromHtml("#6E747D");
        Color crabShell = Color.FromHtml("#B3523C");
        Color crabClaw = Color.FromHtml("#C46B4B");
        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.08f * flip, 0.0f, -0.06f), 0.11f, 0.05f, 6, rock, rock);
        Vector3 c1 = pos + new Vector3(0.07f * flip, 0.035f, 0.04f);
        HexMeshBuilder.AddBox(shaded, c1, new Vector3(0.085f, 0.036f, 0.068f), crabShell, crabClaw);
        HexMeshBuilder.AddBox(shaded, c1 + new Vector3(0.05f, 0.012f, -0.045f), new Vector3(0.038f, 0.026f, 0.028f), crabClaw, crabShell);
        HexMeshBuilder.AddBox(shaded, c1 + new Vector3(0.05f, 0.012f, 0.045f), new Vector3(0.038f, 0.026f, 0.028f), crabClaw, crabShell);
    }

    private static void AddFursTrapperCamp(SurfaceTool shaded, Vector3 pos)
    {
        Color wood = Color.FromHtml("#6B4B32");
        Color peltWarm = Color.FromHtml("#8F6946");
        Color peltSilver = Color.FromHtml("#9CA3AC");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.09f, 0.09f, 0.0f), new Vector3(0.025f, 0.18f, 0.025f), wood, wood);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.09f, 0.09f, 0.0f), new Vector3(0.025f, 0.18f, 0.025f), wood, wood);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.17f, 0.0f), new Vector3(0.22f, 0.022f, 0.024f), wood, wood);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.045f, 0.105f, 0.018f), new Vector3(0.065f, 0.10f, 0.020f), peltWarm, peltWarm);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.045f, 0.105f, 0.018f), new Vector3(0.065f, 0.10f, 0.020f), peltSilver, peltSilver);
    }

    private static void AddWaterIceBlocks(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color iceBright = Color.FromHtml("#B8CCD6");
        Color iceDeep = Color.FromHtml("#739EB4");
        Color sheen = Color.FromHtml("#69ABC2");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.06f, 0.06f, -0.04f), new Vector3(0.12f, 0.12f, 0.11f), iceBright, iceDeep);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.08f, 0.045f, 0.06f), new Vector3(0.10f, 0.09f, 0.09f), iceDeep, iceBright);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.09f, 0.02f), 0.045f, 0.14f, 5, sheen);
    }

    private static void AddIceCrater(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color rim = Color.FromHtml("#8F5B48");
        Color frost = Color.FromHtml("#B9C9D4");
        Color iceCore = Color.FromHtml("#75B2C8");

        HexMeshBuilder.AddFlatRing(shaded, pos, 0.14f, 0.22f, pos.Y + 0.028f, 10, rim);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.14f, pos.Y + 0.016f, 10, frost);
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.08f, pos.Y + 0.020f, 8, iceCore);
    }

    private static void AddHelium3Crater(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color rim = Color.FromHtml("#8A929E");
        Color basin = Color.FromHtml("#4B5563");
        Color he3Glow = Color.FromHtml("#55B4D4");

        HexMeshBuilder.AddFlatRing(shaded, pos, 0.14f, 0.23f, pos.Y + 0.032f, 10, rim);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.14f, pos.Y + 0.014f, 10, basin);
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.075f, pos.Y + 0.020f, 8, he3Glow);
    }

    private static void AddAncientTreasureChest(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        Color woodDark = Color.FromHtml("#633D22");
        Color brassTrim = Color.FromHtml("#B88F3D");
        Color goldGlow = Color.FromHtml("#D6AE48");
        Color gemCyan = Color.FromHtml("#4FB3C2");

        float yaw = (hash & 1) == 0 ? 0.28f : -0.28f;
        _ = yaw;

        // Stone plinth + ornate brass-bound wooden treasure chest + glowing gold coins & relic gem
        HexMeshBuilder.AddPrism(shaded, pos, 0.17f, 0.03f, 6, Color.FromHtml("#847863"), Color.FromHtml("#685E4D"));
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.18f, 0.10f, 0.13f), woodDark, brassTrim);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.14f, -0.025f), new Vector3(0.185f, 0.055f, 0.085f), woodDark, brassTrim);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.06f, 0.09f, 0.0f), new Vector3(0.022f, 0.12f, 0.136f), brassTrim, brassTrim);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.06f, 0.09f, 0.0f), new Vector3(0.022f, 0.12f, 0.136f), brassTrim, brassTrim);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.0f, 0.12f, 0.03f), new Vector3(0.10f, 0.04f, 0.05f), goldGlow, goldGlow);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.0f, 0.14f, 0.04f), 0.026f, 0.05f, 4, gemCyan);
    }
}
