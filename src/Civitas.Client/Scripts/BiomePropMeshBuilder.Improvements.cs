using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    public static void AddTileImprovementProps(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        TileImprovementKind improvement,
        ResourceDepositFlavor? depositFlavor,
        Vector3 tileTop,
        int seed,
        bool offsetFromCenter)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        if (improvement == TileImprovementKind.None)
        {
            return;
        }

        uint h = unchecked((uint)seed);
        Vector3 pos = offsetFromCenter
            ? tileTop + new Vector3(-0.34f, 0.0f, -0.24f)
            : tileTop;

        switch (improvement)
        {
            case TileImprovementKind.Mine:
                AddMineImprovement(shadedSurface, emissiveSurface, pos, depositFlavor, h);
                break;
            case TileImprovementKind.Farm:
                AddFarmImprovement(shadedSurface, pos, h);
                break;
            case TileImprovementKind.Plantation:
                AddPlantationImprovement(shadedSurface, pos, depositFlavor, h);
                break;
            case TileImprovementKind.OilWell:
                AddOilWellImprovement(shadedSurface, emissiveSurface, pos, h);
                break;
            case TileImprovementKind.FishingBoats:
                AddFishingBoatsImprovement(shadedSurface, emissiveSurface, pos, h);
                break;
        }
    }

    private static void AddMineImprovement(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 pos,
        ResourceDepositFlavor? depositFlavor,
        uint hash)
    {
        Color timberLight = Color.FromHtml("#9A6B3F");
        Color timberDark = Color.FromHtml("#5C371C");
        Color iron = Color.FromHtml("#475569");
        Color railSilver = Color.FromHtml("#94A3B8");
        Color tunnelDark = Color.FromHtml("#0F172A");
        Color lanternGlow = Color.FromHtml("#FDE047");

        Color oreColor = depositFlavor switch
        {
            ResourceDepositFlavor.Gold => Color.FromHtml("#FACC15"),
            ResourceDepositFlavor.Gems => Color.FromHtml("#EC4899"),
            ResourceDepositFlavor.Iron => Color.FromHtml("#93C5FD"),
            ResourceDepositFlavor.Uranium => Color.FromHtml("#A3E635"),
            ResourceDepositFlavor.Coal => Color.FromHtml("#1E293B"),
            _ => Color.FromHtml("#CBD5E1"),
        };

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        Vector3 shaftPos = pos + new Vector3(-0.10f * flip, 0.0f, -0.08f);

        // Timber shaft portal + dark adit opening
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.18f, 0.18f, 0.14f), timberDark, tunnelDark);
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.0f, 0.08f, 0.06f), new Vector3(0.11f, 0.13f, 0.04f), tunnelDark, tunnelDark);

        // Wooden timber headframe tower + pulley wheel
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(-0.07f, 0.19f, 0.0f), new Vector3(0.032f, 0.34f, 0.032f), timberLight, timberDark);
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.07f, 0.19f, 0.0f), new Vector3(0.032f, 0.34f, 0.032f), timberLight, timberDark);
        HexMeshBuilder.AddBox(shaded, shaftPos + new Vector3(0.0f, 0.36f, 0.0f), new Vector3(0.20f, 0.035f, 0.06f), timberLight, timberDark);
        HexMeshBuilder.AddPrism(shaded, shaftPos + new Vector3(0.0f, 0.38f, 0.0f), 0.055f, 0.03f, 8, iron, railSilver);

        // Glowing mine lantern hung under the headframe
        HexMeshBuilder.AddBox(emissive, shaftPos + new Vector3(0.09f, 0.16f, 0.07f), new Vector3(0.036f, 0.045f, 0.036f), lanternGlow, lanternGlow);

        // Steel rail tracks & tiny ore-filled mine cart
        Vector3 cartBase = pos + new Vector3(0.14f * flip, 0.0f, 0.14f);
        HexMeshBuilder.AddRibbonSegment(shaded, shaftPos + new Vector3(-0.03f, 0.018f, 0.04f), cartBase + new Vector3(0.10f * flip, 0.018f, 0.06f), 0.012f, 0.010f, railSilver, iron);
        HexMeshBuilder.AddRibbonSegment(shaded, shaftPos + new Vector3(0.03f, 0.018f, 0.04f), cartBase + new Vector3(0.16f * flip, 0.018f, 0.02f), 0.012f, 0.010f, railSilver, iron);

        HexMeshBuilder.AddBox(shaded, cartBase + new Vector3(0.0f, 0.065f, 0.0f), new Vector3(0.13f, 0.08f, 0.09f), iron, railSilver);
        SurfaceTool oreSurf = depositFlavor is ResourceDepositFlavor.Gold or ResourceDepositFlavor.Gems or ResourceDepositFlavor.Uranium
            ? emissive
            : shaded;
        HexMeshBuilder.AddCone(oreSurf, cartBase + new Vector3(0.0f, 0.10f, 0.0f), 0.055f, 0.06f, 5, oreColor);

        // Side ore pile
        Vector3 pilePos = pos + new Vector3(0.24f * flip, 0.0f, -0.10f);
        HexMeshBuilder.AddCone(shaded, pilePos, 0.11f, 0.10f, 6, iron);
        HexMeshBuilder.AddBox(oreSurf, pilePos + new Vector3(0.0f, 0.07f, 0.02f), new Vector3(0.055f, 0.050f, 0.055f), oreColor, oreColor);
    }

    private static void AddFarmImprovement(SurfaceTool shaded, Vector3 pos, uint hash)
    {
        Color soilDark = Color.FromHtml("#78350F");
        Color cropGreen = Color.FromHtml("#4D9B24");
        Color cropGold = Color.FromHtml("#FACC15");
        Color barnRed = Color.FromHtml("#DC2626");
        Color barnShade = Color.FromHtml("#991B1B");
        Color trimWhite = Color.FromHtml("#F8FAFC");
        Color roofSlate = Color.FromHtml("#475569");
        Color siloMetal = Color.FromHtml("#CBD5E1");

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        // Neat golden-green plowed crop rows
        for (int r = -2; r <= 1; r++)
        {
            float rz = r * 0.105f;
            Vector3 rowPos = pos + new Vector3(-0.12f * flip, 0.0f, rz + 0.05f);
            HexMeshBuilder.AddBox(shaded, rowPos + new Vector3(0.0f, 0.020f, 0.0f), new Vector3(0.42f, 0.025f, 0.060f), soilDark, soilDark);
            Color topCrop = (r & 1) == 0 ? cropGold : cropGreen;
            HexMeshBuilder.AddBox(shaded, rowPos + new Vector3(0.0f, 0.042f, 0.0f), new Vector3(0.40f, 0.028f, 0.045f), topCrop, cropGreen);
        }

        // Tiny red barn with white trim & pitched roof
        Vector3 barnPos = pos + new Vector3(0.24f * flip, 0.0f, -0.14f);
        HexMeshBuilder.AddBox(shaded, barnPos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.20f, 0.16f, 0.16f), barnRed, barnShade);
        HexMeshBuilder.AddBox(shaded, barnPos + new Vector3(0.0f, 0.07f, 0.082f), new Vector3(0.08f, 0.11f, 0.015f), trimWhite, trimWhite);
        HexMeshBuilder.AddPrism(shaded, barnPos + new Vector3(0.0f, 0.17f, 0.0f), 0.135f, 0.09f, 4, roofSlate, barnShade);

        // Mini grain silo beside the barn
        Vector3 siloPos = barnPos + new Vector3(0.14f * flip, 0.0f, 0.04f);
        HexMeshBuilder.AddPrism(shaded, siloPos + new Vector3(0.0f, 0.01f, 0.0f), 0.055f, 0.21f, 8, siloMetal, roofSlate);
        HexMeshBuilder.AddCone(shaded, siloPos + new Vector3(0.0f, 0.22f, 0.0f), 0.060f, 0.06f, 8, trimWhite);
    }

    private static void AddPlantationImprovement(
        SurfaceTool shaded,
        Vector3 pos,
        ResourceDepositFlavor? depositFlavor,
        uint hash)
    {
        Color wood = Color.FromHtml("#78350F");
        Color leafBright = Color.FromHtml("#3AC24B");
        Color leafDeep = Color.FromHtml("#1F8A2E");
        Color shedWall = Color.FromHtml("#E7D6B5");
        Color shedRoof = Color.FromHtml("#B45309");

        bool isVineyard = depositFlavor == ResourceDepositFlavor.Grapes;
        Color fruitColor = depositFlavor switch
        {
            ResourceDepositFlavor.Grapes => Color.FromHtml("#7E22CE"),
            ResourceDepositFlavor.Bananas => Color.FromHtml("#FDE047"),
            ResourceDepositFlavor.Dates => Color.FromHtml("#D97706"),
            ResourceDepositFlavor.Spices => Color.FromHtml("#EF4444"),
            _ => Color.FromHtml("#84CC16"),
        };

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        if (isVineyard)
        {
            // Tidy vineyard trellises with purple grape clusters
            for (int r = -1; r <= 1; r++)
            {
                float rz = r * 0.14f;
                Vector3 rowCenter = pos + new Vector3(-0.06f * flip, 0.0f, rz);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(-0.19f, 0.08f, 0.0f), new Vector3(0.025f, 0.16f, 0.025f), wood, wood);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.0f, 0.08f, 0.0f), new Vector3(0.025f, 0.16f, 0.025f), wood, wood);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.19f, 0.08f, 0.0f), new Vector3(0.025f, 0.16f, 0.025f), wood, wood);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.42f, 0.065f, 0.075f), leafBright, leafDeep);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(-0.10f, 0.09f, 0.02f), new Vector3(0.048f, 0.058f, 0.048f), fruitColor, fruitColor);
                HexMeshBuilder.AddBox(shaded, rowCenter + new Vector3(0.10f, 0.09f, 0.02f), new Vector3(0.048f, 0.058f, 0.048f), fruitColor, fruitColor);
            }
        }
        else
        {
            // Neat orchard rows with leafy canopies & colorful harvest fruit
            for (int r = -1; r <= 1; r += 2)
            {
                for (int c = -1; c <= 1; c++)
                {
                    Vector3 treePos = pos + new Vector3((c * 0.16f) - (0.06f * flip), 0.0f, r * 0.13f);
                    HexMeshBuilder.AddPrism(shaded, treePos, 0.026f, 0.10f, 5, wood, wood);
                    HexMeshBuilder.AddFacetedCloudSphere(shaded, treePos + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.09f, 0.075f, 0.09f), 1, leafBright, leafDeep);
                    HexMeshBuilder.AddBox(shaded, treePos + new Vector3(0.03f, 0.12f, 0.05f), new Vector3(0.036f, 0.036f, 0.036f), fruitColor, fruitColor);
                }
            }
        }

        // Small plantation packing shed & harvest crate
        Vector3 shedPos = pos + new Vector3(0.28f * flip, 0.0f, 0.16f);
        HexMeshBuilder.AddBox(shaded, shedPos + new Vector3(0.0f, 0.065f, 0.0f), new Vector3(0.14f, 0.12f, 0.12f), shedWall, wood);
        HexMeshBuilder.AddCone(shaded, shedPos + new Vector3(0.0f, 0.12f, 0.0f), 0.11f, 0.075f, 4, shedRoof);
    }

    private static void AddOilWellImprovement(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        Color padSlate = Color.FromHtml("#64748B");
        Color steelDark = Color.FromHtml("#334155");
        Color beamAmber = Color.FromHtml("#F59E0B");
        Color tankSilver = Color.FromHtml("#CBD5E1");
        Color oilBlack = Color.FromHtml("#0F172A");
        Color beaconCyan = Color.FromHtml("#22D3EE");

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;

        // Concrete well pad & oil sump
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.0f, 0.005f, 0.0f), 0.28f, 0.025f, 6, padSlate, steelDark);
        HexMeshBuilder.AddFlatDisc(shaded, pos + new Vector3(-0.12f * flip, 0.0f, 0.06f), 0.11f, pos.Y + 0.032f, 8, oilBlack);

        // Steel A-frame Samson post + nodding pumpjack walking beam
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.02f * flip, 0.13f, -0.03f), new Vector3(0.05f, 0.22f, 0.05f), steelDark, padSlate);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.02f * flip, 0.13f, 0.03f), new Vector3(0.05f, 0.22f, 0.05f), steelDark, padSlate);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.02f * flip, 0.25f, 0.0f), new Vector3(0.32f, 0.045f, 0.065f), beamAmber, steelDark);
        // Horsehead & pump rod dipping into wellhead
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.14f * flip, 0.22f, 0.0f), new Vector3(0.06f, 0.11f, 0.075f), beamAmber, steelDark);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.14f * flip, 0.11f, 0.0f), new Vector3(0.022f, 0.18f, 0.022f), tankSilver, steelDark);
        // Counterweight block
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.16f * flip, 0.18f, 0.0f), new Vector3(0.09f, 0.10f, 0.09f), steelDark, beamAmber);

        // Storage tank + glowing status beacon
        Vector3 tankPos = pos + new Vector3(0.22f * flip, 0.0f, -0.14f);
        HexMeshBuilder.AddPrism(shaded, tankPos + new Vector3(0.0f, 0.02f, 0.0f), 0.085f, 0.15f, 8, tankSilver, padSlate);
        HexMeshBuilder.AddBox(emissive, tankPos + new Vector3(0.0f, 0.19f, 0.0f), new Vector3(0.04f, 0.04f, 0.04f), beaconCyan, beaconCyan);
    }

    private static void AddFishingBoatsImprovement(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, uint hash)
    {
        Color hullWood = Color.FromHtml("#92400E");
        Color hullDark = Color.FromHtml("#5C2D12");
        Color cabinWhite = Color.FromHtml("#F8FAFC");
        Color trimCyan = Color.FromHtml("#22D3EE");
        Color netAmber = Color.FromHtml("#F59E0B");
        Color buoyRed = Color.FromHtml("#EF4444");
        Color lanternGold = Color.FromHtml("#FDE047");
        Color wakeWhite = Color.FromHtml("#E0F2FE");

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        Vector3 boatPos = pos + new Vector3(-0.08f * flip, 0.0f, -0.04f);

        // Foam wake ring under boat
        HexMeshBuilder.AddFlatRing(emissive, boatPos, 0.16f, 0.22f, boatPos.Y + 0.018f, 12, wakeWhite with { A = 0.70f });

        // Cute miniature wooden fishing boat + white wheelhouse + cyan trim + mast + amber nets
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.0f, 0.048f, 0.0f), new Vector3(0.30f, 0.065f, 0.13f), hullWood, hullDark);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.16f * flip, 0.056f, 0.0f), new Vector3(0.08f, 0.055f, 0.07f), hullWood, hullDark);
        HexMeshBuilder.AddBox(emissive, boatPos + new Vector3(0.0f, 0.082f, 0.0f), new Vector3(0.28f, 0.016f, 0.136f), trimCyan, trimCyan);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(-0.04f * flip, 0.135f, 0.0f), new Vector3(0.11f, 0.095f, 0.09f), cabinWhite, trimCyan);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.08f * flip, 0.105f, 0.0f), new Vector3(0.075f, 0.045f, 0.075f), netAmber, hullWood);
        HexMeshBuilder.AddBox(shaded, boatPos + new Vector3(0.04f * flip, 0.20f, 0.0f), new Vector3(0.022f, 0.18f, 0.022f), hullWood, hullDark);

        // Bobbing red & white navigation buoy with glowing beacon
        Vector3 buoyPos = pos + new Vector3(0.26f * flip, 0.0f, 0.18f);
        HexMeshBuilder.AddPrism(shaded, buoyPos + new Vector3(0.0f, 0.01f, 0.0f), 0.060f, 0.085f, 6, buoyRed, cabinWhite);
        HexMeshBuilder.AddCone(shaded, buoyPos + new Vector3(0.0f, 0.095f, 0.0f), 0.040f, 0.07f, 6, cabinWhite);
        HexMeshBuilder.AddBox(emissive, buoyPos + new Vector3(0.0f, 0.175f, 0.0f), new Vector3(0.036f, 0.036f, 0.036f), lanternGold, lanternGold);
    }

}
