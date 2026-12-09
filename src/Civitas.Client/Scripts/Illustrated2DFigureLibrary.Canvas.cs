using System.Runtime.CompilerServices;
using Godot;

namespace Civitas.Client;

internal sealed partial class Illustrated2DFigureLibrary
{
    private sealed class FigureCanvas
    {
        private readonly int _size;
        private readonly float[] _rgba;
        private readonly float _invHalf;
        private readonly float _aa;

        public FigureCanvas(int size)
        {
            _size = size;
            _rgba = new float[size * size * 4];
            _invHalf = 2.0f / size;
            _aa = 2.2f / size;
        }

        public ImageTexture ToTexture()
        {
            byte[] bytes = new byte[_size * _size * 4];
            for (int i = 0; i < bytes.Length; i++)
            {
                bytes[i] = (byte)Math.Clamp(MathF.Round(_rgba[i] * 255.0f), 0.0f, 255.0f);
            }

            using Image image = Image.CreateFromData(_size, _size, useMipmaps: false, Image.Format.Rgba8, bytes);
            image.GenerateMipmaps();
            return ImageTexture.CreateFromImage(image);
        }

        public void FillShadowEllipse(float cx, float cy, float rx, float ry, float maxAlpha)
        {
            GetBounds(cx - rx - _aa, cy - ry - _aa, cx + rx + _aa, cy + ry + _aa, out int minX, out int minY, out int maxX, out int maxY);
            float invRx = 1.0f / MathF.Max(rx, 0.001f);
            float invRy = 1.0f / MathF.Max(ry, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dy = (ny - cy) * invRy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = (nx - cx) * invRx;
                    float dSq = (dx * dx) + (dy * dy);
                    if (dSq >= 1.0f)
                    {
                        continue;
                    }

                    float t = 1.0f - MathF.Sqrt(dSq);
                    BlendPixel(px, py, new Color(0.02f, 0.04f, 0.08f, t * t * maxAlpha));
                }
            }
        }

