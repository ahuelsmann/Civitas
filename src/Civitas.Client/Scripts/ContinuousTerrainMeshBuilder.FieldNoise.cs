using Civitas.Core.Simulation;
using Civitas.Core.Universe;
using Godot;

namespace Civitas.Client;

internal sealed partial class ContinuousTerrainField
{
    private (float Wx, float Wz) EvaluatePeriodicWarp(float wx, float wz, float amp)
    {
        float nx = (PeriodicFbm(wx, wz, scale: 0.44f, octaves: 2, seedOff: 2.3f) - 0.5f) * 2.0f;
        float nz = (PeriodicFbm(wx, wz, scale: 0.44f, octaves: 2, seedOff: 17.9f) - 0.5f) * 2.0f;
        return (nx * amp, nz * amp);
    }

    private float PeriodicFbm(float wx, float wz, float scale, int octaves, float seedOff)
    {
        Vector3 p = ToCylindricalPoint(wx, wz, scale, seedOff);
        float sum = 0.0f;
        float amp = 0.52f;
        float norm = 0.0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * ValueNoise3D(p);
            norm += amp;
            p = (p * 2.07f) + new Vector3(7.3f, 13.1f, 5.7f);
            amp *= 0.48f;
        }

        return sum / MathF.Max(norm, 1e-4f);
    }

    private float PeriodicRidgedFbm(float wx, float wz, float scale, float seedOff)
    {
        Vector3 p = ToCylindricalPoint(wx, wz, scale, seedOff);
        float n1 = 1.0f - MathF.Abs((ValueNoise3D(p) * 2.0f) - 1.0f);
        Vector3 p2 = (p * 2.11f) + new Vector3(5.3f, 11.9f, 3.1f);
        float n2 = 1.0f - MathF.Abs((ValueNoise3D(p2) * 2.0f) - 1.0f);
        float ridged = (n1 * 0.68f) + (n2 * 0.32f);
        return ridged * ridged;
    }

    private Vector3 ToCylindricalPoint(float wx, float wz, float scale, float seedOff)
    {
        if (_wrapPeriodX > 0.01f)
        {
            float angle = wx * (MathF.Tau / _wrapPeriodX);
            float cylR = (_wrapPeriodX * scale) / MathF.Tau;
            return new Vector3(
                (MathF.Cos(angle) * cylR) + seedOff,
                (wz * scale) + (seedOff * 0.61f),
                (MathF.Sin(angle) * cylR) - (seedOff * 0.37f));
        }

        return new Vector3((wx * scale) + seedOff, (wz * scale) + (seedOff * 0.61f), seedOff * 0.37f);
    }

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

    private static Color ResolveSunnyBiomeColor(
        TerrainKind kind,
        TerrainVariant variant,
        PlanetBodyKind bodyKind,
        VisualSkin3DProfile skin,
        int col,
        int row)
    {
        if (bodyKind == PlanetBodyKind.Moon)
        {
            return kind switch
            {
                TerrainKind.DesertDunes => Color.FromHtml("#4B5563"),
                TerrainKind.Hills => Color.FromHtml("#A6AEBA"),
                TerrainKind.Mountain => Color.FromHtml("#B8BFC9"),
                TerrainKind.Desert when (variant.Index & 1) == 1 => Color.FromHtml("#4D5663"),
                _ => Color.FromHtml("#9CA3AF"),
            };
        }

        if (bodyKind == PlanetBodyKind.DesertWorld)
        {
            return kind switch
            {
                TerrainKind.Desert => Color.FromHtml("#C26F49"),
                TerrainKind.DesertDunes => Color.FromHtml("#CE7C52"),
                TerrainKind.Hills => Color.FromHtml("#9B553C"),
                TerrainKind.Mountain => Color.FromHtml("#7D4234"),
                TerrainKind.Volcano => Color.FromHtml("#5D3028"),
                TerrainKind.Snow => Color.FromHtml("#D6CFC8"),
                TerrainKind.Glacier => Color.FromHtml("#AEBAC6"),
                TerrainKind.Oasis => Color.FromHtml("#B8764D"),
                TerrainKind.Tundra => Color.FromHtml("#A3634B"),
                _ => Color.FromHtml("#B46945"),
            };
        }

        Color baseColor = kind switch
        {
            TerrainKind.Grassland => Color.FromHtml("#7BC038"),
            TerrainKind.Plains => Color.FromHtml("#90BF44"),
            TerrainKind.Forest => Color.FromHtml("#4B8028"),
            TerrainKind.Jungle => Color.FromHtml("#2B6D27"),
            TerrainKind.Marsh => Color.FromHtml("#52804A"),
            TerrainKind.Hills => Color.FromHtml("#6FAD34"),
            TerrainKind.Mountain => Color.FromHtml("#6A9636"),
            TerrainKind.Volcano => Color.FromHtml("#584D46"),
            TerrainKind.Desert => Color.FromHtml("#D8C084"),
            TerrainKind.DesertDunes => Color.FromHtml("#DFC78B"),
            TerrainKind.Oasis => Color.FromHtml("#74AC42"),
            TerrainKind.Tundra => Color.FromHtml("#839B84"),
            TerrainKind.Snow => Color.FromHtml("#ECF1F6"),
            TerrainKind.Glacier => Color.FromHtml("#98C7DA"),
            _ => skin.GetTerrainStyle(kind).Top,
        };

        // Subtle deterministic tile-to-tile warmth variation without creating hex borders.
        uint h = unchecked((uint)((col * 73856093) ^ (row * 19349663) ^ (variant.Index * 7919)));
        float shift = (((h & 0x1F) / 31.0f) - 0.5f) * 0.045f;
        return new Color(
            Math.Clamp(baseColor.R + shift, 0.04f, 0.94f),
            Math.Clamp(baseColor.G + shift, 0.04f, 0.94f),
            Math.Clamp(baseColor.B + (shift * 0.6f), 0.04f, 0.94f),
            1.0f);
    }
}
