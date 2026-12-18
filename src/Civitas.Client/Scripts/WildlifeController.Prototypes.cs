using Godot;

namespace Civitas.Client;

internal sealed partial class WildlifeController
{
    private static bool TryGetSculptedWildlifeMesh(WildlifeSpecies species, out ArrayMesh mesh)
    {
        string? variantName = species switch
        {
            WildlifeSpecies.SoaringBird => "wildlife_soaring_bird",
            WildlifeSpecies.Mammoth => "wildlife_mammoth",
            WildlifeSpecies.SabertoothTiger => "wildlife_sabertooth_tiger",
            WildlifeSpecies.Lion => "wildlife_lion",
            WildlifeSpecies.Gazelle => "wildlife_gazelle",
            WildlifeSpecies.Deer => "wildlife_deer",
            WildlifeSpecies.Scorpion => "wildlife_scorpion",
            WildlifeSpecies.DesertSpider => "wildlife_desert_spider",
            WildlifeSpecies.Penguin => "wildlife_penguin",
            WildlifeSpecies.PolarBear => "wildlife_polar_bear",
            WildlifeSpecies.Elephant => "wildlife_elephant",
            WildlifeSpecies.Camel => "wildlife_camel",
            WildlifeSpecies.Reindeer => "wildlife_reindeer",
            WildlifeSpecies.JungleMonkey => "wildlife_jungle_monkey",
            WildlifeSpecies.JungleSnake => "wildlife_jungle_snake",
            _ => null,
        };

        if (variantName is not null &&
            PropGlbMeshLibrary.TryGetVariant(variantName, out PropGlbMeshLibrary.PropMeshPair pair) &&
            pair.ShadedMesh.GetSurfaceCount() > 0)
        {
            mesh = pair.ShadedMesh;
            return true;
        }

        mesh = null!;
        return false;
    }

    private static ArrayMesh BuildSpeciesMesh(WildlifeSpecies species)
    {
        using var surf = new SurfaceTool();
        surf.Begin(Mesh.PrimitiveType.Triangles);

        switch (species)
        {
            case WildlifeSpecies.SoaringBird:
                BuildSoaringBirdMesh(surf);
                break;
            case WildlifeSpecies.Mammoth:
                BuildMammothMesh(surf);
                break;
            case WildlifeSpecies.SabertoothTiger:
                BuildBigCatMesh(surf, coatHex: "#BE853E", darkHex: "#5C3B1E", isSabertooth: true);
                break;
            case WildlifeSpecies.Lion:
                BuildBigCatMesh(surf, coatHex: "#C79648", darkHex: "#69411D", isSabertooth: false);
                break;
            case WildlifeSpecies.Gazelle:
                BuildHoofedAnimalMesh(surf, coatHex: "#C49B63", darkHex: "#4F3B27", hasAntlers: false);
                break;
            case WildlifeSpecies.Deer:
                BuildHoofedAnimalMesh(surf, coatHex: "#8E5B37", darkHex: "#D2C5AC", hasAntlers: true);
                break;
            case WildlifeSpecies.Scorpion:
                BuildScorpionMesh(surf);
                break;
            case WildlifeSpecies.DesertSpider:
                BuildDesertSpiderMesh(surf);
                break;
            case WildlifeSpecies.Penguin:
                BuildPenguinMesh(surf);
                break;
            case WildlifeSpecies.PolarBear:
                BuildPolarBearMesh(surf);
                break;
            case WildlifeSpecies.Elephant:
                BuildElephantMesh(surf);
                break;
            case WildlifeSpecies.Camel:
                BuildCamelMesh(surf);
                break;
            case WildlifeSpecies.Reindeer:
                BuildHoofedAnimalMesh(surf, coatHex: "#7A5B44", darkHex: "#D8CEBA", hasAntlers: true);
                break;
            case WildlifeSpecies.JungleMonkey:
                BuildJungleMonkeyMesh(surf);
                break;
            case WildlifeSpecies.JungleSnake:
                BuildJungleSnakeMesh(surf);
                break;
        }

        return surf.Commit();
    }

