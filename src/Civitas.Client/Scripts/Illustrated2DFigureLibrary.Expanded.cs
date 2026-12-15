using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
    private static void DrawUnitScout(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color forestGreen = Color.FromHtml("#22C55E");
        Color forestDark = Color.FromHtml("#14532D");
        Color brassGold = Color.FromHtml("#FBBF24");
        Color brassDark = Color.FromHtml("#B45309");
        Color lensCyan = Color.FromHtml("#BAE6FD");

        // Compass rose behind spyglass
        c.FillStar(0.0f, -0.02f, 0.44f, 0.11f, 4, brassGold, brassDark, DarkInk, 0.012f);
        c.FillCircle(0.0f, -0.02f, 0.22f, forestGreen, forestDark, DarkInk, 0.014f);

        // Twin binoculars / spyglass silhouette + feathered ranger hood crest
        c.FillRoundBox(-0.14f, 0.04f, 0.10f, 0.21f, 0.03f, -0.25f, Color.FromHtml("#64748B"), Color.FromHtml("#1E293B"), DarkInk, 0.013f);
        c.FillRoundBox(0.14f, -0.02f, 0.10f, 0.21f, 0.03f, -0.25f, Color.FromHtml("#94A3B8"), Color.FromHtml("#334155"), DarkInk, 0.013f);
        c.FillCircle(-0.19f, 0.21f, 0.075f, lensCyan, ringColor, DarkInk, 0.010f);
        c.FillCircle(0.09f, 0.15f, 0.075f, lensCyan, ringColor, DarkInk, 0.010f);
    }

    private static void DrawUnitExplorerShip(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color woodLight = Color.FromHtml("#C27E42");
        Color woodDark = Color.FromHtml("#5C3317");
        Color sailCream = Color.FromHtml("#FFFDF6");
        Color sailShade = Color.FromHtml("#CBD5E1");
        Color waveBlue = Color.FromHtml("#38BDF8");

        // Ocean wave arc
        c.FillCapsule(-0.44f, 0.34f, 0.44f, 0.34f, 0.035f, waveBlue, DarkInk, 0.010f);

        // Tall caravel wooden hull
        ReadOnlySpan<Vector2> hull =
        [
            new(-0.42f, 0.14f),
            new(0.44f, 0.10f),
            new(0.30f, 0.31f),
            new(-0.28f, 0.31f),
        ];
        c.FillPolygon(hull, woodLight, woodDark, DarkInk, 0.016f);

        // Masts & billowing square sails
        c.FillCapsule(-0.08f, 0.12f, -0.08f, -0.44f, 0.018f, woodDark, DarkInk, 0.008f);
        c.FillCapsule(0.20f, 0.11f, 0.20f, -0.32f, 0.015f, woodDark, DarkInk, 0.008f);

        c.FillRoundBox(-0.06f, -0.18f, 0.17f, 0.15f, 0.03f, 0.0f, sailCream, sailShade, DarkInk, 0.013f);
        c.FillRoundBox(0.21f, -0.11f, 0.11f, 0.12f, 0.02f, 0.0f, sailCream, sailShade, DarkInk, 0.012f);
        c.FillRoundBox(-0.06f, -0.18f, 0.042f, 0.12f, 0.01f, 0.0f, ringColor, ringColor, null, 0.0f);
        c.DrawFactionPennant(-0.08f, -0.52f, -0.34f, ringColor, pointRight: true);
    }

    private static void DrawUnitEnvoy(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color parchment = Color.FromHtml("#FEF3C7");
        Color parchmentDark = Color.FromHtml("#D97706");
        Color sealRed = Color.FromHtml("#DC2626");
        Color sealDark = Color.FromHtml("#7F1D1D");
        Color gold = Color.FromHtml("#FBBF24");

        // Olive laurel arcs
        c.StrokeEllipse(0.0f, 0.04f, 0.42f, 0.36f, 0.035f, Color.FromHtml("#4ADE80"), -0.2f);

        // Royal diplomatic parchment scroll
        c.FillRoundBox(0.0f, 0.0f, 0.25f, 0.30f, 0.04f, -0.08f, parchment, Color.FromHtml("#E7D2A3"), DarkInk, 0.015f);
        c.FillCapsule(-0.27f, -0.30f, 0.23f, -0.34f, 0.040f, gold, DarkInk, 0.012f);
        c.FillCapsule(-0.23f, 0.34f, 0.27f, 0.30f, 0.040f, gold, DarkInk, 0.012f);

        // Ribbon & crimson wax seal with golden star
        c.FillCapsule(0.02f, -0.26f, 0.02f, 0.28f, 0.024f, ringColor, DarkInk, 0.008f);
        c.FillCircle(0.02f, 0.04f, 0.125f, sealRed, sealDark, DarkInk, 0.013f);
        c.FillStar(0.02f, 0.04f, 0.082f, 0.034f, 5, gold, parchmentDark, null, 0.0f);
    }

    private static void DrawUnitReconAirship(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color envelopeTop = Color.FromHtml("#F8FAFC");
        Color envelopeShade = Color.FromHtml("#94A3B8");
        Color finSlate = Color.FromHtml("#334155");
        Color brass = Color.FromHtml("#F59E0B");
        Color scanGlow = Color.FromHtml("#38BDF8");

        // Downward scan beam cone
        ReadOnlySpan<Vector2> scanCone = [new(-0.08f, 0.12f), new(0.08f, 0.12f), new(0.28f, 0.46f), new(-0.28f, 0.46f)];
        c.FillPolygon(scanCone, scanGlow with { A = 0.50f }, ringColor with { A = 0.18f }, null, 0.0f);

        // Tail fins
        ReadOnlySpan<Vector2> finTop = [new(-0.42f, -0.06f), new(-0.30f, -0.28f), new(-0.18f, -0.10f)];
        c.FillPolygon(finTop, finSlate, DarkInk, DarkInk, 0.012f);
        ReadOnlySpan<Vector2> finBot = [new(-0.42f, 0.02f), new(-0.30f, 0.20f), new(-0.18f, 0.06f)];
        c.FillPolygon(finBot, finSlate, DarkInk, DarkInk, 0.012f);

        // Dirigible zeppelin envelope & structural ribs
        c.FillEllipse(0.02f, -0.06f, 0.42f, 0.19f, -0.05f, envelopeTop, envelopeShade, DarkInk, 0.016f);
        c.FillCapsule(-0.12f, -0.22f, -0.10f, 0.11f, 0.012f, brass, null, 0.0f);
        c.FillCapsule(0.14f, -0.23f, 0.16f, 0.10f, 0.012f, brass, null, 0.0f);

        // Gondola cabin
        c.FillRoundBox(0.05f, 0.14f, 0.15f, 0.06f, 0.02f, -0.05f, finSlate, DarkInk, DarkInk, 0.012f);
        c.FillCircle(0.15f, 0.13f, 0.032f, scanGlow, ringColor, null, 0.0f);
    }

    private static void DrawSpaceSensorBuoy(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color metalLight = Color.FromHtml("#CBD5E1");
        Color metalDark = Color.FromHtml("#334155");
        Color panelBlue = Color.FromHtml("#2563EB");
        Color beaconCyan = Color.FromHtml("#67E8F9");

        // Concentric sonar pulse arcs
        c.StrokeEllipse(0.0f, -0.28f, 0.28f, 0.14f, 0.020f, beaconCyan with { A = 0.72f });
        c.StrokeEllipse(0.0f, -0.28f, 0.42f, 0.21f, 0.016f, ringColor with { A = 0.50f });

        // Phased solar wings + antenna mast
        c.FillRoundBox(-0.32f, 0.08f, 0.14f, 0.08f, 0.02f, 0.0f, panelBlue, Color.FromHtml("#1E3A8A"), DarkInk, 0.012f);
        c.FillRoundBox(0.32f, 0.08f, 0.14f, 0.08f, 0.02f, 0.0f, panelBlue, Color.FromHtml("#1E3A8A"), DarkInk, 0.012f);
        c.FillCapsule(0.0f, 0.36f, 0.0f, -0.26f, 0.022f, metalLight, DarkInk, 0.010f);

        // Hexagonal core & glowing sensor orb
        c.FillRoundBox(0.0f, 0.08f, 0.14f, 0.14f, 0.03f, 0.78f, metalLight, metalDark, DarkInk, 0.015f);
        c.FillRadialGlow(0.0f, -0.28f, 0.18f, beaconCyan, 0.75f);
        c.FillCircle(0.0f, -0.28f, 0.068f, Color.FromHtml("#ECFEFF"), beaconCyan, DarkInk, 0.010f);
    }

    private static void DrawSpaceMiningVessel(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);

        Color hullLight = Color.FromHtml("#94A3B8");
        Color hullDark = Color.FromHtml("#334155");
        Color amber = Color.FromHtml("#FB923C");
        Color amberDark = Color.FromHtml("#9A3412");
        Color rock = Color.FromHtml("#78716C");

        // Target asteroid chunk at bottom-right
        c.FillCircle(0.28f, 0.24f, 0.15f, rock, Color.FromHtml("#44403C"), DarkInk, 0.014f);

        // Industrial mining ship hull + amber ore hoppers
        c.FillRoundBox(-0.14f, -0.10f, 0.20f, 0.14f, 0.03f, 0.55f, hullLight, hullDark, DarkInk, 0.015f);
        c.FillRoundBox(-0.22f, -0.16f, 0.09f, 0.07f, 0.02f, 0.55f, amber, amberDark, DarkInk, 0.011f);

        // Forward cutter prongs & amber laser beam
        c.FillCapsule(-0.02f, -0.02f, 0.15f, 0.10f, 0.020f, hullLight, DarkInk, 0.009f);
        c.FillCapsule(-0.08f, 0.04f, 0.09f, 0.16f, 0.020f, hullLight, DarkInk, 0.009f);
        c.FillRadialGlow(0.19f, 0.15f, 0.15f, amber, 0.75f);
        c.FillCapsule(-0.02f, 0.00f, 0.21f, 0.17f, 0.016f, Color.FromHtml("#FEF08A"), null, 0.0f);
    }
}
