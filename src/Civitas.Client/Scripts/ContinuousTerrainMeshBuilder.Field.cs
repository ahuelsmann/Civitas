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
    public const int SubDivisionsPerHex = 4;
    public const int PolarDetailRows = 4;

    private static readonly float Sqrt3 = MathF.Sqrt(3.0f);

    private readonly struct TileSample
    {
        public required TerrainKind Kind { get; init; }
        public required bool IsWater { get; init; }
        public required float BaseHeight { get; init; }
        public required float ShallowTarget { get; init; }
        public required Color LandColor { get; init; }
    }

    internal readonly struct GridVertex
    {
        public required Vector3 Position { get; init; }
        public required Color LandColor { get; init; }
        public required float Shallow { get; init; }
    }

    private readonly HexMapDimensions _dimensions;
    private readonly PlanetBodyKind _bodyKind;
    private readonly VisualSkin3DProfile _skin;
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
        float hexRadius)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(planetMap);
        ArgumentNullException.ThrowIfNull(skin);

        _dimensions = session.Dimensions;
        _bodyKind = bodyKind;
        _skin = skin;
        _hexRadius = hexRadius;
        _colSpacing = Sqrt3 * hexRadius;
        _rowSpacing = 1.5f * hexRadius;
        _wrapPeriodX = _dimensions.WrapsEastWest ? _dimensions.Width * _colSpacing : 0.0f;
        _hasLiquidOcean = bodyKind is PlanetBodyKind.Terrestrial or PlanetBodyKind.IceWorld;

        _tiles = new TileSample[_dimensions.Width * _dimensions.Height];
        for (int row = 0; row < _dimensions.Height; row++)
        {
            for (int col = 0; col < _dimensions.Width; col++)
            {
                TerrainKind kind = session.GetTerrain(col, row);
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

                _tiles[(row * _dimensions.Width) + col] = new TileSample
                {
                    Kind = kind,
                    IsWater = isWater,
                    BaseHeight = baseH,
                    ShallowTarget = shallow,
                    LandColor = biomeCol,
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

        BuildGridCache();
    }

    public HexMapDimensions Dimensions => _dimensions;
    public PlanetBodyKind BodyKind => _bodyKind;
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

    private void BuildGridCache()
    {
        for (int iz = 0; iz < _nz; iz++)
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
                    LandColor = sample.LandColor,
                    Shallow = sample.Shallow,
                };
            }
        }
    }

    private (float Jx, float Jz) EvaluateVertexJitter(int ix, int iz)
    {
        if (iz == 0 || iz == _nz - 1)
        {
            return (0.0f, 0.0f);
        }

        if (!_dimensions.WrapsEastWest && (ix == 0 || ix == _nx - 1))
        {
            return (0.0f, 0.0f);
        }

        int canonIx = _dimensions.WrapsEastWest ? Mod(ix, _nx) : ix;
        uint hash = unchecked((uint)((canonIx * 73856093) ^ (iz * 19349663) ^ 0x51A7));
        hash ^= hash >> 16;
        hash *= 0x7FEB352Du;
        hash ^= hash >> 15;
        float ux = ((hash & 0xFFFF) / 65535.0f) - 0.5f;
        float uz = (((hash >> 16) & 0xFFFF) / 65535.0f) - 0.5f;
        return (ux * _stepX * 0.28f, uz * _stepZ * 0.28f);
    }

    private bool TrySampleCachedTriangleHeight(float worldX, float worldZ, out float height)
    {
        if (worldZ < _minZ || worldZ >= MaxZ)
        {
            height = 0.0f;
            return false;
        }

        float wx = WrapWorldX(worldX);
        if (!_dimensions.WrapsEastWest && (wx < _minX || wx >= MaxX))
        {
            height = 0.0f;
            return false;
        }

        int baseIx = (int)MathF.Floor((wx - _minX) / _stepX);
        int baseIz = (int)MathF.Floor((worldZ - _minZ) / _stepZ);

        for (int dz = -1; dz <= 1; dz++)
        {
            int iz = baseIz + dz;
            if (iz < 0 || iz >= _nz - 1)
            {
                continue;
            }

            for (int dx = -1; dx <= 1; dx++)
            {
                int ix = baseIx + dx;
                if (!_dimensions.WrapsEastWest && (ix < 0 || ix >= _nx - 1))
                {
                    continue;
                }

                float shiftX = 0.0f;
                int wrappedIx = ix;
                if (_dimensions.WrapsEastWest)
                {
                    if (ix < 0)
                    {
                        wrappedIx = ix + _nx;
                        shiftX = -_wrapPeriodX;
                    }
                    else if (ix >= _nx)
                    {
                        wrappedIx = ix - _nx;
                        shiftX = _wrapPeriodX;
                    }
                }

                Vector3 p00 = GetGridVertex(wrappedIx, iz).Position + new Vector3(shiftX, 0.0f, 0.0f);
                Vector3 p10 = GetGridVertex(wrappedIx + 1, iz).Position + new Vector3(shiftX + (wrappedIx + 1 >= _nx && _dimensions.WrapsEastWest ? _wrapPeriodX : 0.0f), 0.0f, 0.0f);
                Vector3 p01 = GetGridVertex(wrappedIx, iz + 1).Position + new Vector3(shiftX, 0.0f, 0.0f);
                Vector3 p11 = GetGridVertex(wrappedIx + 1, iz + 1).Position + new Vector3(shiftX + (wrappedIx + 1 >= _nx && _dimensions.WrapsEastWest ? _wrapPeriodX : 0.0f), 0.0f, 0.0f);

                bool flipDiag = ((ix + iz) & 1) == 1;
                if (flipDiag)
                {
                    if (TryInterpolateTriangleXZ(wx, worldZ, p00, p10, p11, out height) ||
                        TryInterpolateTriangleXZ(wx, worldZ, p00, p11, p01, out height))
                    {
                        return true;
                    }
                }
                else
                {
                    if (TryInterpolateTriangleXZ(wx, worldZ, p00, p10, p01, out height) ||
                        TryInterpolateTriangleXZ(wx, worldZ, p10, p11, p01, out height))
                    {
                        return true;
                    }
                }
            }
        }

        height = 0.0f;
        return false;
    }

    private static bool TryInterpolateTriangleXZ(float px, float pz, Vector3 a, Vector3 b, Vector3 c, out float y)
    {
        float v0x = b.X - a.X;
        float v0z = b.Z - a.Z;
        float v1x = c.X - a.X;
        float v1z = c.Z - a.Z;
        float v2x = px - a.X;
        float v2z = pz - a.Z;

        float denom = (v0x * v1z) - (v1x * v0z);
        if (MathF.Abs(denom) < 1e-7f)
        {
            y = 0.0f;
            return false;
        }

        float invDenom = 1.0f / denom;
        float u = ((v2x * v1z) - (v1x * v2z)) * invDenom;
        float v = ((v0x * v2z) - (v2x * v0z)) * invDenom;
        float w = 1.0f - u - v;
        if (u >= -1e-4f && v >= -1e-4f && w >= -1e-4f)
        {
            y = (w * a.Y) + (u * b.Y) + (v * c.Y);
            return true;
        }

        y = 0.0f;
        return false;
    }

    private readonly record struct FieldSample(float TerrainBedY, Color LandColor, float Shallow);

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

        // Elevation sculpting: rolling hills, grand merged mountain massifs, and seamless volcano calderas.
        float shoreRamp = _hasLiquidOcean ? SmoothStep(0.36f, 0.64f, landWeight) : 1.0f;
        float interiorMask = _hasLiquidOcean ? SmoothStep(0.48f, 0.72f, landWeight) : 1.0f;

        float rollingNoise = PeriodicFbm(wx, worldZ, scale: 0.56f, octaves: 2, seedOff: 11.4f);
        float meadowRelief = _bodyKind == PlanetBodyKind.Moon
            ? (rollingNoise - 0.45f) * 0.16f
            : (rollingNoise - 0.44f) * 0.14f;

        float ridgeNoise = PeriodicRidgedFbm(wx, worldZ, scale: 0.58f, seedOff: 21.7f);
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
        float bedY = _hasLiquidOcean
            ? Mathf.Lerp(-0.11f, fullLandY, shoreRamp)
            : fullLandY;

        // Biome -> Golden Beach -> Granite Slope -> Snow Cap color blending.
        Color finalColor = baseLandCol;
        if (_hasLiquidOcean)
        {
            float beachBand = SmoothStep(0.74f, 0.53f, landWeight) * (1.0f - Math.Clamp(mountainN * 1.4f, 0.0f, 0.85f)) * (1.0f - Math.Clamp(marshN, 0.0f, 0.8f));
            Color shoreSand = snowN > 0.42f
                ? Color.FromHtml("#BAC4CE")
                : tundraN > 0.48f
                    ? Color.FromHtml("#8B978C")
                    : _skin.BeachSandTopColor;
            Color wetSand = shoreSand.Darkened(0.10f);
            Color blendedShore = wetSand.Lerp(shoreSand, SmoothStep(0.42f, 0.56f, landWeight));
            finalColor = finalColor.Lerp(blendedShore, Math.Clamp(beachBand, 0.0f, 1.0f));
        }

        float elevAbovePlains = bedY - 0.26f;
        if (_bodyKind == PlanetBodyKind.Terrestrial)
        {
            float rockNoise = (PeriodicFbm(wx, worldZ, scale: 1.35f, octaves: 2, seedOff: 7.9f) - 0.5f) * 0.14f;
            float rockMask = SmoothStep(0.20f, 0.50f, elevAbovePlains + rockNoise) * Math.Clamp((mtnEnvelope * 1.40f) + (hillsN * 0.20f), 0.0f, 1.0f);
            Color graniteWarm = Color.FromHtml("#87796C");
            Color graniteCool = Color.FromHtml("#6E645B");
            Color rockCol = graniteCool.Lerp(graniteWarm, Math.Clamp(0.45f + (ridgeNoise * 0.5f), 0.0f, 1.0f));
            finalColor = finalColor.Lerp(rockCol, Math.Clamp(rockMask, 0.0f, 1.0f));

            float volcanoSuppress = 1.0f - Math.Clamp((volcanoN * 2.5f) + (volcanoLift * 1.5f), 0.0f, 1.0f);
            float snowMask = SmoothStep(0.88f, 1.18f, elevAbovePlains + (rockNoise * 0.65f)) * Math.Clamp(mtnEnvelope * 1.45f, 0.0f, 1.0f) * volcanoSuppress;
            Color snowCap = Color.FromHtml("#F2F6FA");
            finalColor = finalColor.Lerp(snowCap, Math.Clamp(snowMask, 0.0f, 1.0f));

            if (volcanoN > 0.15f || volcanoLift > 0.10f)
            {
                float volcBlend = Math.Clamp(MathF.Max(volcanoN * 1.25f, volcanoLift * 1.35f), 0.0f, 1.0f);
                Color basalt = Color.FromHtml("#4A3F3B");
                finalColor = finalColor.Lerp(basalt, volcBlend);
            }
        }
        else if (_bodyKind == PlanetBodyKind.DesertWorld)
        {
            float rockMask = SmoothStep(0.26f, 0.72f, elevAbovePlains) * Math.Clamp(mtnEnvelope + volcanoN + (hillsN * 0.3f), 0.0f, 1.0f);
            finalColor = finalColor.Lerp(Color.FromHtml("#6C392B"), rockMask * 0.85f);
        }

        // Subtle continuous tonal variation across rolling hills for painterly depth.
        float tonalGrain = (rollingNoise - 0.5f) * 0.07f;
        finalColor = new Color(
            Math.Clamp(finalColor.R + tonalGrain, 0.03f, 0.96f),
            Math.Clamp(finalColor.G + tonalGrain, 0.03f, 0.96f),
            Math.Clamp(finalColor.B + (tonalGrain * 0.7f), 0.03f, 0.96f),
            1.0f);

        float shallow = ComputeWaterShallowness(wx, worldZ, landWeight, shallowSum * invSumW);
        return new FieldSample(bedY, finalColor, shallow);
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
