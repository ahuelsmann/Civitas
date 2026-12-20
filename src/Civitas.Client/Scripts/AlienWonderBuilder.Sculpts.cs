using Civitas.Application.Presentation;
using Godot;

namespace Civitas.Client;

internal static partial class AlienWonderBuilder
{
    private static WonderMeshPair BuildWonderMeshes(AlienWonderKind kind)
    {
        using var shaded = new SurfaceTool();
        shaded.Begin(Mesh.PrimitiveType.Triangles);

        using var emissive = new SurfaceTool();
        emissive.Begin(Mesh.PrimitiveType.Triangles);

        using var translucent = new SurfaceTool();
        translucent.Begin(Mesh.PrimitiveType.Triangles);

        using var spinner = new SurfaceTool();
        spinner.Begin(Mesh.PrimitiveType.Triangles);

        switch (kind)
        {
            case AlienWonderKind.BioMegaMushroomSanctuary:
                BuildBioMegaMushroomSanctuary(shaded, emissive, spinner);
                break;
            case AlienWonderKind.BioSkySporeJellyfish:
                BuildBioSkySporeJellyfish(emissive, translucent);
                break;
            case AlienWonderKind.BioSunkenAlienRing:
                BuildSunkenAlienRing(shaded, emissive, spinner, Color.FromHtml("#1B4D4B"), Color.FromHtml("#34F5C5"));
                break;
            case AlienWonderKind.CrystalRainbowGrove:
                BuildCrystalRainbowGrove(shaded, emissive, spinner);
                break;
            case AlienWonderKind.CrystalFloatingIsland:
                BuildFloatingIsland(shaded, emissive, spinner, isStormCitadel: false);
                break;
            case AlienWonderKind.CrystalPrismSpire:
                BuildCrystalPrismSpire(shaded, emissive, spinner);
                break;
            case AlienWonderKind.LavaObsidianCalderaArch:
                BuildLavaObsidianCalderaArch(shaded, emissive);
                break;
            case AlienWonderKind.LavaFloatingEmberMonolith:
                BuildLavaFloatingEmberMonolith(shaded, emissive, spinner);
                break;
            case AlienWonderKind.CryoAuroraIceArch:
                BuildCryoAuroraIceArch(shaded, emissive, translucent);
                break;
            case AlienWonderKind.CryoAuroraObelisk:
                BuildCryoAuroraObelisk(shaded, emissive, spinner);
                break;
            case AlienWonderKind.OceanCoralTitanArch:
                BuildOceanCoralTitanArch(shaded, emissive);
                break;
            case AlienWonderKind.OceanSunkenMegastructure:
                BuildSunkenAlienRing(shaded, emissive, spinner, Color.FromHtml("#26566E"), Color.FromHtml("#38FFE8"));
                break;
            case AlienWonderKind.DesertSandstoneArch:
                BuildDesertSandstoneArch(shaded, emissive);
                break;
            case AlienWonderKind.DesertWhisperingMonolith:
                BuildDesertWhisperingMonolith(shaded, emissive, spinner);
                break;
            case AlienWonderKind.GasStormCitadelIsland:
                BuildFloatingIsland(shaded, emissive, spinner, isStormCitadel: true);
                break;
        }

        return new WonderMeshPair(
            shaded.Commit(),
            emissive.Commit(),
            translucent.Commit(),
            spinner.Commit());
    }

