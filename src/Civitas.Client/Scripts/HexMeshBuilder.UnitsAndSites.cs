using Civitas.Core.Units;
using Godot;

namespace Civitas.Client;

internal static partial class HexMeshBuilder
{
    public static void AddSpecializedUnitMarker(
        SurfaceTool shadedSurface,
        SurfaceTool emissiveSurface,
        PlanetaryUnitState unit,
        Vector3 basePos,
        bool isPlayerUnit)
    {
        ArgumentNullException.ThrowIfNull(shadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);
        ArgumentNullException.ThrowIfNull(unit);

        Color ringColor = isPlayerUnit
            ? CyanFaction
            : Color.FromHtml("#A64C44");
        Color ringDark = isPlayerUnit
            ? CyanDarkRim
            : Color.FromHtml("#662D28");

        AddFlatRing(emissiveSurface, basePos, 0.28f, 0.38f, basePos.Y + 0.022f, 18, ringColor);
        AddFlatRing(shadedSurface, basePos, 0.24f, 0.28f, basePos.Y + 0.022f, 18, ringDark);

        switch (unit.Kind)
        {
            case UnitKind.Warrior:
                AddWarriorFigure(shadedSurface, emissiveSurface, basePos, isPlayerUnit, ringColor);
                break;
            case UnitKind.SecretAgent:
                AddSecretAgentFigure(shadedSurface, emissiveSurface, basePos);
                break;
            case UnitKind.SecretPolice:
                AddSecretPoliceFigure(shadedSurface, emissiveSurface, basePos);
                break;
            case UnitKind.BorderGuard:
                AddBorderGuardFigure(shadedSurface, emissiveSurface, basePos, ringColor);
                break;
            case UnitKind.RoadBuilder:
                AddRoadBuilderFigure(shadedSurface, emissiveSurface, basePos);
                break;
            case UnitKind.Scout:
                AddSecretAgentFigure(shadedSurface, emissiveSurface, basePos);
                break;
            case UnitKind.ExplorerShip:
                AddRoadBuilderFigure(shadedSurface, emissiveSurface, basePos);
                break;
            case UnitKind.Envoy:
                AddSecretPoliceFigure(shadedSurface, emissiveSurface, basePos);
                break;
            case UnitKind.ReconAirship:
                AddBorderGuardFigure(shadedSurface, emissiveSurface, basePos, ringColor);
                break;
            default:
                AddSettlerWagon(shadedSurface, emissiveSurface, basePos);
                break;
        }
    }

    private static void AddWarriorFigure(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        bool isPlayerUnit,
        Color factionAccent)
    {
        Color stonePlinth = Color.FromHtml("#837E74");
        Color stoneBaseDark = Color.FromHtml("#5B5750");
        Color steelLight = Color.FromHtml("#8B939E");
        Color steelDark = Color.FromHtml("#575E68");
        Color bronzeTrim = Color.FromHtml("#A8834B");
        Color cloakCol = isPlayerUnit ? Color.FromHtml("#8E423C") : Color.FromHtml("#733430");
        Color shieldFace = isPlayerUnit ? Color.FromHtml("#3C7B87") : Color.FromHtml("#8E423C");

        // Grounded stone & bronze plinth
        AddTaperedFrustum(shaded, basePos + new Vector3(0.0f, 0.01f, 0.0f), 0.23f, 0.19f, 0.045f, 8, stonePlinth, stoneBaseDark);

        // Armored torso, pauldrons & crested sentinel helm
        AddTaperedFrustum(shaded, basePos + new Vector3(0.0f, 0.055f, 0.0f), 0.14f, 0.11f, 0.23f, 6, steelLight, cloakCol);
        AddBox(shaded, basePos + new Vector3(0.0f, 0.25f, 0.0f), new Vector3(0.24f, 0.06f, 0.14f), bronzeTrim, steelDark);
        AddCone(shaded, basePos + new Vector3(0.0f, 0.28f, 0.0f), 0.11f, 0.18f, 6, steelLight);
        AddBox(shaded, basePos + new Vector3(0.0f, 0.44f, 0.0f), new Vector3(0.04f, 0.07f, 0.14f), bronzeTrim, cloakCol);

        // Broad kite shield on left flank + spear shaft with bronze spearhead on right flank
        AddBox(shaded, basePos + new Vector3(-0.14f, 0.19f, 0.04f), new Vector3(0.045f, 0.21f, 0.16f), shieldFace, bronzeTrim);
        AddBox(shaded, basePos + new Vector3(-0.165f, 0.19f, 0.04f), new Vector3(0.020f, 0.055f, 0.055f), bronzeTrim, bronzeTrim);

        AddTaperedFrustum(shaded, basePos + new Vector3(0.15f, 0.05f, -0.02f), 0.018f, 0.014f, 0.46f, 5, WoodWarm, WoodDark);
        AddCone(shaded, basePos + new Vector3(0.15f, 0.51f, -0.02f), 0.032f, 0.09f, 4, steelLight);
        AddBox(emissive, basePos + new Vector3(0.0f, 0.50f, 0.0f), new Vector3(0.045f, 0.045f, 0.045f), factionAccent, factionAccent);
    }

