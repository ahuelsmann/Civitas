namespace Civitas.Application.Presentation;

public static partial class UnitPbrTextureSynthesizer
{
    private readonly record struct PanelSample(
        float SurfaceMask,
        float SeamGroove,
        float RivetBump,
        float PanelHash);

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

    private static PanelSample SamplePeriodicPanels(
        float u,
        float v,
        int cols,
        int rows,
        float seamWidth,
        bool includeRivets,
        uint seed)
    {
        float fx = u * cols;
        float fy = v * rows;
        int cx = Mod((int)MathF.Floor(fx), cols);
        int cy = Mod((int)MathF.Floor(fy), rows);
        float lx = fx - MathF.Floor(fx);
        float ly = fy - MathF.Floor(fy);

        // Stagger odd rows for believable armor / masonry brickwork seams.
        if ((cy & 1) == 1)
        {
            float shifted = fx + 0.5f;
            cx = Mod((int)MathF.Floor(shifted), cols);
            lx = shifted - MathF.Floor(shifted);
        }

        float edgeX = MathF.Min(lx, 1.0f - lx);
        float edgeY = MathF.Min(ly, 1.0f - ly);
        float minEdge = MathF.Min(edgeX, edgeY);

        float groove = 1.0f - SmoothStep(seamWidth * 0.45f, seamWidth * 1.45f, minEdge);
        float bevel = SmoothStep(seamWidth * 0.8f, seamWidth * 2.8f, minEdge);

        float rivet = 0.0f;
        if (includeRivets)
        {
            const float inset = 0.12f;
            float rx = MathF.Abs(lx - (lx < 0.5f ? inset : 1.0f - inset));
            float ry = MathF.Abs(ly - (ly < 0.5f ? inset : 1.0f - inset));
            float rDist = MathF.Sqrt((rx * rx) + (ry * ry));
            rivet = 1.0f - SmoothStep(0.020f, 0.055f, rDist);
        }

        float panelHash = Hash2(cx, cy, seed);
        return new PanelSample(bevel, groove, rivet, panelHash);
    }

    private static float SamplePeriodicWeave(float u, float v, int threadsX, int threadsY)
    {
        float wx = MathF.Sin(MathF.Tau * u * threadsX);
        float wy = MathF.Sin(MathF.Tau * v * threadsY);
        float cellX = MathF.Sin(MathF.PI * u * threadsX);
        float cellY = MathF.Sin(MathF.PI * v * threadsY);
        float checker = cellX * cellY >= 0.0f ? 1.0f : -1.0f;
        float warp = 0.5f + (0.5f * wx);
        float weft = 0.5f + (0.5f * wy);
        return Math.Clamp(0.5f + (0.28f * checker * (warp - weft)) + (0.14f * ((warp * weft) - 0.25f)), 0.0f, 1.0f);
    }

    private static float SamplePeriodicTwill(float u, float v, int freq)
    {
        float diagA = 0.5f + (0.5f * MathF.Sin(MathF.Tau * ((u * freq) + (v * freq))));
        float diagB = 0.5f + (0.5f * MathF.Sin(MathF.Tau * ((u * freq * 2) - (v * freq))));
        return (diagA * 0.72f) + (diagB * 0.28f);
    }

    private static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Math.Clamp((x - edge0) / (edge1 - edge0), 0.0f, 1.0f);
        return t * t * (3.0f - (2.0f * t));
    }

    private static float Hash2(int x, int y, uint seed)
    {
        uint h = Hash2Raw(x, y, seed);
        return (h & 0x00FFFFFFu) / 16777215.0f;
    }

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
