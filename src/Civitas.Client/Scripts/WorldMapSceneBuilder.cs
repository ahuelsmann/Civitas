using System.Globalization;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal readonly record struct LedgerEntry(string Category, string Item, string Location, string Status);

internal sealed class WorldMapSceneBuilder
{
    public const float PlanetHexRadius = 1.0f;
    public const float SpaceHexRadius = 1.15f;

    private static readonly Color CivilizationBorderColor = new(0.98f, 0.74f, 0.18f);
    private static readonly Color CivilizationBorderSideColor = new(0.74f, 0.50f, 0.08f);
    private static readonly Color PassageBeaconColor = new(0.24f, 0.94f, 0.68f);

    public HexMapDimensions PlanetDimensions { get; } = new(22, 14, wrapsEastWest: true);
    public HexMapDimensions StarSystemDimensions { get; } = new(15, 11, wrapsEastWest: false);
    public HexMapDimensions GalaxyDimensions { get; } = new(15, 11, wrapsEastWest: false);

    public BorderGrid PlanetBorderGrid { get; }

    public HexCoord SettlerCoord { get; } = HexCoord.FromOffset(9, 6);
    public HexCoord CrossingCoord { get; } = HexCoord.FromOffset(11, 7);
    public HexCoord SunCoord { get; } = HexCoord.FromOffset(7, 5);
    public HexCoord EarthCoord { get; } = HexCoord.FromOffset(10, 5);
    public HexCoord MoonCoord { get; } = HexCoord.FromOffset(11, 4);
    public HexCoord HomeSystemCoord { get; } = HexCoord.FromOffset(7, 5);

    public WorldMapSceneBuilder()
    {
        PlanetBorderGrid = new BorderGrid(PlanetDimensions);
        PopulateSampleBorders();
    }

    public Node3D BuildPlanetLayer()
    {
        var layer = new Node3D { Name = "PlanetLayer" };

        using var terrainSurface = new SurfaceTool();
        terrainSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        using var borderLineSurface = new SurfaceTool();
        borderLineSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var beaconSurface = new SurfaceTool();
        beaconSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var fogSurface = new SurfaceTool();
        fogSurface.Begin(Mesh.PrimitiveType.Triangles);

        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, PlanetHexRadius);
                PlanetTerrainKind terrain = ClassifyPlanetTerrain(col, row);
                (float height, float bevel, Color topCol, Color bevelCol, Color skirtCol) = GetTerrainStyle(terrain);

                HexMeshBuilder.AddBeveledHexTile(
                    terrainSurface,
                    center,
                    PlanetHexRadius * 0.992f,
                    height,
                    bevel,
                    topCol,
                    bevelCol,
                    skirtCol);

                // Stepped shoreline rim where coast meets land
                if (terrain == PlanetTerrainKind.Coast)
                {
                    AddCoastShorelineRims(terrainSurface, coord, center, height);
                }

                // Crisp hex grid outline
                Color gridColor = terrain is PlanetTerrainKind.DeepOcean or PlanetTerrainKind.Coast
                    ? new Color(0.14f, 0.30f, 0.44f, 0.55f)
                    : new Color(0.16f, 0.22f, 0.20f, 0.65f);
                HexMeshBuilder.AddHexOutline(lineSurface, center, PlanetHexRadius * 0.985f, height - bevel + 0.012f, gridColor);

                // Low-poly terrain features
                TileBorderState borderState = PlanetBorderGrid.GetTile(col, row);
                int seed = (col * 73856093) ^ (row * 19349663);
                Vector3 tileTop = new(center.X, height, center.Z);
                if (terrain == PlanetTerrainKind.PineForest)
                {
                    HexMeshBuilder.AddPineCluster(terrainSurface, tileTop, seed, leaveCenterCorridorClear: borderState.IsBorderTile);
                }
                else if (terrain == PlanetTerrainKind.Mountain)
                {
                    HexMeshBuilder.AddMountainPeaks(terrainSurface, tileTop, seed);
                }

