using Civitas.Core.Generation;
using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Civitas.Core.World;
using Godot;

namespace Civitas.Client;

internal sealed partial class ContinuousTerrainField
{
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

    private (float Wx, float Wz) EvaluatePeriodicWarp(float wx, float wz, float amp)
    {
        float nx = (PeriodicFbm(wx, wz, scale: 0.44f, octaves: 2, seedOff: 2.3f) - 0.5f) * 2.0f;
        float nz = (PeriodicFbm(wx, wz, scale: 0.44f, octaves: 2, seedOff: 17.9f) - 0.5f) * 2.0f;
        return (nx * amp, nz * amp);
    }

    private float PeriodicFbm(float wx, float wz, float scale, int octaves, float seedOff) =>
        SamplePeriodicFbm(wx, wz, _wrapPeriodX, scale, octaves, seedOff);

    private float PeriodicRidgedFbm(float wx, float wz, float scale, float seedOff)
    {
        Vector3 p = ToCylindricalPoint(wx, wz, scale, seedOff);
        float n1 = 1.0f - MathF.Abs((ValueNoise3D(p) * 2.0f) - 1.0f);
        Vector3 p2 = (p * 2.11f) + new Vector3(5.3f, 11.9f, 3.1f);
        float n2 = 1.0f - MathF.Abs((ValueNoise3D(p2) * 2.0f) - 1.0f);
        float ridged = (n1 * 0.68f) + (n2 * 0.32f);
        return ridged * ridged;
    }

    private Vector3 ToCylindricalPoint(float wx, float wz, float scale, float seedOff) =>
        ToCylindricalPointStatic(wx, wz, _wrapPeriodX, scale, seedOff);

    private static float ValueNoise3D(Vector3 p)
    {
        int ix = (int)MathF.Floor(p.X);
        int iy = (int)MathF.Floor(p.Y);
        int iz = (int)MathF.Floor(p.Z);
        float fx = p.X - ix;
        float fy = p.Y - iy;
        float fz = p.Z - iz;

        float ux = fx * fx * fx * ((fx * ((fx * 6.0f) - 15.0f)) + 10.0f);
        float uy = fy * fy * fy * ((fy * ((fy * 6.0f) - 15.0f)) + 10.0f);
        float uz = fz * fz * fz * ((fz * ((fz * 6.0f) - 15.0f)) + 10.0f);

        float n000 = Hash3(ix, iy, iz);
        float n100 = Hash3(ix + 1, iy, iz);
        float n010 = Hash3(ix, iy + 1, iz);
        float n110 = Hash3(ix + 1, iy + 1, iz);
        float n001 = Hash3(ix, iy, iz + 1);
        float n101 = Hash3(ix + 1, iy, iz + 1);
        float n011 = Hash3(ix, iy + 1, iz + 1);
        float n111 = Hash3(ix + 1, iy + 1, iz + 1);

        float nx00 = n000 + ((n100 - n000) * ux);
        float nx10 = n010 + ((n110 - n010) * ux);
        float nx01 = n001 + ((n101 - n001) * ux);
        float nx11 = n011 + ((n111 - n011) * ux);
        float nxy0 = nx00 + ((nx10 - nx00) * uy);
        float nxy1 = nx01 + ((nx11 - nx01) * uy);
        return nxy0 + ((nxy1 - nxy0) * uz);
    }

    private static float Hash3(int x, int y, int z)
    {
        uint h = unchecked((uint)((x * 374761393) + (y * 668265263) + (z * 2147483647)));
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / 16777215.0f;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }

    private static int Mod(int value, int modulus)
    {
        int r = value % modulus;
        return r < 0 ? r + modulus : r;
    }

    private static float ResolveBiomeBaseHeight(TerrainKind kind) =>
        kind switch
        {
            TerrainKind.Marsh => 0.21f,
            TerrainKind.Desert or TerrainKind.Oasis => 0.24f,
            TerrainKind.Grassland or TerrainKind.Plains or TerrainKind.Tundra => 0.25f,
            TerrainKind.Forest or TerrainKind.Snow => 0.26f,
            TerrainKind.Jungle or TerrainKind.DesertDunes => 0.28f,
            TerrainKind.Glacier => 0.30f,
            TerrainKind.Hills or TerrainKind.Mountain or TerrainKind.Volcano => 0.28f,
            _ => WaterLevel,
        };

