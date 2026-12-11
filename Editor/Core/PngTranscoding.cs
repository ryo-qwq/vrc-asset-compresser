using System;
using System.IO;
using System.Text.RegularExpressions;

namespace VrcAssetCompresser.Core
{
    public sealed class PngArchiveOptions
    {
        public PngCompressionMode Mode = PngCompressionMode.Lossless;
        public TextureMaxResolution MaxResolution = TextureMaxResolution.Original;
        public int JpegQuality = CompresserConfig.DefaultJpegQuality;
        public bool ProtectNormalMapsFromLossy = true;

        public bool IsActive
        {
            get
            {
                return Mode != PngCompressionMode.Lossless ||
                       MaxResolution != TextureMaxResolution.Original;
            }
        }

        public int GetMaxResolutionPixels()
        {
            switch (MaxResolution)
            {
                case TextureMaxResolution.Max2048:
                    return 2048;
                case TextureMaxResolution.Max1024:
                    return 1024;
                case TextureMaxResolution.Max512:
                    return 512;
                case TextureMaxResolution.Original:
                default:
                    return 0;
            }
        }

        public static PngArchiveOptions FromConfig(CompresserConfig config)
        {
            if (config == null)
            {
                return new PngArchiveOptions();
            }

            return new PngArchiveOptions
            {
                Mode = config.PngMode,
                MaxResolution = config.PngMaxResolution,
                JpegQuality = config.GetClampedJpegQuality(),
                ProtectNormalMapsFromLossy = config.ProtectNormalMapsFromLossy
            };
        }
    }

    public sealed class PngTranscodeResult
    {
        public bool Applied;
        public bool IsTranscodedJpg;
        public bool WasDownscaled;
        public byte[] PrimaryBytes;
        public byte[] AlphaPngBytes;
        public int OriginalWidth;
        public int OriginalHeight;
        public int OutputWidth;
        public int OutputHeight;
    }

    public interface IPngTranscoder
    {
        PngTranscodeResult TryProcessPng(byte[] rawPngBytes, string assetPath, string metaTextOrNull, PngArchiveOptions options);
        byte[] DecodeToPng(byte[] rgbJpgBytes, byte[] alphaPngBytesOrNull);
    }

    public static class PngMetaUtils
    {
        private static readonly Regex NormalMapMetaRegex = new Regex(@"(?m)^\s*textureType:\s*1\b", RegexOptions.Compiled);

        private static readonly string[] NormalMapSuffixes =
        {
            "_normalmap",
            "_normal",
            "_norm",
            "_nrm",
            "_bump"
        };

        public static bool IsNormalMap(string assetPath, string metaTextOrNull)
        {
            if (!string.IsNullOrEmpty(metaTextOrNull) && NormalMapMetaRegex.IsMatch(metaTextOrNull))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(assetPath))
            {
                string fileNameNoExt = Path.GetFileNameWithoutExtension(assetPath);
                if (!string.IsNullOrEmpty(fileNameNoExt))
                {
                    for (int i = 0; i < NormalMapSuffixes.Length; i++)
                    {
                        if (fileNameNoExt.EndsWith(NormalMapSuffixes[i], StringComparison.OrdinalIgnoreCase))
                        {
                            return true;
                        }
                    }
                }
            }

            return false;
        }
    }
}