    private static void BuildSoaringBirdMesh(SurfaceTool surf)
    {
        Color body = Color.FromHtml("#2B3542");
        Color wingInner = Color.FromHtml("#4A586B");
        Color wingTip = Color.FromHtml("#909EAE");

        // Fuselage & tail fan (aligned forward along -Z).
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.036f, 0.024f, 0.11f), body, body);
        AddFlatTriangle(
            surf,
            new Vector3(-0.026f, 0.006f, 0.07f),
            new Vector3(0.026f, 0.006f, 0.07f),
            new Vector3(0.0f, 0.002f, 0.02f),
            wingInner);

        // Swept left & right wings extending along X so wing-flap vertex shader animates them smoothly.
        AddFlatTriangle(
            surf,
            new Vector3(-0.015f, 0.005f, -0.025f),
            new Vector3(-0.17f, 0.014f, 0.028f),
            new Vector3(-0.015f, 0.005f, 0.032f),
            wingInner);
        AddFlatTriangle(
            surf,
            new Vector3(-0.015f, 0.005f, -0.025f),
            new Vector3(-0.13f, 0.010f, -0.018f),
            new Vector3(-0.17f, 0.014f, 0.028f),
            wingTip);

        AddFlatTriangle(
            surf,
            new Vector3(0.015f, 0.005f, -0.025f),
            new Vector3(0.015f, 0.005f, 0.032f),
            new Vector3(0.17f, 0.014f, 0.028f),
            wingInner);
        AddFlatTriangle(
            surf,
            new Vector3(0.015f, 0.005f, -0.025f),
            new Vector3(0.17f, 0.014f, 0.028f),
            new Vector3(0.13f, 0.010f, -0.018f),
            wingTip);
    }

    private static void AddFlatTriangle(SurfaceTool surf, Vector3 a, Vector3 b, Vector3 c, Color color)
    {
        Vector3 n = (b - a).Cross(c - a);
        n = n.LengthSquared() > 1e-6f ? n.Normalized() : Vector3.Up;
        HexMeshBuilder.AddSmoothTriangle(surf, a, b, c, n, n, n, color, color, color);
    }

    private static void BuildMammothMesh(SurfaceTool surf)
    {
        Color furTop = Color.FromHtml("#684732");
        Color furSide = Color.FromHtml("#472F20");
        Color tusk = Color.FromHtml("#ECE3CE");

        // Legs.
        ReadOnlySpan<(float X, float Z)> legs = [(-0.040f, -0.045f), (0.040f, -0.045f), (-0.038f, 0.045f), (0.038f, 0.045f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.032f, lz), new Vector3(0.030f, 0.064f, 0.030f), furSide, furSide);
        }

        // Woolly barrel body & high domed shoulder hump + head.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.088f, 0.006f), new Vector3(0.112f, 0.078f, 0.145f), furTop, furSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.118f, -0.025f), new Vector3(0.095f, 0.044f, 0.078f), furTop, furSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.105f, -0.084f), new Vector3(0.076f, 0.068f, 0.064f), furTop, furSide);

        // Trunk curving down then forward.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.062f, -0.116f), new Vector3(0.024f, 0.068f, 0.024f), furTop, furSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.028f, -0.128f), new Vector3(0.020f, 0.020f, 0.034f), furSide, furSide);

        // Long curved ivory tusks.
        HexMeshBuilder.AddBox(surf, new Vector3(-0.034f, 0.066f, -0.125f), new Vector3(0.013f, 0.015f, 0.070f), tusk, tusk);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.036f, 0.082f, -0.155f), new Vector3(0.011f, 0.034f, 0.015f), tusk, tusk);
        HexMeshBuilder.AddBox(surf, new Vector3(0.034f, 0.066f, -0.125f), new Vector3(0.013f, 0.015f, 0.070f), tusk, tusk);
        HexMeshBuilder.AddBox(surf, new Vector3(0.036f, 0.082f, -0.155f), new Vector3(0.011f, 0.034f, 0.015f), tusk, tusk);
    }

    private static void BuildBigCatMesh(SurfaceTool surf, string coatHex, string darkHex, bool isSabertooth)
    {
        Color coat = Color.FromHtml(coatHex);
        Color dark = Color.FromHtml(darkHex);
        Color fang = Color.FromHtml("#F0E9D8");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.024f, -0.036f), (0.024f, -0.036f), (-0.022f, 0.040f), (0.022f, 0.040f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.026f, lz), new Vector3(0.018f, 0.052f, 0.018f), coat, dark);
        }

        // Sleek muscular body & tail.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.062f, 0.004f), new Vector3(0.054f, 0.044f, 0.112f), coat, dark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.068f, 0.072f), new Vector3(0.012f, 0.014f, 0.042f), coat, dark);

        if (isSabertooth)
        {
            // Head + striped shoulder saddle + twin protruding ivory saber fangs.
            HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.074f, -0.065f), new Vector3(0.046f, 0.042f, 0.048f), coat, dark);
            HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.086f, 0.005f), new Vector3(0.056f, 0.008f, 0.048f), dark, dark);
            HexMeshBuilder.AddBox(surf, new Vector3(-0.013f, 0.045f, -0.086f), new Vector3(0.008f, 0.028f, 0.008f), fang, fang);
            HexMeshBuilder.AddBox(surf, new Vector3(0.013f, 0.045f, -0.086f), new Vector3(0.008f, 0.028f, 0.008f), fang, fang);
        }
        else
        {
            // Lion mane collar + head.
            HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.074f, -0.050f), new Vector3(0.068f, 0.064f, 0.042f), dark, dark);
            HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.074f, -0.072f), new Vector3(0.044f, 0.040f, 0.036f), coat, dark);
        }
    }

    private static void BuildHoofedAnimalMesh(SurfaceTool surf, string coatHex, string darkHex, bool hasAntlers)
    {
        Color coat = Color.FromHtml(coatHex);
        Color accent = Color.FromHtml(darkHex);

        ReadOnlySpan<(float X, float Z)> legs = [(-0.018f, -0.030f), (0.018f, -0.030f), (-0.018f, 0.032f), (0.018f, 0.032f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.025f, lz), new Vector3(0.013f, 0.050f, 0.013f), coat, coat);
        }

        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.058f, 0.002f), new Vector3(0.044f, 0.036f, 0.092f), coat, coat);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.084f, -0.042f), new Vector3(0.024f, 0.038f, 0.024f), coat, coat);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.098f, -0.056f), new Vector3(0.028f, 0.024f, 0.034f), coat, coat);

        if (hasAntlers)
        {
            // Branching deer antlers.
            HexMeshBuilder.AddBox(surf, new Vector3(-0.014f, 0.122f, -0.052f), new Vector3(0.008f, 0.030f, 0.008f), accent, accent);
            HexMeshBuilder.AddBox(surf, new Vector3(0.014f, 0.122f, -0.052f), new Vector3(0.008f, 0.030f, 0.008f), accent, accent);
            HexMeshBuilder.AddBox(surf, new Vector3(-0.022f, 0.132f, -0.048f), new Vector3(0.018f, 0.008f, 0.010f), accent, accent);
            HexMeshBuilder.AddBox(surf, new Vector3(0.022f, 0.132f, -0.048f), new Vector3(0.018f, 0.008f, 0.010f), accent, accent);
        }
        else
        {
            // Swept gazelle horns.
            HexMeshBuilder.AddBox(surf, new Vector3(-0.010f, 0.118f, -0.044f), new Vector3(0.007f, 0.026f, 0.010f), accent, accent);
            HexMeshBuilder.AddBox(surf, new Vector3(0.010f, 0.118f, -0.044f), new Vector3(0.007f, 0.026f, 0.010f), accent, accent);
        }
    }

    private static void BuildScorpionMesh(SurfaceTool surf)
    {
        Color shellTop = Color.FromHtml("#8B5324");
        Color shellSide = Color.FromHtml("#5B3314");
        Color stinger = Color.FromHtml("#C47228");

        // Segmented carapace & abdomen.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.022f, 0.0f), new Vector3(0.054f, 0.022f, 0.072f), shellTop, shellSide);

        // Twin forward pincers.
        HexMeshBuilder.AddBox(surf, new Vector3(-0.036f, 0.022f, -0.046f), new Vector3(0.020f, 0.016f, 0.038f), shellTop, shellSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.036f, 0.022f, -0.046f), new Vector3(0.020f, 0.016f, 0.038f), shellTop, shellSide);

        // Arched stinger tail curving forward above body.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.042f, 0.046f), new Vector3(0.020f, 0.038f, 0.020f), shellTop, shellSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.068f, 0.032f), new Vector3(0.016f, 0.026f, 0.024f), shellTop, shellSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.076f, 0.010f), new Vector3(0.014f, 0.014f, 0.024f), stinger, stinger);

        // Splayed scuttling legs.
        for (int i = -1; i <= 1; i++)
        {
            float z = i * 0.020f;
            HexMeshBuilder.AddBox(surf, new Vector3(-0.040f, 0.012f, z), new Vector3(0.032f, 0.008f, 0.009f), shellSide, shellSide);
            HexMeshBuilder.AddBox(surf, new Vector3(0.040f, 0.012f, z), new Vector3(0.032f, 0.008f, 0.009f), shellSide, shellSide);
        }
    }

    private static void BuildDesertSpiderMesh(SurfaceTool surf)
    {
        Color thorax = Color.FromHtml("#967146");
        Color legDark = Color.FromHtml("#5E4427");

        // Bulbous abdomen & head thorax.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.024f, 0.020f), new Vector3(0.042f, 0.028f, 0.044f), thorax, legDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.022f, -0.016f), new Vector3(0.030f, 0.022f, 0.028f), thorax, legDark);

        // 8 splayed spider legs (4 per side).
        ReadOnlySpan<(float Z, float AngleZ)> legAngles = [(-0.022f, -0.026f), (-0.008f, -0.008f), (0.008f, 0.014f), (0.024f, 0.036f)];
        foreach ((float zBase, float zTip) in legAngles)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(-0.038f, 0.020f, zBase), new Vector3(0.036f, 0.008f, 0.008f), legDark, legDark);
            HexMeshBuilder.AddBox(surf, new Vector3(-0.056f, 0.009f, zTip), new Vector3(0.009f, 0.022f, 0.009f), legDark, legDark);
            HexMeshBuilder.AddBox(surf, new Vector3(0.038f, 0.020f, zBase), new Vector3(0.036f, 0.008f, 0.008f), legDark, legDark);
            HexMeshBuilder.AddBox(surf, new Vector3(0.056f, 0.009f, zTip), new Vector3(0.009f, 0.022f, 0.009f), legDark, legDark);
        }
    }

    private static void BuildPenguinMesh(SurfaceTool surf)
    {
        Color back = Color.FromHtml("#1F2630");
        Color belly = Color.FromHtml("#DCE3EB");
        Color beak = Color.FromHtml("#D88232");

        // Upright tuxedo body + flippers + orange beak.
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.036f, 0.004f), new Vector3(0.034f, 0.062f, 0.030f), back, back);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.032f, -0.010f), new Vector3(0.024f, 0.044f, 0.010f), belly, belly);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.020f, 0.034f, 0.0f), new Vector3(0.008f, 0.034f, 0.016f), back, back);
        HexMeshBuilder.AddBox(surf, new Vector3(0.020f, 0.034f, 0.0f), new Vector3(0.008f, 0.034f, 0.016f), back, back);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.056f, -0.018f), new Vector3(0.010f, 0.008f, 0.016f), beak, beak);
    }

    private static void BuildPolarBearMesh(SurfaceTool surf)
    {
        Color furTop = Color.FromHtml("#E4EBF2");
        Color furSide = Color.FromHtml("#C0CAD6");
        Color nose = Color.FromHtml("#232A34");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.028f, -0.038f), (0.028f, -0.038f), (-0.028f, 0.040f), (0.028f, 0.040f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.026f, lz), new Vector3(0.024f, 0.052f, 0.024f), furTop, furSide);
        }

        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.064f, 0.004f), new Vector3(0.078f, 0.054f, 0.118f), furTop, furSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.072f, -0.066f), new Vector3(0.048f, 0.044f, 0.048f), furTop, furSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.066f, -0.094f), new Vector3(0.014f, 0.012f, 0.012f), nose, nose);
    }

    private static void BuildElephantMesh(SurfaceTool surf)
    {
        Color hideTop = Color.FromHtml("#737980");
        Color hideSide = Color.FromHtml("#555B62");
        Color tusk = Color.FromHtml("#EDE5D0");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.038f, -0.042f), (0.038f, -0.042f), (-0.038f, 0.042f), (0.038f, 0.042f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.032f, lz), new Vector3(0.028f, 0.064f, 0.028f), hideSide, hideSide);
        }

        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.088f, 0.006f), new Vector3(0.104f, 0.072f, 0.138f), hideTop, hideSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.102f, -0.078f), new Vector3(0.068f, 0.062f, 0.056f), hideTop, hideSide);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.044f, 0.104f, -0.068f), new Vector3(0.024f, 0.048f, 0.016f), hideSide, hideSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.044f, 0.104f, -0.068f), new Vector3(0.024f, 0.048f, 0.016f), hideSide, hideSide);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.058f, -0.108f), new Vector3(0.020f, 0.064f, 0.020f), hideTop, hideSide);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.026f, 0.072f, -0.114f), new Vector3(0.011f, 0.012f, 0.044f), tusk, tusk);
        HexMeshBuilder.AddBox(surf, new Vector3(0.026f, 0.072f, -0.114f), new Vector3(0.011f, 0.012f, 0.044f), tusk, tusk);
    }

    private static void BuildCamelMesh(SurfaceTool surf)
    {
        Color coat = Color.FromHtml("#C8A26A");
        Color shade = Color.FromHtml("#9E7B48");

        ReadOnlySpan<(float X, float Z)> legs = [(-0.020f, -0.036f), (0.020f, -0.036f), (-0.020f, 0.036f), (0.020f, 0.036f)];
        foreach ((float lx, float lz) in legs)
        {
            HexMeshBuilder.AddBox(surf, new Vector3(lx, 0.030f, lz), new Vector3(0.014f, 0.060f, 0.014f), coat, shade);
        }

        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.068f, 0.002f), new Vector3(0.048f, 0.040f, 0.098f), coat, shade);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.098f, 0.004f), new Vector3(0.038f, 0.030f, 0.044f), coat, shade);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.090f, -0.052f), new Vector3(0.022f, 0.042f, 0.022f), coat, shade);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.112f, -0.066f), new Vector3(0.028f, 0.022f, 0.036f), coat, shade);
    }

    private static void BuildJungleMonkeyMesh(SurfaceTool surf)
    {
        Color furMain = Color.FromHtml("#8B532B");
        Color furDark = Color.FromHtml("#5B3318");
        Color faceTan = Color.FromHtml("#DFB98A");

        // Legs & arms + nimble torso + curled tail
        HexMeshBuilder.AddBox(surf, new Vector3(-0.015f, 0.024f, 0.012f), new Vector3(0.014f, 0.046f, 0.014f), furMain, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.015f, 0.024f, 0.012f), new Vector3(0.014f, 0.046f, 0.014f), furMain, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.020f, 0.052f, -0.018f), new Vector3(0.013f, 0.042f, 0.013f), furMain, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.020f, 0.052f, -0.018f), new Vector3(0.013f, 0.042f, 0.013f), furMain, furDark);

        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.058f, 0.0f), new Vector3(0.036f, 0.048f, 0.034f), furMain, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.058f, -0.015f), new Vector3(0.024f, 0.034f, 0.010f), faceTan, faceTan);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.094f, -0.008f), new Vector3(0.032f, 0.030f, 0.030f), furMain, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.092f, -0.022f), new Vector3(0.024f, 0.020f, 0.010f), faceTan, faceTan);
        HexMeshBuilder.AddBox(surf, new Vector3(-0.020f, 0.096f, -0.006f), new Vector3(0.012f, 0.014f, 0.010f), faceTan, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.020f, 0.096f, -0.006f), new Vector3(0.012f, 0.014f, 0.010f), faceTan, furDark);

        // High arched tail
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.068f, 0.032f), new Vector3(0.010f, 0.010f, 0.038f), furDark, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.096f, 0.048f), new Vector3(0.010f, 0.048f, 0.010f), furDark, furDark);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.118f, 0.038f), new Vector3(0.010f, 0.010f, 0.022f), furMain, furDark);
    }

    private static void BuildJungleSnakeMesh(SurfaceTool surf)
    {
        Color scaleEmerald = Color.FromHtml("#3AA84E");
        Color scaleGold = Color.FromHtml("#D8B838");
        Color tongueRed = Color.FromHtml("#DF3838");

        // Articulated S-curved jungle serpent resting along ground (+Z to -Z head)
        ReadOnlySpan<(float X, float Z, float W, bool Gold)> segments =
        [
            (0.000f, -0.092f, 0.026f, false),
            (0.016f, -0.060f, 0.022f, true),
            (0.022f, -0.024f, 0.022f, false),
            (0.000f, 0.012f, 0.021f, true),
            (-0.020f, 0.048f, 0.018f, false),
            (-0.014f, 0.082f, 0.014f, true),
            (0.004f, 0.112f, 0.010f, false),
        ];
        foreach ((float x, float z, float w, bool gold) in segments)
        {
            Color segColor = gold ? scaleGold : scaleEmerald;
            HexMeshBuilder.AddBox(surf, new Vector3(x, 0.014f, z), new Vector3(w, 0.018f, 0.038f), segColor, scaleEmerald * 0.72f);
        }

        // Raised serpent head + flicking red tongue at -Z
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.024f, -0.106f), new Vector3(0.028f, 0.020f, 0.026f), scaleEmerald, scaleEmerald * 0.75f);
        HexMeshBuilder.AddBox(surf, new Vector3(0.0f, 0.022f, -0.126f), new Vector3(0.008f, 0.006f, 0.018f), tongueRed, tongueRed);
    }
}