    private static void AddSecretAgentFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 basePos)
    {
        Color cloakTop = Color.FromHtml("#444259");
        Color cloakDark = Color.FromHtml("#2B2A3A");
        Color visor = Color.FromHtml("#7D63A6");

        AddTaperedFrustum(shaded, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.14f, 0.14f, 6, cloakTop, cloakDark);
        AddCone(shaded, basePos + new Vector3(0.0f, 0.08f, 0.0f), 0.19f, 0.40f, 6, cloakTop);
        AddBox(emissive, basePos + new Vector3(0.0f, 0.34f, 0.0f), new Vector3(0.13f, 0.045f, 0.13f), visor, visor);
    }

    private static void AddSecretPoliceFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 basePos)
    {
        Color coatTop = Color.FromHtml("#374352");
        Color coatDark = Color.FromHtml("#252E38");
        Color brass = Color.FromHtml("#A8834B");

        AddTaperedFrustum(shaded, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.16f, 0.30f, 6, coatTop, coatDark);
        AddBox(shaded, basePos + new Vector3(0.0f, 0.35f, 0.0f), new Vector3(0.23f, 0.07f, 0.23f), brass, coatDark);
        AddBox(emissive, basePos + new Vector3(0.0f, 0.43f, 0.0f), new Vector3(0.09f, 0.06f, 0.09f), brass, brass);
    }

    private static void AddBorderGuardFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 basePos, Color factionAccent)
    {
        Color stoneTop = Color.FromHtml("#96938A");
        Color stoneSide = Color.FromHtml("#68655E");
        Color brass = Color.FromHtml("#A8834B");

        AddTaperedFrustum(shaded, basePos + new Vector3(0.0f, 0.02f, 0.0f), 0.20f, 0.16f, 0.38f, 6, stoneTop, stoneSide);
        AddBox(shaded, basePos + new Vector3(0.0f, 0.42f, 0.0f), new Vector3(0.30f, 0.06f, 0.30f), stoneTop, brass);
        AddBox(emissive, basePos + new Vector3(0.0f, 0.48f, 0.0f), new Vector3(0.12f, 0.07f, 0.12f), factionAccent, factionAccent);
    }

    private static void AddRoadBuilderFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 basePos)
    {
        Color brass = Color.FromHtml("#A8834B");
        Color darkIron = Color.FromHtml("#4A453F");
        Color lanternAmber = Color.FromHtml("#C49D4A");

        AddBox(shaded, basePos + new Vector3(0.0f, 0.12f, 0.0f), new Vector3(0.32f, 0.16f, 0.20f), brass, darkIron);
        AddBox(shaded, basePos + new Vector3(0.14f, 0.10f, 0.0f), new Vector3(0.12f, 0.14f, 0.26f), darkIron, WoodDark);
        AddBox(shaded, basePos + new Vector3(-0.08f, 0.26f, 0.0f), new Vector3(0.14f, 0.14f, 0.16f), brass, darkIron);
        AddBox(emissive, basePos + new Vector3(-0.08f, 0.36f, 0.0f), new Vector3(0.08f, 0.06f, 0.08f), lanternAmber, brass);
    }
}
