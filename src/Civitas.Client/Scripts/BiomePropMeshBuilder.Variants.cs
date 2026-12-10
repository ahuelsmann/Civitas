using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static void AddGrasslandVariantProps(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant)
    {
        if (leaveCenterClear && variant.Index == 0)
        {
            return;
        }

        uint h = unchecked((uint)(seed ^ (variant.Index * 7919)));
        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        Color grassBright = Color.FromHtml("#6E8F4E");
        Color grassDeep = Color.FromHtml("#4E6B3C");
        Color clover = Color.FromHtml("#5C7A46");
        Color daisy = Color.FromHtml("#C4C0B0");
        Color buttercup = Color.FromHtml("#BD9E4E");
        Color stone = Color.FromHtml("#7D8186");

        switch (variant.Index & 3)
        {
            case 1:
                // Rolling pasture with meadow wildflowers
                for (int i = 0; i < (leaveCenterClear ? 2 : 4); i++)
                {
                    uint s = NextHash(h ^ ((uint)i * 2654435761u));
                    float angle = ((s & 0xFF) / 255.0f) * MathF.Tau;
                    float dist = leaveCenterClear ? 0.48f : 0.22f + (((s >> 8) & 0x1F) / 31.0f * 0.34f);
                    Vector3 p = tileTop + new Vector3(MathF.Cos(angle) * dist, 0.0f, MathF.Sin(angle) * dist);
                    HexMeshBuilder.AddCone(shaded, p, 0.035f, 0.055f, 5, grassDeep);
                    Color blossom = (i & 1) == 0 ? buttercup : daisy;
                    HexMeshBuilder.AddBox(shaded, p + new Vector3(0.0f, 0.058f, 0.0f), new Vector3(0.042f, 0.022f, 0.042f), blossom, blossom);
                }
                break;

            case 2:
                // Clover glade with mossy boulder & bush cluster
                Vector3 rockPos = tileTop + new Vector3((leaveCenterClear ? 0.46f : -0.26f) * flip, 0.0f, 0.24f);
                HexMeshBuilder.AddPrism(shaded, rockPos, 0.085f, 0.055f, 5, stone, grassDeep);
                HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3((leaveCenterClear ? -0.44f : 0.24f) * flip, 0.03f, -0.22f), new Vector3(0.11f, 0.07f, 0.11f), 1, clover, grassDeep);
                break;

            case 3:
                // Sunlit turf with scattered shrubs & daisies
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.36f * flip, 0.0f, -0.20f), 0.08f, 0.09f, 5, grassBright);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.38f * flip, 0.0f, 0.18f), 0.07f, 0.08f, 5, grassDeep);
                if (!leaveCenterClear)
                {
                    HexMeshBuilder.AddBox(shaded, tileTop + new Vector3(-0.14f * flip, 0.045f, 0.22f), new Vector3(0.045f, 0.022f, 0.045f), daisy, daisy);
                }
                break;

            default:
                // Standard: subtle dual grass tufts
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.28f * flip, 0.0f, 0.20f), 0.06f, 0.07f, 5, grassBright);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.30f * flip, 0.0f, -0.18f), 0.05f, 0.06f, 5, grassDeep);
                break;
        }
    }

    private static void AddPlainsVariantWildflowers(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant)
    {
        uint h = unchecked((uint)(seed ^ (variant.Index * 7919)));
        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        int variantSlot = variant.Index & 3;

        if (variantSlot == 3)
        {
            // Amber savanna with flat-topped acacia shrub & dry grass tufts
            Color bark = Color.FromHtml("#6B4B32");
            Color savannaLeaf = Color.FromHtml("#6D8247");
            Color dryGrass = Color.FromHtml("#B89E5C");
            Vector3 shrubPos = tileTop + new Vector3((leaveCenterClear ? 0.44f : -0.14f) * flip, 0.0f, -0.12f);
            HexMeshBuilder.AddTaperedFrustum(shaded, shrubPos, 0.030f, 0.018f, 0.14f, 5, bark, bark);
            HexMeshBuilder.AddTaperedFrustum(shaded, shrubPos + new Vector3(0.0f, 0.14f, 0.0f), 0.18f, 0.15f, 0.045f, 7, savannaLeaf, Color.FromHtml("#586C39"));
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.34f * flip, 0.0f, 0.24f), 0.065f, 0.09f, 5, dryGrass);
            return;
        }

        Color stemGreen = variantSlot == 1 ? Color.FromHtml("#788644") : Color.FromHtml("#587542");
        Color[] petalColors = variantSlot switch
        {
            1 => [Color.FromHtml("#BFA14D"), Color.FromHtml("#B38246"), Color.FromHtml("#C4AE5E")],
            2 => [Color.FromHtml("#957AA3"), Color.FromHtml("#AD788B"), Color.FromHtml("#C2BEB2")],
            _ => [Color.FromHtml("#C2A858"), Color.FromHtml("#C2BEB2"), Color.FromHtml("#AD788B"), Color.FromHtml("#957AA3")],
        };

        int count = leaveCenterClear ? 4 : (variantSlot == 2 ? 9 : 7);
        for (int i = 0; i < count; i++)
        {
            uint s = NextHash(h ^ ((uint)i * 747796405u));
            float angle = ((s & 0xFF) / 255.0f) * MathF.Tau;
            float dist = leaveCenterClear
                ? 0.44f + (((s >> 8) & 0x3F) / 63.0f * 0.22f)
                : 0.14f + (((s >> 8) & 0x3F) / 63.0f * 0.52f);
            Vector3 p = tileTop + new Vector3(MathF.Cos(angle) * dist, 0.0f, MathF.Sin(angle) * dist);
            Color blossom = petalColors[(s >> 16) % (uint)petalColors.Length];

            HexMeshBuilder.AddCone(shaded, p, 0.045f, 0.065f, 5, stemGreen);
            HexMeshBuilder.AddBox(shaded, p + new Vector3(0.0f, 0.072f, 0.0f), new Vector3(0.055f, 0.030f, 0.055f), blossom, blossom);
        }
    }

    private static void AddDesertVariantAccents(
        SurfaceTool shaded,
        Vector3 tileTop,
        int seed,
        bool leaveCenterClear,
        TerrainVariant variant,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        uint h = unchecked((uint)(seed ^ (variant.Index * 7919)));
        float sign = (h & 1) == 0 ? 1.0f : -1.0f;
        bool isMartian = bodyKind == PlanetBodyKind.DesertWorld;
        bool isMoon = bodyKind == PlanetBodyKind.Moon;
        if (isMoon)
        {
            Color rimLight = Color.FromHtml("#B4BBC4");
            Color regolith = Color.FromHtml("#9CA3AF");
            Color basalt = Color.FromHtml("#4B5563");
            switch (variant.Index % 5)
            {
                case 1:
                    // Lunar crater cluster: stepped rim boulder & pale ejecta rocks
                    Vector3 crag = tileTop + new Vector3((leaveCenterClear ? -0.42f : -0.12f) * sign, 0.0f, -0.10f);
                    HexMeshBuilder.AddPrism(shaded, crag, 0.20f, 0.08f, 7, rimLight, regolith);
                    HexMeshBuilder.AddPrism(shaded, crag + new Vector3(0.16f * sign, 0.0f, 0.14f), 0.11f, 0.06f, 6, regolith, basalt);
                    break;
                case 2:
                    // Basalt maria ridge + dark scree
                    AddSandDuneRidge(shaded, tileTop + new Vector3((leaveCenterClear ? 0.36f : 0.0f) * sign, -0.01f, 0.12f), 0.28f, 0.13f, 0.09f, 0.25f * sign, regolith, basalt);
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.34f * sign, 0.0f, -0.18f), 0.09f, 0.06f, 5, basalt, basalt);
                    break;
                case 3:
                    // Impact ring terrace
                    Vector3 mesa = tileTop + new Vector3((leaveCenterClear ? -0.42f : -0.10f) * sign, 0.0f, 0.06f);
                    HexMeshBuilder.AddPrism(shaded, mesa, 0.22f, 0.11f, 6, rimLight, basalt);
                    HexMeshBuilder.AddPrism(shaded, mesa + new Vector3(0.03f * sign, 0.11f, -0.02f), 0.13f, 0.07f, 5, rimLight, regolith);
                    break;
                case 4:
                    HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.24f * sign, 0.0f, -0.12f), 0.14f, 0.16f, 5, regolith);
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.28f * sign, 0.0f, 0.18f), 0.10f, 0.07f, 5, rimLight, basalt);
                    break;
                default:
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.32f * sign, 0.0f, -0.18f), 0.12f, 0.08f, 6, rimLight, regolith);
                    HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.32f * sign, 0.0f, 0.20f), 0.10f, 0.12f, 5, basalt);
                    break;
            }

            return;
        }

        Color sandStone = isMartian ? Color.FromHtml("#A65B3F") : Color.FromHtml("#B89C70");
        Color sandStoneShade = isMartian ? Color.FromHtml("#783E2B") : Color.FromHtml("#927A54");
        Color redRock = isMartian ? Color.FromHtml("#8A4530") : Color.FromHtml("#9E5E42");
        Color redRockDark = isMartian ? Color.FromHtml("#5C2D20") : Color.FromHtml("#75422E");
        Color cactusGreen = Color.FromHtml("#527545");
        Color cactusDark = Color.FromHtml("#3E5B36");
        Color dryScrub = isMartian ? Color.FromHtml("#8C503A") : Color.FromHtml("#868254");

        if (isMartian)
        {
            switch (variant.Index % 5)
            {
                case 1:
                    Vector3 spirePos = tileTop + new Vector3((leaveCenterClear ? -0.44f : -0.14f) * sign, 0.0f, -0.10f);
                    HexMeshBuilder.AddCone(shaded, spirePos, 0.16f, 0.30f, 5, redRock);
                    HexMeshBuilder.AddCone(shaded, spirePos + new Vector3(0.16f * sign, 0.0f, 0.14f), 0.10f, 0.19f, 5, sandStone);
                    break;
                case 2:
                    AddSandDuneRidge(shaded, tileTop + new Vector3((leaveCenterClear ? 0.36f : 0.0f) * sign, -0.01f, 0.14f), 0.28f, 0.13f, 0.10f, 0.25f * sign, Color.FromHtml("#B86E48"), Color.FromHtml("#85442A"));
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.34f * sign, 0.0f, -0.18f), 0.09f, 0.06f, 5, redRockDark, sandStoneShade);
                    break;
                case 3:
                    Vector3 mesaPos = tileTop + new Vector3((leaveCenterClear ? -0.42f : -0.10f) * sign, 0.0f, 0.06f);
                    HexMeshBuilder.AddPrism(shaded, mesaPos, 0.22f, 0.14f, 6, redRock, redRockDark);
                    HexMeshBuilder.AddPrism(shaded, mesaPos + new Vector3(0.03f * sign, 0.14f, -0.02f), 0.13f, 0.08f, 5, sandStone, redRockDark);
                    break;
                case 4:
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.22f * sign, 0.0f, -0.12f), 0.14f, 0.09f, 6, redRockDark, sandStoneShade);
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.28f * sign, 0.0f, 0.18f), 0.10f, 0.07f, 5, sandStone, redRockDark);
                    break;
                default:
                    HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.34f * sign, 0.0f, -0.20f), 0.11f, 0.08f, 5, sandStone, sandStoneShade);
                    HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.32f * sign, 0.0f, 0.22f), 0.10f, 0.14f, 5, redRock);
                    break;
            }

            return;
        }

        switch (variant.Index & 3)
        {
            case 1:
                // Rock spires outcroppings
                Vector3 spirePos = tileTop + new Vector3((leaveCenterClear ? -0.44f : -0.14f) * sign, 0.0f, -0.10f);
                HexMeshBuilder.AddCone(shaded, spirePos, 0.15f, 0.34f, 5, redRock);
                HexMeshBuilder.AddCone(shaded, spirePos + new Vector3(0.16f * sign, 0.0f, 0.14f), 0.11f, 0.22f, 5, sandStone);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.36f * sign, 0.0f, -0.22f), 0.09f, 0.16f, 5, sandStoneShade);
                break;

            case 2:
                // Windswept basin with low sand ridge & desert scrub
                AddSandDuneRidge(shaded, tileTop + new Vector3((leaveCenterClear ? 0.36f : 0.0f) * sign, -0.01f, 0.18f), 0.28f, 0.13f, 0.09f, 0.25f * sign, Color.FromHtml("#C5B088"), Color.FromHtml("#A68F68"));
                HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(-0.34f * sign, 0.03f, -0.18f), new Vector3(0.09f, 0.06f, 0.09f), 1, dryScrub, sandStoneShade);
                break;

            case 3:
                // Red sandstone mesa slab + twin cacti
                Vector3 mesaPos = tileTop + new Vector3((leaveCenterClear ? -0.42f : -0.10f) * sign, 0.0f, 0.06f);
                HexMeshBuilder.AddPrism(shaded, mesaPos, 0.22f, 0.13f, 6, redRock, redRockDark);
                HexMeshBuilder.AddPrism(shaded, mesaPos + new Vector3(0.03f * sign, 0.13f, -0.02f), 0.13f, 0.08f, 5, redRock, redRockDark);
                Vector3 cactPos = tileTop + new Vector3((leaveCenterClear ? 0.44f : 0.28f) * sign, 0.0f, -0.20f);
                HexMeshBuilder.AddPrism(shaded, cactPos, 0.035f, 0.17f, 6, cactusGreen, cactusDark);
                break;

            default:
                Vector3 rockPos = tileTop + new Vector3(-0.36f * sign, 0.0f, -0.22f);
                HexMeshBuilder.AddPrism(shaded, rockPos, 0.11f, 0.08f, 5, sandStone, sandStoneShade);
                Vector3 cactusPos = tileTop + new Vector3((leaveCenterClear ? 0.45f : 0.26f) * sign, 0.0f, 0.24f);
                HexMeshBuilder.AddPrism(shaded, cactusPos, 0.036f, 0.18f, 6, cactusGreen, cactusDark);
                HexMeshBuilder.AddBox(shaded, cactusPos + new Vector3(0.055f, 0.11f, 0.0f), new Vector3(0.06f, 0.025f, 0.025f), cactusGreen, cactusDark);
                HexMeshBuilder.AddPrism(shaded, cactusPos + new Vector3(0.075f, 0.11f, 0.0f), 0.020f, 0.07f, 5, cactusGreen, cactusDark);
                break;
        }
    }

    private static void AddDesertDunesVariant(
        SurfaceTool shaded,
        Vector3 tileTop,
        int seed,
        bool leaveCenterClear,
        TerrainVariant variant,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        uint h = unchecked((uint)(seed ^ (variant.Index * 7919)));
        int variantSlot = variant.Index & 3;
        bool isMartian = bodyKind == PlanetBodyKind.DesertWorld;
        bool isMoon = bodyKind == PlanetBodyKind.Moon;
        Color sunlitSand = isMoon
            ? Color.FromHtml("#9CA3AF")
            : isMartian
                ? (variantSlot == 3 ? Color.FromHtml("#BE724C") : Color.FromHtml("#B46845"))
                : (variantSlot == 3 ? Color.FromHtml("#C5B088") : Color.FromHtml("#C2AC84"));
        Color shadowSand = isMoon
            ? Color.FromHtml("#4B5563")
            : isMartian
                ? (variantSlot == 2 ? Color.FromHtml("#7E3E26") : Color.FromHtml("#8E482D"))
                : (variantSlot == 2 ? Color.FromHtml("#9F8962") : Color.FromHtml("#AC956D"));
        float yaw = ((h & 0x3F) / 63.0f - 0.5f) * 0.70f;

        if (leaveCenterClear)
        {
            AddSandDuneRidge(shaded, tileTop + new Vector3(-0.42f, -0.01f, -0.28f), 0.30f, 0.13f, 0.15f, yaw, sunlitSand, shadowSand);
            AddSandDuneRidge(shaded, tileTop + new Vector3(0.42f, -0.01f, 0.28f), 0.30f, 0.13f, 0.15f, yaw + (variantSlot == 3 ? 0.8f : 0.0f), sunlitSand, shadowSand);
            return;
        }

        switch (variantSlot)
        {
            case 1:
                // Three staggered sweeping sand ridges
                AddSandDuneRidge(shaded, tileTop + new Vector3(-0.24f, -0.01f, -0.26f), 0.38f, 0.14f, 0.16f, yaw, sunlitSand, shadowSand);
                AddSandDuneRidge(shaded, tileTop + new Vector3(0.04f, -0.01f, 0.02f), 0.44f, 0.16f, 0.19f, yaw + 0.14f, sunlitSand, shadowSand);
                AddSandDuneRidge(shaded, tileTop + new Vector3(0.24f, -0.01f, 0.28f), 0.36f, 0.14f, 0.14f, yaw + 0.24f, sunlitSand, shadowSand);
                break;

            case 2:
                // Broad towering slipface dune + flank boulder
                AddSandDuneRidge(shaded, tileTop + new Vector3(0.02f, -0.01f, 0.0f), 0.58f, 0.25f, 0.26f, yaw - 0.22f, sunlitSand, shadowSand);
                Color flankBoulder = isMoon ? Color.FromHtml("#B4BBC4") : isMartian ? Color.FromHtml("#A85232") : Color.FromHtml("#C48F45");
                HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.38f, 0.0f, 0.26f), 0.10f, 0.08f, 5, flankBoulder, shadowSand);
                break;

            case 3:
                // Star dunes: crossing intersecting ridges
                AddSandDuneRidge(shaded, tileTop, 0.52f, 0.17f, 0.22f, yaw, sunlitSand, shadowSand);
                AddSandDuneRidge(shaded, tileTop, 0.46f, 0.16f, 0.20f, yaw + 1.15f, sunlitSand, shadowSand);
                break;

            default:
                AddSandDuneRidge(shaded, tileTop + new Vector3(-0.08f, -0.01f, -0.14f), 0.52f, 0.20f, 0.22f, yaw, sunlitSand, shadowSand);
                AddSandDuneRidge(shaded, tileTop + new Vector3(0.16f, -0.01f, 0.24f), 0.42f, 0.16f, 0.16f, yaw + 0.18f, sunlitSand, shadowSand);
                break;
        }
    }

    private static void AddOasisVariantPalms(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant)
    {
        uint h = unchecked((uint)(seed ^ (variant.Index * 7919)));
        int variantSlot = variant.Index & 3;
        Color poolDeep = Color.FromHtml("#2A6D75");
        Color poolGlow = Color.FromHtml("#4D9BA2");
        Color rimGrass = Color.FromHtml("#647E49");
        Color stoneRim = Color.FromHtml("#9D8E70");

        Vector3 poolCenter = leaveCenterClear ? tileTop + new Vector3(-0.32f, 0.0f, 0.24f) : tileTop + new Vector3(-0.04f, 0.0f, 0.04f);
        float poolRadius = leaveCenterClear ? 0.22f : (variantSlot == 2 ? 0.38f : 0.30f);
        HexMeshBuilder.AddFlatDisc(shaded, poolCenter, poolRadius * 1.24f, tileTop.Y + 0.010f, 10, rimGrass);
        HexMeshBuilder.AddFlatDisc(shaded, poolCenter, poolRadius, tileTop.Y + 0.016f, 10, poolDeep);
        HexMeshBuilder.AddFlatRing(emissive, poolCenter, poolRadius * 0.72f, poolRadius * 0.94f, tileTop.Y + 0.018f, 10, poolGlow with { A = 0.28f });
        HexMeshBuilder.AddBox(shaded, poolCenter + new Vector3(poolRadius * 0.95f, 0.03f, -poolRadius * 0.35f), new Vector3(0.10f, 0.06f, 0.09f), stoneRim, stoneRim);

        float flip = (h & 1) == 0 ? 1.0f : -1.0f;
        switch (variantSlot)
        {
            case 1:
                // Twin-palm well with outward curving trunks
                AddPalmTree(shaded, poolCenter + new Vector3(-poolRadius * 0.85f * flip, 0.0f, -poolRadius * 0.45f), height: 0.40f, leanX: -0.14f * flip, leanZ: -0.06f, seed + 5);
                AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.85f * flip, 0.0f, poolRadius * 0.45f), height: 0.38f, leanX: 0.14f * flip, leanZ: 0.06f, seed + 29);
                break;

            case 2:
                // Shaded lagoon with 3 lush palms + extra rim rock
                AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.72f * flip, 0.0f, -poolRadius * 0.68f), height: 0.45f, leanX: -0.09f * flip, leanZ: 0.08f, seed);
                AddPalmTree(shaded, poolCenter + new Vector3(-poolRadius * 0.82f * flip, 0.0f, poolRadius * 0.50f), height: 0.36f, leanX: 0.08f * flip, leanZ: -0.06f, seed + 17);
                AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.50f * flip, 0.0f, poolRadius * 0.78f), height: 0.31f, leanX: -0.06f * flip, leanZ: -0.08f, seed + 43);
                break;

            case 3:
                // Caravan oasis: 1 towering palm + sandstone shelter rock
                AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.70f * flip, 0.0f, -poolRadius * 0.65f), height: 0.50f, leanX: -0.11f * flip, leanZ: 0.09f, seed + 7);
                HexMeshBuilder.AddPrism(shaded, poolCenter + new Vector3(-poolRadius * 0.90f * flip, 0.0f, -poolRadius * 0.40f), 0.12f, 0.14f, 5, Color.FromHtml("#C48F45"), stoneRim);
                break;

            default:
                AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.75f * flip, 0.0f, -poolRadius * 0.70f), height: 0.42f, leanX: -0.10f * flip, leanZ: 0.08f, seed);
                AddPalmTree(shaded, poolCenter + new Vector3(-poolRadius * 0.85f * flip, 0.0f, poolRadius * 0.52f), height: 0.34f, leanX: 0.08f * flip, leanZ: -0.06f, seed + 17);
                if (!leaveCenterClear)
                {
                    AddPalmTree(shaded, poolCenter + new Vector3(poolRadius * 0.55f * flip, 0.0f, poolRadius * 0.78f), height: 0.30f, leanX: -0.05f * flip, leanZ: -0.07f, seed + 43);
                }
                break;
        }
    }

    private static void AddGlacierVariantSpires(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed, TerrainVariant variant, bool omitBaseSlab = false)
    {
        Color iceLight = Color.FromHtml("#AFC0C6");
        Color iceMid = Color.FromHtml("#83A6B8");
        Color iceDeep = Color.FromHtml("#4B788E");
        Color iceShelf = Color.FromHtml("#9AB5C4");
        Color iceGlow = Color.FromHtml("#5D98AD");

        if (!omitBaseSlab)
        {
            HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.0f, -0.02f, 0.0f), 0.72f, 0.09f, 6, iceShelf, iceMid);
        }
        float flip = ((seed ^ (variant.Index * 7919)) & 1) == 0 ? 1.0f : -1.0f;

        switch (variant.Index & 3)
        {
            case 1:
                // Crevasse shelf: two opposing tabular ridges flanking a glowing sapphire rift
                HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.30f * flip, 0.04f, -0.14f), 0.32f, 0.28f, 5, iceLight, iceMid);
                HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.32f * flip, 0.04f, 0.16f), 0.28f, 0.22f, 5, iceShelf, iceDeep);
                HexMeshBuilder.AddRibbonSegment(emissive, tileTop + new Vector3(-0.28f * flip, 0.06f, 0.28f), tileTop + new Vector3(0.28f * flip, 0.06f, -0.28f), 0.06f, 0.02f, iceGlow, iceDeep);
                break;

            case 2:
                // Sapphire serac: towering crystalline central pillar + 2 sharp side shards
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.0f, 0.05f, 0.0f), 0.36f, 0.88f, 5, iceDeep);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.34f * flip, 0.04f, 0.20f), 0.22f, 0.44f, 4, iceLight);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.36f * flip, 0.04f, -0.18f), 0.20f, 0.38f, 4, iceMid);
                HexMeshBuilder.AddFlatRing(emissive, tileTop, 0.32f, 0.44f, tileTop.Y + 0.016f, 6, iceGlow with { A = 0.45f });
                break;

            case 3:
                // Broad stepped glacial shelf
                HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.0f, 0.04f, 0.0f), 0.50f, 0.18f, 6, iceLight, iceMid);
                HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(-0.08f * flip, 0.22f, -0.06f), 0.30f, 0.16f, 5, iceShelf, iceDeep);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.18f * flip, 0.20f, 0.12f), 0.20f, 0.28f, 4, iceLight);
                break;

            default:
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.10f * flip, 0.04f, -0.06f), 0.44f, 0.72f, 5, iceMid);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.28f * flip, 0.04f, 0.18f), 0.32f, 0.50f, 5, iceLight);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.34f * flip, 0.03f, 0.24f), 0.26f, 0.38f, 4, iceDeep);
                HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.36f * flip, 0.03f, -0.26f), 0.22f, 0.30f, 4, iceLight);
                HexMeshBuilder.AddFlatRing(emissive, tileTop, 0.36f, 0.48f, tileTop.Y + 0.016f, 6, iceGlow with { A = 0.38f });
                break;
        }
    }

    private static void AddVolcanoVariantCrater(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed, TerrainVariant variant)
    {
        int variantSlot = variant.Index & 3;
        if (variantSlot == 0)
        {
            AddVolcanoCrater(shaded, emissive, tileTop, seed ^ (variant.Index * 7919));
            return;
        }

        Color basaltDark = Color.FromHtml("#3C3533");
        Color basaltWarm = Color.FromHtml("#574D49");
        Color obsidian = Color.FromHtml("#2E292A");
        Color lavaCore = Color.FromHtml("#D9561C");
        Color lavaBright = Color.FromHtml("#E09428");
        float drift = ((seed ^ (variant.Index * 7919)) & 1) == 0 ? 1.0f : -1.0f;

        HexMeshBuilder.AddPrism(shaded, tileTop + new Vector3(0.0f, -0.02f, 0.0f), 0.76f, 0.08f, 7, basaltWarm, basaltDark);

        if (variantSlot == 1)
        {
            // Twin-vent cone: primary cone + smaller parasitic smoking crater
            AddVolcanoConeBody(shaded, emissive, tileTop + new Vector3(-0.14f * drift, 0.0f, -0.08f), baseR: 0.48f, rimR: 0.18f, craterH: 0.62f, basaltDark, basaltWarm, lavaCore, lavaBright);
            AddVolcanoConeBody(shaded, emissive, tileTop + new Vector3(0.32f * drift, 0.0f, 0.22f), baseR: 0.28f, rimR: 0.11f, craterH: 0.36f, basaltWarm, basaltDark, lavaCore, lavaBright);
        }
        else if (variantSlot == 2)
        {
            // Broad basalt shield volcano with wide molten lava lake
            AddVolcanoConeBody(shaded, emissive, tileTop, baseR: 0.68f, rimR: 0.34f, craterH: 0.42f, basaltDark, basaltWarm, lavaCore, lavaBright);
        }
        else
        {
            // Steep jagged obsidian spire + glowing fissure
            AddVolcanoConeBody(shaded, emissive, tileTop + new Vector3(0.04f * drift, 0.0f, 0.0f), baseR: 0.46f, rimR: 0.14f, craterH: 0.80f, obsidian, basaltDark, lavaCore, lavaBright);
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.34f * drift, 0.03f, 0.22f), 0.18f, 0.28f, 4, obsidian);
            HexMeshBuilder.AddRibbonSegment(emissive, tileTop + new Vector3(-0.16f * drift, 0.10f, 0.12f), tileTop + new Vector3(-0.42f * drift, 0.05f, 0.28f), 0.035f, 0.018f, lavaCore, lavaBright);
        }
    }

    private static void AddVolcanoConeBody(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 center,
        float baseR,
        float rimR,
        float craterH,
        Color colA,
        Color colB,
        Color lavaCore,
        Color lavaBright)
    {
        const int sides = 7;
        float rimY = center.Y + craterH;
        for (int i = 0; i < sides; i++)
        {
            float a0 = MathF.Tau * i / sides;
            float a1 = MathF.Tau * ((i + 1) % sides) / sides;

            var b0 = new Vector3(center.X + (baseR * MathF.Cos(a0)), center.Y + 0.04f, center.Z + (baseR * MathF.Sin(a0)));
            var b1 = new Vector3(center.X + (baseR * MathF.Cos(a1)), center.Y + 0.04f, center.Z + (baseR * MathF.Sin(a1)));
            var t0 = new Vector3(center.X + (rimR * MathF.Cos(a0)), rimY, center.Z + (rimR * MathF.Sin(a0)));
            var t1 = new Vector3(center.X + (rimR * MathF.Cos(a1)), rimY, center.Z + (rimR * MathF.Sin(a1)));

            HexMeshBuilder.AddFlatQuad(shaded, t1, t0, b0, b1, (i & 1) == 0 ? colA : colB);
        }

        HexMeshBuilder.AddFlatDisc(emissive, center, rimR * 0.90f, rimY - 0.01f, sides, lavaCore);
        HexMeshBuilder.AddFlatDisc(emissive, center, rimR * 0.52f, rimY + 0.005f, sides, lavaBright);
    }

    private static void AddMarshVariantWetlands(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant)
    {
        int variantSlot = variant.Index & 3;
        AddMarshWetlands(shaded, tileTop, seed + (variant.Index * 97), leaveCenterClear);
        if (variantSlot == 2 && !leaveCenterClear)
        {
            // Sunken bog: mossy fallen log
            Color logWood = Color.FromHtml("#614632");
            Color moss = Color.FromHtml("#627B4B");
            HexMeshBuilder.AddBox(shaded, tileTop + new Vector3(0.08f, 0.035f, 0.10f), new Vector3(0.24f, 0.055f, 0.065f), moss, logWood);
        }
        else if (variantSlot == 3)
        {
            // Mire basin: lily-pad discs
            Color lily = Color.FromHtml("#587A4B");
            HexMeshBuilder.AddFlatDisc(shaded, tileTop + new Vector3(-0.18f, 0.0f, -0.10f), 0.07f, tileTop.Y + 0.016f, 6, lily);
            HexMeshBuilder.AddFlatDisc(shaded, tileTop + new Vector3(0.18f, 0.0f, 0.16f), 0.06f, tileTop.Y + 0.016f, 6, lily);
        }
    }

    private static void AddJungleVariantCanopy(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant)
    {
        AddJungleCanopy(shaded, tileTop, seed + (variant.Index * 131), leaveCenterClear);
        if ((variant.Index & 3) == 3 && !leaveCenterClear)
        {
            // Misty rainforest: extra towering emergent central canopy
            HexMeshBuilder.AddTaperedFrustum(shaded, tileTop + new Vector3(0.0f, 0.0f, 0.0f), 0.060f, 0.034f, 0.42f, 6, Color.FromHtml("#543C29"), Color.FromHtml("#543C29"));
            HexMeshBuilder.AddFacetedCloudSphere(shaded, tileTop + new Vector3(0.0f, 0.46f, 0.0f), new Vector3(0.26f, 0.18f, 0.26f), 1, Color.FromHtml("#59804D"), Color.FromHtml("#345838"));
        }
    }

    private static void AddTundraVariantFrostPines(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant)
    {
        if ((variant.Index & 3) == 1)
        {
            // Lichen barrens: mossy boulders + low frost scrub
            Color granite = Color.FromHtml("#6E747D");
            Color lichen = Color.FromHtml("#7C8C68");
            float flip = ((seed ^ (variant.Index * 7919)) & 1) == 0 ? 1.0f : -1.0f;
            HexMeshBuilder.AddTaperedFrustum(shaded, tileTop + new Vector3(-0.24f * flip, 0.0f, -0.14f), 0.16f, 0.10f, 0.12f, 6, lichen, granite);
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(0.26f * flip, 0.0f, 0.18f), 0.12f, 0.14f, 5, granite);
            return;
        }

        AddTundraFrostPines(shaded, tileTop, seed + (variant.Index * 71), leaveCenterClear);
    }

    private static void AddSnowVariantDrifts(SurfaceTool shaded, Vector3 tileTop, int seed, bool leaveCenterClear, TerrainVariant variant, PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        AddSnowDrifts(shaded, tileTop, seed + (variant.Index * 53), leaveCenterClear, bodyKind);
        if ((variant.Index & 3) == 2 && !leaveCenterClear)
        {
            // Wind-scoured snow: exposed dark slate boulder
            HexMeshBuilder.AddCone(shaded, tileTop + new Vector3(-0.26f, 0.0f, -0.22f), 0.11f, 0.12f, 5, Color.FromHtml("#5C626B"));
        }
    }

    private static void AddCoralReefVariantClusters(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, int seed, TerrainVariant variant, bool omitLagoonRing = false)
    {
        AddCoralReefClusters(shaded, emissive, tileTop, seed + (variant.Index * 89), omitLagoonRing);
        if ((variant.Index & 3) == 1)
        {
            HexMeshBuilder.AddTaperedFrustum(shaded, tileTop + new Vector3(0.18f, 0.0f, -0.16f), 0.14f, 0.10f, 0.015f, 7, Color.FromHtml("#BAA884"), Color.FromHtml("#8C8575"));
        }
    }
}
