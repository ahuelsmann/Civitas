using Godot;

namespace Civitas.Client;

internal static partial class CelestialBodyPbrTextureFactory
{
    private readonly record struct CraterSpec(
        float Cx,
        float Cy,
        float Cz,
        float Radius,
        float Depth,
        float RayStrength,
        float MaxRange,
        float MaxRangeSq);

    private static float Hash3(int ix, int iy, int iz, uint seed)
    {
        uint h = unchecked((uint)((ix * 374761393) + (iy * 668265263) + (iz * 2147483647)) ^ seed);
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return (h & 0x00FFFFFFu) / 16777215.0f;
    }

    private static uint HashUInt(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return x;
    }

    private static float Noise3D(float x, float y, float z, uint seed)
    {
        int ix = (int)MathF.Floor(x);
        int iy = (int)MathF.Floor(y);
        int iz = (int)MathF.Floor(z);

        float fx = x - ix;
        float fy = y - iy;
        float fz = z - iz;

        float ux = fx * fx * fx * ((fx * ((fx * 6.0f) - 15.0f)) + 10.0f);
        float uy = fy * fy * fy * ((fy * ((fy * 6.0f) - 15.0f)) + 10.0f);
        float uz = fz * fz * fz * ((fz * ((fz * 6.0f) - 15.0f)) + 10.0f);

        float n000 = Hash3(ix, iy, iz, seed);
        float n100 = Hash3(ix + 1, iy, iz, seed);
        float n010 = Hash3(ix, iy + 1, iz, seed);
        float n110 = Hash3(ix + 1, iy + 1, iz, seed);
        float n001 = Hash3(ix, iy, iz + 1, seed);
        float n101 = Hash3(ix + 1, iy, iz + 1, seed);
        float n011 = Hash3(ix, iy + 1, iz + 1, seed);
        float n111 = Hash3(ix + 1, iy + 1, iz + 1, seed);

        float nx00 = n000 + ((n100 - n000) * ux);
        float nx10 = n010 + ((n110 - n010) * ux);
        float nx01 = n001 + ((n101 - n001) * ux);
        float nx11 = n011 + ((n111 - n011) * ux);

        float nxy0 = nx00 + ((nx10 - nx00) * uy);
        float nxy1 = nx01 + ((nx11 - nx01) * uy);
        return nxy0 + ((nxy1 - nxy0) * uz);
    }

    private static float Fbm3D(float x, float y, float z, int octaves, uint seed)
    {
        float sum = 0.0f;
        float amp = 0.52f;
        float norm = 0.0f;
        for (int i = 0; i < octaves; i++)
        {
            sum += amp * Noise3D(x, y, z, seed + (uint)(i * 1013));
            norm += amp;
            x = (x * 2.04f) + 7.13f;
            y = (y * 2.04f) + 13.71f;
            z = (z * 2.04f) + 5.37f;
            amp *= 0.49f;
        }

        return sum / MathF.Max(norm, 1e-4f);
    }

    private static float Ridged3D(float x, float y, float z, int octaves, uint seed)
    {
        float sum = 0.0f;
        float amp = 0.54f;
        float norm = 0.0f;
        for (int i = 0; i < octaves; i++)
        {
            float n = Noise3D(x, y, z, seed + (uint)(i * 1597));
            float r = 1.0f - MathF.Abs((n * 2.0f) - 1.0f);
            sum += amp * (r * r);
            norm += amp;
            x = (x * 2.11f) + 5.17f;
            y = (y * 2.11f) + 11.31f;
            z = (z * 2.11f) + 3.89f;
            amp *= 0.47f;
        }

        return sum / MathF.Max(norm, 1e-4f);
    }

