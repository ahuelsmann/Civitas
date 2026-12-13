using System.Globalization;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal static partial class TurkeyEasterEggBuilder
{
    private const string AirVehicleHoverShaderSource = """
        shader_type spatial;
        render_mode cull_back, specular_schlick_ggx;

        uniform float hover_speed = 2.1;
        uniform float hover_amp = 0.032;
        uniform float bank_amp = 0.075;
        uniform float phase_offset = 0.0;

        varying vec4 v_color;

        void vertex()
        {
            float t = mod(TIME, 3600.0);
            float bob = sin(t * hover_speed + phase_offset) * hover_amp;
            float roll = sin(t * (hover_speed * 0.72) + phase_offset * 1.3) * bank_amp;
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

            v_color = COLOR;
        }

        void fragment()
        {
            vec3 base_lin = pow(max(v_color.rgb, vec3(0.0)), vec3(2.2));
            ALBEDO = base_lin;
            ROUGHNESS = 0.56;
            METALLIC = 0.24;
            SPECULAR = 0.28;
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

        float scaleCol = dims.Width / (float)EarthTemplateReferenceCols;
        float scaleRow = Math.Max(1, dims.Height - 1) / (float)(EarthTemplateReferenceRows - 1);

        HexCoord? anadolu = PickAnadoluWaterCoord(session, occupied, scaleCol, scaleRow);
        if (anadolu.HasValue)
        {
            occupied.Add(anadolu.Value);
        }

        HexCoord? altay = PickAnatoliaLandCoord(session, occupied, scaleCol, scaleRow, targetCol: 95, targetRow: 36, allowHills: true);
        if (altay.HasValue)
        {
            occupied.Add(altay.Value);
        }

        HexCoord? kaan = PickAnatoliaLandCoord(session, occupied, scaleCol, scaleRow, targetCol: 97, targetRow: 35, allowHills: true);
        if (kaan.HasValue)
        {
            occupied.Add(kaan.Value);
        }

        HexCoord? bayraktar = PickBayraktarCoordNearCarrier(session, occupied, anadolu, scaleCol, scaleRow);
        return new TurkishVehicleCoords(anadolu, altay, kaan, bayraktar);
    }

    private static void AttachTurkishVehicleMiniatures3D(
        Node3D propModelsRoot,
        PlanetTurnSession session,
        PlanetMap planetMap,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        int wrapMarginCols,
        float hexRadius)
    {
        TurkishVehicleCoords coords = FindTurkishVehicleCoords(session, planetMap);

        StandardMaterial3D surfaceUnitMaterial = HexMeshBuilder.CreateVertexColorMaterial(roughness: 0.62f);
        surfaceUnitMaterial.Metallic = 0.18f;
        surfaceUnitMaterial.MetallicSpecular = 0.26f;

        StandardMaterial3D shadowRingMaterial = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true, transparent: true);
        shadowRingMaterial.DepthDrawMode = BaseMaterial3D.DepthDrawModeEnum.Disabled;

        Shader airShader = new() { Code = AirVehicleHoverShaderSource };
        ShaderMaterial kaanMaterial = CreateAirHoverMaterial(airShader, hoverSpeed: 2.35f, hoverAmp: 0.036f, bankAmp: 0.095f, phaseOffset: 0.4f);
        ShaderMaterial bayraktarMaterial = CreateAirHoverMaterial(airShader, hoverSpeed: 1.85f, hoverAmp: 0.028f, bankAmp: 0.065f, phaseOffset: 2.1f);

        ArrayMesh anadoluMesh = BuildAnadoluCarrierMesh();
        ArrayMesh altayMesh = BuildAltayTankMesh();
        ArrayMesh kaanMesh = BuildKaanFighterMesh();
        ArrayMesh bayraktarMesh = BuildBayraktarDroneMesh();
        ArrayMesh airShadowMesh = BuildAirShadowMarkerMesh();

        AttachVehicleWrapCopies(
            propModelsRoot,
            "TcgAnadoluCarrier",
            coords.AnadoluCarrier,
            yawRadians: 0.35f,
            anadoluMesh,
            surfaceUnitMaterial,
            groundShadowMesh: null,
            groundShadowMaterial: null,
            hoverOffsetY: 0.0f,
            session,
            terrainField,
            fallbackHeightResolver,
            wrapMarginCols,
            hexRadius);

        AttachVehicleWrapCopies(
            propModelsRoot,
            "AltayMbt",
            coords.AltayTank,
            yawRadians: -0.45f,
            altayMesh,
            surfaceUnitMaterial,
            groundShadowMesh: null,
            groundShadowMaterial: null,
            hoverOffsetY: 0.0f,
            session,
            terrainField,
            fallbackHeightResolver,
            wrapMarginCols,
            hexRadius);

        AttachVehicleWrapCopies(
            propModelsRoot,
            "TaiKaanFighter",
            coords.KaanFighter,
            yawRadians: 0.62f,
            kaanMesh,
            kaanMaterial,
            airShadowMesh,
            shadowRingMaterial,
            hoverOffsetY: 0.58f,
            session,
            terrainField,
            fallbackHeightResolver,
            wrapMarginCols,
            hexRadius);

        AttachVehicleWrapCopies(
            propModelsRoot,
            "BayraktarUcav",
            coords.BayraktarDrone,
            yawRadians: -0.32f,
            bayraktarMesh,
            bayraktarMaterial,
            airShadowMesh,
            shadowRingMaterial,
            hoverOffsetY: 0.48f,
            session,
            terrainField,
            fallbackHeightResolver,
            wrapMarginCols,
            hexRadius);
    }

    private static void AttachVehicleWrapCopies(
        Node3D propModelsRoot,
        string namePrefix,
        HexCoord? canonicalCoordOrNull,
        float yawRadians,
        ArrayMesh vehicleMesh,
        Material vehicleMaterial,
        ArrayMesh? groundShadowMesh,
        Material? groundShadowMaterial,
        float hoverOffsetY,
        PlanetTurnSession session,
        ContinuousTerrainField? terrainField,
        Func<TerrainKind, float> fallbackHeightResolver,
        int wrapMarginCols,
        float hexRadius)
    {
        if (canonicalCoordOrNull is not { } canonicalCoord)
        {
            return;
        }

        (int cCol, int cRow) = canonicalCoord.ToOffset();
        TerrainKind terrain = session.GetTerrain(cCol, cRow);

        foreach (HexCoord visualCoord in EnumerateWrappedCoords(canonicalCoord, session.Dimensions, wrapMarginCols))
        {
            Vector3 center = HexGridLayout.GetHexCenter(visualCoord, hexRadius);
            float groundY = terrainField is not null
                ? terrainField.SampleSurfaceHeight(center.X, center.Z)
                : fallbackHeightResolver(terrain);

            var root = new Node3D
            {
                Name = string.Create(CultureInfo.InvariantCulture, $"{namePrefix}_{visualCoord.Q}_{visualCoord.R}"),
                Position = new Vector3(center.X, groundY, center.Z),
            };

            root.AddChild(new MeshInstance3D
            {
                Name = $"{namePrefix}Body",
                Mesh = vehicleMesh,
                MaterialOverride = vehicleMaterial,
                Position = new Vector3(0.0f, hoverOffsetY, 0.0f),
                Rotation = new Vector3(0.0f, yawRadians, 0.0f),
                ExtraCullMargin = hoverOffsetY > 0.0f ? 0.25f : 0.0f,
                CastShadow = GeometryInstance3D.ShadowCastingSetting.On,
            });

            if (groundShadowMesh is not null && groundShadowMaterial is not null)
            {
                root.AddChild(new MeshInstance3D
                {
                    Name = $"{namePrefix}GroundRing",
                    Mesh = groundShadowMesh,
                    MaterialOverride = groundShadowMaterial,
                    Position = new Vector3(0.0f, 0.042f, 0.0f),
                    CastShadow = GeometryInstance3D.ShadowCastingSetting.Off,
                });
            }

            propModelsRoot.AddChild(root);
        }
    }

    private static ShaderMaterial CreateAirHoverMaterial(Shader shader, float hoverSpeed, float hoverAmp, float bankAmp, float phaseOffset)
    {
        var material = new ShaderMaterial
        {
            Shader = shader,
        };
        material.SetShaderParameter("hover_speed", hoverSpeed);
        material.SetShaderParameter("hover_amp", hoverAmp);
        material.SetShaderParameter("bank_amp", bankAmp);
        material.SetShaderParameter("phase_offset", phaseOffset);
        return material;
    }

    private static HexCoord? PickAnadoluWaterCoord(
        PlanetTurnSession session,
        HashSet<HexCoord> occupied,
        float scaleCol,
        float scaleRow)
    {
        HexMapDimensions dims = session.Dimensions;
        int minCol = (int)MathF.Floor(87.0f * scaleCol);
        int maxCol = (int)MathF.Ceiling(97.0f * scaleCol);
        int minRow = (int)MathF.Floor(37.0f * scaleRow);
        int maxRow = (int)MathF.Ceiling(42.0f * scaleRow);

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
                // Prefer classic Aegean/Eastern Med waters right south-west of Turkey (~col 91, row 39).
                score -= Math.Abs(cCol - (int)MathF.Round(91.0f * scaleCol)) * 2;
                score -= Math.Abs(row - (int)MathF.Round(39.0f * scaleRow)) * 3;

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
            (int)MathF.Round(91.0f * scaleCol),
            (int)MathF.Round(39.0f * scaleRow),
            maxRadius: 12,
            static t => t.IsWaterTerrain());
    }

    private static HexCoord? PickAnatoliaLandCoord(
        PlanetTurnSession session,
        HashSet<HexCoord> occupied,
        float scaleCol,
        float scaleRow,
        int targetCol,
        int targetRow,
        bool allowHills)
    {
        HexMapDimensions dims = session.Dimensions;
        int minCol = (int)MathF.Floor(91.0f * scaleCol);
        int maxCol = (int)MathF.Ceiling(99.5f * scaleCol);
        int minRow = (int)MathF.Floor(34.0f * scaleRow);
        int maxRow = (int)MathF.Ceiling(38.0f * scaleRow);

        int scaledTargetCol = (int)MathF.Round(targetCol * scaleCol);
        int scaledTargetRow = (int)MathF.Round(targetRow * scaleRow);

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
        HexCoord? carrierCoordOrNull,
        float scaleCol,
        float scaleRow)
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

        return PickAnatoliaLandCoord(session, occupied, scaleCol, scaleRow, targetCol: 93, targetRow: 37, allowHills: true);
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

    private static ArrayMesh BuildAnadoluCarrierMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color wakeFoam = Color.FromHtml("#CFE5EC");
        Color hullLower = Color.FromHtml("#3C444F");
        Color hullUpper = Color.FromHtml("#5B6573");
        Color deckAsphalt = Color.FromHtml("#464D57");
        Color deckLine = Color.FromHtml("#E6E8ED");
        Color islandLight = Color.FromHtml("#737E8E");
        Color mastMetal = Color.FromHtml("#BAC4D0");
        Color turkishRed = TurkishFlagCrimson;
        Color turkishWhite = Color.FromHtml("#F5F6F8");

        // Cute naval wake ring & dark waterline plinth.
        HexMeshBuilder.AddFlatRing(surface, Vector3.Zero, 0.31f, 0.37f, 0.024f, 18, wakeFoam);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.012f, 0.0f), 0.30f, 0.28f, 0.026f, 12, hullLower, hullLower);

        // Lower & upper carrier hull (+X is bow).
        HexMeshBuilder.AddBox(surface, new Vector3(-0.02f, 0.065f, 0.0f), new Vector3(0.68f, 0.06f, 0.22f), hullUpper, hullLower);
        AddWedge(surface, new Vector3(0.32f, 0.035f, 0.0f), lengthX: 0.14f, widthZ: 0.20f, heightBack: 0.06f, heightFront: 0.055f, hullUpper, hullLower);

        // Overhanging flat flight deck + white centerline markings.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.02f, 0.108f, 0.0f), new Vector3(0.70f, 0.024f, 0.27f), deckAsphalt, hullUpper);
        HexMeshBuilder.AddBox(surface, new Vector3(0.0f, 0.122f, 0.0f), new Vector3(0.62f, 0.004f, 0.018f), deckLine, deckLine);

        // Signature 12-degree upward bow ski-jump ramp at +X.
        AddWedge(surface, new Vector3(0.33f, 0.105f, 0.0f), lengthX: 0.16f, widthZ: 0.25f, heightBack: 0.018f, heightFront: 0.075f, deckAsphalt, hullUpper);

        // Starboard (+Z) island superstructure, bridge windows, radar mast, and Turkish flag accent.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.165f, 0.088f), new Vector3(0.22f, 0.09f, 0.075f), islandLight, hullUpper);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.03f, 0.230f, 0.088f), new Vector3(0.14f, 0.05f, 0.065f), islandLight, hullUpper);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(-0.04f, 0.255f, 0.088f), 0.014f, 0.008f, 0.09f, 6, mastMetal, mastMetal);
        AddOctaSphere(surface, new Vector3(-0.04f, 0.35f, 0.088f), 0.022f, 4, 6, deckLine);

        // Tiny Turkish flag banner atop island mast.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.09f, 0.315f, 0.088f), new Vector3(0.075f, 0.045f, 0.008f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.078f, 0.315f, 0.088f), new Vector3(0.022f, 0.022f, 0.010f), turkishWhite, turkishWhite);

        // Two cute parked micro-TB3 drones on the aft deck.
        for (int i = 0; i < 2; i++)
        {
            float dx = -0.24f + (i * 0.12f);
            float dz = i == 0 ? -0.055f : -0.025f;
            HexMeshBuilder.AddBox(surface, new Vector3(dx, 0.132f, dz), new Vector3(0.065f, 0.014f, 0.020f), mastMetal, hullUpper);
            HexMeshBuilder.AddBox(surface, new Vector3(dx + 0.005f, 0.135f, dz), new Vector3(0.020f, 0.008f, 0.095f), mastMetal, hullUpper);
        }

        return surface.Commit();
    }

    private static ArrayMesh BuildAltayTankMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color plinthStone = Color.FromHtml("#57524A");
        Color plinthBrass = Color.FromHtml("#B89548");
        Color trackDark = Color.FromHtml("#33363A");
        Color armorTop = Color.FromHtml("#767A5B");
        Color armorSide = Color.FromHtml("#595D44");
        Color barrelMetal = Color.FromHtml("#646953");
        Color opticDark = Color.FromHtml("#2B3036");
        Color turkishRed = TurkishFlagCrimson;
        Color turkishWhite = Color.FromHtml("#F5F6F8");

        // Cute tabletop miniature plinth with crimson & brass accent ring (clears Earth overlay +0.035f).
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(0.0f, 0.0f, 0.0f), 0.33f, 0.30f, 0.056f, 16, plinthStone, plinthStone);
        HexMeshBuilder.AddFlatRing(surface, Vector3.Zero, 0.27f, 0.30f, 0.058f, 16, turkishRed);
        HexMeshBuilder.AddFlatRing(surface, Vector3.Zero, 0.24f, 0.27f, 0.058f, 16, plinthBrass);

        // Left & right armored track pods.
        HexMeshBuilder.AddBox(surface, new Vector3(0.0f, 0.095f, -0.135f), new Vector3(0.48f, 0.085f, 0.082f), trackDark, trackDark);
        HexMeshBuilder.AddBox(surface, new Vector3(0.0f, 0.095f, 0.135f), new Vector3(0.48f, 0.085f, 0.082f), trackDark, trackDark);

        // Composite armored hull (+X forward).
        HexMeshBuilder.AddBox(surface, new Vector3(-0.01f, 0.120f, 0.0f), new Vector3(0.44f, 0.085f, 0.22f), armorTop, armorSide);
        AddWedge(surface, new Vector3(0.21f, 0.080f, 0.0f), lengthX: 0.09f, widthZ: 0.21f, heightBack: 0.080f, heightFront: 0.025f, armorTop, armorSide);

        // Angular modern Altay turret + commander cupola + optics.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.03f, 0.200f, 0.0f), new Vector3(0.26f, 0.085f, 0.21f), armorTop, armorSide);
        AddWedge(surface, new Vector3(0.10f, 0.160f, 0.0f), lengthX: 0.09f, widthZ: 0.19f, heightBack: 0.082f, heightFront: 0.028f, armorTop, armorSide);
        HexMeshBuilder.AddTaperedFrustum(surface, new Vector3(-0.06f, 0.243f, 0.055f), 0.045f, 0.038f, 0.032f, 8, armorTop, opticDark);
        HexMeshBuilder.AddBox(surface, new Vector3(0.04f, 0.253f, -0.055f), new Vector3(0.045f, 0.032f, 0.045f), opticDark, armorSide);

        // 120mm smoothbore gun barrel + bore evacuator bulge.
        HexMeshBuilder.AddBox(surface, new Vector3(0.28f, 0.200f, 0.0f), new Vector3(0.32f, 0.028f, 0.028f), barrelMetal, trackDark);
        HexMeshBuilder.AddBox(surface, new Vector3(0.24f, 0.200f, 0.0f), new Vector3(0.065f, 0.044f, 0.044f), armorSide, trackDark);

        // Tiny Turkish red-white identification patch on turret flanks.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.205f, 0.108f), new Vector3(0.060f, 0.038f, 0.008f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.205f, 0.112f), new Vector3(0.020f, 0.020f, 0.005f), turkishWhite, turkishWhite);

        return surface.Commit();
    }

    private static ArrayMesh BuildKaanFighterMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color airframeTop = Color.FromHtml("#838D9C");
        Color airframeBottom = Color.FromHtml("#56606E");
        Color noseRadome = Color.FromHtml("#4B5360");
        Color canopyGlass = Color.FromHtml("#3C7294");
        Color nozzleDark = Color.FromHtml("#343942");
        Color burnerGlow = Color.FromHtml("#E69648");
        Color turkishRed = TurkishFlagCrimson;
        Color turkishWhite = Color.FromHtml("#F5F6F8");

        // Chined stealth fuselage (+X nose).
        HexMeshBuilder.AddBox(surface, new Vector3(0.0f, 0.0f, 0.0f), new Vector3(0.46f, 0.068f, 0.15f), airframeTop, airframeBottom);
        AddWedge(surface, new Vector3(0.23f, -0.022f, 0.0f), lengthX: 0.24f, widthZ: 0.10f, heightBack: 0.056f, heightFront: 0.010f, noseRadome, airframeBottom);

        // Tinted stealth bubble canopy.
        HexMeshBuilder.AddBox(surface, new Vector3(0.11f, 0.045f, 0.0f), new Vector3(0.16f, 0.042f, 0.065f), canopyGlass, airframeTop);

        // Swept diamond stealth main wings (left & right).
        AddSweptWing(surface, rootX: 0.06f, tipX: -0.14f, rootChord: 0.24f, tipChord: 0.08f, spanZ: 0.30f, y: 0.004f, thickness: 0.016f, airframeTop, airframeBottom);

        // Rear horizontal stabilizers.
        AddSweptWing(surface, rootX: -0.19f, tipX: -0.27f, rootChord: 0.10f, tipChord: 0.045f, spanZ: 0.16f, y: 0.002f, thickness: 0.012f, airframeTop, airframeBottom);

        // Twin outward-canted vertical tail fins.
        AddCantedTailFin(surface, baseX: -0.18f, baseZ: 0.055f, cantSign: 1.0f, airframeTop, airframeBottom);
        AddCantedTailFin(surface, baseX: -0.18f, baseZ: -0.055f, cantSign: -1.0f, airframeTop, airframeBottom);

        // Twin rear exhaust nozzles + subtle amber jet core.
        for (int s = -1; s <= 1; s += 2)
        {
            float nz = s * 0.042f;
            HexMeshBuilder.AddBox(surface, new Vector3(-0.245f, 0.0f, nz), new Vector3(0.065f, 0.044f, 0.046f), nozzleDark, nozzleDark);
            HexMeshBuilder.AddBox(surface, new Vector3(-0.278f, 0.0f, nz), new Vector3(0.014f, 0.028f, 0.028f), burnerGlow, burnerGlow);
        }

        // Cute Turkish red-white wing markings (elevated cleanly above wing top y=0.020).
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.023f, 0.17f), new Vector3(0.045f, 0.005f, 0.045f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.027f, 0.17f), new Vector3(0.020f, 0.004f, 0.020f), turkishWhite, turkishWhite);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.023f, -0.17f), new Vector3(0.045f, 0.005f, 0.045f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.04f, 0.027f, -0.17f), new Vector3(0.020f, 0.004f, 0.020f), turkishWhite, turkishWhite);

        return surface.Commit();
    }

    private static ArrayMesh BuildBayraktarDroneMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        Color bodyLight = Color.FromHtml("#B6BEC8");
        Color bodyShade = Color.FromHtml("#808995");
        Color sensorDark = Color.FromHtml("#2F343D");
        Color turkishRed = TurkishFlagCrimson;
        Color propDark = Color.FromHtml("#3C424A");

        // Slender Bayraktar fuselage (+X nose) + bulbous under-nose EO/IR sensor gimbal ball.
        HexMeshBuilder.AddBox(surface, new Vector3(0.04f, 0.010f, 0.0f), new Vector3(0.30f, 0.048f, 0.062f), bodyLight, bodyShade);
        AddWedge(surface, new Vector3(0.19f, -0.010f, 0.0f), lengthX: 0.09f, widthZ: 0.050f, heightBack: 0.042f, heightFront: 0.014f, bodyLight, bodyShade);
        AddOctaSphere(surface, new Vector3(0.15f, -0.028f, 0.0f), 0.026f, 4, 6, sensorDark);

        // Long high-aspect-ratio glider wings with subtle TB3 outer wingfold accent stripes.
        HexMeshBuilder.AddBox(surface, new Vector3(0.03f, 0.014f, 0.0f), new Vector3(0.088f, 0.014f, 0.74f), bodyLight, bodyShade);
        HexMeshBuilder.AddBox(surface, new Vector3(0.03f, 0.022f, 0.25f), new Vector3(0.055f, 0.005f, 0.045f), turkishRed, turkishRed);
        HexMeshBuilder.AddBox(surface, new Vector3(0.03f, 0.022f, -0.25f), new Vector3(0.055f, 0.005f, 0.045f), turkishRed, turkishRed);

        // Twin tail booms extending aft to signature inverted-V tail.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.12f, 0.010f, 0.085f), new Vector3(0.28f, 0.016f, 0.016f), bodyShade, bodyShade);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.12f, 0.010f, -0.085f), new Vector3(0.28f, 0.016f, 0.016f), bodyShade, bodyShade);

        // Unmistakable Bayraktar inverted-V tail (/\) spanning between the twin booms.
        AddInvertedVTail(surface, tailX: -0.24f, chordX: 0.065f, halfSpanZ: 0.088f, apexY: 0.095f, baseY: 0.012f, bodyLight, bodyShade);

        // Rear pusher propeller blades.
        HexMeshBuilder.AddBox(surface, new Vector3(-0.125f, 0.010f, 0.0f), new Vector3(0.025f, 0.024f, 0.024f), propDark, propDark);
        HexMeshBuilder.AddBox(surface, new Vector3(-0.140f, 0.010f, 0.0f), new Vector3(0.010f, 0.130f, 0.016f), propDark, sensorDark);

        return surface.Commit();
    }

    private static ArrayMesh BuildAirShadowMarkerMesh()
    {
        using var surface = new SurfaceTool();
        surface.Begin(Mesh.PrimitiveType.Triangles);

        HexMeshBuilder.AddFlatDisc(surface, Vector3.Zero, 0.22f, 0.0f, 16, new Color(0.06f, 0.07f, 0.10f, 0.34f));
        HexMeshBuilder.AddFlatRing(surface, Vector3.Zero, 0.25f, 0.30f, 0.002f, 18, new Color(0.89f, 0.04f, 0.09f, 0.72f));
        return surface.Commit();
    }
}