                // Tile-owned borders and BorderCrossing (clean civilization-colored line, NO masonry wall)
                if (borderState.IsBorderTile)
                {
                    HexEdgeMask connections = PlanetBorderGrid.GetConnectionMask(coord);
                    if (borderState.IsCrossing)
                    {
                        AddBorderCrossingOverlay(
                            borderLineSurface,
                            terrainSurface,
                            beaconSurface,
                            coord,
                            center,
                            height,
                            connections);
                    }
                    else
                    {
                        AddCivilizationBorderLine(
                            borderLineSurface,
                            coord,
                            center,
                            height,
                            borderState.Kind,
                            connections);
                    }
                }

                // Outer exploration frontier covered in soft translucent Fog
                if (IsPlanetFogged(col, row))
                {
                    AddFogHex(fogSurface, center, PlanetHexRadius * 0.995f, height + 0.32f, new Color(0.62f, 0.72f, 0.84f, 0.72f));
                }
            }
        }

        // Road corridor leading through the BorderCrossing tile at (11, 7)
        AddRoadCorridor(terrainSurface);

        // Stylized low-poly Ancient Settler pioneer wagon
        (int settlerCol, int settlerRow) = SettlerCoord.ToOffset();
        float settlerHeight = GetTerrainStyle(ClassifyPlanetTerrain(settlerCol, settlerRow)).Height;
        Vector3 settlerCenter = HexGridLayout.GetHexCenter(SettlerCoord, PlanetHexRadius, settlerHeight);
        HexMeshBuilder.AddSettlerWagon(terrainSurface, settlerCenter);

        layer.AddChild(CreateMeshNode("PlanetTerrain", terrainSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial()));
        layer.AddChild(CreateMeshNode("PlanetGridLines", lineSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));

        StandardMaterial3D borderMat = HexMeshBuilder.CreateVertexColorMaterial(unshaded: false, roughness: 0.35f);
        borderMat.EmissionEnabled = true;
        borderMat.Emission = CivilizationBorderColor * 0.35f;
        layer.AddChild(CreateMeshNode("PlanetBorderLines", borderLineSurface.Commit(), borderMat));

        StandardMaterial3D beaconMat = HexMeshBuilder.CreateVertexColorMaterial(unshaded: true);
        layer.AddChild(CreateMeshNode("PlanetCrossingBeacons", beaconSurface.Commit(), beaconMat));

        StandardMaterial3D fogMat = CreateFogMaterial();
        layer.AddChild(CreateMeshNode("PlanetFog", fogSurface.Commit(), fogMat));

        return layer;
    }

    public Node3D BuildStarSystemLayer()
    {
        var layer = new Node3D { Name = "StarSystemLayer" };

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        using var fogSurface = new SurfaceTool();
        fogSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var ringSurface = new SurfaceTool();
        ringSurface.Begin(Mesh.PrimitiveType.Triangles);

        for (int row = 0; row < StarSystemDimensions.Height; row++)
        {
            for (int col = 0; col < StarSystemDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.98f, 0.0f, new Color(0.22f, 0.34f, 0.48f));

                bool isVisibleBody = coord == SunCoord || coord == EarthCoord || coord == MoonCoord;
                if (!isVisibleBody)
                {
                    AddFogHex(fogSurface, center, SpaceHexRadius * 0.96f, 0.14f, new Color(0.18f, 0.24f, 0.34f, 0.78f));
                }
            }
        }

        // Sun at (7, 5)
        Vector3 sunPos = HexGridLayout.GetHexCenter(SunCoord, SpaceHexRadius, 0.48f);
        layer.AddChild(CreateCelestialBody("Sun", sunPos, 0.68f, new Color(1.0f, 0.80f, 0.24f), emissiveStrength: 1.45f));
        HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(sunPos.X, 0.05f, sunPos.Z), 0.76f, 0.92f, 0.05f, 24, new Color(1.0f, 0.76f, 0.25f));

        // Earth at (10, 5)
        Vector3 earthPos = HexGridLayout.GetHexCenter(EarthCoord, SpaceHexRadius, 0.34f);
        layer.AddChild(CreateCelestialBody("Earth", earthPos, 0.38f, new Color(0.20f, 0.56f, 0.88f), emissiveStrength: 0.25f));
        HexMeshBuilder.AddFlatRing(ringSurface, new Vector3(earthPos.X, 0.05f, earthPos.Z), 0.52f, 0.62f, 0.05f, 24, new Color(0.18f, 0.84f, 0.96f));

        // Moon at (11, 4)
        Vector3 moonPos = HexGridLayout.GetHexCenter(MoonCoord, SpaceHexRadius, 0.24f);
        layer.AddChild(CreateCelestialBody("Moon", moonPos, 0.19f, new Color(0.78f, 0.81f, 0.86f), emissiveStrength: 0.12f));

        layer.AddChild(CreateMeshNode("StarSystemGrid", lineSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));
        layer.AddChild(CreateMeshNode("StarSystemMarkers", ringSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));
        layer.AddChild(CreateMeshNode("StarSystemFog", fogSurface.Commit(), CreateFogMaterial()));

        return layer;
    }

    public Node3D BuildGalaxyLayer()
    {
        var layer = new Node3D { Name = "GalaxyLayer" };

        using var lineSurface = new SurfaceTool();
        lineSurface.Begin(Mesh.PrimitiveType.Lines);

        using var fogSurface = new SurfaceTool();
        fogSurface.Begin(Mesh.PrimitiveType.Triangles);

        using var markerSurface = new SurfaceTool();
        markerSurface.Begin(Mesh.PrimitiveType.Triangles);

        for (int row = 0; row < GalaxyDimensions.Height; row++)
        {
            for (int col = 0; col < GalaxyDimensions.Width; col++)
            {
                HexCoord coord = HexCoord.FromOffset(col, row);
                Vector3 center = HexGridLayout.GetHexCenter(coord, SpaceHexRadius);
                HexMeshBuilder.AddHexOutline(lineSurface, center, SpaceHexRadius * 0.98f, 0.0f, new Color(0.25f, 0.24f, 0.44f));

                if (coord != HomeSystemCoord)
                {
                    AddFogHex(fogSurface, center, SpaceHexRadius * 0.96f, 0.14f, new Color(0.14f, 0.16f, 0.28f, 0.84f));
                }
            }
        }

        // Home Star System glowing at center
        Vector3 homePos = HexGridLayout.GetHexCenter(HomeSystemCoord, SpaceHexRadius, 0.38f);
        layer.AddChild(CreateCelestialBody("HomeStarSystem", homePos, 0.42f, new Color(0.98f, 0.86f, 0.44f), emissiveStrength: 1.55f));
        HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(homePos.X, 0.05f, homePos.Z), 0.56f, 0.68f, 0.05f, 24, new Color(0.26f, 0.88f, 0.98f));
        HexMeshBuilder.AddFlatRing(markerSurface, new Vector3(homePos.X, 0.04f, homePos.Z), 0.82f, 0.90f, 0.04f, 24, new Color(0.98f, 0.74f, 0.24f));

        layer.AddChild(CreateMeshNode("GalaxyGrid", lineSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));
        layer.AddChild(CreateMeshNode("GalaxyMarkers", markerSurface.Commit(), HexMeshBuilder.CreateVertexColorMaterial(unshaded: true)));
        layer.AddChild(CreateMeshNode("GalaxyFog", fogSurface.Commit(), CreateFogMaterial()));

        return layer;
    }

    private const float StarSystemScaleFactor = 2.2f;
    private const float GalaxyScaleFactor = 4.8f;

    public Vector3 GetWorldCenter() =>
        HexGridLayout.GetMapCenter(PlanetDimensions, PlanetHexRadius);

    public Vector3 GetLayerOffset(MapScale scale)
    {
        Vector3 planetCenter = HexGridLayout.GetMapCenter(PlanetDimensions, PlanetHexRadius);
        return scale switch
        {
            MapScale.StarSystem => planetCenter - (HexGridLayout.GetMapCenter(StarSystemDimensions, SpaceHexRadius) * StarSystemScaleFactor),
            MapScale.Galaxy => planetCenter - (HexGridLayout.GetMapCenter(GalaxyDimensions, SpaceHexRadius) * GalaxyScaleFactor),
            _ => Vector3.Zero,
        };
    }

    public static float GetLayerScaleFactor(MapScale scale) => scale switch
    {
        MapScale.StarSystem => StarSystemScaleFactor,
        MapScale.Galaxy => GalaxyScaleFactor,
        _ => 1.0f,
    };

    public IReadOnlyList<LedgerEntry> BuildLedgerEntries(MapScale activeScale)
    {
        var entries = new List<LedgerEntry>();

        string scaleInfo = activeScale switch
        {
            MapScale.Planet => string.Create(CultureInfo.InvariantCulture, $"Earth ({PlanetDimensions.Width}x{PlanetDimensions.Height}, E-W Wrap)"),
            MapScale.StarSystem => string.Create(CultureInfo.InvariantCulture, $"Sol System ({StarSystemDimensions.Width}x{StarSystemDimensions.Height}, 3 Visible / Fog)"),
            MapScale.Galaxy => string.Create(CultureInfo.InvariantCulture, $"Home Sector ({GalaxyDimensions.Width}x{GalaxyDimensions.Height}, Home Star / Fog)"),
            _ => activeScale.ToString(),
        };
        entries.Add(new LedgerEntry("Map Scale", activeScale.ToString(), "Active Theater", scaleInfo));

        (int sCol, int sRow) = SettlerCoord.ToOffset();
        entries.Add(new LedgerEntry(
            "Unit",
            "Ancient Settler",
            FormatOffset(sCol, sRow),
            "Ready — Pioneer Wagon (Manual Command)"));

        if (activeScale == MapScale.StarSystem)
        {
            (int sunC, int sunR) = SunCoord.ToOffset();
            (int eC, int eR) = EarthCoord.ToOffset();
            (int mC, int mR) = MoonCoord.ToOffset();
            entries.Add(new LedgerEntry("Celestial", "Sol (Star)", FormatOffset(sunC, sunR), "Visible — Home Star"));
            entries.Add(new LedgerEntry("Celestial", "Earth (Planet)", FormatOffset(eC, eR), "Visible — Homeworld"));
            entries.Add(new LedgerEntry("Celestial", "Luna (Moon)", FormatOffset(mC, mR), "Visible — Orbiting Satellite"));
        }
        else if (activeScale == MapScale.Galaxy)
        {
            (int hC, int hR) = HomeSystemCoord.ToOffset();
            entries.Add(new LedgerEntry("Sector", "Sol System Beacon", FormatOffset(hC, hR), "Visible — Surrounding Hexes in Fog"));
        }

        // Border Crossing & Border Tiles from BorderGrid
        for (int row = 0; row < PlanetDimensions.Height; row++)
        {
            for (int col = 0; col < PlanetDimensions.Width; col++)
            {
                TileBorderState borderState = PlanetBorderGrid.GetTile(col, row);
                if (!borderState.IsBorderTile)
                {
                    continue;
                }

                HexEdgeMask mask = PlanetBorderGrid.GetConnectionMask(col, row);
                if (borderState.IsCrossing)
                {
                    string regime = borderState.CrossingRegime?.ToString() ?? "Unknown";
                    entries.Add(new LedgerEntry(
                        "Checkpoint",
                        "Border Crossing",
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Regime: {regime} | Links: {mask.EdgeCount}")));
                }
                else
                {
                    entries.Add(new LedgerEntry(
                        "Border Line",
                        borderState.Kind.ToString(),
                        FormatOffset(col, row),
                        string.Create(CultureInfo.InvariantCulture, $"Tile-Owned Line | Links: {mask.EdgeCount}")));
                }
            }
        }

        return entries;
    }

    private void PopulateSampleBorders()
    {
        PlanetBorderGrid.Clear();

        ReadOnlySpan<(int Col, int Row, TileBorderState State)> borderTiles =
        [
            (11, 3, TileBorderState.ForStructure(BorderTileKind.Fence)),
            (11, 4, TileBorderState.ForStructure(BorderTileKind.Fence)),
            (11, 5, TileBorderState.ForStructure(BorderTileKind.Wall)),
            (11, 6, TileBorderState.ForStructure(BorderTileKind.FortifiedLine)),
            (11, 7, TileBorderState.ForCrossing(BorderCrossingRegime.Customs)),
            (11, 8, TileBorderState.ForStructure(BorderTileKind.FortifiedLine)),
            (11, 9, TileBorderState.ForStructure(BorderTileKind.Wall)),
            (11, 10, TileBorderState.ForStructure(BorderTileKind.Fence)),
        ];

        foreach ((int col, int row, TileBorderState state) in borderTiles)
        {
            PlanetBorderGrid.SetTile(col, row, state);
        }
    }

    private void AddCoastShorelineRims(SurfaceTool surface, HexCoord coord, Vector3 center, float coastHeight)
    {
        var rimColor = new Color(0.62f, 0.87f, 0.90f);
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!PlanetDimensions.TryResolveNeighbor(coord, dir, out HexCoord neighbor))
            {
                continue;
            }

            (int nCol, int nRow) = neighbor.ToOffset();
            PlanetTerrainKind neighborTerrain = ClassifyPlanetTerrain(nCol, nRow);
            if (neighborTerrain is not (PlanetTerrainKind.DeepOcean or PlanetTerrainKind.Coast))
            {
                HexMeshBuilder.AddShorelineRim(surface, center, PlanetHexRadius * 0.99f, coastHeight, dir, rimColor);
            }
        }
    }

    private void AddCivilizationBorderLine(
        SurfaceTool borderSurface,
        HexCoord coord,
        Vector3 center,
        float elevation,
        BorderTileKind kind,
        HexEdgeMask connections)
    {
        float halfWidth = kind switch
        {
            BorderTileKind.Fence => 0.050f,
            BorderTileKind.Wall => 0.068f,
            _ => 0.082f,
        };

        float y = elevation + 0.025f;
        Vector3 hub = new(center.X, y, center.Z);
        HexMeshBuilder.AddHexCap(
            borderSurface,
            hub,
            halfWidth * 1.45f,
            y,
            y + 0.030f,
            CivilizationBorderColor,
            CivilizationBorderSideColor);

        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            float edgeY = GetSharedBorderEdgeHeight(coord, dir, elevation);
            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            var end = new Vector3(edgeMid.X, edgeY, edgeMid.Z);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                hub,
                end,
                halfWidth,
                0.030f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }
    }

    private void AddBorderCrossingOverlay(
        SurfaceTool borderSurface,
        SurfaceTool propSurface,
        SurfaceTool beaconSurface,
        HexCoord coord,
        Vector3 center,
        float elevation,
        HexEdgeMask connections)
    {
        // Cleanly interrupt the border line across the crossing tile (stubs only near incoming edges)
        float y = elevation + 0.025f;
        foreach (HexDirection dir in HexDirectionExtensions.All)
        {
            if (!connections.HasEdge(dir))
            {
                continue;
            }

            float edgeY = GetSharedBorderEdgeHeight(coord, dir, elevation);
            Vector3 edgeMid = center + HexGridLayout.GetEdgeMidpointOffset(dir, PlanetHexRadius);
            Vector3 stubStart = center.Lerp(edgeMid, 0.56f);
            float stubY = Mathf.Lerp(y, edgeY, 0.56f);
            HexMeshBuilder.AddRibbonSegment(
                borderSurface,
                new Vector3(stubStart.X, stubY, stubStart.Z),
                new Vector3(edgeMid.X, edgeY, edgeMid.Z),
                0.068f,
                0.030f,
                CivilizationBorderColor,
                CivilizationBorderSideColor);
        }

        // Two subtle checkpoint pylons flanking the East-West road transit lane
        var pylonBody = new Color(0.24f, 0.34f, 0.44f);
        var pylonCap = new Color(0.95f, 0.78f, 0.28f);
        Vector3 northPylon = new(center.X, elevation + 0.14f, center.Z - 0.30f);
        Vector3 southPylon = new(center.X, elevation + 0.14f, center.Z + 0.30f);

        HexMeshBuilder.AddBox(propSurface, northPylon, new Vector3(0.14f, 0.28f, 0.14f), pylonCap, pylonBody);
        HexMeshBuilder.AddBox(propSurface, southPylon, new Vector3(0.14f, 0.28f, 0.14f), pylonCap, pylonBody);

        // Bright open-passage indicator beacons atop the pylons + central transit chevron strip
        HexMeshBuilder.AddBox(beaconSurface, northPylon + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.10f, 0.06f, 0.10f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddBox(beaconSurface, southPylon + new Vector3(0.0f, 0.16f, 0.0f), new Vector3(0.10f, 0.06f, 0.10f), PassageBeaconColor, PassageBeaconColor);
        HexMeshBuilder.AddRibbonSegment(
            beaconSurface,
            new Vector3(center.X - 0.24f, elevation + 0.032f, center.Z),
            new Vector3(center.X + 0.24f, elevation + 0.032f, center.Z),
            0.055f,
            0.015f,
            PassageBeaconColor,
            PassageBeaconColor);
    }

    private void AddRoadCorridor(SurfaceTool surface)
    {
        ReadOnlySpan<(int Col, int Row)> roadTiles =
        [
            (7, 7),
            (8, 7),
            (9, 7),
            (10, 7),
            (11, 7),
            (12, 7),
            (13, 7),
            (14, 7),
        ];

        var roadTop = new Color(0.84f, 0.74f, 0.54f);
        var roadSide = new Color(0.62f, 0.52f, 0.36f);

        for (int i = 0; i < roadTiles.Length - 1; i++)
        {
            (int c0, int r0) = roadTiles[i];
            (int c1, int r1) = roadTiles[i + 1];

            float h0 = GetTerrainStyle(ClassifyPlanetTerrain(c0, r0)).Height + 0.016f;
            float h1 = GetTerrainStyle(ClassifyPlanetTerrain(c1, r1)).Height + 0.016f;

            Vector3 p0 = HexGridLayout.GetHexCenter(c0, r0, PlanetHexRadius, h0);
            Vector3 p1 = HexGridLayout.GetHexCenter(c1, r1, PlanetHexRadius, h1);

            HexMeshBuilder.AddRibbonSegment(surface, p0, p1, 0.095f, 0.016f, roadTop, roadSide);
        }
    }

    private static void AddFogHex(SurfaceTool fogSurface, Vector3 center, float radius, float y, Color fogColor)
    {
        HexMeshBuilder.AddHexCap(fogSurface, center, radius, y - 0.02f, y, fogColor, fogColor);
    }

    private PlanetTerrainKind ClassifyPlanetTerrain(int col, int row)
    {
        if (row <= 1 || row >= PlanetDimensions.Height - 2 || col <= 2 || col >= PlanetDimensions.Width - 3)
        {
            return PlanetTerrainKind.DeepOcean;
        }

        if (row == 2 || row == PlanetDimensions.Height - 3 || col == 3 || col == PlanetDimensions.Width - 4)
        {
            return PlanetTerrainKind.Coast;
        }

        // Keep Settler hex, BorderCrossing, and Road corridor cleanly passable
        if ((col, row) == SettlerCoord.ToOffset() || (col, row) == CrossingCoord.ToOffset() || (row == 7 && col is >= 7 and <= 14))
        {
            return PlanetTerrainKind.Grassland;
        }

        if (col == 11 && row is >= 3 and <= 10)
        {
            return row is 4 or 9 ? PlanetTerrainKind.PineForest : PlanetTerrainKind.Grassland;
        }

        int hash = ((col * 37) ^ (row * 53)) & 0x7;
        return hash switch
        {
            0 or 1 => PlanetTerrainKind.Mountain,
            2 or 3 => PlanetTerrainKind.PineForest,
            _ => PlanetTerrainKind.Grassland,
        };
    }

    private static bool IsPlanetFogged(int col, int row) =>
        row == 0 || row == 13 || col <= 1 || col >= 20;

    private static (float Height, float Bevel, Color Top, Color BevelColor, Color Skirt) GetTerrainStyle(PlanetTerrainKind kind) =>
        kind switch
        {
            PlanetTerrainKind.DeepOcean => (
                0.06f,
                0.02f,
                new Color(0.09f, 0.24f, 0.39f),
                new Color(0.07f, 0.19f, 0.32f),
                new Color(0.05f, 0.14f, 0.24f)),
            PlanetTerrainKind.Coast => (
                0.13f,
                0.02f,
                new Color(0.16f, 0.44f, 0.56f),
                new Color(0.13f, 0.36f, 0.47f),
                new Color(0.09f, 0.26f, 0.35f)),
            PlanetTerrainKind.PineForest => (
                0.28f,
                0.05f,
                new Color(0.24f, 0.45f, 0.25f),
                new Color(0.19f, 0.37f, 0.20f),
                new Color(0.14f, 0.26f, 0.15f)),
            PlanetTerrainKind.Mountain => (
                0.38f,
                0.06f,
                new Color(0.45f, 0.47f, 0.49f),
                new Color(0.36f, 0.38f, 0.40f),
                new Color(0.25f, 0.27f, 0.29f)),
            _ => (
                0.24f,
                0.04f,
                new Color(0.38f, 0.58f, 0.30f),
                new Color(0.31f, 0.48f, 0.24f),
                new Color(0.22f, 0.35f, 0.18f)),
        };

    private static MeshInstance3D CreateMeshNode(string name, ArrayMesh mesh, Material material)
    {
        return new MeshInstance3D
        {
            Name = name,
            Mesh = mesh,
            MaterialOverride = material,
        };
    }

    private static MeshInstance3D CreateCelestialBody(string name, Vector3 position, float radius, Color albedo, float emissiveStrength)
    {
        var material = new StandardMaterial3D
        {
            AlbedoColor = albedo,
            Roughness = 0.55f,
            EmissionEnabled = emissiveStrength > 0.0f,
            Emission = albedo,
            EmissionEnergyMultiplier = emissiveStrength,
        };

        return new MeshInstance3D
        {
            Name = name,
            Position = position,
            Mesh = new SphereMesh
            {
                Radius = radius,
                Height = radius * 2.0f,
                Rings = 16,
                RadialSegments = 24,
            },
            MaterialOverride = material,
        };
    }

    private static StandardMaterial3D CreateFogMaterial()
    {
        return new StandardMaterial3D
        {
            VertexColorUseAsAlbedo = true,
            Transparency = BaseMaterial3D.TransparencyEnum.Alpha,
            ShadingMode = BaseMaterial3D.ShadingModeEnum.Unshaded,
            CullMode = BaseMaterial3D.CullModeEnum.Disabled,
        };
    }

    private float GetSharedBorderEdgeHeight(HexCoord coord, HexDirection direction, float centerElevation)
    {
        if (!PlanetDimensions.TryResolveNeighbor(coord, direction, out HexCoord neighbor))
        {
            return centerElevation + 0.025f;
        }

        (int nCol, int nRow) = neighbor.ToOffset();
        float neighborElevation = GetTerrainStyle(ClassifyPlanetTerrain(nCol, nRow)).Height;
        return ((centerElevation + neighborElevation) * 0.5f) + 0.025f;
    }

    private static string FormatOffset(int col, int row) =>
        string.Create(CultureInfo.InvariantCulture, $"({col}, {row})");

    private enum PlanetTerrainKind
    {
        DeepOcean,
        Coast,
        Grassland,
        PineForest,
        Mountain,
    }
}