    private static CraterSpec[] BuildDeterministicCraters(int count, uint seed, float minRadius, float maxRadius)
    {
        var craters = new CraterSpec[count];
        for (int i = 0; i < count; i++)
        {
            uint h0 = HashUInt(seed ^ (uint)(i * 747796405));
            uint h1 = HashUInt(h0 ^ 0x9E3779B9u);
            uint h2 = HashUInt(h1 ^ 0x85EBCA6Bu);

            float u = (h0 & 0xFFFFu) / 65535.0f;
            float v = (h1 & 0xFFFFu) / 65535.0f;
            float theta = u * MathF.Tau;
            float cy = (v * 2.0f) - 1.0f;
            float ring = MathF.Sqrt(MathF.Max(0.0f, 1.0f - (cy * cy)));
            float cx = ring * MathF.Cos(theta);
            float cz = ring * MathF.Sin(theta);

            // Power distribution favors smaller craters over large basins.
            float sizeT = MathF.Pow((h2 & 0xFFFFu) / 65535.0f, 2.1f);
            float radius = minRadius + (sizeT * (maxRadius - minRadius));
            float depth = 0.28f + (0.45f * (radius / maxRadius));
            float rayStrength = ((h2 >> 16) & 0xFFu) < 42u ? 0.85f : 0.0f;
            float maxRange = rayStrength > 0.0f ? radius * 3.2f : radius * 1.48f;
            craters[i] = new CraterSpec(cx, cy, cz, radius, depth, rayStrength, maxRange, maxRange * maxRange);
        }

        return craters;
    }

    private static CraterSpec[] FilterCratersForRow(CraterSpec[] craters, float sy)
    {
        if (craters.Length == 0)
        {
            return craters;
        }

        int count = 0;
        for (int i = 0; i < craters.Length; i++)
        {
            if (MathF.Abs(sy - craters[i].Cy) <= craters[i].MaxRange)
            {
                count++;
            }
        }

        if (count == 0)
        {
            return [];
        }

        var row = new CraterSpec[count];
        int dst = 0;
        for (int i = 0; i < craters.Length; i++)
        {
            if (MathF.Abs(sy - craters[i].Cy) <= craters[i].MaxRange)
            {
                row[dst++] = craters[i];
            }
        }

        return row;
    }

    private static (float DeltaH, float RimHighlight, float EjectaRay) EvaluateCraterField(
        float sx,
        float sy,
        float sz,
        CraterSpec[] craters)
    {
        float deltaH = 0.0f;
        float rimHighlight = 0.0f;
        float ejectaRay = 0.0f;

        for (int i = 0; i < craters.Length; i++)
        {
            CraterSpec c = craters[i];
            float dot = Math.Clamp((sx * c.Cx) + (sy * c.Cy) + (sz * c.Cz), -1.0f, 1.0f);
            // Chord distance approximates angular distance cleanly and is much faster than Acos.
            float chordSq = MathF.Max(0.0f, 2.0f * (1.0f - dot));
            if (chordSq > c.MaxRangeSq)
            {
                continue;
            }

            float d = MathF.Sqrt(chordSq);
            float r = d / c.Radius;

            if (r < 1.0f)
            {
                // Parabolic bowl floor flattening slightly near center + steep inner wall.
                float bowl = (r * r) - 1.0f;
                float rimCurve = SmoothStep(0.68f, 1.0f, r) * 0.42f;
                deltaH += (bowl * c.Depth * 0.72f) + (rimCurve * c.Depth * 0.45f);
                rimHighlight = MathF.Max(rimHighlight, SmoothStep(0.76f, 0.99f, r) * 0.55f);
            }
            else if (r < 1.45f)
            {
                float falloff = 1.0f - SmoothStep(1.0f, 1.45f, r);
                deltaH += falloff * c.Depth * 0.34f;
                rimHighlight = MathF.Max(rimHighlight, falloff * 0.75f);
            }

            if (c.RayStrength > 0.0f && r >= 1.0f && r < 3.2f)
            {
                float angle = MathF.Atan2((sz - c.Cz) + 0.001f, (sx - c.Cx) + 0.001f);
                float streak = MathF.Pow(0.5f + (0.5f * MathF.Sin((angle * 9.0f) + (c.Cx * 17.0f))), 3.0f);
                float rayFade = 1.0f - SmoothStep(1.0f, 3.2f, r);
                ejectaRay = MathF.Max(ejectaRay, streak * rayFade * c.RayStrength);
            }
        }

        return (deltaH, rimHighlight, ejectaRay);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / MathF.Max(edge1 - edge0, 1e-5f), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }

    private static Color LerpColor(Color a, Color b, float t) =>
        a.Lerp(b, Math.Clamp(t, 0.0f, 1.0f));
}
