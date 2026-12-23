using Civitas.Application.Presentation;
using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

/// <summary>
/// Continuous periodic world-space height, biome color, and coastal depth field sampled across
/// neighboring <see cref="HexCoord"/> tiles using a C² radial kernel and low-frequency domain warp.
/// Eliminates 120° hex sawtooth coastlines and sharp tile seams while preserving exact hex coordinates.
/// </summary>
internal sealed partial class ContinuousTerrainField
{
    public const float WaterLevel = 0.065f;
    public const int SubDivisionsPerHex = 3;
    public const int PolarDetailRows = 4;

    private static readonly float Sqrt3 = MathF.Sqrt(3.0f);

    private readonly struct TileSample
    {
        public required TerrainKind Kind { get; init; }
        public required bool IsWater { get; init; }
        public required float BaseHeight { get; init; }
        public required float ShallowTarget { get; init; }
        public required Color LandColor { get; init; }
        public required bool IsRiverFloodplain { get; init; }
    }

    internal readonly struct GridVertex
    {
        public required Vector3 Position { get; init; }
        public required Vector3 Normal { get; init; }
        public required Color LandColor { get; init; }
        public required float Shallow { get; init; }
        public required Color BiomeWeights0 { get; init; }
        public required Color BiomeWeights1 { get; init; }
        public required Color BiomeWeights2 { get; init; }
    }

    private readonly HexMapDimensions _dimensions;
    private readonly PlanetKind _planetKind;
    private readonly PlanetBodyKind _bodyKind;
    private readonly PlanetVisualTheme _visualTheme;
    private readonly VisualSkin3DProfile _skin;
    private readonly ulong _planetSeed;
    private readonly float _marsRiftCenterAngle;
    private readonly float _marsRiftLatNorm;
    private readonly float _marsOlympusAngle;
    private readonly float _marsOlympusLatNorm;
    private readonly float _hexRadius;
    private readonly float _colSpacing;
    private readonly float _rowSpacing;
    private readonly float _wrapPeriodX;
    private readonly bool _hasLiquidOcean;

    private readonly TileSample[] _tiles;
    private readonly int _nx;
    private readonly int _nz;
    private readonly float _minX;
    private readonly float _minZ;
    private readonly float _stepX;
    private readonly float _stepZ;
    private readonly GridVertex[] _grid;

    public ContinuousTerrainField(
        PlanetTurnSession session,
        PlanetMap planetMap,
        PlanetBodyKind bodyKind,
        VisualSkin3DProfile skin,
        float hexRadius,
        CancellationToken cancellationToken = default)
        : this(
            SnapshotTerrain(session),
            planetMap,
            bodyKind,
            skin,
            hexRadius,
            visualThemeOverride: null,
            cancellationToken)
    {
    }

    public ContinuousTerrainField(
        PlanetTurnSession session,
        PlanetMap planetMap,
        PlanetBodyKind bodyKind,
        VisualSkin3DProfile skin,
        float hexRadius,
        PlanetVisualTheme? visualThemeOverride,
        CancellationToken cancellationToken = default)
        : this(
            SnapshotTerrain(session),
            planetMap,
            bodyKind,
            skin,
            hexRadius,
            visualThemeOverride,
            cancellationToken)
    {
    }

    public ContinuousTerrainField(
        TerrainKind[] terrainSnapshot,
        PlanetMap planetMap,
        PlanetBodyKind bodyKind,
        VisualSkin3DProfile skin,
        float hexRadius,
        CancellationToken cancellationToken = default)
        : this(
            terrainSnapshot,
            planetMap,
            bodyKind,
            skin,
            hexRadius,
            visualThemeOverride: null,
            cancellationToken)
    {
    }

