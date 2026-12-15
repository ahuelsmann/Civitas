using Civitas.Core.Simulation;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    private static bool TryAddExoticArchetypeProps(
        SurfaceTool shaded,
        SurfaceTool emissive,
        string? planetArchetypeId,
        TerrainKind terrain,
        Vector3 tileTop,
        int seed,
        bool leaveCenterClear,
        TerrainVariant variant)
    {
        if (string.IsNullOrWhiteSpace(planetArchetypeId))
        {
            return false;
        }

        uint h = NextHash(unchecked((uint)(seed ^ (variant.Index * 7919) ^ 0x45584F54u)));
        float flip = (h & 1u) == 0u ? 1.0f : -1.0f;

        switch (planetArchetypeId)
        {
            case "planet.lava_world":
            case "planet.volcanic_moon":
                if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Hills && (h % 100u) < 42u)
                {
                    AddMagmaVentLandmark(shaded, emissive, tileTop, h, flip, leaveCenterClear);
                }

                return terrain != TerrainKind.Volcano;

            case "planet.crystal_world":
                if (terrain is TerrainKind.Desert or TerrainKind.DesertDunes or TerrainKind.Hills or TerrainKind.Oasis or TerrainKind.Mountain &&
                    (terrain is TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Oasis || (h % 100u) < 48u))
                {
                    AddCrystalSpireCluster(shaded, emissive, tileTop, h, flip, leaveCenterClear);
                }

                return terrain != TerrainKind.Volcano;

            case "planet.ice_moon":
            case "planet.cryo_world":
            case "planet.ringed_ice_giant":
                if (terrain is TerrainKind.Tundra or TerrainKind.Glacier or TerrainKind.Hills or TerrainKind.Snow && (h % 100u) < 38u)
                {
                    AddCryoGeyserLandmark(shaded, emissive, tileTop, h, flip, leaveCenterClear);
                }

                return true;

            case "planet.bio_alien_world":
                if (terrain is TerrainKind.Jungle or TerrainKind.Marsh or TerrainKind.Forest or TerrainKind.Oasis && (h % 100u) < 76u)
                {
                    AddBioluminescentFloraLandmark(shaded, emissive, tileTop, h, flip, leaveCenterClear);
                }

                return terrain != TerrainKind.CoralReef;

            case "planet.gas_giant":
                if (terrain is TerrainKind.Hills or TerrainKind.DesertDunes or TerrainKind.Mountain && (h % 100u) < 34u)
                {
                    AddStormVortexSpire(shaded, emissive, tileTop, h, flip, leaveCenterClear);
                }

                return terrain != TerrainKind.Volcano;

            case "planet.basalt_moon":
            case "planet.desert_moon":
                if (terrain is TerrainKind.Desert or TerrainKind.Hills && (h % 100u) < 28u)
                {
                    AddExoticMoonMonolith(shaded, tileTop, h, flip, leaveCenterClear, isRust: planetArchetypeId == "planet.desert_moon");
                }

                return true;

            default:
                return false;
        }
    }

    private static void AddMagmaVentLandmark(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, uint h, float flip, bool leaveCenterClear)
    {
        float offset = leaveCenterClear ? 0.44f : 0.16f;
        Vector3 p = tileTop + new Vector3(offset * flip, 0.0f, (h & 2u) == 0u ? 0.14f : -0.14f);
        Color obsidian = Color.FromHtml("#261D20");
        Color basalt = Color.FromHtml("#472C28");
        Color magma = Color.FromHtml("#FF6B1A");
        Color magmaBright = Color.FromHtml("#FFC336");

        HexMeshBuilder.AddTaperedFrustum(shaded, p, 0.18f, 0.09f, 0.14f, 6, obsidian, basalt);
        HexMeshBuilder.AddFlatDisc(emissive, p, 0.08f, p.Y + 0.142f, 6, magmaBright);
        HexMeshBuilder.AddRibbonSegment(emissive, p + new Vector3(0.0f, 0.04f, 0.0f), p + new Vector3(-0.24f * flip, 0.02f, 0.18f), 0.036f, 0.015f, magma, magmaBright);
    }

    private static void AddCrystalSpireCluster(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, uint h, float flip, bool leaveCenterClear)
    {
        float ox = leaveCenterClear ? 0.42f : 0.10f;
        Vector3 p = tileTop + new Vector3(ox * flip, 0.0f, -0.06f);
        Color amethyst = Color.FromHtml("#8B46D4");
        Color amethystDark = Color.FromHtml("#4E247A");
        Color amber = Color.FromHtml("#E69A28");
        Color glowViolet = Color.FromHtml("#D882FF");

        HexMeshBuilder.AddCone(shaded, p, 0.11f, 0.36f, 5, amethyst);
        HexMeshBuilder.AddCone(shaded, p + new Vector3(0.14f * flip, 0.0f, 0.12f), 0.08f, 0.24f, 5, amber);
        HexMeshBuilder.AddCone(shaded, p + new Vector3(-0.12f * flip, 0.0f, 0.14f), 0.07f, 0.21f, 4, amethystDark);
        HexMeshBuilder.AddFlatRing(emissive, p, 0.08f, 0.16f, p.Y + 0.018f, 6, glowViolet with { A = 0.65f });
        if ((h & 4u) == 0u)
        {
            HexMeshBuilder.AddBox(emissive, p + new Vector3(0.0f, 0.32f, 0.0f), new Vector3(0.035f, 0.09f, 0.035f), glowViolet, glowViolet);
        }
    }

    private static void AddCryoGeyserLandmark(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, uint h, float flip, bool leaveCenterClear)
    {
        float ox = leaveCenterClear ? 0.44f : 0.14f;
        Vector3 p = tileTop + new Vector3(ox * flip, 0.0f, 0.08f);
        Color iceCone = Color.FromHtml("#7DD3FC");
        Color iceBase = Color.FromHtml("#3B82B8");
        Color cryoGlow = Color.FromHtml("#BAE6FD");

        HexMeshBuilder.AddTaperedFrustum(shaded, p, 0.16f, 0.07f, 0.18f, 6, iceBase, iceCone);
        HexMeshBuilder.AddCone(shaded, p + new Vector3(-0.14f * flip, 0.0f, -0.10f), 0.08f, 0.26f, 4, iceCone);
        HexMeshBuilder.AddFlatDisc(emissive, p, 0.06f, p.Y + 0.182f, 6, cryoGlow);
        if ((h & 2u) == 0u)
        {
            HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.02f * flip, 0.28f, 0.0f), new Vector3(0.065f, 0.09f, 0.065f), 1, cryoGlow, iceCone);
        }
    }

    private static void AddBioluminescentFloraLandmark(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, uint h, float flip, bool leaveCenterClear)
    {
        float ox = leaveCenterClear ? 0.44f : 0.12f;
        Vector3 p = tileTop + new Vector3(ox * flip, 0.0f, (h & 2u) == 0u ? -0.10f : 0.12f);
        Color stem = Color.FromHtml("#1A5952");
        Color cap = Color.FromHtml("#149E82");
        Color sporeGlow = Color.FromHtml("#38F8C6");

        HexMeshBuilder.AddTaperedFrustum(shaded, p, 0.055f, 0.032f, 0.22f, 6, stem, stem);
        HexMeshBuilder.AddCone(shaded, p + new Vector3(0.0f, 0.20f, 0.0f), 0.20f, 0.10f, 7, cap);
        HexMeshBuilder.AddFlatRing(emissive, p, 0.14f, 0.21f, p.Y + 0.195f, 7, sporeGlow with { A = 0.80f });
        HexMeshBuilder.AddBox(emissive, p + new Vector3(0.16f * flip, 0.08f, 0.12f), new Vector3(0.045f, 0.065f, 0.045f), sporeGlow, sporeGlow);
    }

    private static void AddStormVortexSpire(SurfaceTool shaded, SurfaceTool emissive, Vector3 tileTop, uint h, float flip, bool leaveCenterClear)
    {
        float ox = leaveCenterClear ? 0.42f : 0.0f;
        Vector3 p = tileTop + new Vector3(ox * flip, 0.0f, 0.0f);
        Color cloudAmber = Color.FromHtml("#C47232");
        Color cloudGold = Color.FromHtml("#E8B064");
        Color stormGlow = Color.FromHtml("#FFA640");

        HexMeshBuilder.AddTaperedFrustum(shaded, p, 0.22f, 0.09f, 0.26f, 7, cloudAmber, cloudGold);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.0f, 0.26f, 0.0f), new Vector3(0.18f, 0.07f, 0.18f), 1, cloudGold, cloudAmber);
        if ((h & 1u) == 0u)
        {
            HexMeshBuilder.AddFlatRing(emissive, p, 0.10f, 0.16f, p.Y + 0.25f, 8, stormGlow with { A = 0.72f });
        }
    }

    private static void AddExoticMoonMonolith(SurfaceTool shaded, Vector3 tileTop, uint h, float flip, bool leaveCenterClear, bool isRust)
    {
        float ox = leaveCenterClear ? 0.44f : 0.14f;
        Vector3 p = tileTop + new Vector3(ox * flip, 0.0f, (h & 2u) == 0u ? -0.14f : 0.14f);
        Color mainCol = isRust ? Color.FromHtml("#9E5429") : Color.FromHtml("#333D4D");
        Color shadeCol = isRust ? Color.FromHtml("#663418") : Color.FromHtml("#1B222C");
        HexMeshBuilder.AddTaperedFrustum(shaded, p, 0.13f, 0.06f, 0.28f, 5, mainCol, shadeCol);
    }
}
