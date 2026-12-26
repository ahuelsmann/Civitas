using System.Globalization;
using Civitas.Core.City;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class CityMapSceneRenderer
{
    private static void AddRoadGeometry(
        SurfaceTool surface,
        Vector3 tileTop,
        HexEdgeMask connections,
        float elevationOffset,
        float thickness,
        bool withCurb)
    {
        float y = tileTop.Y + elevationOffset;
        var hub = new Vector3(tileTop.X, y, tileTop.Z);

        if (withCurb)
        {
            Color curbTop = Color.FromHtml("#94A3B8");
            Color curbSide = Color.FromHtml("#64748B");
            HexMeshBuilder.AddHexCap(surface, hub, radius: 0.285f, y - 0.006f, y + (thickness * 0.65f), curbTop, curbSide);
            foreach (HexDirection dir in HexDirectionExtensions.All)
            {
                if (!connections.HasEdge(dir))
                {
                    continue;
                }

                Vector3 edgeMid = tileTop + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
                HexMeshBuilder.AddRibbonSegment(surface, hub with { Y = y - 0.006f }, new Vector3(edgeMid.X, y - 0.006f, edgeMid.Z), halfWidth: 0.245f, thickness * 0.65f, curbTop, curbSide);
            }
        }

        HexMeshBuilder.AddHexCap(surface, hub, radius: 0.25f, y, y + thickness, AsphaltTop, AsphaltSide);
        HexMeshBuilder.AddFlatRing(surface, hub, 0.07f, 0.12f, y + thickness + 0.003f, 12, RoadStripeColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            Vector3 edgeMid = tileTop + HexGridLayout.GetEdgeMidpointOffset(dir, CityHexRadius);
            var end = new Vector3(edgeMid.X, y, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(surface, hub, end, halfWidth: 0.21f, thickness, AsphaltTop, AsphaltSide);

            Vector3 stripeStart = hub.Lerp(end, 0.20f);
            Vector3 stripeEnd = hub.Lerp(end, 0.94f);
            HexMeshBuilder.AddRibbonSegment(
                surface,
                new Vector3(stripeStart.X, y + thickness + 0.002f, stripeStart.Z),
                new Vector3(stripeEnd.X, y + thickness + 0.002f, stripeEnd.Z),
                halfWidth: 0.026f,
                thickness: 0.003f,
                RoadStripeColor,
                RoadStripeColor);
        }
    }

    private static void AddZonePad3D(SurfaceTool surface, Vector3 tileTop, CityZoneKind zone)
    {
        (Color top, Color side) = zone switch
        {
            CityZoneKind.Residential => (ResidentialTop, ResidentialSide),
            CityZoneKind.Commercial => (CommercialTop, CommercialSide),
            _ => (IndustrialTop, IndustrialSide),
        };

        HexMeshBuilder.AddHexCap(
            surface,
            tileTop,
            radius: CityHexRadius * 0.84f,
            yBottom: tileTop.Y,
            yTop: tileTop.Y + 0.026f,
            topColor: top,
            sideColor: side);
    }

    private static void AddZoneBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 tileTop,
        CityZoneKind zone,
        int level,
        int seed)
    {
        float baseY = tileTop.Y + 0.026f;
        var basePos = new Vector3(tileTop.X, baseY, tileTop.Z);

        if (level == 0)
        {
            AddPlannedDistrict(shaded, basePos, zone, heightScale: 1.0f);
            return;
        }

        if (zone == CityZoneKind.Residential)
        {
            AddResidentialBuildings3D(shaded, emissive, basePos, level, seed);
        }
        else if (zone == CityZoneKind.Commercial)
        {
            AddCommercialBuildings3D(shaded, emissive, basePos, level, seed);
        }
        else
        {
            AddIndustrialBuildings3D(shaded, emissive, basePos, level, seed);
        }
    }

    private static void AddPlannedDistrict(SurfaceTool surface, Vector3 position, CityZoneKind zone, float heightScale)
    {
        Color timber = Color.FromHtml("#64442F");
        Color plaster = Color.FromHtml("#E6C597");
        Color roof = Color.FromHtml("#BC5837");
        Color cloth = Color.FromHtml("#E9B849");
        Color clay = Color.FromHtml("#AB6950");

        switch (zone)
        {
            case CityZoneKind.Residential:
                foreach (float x in new[] { -0.22f, 0.22f })
                {
                    Vector3 home = position + new Vector3(x, 0.0f, 0.0f);
                    HexMeshBuilder.AddBox(surface, home + new Vector3(0.0f, 0.06f * heightScale, 0.0f),
                        new Vector3(0.26f, 0.12f * heightScale, 0.24f), plaster, plaster);
                    HexMeshBuilder.AddCone(surface, home + new Vector3(0.0f, 0.12f * heightScale, 0.0f),
                        0.18f, 0.10f * heightScale, 4, roof);
                }

                break;
            case CityZoneKind.Commercial:
                HexMeshBuilder.AddBox(surface, position + new Vector3(0.0f, 0.06f * heightScale, 0.0f),
                    new Vector3(0.38f, 0.12f * heightScale, 0.24f), timber, timber);
                HexMeshBuilder.AddBox(surface, position + new Vector3(0.0f, 0.14f * heightScale, 0.0f),
                    new Vector3(0.53f, 0.035f * heightScale, 0.36f), cloth, roof);
                HexMeshBuilder.AddBox(surface, position + new Vector3(0.0f, 0.166f * heightScale, 0.0f),
                    new Vector3(0.13f, 0.015f * heightScale, 0.36f), plaster, plaster);
                break;
            case CityZoneKind.Industrial:
                HexMeshBuilder.AddBox(surface, position + new Vector3(-0.15f, 0.045f * heightScale, 0.06f),
                    new Vector3(0.31f, 0.09f * heightScale, 0.25f), timber, timber);
                HexMeshBuilder.AddPrism(surface, position + new Vector3(0.18f, 0.0f, -0.10f),
                    0.14f, 0.19f * heightScale, 8, clay, clay);
                HexMeshBuilder.AddFlatRing(surface, position + new Vector3(0.18f, 0.0f, -0.10f),
                    0.052f, 0.10f, position.Y + (0.193f * heightScale), 8, timber);
                break;
        }
    }

    private static void AddResidentialBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        int level,
        int seed)
    {
        Color wallLight = Color.FromHtml("#F4EFE6");
        Color wallShade = Color.FromHtml("#D6CFC2");
        Color roofTerra = Color.FromHtml("#C85A3A");
        Color towerGlass = Color.FromHtml("#9AD8A5");
        Color windowGlow = Color.FromHtml("#FFE89E");

        if (level == 1)
        {
            ReadOnlySpan<(float Dx, float Dz)> cottages = [(-0.24f, -0.14f), (0.22f, 0.16f)];
            foreach ((float dx, float dz) in cottages)
            {
                Vector3 pos = basePos + new Vector3(dx, 0.0f, dz);
                HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.24f, 0.18f, 0.22f), wallLight, wallShade);
                HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.0f, 0.18f, 0.0f), 0.19f, 0.14f, 4, roofTerra);
                HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.0f, 0.09f, 0.0f), new Vector3(0.25f, 0.05f, 0.10f), windowGlow, windowGlow);
            }

            HexMeshBuilder.AddPineCluster(shaded, basePos + new Vector3(0.22f, 0.0f, -0.22f), seed, leaveCenterCorridorClear: true);
        }
        else if (level == 2)
        {
            ReadOnlySpan<(float Dx, float Dz, float H)> blocks = [(-0.22f, -0.10f, 0.38f), (0.24f, 0.12f, 0.30f)];
            foreach ((float dx, float dz, float h) in blocks)
            {
                Vector3 pos = basePos + new Vector3(dx, 0.0f, dz);
                HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, h * 0.5f, 0.0f), new Vector3(0.28f, h, 0.26f), wallLight, wallShade);
                HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, h + 0.025f, 0.0f), new Vector3(0.30f, 0.05f, 0.28f), roofTerra, roofTerra);
                HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.0f, h * 0.55f, 0.0f), new Vector3(0.29f, 0.05f, 0.16f), windowGlow, windowGlow);
            }
        }
        else
        {
            float mainH = 0.86f + (((seed & 3) * 0.05f));
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.08f, mainH * 0.5f, -0.04f), new Vector3(0.34f, mainH, 0.34f), wallLight, wallShade);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.08f, mainH + 0.08f, -0.04f), new Vector3(0.24f, 0.16f, 0.24f), towerGlass, wallShade);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.08f, mainH * 0.45f, -0.04f), new Vector3(0.35f, 0.06f, 0.26f), windowGlow, windowGlow);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.08f, mainH * 0.72f, -0.04f), new Vector3(0.35f, 0.06f, 0.26f), windowGlow, windowGlow);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.28f, 0.26f, 0.20f), new Vector3(0.22f, 0.52f, 0.22f), wallLight, wallShade);
        }
    }

    private static void AddCommercialBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        int level,
        int seed)
    {
        Color facade = Color.FromHtml("#D8E6F5");
        Color steel = Color.FromHtml("#4A698A");
        Color glass = Color.FromHtml("#38BDF8");
        Color neon = Color.FromHtml("#67E8F9");

        if (level == 1)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.16f, 0.10f, -0.10f), new Vector3(0.28f, 0.20f, 0.24f), facade, steel);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.16f, 0.22f, -0.10f), new Vector3(0.22f, 0.04f, 0.18f), neon, neon);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.22f, 0.09f, 0.18f), new Vector3(0.22f, 0.18f, 0.22f), facade, steel);
        }
        else if (level == 2)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, 0.24f, 0.0f), new Vector3(0.38f, 0.48f, 0.34f), glass, steel);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, 0.52f, 0.0f), new Vector3(0.28f, 0.08f, 0.24f), facade, steel);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, 0.30f, 0.0f), new Vector3(0.39f, 0.05f, 0.26f), neon, neon);
        }
        else
        {
            float spireH = 1.02f + (((seed & 3) * 0.06f));
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, spireH * 0.42f, 0.0f), new Vector3(0.40f, spireH * 0.84f, 0.40f), glass, steel);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, spireH * 0.90f, 0.0f), new Vector3(0.24f, spireH * 0.16f, 0.24f), facade, steel);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, spireH + 0.14f, 0.0f), new Vector3(0.04f, 0.28f, 0.04f), neon, neon);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, spireH * 0.56f, 0.0f), new Vector3(0.41f, 0.06f, 0.30f), neon, neon);
        }
    }

    private static void AddIndustrialBuildings3D(
        SurfaceTool shaded,
        SurfaceTool emissive,
        Vector3 basePos,
        int level,
        int seed)
    {
        Color brick = Color.FromHtml("#9A5B3A");
        Color iron = Color.FromHtml("#4B5563");
        Color steelRoof = Color.FromHtml("#94A3B8");
        Color furnace = Color.FromHtml("#FB923C");

        if (level == 1)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.08f, 0.10f, 0.04f), new Vector3(0.38f, 0.20f, 0.28f), steelRoof, brick);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(0.24f, 0.0f, -0.18f), 0.05f, 0.32f, 6, iron, iron);
        }
        else if (level == 2)
        {
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(-0.14f, 0.14f, 0.08f), new Vector3(0.34f, 0.28f, 0.30f), steelRoof, iron);
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.22f, 0.12f, -0.06f), new Vector3(0.26f, 0.24f, 0.28f), steelRoof, brick);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(-0.24f, 0.0f, -0.22f), 0.06f, 0.46f, 6, iron, iron);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(-0.14f, 0.14f, 0.24f), new Vector3(0.14f, 0.07f, 0.03f), furnace, furnace);
        }
        else
        {
            float stackH = 0.66f + (((seed & 3) * 0.05f));
            HexMeshBuilder.AddBox(shaded, basePos + new Vector3(0.0f, 0.20f, 0.10f), new Vector3(0.56f, 0.40f, 0.34f), steelRoof, iron);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(-0.22f, 0.0f, -0.22f), 0.13f, stackH, 8, steelRoof, brick);
            HexMeshBuilder.AddPrism(shaded, basePos + new Vector3(0.22f, 0.0f, -0.22f), 0.13f, stackH * 0.92f, 8, steelRoof, brick);
            HexMeshBuilder.AddBox(emissive, basePos + new Vector3(0.0f, 0.18f, 0.28f), new Vector3(0.28f, 0.10f, 0.03f), furnace, furnace);
        }
    }

    private static void AddZoneBuildings2D(SurfaceTool surface, Vector3 tileTop, CityZoneKind zone, int level)
    {
        if (level == 0)
        {
            AddPlannedDistrict(surface, tileTop with { Y = tileTop.Y + 0.018f }, zone, heightScale: 0.12f);
            return;
        }

        Color roofColor = zone switch
        {
            CityZoneKind.Residential => Color.FromHtml("#E9F7EF"),
            CityZoneKind.Commercial => Color.FromHtml("#EBF5FB"),
            _ => Color.FromHtml("#FEF9E7"),
        };

        float y = tileTop.Y + 0.015f;
        float size = 0.24f + (level * 0.08f);
        HexMeshBuilder.AddBox(surface, new Vector3(tileTop.X, y, tileTop.Z), new Vector3(size, 0.012f, size * 0.84f), roofColor, roofColor);

        Color pipColor = Color.FromHtml("#0F172A");
        for (int i = 0; i < level; i++)
        {
            float px = tileTop.X - 0.14f + (i * 0.14f);
            HexMeshBuilder.AddBox(surface, new Vector3(px, y + 0.010f, tileTop.Z + 0.32f), new Vector3(0.09f, 0.008f, 0.07f), pipColor, pipColor);
        }
    }

    private static void AddCityParkTrees3D(SurfaceTool shaded, Vector3 tileTop, int seed)
    {
        Color trunk = Color.FromHtml("#6B4226");
        Color canopyA = Color.FromHtml("#2E8B32");
        Color canopyB = Color.FromHtml("#3CA33F");

        uint hash = unchecked((uint)seed);
        int treeCount = 1 + (int)(hash & 1);
        for (int i = 0; i < treeCount; i++)
        {
            float ox = ((((hash >> (i * 4)) & 0x0F) / 15.0f) - 0.5f) * 0.72f;
            float oz = ((((hash >> ((i * 4) + 8)) & 0x0F) / 15.0f) - 0.5f) * 0.72f;
            float scale = 0.75f + (((hash >> (i + 16)) & 0x07) / 7.0f * 0.35f);
            Vector3 p = tileTop + new Vector3(ox, 0.0f, oz);
            HexMeshBuilder.AddPrism(shaded, p, 0.035f * scale, 0.10f * scale, 5, trunk, trunk);
            if (((hash >> (i + 20)) & 1) == 0)
            {
                HexMeshBuilder.AddCone(shaded, p + new Vector3(0.0f, 0.08f * scale, 0.0f), 0.14f * scale, 0.28f * scale, 6, canopyA);
                HexMeshBuilder.AddCone(shaded, p + new Vector3(0.0f, 0.22f * scale, 0.0f), 0.10f * scale, 0.22f * scale, 6, canopyB);
            }
            else
            {
                HexMeshBuilder.AddFacetedCloudSphere(shaded, p + new Vector3(0.0f, 0.20f * scale, 0.0f), new Vector3(0.14f, 0.13f, 0.14f) * scale, 1, canopyB, canopyA);
            }
        }
    }

    private static void AddLandmarkVisuals(
        SurfaceTool shaded3D,
        SurfaceTool dirtTrails3D,
        SurfaceTool emissive3D,
        SurfaceTool flat2D,
        Vector3 top3D,
        Vector3 top2D,
        int col,
        int row,
        CityLandmarkKind landmark,
        bool richDetails,
        bool isPreIndustrialEra,
        bool hasFireTech,
        CivitasModelLibrary models,
        Node3D modelsParent,
        Symbolic2DBadgeLibrary badges2D,
        Node3D badgesParent)
    {
        switch (landmark)
        {
            case CityLandmarkKind.TownHall:
                {
                    if (isPreIndustrialEra)
                    {
                        AddPreIndustrialClearingPad3D(dirtTrails3D, top3D);
                        Node3D? trellisCenterpiece = TrellisHeroDioramaBuilder.TryBuildCityUrSiedlungCenterpiece(
                            string.Create(CultureInfo.InvariantCulture, $"CityUrSiedlung_{col}_{row}"),
                            hasFireTech);
                        if (trellisCenterpiece is not null)
                        {
                            trellisCenterpiece.Position = top3D + new Vector3(0.0f, 0.022f, 0.0f);
                            modelsParent.AddChild(trellisCenterpiece);
                            break;
                        }
                    }

                    Color marble = Color.FromHtml("#F8FAFC");
                    Color stone = Color.FromHtml("#94A3B8");
                    Color domeGold = Color.FromHtml("#EAB308");
                    Color roofSlate = Color.FromHtml("#334155");
                    Color windowGlow = Color.FromHtml("#FFE89E");

                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.05f, 0.0f), new Vector3(0.76f, 0.10f, 0.72f), stone, roofSlate);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.56f, 0.24f, 0.50f), marble, stone);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.0f, 0.34f, 0.0f), 0.22f, 0.18f, 10, domeGold, stone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.52f, 0.0f), 0.20f, 0.22f, 10, domeGold);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.78f, 0.0f), new Vector3(0.03f, 0.22f, 0.03f), domeGold, stone);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.22f, 0.0f), new Vector3(0.58f, 0.06f, 0.34f), windowGlow, windowGlow);
                    }

                    break;
                }
            case CityLandmarkKind.Granary:
                {
                    Color siloWall = Color.FromHtml("#F1E7D2");
                    Color siloCap = Color.FromHtml("#D9A441");
                    Color barnWood = Color.FromHtml("#8C4A2B");
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(-0.22f, 0.0f, -0.10f), 0.16f, 0.44f, 10, siloCap, siloWall);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.22f, 0.0f, -0.10f), 0.16f, 0.44f, 10, siloCap, siloWall);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.14f, 0.18f), new Vector3(0.42f, 0.28f, 0.26f), siloCap, barnWood);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.14f, 0.32f), new Vector3(0.12f, 0.10f, 0.02f), Color.FromHtml("#FFE89E"), Color.FromHtml("#FFE89E"));
                    }

                    break;
                }
            case CityLandmarkKind.Marketplace:
                {
                    Color pavilion = Color.FromHtml("#F59E0B");
                    Color canopy = Color.FromHtml("#38BDF8");
                    Color baseStone = Color.FromHtml("#CBD5E1");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.76f, 0.12f, 0.66f), baseStone, AsphaltSide);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(-0.18f, 0.22f, -0.10f), new Vector3(0.26f, 0.18f, 0.24f), pavilion, baseStone);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.18f, 0.22f, 0.12f), new Vector3(0.26f, 0.18f, 0.24f), canopy, baseStone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.24f, 0.0f), 0.22f, 0.26f, 4, pavilion);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(-0.18f, 0.33f, -0.10f), new Vector3(0.10f, 0.04f, 0.10f), Color.FromHtml("#FDE68A"), Color.FromHtml("#FDE68A"));
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.18f, 0.33f, 0.12f), new Vector3(0.10f, 0.04f, 0.10f), SelectionCyan, SelectionCyan);
                    }

                    break;
                }
            case CityLandmarkKind.Barracks:
                {
                    Color wall = Color.FromHtml("#64748B");
                    Color dark = Color.FromHtml("#475569");
                    Color banner = Color.FromHtml("#EF4444");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.56f, 0.32f, 0.56f), wall, dark);
                    ReadOnlySpan<(float Dx, float Dz)> towers = [(-0.26f, -0.26f), (0.26f, -0.26f), (-0.26f, 0.26f), (0.26f, 0.26f)];
                    foreach ((float tx, float tz) in towers)
                    {
                        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(tx, 0.25f, tz), new Vector3(0.14f, 0.50f, 0.14f), wall, dark);
                    }

                    HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.44f, 0.0f), new Vector3(0.16f, 0.12f, 0.04f), banner, banner);
                    break;
                }
            case CityLandmarkKind.University:
                {
                    Color cream = Color.FromHtml("#F8FAFC");
                    Color copper = Color.FromHtml("#14B8A6");
                    Color stone = Color.FromHtml("#94A3B8");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.14f, 0.0f), new Vector3(0.68f, 0.28f, 0.54f), cream, stone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.28f, 0.0f), 0.24f, 0.24f, 8, copper);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.28f, 0.34f, -0.20f), new Vector3(0.12f, 0.68f, 0.12f), cream, stone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.28f, 0.68f, -0.20f), 0.09f, 0.16f, 4, copper);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.28f, 0.58f, -0.20f), new Vector3(0.13f, 0.07f, 0.13f), SelectionCyan, SelectionCyan);
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.15f, 0.0f), new Vector3(0.70f, 0.05f, 0.34f), Color.FromHtml("#FFE89E"), Color.FromHtml("#FFE89E"));
                    }

                    break;
                }
            case CityLandmarkKind.PowerPlant:
                {
                    Color concrete = Color.FromHtml("#94A3B8");
                    Color shadow = Color.FromHtml("#475569");
                    Color coil = Color.FromHtml("#22D3EE");
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.14f, 0.18f), new Vector3(0.62f, 0.28f, 0.28f), concrete, shadow);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(-0.20f, 0.0f, -0.18f), 0.18f, 0.62f, 10, concrete, shadow);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.20f, 0.0f, -0.18f), 0.18f, 0.62f, 10, concrete, shadow);
                    HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.30f, 0.18f), new Vector3(0.36f, 0.06f, 0.08f), coil, coil);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddFlatRing(emissive3D, top3D + new Vector3(-0.20f, 0.0f, -0.18f), 0.10f, 0.16f, top3D.Y + 0.625f, 10, coil);
                        HexMeshBuilder.AddFlatRing(emissive3D, top3D + new Vector3(0.20f, 0.0f, -0.18f), 0.10f, 0.16f, top3D.Y + 0.625f, 10, coil);
                    }

                    break;
                }
            case CityLandmarkKind.Spaceport:
                {
                    HexMeshBuilder.AddFlatRing(emissive3D, top3D, 0.64f, 0.76f, top3D.Y + 0.03f, 24, SelectionCyan);
                    Node3D? portModel = models.Instantiate(
                        CivitasModelKind.Spaceport,
                        string.Create(CultureInfo.InvariantCulture, $"CitySpaceport_{col}_{row}"),
                        top3D,
                        scale: 0.72f);
                    if (portModel is null)
                    {
                        Color pad = Color.FromHtml("#CBD5E1");
                        Color gantry = Color.FromHtml("#334155");
                        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.06f, 0.0f), new Vector3(0.78f, 0.12f, 0.78f), pad, gantry);
                        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(-0.22f, 0.40f, -0.22f), new Vector3(0.12f, 0.70f, 0.12f), pad, gantry);
                        HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.05f, 0.12f, 0.05f), 0.14f, 0.68f, 8, pad);
                    }
                    else
                    {
                        modelsParent.AddChild(portModel);
                    }

                    break;
                }
            case CityLandmarkKind.Library:
                {
                    Color marble = Color.FromHtml("#F1F5F9");
                    Color stone = Color.FromHtml("#94A3B8");
                    Color teal = Color.FromHtml("#0D9488");
                    Color gold = Color.FromHtml("#FDE68A");

                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.04f, 0.0f), new Vector3(0.72f, 0.08f, 0.64f), stone, AsphaltSide);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.58f, 0.24f, 0.48f), marble, stone);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(0.0f, 0.32f, 0.0f), 0.36f, 0.22f, 4, teal);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.20f, 0.0f), new Vector3(0.60f, 0.06f, 0.30f), gold, gold);
                    }

                    break;
                }
            case CityLandmarkKind.Workshop:
                {
                    Color brick = Color.FromHtml("#B45309");
                    Color timber = Color.FromHtml("#78350F");
                    Color slate = Color.FromHtml("#475569");
                    Color ember = Color.FromHtml("#FB923C");

                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(-0.06f, 0.14f, 0.04f), new Vector3(0.48f, 0.28f, 0.44f), brick, timber);
                    HexMeshBuilder.AddCone(shaded3D, top3D + new Vector3(-0.06f, 0.28f, 0.04f), 0.32f, 0.20f, 4, slate);
                    HexMeshBuilder.AddPrism(shaded3D, top3D + new Vector3(0.24f, 0.0f, -0.18f), 0.07f, 0.48f, 6, slate, timber);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.24f, 0.10f, 0.20f), new Vector3(0.20f, 0.20f, 0.20f), timber, brick);
                    HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(-0.06f, 0.12f, 0.27f), new Vector3(0.16f, 0.10f, 0.03f), ember, ember);
                    break;
                }
            case CityLandmarkKind.CityWall:
                {
                    Color wallLight = Color.FromHtml("#CBD5E1");
                    Color wallDark = Color.FromHtml("#475569");
                    Color wood = Color.FromHtml("#92400E");
                    Color torch = Color.FromHtml("#FBBF24");

                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.18f, 0.0f), new Vector3(0.76f, 0.36f, 0.28f), wallLight, wallDark);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(-0.32f, 0.26f, 0.0f), new Vector3(0.18f, 0.52f, 0.34f), wallLight, wallDark);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.32f, 0.26f, 0.0f), new Vector3(0.18f, 0.52f, 0.34f), wallLight, wallDark);
                    HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.12f, 0.13f), new Vector3(0.18f, 0.24f, 0.06f), wood, wallDark);
                    if (richDetails)
                    {
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(-0.32f, 0.55f, 0.0f), new Vector3(0.07f, 0.07f, 0.07f), torch, torch);
                        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.32f, 0.55f, 0.0f), new Vector3(0.07f, 0.07f, 0.07f), torch, torch);
                    }

                    break;
                }
        }

        // 2D flat pad + symbolic badge medallion
        Color pad2DColor = landmark == CityLandmarkKind.TownHall
            ? Color.FromHtml("#D6A84E")
            : Color.FromHtml("#334155");
        HexMeshBuilder.AddFlat2DHexTile(flat2D, top2D, CityHexRadius * 0.72f, top2D.Y + 0.015f, pad2DColor, (col * 31) ^ row);

        SymbolicBadgeKind badgeKind = landmark switch
        {
            CityLandmarkKind.TownHall => SymbolicBadgeKind.CityTownHall,
            CityLandmarkKind.Granary => SymbolicBadgeKind.CityGranary,
            CityLandmarkKind.Marketplace => SymbolicBadgeKind.CityMarketplace,
            CityLandmarkKind.Barracks => SymbolicBadgeKind.CityBarracks,
            CityLandmarkKind.University => SymbolicBadgeKind.CityUniversity,
            CityLandmarkKind.PowerPlant => SymbolicBadgeKind.CityPowerPlant,
            CityLandmarkKind.Spaceport => SymbolicBadgeKind.Spaceport,
            CityLandmarkKind.Library => SymbolicBadgeKind.CityLibrary,
            CityLandmarkKind.Workshop => SymbolicBadgeKind.CityWorkshop,
            CityLandmarkKind.CityWall => SymbolicBadgeKind.CityWall,
            _ => SymbolicBadgeKind.AncientCity,
        };

        Sprite3D? badge = badges2D.CreateMedallionSprite(
            badgeKind,
            string.Create(CultureInfo.InvariantCulture, $"CityBadge_{landmark}_{col}_{row}"),
            new Vector3(top2D.X, top2D.Y + 0.28f, top2D.Z),
            pixelSize: 0.0062f,
            renderPriority: 9);
        if (badge is not null)
        {
            badgesParent.AddChild(badge);
        }
    }

    private static void AddQueuedConstructionSite(
        SurfaceTool shaded3D,
        SurfaceTool emissive3D,
        SurfaceTool flat2D,
        SurfaceTool highlights,
        Vector3 top3D,
        Vector3 top2D,
        int col,
        int row,
        bool isActiveProject,
        bool isSymbolic2DMode,
        Symbolic2DBadgeLibrary badges2D,
        Node3D badgesParent)
    {
        Color padColor = Color.FromHtml("#475569");
        Color padSide = Color.FromHtml("#1E293B");
        Color timber = Color.FromHtml("#D97706");
        Color timberDark = Color.FromHtml("#78350F");
        Color lantern = isActiveProject ? Color.FromHtml("#22D3EE") : Color.FromHtml("#FBBF24");

        HexMeshBuilder.AddHexCap(shaded3D, top3D, CityHexRadius * 0.72f, top3D.Y, top3D.Y + 0.03f, padColor, padSide);
        ReadOnlySpan<(float Dx, float Dz)> posts = [(-0.26f, -0.22f), (0.26f, -0.22f), (-0.26f, 0.22f), (0.26f, 0.22f)];
        foreach ((float dx, float dz) in posts)
        {
            HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(dx, 0.18f, dz), new Vector3(0.05f, 0.34f, 0.05f), timber, timberDark);
        }

        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.34f, -0.22f), new Vector3(0.58f, 0.045f, 0.05f), timber, timberDark);
        HexMeshBuilder.AddBox(shaded3D, top3D + new Vector3(0.0f, 0.34f, 0.22f), new Vector3(0.58f, 0.045f, 0.05f), timber, timberDark);
        HexMeshBuilder.AddBox(emissive3D, top3D + new Vector3(0.0f, 0.39f, 0.0f), new Vector3(0.10f, 0.08f, 0.10f), lantern, lantern);

        float ringY = isSymbolic2DMode ? top2D.Y + 0.026f : top3D.Y + 0.031f;
        Color ringColor = isActiveProject ? new Color(0.18f, 0.90f, 1.0f, 0.92f) : new Color(0.98f, 0.72f, 0.20f, 0.86f);
        HexMeshBuilder.AddHexHighlightRing(
            highlights,
            new Vector3(top3D.X, ringY, top3D.Z),
            CityHexRadius * 0.89f,
            CityHexRadius * 0.79f,
            ringY,
            ringColor);

        HexMeshBuilder.AddFlat2DHexTile(flat2D, top2D, CityHexRadius * 0.70f, top2D.Y + 0.015f, Color.FromHtml("#45341A"), (col * 41) ^ row);
        Sprite3D? badge = badges2D.CreateMedallionSprite(
            SymbolicBadgeKind.CityConstruction,
            string.Create(CultureInfo.InvariantCulture, $"CityQueued_{col}_{row}"),
            new Vector3(top2D.X, top2D.Y + 0.28f, top2D.Z),
            pixelSize: 0.0058f,
            renderPriority: 9);
        if (badge is not null)
        {
            badgesParent.AddChild(badge);
        }
    }
}