        public void FillRadialGlow(float cx, float cy, float r, Color color, float intensity)
        {
            GetBounds(cx - r, cy - r, cx + r, cy + r, out int minX, out int minY, out int maxX, out int maxY);
            float invR = 1.0f / MathF.Max(r, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dy = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = nx - cx;
                    float t = MathF.Max(0.0f, 1.0f - (MathF.Sqrt((dx * dx) + (dy * dy)) * invR));
                    if (t <= 0.0f)
                    {
                        continue;
                    }

                    BlendPixel(px, py, new Color(color.R, color.G, color.B, t * t * intensity));
                }
            }
        }

        public void FillBoardgameCircleToken(Color ringColor, float outerRadius = 0.78f)
        {
            float pad = 0.16f;
            GetBounds(-outerRadius - pad, -outerRadius - pad, outerRadius + pad, outerRadius + pad, out int minX, out int minY, out int maxX, out int maxY);
            Color rimBright = ringColor.Lerp(new Color(0.90f, 0.99f, 1.0f), 0.30f);

            float outerInkR = outerRadius + 0.042f;
            float innerInkR = outerRadius - 0.062f;
            float coreR = outerRadius - 0.095f;

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dist = MathF.Sqrt((nx * nx) + (ny * ny));

                    if (dist < outerRadius + pad && dist > outerRadius - 0.08f)
                    {
                        float haloT = MathF.Max(0.0f, 1.0f - (MathF.Abs(dist - outerRadius) / pad));
                        BlendPixel(px, py, new Color(ringColor.R, ringColor.G, ringColor.B, haloT * haloT * 0.30f));
                    }

                    float outerInkCov = SmoothCoverage(dist - outerInkR);
                    if (outerInkCov > 0.0f)
                    {
                        BlendPixel(px, py, new Color(DarkInk.R, DarkInk.G, DarkInk.B, outerInkCov * 0.98f));
                    }

                    float ringCov = SmoothCoverage(dist - outerRadius);
                    if (ringCov > 0.0f)
                    {
                        float topT = Math.Clamp(0.55f - (ny * 0.55f), 0.0f, 1.0f);
                        Color ringCol = ringColor.Lerp(rimBright, topT * 0.30f);
                        BlendPixel(px, py, new Color(ringCol.R, ringCol.G, ringCol.B, ringCov));
                    }

                    float innerInkCov = SmoothCoverage(dist - innerInkR);
                    if (innerInkCov > 0.0f)
                    {
                        BlendPixel(px, py, new Color(DarkInk.R, DarkInk.G, DarkInk.B, innerInkCov));
                    }

                    float coreCov = SmoothCoverage(dist - coreR);
                    if (coreCov > 0.0f)
                    {
                        float gradT = Math.Clamp((ny + coreR) / (2.0f * coreR), 0.0f, 1.0f);
                        Color coreCol = BasePadDark.Lerp(BasePadInner, gradT * 0.72f);
                        BlendPixel(px, py, new Color(coreCol.R, coreCol.G, coreCol.B, coreCov));
                    }
                }
            }
        }

        public void FillBoardgameShieldToken(Color ringColor)
        {
            ReadOnlySpan<Vector2> outerInkPts =
            [
                new(-0.74f, -0.78f),
                new(0.74f, -0.78f),
                new(0.70f, 0.14f),
                new(0.46f, 0.54f),
                new(0.00f, 0.86f),
                new(-0.46f, 0.54f),
                new(-0.70f, 0.14f),
            ];
            ReadOnlySpan<Vector2> ringPts =
            [
                new(-0.70f, -0.74f),
                new(0.70f, -0.74f),
                new(0.66f, 0.13f),
                new(0.43f, 0.51f),
                new(0.00f, 0.81f),
                new(-0.43f, 0.51f),
                new(-0.66f, 0.13f),
            ];
            ReadOnlySpan<Vector2> innerInkPts =
            [
                new(-0.63f, -0.67f),
                new(0.63f, -0.67f),
                new(0.60f, 0.12f),
                new(0.39f, 0.46f),
                new(0.00f, 0.74f),
                new(-0.39f, 0.46f),
                new(-0.60f, 0.12f),
            ];
            ReadOnlySpan<Vector2> corePts =
            [
                new(-0.59f, -0.63f),
                new(0.59f, -0.63f),
                new(0.56f, 0.11f),
                new(0.36f, 0.43f),
                new(0.00f, 0.70f),
                new(-0.36f, 0.43f),
                new(-0.56f, 0.11f),
            ];

            FillRadialGlow(0.0f, 0.0f, 0.92f, ringColor, 0.28f);
            Color rimBright = ringColor.Lerp(new Color(0.90f, 0.99f, 1.0f), 0.25f);
            FillPolygon(outerInkPts, DarkInk, DarkInk, null, 0.0f);
            FillPolygon(ringPts, rimBright, ringColor, null, 0.0f);
            FillPolygon(innerInkPts, DarkInk, DarkInk, null, 0.0f);
            FillPolygon(corePts, BasePadDark, BasePadInner, null, 0.0f);
        }

        public void DrawFactionPennant(float mastX, float mastTopY, float mastBotY, Color factionColor, bool pointRight = true)
        {
            float dir = pointRight ? 1.0f : -1.0f;
            Color highlight = factionColor.Lerp(new Color(0.92f, 0.99f, 1.0f), 0.35f);
            Color shade = factionColor.Lerp(DarkInk, 0.22f);

            FillCapsule(mastX, mastBotY, mastX, mastTopY, 0.014f, Color.FromHtml("#CBD5E1"), DarkInk, 0.008f);
            ReadOnlySpan<Vector2> pennant =
            [
                new(mastX, mastTopY),
                new(mastX + (0.24f * dir), mastTopY + 0.065f),
                new(mastX + (0.16f * dir), mastTopY + 0.11f),
                new(mastX + (0.24f * dir), mastTopY + 0.155f),
                new(mastX, mastTopY + 0.21f),
            ];
            FillPolygon(pennant, highlight, shade, DarkInk, 0.011f);
            FillCircle(mastX, mastTopY, 0.022f, Color.FromHtml("#FBBF24"), Color.FromHtml("#B45309"), DarkInk, 0.007f);
        }

        public void FillGlowBaseRing(float cx, float cy, float rx, float ry, Color ringColor, float padOpacity)
        {
            float pad = 0.24f;
            GetBounds(cx - rx - pad, cy - ry - pad, cx + rx + pad, cy + ry + pad, out int minX, out int minY, out int maxX, out int maxY);
            float scaleY = rx / MathF.Max(ry, 0.001f);
            Color brightRing = ringColor.Lerp(new Color(0.88f, 0.99f, 1.0f), 0.35f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyScaled = (ny - cy) * scaleY;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = nx - cx;
                    float dist = MathF.Sqrt((dx * dx) + (dyScaled * dyScaled));
                    float sdOuter = dist - rx;

                    // Soft outer glow halo
                    if (sdOuter < pad && sdOuter > -0.14f)
                    {
                        float haloT = MathF.Max(0.0f, 1.0f - (MathF.Abs(sdOuter - 0.02f) / pad));
                        BlendPixel(px, py, new Color(ringColor.R, ringColor.G, ringColor.B, haloT * haloT * 0.48f));
                    }

                    // Dark translucent base pad
                    float fillCov = SmoothCoverage(sdOuter + 0.015f);
                    if (fillCov > 0.0f)
                    {
                        float centerT = Math.Clamp(1.0f - (dist / MathF.Max(rx, 0.001f)), 0.0f, 1.0f);
                        Color padCol = BasePadDark.Lerp(BasePadInner, centerT * 0.6f);
                        BlendPixel(px, py, new Color(padCol.R, padCol.G, padCol.B, fillCov * padOpacity));
                    }

                    // Crisp glowing ring rim
                    float rimCov = SmoothCoverage(MathF.Abs(sdOuter) - 0.036f);
                    if (rimCov > 0.0f)
                    {
                        float coreCov = SmoothCoverage(MathF.Abs(sdOuter) - 0.015f);
                        Color rimCol = ringColor.Lerp(brightRing, coreCov * 0.5f);
                        BlendPixel(px, py, new Color(rimCol.R, rimCol.G, rimCol.B, rimCov));
                    }
                }
            }
        }

        public void FillCircle(float cx, float cy, float r, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            float pad = outlineWidth + (_aa * 2.0f);
            GetBounds(cx - r - pad, cy - r - pad, cx + r + pad, cy + r + pad, out int minX, out int minY, out int maxX, out int maxY);
            float invSpan = 0.5f / MathF.Max(r, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dy = ny - cy;
                float gradT = Math.Clamp((dy + r) * invSpan, 0.0f, 1.0f);
                Color fillCol = topColor.Lerp(bottomColor, gradT);

                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dx = nx - cx;
                    float sdf = MathF.Sqrt((dx * dx) + (dy * dy)) - r;
                    PaintSdfPixel(px, py, sdf, fillCol, outlineColor, outlineWidth);
                }
            }
        }

        public void FillEllipse(float cx, float cy, float rx, float ry, float angleRad, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            float maxR = MathF.Max(rx, ry) + outlineWidth + (_aa * 2.0f);
            GetBounds(cx - maxR, cy - maxR, cx + maxR, cy + maxR, out int minX, out int minY, out int maxX, out int maxY);
            float cos = MathF.Cos(-angleRad);
            float sin = MathF.Sin(-angleRad);
            float invRx = 1.0f / MathF.Max(rx, 0.001f);
            float invRy = 1.0f / MathF.Max(ry, 0.001f);
            float minScale = MathF.Min(rx, ry);
            float invSpan = 0.5f / MathF.Max(ry, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyWorld = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dxWorld = nx - cx;
                    float lx = (dxWorld * cos) - (dyWorld * sin);
                    float ly = (dxWorld * sin) + (dyWorld * cos);
                    float qx = lx * invRx;
                    float qy = ly * invRy;
                    float sdf = (MathF.Sqrt((qx * qx) + (qy * qy)) - 1.0f) * minScale;
                    float gradT = Math.Clamp((ly + ry) * invSpan, 0.0f, 1.0f);
                    PaintSdfPixel(px, py, sdf, topColor.Lerp(bottomColor, gradT), outlineColor, outlineWidth);
                }
            }
        }

        public void StrokeEllipse(float cx, float cy, float rx, float ry, float thickness, Color color, float angleRad = 0.0f)
        {
            float maxR = MathF.Max(rx, ry) + thickness + (_aa * 2.0f);
            GetBounds(cx - maxR, cy - maxR, cx + maxR, cy + maxR, out int minX, out int minY, out int maxX, out int maxY);
            float cos = MathF.Cos(-angleRad);
            float sin = MathF.Sin(-angleRad);
            float invRx = 1.0f / MathF.Max(rx, 0.001f);
            float invRy = 1.0f / MathF.Max(ry, 0.001f);
            float minScale = MathF.Min(rx, ry);
            float halfThick = thickness * 0.5f;

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyWorld = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dxWorld = nx - cx;
                    float lx = (dxWorld * cos) - (dyWorld * sin);
                    float ly = (dxWorld * sin) + (dyWorld * cos);
                    float qx = lx * invRx;
                    float qy = ly * invRy;
                    float ringDist = MathF.Abs((MathF.Sqrt((qx * qx) + (qy * qy)) - 1.0f) * minScale) - halfThick;
                    float cov = SmoothCoverage(ringDist);
                    if (cov > 0.0f)
                    {
                        BlendPixel(px, py, new Color(color.R, color.G, color.B, color.A * cov));
                    }
                }
            }
        }

        public void FillRoundBox(float cx, float cy, float halfW, float halfH, float cornerR, float angleRad, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            float maxR = MathF.Sqrt((halfW * halfW) + (halfH * halfH)) + outlineWidth + (_aa * 2.0f);
            GetBounds(cx - maxR, cy - maxR, cx + maxR, cy + maxR, out int minX, out int minY, out int maxX, out int maxY);
            float cos = MathF.Cos(-angleRad);
            float sin = MathF.Sin(-angleRad);
            float innerW = MathF.Max(0.0f, halfW - cornerR);
            float innerH = MathF.Max(0.0f, halfH - cornerR);
            float invSpan = 0.5f / MathF.Max(halfH, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float dyWorld = ny - cy;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float dxWorld = nx - cx;
                    float lx = (dxWorld * cos) - (dyWorld * sin);
                    float ly = (dxWorld * sin) + (dyWorld * cos);

                    float qx = MathF.Abs(lx) - innerW;
                    float qy = MathF.Abs(ly) - innerH;
                    float outDist = MathF.Sqrt((MathF.Max(qx, 0.0f) * MathF.Max(qx, 0.0f)) + (MathF.Max(qy, 0.0f) * MathF.Max(qy, 0.0f)));
                    float sdf = outDist + MathF.Min(MathF.Max(qx, qy), 0.0f) - cornerR;

                    float gradT = Math.Clamp((ly + halfH) * invSpan, 0.0f, 1.0f);
                    PaintSdfPixel(px, py, sdf, topColor.Lerp(bottomColor, gradT), outlineColor, outlineWidth);
                }
            }
        }

        public void FillCapsule(float ax, float ay, float bx, float by, float radius, Color color, Color? outlineColor, float outlineWidth)
        {
            float pad = radius + outlineWidth + (_aa * 2.0f);
            GetBounds(MathF.Min(ax, bx) - pad, MathF.Min(ay, by) - pad, MathF.Max(ax, bx) + pad, MathF.Max(ay, by) + pad, out int minX, out int minY, out int maxX, out int maxY);

            float bax = bx - ax;
            float bay = by - ay;
            float lenSq = (bax * bax) + (bay * bay);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float pay = ny - ay;
                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float pax = nx - ax;
                    float h = lenSq > 0.000001f ? Math.Clamp(((pax * bax) + (pay * bay)) / lenSq, 0.0f, 1.0f) : 0.0f;
                    float dx = pax - (bax * h);
                    float dy = pay - (bay * h);
                    float sdf = MathF.Sqrt((dx * dx) + (dy * dy)) - radius;
                    PaintSdfPixel(px, py, sdf, color, outlineColor, outlineWidth);
                }
            }
        }

        public void FillStar(float cx, float cy, float outerR, float innerR, int points, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            int totalVerts = points * 2;
            Span<Vector2> verts = stackalloc Vector2[totalVerts];
            for (int i = 0; i < totalVerts; i++)
            {
                float angle = -MathF.PI * 0.5f + (i * (MathF.Tau / totalVerts));
                float r = (i & 1) == 0 ? outerR : innerR;
                verts[i] = new Vector2(cx + (MathF.Cos(angle) * r), cy + (MathF.Sin(angle) * r));
            }

            FillPolygon(verts, topColor, bottomColor, outlineColor, outlineWidth);
        }

        public void FillPolygon(ReadOnlySpan<Vector2> pts, Color topColor, Color bottomColor, Color? outlineColor, float outlineWidth)
        {
            if (pts.Length < 3)
            {
                return;
            }

            float minXf = pts[0].X;
            float maxXf = pts[0].X;
            float minYf = pts[0].Y;
            float maxYf = pts[0].Y;
            for (int i = 1; i < pts.Length; i++)
            {
                minXf = MathF.Min(minXf, pts[i].X);
                maxXf = MathF.Max(maxXf, pts[i].X);
                minYf = MathF.Min(minYf, pts[i].Y);
                maxYf = MathF.Max(maxYf, pts[i].Y);
            }

            float pad = outlineWidth + (_aa * 2.0f);
            GetBounds(minXf - pad, minYf - pad, maxXf + pad, maxYf + pad, out int minX, out int minY, out int maxX, out int maxY);
            float invSpanY = 1.0f / MathF.Max(maxYf - minYf, 0.001f);

            for (int py = minY; py <= maxY; py++)
            {
                float ny = PixelToNorm(py);
                float gradT = Math.Clamp((ny - minYf) * invSpanY, 0.0f, 1.0f);
                Color fillCol = topColor.Lerp(bottomColor, gradT);

                for (int px = minX; px <= maxX; px++)
                {
                    float nx = PixelToNorm(px);
                    float sdf = PolygonSdf(nx, ny, pts);
                    PaintSdfPixel(px, py, sdf, fillCol, outlineColor, outlineWidth);
                }
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static float PolygonSdf(float px, float py, ReadOnlySpan<Vector2> pts)
        {
            float dSq = float.MaxValue;
            bool inside = false;
            int n = pts.Length;

            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vector2 a = pts[j];
                Vector2 b = pts[i];

                float ex = b.X - a.X;
                float ey = b.Y - a.Y;
                float wx = px - a.X;
                float wy = py - a.Y;
                float lenSq = (ex * ex) + (ey * ey);
                float h = lenSq > 0.000001f ? Math.Clamp(((wx * ex) + (wy * ey)) / lenSq, 0.0f, 1.0f) : 0.0f;
                float dx = wx - (ex * h);
                float dy = wy - (ey * h);
                float edgeDistSq = (dx * dx) + (dy * dy);
                if (edgeDistSq < dSq)
                {
                    dSq = edgeDistSq;
                }

                if (((b.Y > py) != (a.Y > py)) &&
                    (px < ((a.X - b.X) * (py - b.Y) / ((a.Y - b.Y) + 0.0000001f)) + b.X))
                {
                    inside = !inside;
                }
            }

            float dist = MathF.Sqrt(dSq);
            return inside ? -dist : dist;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void PaintSdfPixel(int px, int py, float sdf, Color fillColor, Color? outlineColor, float outlineWidth)
        {
            if (outlineColor.HasValue && outlineWidth > 0.0f)
            {
                float outerCov = SmoothCoverage(sdf - outlineWidth);
                if (outerCov <= 0.0f)
                {
                    return;
                }

                float fillCov = SmoothCoverage(sdf);
                Color oc = outlineColor.Value;
                if (fillCov >= 0.999f)
                {
                    BlendPixel(px, py, fillColor);
                }
                else
                {
                    Color mixed = oc.Lerp(fillColor, fillCov);
                    BlendPixel(px, py, new Color(mixed.R, mixed.G, mixed.B, mixed.A * outerCov));
                }

                return;
            }

            float cov = SmoothCoverage(sdf);
            if (cov > 0.0f)
            {
                BlendPixel(px, py, new Color(fillColor.R, fillColor.G, fillColor.B, fillColor.A * cov));
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float SmoothCoverage(float sdf) =>
            Math.Clamp(0.5f - (sdf / _aa), 0.0f, 1.0f);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private float PixelToNorm(int p) =>
            ((p + 0.5f) * _invHalf) - 1.0f;

        private void GetBounds(float minXf, float minYf, float maxXf, float maxYf, out int minX, out int minY, out int maxX, out int maxY)
        {
            minX = Math.Clamp((int)MathF.Floor((minXf + 1.0f) / _invHalf) - 1, 0, _size - 1);
            maxX = Math.Clamp((int)MathF.Ceiling((maxXf + 1.0f) / _invHalf) + 1, 0, _size - 1);
            minY = Math.Clamp((int)MathF.Floor((minYf + 1.0f) / _invHalf) - 1, 0, _size - 1);
            maxY = Math.Clamp((int)MathF.Ceiling((maxYf + 1.0f) / _invHalf) + 1, 0, _size - 1);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void BlendPixel(int px, int py, Color src)
        {
            if (src.A <= 0.0001f)
            {
                return;
            }

            int idx = ((py * _size) + px) * 4;
            float dstR = _rgba[idx];
            float dstG = _rgba[idx + 1];
            float dstB = _rgba[idx + 2];
            float dstA = _rgba[idx + 3];

            float invSrcA = 1.0f - src.A;
            float outA = src.A + (dstA * invSrcA);
            if (outA <= 0.0001f)
            {
                return;
            }

            float invOutA = 1.0f / outA;
            _rgba[idx] = ((src.R * src.A) + (dstR * dstA * invSrcA)) * invOutA;
            _rgba[idx + 1] = ((src.G * src.A) + (dstG * dstA * invSrcA)) * invOutA;
            _rgba[idx + 2] = ((src.B * src.A) + (dstB * dstA * invSrcA)) * invOutA;
            _rgba[idx + 3] = outA;
        }
    }
}
