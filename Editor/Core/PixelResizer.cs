using System;

namespace VrcAssetCompresser.Core
{
    /// <summary>
    /// 4-byte RGBA pixel representation independent of UnityEngine for pure-C# image resizing and unit testing.
    /// </summary>
    public struct Rgba32
    {
        public byte R;
        public byte G;
        public byte B;
        public byte A;

        public Rgba32(byte r, byte g, byte b, byte a)
        {
            R = r;
            G = g;
            B = b;
            A = a;
        }
    }

    /// <summary>
    /// Pure-C# alpha-aware area-averaging image resizer.
    /// Avoids GPU RenderTexture sRGB/Linear gamma shifts and dark transparent fringe bleeding.
    /// </summary>
    public static class PixelResizer
    {
        public static bool ComputeTargetDimensions(
            int srcWidth,
            int srcHeight,
            int maxDimension,
            out int dstWidth,
            out int dstHeight)
        {
            dstWidth = srcWidth;
            dstHeight = srcHeight;

            if (srcWidth <= 0 || srcHeight <= 0 || maxDimension <= 0)
            {
                return false;
            }

            if (srcWidth <= maxDimension && srcHeight <= maxDimension)
            {
                return false;
            }

            if (srcWidth >= srcHeight)
            {
                dstWidth = maxDimension;
                dstHeight = Math.Max(1, (int)Math.Round((double)srcHeight * maxDimension / srcWidth));
            }
            else
            {
                dstHeight = maxDimension;
                dstWidth = Math.Max(1, (int)Math.Round((double)srcWidth * maxDimension / srcHeight));
            }

            return dstWidth != srcWidth || dstHeight != srcHeight;
        }

        public static Rgba32[] ResizeRgba(Rgba32[] src, int srcW, int srcH, int dstW, int dstH)
        {
            if (src == null)
            {
                throw new ArgumentNullException(nameof(src));
            }

            if (srcW <= 0 || srcH <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(srcW), "Source dimensions must be positive.");
            }

            if (dstW <= 0 || dstH <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(dstW), "Destination dimensions must be positive.");
            }

            if (src.Length < srcW * srcH)
            {
                throw new ArgumentException("Source pixel buffer is smaller than srcW * srcH.", nameof(src));
            }

            if (srcW == dstW && srcH == dstH)
            {
                var copy = new Rgba32[srcW * srcH];
                Array.Copy(src, copy, copy.Length);
                return copy;
            }

            Rgba32[] current = src;
            int curW = srcW;
            int curH = srcH;

            // Fast integer 2x2 halving loop (exact for 4096->2048, 4096->1024, 2048->1024, etc.)
            while (curW >= dstW * 2 && curH >= dstH * 2 && (curW & 1) == 0 && (curH & 1) == 0)
            {
                int nextW = curW >> 1;
                int nextH = curH >> 1;
                current = HalveBoxAlphaAware(current, curW, curH, nextW, nextH);
                curW = nextW;
                curH = nextH;
            }

            if (curW == dstW && curH == dstH)
            {
                if (ReferenceEquals(current, src))
                {
                    var copy = new Rgba32[curW * curH];
                    Array.Copy(current, copy, copy.Length);
                    return copy;
                }
                return current;
            }