    private Color ResolveSunnyBiomeColor(
        TerrainKind kind,
        TerrainVariant variant,
        PlanetBodyKind bodyKind,
        VisualSkin3DProfile skin,
        int col,
        int row)
    {
        if (TryResolveExoticBiomeColor(kind, variant, col, row, out Color exoticColor))
        {
            return exoticColor;
        }

        if (bodyKind == PlanetBodyKind.Moon)
        {
            Color moonColor = kind switch
            {
                TerrainKind.DesertDunes => Color.FromHtml("#3C4452"),
                TerrainKind.Hills => Color.FromHtml("#B4BCC7"),
                TerrainKind.Mountain => Color.FromHtml("#B8BFC9"),
                TerrainKind.Desert when (variant.Index & 1) == 1 => Color.FromHtml("#8C94A2"),
                _ => Color.FromHtml("#A4ACB8"),
            };
            return ApplyPlanetBiomeNuance(moonColor, variant, col, row, isHomeEarth: false);
        }

        if (bodyKind == PlanetBodyKind.DesertWorld)
        {
            Color desertColor = _visualTheme.Archetype == PlanetVisualArchetype.Mars
                ? kind switch
                {
                    TerrainKind.Desert => Color.FromHtml("#CE7349"),
                    TerrainKind.DesertDunes => Color.FromHtml("#E3A472"),
                    TerrainKind.Hills => Color.FromHtml("#A85334"),
                    TerrainKind.Mountain => Color.FromHtml("#8C4128"),
                    TerrainKind.Volcano => Color.FromHtml("#743422"),
                    TerrainKind.Snow => Color.FromHtml("#ECE7E1"),
                    TerrainKind.Glacier => Color.FromHtml("#C8D6E0"),
                    TerrainKind.Oasis => Color.FromHtml("#C27A50"),
                    TerrainKind.Tundra => Color.FromHtml("#C68864"),
                    _ => Color.FromHtml("#CE7349"),
                }
                : kind switch
                {
                    TerrainKind.Desert => Color.FromHtml("#DA8A54"),
                    TerrainKind.DesertDunes => Color.FromHtml("#EBA86E"),
                    TerrainKind.Hills => Color.FromHtml("#873E29"),
                    TerrainKind.Mountain => Color.FromHtml("#3D1F1A"),
                    TerrainKind.Volcano => Color.FromHtml("#2B1715"),
                    TerrainKind.Snow => Color.FromHtml("#EFEAE4"),
                    TerrainKind.Glacier => Color.FromHtml("#B4C8D8"),
                    TerrainKind.Oasis => Color.FromHtml("#8D7E52"),
                    TerrainKind.Tundra => Color.FromHtml("#B8886A"),
                    _ => Color.FromHtml("#D68652"),
                };
            return ApplyPlanetBiomeNuance(desertColor, variant, col, row, isHomeEarth: false);
        }

        Color baseColor = kind switch
        {
            TerrainKind.Grassland => Color.FromHtml("#68B830"),
            TerrainKind.Plains => Color.FromHtml("#AEC446"),
            TerrainKind.Forest => Color.FromHtml("#3B7324"),
            TerrainKind.Jungle => Color.FromHtml("#1E6325"),
            TerrainKind.Marsh => Color.FromHtml("#4A7846"),
            TerrainKind.Hills => Color.FromHtml("#6E9E36"),
            TerrainKind.Mountain => Color.FromHtml("#688E38"),
            TerrainKind.Volcano => Color.FromHtml("#524741"),
            TerrainKind.Desert => Color.FromHtml("#E0C27C"),
            TerrainKind.DesertDunes => Color.FromHtml("#E6CA84"),
            TerrainKind.Oasis => Color.FromHtml("#70AD3F"),
            TerrainKind.Tundra => Color.FromHtml("#829982"),
            TerrainKind.Snow => Color.FromHtml("#EEF3F8"),
            TerrainKind.Glacier => Color.FromHtml("#98C7DA"),
            _ => skin.GetTerrainStyle(kind).Top,
        };

        bool isHomeEarth = _planetKind == PlanetKind.EarthLike && _bodyKind == PlanetBodyKind.Terrestrial && _dimensions.Width >= 120;
        return ApplyPlanetBiomeNuance(baseColor, variant, col, row, isHomeEarth);
    }

    private Color ApplyPlanetBiomeNuance(Color baseColor, TerrainVariant variant, int col, int row, bool isHomeEarth)
    {
        (float vR, float vG, float vB) = variant.Index switch
        {
            1 => (0.024f, 0.014f, -0.016f),
            2 => (-0.018f, 0.012f, 0.022f),
            3 => (0.016f, -0.014f, 0.020f),
            _ => (0.0f, 0.0f, 0.0f),
        };

        float seedShiftR = 0.0f;
        float seedShiftG = 0.0f;
        float seedShiftB = 0.0f;
        if (!isHomeEarth)
        {
            uint ph = unchecked((uint)(_planetSeed ^ (_planetSeed >> 32)));
            seedShiftR = (((ph & 0x1F) / 31.0f) - 0.5f) * 0.06f;
            seedShiftG = ((((ph >> 5) & 0x1F) / 31.0f) - 0.5f) * 0.05f;
            seedShiftB = ((((ph >> 10) & 0x1F) / 31.0f) - 0.5f) * 0.06f;
        }

        // Subtle deterministic tile-to-tile warmth variation without creating hex borders.
        uint h = unchecked((uint)((col * 73856093) ^ (row * 19349663) ^ (variant.Index * 7919)));
        float shift = (((h & 0x1F) / 31.0f) - 0.5f) * 0.045f;
        return new Color(
            Math.Clamp(baseColor.R + shift + vR + seedShiftR, 0.04f, 0.94f),
            Math.Clamp(baseColor.G + shift + vG + seedShiftG, 0.04f, 0.94f),
            Math.Clamp(baseColor.B + (shift * 0.6f) + vB + seedShiftB, 0.04f, 0.94f),
            1.0f);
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

                bool flipDiag = ((wrappedIx + iz) & 1) == 1;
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