    public ContinuousTerrainField(
        TerrainKind[] terrainSnapshot,
        PlanetMap planetMap,
        PlanetBodyKind bodyKind,
        VisualSkin3DProfile skin,
        float hexRadius,
        PlanetVisualTheme? visualThemeOverride,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(terrainSnapshot);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(skin);
        cancellationToken.ThrowIfCancellationRequested();

        _dimensions = planetMap.Dimensions;
        if (terrainSnapshot.Length != _dimensions.TotalTiles)
        {
            throw new ArgumentException(
                $"Expected {_dimensions.TotalTiles} terrain tiles, got {terrainSnapshot.Length}.",
                nameof(terrainSnapshot));
        }

        _planetKind = planetMap.Kind;
        _bodyKind = bodyKind;
        _visualTheme = visualThemeOverride
            ?? PlanetVisualArchetypeCatalog.Resolve(planetMap.PlanetArchetypeId, planetMap.Kind, bodyKind);
        _skin = skin;
        _planetSeed = planetMap.Seed.Value;
        (_marsRiftCenterAngle, _marsRiftLatNorm, _marsOlympusAngle, _marsOlympusLatNorm) =
            ComputeMarsLandmarkFields(planetMap, bodyKind);
        _hexRadius = hexRadius;
        _colSpacing = Sqrt3 * hexRadius;
        _rowSpacing = 1.5f * hexRadius;
        _wrapPeriodX = _dimensions.WrapsEastWest ? _dimensions.Width * _colSpacing : 0.0f;
        _hasLiquidOcean = _visualTheme.HasLiquidOcean;

        HashSet<HexCoord>? riverFloodplainTiles = BuildRiverFloodplainTileSet(planetMap, bodyKind);

        _tiles = new TileSample[_dimensions.Width * _dimensions.Height];
        for (int row = 0; row < _dimensions.Height; row++)
        {
            for (int col = 0; col < _dimensions.Width; col++)
            {
                int idx = (row * _dimensions.Width) + col;
                TerrainKind kind = terrainSnapshot[idx];
                TerrainVariant variant = TerrainVariantCatalog.ResolveEffectiveVariant(
                    bodyKind,
                    kind,
                    planetMap.GetTerrainVariant(col, row));
                bool isWater = _hasLiquidOcean && kind.IsWaterTerrain();
                float baseH = ResolveBiomeBaseHeight(kind);
                float shallow = kind switch
                {
                    TerrainKind.CoralReef => 0.84f,
                    TerrainKind.Coast => 0.56f,
                    TerrainKind.Ocean => 0.0f,
                    _ => 1.0f,
                };
                Color biomeCol = ResolveSunnyBiomeColor(kind, variant, bodyKind, skin, col, row);
                bool isRiverFloodplain = riverFloodplainTiles is not null &&
                    riverFloodplainTiles.Contains(HexCoord.FromOffset(col, row));

                _tiles[idx] = new TileSample
                {
                    Kind = kind,
                    IsWater = isWater,
                    BaseHeight = baseH,
                    ShallowTarget = shallow,
                    LandColor = biomeCol,
                    IsRiverFloodplain = isRiverFloodplain,
                };
            }
        }

        _stepX = _colSpacing / SubDivisionsPerHex;
        _stepZ = _rowSpacing / SubDivisionsPerHex;
        _minX = _dimensions.WrapsEastWest ? 0.0f : -0.5f * _colSpacing;
        _nx = _dimensions.WrapsEastWest
            ? _dimensions.Width * SubDivisionsPerHex
            : (_dimensions.Width * SubDivisionsPerHex) + (SubDivisionsPerHex / 2) + 1;
        _minZ = -PolarDetailRows * _rowSpacing;
        int totalDetailRows = (_dimensions.Height - 1) + (2 * PolarDetailRows);
        _nz = (totalDetailRows * SubDivisionsPerHex) + 1;
        _grid = new GridVertex[_nx * _nz];

        BuildGridCache(cancellationToken);
    }

    internal static TerrainKind[] SnapshotTerrain(PlanetTurnSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        HexMapDimensions dims = session.Dimensions;
        var snapshot = new TerrainKind[dims.TotalTiles];
        for (int row = 0; row < dims.Height; row++)
        {
            for (int col = 0; col < dims.Width; col++)
            {
                snapshot[(row * dims.Width) + col] = session.GetTerrain(col, row);
            }
        }

        return snapshot;
    }