            return AreaAverageAlphaAware(current, curW, curH, dstW, dstH);
        }

        private static Rgba32[] HalveBoxAlphaAware(Rgba32[] src, int srcW, int srcH, int dstW, int dstH)
        {
            var dst = new Rgba32[dstW * dstH];
            for (int y = 0; y < dstH; y++)
            {
                int row0 = (y << 1) * srcW;
                int row1 = row0 + srcW;
                int dstRow = y * dstW;

                for (int x = 0; x < dstW; x++)
                {
                    int sx = x << 1;
                    Rgba32 p0 = src[row0 + sx];
                    Rgba32 p1 = src[row0 + sx + 1];
                    Rgba32 p2 = src[row1 + sx];
                    Rgba32 p3 = src[row1 + sx + 1];

                    int a0 = p0.A;
                    int a1 = p1.A;
                    int a2 = p2.A;
                    int a3 = p3.A;
                    int sumA = a0 + a1 + a2 + a3;

                    byte outA = (byte)((sumA + 2) >> 2);
                    byte outR;
                    byte outG;
                    byte outB;

                    if (sumA > 0)
                    {
                        int halfA = sumA >> 1;
                        outR = (byte)((p0.R * a0 + p1.R * a1 + p2.R * a2 + p3.R * a3 + halfA) / sumA);
                        outG = (byte)((p0.G * a0 + p1.G * a1 + p2.G * a2 + p3.G * a3 + halfA) / sumA);
                        outB = (byte)((p0.B * a0 + p1.B * a1 + p2.B * a2 + p3.B * a3 + halfA) / sumA);
                    }
                    else
                    {
                        outR = (byte)((p0.R + p1.R + p2.R + p3.R + 2) >> 2);
                        outG = (byte)((p0.G + p1.G + p2.G + p3.G + 2) >> 2);
                        outB = (byte)((p0.B + p1.B + p2.B + p3.B + 2) >> 2);
                    }

                    dst[dstRow + x] = new Rgba32(outR, outG, outB, outA);
                }
            }

            return dst;
        }

        private static Rgba32[] AreaAverageAlphaAware(Rgba32[] src, int srcW, int srcH, int dstW, int dstH)
        {
            var dst = new Rgba32[dstW * dstH];

            var xStart = new double[dstW];
            var xEnd = new double[dstW];
            var ixMin = new int[dstW];
            var ixMax = new int[dstW];

            for (int dx = 0; dx < dstW; dx++)
            {
                double s0 = (double)dx * srcW / dstW;
                double s1 = (double)(dx + 1) * srcW / dstW;
                xStart[dx] = s0;
                xEnd[dx] = s1;
                int minIdx = Math.Max(0, Math.Min(srcW - 1, (int)Math.Floor(s0)));
                int maxIdx = Math.Max(minIdx, Math.Min(srcW - 1, (int)Math.Floor(s1 - 1e-9)));
                ixMin[dx] = minIdx;
                ixMax[dx] = maxIdx;
            }

            for (int dy = 0; dy < dstH; dy++)
            {
                double sy0 = (double)dy * srcH / dstH;
                double sy1 = (double)(dy + 1) * srcH / dstH;
                int iyMin = Math.Max(0, Math.Min(srcH - 1, (int)Math.Floor(sy0)));
                int iyMax = Math.Max(iyMin, Math.Min(srcH - 1, (int)Math.Floor(sy1 - 1e-9)));
                int dstRow = dy * dstW;

                for (int dx = 0; dx < dstW; dx++)
                {
                    double sx0 = xStart[dx];
                    double sx1 = xEnd[dx];
                    int minX = ixMin[dx];
                    int maxX = ixMax[dx];

                    double sumCov = 0.0;
                    double sumAlphaCov = 0.0;
                    double sumRWeighted = 0.0;
                    double sumGWeighted = 0.0;
                    double sumBWeighted = 0.0;
                    double sumRPlain = 0.0;
                    double sumGPlain = 0.0;
                    double sumBPlain = 0.0;

                    for (int sy = iyMin; sy <= iyMax; sy++)
                    {
                        double wy = Math.Min(sy + 1.0, sy1) - Math.Max((double)sy, sy0);
                        if (wy <= 0.0)
                        {
                            continue;
                        }

                        int srcRow = sy * srcW;
                        for (int sx = minX; sx <= maxX; sx++)
                        {
                            double wx = Math.Min(sx + 1.0, sx1) - Math.Max((double)sx, sx0);
                            if (wx <= 0.0)
                            {
                                continue;
                            }

                            double w = wx * wy;
                            Rgba32 p = src[srcRow + sx];

                            sumCov += w;
                            sumRPlain += p.R * w;
                            sumGPlain += p.G * w;
                            sumBPlain += p.B * w;

                            if (p.A > 0)
                            {
                                double aw = w * p.A;
                                sumAlphaCov += aw;
                                sumRWeighted += p.R * aw;
                                sumGWeighted += p.G * aw;
                                sumBWeighted += p.B * aw;
                            }
                        }
                    }

                    if (sumCov <= 0.0)
                    {
                        dst[dstRow + dx] = src[iyMin * srcW + minX];
                        continue;
                    }

                    byte outA = ClampByte(sumAlphaCov / sumCov);
                    byte outR;
                    byte outG;
                    byte outB;

                    if (sumAlphaCov > 0.0)
                    {
                        outR = ClampByte(sumRWeighted / sumAlphaCov);
                        outG = ClampByte(sumGWeighted / sumAlphaCov);
                        outB = ClampByte(sumBWeighted / sumAlphaCov);
                    }
                    else
                    {
                        outR = ClampByte(sumRPlain / sumCov);
                        outG = ClampByte(sumGPlain / sumCov);
                        outB = ClampByte(sumBPlain / sumCov);
                    }

                    dst[dstRow + dx] = new Rgba32(outR, outG, outB, outA);
                }
            }

            return dst;
        }

        private static byte ClampByte(double value)
        {
            int rounded = (int)Math.Round(value);
            if (rounded < 0)
            {
                return 0;
            }
            if (rounded > 255)
            {
                return 255;
            }
            return (byte)rounded;
        }
    }
}
