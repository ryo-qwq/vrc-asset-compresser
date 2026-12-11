using System;
using System.IO;
using UnityEngine;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UnityIntegration
{
    /// <summary>
    /// Unity 2022.3 Texture2D/ImageConversion implementation of IPngTranscoder.
    /// Supports alpha-preserving high-quality JPEG RGB + lossless PNG Alpha transcoding,
    /// normal-map protection, pure-C# max-resolution downscaling, and seamless PNG reconstruction.
    /// </summary>
    public sealed class UnityPngTranscoder : IPngTranscoder
    {
        public static readonly UnityPngTranscoder Instance = new UnityPngTranscoder();

        private UnityPngTranscoder()
        {
        }

        public PngTranscodeResult TryProcessPng(
            byte[] rawPngBytes,
            string assetPath,
            string metaTextOrNull,
            PngArchiveOptions options)
        {
            if (rawPngBytes == null || rawPngBytes.Length == 0 || options == null)
            {
                return new PngTranscodeResult { Applied = false };
            }

            bool isNormalMap = PngMetaUtils.IsNormalMap(assetPath, metaTextOrNull);
            PngCompressionMode effectiveMode = (options.ProtectNormalMapsFromLossy && isNormalMap)
                ? PngCompressionMode.Lossless
                : options.Mode;
            int maxDimension = options.GetMaxResolutionPixels();

            if (effectiveMode == PngCompressionMode.Lossless && maxDimension <= 0)
            {
                return new PngTranscodeResult { Applied = false };
            }

            Texture2D srcTex = null;
            Texture2D outTex = null;
            Texture2D alphaTex = null;

            try
            {
                srcTex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!ImageConversion.LoadImage(srcTex, rawPngBytes, false))
                {
                    return new PngTranscodeResult { Applied = false };
                }

                int srcW = srcTex.width;
                int srcH = srcTex.height;
                if (srcW <= 0 || srcH <= 0)
                {
                    return new PngTranscodeResult { Applied = false };
                }

                bool shouldResize = PixelResizer.ComputeTargetDimensions(srcW, srcH, maxDimension, out int dstW, out int dstH);
                if (effectiveMode == PngCompressionMode.Lossless && !shouldResize)
                {
                    return new PngTranscodeResult { Applied = false };
                }

                Color32[] srcColors = srcTex.GetPixels32();
                if (srcColors == null || srcColors.Length < srcW * srcH)
                {
                    return new PngTranscodeResult { Applied = false };
                }

                Rgba32[] pixels = ToRgba32(srcColors, srcW * srcH);
                if (shouldResize)
                {
                    pixels = PixelResizer.ResizeRgba(pixels, srcW, srcH, dstW, dstH);
                }

                bool hasTransparency = HasNonOpaqueAlpha(pixels);

                if (effectiveMode == PngCompressionMode.Lossless)
                {
                    TextureFormat outFormat = hasTransparency ? TextureFormat.RGBA32 : TextureFormat.RGB24;
                    outTex = new Texture2D(dstW, dstH, outFormat, false);
                    outTex.SetPixels32(ToColor32(pixels, forceOpaqueAlpha: !hasTransparency));
                    outTex.Apply(false, false);

                    byte[] downscaledPng = ImageConversion.EncodeToPNG(outTex);
                    if (downscaledPng == null || downscaledPng.Length == 0 || downscaledPng.Length >= rawPngBytes.Length)
                    {
                        return new PngTranscodeResult { Applied = false };
                    }

                    return new PngTranscodeResult
                    {
                        Applied = true,
                        IsTranscodedJpg = false,
                        WasDownscaled = shouldResize,
                        PrimaryBytes = downscaledPng,
                        AlphaPngBytes = null,
                        OriginalWidth = srcW,
                        OriginalHeight = srcH,
                        OutputWidth = dstW,
                        OutputHeight = dstH
                    };
                }

                // HighQualityLossy mode: RGB encoded as high-quality JPEG + optional lossless PNG alpha mask
                outTex = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
                outTex.SetPixels32(ToColor32(pixels, forceOpaqueAlpha: true));
                outTex.Apply(false, false);

                int quality = CompresserConfig.ClampJpegQuality(options.JpegQuality);
                byte[] jpgBytes = ImageConversion.EncodeToJPG(outTex, quality);
                if (jpgBytes == null || jpgBytes.Length == 0)
                {
                    return new PngTranscodeResult { Applied = false };
                }

                byte[] alphaPngBytes = null;
                if (hasTransparency)
                {
                    alphaTex = new Texture2D(dstW, dstH, TextureFormat.RGB24, false);
                    alphaTex.SetPixels32(ToGrayscaleAlphaColor32(pixels));
                    alphaTex.Apply(false, false);

                    alphaPngBytes = ImageConversion.EncodeToPNG(alphaTex);
                    if (alphaPngBytes == null || alphaPngBytes.Length == 0)
                    {
                        return new PngTranscodeResult { Applied = false };
                    }
                }

                long totalTranscodedBytes = jpgBytes.Length + (alphaPngBytes != null ? alphaPngBytes.Length : 0);
                if (!shouldResize && totalTranscodedBytes >= rawPngBytes.Length)
                {
                    return new PngTranscodeResult { Applied = false };
                }

                return new PngTranscodeResult
                {
                    Applied = true,
                    IsTranscodedJpg = true,
                    WasDownscaled = shouldResize,
                    PrimaryBytes = jpgBytes,
                    AlphaPngBytes = alphaPngBytes,
                    OriginalWidth = srcW,
                    OriginalHeight = srcH,
                    OutputWidth = dstW,
                    OutputHeight = dstH
                };
            }
            finally
            {
                DestroyTextureSafe(srcTex);
                DestroyTextureSafe(outTex);
                DestroyTextureSafe(alphaTex);
            }
        }

        public byte[] DecodeToPng(byte[] rgbJpgBytes, byte[] alphaPngBytesOrNull)
        {
            if (rgbJpgBytes == null || rgbJpgBytes.Length == 0)
            {
                throw new ArgumentException("RGB payload bytes must not be empty.", nameof(rgbJpgBytes));
            }

            Texture2D rgbTex = null;
            Texture2D alphaTex = null;
            Texture2D outTex = null;

            try
            {
                rgbTex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!ImageConversion.LoadImage(rgbTex, rgbJpgBytes, false))
                {
                    throw new InvalidDataException("Failed to decode archived RGB JPEG payload.");
                }

                if (alphaPngBytesOrNull == null || alphaPngBytesOrNull.Length == 0)
                {
                    return ImageConversion.EncodeToPNG(rgbTex);
                }

                alphaTex = new Texture2D(2, 2, TextureFormat.RGB24, false);
                if (!ImageConversion.LoadImage(alphaTex, alphaPngBytesOrNull, false))
                {
                    throw new InvalidDataException("Failed to decode archived Alpha PNG payload.");
                }

                int w = rgbTex.width;
                int h = rgbTex.height;
                Color32[] rgbColors = rgbTex.GetPixels32();
                Color32[] alphaColors = alphaTex.GetPixels32();

                if (alphaTex.width != w || alphaTex.height != h)
                {
                    Rgba32[] resizedAlpha = PixelResizer.ResizeRgba(
                        ToRgba32(alphaColors, alphaTex.width * alphaTex.height),
                        alphaTex.width,
                        alphaTex.height,
                        w,
                        h);
                    for (int i = 0; i < w * h; i++)
                    {
                        rgbColors[i].a = resizedAlpha[i].R;
                    }
                }
                else
                {
                    for (int i = 0; i < w * h; i++)
                    {
                        rgbColors[i].a = alphaColors[i].r;
                    }
                }

                outTex = new Texture2D(w, h, TextureFormat.RGBA32, false);
                outTex.SetPixels32(rgbColors);
                outTex.Apply(false, false);
                return ImageConversion.EncodeToPNG(outTex);
            }
            finally
            {
                DestroyTextureSafe(rgbTex);
                DestroyTextureSafe(alphaTex);
                DestroyTextureSafe(outTex);
            }
        }

        private static Rgba32[] ToRgba32(Color32[] colors, int count)
        {
            var result = new Rgba32[count];
            for (int i = 0; i < count; i++)
            {
                Color32 c = colors[i];
                result[i] = new Rgba32(c.r, c.g, c.b, c.a);
            }
            return result;
        }

        private static Color32[] ToColor32(Rgba32[] pixels, bool forceOpaqueAlpha)
        {
            var result = new Color32[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                Rgba32 p = pixels[i];
                result[i] = new Color32(p.R, p.G, p.B, forceOpaqueAlpha ? (byte)255 : p.A);
            }
            return result;
        }

        private static Color32[] ToGrayscaleAlphaColor32(Rgba32[] pixels)
        {
            var result = new Color32[pixels.Length];
            for (int i = 0; i < pixels.Length; i++)
            {
                byte a = pixels[i].A;
                result[i] = new Color32(a, a, a, 255);
            }
            return result;
        }

        private static bool HasNonOpaqueAlpha(Rgba32[] pixels)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                if (pixels[i].A < 255)
                {
                    return true;
                }
            }
            return false;
        }

        private static void DestroyTextureSafe(Texture2D tex)
        {
            if (tex != null)
            {
                UnityEngine.Object.DestroyImmediate(tex);
            }
        }
    }
}
