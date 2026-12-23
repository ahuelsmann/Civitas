using System.Globalization;
using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class TurkeyEasterEggBuilder
{
    internal const string AirVehicleHoverShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float hover_speed = 2.1;
        uniform float hover_amp = 0.032;
        uniform float bank_amp = 0.075;
        uniform float phase_offset = 0.0;
        uniform float uv_scale = 3.4;
        uniform float normal_strength = 0.62;
        uniform sampler2D albedo_tex : source_color, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D normal_tex : hint_normal, filter_linear_mipmap_anisotropic, repeat_enable;
        uniform sampler2D orm_tex : filter_linear_mipmap_anisotropic, repeat_enable;

        varying vec4 v_color;
        varying vec3 v_local_pos;
        varying vec3 v_local_normal;
        varying float v_roll;

        void vertex()
        {
            v_color = COLOR;
            v_local_pos = VERTEX;
            v_local_normal = NORMAL;

            float t = mod(TIME, 3600.0);
            float bob = sin(t * hover_speed + phase_offset) * hover_amp;
            float roll = sin(t * (hover_speed * 0.72) + phase_offset * 1.3) * bank_amp;
            v_roll = roll;
            float c = cos(roll);
            float s = sin(roll);

            // Roll gently around local fuselage forward axis (+X) while hovering.
            float rz = VERTEX.z * c - VERTEX.y * s;
            float ry = VERTEX.z * s + VERTEX.y * c;
            VERTEX.z = rz;
            VERTEX.y = ry + bob;

            float nz = NORMAL.z * c - NORMAL.y * s;
            float ny = NORMAL.z * s + NORMAL.y * c;
            NORMAL = normalize(vec3(NORMAL.x, ny, nz));
        }

        vec3 unpack_normal(vec2 uv)
        {
            vec3 n = texture(normal_tex, uv).xyz * 2.0 - 1.0;
            n.xy *= normal_strength;
            return normalize(n);
        }

        void fragment()
        {
            vec3 blend = abs(normalize(v_local_normal));
            blend = pow(blend, vec3(4.0));
            blend /= max(blend.x + blend.y + blend.z, 1e-4);

            vec2 uv_x = v_local_pos.zy * uv_scale;
            vec2 uv_y = v_local_pos.xz * uv_scale;
            vec2 uv_z = v_local_pos.xy * uv_scale;

            vec3 tex_albedo =
                texture(albedo_tex, uv_x).rgb * blend.x +
                texture(albedo_tex, uv_y).rgb * blend.y +
                texture(albedo_tex, uv_z).rgb * blend.z;
            vec3 tex_orm =
                texture(orm_tex, uv_x).rgb * blend.x +
                texture(orm_tex, uv_y).rgb * blend.y +
                texture(orm_tex, uv_z).rgb * blend.z;

            vec3 nx = unpack_normal(uv_x);
            vec3 ny = unpack_normal(uv_y);
            vec3 nz = unpack_normal(uv_z);
            vec3 n_geom = normalize(v_local_normal);
            vec3 world_triplanar =
                vec3(n_geom.x, nx.y + n_geom.y, nx.x + n_geom.z) * blend.x +
                vec3(ny.x + n_geom.x, n_geom.y, ny.y + n_geom.z) * blend.y +
                vec3(nz.x + n_geom.x, nz.y + n_geom.y, n_geom.z) * blend.z;
            vec3 perturbed_rest = normalize(mix(n_geom, normalize(world_triplanar), 0.72));
            float rc = cos(v_roll);
            float rs = sin(v_roll);
            vec3 perturbed_local = vec3(
                perturbed_rest.x,
                perturbed_rest.z * rs + perturbed_rest.y * rc,
                perturbed_rest.z * rc - perturbed_rest.y * rs);
            NORMAL = normalize((VIEW_MATRIX * (MODEL_MATRIX * vec4(perturbed_local, 0.0))).xyz);

            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            bool is_burner = v_color.r > 0.78 && v_color.g > 0.44 && v_color.b < 0.36;
            bool is_canopy = v_color.b > v_color.r + 0.14 && v_color.g > v_color.r + 0.06;

            if (is_burner)
            {
                float t = mod(TIME, 3600.0);
                float pulse = 1.45 + 0.38 * sin(t * 11.0 + phase_offset);
                ALBEDO = base_lin;
                ROUGHNESS = 0.25;
                METALLIC = 0.10;
                EMISSION = base_lin * pulse;
            }
            else if (is_canopy)
            {
                ALBEDO = base_lin;
                ROUGHNESS = 0.16;
                METALLIC = 0.64;
                SPECULAR = 0.74;
                AO = 0.92;
            }
            else
            {
                ALBEDO = base_lin * mix(vec3(1.0), tex_albedo, 0.78);
                AO = mix(1.0, tex_orm.r, 0.55);
                ROUGHNESS = clamp(tex_orm.g, 0.34, 0.84);
                METALLIC = clamp(tex_orm.b, 0.14, 0.55);
                SPECULAR = 0.32;
            }
        }
        """;

    public readonly record struct TurkishVehicleCoords(
        HexCoord? AnadoluCarrier,
        HexCoord? AltayTank,
        HexCoord? KaanFighter,
        HexCoord? BayraktarDrone);

    public static TurkishVehicleCoords FindTurkishVehicleCoords(PlanetTurnSession session, PlanetMap planetMap)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);

        HexMapDimensions dims = session.Dimensions;
        var occupied = new HashSet<HexCoord> { planetMap.StartingSettlerCoord };
        if (planetMap.SampleCrossingCoord is { } crossing)
        {
            occupied.Add(crossing);
        }

        foreach (int tileIndex in session.Settlements.Keys)
        {
            occupied.Add(HexCoord.FromOffset(tileIndex % dims.Width, tileIndex / dims.Width));
        }

        foreach (var site in session.Sites.AllSites)
        {
            occupied.Add(site.Position);
        }

        foreach (var unit in session.Units)
        {
            if (unit.IsAlive)
            {
                occupied.Add(unit.Position);
            }
        }

        HexCoord? anadolu = PickAnadoluWaterCoord(session, occupied);
        if (anadolu.HasValue)
        {
            occupied.Add(anadolu.Value);
        }

        HexCoord? altay = PickAnatoliaLandCoord(session, occupied, targetLonDeg: 33.0, targetLatDeg: 39.2, allowHills: true);
        if (altay.HasValue)
        {
            occupied.Add(altay.Value);
        }

        HexCoord? kaan = PickAnatoliaLandCoord(session, occupied, targetLonDeg: 37.2, targetLatDeg: 39.5, allowHills: true);
        if (kaan.HasValue)
        {
            occupied.Add(kaan.Value);
        }

        HexCoord? bayraktar = PickBayraktarCoordNearCarrier(session, occupied, anadolu);
        return new TurkishVehicleCoords(anadolu, altay, kaan, bayraktar);
    }

    internal static ShaderMaterial CreateAirHoverMaterial(Shader shader, float hoverSpeed, float hoverAmp, float bankAmp, float phaseOffset)
    {
        UnitPbrMaterialLibrary.UnitGpuTextureSet stealthTex = UnitPbrMaterialLibrary.GetTextureSet(UnitMaterialClass.StealthComposite);
        var material = new ShaderMaterial
        {
            Shader = shader,
        };
        material.SetShaderParameter("hover_speed", hoverSpeed);
        material.SetShaderParameter("hover_amp", hoverAmp);
        material.SetShaderParameter("bank_amp", bankAmp);
        material.SetShaderParameter("phase_offset", phaseOffset);
        material.SetShaderParameter("uv_scale", 3.4f);
        material.SetShaderParameter("normal_strength", 0.62f);
        material.SetShaderParameter("albedo_tex", stealthTex.Albedo);
        material.SetShaderParameter("normal_tex", stealthTex.Normal);
        material.SetShaderParameter("orm_tex", stealthTex.Orm);
        return material;
    }

    private static HexCoord? PickAnadoluWaterCoord(
        PlanetTurnSession session,
        HashSet<HexCoord> occupied)
    {
        HexMapDimensions dims = session.Dimensions;
        (double minColD, double minRowD) = PlanetMapGenerator.ProjectEarthLonLatToOffset(23.5, 37.5, dims);
        (double maxColD, double maxRowD) = PlanetMapGenerator.ProjectEarthLonLatToOffset(32.5, 33.0, dims);
        (int targetCol, int targetRow) = ProjectLonLatToHexOffset(26.5, 35.8, dims);
        int minCol = (int)Math.Floor(minColD - 0.5);
        int maxCol = (int)Math.Ceiling(maxColD);
        int minRow = (int)Math.Floor(minRowD);
        int maxRow = (int)Math.Ceiling(maxRowD);

        HexCoord? bestCoord = null;
        int bestScore = int.MinValue;

        for (int row = Math.Max(0, minRow); row <= Math.Min(dims.Height - 1, maxRow); row++)
        {
            for (int col = minCol; col <= maxCol; col++)
            {
                int cCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : Math.Clamp(col, 0, dims.Width - 1);
                HexCoord coord = HexCoord.FromOffset(cCol, row);
                if (occupied.Contains(coord))
                {
                    continue;
                }

                TerrainKind terrain = session.GetTerrain(cCol, row);
                if (!terrain.IsWaterTerrain())
                {
                    continue;
                }

                bool touchesLand = false;
                foreach (HexDirection dir in HexDirectionExtensions.All)
                {
                    if (dims.TryResolveNeighbor(coord, dir, out HexCoord nb) && !session.GetTerrain(nb).IsWaterTerrain())
                    {
                        touchesLand = true;
                        break;
                    }
                }

                int score = (terrain == TerrainKind.Coast ? 40 : 10) + (touchesLand ? 50 : 0);
                // Prefer classic Aegean/Eastern Med waters right south-west of Turkey.
                score -= Math.Abs(cCol - targetCol) * 2;
                score -= Math.Abs(row - targetRow) * 3;

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCoord = coord;
                }
            }
        }

        if (bestCoord.HasValue)
        {
            return bestCoord.Value;
        }

        return PickNearestMatchingCoord(
            session,
            occupied,
            targetCol,
            targetRow,
            maxRadius: 12,
            static t => t.IsWaterTerrain());
    }

    private static HexCoord? PickAnatoliaLandCoord(
        PlanetTurnSession session,
        HashSet<HexCoord> occupied,
        double targetLonDeg,
        double targetLatDeg,
        bool allowHills)
    {
        HexMapDimensions dims = session.Dimensions;
        (double minColD, double minRowD) = PlanetMapGenerator.ProjectEarthLonLatToOffset(26.5, 41.6, dims);
        (double maxColD, double maxRowD) = PlanetMapGenerator.ProjectEarthLonLatToOffset(44.2, 36.2, dims);
        (int scaledTargetCol, int scaledTargetRow) = ProjectLonLatToHexOffset(targetLonDeg, targetLatDeg, dims);
        int minCol = (int)Math.Floor(minColD - 0.5);
        int maxCol = (int)Math.Ceiling(maxColD);
        int minRow = (int)Math.Floor(minRowD);
        int maxRow = (int)Math.Ceiling(maxRowD);

        HexCoord? bestCoord = null;
        int bestScore = int.MinValue;

        for (int row = Math.Max(0, minRow); row <= Math.Min(dims.Height - 1, maxRow); row++)
        {
            for (int col = minCol; col <= maxCol; col++)
            {
                int cCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(col) : Math.Clamp(col, 0, dims.Width - 1);
                HexCoord coord = HexCoord.FromOffset(cCol, row);
                if (occupied.Contains(coord))
                {
                    continue;
                }

                TerrainKind terrain = session.GetTerrain(cCol, row);
                if (!terrain.IsPassableByLandUnit() || terrain is TerrainKind.Mountain or TerrainKind.Volcano)
                {
                    continue;
                }

                if (!allowHills && terrain == TerrainKind.Hills)
                {
                    continue;
                }

                int score = terrain == TerrainKind.Hills ? 10 : 30;
                score -= (Math.Abs(cCol - scaledTargetCol) * 4) + (Math.Abs(row - scaledTargetRow) * 5);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCoord = coord;
                }
            }
        }

        if (bestCoord.HasValue)
        {
            return bestCoord.Value;
        }

        return PickNearestMatchingCoord(
            session,
            occupied,
            scaledTargetCol,
            scaledTargetRow,
            maxRadius: 10,
            static t => t.IsPassableByLandUnit() && t is not (TerrainKind.Mountain or TerrainKind.Volcano));
    }

    private static HexCoord? PickBayraktarCoordNearCarrier(
        PlanetTurnSession session,
        HashSet<HexCoord> occupied,
        HexCoord? carrierCoordOrNull)
    {
        HexMapDimensions dims = session.Dimensions;
        HexCoord? bestCoord = null;
        int bestScore = int.MinValue;

        if (carrierCoordOrNull is { } carrierCoord)
        {
            for (int d = 0; d < 6; d++)
            {
                if (!dims.TryResolveNeighbor(carrierCoord, (HexDirection)d, out HexCoord nb))
                {
                    continue;
                }

                if (occupied.Contains(nb))
                {
                    continue;
                }

                TerrainKind t = session.GetTerrain(nb);
                int score = t.IsWaterTerrain() ? 15 : (t.IsPassableByLandUnit() ? 45 : 5);
                if (score > bestScore)
                {
                    bestScore = score;
                    bestCoord = nb;
                }
            }
        }

        if (bestCoord.HasValue)
        {
            return bestCoord.Value;
        }

        return PickAnatoliaLandCoord(session, occupied, targetLonDeg: 29.0, targetLatDeg: 38.0, allowHills: true);
    }

    private static (int Col, int Row) ProjectLonLatToHexOffset(double lonDeg, double latDeg, HexMapDimensions dims)
    {
        (double colD, double rowD) = PlanetMapGenerator.ProjectEarthLonLatToOffset(lonDeg, latDeg, dims);
        var worldPos = new Vector3((float)colD * MathF.Sqrt(3.0f), 0.0f, (float)rowD * 1.5f);
        (int hexCol, int hexRow) = HexGridLayout.WorldToHex(worldPos).ToOffset();
        int clampedRow = Math.Clamp(hexRow, 0, dims.Height - 1);
        int wrappedCol = dims.WrapsEastWest ? dims.WrapOffsetColumn(hexCol) : Math.Clamp(hexCol, 0, dims.Width - 1);
        return (wrappedCol, clampedRow);
    }

    private static HexCoord? PickNearestMatchingCoord(
        PlanetTurnSession session,
        HashSet<HexCoord> occupied,
        int centerCol,
        int centerRow,
        int maxRadius,
        Func<TerrainKind, bool> predicate)
    {
        HexMapDimensions dims = session.Dimensions;
        for (int radius = 0; radius <= maxRadius; radius++)
        {
            for (int dr = -radius; dr <= radius; dr++)
            {
                int row = centerRow + dr;
                if (row < 0 || row >= dims.Height)
                {
                    continue;
                }

                for (int dc = -radius; dc <= radius; dc++)
                {
                    int col = dims.WrapsEastWest
                        ? dims.WrapOffsetColumn(centerCol + dc)
                        : Math.Clamp(centerCol + dc, 0, dims.Width - 1);
                    HexCoord coord = HexCoord.FromOffset(col, row);
                    if (!occupied.Contains(coord) && predicate(session.GetTerrain(col, row)))
                    {
                        return coord;
                    }
                }
            }
        }

        return null;
    }

    internal static ArrayMesh BuildAnadoluCarrierMesh()
    {
        using var b = new UnitFigureMeshBuilder.MultiSurfacePbrMesh();
        SurfaceTool armor = b.GetSurface(UnitMaterialClass.ArmoredHull);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool stealth = b.GetSurface(UnitMaterialClass.StealthComposite);
        SurfaceTool wake = b.GetSurface(UnitMaterialClass.UniformCloth);

        Color wakeFoam = Color.FromHtml("#CFE5EC");
        Color hullLower = Color.FromHtml("#3C444F");
        Color hullUpper = Color.FromHtml("#5B6573");
        Color deckAsphalt = Color.FromHtml("#464D57");
        Color deckLine = Color.FromHtml("#E6E8ED");
        Color islandLight = Color.FromHtml("#737E8E");
        Color mastMetal = Color.FromHtml("#BAC4D0");
        Color brassTrim = Color.FromHtml("#B8914E");
        Color radarDark = Color.FromHtml("#2F3640");
        Color windowGlow = Color.FromHtml("#7AD9F5");
        Color turkishRed = TurkishFlagCrimson;
        Color turkishWhite = Color.FromHtml("#F5F6F8");

        // Wake collar & lower waterline plinth.
        HexMeshBuilder.AddFlatRing(wake, Vector3.Zero, 0.31f, 0.38f, 0.024f, 20, wakeFoam);
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.0f, 0.012f, 0.0f), 0.30f, 0.28f, 0.026f, 14, hullLower, hullLower);

        // Lower & upper carrier hull (+X bow) + port/starboard sponsons.
        HexMeshBuilder.AddBox(armor, new Vector3(-0.02f, 0.065f, 0.0f), new Vector3(0.68f, 0.06f, 0.22f), hullUpper, hullLower);
        AddWedge(armor, new Vector3(0.32f, 0.035f, 0.0f), lengthX: 0.14f, widthZ: 0.20f, heightBack: 0.06f, heightFront: 0.055f, hullUpper, hullLower);
        HexMeshBuilder.AddBox(steel, new Vector3(-0.18f, 0.088f, -0.125f), new Vector3(0.18f, 0.026f, 0.045f), hullUpper, hullLower);
        HexMeshBuilder.AddBox(steel, new Vector3(0.16f, 0.088f, 0.125f), new Vector3(0.12f, 0.026f, 0.045f), hullUpper, hullLower);

        // Overhanging flight deck + centerline & helipad spot markings + 12-degree bow ski-jump.
        HexMeshBuilder.AddBox(armor, new Vector3(-0.02f, 0.108f, 0.0f), new Vector3(0.70f, 0.024f, 0.27f), deckAsphalt, hullUpper);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(0.0f, 0.122f, 0.0f), new Vector3(0.62f, 0.004f, 0.016f), deckLine, deckLine);
        HexMeshBuilder.AddBox(armor, new Vector3(-0.02f, 0.122f, -0.095f), new Vector3(0.56f, 0.004f, 0.008f), deckLine, deckLine);
        for (int spot = 0; spot < 3; spot++)
        {
            float sx = -0.22f + (spot * 0.17f);
            HexMeshBuilder.AddFlatRing(armor, new Vector3(sx, 0.0f, -0.045f), 0.024f, 0.032f, 0.122f, 10, deckLine);
        }

        AddWedge(armor, new Vector3(0.33f, 0.105f, 0.0f), lengthX: 0.16f, widthZ: 0.25f, heightBack: 0.018f, heightFront: 0.075f, deckAsphalt, hullUpper);

        // Starboard (+Z) island superstructure, bridge windows, phased-array radar & CIWS turrets.
        HexMeshBuilder.AddBox(armor, new Vector3(-0.04f, 0.165f, 0.088f), new Vector3(0.22f, 0.09f, 0.075f), islandLight, hullUpper);
        HexMeshBuilder.AddBox(armor, new Vector3(-0.03f, 0.230f, 0.088f), new Vector3(0.14f, 0.05f, 0.065f), islandLight, hullUpper);
        HexMeshBuilder.AddBox(b.Emissive, new Vector3(-0.02f, 0.228f, 0.088f), new Vector3(0.144f, 0.014f, 0.068f), windowGlow, windowGlow);
        HexMeshBuilder.AddBox(stealth, new Vector3(-0.03f, 0.190f, 0.126f), new Vector3(0.065f, 0.032f, 0.008f), radarDark, radarDark);
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(-0.04f, 0.255f, 0.088f), 0.015f, 0.008f, 0.095f, 6, mastMetal, mastMetal);
        AddOctaSphere(stealth, new Vector3(-0.04f, 0.355f, 0.088f), 0.022f, 4, 6, deckLine);
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(0.22f, 0.120f, 0.105f), 0.018f, 0.014f, 0.035f, 6, mastMetal, hullLower);
        HexMeshBuilder.AddTaperedFrustum(steel, new Vector3(-0.33f, 0.120f, -0.105f), 0.018f, 0.014f, 0.035f, 6, mastMetal, hullLower);

        // Turkish flag atop island mast with brass finial.
        HexMeshBuilder.AddBox(brass, new Vector3(-0.04f, 0.338f, 0.088f), new Vector3(0.016f, 0.016f, 0.016f), brassTrim, brassTrim);
        HexMeshBuilder.AddBox(wake, new Vector3(-0.09f, 0.315f, 0.088f), new Vector3(0.075f, 0.045f, 0.008f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(wake, new Vector3(-0.078f, 0.315f, 0.088f), new Vector3(0.022f, 0.022f, 0.010f), turkishWhite, turkishWhite);

        // Parked folding-wing TB3 UCAVs on aft deck.
        for (int i = 0; i < 2; i++)
        {
            float dx = -0.25f + (i * 0.12f);
            float dz = i == 0 ? -0.055f : -0.025f;
            HexMeshBuilder.AddBox(stealth, new Vector3(dx, 0.132f, dz), new Vector3(0.068f, 0.014f, 0.020f), mastMetal, hullUpper);
            HexMeshBuilder.AddBox(stealth, new Vector3(dx + 0.005f, 0.135f, dz), new Vector3(0.020f, 0.008f, 0.095f), mastMetal, hullUpper);
        }

        return b.Commit(uvScale: 2.8f, emissiveEnergy: 1.25f);
    }

    internal static ArrayMesh BuildAltayTankMesh()
    {
        using var b = new UnitFigureMeshBuilder.MultiSurfacePbrMesh();
        SurfaceTool stone = b.GetSurface(UnitMaterialClass.CarvedStone);
        SurfaceTool brass = b.GetSurface(UnitMaterialClass.BrushedBrass);
        SurfaceTool armor = b.GetSurface(UnitMaterialClass.ArmoredHull);
        SurfaceTool steel = b.GetSurface(UnitMaterialClass.ForgedSteel);
        SurfaceTool stealth = b.GetSurface(UnitMaterialClass.StealthComposite);

        Color plinthStone = Color.FromHtml("#57524A");
        Color plinthBrass = Color.FromHtml("#B89548");
        Color trackDark = Color.FromHtml("#33363A");
        Color armorTop = Color.FromHtml("#767A5B");
        Color armorSide = Color.FromHtml("#595D44");
        Color eraLight = Color.FromHtml("#838866");
        Color barrelMetal = Color.FromHtml("#646953");
        Color opticDark = Color.FromHtml("#2B3036");
        Color turkishRed = TurkishFlagCrimson;
        Color turkishWhite = Color.FromHtml("#F5F6F8");

        // Tabletop miniature plinth with crimson & brass accent rings.
        HexMeshBuilder.AddTaperedFrustum(stone, new Vector3(0.0f, 0.0f, 0.0f), 0.33f, 0.30f, 0.056f, 16, plinthStone, plinthStone);
        HexMeshBuilder.AddFlatRing(armor, Vector3.Zero, 0.27f, 0.30f, 0.058f, 16, turkishRed);
        HexMeshBuilder.AddFlatRing(brass, Vector3.Zero, 0.24f, 0.27f, 0.058f, 16, plinthBrass);

        // Armored track pods + ERA side-skirt armor plates.
        HexMeshBuilder.AddBox(stealth, new Vector3(0.0f, 0.095f, -0.135f), new Vector3(0.48f, 0.085f, 0.082f), trackDark, trackDark);
        HexMeshBuilder.AddBox(stealth, new Vector3(0.0f, 0.095f, 0.135f), new Vector3(0.48f, 0.085f, 0.082f), trackDark, trackDark);
        for (int skirt = -1; skirt <= 1; skirt++)
        {
            float sx = skirt * 0.135f;
            HexMeshBuilder.AddBox(armor, new Vector3(sx, 0.115f, -0.178f), new Vector3(0.115f, 0.056f, 0.016f), eraLight, armorSide);
            HexMeshBuilder.AddBox(armor, new Vector3(sx, 0.115f, 0.178f), new Vector3(0.115f, 0.056f, 0.016f), eraLight, armorSide);
        }

        // Composite armored hull (+X forward) & sloped glacis.
        HexMeshBuilder.AddBox(armor, new Vector3(-0.01f, 0.120f, 0.0f), new Vector3(0.44f, 0.085f, 0.22f), armorTop, armorSide);
        AddWedge(armor, new Vector3(0.21f, 0.080f, 0.0f), lengthX: 0.09f, widthZ: 0.21f, heightBack: 0.080f, heightFront: 0.025f, armorTop, armorSide);

        // Angular Altay turret, cheek ERA armor, bustle rack, commander panoramic sight & RCWS.
        HexMeshBuilder.AddBox(armor, new Vector3(-0.03f, 0.200f, 0.0f), new Vector3(0.26f, 0.085f, 0.21f), armorTop, armorSide);
        AddWedge(armor, new Vector3(0.10f, 0.160f, 0.0f), lengthX: 0.09f, widthZ: 0.19f, heightBack: 0.082f, heightFront: 0.028f, eraLight, armorSide);
        HexMeshBuilder.AddBox(steel, new Vector3(-0.18f, 0.202f, 0.0f), new Vector3(0.055f, 0.062f, 0.18f), armorSide, trackDark);
        HexMeshBuilder.AddTaperedFrustum(brass, new Vector3(-0.06f, 0.243f, 0.055f), 0.044f, 0.038f, 0.024f, 8, armorTop, opticDark);
        HexMeshBuilder.AddBox(stealth, new Vector3(-0.06f, 0.275f, 0.055f), new Vector3(0.038f, 0.026f, 0.038f), opticDark, opticDark);
        HexMeshBuilder.AddBox(stealth, new Vector3(0.04f, 0.253f, -0.055f), new Vector3(0.046f, 0.032f, 0.046f), opticDark, armorSide);
        HexMeshBuilder.AddBox(steel, new Vector3(-0.04f, 0.258f, -0.065f), new Vector3(0.08f, 0.016f, 0.016f), trackDark, trackDark);

        // 120mm L/55 smoothbore gun barrel, bore evacuator & muzzle reference collar.
        HexMeshBuilder.AddBox(steel, new Vector3(0.29f, 0.200f, 0.0f), new Vector3(0.34f, 0.028f, 0.028f), barrelMetal, trackDark);
        HexMeshBuilder.AddBox(steel, new Vector3(0.24f, 0.200f, 0.0f), new Vector3(0.065f, 0.044f, 0.044f), armorSide, trackDark);
        HexMeshBuilder.AddBox(steel, new Vector3(0.455f, 0.200f, 0.0f), new Vector3(0.022f, 0.036f, 0.036f), trackDark, trackDark);

        // Turkish identification patch on turret flanks.
        HexMeshBuilder.AddBox(armor, new Vector3(-0.04f, 0.205f, 0.108f), new Vector3(0.060f, 0.038f, 0.008f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(armor, new Vector3(-0.04f, 0.205f, 0.112f), new Vector3(0.020f, 0.020f, 0.005f), turkishWhite, turkishWhite);

        return b.Commit(uvScale: 3.0f, emissiveEnergy: 1.25f);
    }

    internal static ArrayMesh BuildKaanFighterMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color airframeTop = Color.FromHtml("#838D9C");
        Color airframeBottom = Color.FromHtml("#56606E");
        Color noseRadome = Color.FromHtml("#4B5360");
        Color intakeDark = Color.FromHtml("#39404A");
        Color canopyGlass = Color.FromHtml("#3C7294");
        Color nozzleDark = Color.FromHtml("#343942");
        Color burnerGlow = Color.FromHtml("#E69648");
        Color turkishRed = TurkishFlagCrimson;
        Color turkishWhite = Color.FromHtml("#F5F6F8");

        // Chined stealth fuselage (+X nose) + DSI side intakes + dorsal spine.
        HexMeshBuilder.AddBox(surface, new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.46f, 0.068f, 0.15f), airframeTop, airframeBottom);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.036f, 0.0f), new Vector3(0.26f, 0.022f, 0.065f), airframeTop, airframeBottom);
        HexMeshBuilder.AddBox(surface, new Vector3(0.08f, -0.006f, 0.090f), new Vector3(0.14f, 0.042f, 0.038f), intakeDark, airframeBottom);
        HexMeshBuilder.AddBox(surface, new Vector3(0.08f, -0.006f, -0.090f), new Vector3(0.14f, 0.042f, 0.038f), intakeDark, airframeBottom);
        AddWedge(surface, new Vector3(0.23f, -0.022f, 0.0f), lengthX: 0.24f, widthZ: 0.10f, heightBack: 0.056f, heightFront: 0.010f, noseRadome, airframeBottom);

        // Tinted stealth bubble canopy.
        HexMeshBuilder.AddBox(surface, new Vector3(0.11f, 0.045f, 0.0f), new Vector3(0.16f, 0.042f, 0.065f), canopyGlass, airframeTop);

        // Swept diamond stealth main wings + horizontal stabilators + twin canted tail fins.
        AddSweptWing(surface, rootX: 0.06f, tipX: -0.14f, rootChord: 0.24f, tipChord: 0.08f, spanZ: 0.30f, y: 0.004f, thickness: 0.016f, airframeTop, airframeBottom);
        AddSweptWing(surface, rootX: -0.19f, tipX: -0.27f, rootChord: 0.10f, tipChord: 0.045f, spanZ: 0.16f, y: 0.002f, thickness: 0.012f, airframeTop, airframeBottom);
        AddCantedTailFin(surface, baseX: -0.18f, baseZ: 0.055f, cantSign: 1.0f, airframeTop, airframeBottom);
        AddCantedTailFin(surface, baseX: -0.18f, baseZ: -0.055f, cantSign: -1.0f, airframeTop, airframeBottom);

        // Twin rear exhaust nozzles + glowing amber jet cores.
        for (int s = -1; s <= 1; s += 2)
        {
            float nz = s * 0.042f;
            HexMeshBuilder.AddBox(surface, new Vector3(-0.245f, 0.0f, nz), new Vector3(0.065f, 0.044f, 0.046f), nozzleDark, nozzleDark);
            HexMeshBuilder.AddBox(surface, new Vector3(-0.278f, 0.0f, nz), new Vector3(0.014f, 0.028f, 0.028f), burnerGlow, burnerGlow);
        }

        // Wing markings + wingtip nav strips.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.023f, 0.17f), new Vector3(0.045f, 0.005f, 0.045f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.027f, 0.17f), new Vector3(0.020f, 0.004f, 0.020f), turkishWhite, turkishWhite);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.023f, -0.17f), new Vector3(0.045f, 0.005f, 0.045f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.027f, -0.17f), new Vector3(0.020f, 0.004f, 0.020f), turkishWhite, turkishWhite);

        return surface.Commit();
    }

    internal static ArrayMesh BuildBayraktarDroneMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color bodyLight = Color.FromHtml("#B6BEC8");
        Color bodyShade = Color.FromHtml("#808995");
        Color sensorDark = Color.FromHtml("#2F343D");
        Color turkishRed = TurkishFlagCrimson;
        Color propDark = Color.FromHtml("#3C424A");

        // Slender Bayraktar fuselage (+X nose), dorsal SATCOM dome & under-nose EO/IR sensor gimbal.
        HexMeshBuilder.AddBox(surface, new Vector3(0.04f, 0.010f, 0.0f), new Vector3(0.30f, 0.048f, 0.062f), bodyLight, bodyShade);
        HexMeshBuilder.AddBox(surface, new Vector3(0.11f, 0.036f, 0.0f), new Vector3(0.11f, 0.018f, 0.040f), bodyLight, bodyShade);
        AddWedge(surface, new Vector3(0.19f, -0.010f, 0.0f), lengthX: 0.09f, widthZ: 0.050f, heightBack: 0.042f, heightFront: 0.014f, bodyLight, bodyShade);
        AddOctaSphere(surface, new Vector3(0.15f, -0.028f, 0.0f), 0.026f, 4, 6, sensorDark);

        // Long high-aspect-ratio wings + TB3 crimson wingfold stripes + underwing MAM-L pylons.
        HexMeshBuilder.AddBox(surface, new Vector3(0.03f, 0.014f, 0.0f), new Vector3(0.088f, 0.014f, 0.74f), bodyLight, bodyShade);
        HexMeshBuilder.AddBox(surface, new Vector3(0.03f, 0.022f, 0.25f), new Vector3(0.055f, 0.005f, 0.045f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(0.03f, 0.022f, -0.25f), new Vector3(0.055f, 0.005f, 0.045f), turkishRed, turkishRed);
        for (int s = -1; s <= 1; s += 2)
        {
            HexMeshBuilder.AddBox(surface, new Vector3(0.03f, -0.004f, s * 0.16f), new Vector3(0.075f, 0.014f, 0.016f), propDark, sensorDark);
            HexMeshBuilder.AddBox(surface, new Vector3(0.03f, -0.004f, s * 0.24f), new Vector3(0.065f, 0.012f, 0.014f), propDark, sensorDark);
        }

        // Twin tail booms + signature inverted-V tail + rear 3-blade pusher propeller.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.12f, 0.010f, 0.085f), new Vector3(0.28f, 0.016f, 0.016f), bodyShade, bodyShade);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.12f, 0.010f, -0.085f), new Vector3(0.28f, 0.016f, 0.016f), bodyShade, bodyShade);
        AddInvertedVTail(surface, tailX: -0.24f, chordX: 0.065f, halfSpanZ: 0.088f, apexY: 0.095f, baseY: 0.012f, bodyLight, bodyShade);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.125f, 0.010f, 0.0f), new Vector3(0.025f, 0.024f, 0.024f), propDark, propDark);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.140f, 0.010f, 0.0f), new Vector3(0.010f, 0.130f, 0.016f), propDark, sensorDark);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.140f, 0.010f, 0.0f), new Vector3(0.010f, 0.016f, 0.110f), propDark, sensorDark);

        return surface.Commit();
    }

    internal static ArrayMesh BuildAirShadowMarkerMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        HexMeshBuilder.AddFlatDisc(surface, Vector3.Zero, 0.22f, 0.0f, 16, new Color(0.06f, 0.07f, 0.10f, 0.34f));
        HexMeshBuilder.AddFlatRing(surface, Vector3.Zero, 0.25f, 0.30f, 0.002f, 18, new Color(0.89f, 0.04f, 0.09f, 0.72f));
        return surface.Commit();
    }
}