    private static void BuildBioMegaMushroomSanctuary(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner)
    {
        Color stem = Color.FromHtml("#195E5A");
        Color stemDark = Color.FromHtml("#0D3B3C");
        Color capEmerald = Color.FromHtml("#16C49A");
        Color capViolet = Color.FromHtml("#6E48C8");
        Color glowCyan = Color.FromHtml("#3EFFD8");
        Color glowMagenta = Color.FromHtml("#DF78FF");

        // Central giant curved fungal spire with 3 terraced umbrella caps
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.72f, 0.44f, 0.22f, 9, stem, stemDark);
        AddTaperedTubeSegment(shaded, new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.10f, 1.05f, -0.06f), 0.24f, 0.15f, 8, stem, stemDark);
        AddTaperedTubeSegment(shaded, new Vector3(0.10f, 1.05f, -0.06f), new Vector3(0.02f, 1.92f, 0.04f), 0.15f, 0.11f, 8, stem, stemDark);

        Vector3 capCenter = new(0.02f, 1.88f, 0.04f);
        HexMeshBuilder.AddFacetedCloudSphere(shaded, capCenter + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.95f, 0.36f, 0.95f), 2, capEmerald, stem);
        HexMeshBuilder.AddFlatDisc(emissive, capCenter, 0.86f, capCenter.Y - 0.02f, 10, glowCyan);
        HexMeshBuilder.AddFlatRing(emissive, capCenter, 0.80f, 0.98f, capCenter.Y + 0.02f, 10, glowCyan);

        // Satellite lower canopies
        ReadOnlySpan<(float Ox, float Oz, float H, float R, bool Violet)> satellites =
        [
            (-0.62f, 0.32f, 1.12f, 0.48f, true),
            (0.58f, -0.34f, 0.96f, 0.42f, false),
            (-0.22f, -0.62f, 0.84f, 0.36f, true),
        ];
        foreach ((float ox, float oz, float h, float r, bool violet) in satellites)
        {
            AddTaperedTubeSegment(shaded, new Vector3(ox * 0.45f, 0.06f, oz * 0.45f), new Vector3(ox, h, oz), r * 0.28f, r * 0.18f, 7, stem, stemDark);
            Vector3 satTop = new(ox, h, oz);
            HexMeshBuilder.AddFacetedCloudSphere(shaded, satTop + new Vector3(0.0f, r * 0.26f, 0.0f), new Vector3(r, r * 0.42f, r), 1, violet ? capViolet : capEmerald, stemDark);
            HexMeshBuilder.AddFlatDisc(emissive, satTop, r * 0.84f, satTop.Y - 0.01f, 8, violet ? glowMagenta : glowCyan);
        }

        // Orbiting bioluminescent spore lanterns
        AddOctaCrystal(spinner, new Vector3(0.86f, 1.62f, 0.0f), 0.08f, 0.14f, 6, glowCyan);
        AddOctaCrystal(spinner, new Vector3(-0.64f, 1.78f, 0.54f), 0.07f, 0.13f, 6, glowMagenta);
        AddOctaCrystal(spinner, new Vector3(-0.34f, 2.24f, -0.64f), 0.06f, 0.12f, 6, glowCyan);
    }

    private static void BuildBioSkySporeJellyfish(SurfaceTool emissive, SurfaceTool translucent)
    {
        Color bellOuter = new(0.24f, 0.94f, 0.86f, 0.72f);
        Color bellRim = new(0.84f, 0.44f, 1.00f, 0.84f);
        Color coreGlow = Color.FromHtml("#5CFFE8");
        Color tentacleGlow = Color.FromHtml("#D882FF");

        // Graceful translucent jellyfish umbrella dome + inner glowing nucleus
        HexMeshBuilder.AddFacetedCloudSphere(translucent, new Vector3(0.0f, 0.28f, 0.0f), new Vector3(0.76f, 0.42f, 0.76f), 2, bellOuter, bellRim);
        HexMeshBuilder.AddFlatRing(translucent, Vector3.Zero, 0.58f, 0.78f, 0.06f, 12, bellRim);
        HexMeshBuilder.AddFacetedCloudSphere(emissive, new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.28f, 0.22f, 0.28f), 1, coreGlow, tentacleGlow);

        // 6 gracefully curved trailing tentacles
        for (int i = 0; i < 6; i++)
        {
            float ang = MathF.Tau * i / 6.0f;
            float cx = MathF.Cos(ang);
            float cz = MathF.Sin(ang);
            Vector3 p0 = new(cx * 0.36f, 0.04f, cz * 0.36f);
            Vector3 p1 = new(cx * 0.46f, -0.58f, cz * 0.46f);
            Vector3 p2 = new(cx * 0.24f, -1.24f, cz * 0.24f);
            Vector3 p3 = new(cx * 0.32f, -1.82f, cz * 0.32f);
            Color col = (i & 1) == 0 ? coreGlow : tentacleGlow;
            AddTaperedTubeSegment(emissive, p0, p1, 0.042f, 0.032f, 5, col, col);
            AddTaperedTubeSegment(emissive, p1, p2, 0.032f, 0.022f, 5, col, col);
            AddTaperedTubeSegment(emissive, p2, p3, 0.022f, 0.008f, 5, col, col);
        }
    }

    private static void BuildSunkenAlienRing(
        SurfaceTool shaded,
        SurfaceTool emissive,
        SurfaceTool spinner,
        Color ringStone,
        Color ringGlow)
    {
        Color ringDark = ringStone.Darkened(0.35f);
        AddTiltedSunkenRing(shaded, majorRadius: 1.08f, tubeRadius: 0.14f, tiltAngleRad: 0.44f, ringSegments: 16, tubeSides: 6, ringStone, ringDark);
        AddTiltedSunkenRing(emissive, majorRadius: 1.02f, tubeRadius: 0.035f, tiltAngleRad: 0.44f, ringSegments: 16, tubeSides: 5, ringGlow, ringGlow);

        // Ancient ribbed spires emerging beside the tilted ring
        AddSculptedSpire(shaded, new Vector3(-0.92f, -0.06f, 0.36f), new Vector3(0.10f, 1.0f, -0.06f), 0.18f, 1.05f, 6, ringStone, ringDark);
        AddSculptedSpire(shaded, new Vector3(0.88f, -0.06f, -0.30f), new Vector3(-0.08f, 1.0f, 0.08f), 0.16f, 0.88f, 6, ringStone, ringDark);

        // Orbiting central energy prism inside the sunken gate
        AddOctaCrystal(spinner, new Vector3(0.0f, 0.72f, 0.0f), 0.16f, 0.32f, 6, ringGlow);
    }

    private static void BuildCrystalRainbowGrove(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner)
    {
        Color baseStone = Color.FromHtml("#3C2854");
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.84f, 0.62f, 0.14f, 8, baseStone, baseStone.Darkened(0.3f));

        ReadOnlySpan<(float Ox, float Oz, float Tx, float Tz, float R, float H, string Hex)> rainbow =
        [
            (0.00f, 0.00f, 0.03f, -0.02f, 0.20f, 1.95f, "#E855FF"),
            (-0.34f, 0.18f, -0.26f, 0.14f, 0.15f, 1.42f, "#38E8FF"),
            (0.32f, 0.20f, 0.25f, 0.18f, 0.14f, 1.32f, "#46FFA8"),
            (-0.22f, -0.34f, -0.18f, -0.28f, 0.14f, 1.28f, "#FFD446"),
            (0.26f, -0.28f, 0.22f, -0.24f, 0.13f, 1.18f, "#FF5E9C"),
            (-0.54f, -0.08f, -0.38f, -0.05f, 0.11f, 0.94f, "#8C68FF"),
            (0.52f, -0.06f, 0.36f, -0.04f, 0.11f, 0.90f, "#2CE8D4"),
            (0.04f, 0.46f, 0.04f, 0.34f, 0.12f, 1.02f, "#FF9A42"),
        ];

        foreach ((float ox, float oz, float tx, float tz, float r, float h, string hex) in rainbow)
        {
            Color col = Color.FromHtml(hex);
            Vector3 dir = new Vector3(tx, 1.0f, tz).Normalized();
            AddSculptedSpire(shaded, new Vector3(ox, 0.06f, oz), dir, r, h, 6, col, col.Darkened(0.35f));
            AddSculptedSpire(emissive, new Vector3(ox, 0.14f, oz), dir, r * 0.46f, h * 0.68f, 5, col.Lightened(0.25f), col);
        }

        AddOctaCrystal(spinner, new Vector3(0.45f, 1.65f, 0.0f), 0.09f, 0.22f, 6, Color.FromHtml("#5EEAD4"));
        AddOctaCrystal(spinner, new Vector3(-0.42f, 1.82f, 0.25f), 0.08f, 0.20f, 6, Color.FromHtml("#F472B6"));
    }

    private static void BuildFloatingIsland(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner, bool isStormCitadel)
    {
        Color rockTop = isStormCitadel ? Color.FromHtml("#C87E3C") : Color.FromHtml("#5E3D7A");
        Color rockBottom = isStormCitadel ? Color.FromHtml("#6E3A1E") : Color.FromHtml("#2D1C42");
        Color glowMain = isStormCitadel ? Color.FromHtml("#FFB838") : Color.FromHtml("#E066FF");
        Color glowAlt = isStormCitadel ? Color.FromHtml("#FFE082") : Color.FromHtml("#58FFE8");

        // Sculpted floating island dish + tapering stalactite crystal keel beneath
        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.05f, 0.0f), 0.88f, 0.72f, 0.22f, 8, rockTop, rockBottom);
        AddSculptedSpire(shaded, new Vector3(0.0f, -0.04f, 0.0f), Vector3.Down, 0.64f, 1.15f, 7, rockBottom, rockTop);
        AddSculptedSpire(shaded, new Vector3(-0.34f, -0.06f, 0.22f), new Vector3(-0.12f, -1.0f, 0.08f), 0.24f, 0.68f, 5, glowMain, rockBottom);
        AddSculptedSpire(shaded, new Vector3(0.32f, -0.06f, -0.20f), new Vector3(0.10f, -1.0f, -0.08f), 0.22f, 0.62f, 5, glowAlt, rockBottom);

        // Crowning spires & energy ring on top of floating island
        AddSculptedSpire(shaded, new Vector3(0.0f, 0.16f, 0.0f), Vector3.Up, 0.22f, 1.25f, 6, glowAlt, rockTop);
        AddSculptedSpire(shaded, new Vector3(-0.38f, 0.15f, 0.18f), new Vector3(-0.22f, 1.0f, 0.10f), 0.14f, 0.74f, 5, glowMain, rockTop);
        AddSculptedSpire(shaded, new Vector3(0.36f, 0.15f, -0.18f), new Vector3(0.20f, 1.0f, -0.12f), 0.13f, 0.68f, 5, glowMain, rockTop);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.56f, 0.72f, 0.18f, 8, glowMain);

        // Tether energy beam downward + orbiting beacon crystals
        AddTaperedTubeSegment(emissive, new Vector3(0.0f, -1.16f, 0.0f), new Vector3(0.0f, -2.10f, 0.0f), 0.06f, 0.015f, 6, glowAlt, glowMain);
        AddOctaCrystal(spinner, new Vector3(0.68f, 0.72f, 0.0f), 0.09f, 0.20f, 6, glowAlt);
        AddOctaCrystal(spinner, new Vector3(-0.68f, 0.72f, 0.0f), 0.09f, 0.20f, 6, glowMain);
    }

    private static void BuildCrystalPrismSpire(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner)
    {
        Color prism = Color.FromHtml("#9B4CE8");
        Color prismDark = Color.FromHtml("#4A2078");
        Color glow = Color.FromHtml("#EA90FF");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.68f, 0.48f, 0.16f, 7, prismDark, prismDark);
        AddSculptedSpire(shaded, new Vector3(0.0f, 0.10f, 0.0f), Vector3.Up, 0.24f, 2.05f, 6, glow, prism);
        AddSculptedSpire(emissive, new Vector3(0.0f, 0.22f, 0.0f), Vector3.Up, 0.11f, 1.45f, 6, Color.FromHtml("#FFFFFF"), glow);
        AddOctaCrystal(spinner, new Vector3(0.52f, 1.38f, 0.0f), 0.10f, 0.24f, 6, Color.FromHtml("#5EEAD4"));
        AddOctaCrystal(spinner, new Vector3(-0.46f, 1.56f, 0.28f), 0.09f, 0.22f, 6, glow);
    }

    private static void BuildLavaObsidianCalderaArch(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color obsidian = Color.FromHtml("#241B1E");
        Color basalt = Color.FromHtml("#4B2820");
        Color magma = Color.FromHtml("#FF6B1A");
        Color magmaBright = Color.FromHtml("#FFD040");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.96f, 0.78f, 0.12f, 8, basalt, obsidian);
        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.68f, 0.09f, 10, magma);
        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.38f, 0.10f, 8, magmaBright);

        AddSculptedArch(shaded, spanRadius: 0.78f, archHeight: 1.48f, baseThickness: 0.26f, crownThickness: 0.16f, segments: 10, sides: 6, obsidian, basalt);
        AddSculptedSpire(shaded, new Vector3(-0.76f, 0.04f, 0.28f), new Vector3(-0.18f, 1.0f, 0.10f), 0.20f, 1.12f, 6, basalt, obsidian);
        AddSculptedSpire(shaded, new Vector3(0.76f, 0.04f, -0.26f), new Vector3(0.16f, 1.0f, -0.10f), 0.18f, 0.98f, 6, basalt, obsidian);
    }

    private static void BuildLavaFloatingEmberMonolith(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner)
    {
        Color obsidian = Color.FromHtml("#22191C");
        Color magma = Color.FromHtml("#FF5E14");
        Color magmaCore = Color.FromHtml("#FFD447");

        AddSculptedSpire(shaded, Vector3.Zero, Vector3.Up, 0.30f, 1.35f, 6, obsidian, obsidian);
        AddSculptedSpire(shaded, Vector3.Zero, Vector3.Down, 0.30f, 0.78f, 6, magma, obsidian);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.36f, 0.52f, 0.12f, 7, magma);
        AddOctaCrystal(spinner, new Vector3(0.0f, 1.56f, 0.0f), 0.14f, 0.32f, 6, magmaCore);
    }

    private static void BuildCryoAuroraIceArch(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool translucent)
    {
        Color iceBright = Color.FromHtml("#D8F5FF");
        Color iceDeep = Color.FromHtml("#3686B8");
        Color auroraCyan = new(0.32f, 1.00f, 0.88f, 0.82f);
        Color auroraViolet = Color.FromHtml("#C874FF");

        AddSculptedArch(translucent, spanRadius: 0.84f, archHeight: 1.58f, baseThickness: 0.24f, crownThickness: 0.15f, segments: 12, sides: 6, iceDeep with { A = 0.86f }, auroraCyan);
        AddSculptedSpire(shaded, new Vector3(-0.82f, -0.04f, 0.18f), new Vector3(-0.14f, 1.0f, 0.08f), 0.20f, 1.24f, 5, iceBright, iceDeep);
        AddSculptedSpire(shaded, new Vector3(0.82f, -0.04f, -0.18f), new Vector3(0.14f, 1.0f, -0.08f), 0.18f, 1.12f, 5, iceBright, iceDeep);
        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.48f, 0.03f, 8, Color.FromHtml("#4AFCE0"));
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.46f, 0.62f, 0.04f, 8, auroraViolet);
    }

    private static void BuildCryoAuroraObelisk(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner)
    {
        Color ice = Color.FromHtml("#B8EAFF");
        Color iceDeep = Color.FromHtml("#286B98");
        Color aurora = Color.FromHtml("#46FFE0");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.56f, 0.40f, 0.16f, 6, ice, iceDeep);
        AddSculptedSpire(shaded, new Vector3(0.0f, 0.10f, 0.0f), Vector3.Up, 0.24f, 1.75f, 6, ice, iceDeep);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.28f, 0.38f, 0.72f, 6, aurora);
        AddOctaCrystal(spinner, new Vector3(0.0f, 2.08f, 0.0f), 0.13f, 0.28f, 6, aurora);
    }

    private static void BuildOceanCoralTitanArch(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color coralPink = Color.FromHtml("#F4628A");
        Color coralTeal = Color.FromHtml("#1BC4B8");
        Color reefGlow = Color.FromHtml("#48FFE4");

        AddSculptedArch(shaded, spanRadius: 0.78f, archHeight: 1.38f, baseThickness: 0.22f, crownThickness: 0.14f, segments: 10, sides: 7, coralTeal, coralPink);
        AddSculptedSpire(shaded, new Vector3(-0.66f, -0.02f, 0.22f), new Vector3(-0.20f, 1.0f, 0.14f), 0.14f, 0.88f, 6, coralPink, coralTeal);
        AddSculptedSpire(shaded, new Vector3(0.64f, -0.02f, -0.20f), new Vector3(0.18f, 1.0f, -0.14f), 0.13f, 0.82f, 6, coralPink, coralTeal);
        HexMeshBuilder.AddFlatDisc(emissive, Vector3.Zero, 0.44f, 0.03f, 8, reefGlow);
    }

    private static void BuildDesertSandstoneArch(SurfaceTool shaded, SurfaceTool emissive)
    {
        Color sandstone = Color.FromHtml("#C86C42");
        Color sandstoneDark = Color.FromHtml("#7C3A24");
        Color oasisGlow = Color.FromHtml("#4CE8D8");

        AddSculptedArch(shaded, spanRadius: 0.86f, archHeight: 1.44f, baseThickness: 0.28f, crownThickness: 0.18f, segments: 10, sides: 7, sandstoneDark, sandstone);
        AddSculptedSpire(shaded, new Vector3(-0.78f, -0.04f, 0.24f), new Vector3(-0.14f, 1.0f, 0.08f), 0.18f, 0.96f, 6, sandstone, sandstoneDark);
        AddSculptedSpire(shaded, new Vector3(0.76f, -0.04f, -0.22f), new Vector3(0.12f, 1.0f, -0.08f), 0.16f, 0.86f, 6, sandstone, sandstoneDark);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.24f, 0.34f, 0.03f, 8, oasisGlow);
    }

    private static void BuildDesertWhisperingMonolith(SurfaceTool shaded, SurfaceTool emissive, SurfaceTool spinner)
    {
        Color basalt = Color.FromHtml("#3A2B36");
        Color sandstone = Color.FromHtml("#8F4E38");
        Color runeCyan = Color.FromHtml("#48F4E8");

        HexMeshBuilder.AddTaperedFrustum(shaded, new Vector3(0.0f, -0.04f, 0.0f), 0.62f, 0.44f, 0.14f, 8, sandstone, basalt);
        AddSculptedSpire(shaded, new Vector3(0.0f, 0.08f, 0.0f), Vector3.Up, 0.22f, 1.65f, 8, basalt, sandstone);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.25f, 0.36f, 0.68f, 8, runeCyan);
        HexMeshBuilder.AddFlatRing(emissive, Vector3.Zero, 0.20f, 0.28f, 1.12f, 8, runeCyan);
        AddOctaCrystal(spinner, new Vector3(0.0f, 1.98f, 0.0f), 0.13f, 0.28f, 6, runeCyan);
    }
}