    public HexMapDimensions Dimensions => _dimensions;
    public PlanetBodyKind BodyKind => _bodyKind;
    public PlanetVisualTheme VisualTheme => _visualTheme;
    public bool HasLiquidOcean => _hasLiquidOcean;
    public float HexRadius => _hexRadius;
    public float ColSpacing => _colSpacing;
    public float RowSpacing => _rowSpacing;
    public float WrapPeriodX => _wrapPeriodX;
    public int GridWidth => _nx;
    public int GridHeight => _nz;
    public float MinX => _minX;
    public float MaxX => _minX + ((_nx - 1) * _stepX);
    public float MinZ => _minZ;
    public float MaxZ => _minZ + ((_nz - 1) * _stepZ);
    public float StepX => _stepX;
    public float StepZ => _stepZ;

    public GridVertex GetGridVertex(int ix, int iz)
    {
        int wx = _dimensions.WrapsEastWest ? Mod(ix, _nx) : Math.Clamp(ix, 0, _nx - 1);
        int wz = Math.Clamp(iz, 0, _nz - 1);
        return _grid[(wz * _nx) + wx];
    }

    public float SampleTerrainBedHeight(float worldX, float worldZ)
    {
        if (TrySampleCachedTriangleHeight(worldX, worldZ, out float triY))
        {
            return triY;
        }

        return EvaluateFieldPoint(worldX, worldZ).TerrainBedY;
    }

    public float SampleSurfaceHeight(float worldX, float worldZ)
    {
        float bedY = SampleTerrainBedHeight(worldX, worldZ);
        return _hasLiquidOcean ? MathF.Max(bedY, WaterLevel) : bedY;
    }

    public bool IsDryLand(float worldX, float worldZ)
    {
        if (!_hasLiquidOcean)
        {
            return true;
        }

        return SampleTerrainBedHeight(worldX, worldZ) > WaterLevel + 0.025f;
    }

