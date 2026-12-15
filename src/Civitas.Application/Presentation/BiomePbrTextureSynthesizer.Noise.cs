namespace Civitas.Application.Presentation;

public static partial class BiomePbrTextureSynthesizer
{
    private readonly record struct CellularSample(float F1, float EdgeDist, float CellHash);

    private static float SamplePeriodicNoise(float u, float v, int periodX, int periodY, uint seed)
    {
        float fx = u * periodX;
        float fy = v * periodY;
        int ix0 = Mod((int)MathF.Floor(fx), periodX);
        int iy0 = Mod((int)MathF.Floor(fy), periodY);
        int ix1 = (ix0 + 1) % periodX;
        int iy1 = (iy0 + 1) % periodY;

        float tx = fx - MathF.Floor(fx);
        float ty = fy - MathF.Floor(fy);
        float ux = tx * tx * tx * ((tx * ((tx * 6.0f) - 15.0f)) + 10.0f);
        float uy = ty * ty * ty * ((ty * ((ty * 6.0f) - 15.0f)) + 10.0f);

        float n00 = Hash2(ix0, iy0, seed);
        float n10 = Hash2(ix1, iy0, seed);
        float n01 = Hash2(ix0, iy1, seed);
        float n11 = Hash2(ix1, iy1, seed);

        float nx0 = n00 + ((n10 - n00) * ux);
        float nx1 = n01 + ((n11 - n01) * ux);
        return nx0 + ((nx1 - nx0) * uy);
    }

    private static float SamplePeriodicFbm(
        float u,
        float v,
        int basePeriodX,
        int basePeriodY,
        int octaves,
        uint seed)
    {
        float sum = 0.0f;
        float amp = 0.52f;
        float norm = 0.0f;
        int px = basePeriodX;
        int py = basePeriodY;

        for (int i = 0; i < octaves; i++)
        {
            sum += amp * SamplePeriodicNoise(u, v, px, py, seed + (uint)(i * 97));
            norm += amp;
            px *= 2;
            py *= 2;
            amp *= 0.48f;
        }

        return sum / MathF.Max(norm, 1e-4f);
    }

    private static float SamplePeriodicRidged(
        float u,
        float v,
        int basePeriodX,
        int basePeriodY,
        int octaves,
        uint seed)
    {
        float sum = 0.0f;
        float amp = 0.55f;
        float norm = 0.0f;
        int px = basePeriodX;
        int py = basePeriodY;

        for (int i = 0; i < octaves; i++)
        {
            float n = SamplePeriodicNoise(u, v, px, py, seed + (uint)(i * 131));
            float ridge = 1.0f - MathF.Abs((n * 2.0f) - 1.0f);
            sum += amp * (ridge * ridge);
            norm += amp;
            px *= 2;
            py *= 2;
            amp *= 0.46f;
        }

        return sum / MathF.Max(norm, 1e-4f);
    }

    private static CellularSample SamplePeriodicCellular(
        float u,
        float v,
        int cellsX,
        int cellsY,
        uint seed)
    {
        float fx = u * cellsX;
        float fy = v * cellsY;
        int baseCx = (int)MathF.Floor(fx);
        int baseCy = (int)MathF.Floor(fy);

        float bestDistSq = float.MaxValue;
        float secondDistSq = float.MaxValue;
        float bestHash = 0.0f;

        for (int dy = -1; dy <= 1; dy++)
        {
            int cy = baseCy + dy;
            int wCy = Mod(cy, cellsY);
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = baseCx + dx;
                int wCx = Mod(cx, cellsX);

                uint h = Hash2Raw(wCx, wCy, seed);
                float jx = 0.16f + (0.68f * ((h & 0xFFu) / 255.0f));
                float jy = 0.16f + (0.68f * (((h >> 8) & 0xFFu) / 255.0f));

                float ddx = (cx + jx) - fx;
                float ddy = (cy + jy) - fy;
                float distSq = (ddx * ddx) + (ddy * ddy);

                if (distSq < bestDistSq)
                {
                    secondDistSq = bestDistSq;
                    bestDistSq = distSq;
                    bestHash = ((h >> 16) & 0xFFFFu) / 65535.0f;
                }
                else if (distSq < secondDistSq)
                {
                    secondDistSq = distSq;
                }
            }
        }

        float f1 = MathF.Sqrt(bestDistSq);
        float f2 = MathF.Sqrt(secondDistSq);
        return new CellularSample(f1, MathF.Max(0.0f, f2 - f1), bestHash);
    }

    private static float SampleAsymmetricRipple(
        float u,
        float v,
        int freqX,
        int freqY,
        float phaseWarp)
    {
        float phase = (MathF.Tau * ((freqX * u) + (freqY * v))) + phaseWarp;
        float skewed = MathF.Sin(phase + (0.38f * MathF.Sin(phase)));
        return (skewed * 0.5f) + 0.5f;
    }

    private static float SamplePeriodicWave(
        float u,
        float v,
        int freqX,
        int freqY,
        float phaseWarp)
    {
        float phase = (MathF.Tau * ((freqX * u) + (freqY * v))) + phaseWarp;
        return (MathF.Sin(phase) * 0.5f) + 0.5f;
    }

    private static float SamplePeriodicMicroCraters(
        float u,
        float v,
        int cellsX,
        int cellsY,
        float spawnProb,
        uint seed)
    {
        float fx = u * cellsX;
        float fy = v * cellsY;
        int baseCx = (int)MathF.Floor(fx);
        int baseCy = (int)MathF.Floor(fy);
        float deltaH = 0.0f;

        for (int dy = -1; dy <= 1; dy++)
        {
            int cy = baseCy + dy;
            int wCy = Mod(cy, cellsY);
            for (int dx = -1; dx <= 1; dx++)
            {
                int cx = baseCx + dx;
                int wCx = Mod(cx, cellsX);
                uint h = Hash2Raw(wCx, wCy, seed);
                if (((h & 0xFFu) / 255.0f) > spawnProb)
                {
                    continue;
                }

                float jx = 0.22f + (0.56f * (((h >> 8) & 0xFFu) / 255.0f));
                float jy = 0.22f + (0.56f * (((h >> 16) & 0xFFu) / 255.0f));
                float radius = 0.28f + (0.16f * (((h >> 24) & 0xFFu) / 255.0f));

                float ddx = fx - (cx + jx);
                float ddy = fy - (cy + jy);
                float distSq = (ddx * ddx) + (ddy * ddy);
                float maxR = radius * 1.38f;
                if (distSq >= maxR * maxR)
                {
                    continue;
                }

                float d = MathF.Sqrt(distSq) / radius;
                if (d < 1.0f)
                {
                    float d2 = d * d;
                    deltaH += ((d2 * d2) - 1.0f) * 0.34f;
                }

                if (d > 0.68f && d < 1.36f)
                {
                    float rimDelta = (d - 0.98f) / 0.17f;
                    deltaH += MathF.Exp(-rimDelta * rimDelta) * 0.14f;
                }
            }
        }

        return deltaH;
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }

    private static float Hash2(int x, int y, uint seed) =>
        (Hash2Raw(x, y, seed) & 0x00FFFFFFu) / 16777215.0f;

    private static uint Hash2Raw(int x, int y, uint seed)
    {
        uint h = unchecked((uint)((x * 374761393) + (y * 668265263)) ^ (seed * 1442695041u));
        h = (h ^ (h >> 13)) * 1274126177u;
        h ^= h >> 16;
        return h;
    }

    private static int Mod(int value, int modulus)
    {
        int r = value % modulus;
        return r < 0 ? r + modulus : r;
    }
}
