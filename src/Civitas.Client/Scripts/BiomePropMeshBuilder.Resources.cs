using Civitas.Core.Economy;
using Civitas.Core.Improvements;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal static partial class BiomePropMeshBuilder
{
    public static void AddResourceDepositProps(
        SurfaceTool glbShadedSurface,
        SurfaceTool proceduralShadedSurface,
        SurfaceTool emissiveSurface,
        TileResourceDeposit deposit,
        Vector3 tileTop,
        int seed,
        bool offsetFromCenter,
        Func<float, float, float>? sampleSurfaceHeight = null,
        PlanetBodyKind bodyKind = PlanetBodyKind.Terrestrial)
    {
        ArgumentNullException.ThrowIfNull(glbShadedSurface);
        ArgumentNullException.ThrowIfNull(proceduralShadedSurface);
        ArgumentNullException.ThrowIfNull(emissiveSurface);

        uint h = unchecked((uint)seed);
        float angle = (h & 0xFF) / 256.0f * MathF.Tau;
        Vector3 pos;
        if (offsetFromCenter)
        {
            float px = tileTop.X + (0.40f * MathF.Cos(angle));
            float pz = tileTop.Z + (0.36f * MathF.Sin(angle));
            float py = sampleSurfaceHeight is not null ? sampleSurfaceHeight(px, pz) : tileTop.Y;
            pos = new Vector3(px, py, pz);
        }
        else
        {
            pos = tileTop;
        }
        float scale = offsetFromCenter ? 0.72f : 1.0f;

        switch (deposit.Flavor)
        {
            case ResourceDepositFlavor.Whales:
                AddWaterSurfaceRings(proceduralShadedSurface, pos, 0.24f * scale, 0.34f * scale, Color.FromHtml("#5B9EB5"));
                break;
            case ResourceDepositFlavor.Sharks:
                AddWaterSurfaceRings(proceduralShadedSurface, pos, 0.18f * scale, 0.26f * scale, Color.FromHtml("#4B879E"));
                break;
            case ResourceDepositFlavor.TunaSchools:
                AddWaterSurfaceRings(proceduralShadedSurface, pos, 0.22f * scale, 0.32f * scale, Color.FromHtml("#5BA8BF"));
                break;
            case ResourceDepositFlavor.Fish:
                AddWaterSurfaceRings(proceduralShadedSurface, pos, 0.19f * scale, 0.28f * scale, Color.FromHtml("#62ADC2"));
                break;
            case ResourceDepositFlavor.Pearls:
                AddPearlsFigure(proceduralShadedSurface, emissiveSurface, pos);
                break;
            case ResourceDepositFlavor.Wheat:
                AddWheatFieldBase(glbShadedSurface, proceduralShadedSurface, pos, h, scale);
                break;
            case ResourceDepositFlavor.Cattle:
                AddPasturePaddockBase(glbShadedSurface, proceduralShadedSurface, pos, h, scale, includeWaterTrough: true);
                break;
            case ResourceDepositFlavor.Bananas:
                AddBananaCluster(proceduralShadedSurface, pos);
                break;
            case ResourceDepositFlavor.Dates:
                AddDatesBasket(proceduralShadedSurface, pos);
                break;
            case ResourceDepositFlavor.Grapes:
                AddGrapeVineyard(glbShadedSurface, proceduralShadedSurface, pos, h);
                break;
            case ResourceDepositFlavor.Gold:
                AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, Color.FromHtml("#9E9384"), Color.FromHtml("#F0C246"), scale);
                break;
            case ResourceDepositFlavor.Gems:
                if (bodyKind == PlanetBodyKind.DesertWorld)
                {
                    AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, new Color(1.62f, 1.16f, 0.88f), Color.FromHtml("#C87878"), scale, includeScree: false);
                }
                else
                {
                    AddCrystalCluster(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, Color.FromHtml("#D66890"), Color.FromHtml("#9B72CF"), scale);
                }
                break;
            case ResourceDepositFlavor.Spices:
                AddSpicesStall(proceduralShadedSurface, pos);
                break;
            case ResourceDepositFlavor.AncientRuins:
                AddAncientRuins(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, scale);
                break;
            case ResourceDepositFlavor.Iron:
                AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, Color.FromHtml("#8B95A1"), Color.FromHtml("#9DC2E6"), scale);
                break;
            case ResourceDepositFlavor.Stone:
                AddStoneQuarryBlocks(glbShadedSurface, proceduralShadedSurface, pos, h, scale, bodyKind == PlanetBodyKind.DesertWorld ? Color.FromHtml("#F0CCB4") : null);
                break;
            case ResourceDepositFlavor.Hardwood:
                AddHardwoodLogs(glbShadedSurface, proceduralShadedSurface, pos, h);
                break;
            case ResourceDepositFlavor.Coal:
                AddCoalMound(proceduralShadedSurface, emissiveSurface, pos, scale);
                break;
            case ResourceDepositFlavor.Oil:
                AddOilDerrickAndPool(proceduralShadedSurface, pos, scale);
                break;
            case ResourceDepositFlavor.Uranium:
                if (bodyKind == PlanetBodyKind.DesertWorld)
                {
                    AddOreOutcrop(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, new Color(1.58f, 1.14f, 0.86f), Color.FromHtml("#9CB868"), scale, includeScree: false);
                }
                else
                {
                    AddCrystalCluster(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos, h, Color.FromHtml("#8CC449"), Color.FromHtml("#B5E06C"), scale);
                }
                break;
            case ResourceDepositFlavor.GeothermalVent:
                AddGeothermalGeyser(glbShadedSurface, proceduralShadedSurface, emissiveSurface, pos);
                break;
            default:
                _ = TryAddExtraResourceDepositProps(glbShadedSurface, proceduralShadedSurface, emissiveSurface, deposit.Flavor, pos, h, scale, bodyKind);
                break;
        }
    }

    private static void AddWaterSurfaceRings(SurfaceTool shaded, Vector3 pos, float innerR, float outerR, Color ringColor)
    {
        HexMeshBuilder.AddFlatRing(shaded, pos, innerR, outerR, pos.Y + 0.014f, 16, ringColor);
        HexMeshBuilder.AddFlatRing(shaded, pos, innerR * 0.52f, innerR * 0.68f, pos.Y + 0.012f, 14, ringColor);
    }

    private static void AddWheatFieldBase(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash, float scale)
    {
        Color soilDark = Color.FromHtml("#7D5A2E");
        Color furrowWarm = Color.FromHtml("#9E773B");
        Color wheatGold = Color.FromHtml("#DFB442");
        Color wheatStem = Color.FromHtml("#B88E38");
        Color tieBand = Color.FromHtml("#7A5229");

        float fieldR = 0.44f * scale;
        // Organic tilled crop furrows growing straight out of the terrain (no flat disc base).
        for (int r = -2; r <= 2; r++)
        {
            float zOff = r * 0.13f * scale;
            float rowLen = MathF.Sqrt(MathF.Max(0.05f, (fieldR * fieldR * 0.85f) - (zOff * zOff))) * 1.55f;
            HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.010f, zOff), new Vector3(rowLen, 0.018f, 0.052f * scale), furrowWarm, soilDark);
        }

        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "wheat_sheaves_v1", pos, yaw, scale * 1.10f))
        {
            return;
        }

        float flip = (hash & 1) == 0 ? 1.0f : -1.0f;
        ReadOnlySpan<(float Dx, float Dz)> sheaves = [(-0.24f * scale, -0.18f * scale), (0.24f * scale, 0.18f * scale)];
        foreach ((float dx, float dz) in sheaves)
        {
            Vector3 sp = pos + new Vector3(dx * flip, 0.0f, dz);
            HexMeshBuilder.AddPrism(procShaded, sp, 0.075f * scale, 0.17f * scale, 5, wheatStem, wheatStem);
            HexMeshBuilder.AddBox(procShaded, sp + new Vector3(0.0f, 0.10f * scale, 0.0f), new Vector3(0.13f * scale, 0.032f * scale, 0.13f * scale), tieBand, tieBand);
            HexMeshBuilder.AddCone(procShaded, sp + new Vector3(0.0f, 0.16f * scale, 0.0f), 0.115f * scale, 0.14f * scale, 6, wheatGold);
        }
    }

    private static void AddPasturePaddockBase(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash, float scale, bool includeWaterTrough)
    {
        Color postWood = Color.FromHtml("#7B5434");
        Color railWood = Color.FromHtml("#966B44");
        Color hayGold = Color.FromHtml("#D6AF49");
        Color troughWater = Color.FromHtml("#3C92A8");

        float padR = 0.50f * scale;
        // Organic split-rail wooden paddock fence anchored directly into the natural grass terrain (no flat disc).
        const int posts = 6;
        float yawOffset = ((hash & 0x7) / 8.0f) * MathF.Tau;
        float fenceR = padR * 0.88f;
        Span<Vector3> postTops = stackalloc Vector3[posts];
        for (int i = 0; i < posts; i++)
        {
            float a = yawOffset + (i * (MathF.Tau / posts));
            Vector3 p = pos + new Vector3(fenceR * MathF.Cos(a), -0.01f, fenceR * MathF.Sin(a));
            postTops[i] = p;
            HexMeshBuilder.AddBox(procShaded, p + new Vector3(0.0f, 0.075f * scale, 0.0f), new Vector3(0.036f * scale, 0.16f * scale, 0.036f * scale), postWood, postWood);
        }

        for (int i = 0; i < posts; i++)
        {
            if (i == 0)
            {
                continue;
            }

            Vector3 a = postTops[i];
            Vector3 b = postTops[(i + 1) % posts];
            HexMeshBuilder.AddRibbonSegment(procShaded, a + new Vector3(0.0f, 0.115f * scale, 0.0f), b + new Vector3(0.0f, 0.115f * scale, 0.0f), 0.012f * scale, 0.022f * scale, railWood, postWood);
            HexMeshBuilder.AddRibbonSegment(procShaded, a + new Vector3(0.0f, 0.062f * scale, 0.0f), b + new Vector3(0.0f, 0.062f * scale, 0.0f), 0.012f * scale, 0.020f * scale, railWood, postWood);
        }

        Vector3 hayPos = pos + new Vector3(-0.24f * scale, 0.045f * scale, 0.22f * scale);
        HexMeshBuilder.AddBox(procShaded, hayPos, new Vector3(0.14f * scale, 0.075f * scale, 0.095f * scale), hayGold, railWood);

        if (includeWaterTrough)
        {
            Vector3 troughPos = pos + new Vector3(0.24f * scale, 0.032f * scale, -0.20f * scale);
            HexMeshBuilder.AddBox(procShaded, troughPos, new Vector3(0.15f * scale, 0.055f * scale, 0.078f * scale), postWood, postWood);
            HexMeshBuilder.AddBox(procShaded, troughPos + new Vector3(0.0f, 0.024f * scale, 0.0f), new Vector3(0.12f * scale, 0.020f * scale, 0.052f * scale), troughWater, troughWater);
        }

        _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "grass_tuft_v1", pos + new Vector3(0.20f * scale, 0.0f, 0.18f * scale), yawOffset, scale);
    }

    private static void AddPearlsFigure(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos)
    {
        Color shellOuter = Color.FromHtml("#A87F85");
        Color shellInner = Color.FromHtml("#D4CAC0");
        Color pearlGlow = Color.FromHtml("#F5F0E2");

        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.24f, pos.Y + 0.028f, 10, shellOuter);
        HexMeshBuilder.AddFlatDisc(shaded, pos, 0.18f, pos.Y + 0.036f, 10, shellInner);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.18f, -0.14f), new Vector3(0.30f, 0.20f, 0.055f), shellOuter, shellInner);
        HexMeshBuilder.AddFacetedCloudSphere(emissive, pos + new Vector3(0.0f, 0.11f, 0.02f), new Vector3(0.095f, 0.095f, 0.095f), 1, pearlGlow, shellInner);
    }

    private static void AddBananaCluster(SurfaceTool shaded, Vector3 pos)
    {
        Color bananaYellow = Color.FromHtml("#DFC44B");
        Color bananaWarm = Color.FromHtml("#B89B35");
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.07f, 0.24f, 0.05f), new Vector3(0.095f, 0.11f, 0.080f), bananaYellow, bananaWarm);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(-0.04f, 0.23f, -0.05f), new Vector3(0.085f, 0.10f, 0.075f), bananaYellow, bananaWarm);
    }

    private static void AddDatesBasket(SurfaceTool shaded, Vector3 pos)
    {
        Color basket = Color.FromHtml("#AB7E4A");
        Color datesAmber = Color.FromHtml("#7D4424");
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(-0.09f, 0.0f, 0.06f), 0.105f, 0.11f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.09f, 0.11f, 0.06f), 0.092f, 0.085f, 6, datesAmber);
        HexMeshBuilder.AddPrism(shaded, pos + new Vector3(0.11f, 0.0f, -0.06f), 0.095f, 0.10f, 6, basket, basket);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.11f, 0.10f, -0.06f), 0.080f, 0.075f, 6, datesAmber);
    }

    private static void AddGrapeVineyard(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash)
    {
        Color wood = Color.FromHtml("#8B6242");
        Color foliageTint = new(0.84f, 0.96f, 0.78f);
        Color grapePurple = Color.FromHtml("#814A8E");
        float baseYaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;

        for (int row = -1; row <= 1; row += 2)
        {
            float rz = row * 0.13f;
            AddTexturedColumn(glbShaded, pos + new Vector3(-0.18f, -0.01f, rz), pos + new Vector3(-0.18f, 0.21f, rz), 0.022f, 0.016f, 5, 0.0f, wood, wood.Darkened(0.2f), PropPbrLayer.WeatheredWood);
            AddTexturedColumn(glbShaded, pos + new Vector3(0.18f, -0.01f, rz), pos + new Vector3(0.18f, 0.21f, rz), 0.022f, 0.016f, 5, 0.0f, wood, wood.Darkened(0.2f), PropPbrLayer.WeatheredWood);
            AddTexturedColumn(glbShaded, pos + new Vector3(-0.20f, 0.19f, rz), pos + new Vector3(0.20f, 0.19f, rz), 0.016f, 0.016f, 5, 0.0f, wood, wood.Darkened(0.15f), PropPbrLayer.WeatheredWood);

            if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "fern_clump_v1", pos + new Vector3(-0.08f, 0.04f, rz), baseYaw + (row * 0.7f), 0.68f, foliageTint))
            {
                AddTexturedColumn(glbShaded, pos + new Vector3(-0.08f, 0.05f, rz), pos + new Vector3(-0.08f, 0.22f, rz), 0.085f, 0.045f, 6, 0.0f, foliageTint, foliageTint.Darkened(0.25f), PropPbrLayer.LushFoliage);
            }

            if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "fern_clump_v1", pos + new Vector3(0.08f, 0.04f, rz), baseYaw + 1.5f + (row * 0.7f), 0.68f, foliageTint))
            {
                AddTexturedColumn(glbShaded, pos + new Vector3(0.08f, 0.05f, rz), pos + new Vector3(0.08f, 0.22f, rz), 0.085f, 0.045f, 6, 0.0f, foliageTint, foliageTint.Darkened(0.25f), PropPbrLayer.LushFoliage);
            }

            HexMeshBuilder.AddBox(procShaded, pos + new Vector3(-0.08f, 0.12f, rz + 0.025f), new Vector3(0.052f, 0.072f, 0.048f), grapePurple, grapePurple.Darkened(0.22f));
            HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.08f, 0.12f, rz - 0.025f), new Vector3(0.052f, 0.072f, 0.048f), grapePurple, grapePurple.Darkened(0.22f));
        }
    }

    private static void AddOreOutcrop(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash, Color rock, Color vein, float scale, bool includeScree = true)
    {
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        string variant = (hash % 3u) switch
        {
            0u => "ore_outcrop_v1",
            1u => "ore_outcrop_v2",
            _ => "ore_outcrop_v3",
        };
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, emissive, variant, pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, scale * 1.18f, rock, vein))
        {
            if (includeScree)
            {
                _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(0.22f * scale * MathF.Cos(yaw), -0.01f, 0.22f * scale * MathF.Sin(yaw)), yaw + 1.1f, scale * 0.95f, rock);
            }
            return;
        }

        Color rockShade = rock.Darkened(0.24f);
        HexMeshBuilder.AddCone(procShaded, pos + new Vector3(-0.08f * scale, -0.01f, -0.06f * scale), 0.24f * scale, 0.36f * scale, 5, rock);
        HexMeshBuilder.AddCone(procShaded, pos + new Vector3(0.15f * scale, -0.01f, 0.11f * scale), 0.18f * scale, 0.26f * scale, 5, rockShade);
        HexMeshBuilder.AddCone(procShaded, pos + new Vector3(0.06f * scale, -0.01f, -0.16f * scale), 0.14f * scale, 0.20f * scale, 5, rock);

        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.04f * scale, 0.16f * scale, 0.08f * scale), new Vector3(0.10f * scale, 0.09f * scale, 0.10f * scale), vein, vein);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.14f * scale, 0.10f * scale, 0.04f * scale), new Vector3(0.085f * scale, 0.085f * scale, 0.085f * scale), vein, vein);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.14f * scale, 0.08f * scale, -0.02f * scale), new Vector3(0.075f * scale, 0.11f * scale, 0.070f * scale), vein, vein);
    }

    private static void AddCrystalCluster(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash, Color c1, Color c2, float scale)
    {
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        string variant = (hash & 1u) == 0u ? "crystal_outcrop_v1" : "crystal_outcrop_v2";
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, emissive, variant, pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, scale * 1.18f, Colors.White, c1))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(-0.20f * scale * MathF.Cos(yaw), -0.01f, -0.20f * scale * MathF.Sin(yaw)), yaw + 2.2f, scale * 0.90f);
            return;
        }

        Color rock = Color.FromHtml("#58616B");
        HexMeshBuilder.AddFacetedCloudSphere(procShaded, pos + new Vector3(0.0f, 0.02f * scale, 0.0f), new Vector3(0.20f * scale, 0.09f * scale, 0.18f * scale), 1, rock, rock.Darkened(0.22f));
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(-0.07f * scale, 0.02f * scale, -0.04f * scale), 0.085f * scale, 0.36f * scale, 5, c1);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.09f * scale, 0.02f * scale, 0.06f * scale), 0.072f * scale, 0.28f * scale, 5, c2);
        HexMeshBuilder.AddCone(emissive, pos + new Vector3(0.02f * scale, 0.02f * scale, 0.12f * scale), 0.060f * scale, 0.22f * scale, 4, c1);
    }

    private static void AddSpicesStall(SurfaceTool shaded, Vector3 pos)
    {
        Color crate = Color.FromHtml("#7A5233");
        Color crimson = Color.FromHtml("#C45245");
        Color saffron = Color.FromHtml("#DDA042");
        Color cinnamon = Color.FromHtml("#9E5E35");

        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.0f, 0.055f, 0.0f), new Vector3(0.36f, 0.10f, 0.22f), crate, crate);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(-0.11f, 0.10f, 0.0f), 0.075f, 0.10f, 6, crimson);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.0f, 0.10f, 0.0f), 0.075f, 0.115f, 6, saffron);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.11f, 0.10f, 0.0f), 0.075f, 0.095f, 6, cinnamon);
    }

    private static void AddAncientRuins(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos, uint hash, float scale)
    {
        Color stoneLight = Color.FromHtml("#C2B499");
        Color stoneDark = Color.FromHtml("#8C7E66");
        Color runeGlow = Color.FromHtml("#52C6D4");
        Color goldAura = Color.FromHtml("#E0B84C");

        HexMeshBuilder.AddFlatRing(emissive, pos, 0.28f * scale, 0.34f * scale, pos.Y + 0.016f, 12, goldAura with { A = 0.40f });
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        string variant = (hash & 1u) == 0u ? "antique_temple_ruins_v1" : "antique_columns_v2";
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, emissive, variant, pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, scale * 1.15f, Colors.White, runeGlow))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "bush_cluster_v1", pos + new Vector3(0.24f * scale * MathF.Cos(yaw), -0.01f, 0.24f * scale * MathF.Sin(yaw)), yaw + 0.9f, scale * 0.85f);
            return;
        }

        HexMeshBuilder.AddPrism(procShaded, pos + new Vector3(-0.16f * scale, -0.01f, -0.07f * scale), 0.058f * scale, 0.34f * scale, 8, stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(procShaded, pos + new Vector3(0.16f * scale, -0.01f, -0.07f * scale), 0.058f * scale, 0.34f * scale, 8, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.33f * scale, -0.07f * scale), new Vector3(0.42f * scale, 0.075f * scale, 0.115f * scale), stoneLight, stoneDark);
        HexMeshBuilder.AddPrism(procShaded, pos + new Vector3(-0.12f * scale, -0.01f, 0.14f * scale), 0.055f * scale, 0.18f * scale, 8, stoneLight, stoneDark);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(0.12f * scale, 0.12f * scale, 0.13f * scale), new Vector3(0.075f * scale, 0.24f * scale, 0.075f * scale), runeGlow, runeGlow);
    }

    private static void AddStoneQuarryBlocks(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash, float scale, Color? tintOverride = null)
    {
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "quarry_blocks_v1", pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, scale * 1.18f, tintOverride ?? Colors.White))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "scree_pebbles_v1", pos + new Vector3(0.24f * scale * MathF.Cos(yaw), -0.01f, 0.24f * scale * MathF.Sin(yaw)), yaw + 1.4f, scale * 0.90f, tintOverride ?? Colors.White);
            return;
        }

        Color stoneTop = Color.FromHtml("#AEB5BF");
        Color stoneSide = Color.FromHtml("#7B828C");
        Color timber = Color.FromHtml("#7D5636");

        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(-0.10f * scale, 0.085f * scale, 0.0f), new Vector3(0.22f * scale, 0.18f * scale, 0.22f * scale), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.14f * scale, 0.065f * scale, 0.08f * scale), new Vector3(0.17f * scale, 0.14f * scale, 0.17f * scale), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(-0.03f * scale, 0.22f * scale, 0.03f * scale), new Vector3(0.15f * scale, 0.12f * scale, 0.15f * scale), stoneTop, stoneSide);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.16f * scale, 0.20f * scale, -0.10f * scale), new Vector3(0.04f * scale, 0.28f * scale, 0.04f * scale), timber, timber);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.06f * scale, 0.33f * scale, -0.10f * scale), new Vector3(0.22f * scale, 0.036f * scale, 0.036f * scale), timber, timber);
    }

    private static void AddHardwoodLogs(SurfaceTool glbShaded, SurfaceTool procShaded, Vector3 pos, uint hash)
    {
        float yaw = ((hash >> 6) & 0xFFu) / 255.0f * MathF.Tau;
        if (PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "timber_camp_v1", pos + new Vector3(0.0f, -0.01f, 0.0f), yaw, 1.15f))
        {
            _ = PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "fern_clump_v1", pos + new Vector3(-0.20f * MathF.Cos(yaw), -0.01f, -0.20f * MathF.Sin(yaw)), yaw + 0.7f, 1.0f);
            return;
        }

        Color bark = Color.FromHtml("#5B3D28");
        Color cutEnd = Color.FromHtml("#C29D74");
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.048f, -0.06f), new Vector3(0.32f, 0.085f, 0.085f), bark, cutEnd);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.048f, 0.06f), new Vector3(0.32f, 0.085f, 0.085f), bark, cutEnd);
        HexMeshBuilder.AddBox(procShaded, pos + new Vector3(0.0f, 0.128f, 0.0f), new Vector3(0.29f, 0.080f, 0.080f), bark, cutEnd);
    }

    private static void AddCoalMound(SurfaceTool shaded, SurfaceTool emissive, Vector3 pos, float scale)
    {
        Color coalDark = Color.FromHtml("#262B33");
        Color coalFacet = Color.FromHtml("#3F4854");
        Color ember = Color.FromHtml("#D9722E");

        HexMeshBuilder.AddCone(shaded, pos, 0.26f * scale, 0.25f * scale, 6, coalDark);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.13f * scale, 0.0f, 0.09f * scale), 0.17f * scale, 0.17f * scale, 5, coalFacet);
        HexMeshBuilder.AddBox(emissive, pos + new Vector3(-0.06f * scale, 0.12f * scale, 0.07f * scale), new Vector3(0.065f * scale, 0.045f * scale, 0.065f * scale), ember, ember);
    }

    private static void AddOilDerrickAndPool(SurfaceTool shaded, Vector3 pos, float scale)
    {
        Color oilBlack = Color.FromHtml("#1D2127");
        Color steel = Color.FromHtml("#5C6670");
        Color accent = Color.FromHtml("#C69448");

        HexMeshBuilder.AddFlatDisc(shaded, pos + new Vector3(-0.07f * scale, 0.0f, 0.07f * scale), 0.24f * scale, pos.Y + 0.016f, 10, oilBlack);
        HexMeshBuilder.AddCone(shaded, pos + new Vector3(0.10f * scale, 0.0f, -0.06f * scale), 0.115f * scale, 0.36f * scale, 4, steel);
        HexMeshBuilder.AddBox(shaded, pos + new Vector3(0.10f * scale, 0.36f * scale, -0.06f * scale), new Vector3(0.20f * scale, 0.045f * scale, 0.06f * scale), accent, steel);
    }

    private static void AddGeothermalGeyser(SurfaceTool glbShaded, SurfaceTool procShaded, SurfaceTool emissive, Vector3 pos)
    {
        _ = procShaded;
        Color rim = Color.FromHtml("#9DA5AE");
        Color basalt = Color.FromHtml("#646D77");
        Color cyanGlow = Color.FromHtml("#52D6E6");

        if (!PropGlbMeshLibrary.AppendVariantToSurfaces(glbShaded, null, "boulder_outcrop_v1", pos + new Vector3(0.0f, -0.02f, 0.0f), 0.5f, 1.05f, rim))
        {
            AddRockyMoundBase(glbShaded, pos, 0.24f, 0.11f, rim, basalt, PropPbrLayer.GraniteRock, 909);
        }

        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(-0.06f, 0.04f, 0.02f), new Vector3(-0.18f, 1.0f, 0.10f).Normalized(), 0.068f, 0.24f, 5, cyanGlow, basalt);
        AddTexturedCrystalSpire(glbShaded, pos + new Vector3(0.08f, 0.03f, -0.04f), new Vector3(0.22f, 1.0f, -0.14f).Normalized(), 0.056f, 0.19f, 5, cyanGlow, basalt);
        HexMeshBuilder.AddFlatDisc(emissive, pos, 0.13f, pos.Y + 0.068f, 8, cyanGlow);
    }
}
