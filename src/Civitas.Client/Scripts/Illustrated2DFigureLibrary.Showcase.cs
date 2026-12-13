using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
    private static void DrawShowcaseAnadolu(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        c.FillShadowEllipse(0.0f, 0.30f, 0.56f, 0.08f, 0.44f);

        Color hullLight = Color.FromHtml("#64748B");
        Color hullDark = Color.FromHtml("#334155");
        Color deckTop = Color.FromHtml("#475569");
        Color deckStripe = Color.FromHtml("#E2E8F0");
        Color turkishRed = Color.FromHtml("#E30A17");

        // Waterline wake + carrier hull with signature ski-jump bow (+X right).
        c.FillCapsule(-0.48f, 0.22f, 0.50f, 0.22f, 0.032f, Color.FromHtml("#7DD3FC") with { A = 0.55f }, null, 0.0f);
        ReadOnlySpan<Vector2> hull =
        [
            new(-0.46f, 0.08f),
            new(0.32f, 0.08f),
            new(0.50f, -0.02f),
            new(0.46f, 0.19f),
            new(-0.42f, 0.20f),
        ];
        c.FillPolygon(hull, hullLight, hullDark, DarkInk, 0.016f);

        // Flight deck + centerline.
        ReadOnlySpan<Vector2> deck =
        [
            new(-0.48f, 0.02f),
            new(0.32f, 0.02f),
            new(0.51f, -0.05f),
            new(0.51f, 0.01f),
            new(0.32f, 0.08f),
            new(-0.48f, 0.08f),
        ];
        c.FillPolygon(deck, deckTop, hullDark, DarkInk, 0.014f);
        c.FillCapsule(-0.40f, 0.045f, 0.36f, 0.025f, 0.009f, deckStripe, null, 0.0f);

        // Starboard island superstructure + mast + crimson pennant.
        ReadOnlySpan<Vector2> island =
        [
            new(-0.16f, -0.18f),
            new(0.08f, -0.18f),
            new(0.11f, 0.02f),
            new(-0.18f, 0.02f),
        ];
        c.FillPolygon(island, Color.FromHtml("#94A3B8"), hullLight, DarkInk, 0.014f);
        c.DrawFactionPennant(-0.04f, -0.44f, -0.18f, turkishRed, pointRight: false);
    }

    private static void DrawShowcaseAltay(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        c.FillShadowEllipse(0.0f, 0.32f, 0.52f, 0.09f, 0.44f);

        Color armorLight = Color.FromHtml("#848B66");
        Color armorDark = Color.FromHtml("#4B5038");
        Color trackDark = Color.FromHtml("#26292E");
        Color steel = Color.FromHtml("#6E745B");
        Color turkishRed = Color.FromHtml("#E30A17");

        // Armored tracks.
        ReadOnlySpan<Vector2> tracks =
        [
            new(-0.44f, 0.14f),
            new(0.42f, 0.14f),
            new(0.48f, 0.24f),
            new(0.40f, 0.31f),
            new(-0.40f, 0.31f),
            new(-0.48f, 0.24f),
        ];
        c.FillPolygon(tracks, Color.FromHtml("#474D57"), trackDark, DarkInk, 0.016f);

        // Sloped composite hull.
        ReadOnlySpan<Vector2> hull =
        [
            new(-0.38f, 0.01f),
            new(0.28f, 0.01f),
            new(0.46f, 0.14f),
            new(-0.42f, 0.14f),
        ];
        c.FillPolygon(hull, armorLight, armorDark, DarkInk, 0.016f);

        // 120mm smoothbore barrel + bore evacuator.
        c.FillCapsule(0.12f, -0.11f, 0.56f, -0.12f, 0.022f, steel, DarkInk, 0.010f);
        c.FillCapsule(0.28f, -0.115f, 0.35f, -0.116f, 0.034f, armorLight, DarkInk, 0.008f);

        // Angular Altay turret.
        ReadOnlySpan<Vector2> turret =
        [
            new(-0.28f, -0.18f),
            new(0.10f, -0.19f),
            new(0.24f, -0.09f),
            new(0.18f, 0.01f),
            new(-0.30f, 0.01f),
        ];
        c.FillPolygon(turret, armorLight, armorDark, DarkInk, 0.016f);
        c.FillCircle(-0.08f, -0.09f, 0.065f, turkishRed, Color.FromHtml("#990710"), DarkInk, 0.008f);
        c.FillCircle(-0.08f, -0.09f, 0.028f, Color.FromHtml("#F8FAFC"), Color.FromHtml("#E2E8F0"), null, 0.0f);
    }

    private static void DrawShowcaseKaan(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        c.FillRadialGlow(0.0f, 0.0f, 0.52f, ringColor, 0.20f);

        Color airframeLight = Color.FromHtml("#94A3B8");
        Color airframeDark = Color.FromHtml("#475569");
        Color canopy = Color.FromHtml("#38BDF8");
        Color turkishRed = Color.FromHtml("#E30A17");

        // Top-down stealth fighter silhouette pointing upward.
        ReadOnlySpan<Vector2> wings =
        [
            new(0.00f, -0.52f),
            new(0.14f, -0.14f),
            new(0.50f, 0.14f),
            new(0.46f, 0.25f),
            new(0.15f, 0.20f),
            new(0.26f, 0.42f),
            new(0.10f, 0.45f),
            new(0.06f, 0.34f),
            new(-0.06f, 0.34f),
            new(-0.10f, 0.45f),
            new(-0.26f, 0.42f),
            new(-0.15f, 0.20f),
            new(-0.46f, 0.25f),
            new(-0.50f, 0.14f),
            new(-0.14f, -0.14f),
        ];
        c.FillPolygon(wings, airframeLight, airframeDark, DarkInk, 0.016f);

        // Bubble stealth canopy & crimson wing roundels.
        c.FillEllipse(0.0f, -0.19f, 0.048f, 0.135f, 0.0f, canopy, Color.FromHtml("#1D4ED8"), DarkInk, 0.010f);
        c.FillCircle(-0.28f, 0.12f, 0.046f, turkishRed, turkishRed, DarkInk, 0.007f);
        c.FillCircle(0.28f, 0.12f, 0.046f, turkishRed, turkishRed, DarkInk, 0.007f);
    }

    private static void DrawShowcaseBayraktar(FigureCanvas c, Color ringColor)
    {
        c.FillBoardgameCircleToken(ringColor);
        c.FillRadialGlow(0.0f, 0.0f, 0.50f, ringColor, 0.18f);

        Color bodyLight = Color.FromHtml("#CBD5E1");
        Color bodyDark = Color.FromHtml("#64748B");
        Color turkishRed = Color.FromHtml("#E30A17");

        // Long high-aspect-ratio straight UCAV wing.
        ReadOnlySpan<Vector2> wing =
        [
            new(-0.56f, -0.05f),
            new(0.56f, -0.05f),
            new(0.54f, 0.06f),
            new(-0.54f, 0.06f),
        ];
        c.FillPolygon(wing, bodyLight, bodyDark, DarkInk, 0.014f);

        // Twin tail booms + inverted-V tail.
        c.FillCapsule(-0.14f, 0.04f, -0.14f, 0.38f, 0.020f, bodyDark, DarkInk, 0.008f);
        c.FillCapsule(0.14f, 0.04f, 0.14f, 0.38f, 0.020f, bodyDark, DarkInk, 0.008f);
        ReadOnlySpan<Vector2> vTail =
        [
            new(-0.18f, 0.40f),
            new(0.00f, 0.24f),
            new(0.18f, 0.40f),
            new(0.14f, 0.45f),
            new(0.00f, 0.32f),
            new(-0.14f, 0.45f),
        ];
        c.FillPolygon(vTail, bodyLight, bodyDark, DarkInk, 0.012f);

        // Slender central fuselage + nose EO/IR gimbal ball + crimson wingtip accents.
        c.FillEllipse(0.0f, -0.08f, 0.055f, 0.28f, 0.0f, bodyLight, bodyDark, DarkInk, 0.014f);
        c.FillCircle(0.0f, -0.25f, 0.042f, Color.FromHtml("#1E293B"), Color.FromHtml("#0F172A"), DarkInk, 0.008f);
        c.FillCircle(-0.36f, 0.0f, 0.040f, turkishRed, turkishRed, null, 0.0f);
        c.FillCircle(0.36f, 0.0f, 0.040f, turkishRed, turkishRed, null, 0.0f);
    }
}