    public float SampleTilePeakHeight(int canonicalCol, int row)
    {
        int clampedRow = Math.Clamp(row, 0, _dimensions.Height - 1);
        int safeCol = _dimensions.WrapsEastWest
            ? _dimensions.WrapOffsetColumn(canonicalCol)
            : Math.Clamp(canonicalCol, 0, _dimensions.Width - 1);
        Vector3 center = HexGridLayout.GetHexCenter(safeCol, clampedRow, _hexRadius);
        float maxY = SampleSurfaceHeight(center.X, center.Z);
        TerrainKind kind = _tiles[(clampedRow * _dimensions.Width) + safeCol].Kind;
        if (kind is TerrainKind.Mountain or TerrainKind.Volcano or TerrainKind.Hills)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector3 c = center + HexGridLayout.GetCornerOffset(i, _hexRadius * 0.45f);
                maxY = MathF.Max(maxY, SampleSurfaceHeight(c.X, c.Z));
            }
        }

        return maxY;
    }

    private void BuildGridCache(CancellationToken cancellationToken)
    {
        var parallelOptions = new ParallelOptions { CancellationToken = cancellationToken };

        Parallel.For(0, _nz, parallelOptions, iz =>
        {
            float baseZ = _minZ + (iz * _stepZ);
            for (int ix = 0; ix < _nx; ix++)
            {
                float baseX = _minX + (ix * _stepX);
                (float jx, float jz) = EvaluateVertexJitter(ix, iz);
                float vx = baseX + jx;
                float vz = baseZ + jz;

                FieldSample sample = EvaluateFieldPoint(vx, vz);
                _grid[(iz * _nx) + ix] = new GridVertex
                {
                    Position = new Vector3(vx, sample.TerrainBedY, vz),
                    Normal = Vector3.Up,
                    LandColor = sample.LandColor,
                    Shallow = sample.Shallow,
                    BiomeWeights0 = sample.BiomeWeights0,
                    BiomeWeights1 = sample.BiomeWeights1,
                    BiomeWeights2 = sample.BiomeWeights2,
                };
            }
        });

        cancellationToken.ThrowIfCancellationRequested();

        // Compute smooth continuous terrain normals into a separate array (zero data race) using actual jittered vertex positions.
        var computedNormals = new Vector3[_nx * _nz];
        Parallel.For(0, _nz, parallelOptions, iz =>
        {
            int izM = Math.Max(0, iz - 1);
            int izP = Math.Min(_nz - 1, iz + 1);

            for (int ix = 0; ix < _nx; ix++)
            {
                int ixM = _dimensions.WrapsEastWest ? Mod(ix - 1, _nx) : Math.Max(0, ix - 1);
                int ixP = _dimensions.WrapsEastWest ? Mod(ix + 1, _nx) : Math.Min(_nx - 1, ix + 1);

                Vector3 pL = _grid[(iz * _nx) + ixM].Position;
                Vector3 pR = _grid[(iz * _nx) + ixP].Position;
                Vector3 pD = _grid[(izM * _nx) + ix].Position;
                Vector3 pU = _grid[(izP * _nx) + ix].Position;

                float dx = pR.X - pL.X;
                if (_dimensions.WrapsEastWest)
                {
                    if (ix == 0) dx += _wrapPeriodX;
                    if (ix == _nx - 1) dx += _wrapPeriodX;
                }

                dx = MathF.Max(1e-4f, dx);
                float dz = MathF.Max(1e-4f, pU.Z - pD.Z);
                computedNormals[(iz * _nx) + ix] = new Vector3(-(pR.Y - pL.Y) / dx, 1.0f, -(pU.Y - pD.Y) / dz).Normalized();
            }
        });

        for (int i = 0; i < _grid.Length; i++)
        {
            GridVertex cur = _grid[i];
            _grid[i] = new GridVertex
            {
                Position = cur.Position,
                Normal = computedNormals[i],
                LandColor = cur.LandColor,
                Shallow = cur.Shallow,
                BiomeWeights0 = cur.BiomeWeights0,
                BiomeWeights1 = cur.BiomeWeights1,
                BiomeWeights2 = cur.BiomeWeights2,
            };
        }
    }

    private readonly record struct FieldSample(
        float TerrainBedY,
        Color LandColor,
        float Shallow,
        Color BiomeWeights0,
        Color BiomeWeights1,
        Color BiomeWeights2);

    private FieldSample EvaluateFieldPoint(float worldX, float worldZ)
    {
        float wx = WrapWorldX(worldX);
        (float warpX, float warpZ) = EvaluatePeriodicWarp(wx, worldZ, 0.23f * _hexRadius);
        float sampleX = wx + warpX;
        float sampleZ = worldZ + warpZ;

        HexCoord baseHex = HexGridLayout.WorldToHex(new Vector3(sampleX, 0.0f, sampleZ), _hexRadius);
        float kernelR = 1.84f * _hexRadius;
        float kernelRSq = kernelR * kernelR;

        float sumW = 0.0f;
        float landW = 0.0f;
        float shallowSum = 0.0f;
        float baseHSum = 0.0f;
        float colorSumR = 0.0f;
        float colorSumG = 0.0f;
        float colorSumB = 0.0f;
        float mountainW = 0.0f;
        float hillsW = 0.0f;
        float volcanoW = 0.0f;
        float snowW = 0.0f;
        float tundraW = 0.0f;
        float dunesW = 0.0f;
        float marshW = 0.0f;
        BiomeWeightAccumulator biomeWeights = default;

        float nearestMtnDistSq = float.MaxValue;
        float nearestVolcDistSq = float.MaxValue;

        for (int dr = -2; dr <= 2; dr++)
        {
            for (int dq = -2; dq <= 2; dq++)
            {
                if (Math.Abs(dq + dr) > 2)
                {
                    continue;
                }

                var h = new HexCoord(baseHex.Q + dq, baseHex.R + dr);
                Vector3 hc = HexGridLayout.GetHexCenter(h, _hexRadius);
                float dx = sampleX - hc.X;
                float dz = sampleZ - hc.Z;
                float distSq = (dx * dx) + (dz * dz);
                if (distSq >= kernelRSq)
                {
                    continue;
                }

                float u = 1.0f - (distSq / kernelRSq);
                float w = u * u * u;
                TileSample tile = SampleHexTile(h);

                sumW += w;
                shallowSum += w * tile.ShallowTarget;

                if (!tile.IsWater)
                {
                    landW += w;
                    baseHSum += w * tile.BaseHeight;
                    colorSumR += w * tile.LandColor.R;
                    colorSumG += w * tile.LandColor.G;
                    colorSumB += w * tile.LandColor.B;
                    biomeWeights.AddTileWeight(tile.Kind, _bodyKind, tile.IsRiverFloodplain, w, _visualTheme.Archetype);
                }

                if (tile.Kind == TerrainKind.Mountain)
                {
                    mountainW += w;
                    float rawDistSq = DistanceSqWrapped(wx, worldZ, hc.X, hc.Z);
                    if (rawDistSq < nearestMtnDistSq)
                    {
                        nearestMtnDistSq = rawDistSq;
                    }
                }
                else if (tile.Kind == TerrainKind.Hills)
                {
                    hillsW += w;
                }
                else if (tile.Kind == TerrainKind.Volcano)
                {
                    volcanoW += w;
                    float rawDistSq = DistanceSqWrapped(wx, worldZ, hc.X, hc.Z);
                    if (rawDistSq < nearestVolcDistSq)
                    {
                        nearestVolcDistSq = rawDistSq;
                    }
                }
                else if (tile.Kind == TerrainKind.DesertDunes)
                {
                    dunesW += w;
                }
                else if (tile.Kind == TerrainKind.Marsh)
                {
                    marshW += w;
                }
                else if (tile.Kind == TerrainKind.Tundra)
                {
                    tundraW += w;
                }

                if (tile.Kind is TerrainKind.Snow or TerrainKind.Glacier)
                {
                    snowW += w;
                }
            }
        }

        float invSumW = sumW > 1e-5f ? 1.0f / sumW : 1.0f;
        float rawLandRatio = landW * invSumW;
        float coastFbm = (PeriodicFbm(wx, worldZ, scale: 0.92f, octaves: 2, seedOff: 3.7f) - 0.5f) * 0.068f;
        float landWeight = _hasLiquidOcean ? Math.Clamp(rawLandRatio + coastFbm, 0.0f, 1.0f) : 1.0f;

        float baseLandY = landW > 1e-5f ? baseHSum / landW : 0.24f;
        Color baseLandCol = landW > 1e-5f
            ? new Color(colorSumR / landW, colorSumG / landW, colorSumB / landW)
            : _skin.BeachSandTopColor;

        float hillsN = hillsW * invSumW;
        float mountainN = mountainW * invSumW;
        float volcanoN = volcanoW * invSumW;
        float snowN = snowW * invSumW;
        float tundraN = tundraW * invSumW;
        float dunesN = dunesW * invSumW;
        float marshN = marshW * invSumW;

        float rollingNoise = PeriodicFbm(wx, worldZ, scale: 0.56f, octaves: 2, seedOff: 11.4f);
        float ridgeNoise = PeriodicRidgedFbm(wx, worldZ, scale: 0.58f, seedOff: 21.7f);

        if (TryEvaluateSpecializedPlanetField(
                wx, worldZ, baseLandY, baseLandCol, rollingNoise, ridgeNoise,
                hillsN, mountainN, volcanoN, snowN, dunesN, tundraN, nearestVolcDistSq,
                out FieldSample specializedSample))
        {
            return specializedSample;
        }

        // Elevation sculpting: rolling hills, grand merged mountain massifs, and seamless volcano calderas.
        float shoreRamp = _hasLiquidOcean ? SmoothStep(0.36f, 0.64f, landWeight) : 1.0f;
        float interiorMask = _hasLiquidOcean ? SmoothStep(0.48f, 0.72f, landWeight) : 1.0f;

        float meadowRelief = (rollingNoise - 0.44f) * 0.14f;
        float hillsLift = hillsN * (0.14f + (0.34f * ridgeNoise));

        float mtnEnvelope = MathF.Pow(Math.Clamp(mountainN * 1.24f, 0.0f, 1.0f), 0.74f);
        float localPeak = 0.0f;
        if (nearestMtnDistSq < 1.15f * _hexRadius * _hexRadius)
        {
            float normD = MathF.Sqrt(nearestMtnDistSq) / (1.06f * _hexRadius);
            localPeak = normD < 1.0f ? MathF.Pow(1.0f - normD, 1.25f) * 0.82f : 0.0f;
        }

        float mtnLift = (mtnEnvelope * (0.36f + (0.64f * ridgeNoise))) + (MathF.Sqrt(mtnEnvelope) * localPeak);

        float volcanoLift = 0.0f;
        if (nearestVolcDistSq < 1.65f * _hexRadius * _hexRadius)
        {
            float vr = MathF.Sqrt(nearestVolcDistSq) / _hexRadius;
            float cone = SmoothStep(1.18f, 0.34f, vr) * 0.88f;
            float crater = SmoothStep(0.32f, 0.04f, vr) * 0.26f;
            volcanoLift = MathF.Max(0.0f, cone - crater);
        }

        float duneRidge = PeriodicRidgedFbm(wx, worldZ, scale: 1.08f, seedOff: 43.2f);
        float dunesLift = dunesN * (0.04f + (0.16f * duneRidge));
        float marshDip = marshN * 0.055f;

        float fullLandY = baseLandY + ((meadowRelief + hillsLift + mtnLift + volcanoLift + dunesLift - marshDip) * interiorMask);
        Color macroColorBoost = baseLandCol;
        ApplyAlienMacroGeographyToWetPlanet(
            wx,
            worldZ,
            rollingNoise,
            ridgeNoise,
            hillsN,
            mountainN,
            interiorMask,
            ref fullLandY,
            ref macroColorBoost,
            ref biomeWeights);
        float bedY = _hasLiquidOcean
            ? Mathf.Lerp(-0.11f, fullLandY, shoreRamp)
            : fullLandY;

        // Biome -> Golden Beach -> Granite Slope -> Snow Cap color blending.
        Color finalColor = macroColorBoost;
        if (_hasLiquidOcean)
        {
            float beachBand = SmoothStep(0.74f, 0.53f, landWeight) * (1.0f - Math.Clamp(mountainN * 1.4f, 0.0f, 0.85f)) * (1.0f - Math.Clamp(marshN, 0.0f, 0.8f));
            Color shoreSand = _visualTheme.FluidMode == SurfaceFluidMode.MoltenLava
                ? Color.FromHtml("#292023")
                : _visualTheme.Archetype == PlanetVisualArchetype.BioAlienWorld
                    ? Color.FromHtml("#5CC4B8")
                    : snowN > 0.42f
                        ? Color.FromHtml("#BAC4CE")
                        : tundraN > 0.48f
                            ? Color.FromHtml("#8B978C")
                            : _skin.BeachSandTopColor;
            Color wetSand = shoreSand.Darkened(0.10f);
            Color blendedShore = wetSand.Lerp(shoreSand, SmoothStep(0.42f, 0.56f, landWeight));
            float clampedBeach = Math.Clamp(beachBand, 0.0f, 1.0f);
            finalColor = finalColor.Lerp(blendedShore, clampedBeach);
            BiomePbrLayer shoreLayer = snowN > 0.42f
                ? BiomePbrLayer.SnowIce
                : tundraN > 0.48f
                    ? BiomePbrLayer.Rocky
                    : BiomePbrLayer.Desert;
            biomeWeights.BlendTowards(shoreLayer, clampedBeach);
        }

        float elevAbovePlains = bedY - 0.26f;
        if (_bodyKind == PlanetBodyKind.Terrestrial)
        {
            float rockNoise = (PeriodicFbm(wx, worldZ, scale: 1.35f, octaves: 2, seedOff: 7.9f) - 0.5f) * 0.14f;
            float rockCoverage = Math.Clamp((mtnEnvelope * 1.65f) + (hillsN * 0.35f), 0.0f, 1.0f);
            float rockMask = SmoothStep(0.16f, 0.42f, elevAbovePlains + rockNoise) * rockCoverage;
            Color graniteWarm = Color.FromHtml("#87796C");
            Color graniteCool = Color.FromHtml("#6E645B");
            Color rockCol = graniteCool.Lerp(graniteWarm, Math.Clamp(0.45f + (ridgeNoise * 0.5f), 0.0f, 1.0f));
            float clampedRock = Math.Clamp(rockMask, 0.0f, 1.0f);
            finalColor = finalColor.Lerp(rockCol, clampedRock);
            biomeWeights.BlendTowards(BiomePbrLayer.Rocky, clampedRock);

            float volcanoSuppress = 1.0f - Math.Clamp((volcanoN * 2.5f) + (volcanoLift * 1.5f), 0.0f, 1.0f);
            float snowElevation = elevAbovePlains + (rockNoise * 0.85f) + ((ridgeNoise - 0.5f) * 0.14f);
            float snowMask = SmoothStep(1.16f, 1.50f, snowElevation) * Math.Clamp(mtnEnvelope * 1.40f, 0.0f, 1.0f) * volcanoSuppress;
            Color snowCap = Color.FromHtml("#F2F6FA");
            float clampedSnow = Math.Clamp(snowMask, 0.0f, 1.0f);
            finalColor = finalColor.Lerp(snowCap, clampedSnow);
            biomeWeights.BlendTowards(BiomePbrLayer.SnowIce, clampedSnow);

            if (volcanoN > 0.15f || volcanoLift > 0.10f)
            {
                float volcBlend = Math.Clamp(MathF.Max(volcanoN * 1.25f, volcanoLift * 1.35f), 0.0f, 1.0f);
                Color basalt = Color.FromHtml("#4A3F3B");
                finalColor = finalColor.Lerp(basalt, volcBlend);
                biomeWeights.BlendTowards(BiomePbrLayer.Rocky, volcBlend);
            }
        }

        // Subtle continuous tonal variation across rolling hills for painterly depth.
        float tonalGrain = (rollingNoise - 0.5f) * 0.07f;
        finalColor = new Color(
            Math.Clamp(finalColor.R + tonalGrain, 0.03f, 0.96f),
            Math.Clamp(finalColor.G + tonalGrain, 0.03f, 0.96f),
            Math.Clamp(finalColor.B + (tonalGrain * 0.7f), 0.03f, 0.96f),
            1.0f);

        float shallow = ComputeWaterShallowness(wx, worldZ, landWeight, shallowSum * invSumW);
        (Color w0, Color w1, Color w2) = biomeWeights.ToNormalizedColors();
        return new FieldSample(bedY, finalColor, shallow, w0, w1, w2);
    }

    private float ComputeWaterShallowness(float wx, float wz, float landWeight, float baseShallow)
    {
        if (!_hasLiquidOcean)
        {
            return 0.0f;
        }

        if (landWeight >= 0.495f)
        {
            return 1.0f;
        }

        // Broad coastal lagoon halo radiating organically from the continuous land contour.
        float halo = SmoothStep(0.10f, 0.495f, landWeight);
        float reefBoost = Math.Clamp(baseShallow, 0.0f, 0.92f);
        float combined = MathF.Max(halo * 0.96f, reefBoost);
        float shimmer = (PeriodicFbm(wx, wz, scale: 0.85f, octaves: 2, seedOff: 31.1f) - 0.5f) * 0.06f;
        return Math.Clamp(combined + shimmer, 0.0f, 0.99f);
    }

    private TileSample SampleHexTile(HexCoord coord)
    {
        (int rawCol, int rawRow) = coord.ToOffset();
        if (rawRow < 0 || rawRow >= _dimensions.Height)
        {
            if (_hasLiquidOcean)
            {
                return new TileSample
                {
                    Kind = TerrainKind.Ocean,
                    IsWater = true,
                    BaseHeight = WaterLevel,
                    ShallowTarget = 0.0f,
                    LandColor = _skin.BeachSandTopColor,
                    IsRiverFloodplain = false,
                };
            }

            int clampedRow = Math.Clamp(rawRow, 0, _dimensions.Height - 1);
            int clampedCol = _dimensions.WrapsEastWest ? _dimensions.WrapOffsetColumn(rawCol) : Math.Clamp(rawCol, 0, _dimensions.Width - 1);
            return _tiles[(clampedRow * _dimensions.Width) + clampedCol];
        }

        int col = _dimensions.WrapsEastWest
            ? _dimensions.WrapOffsetColumn(rawCol)
            : Math.Clamp(rawCol, 0, _dimensions.Width - 1);
        return _tiles[(rawRow * _dimensions.Width) + col];
    }

    private float DistanceSqWrapped(float ax, float az, float bx, float bz)
    {
        float dx = MathF.Abs(ax - bx);
        if (_wrapPeriodX > 0.01f && dx > _wrapPeriodX * 0.5f)
        {
            dx = _wrapPeriodX - dx;
        }

        float dz = az - bz;
        return (dx * dx) + (dz * dz);
    }

    private float WrapWorldX(float x)
    {
        if (_wrapPeriodX <= 0.01f)
        {
            return x;
        }

        float m = x % _wrapPeriodX;
        return m < 0.0f ? m + _wrapPeriodX : m;
    }
}
