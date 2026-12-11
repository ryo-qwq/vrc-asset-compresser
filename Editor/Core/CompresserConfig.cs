using System;
using System.Collections.Generic;
using System.IO.Compression;

namespace VrcAssetCompresser.Core
{
    public enum ScanScopeMode
    {
        ActiveScene = 0,
        AllLoadedScenes = 1,
        AllProjectScenes = 2,
        SelectedObjects = 3
    }

    public enum ArchiveSplitMode
    {
        SingleArchive = 0,
        SplitByTopFolder = 1
    }

    public enum ArchiveCompressionPreset
    {
        Optimal = 0,
        Fastest = 1
    }

    public enum UiLanguage
    {
        Japanese = 0,
        English = 1
    }

    public enum PngCompressionMode
    {
        Lossless = 0,
        HighQualityLossy = 1
    }

    public enum TextureMaxResolution
    {
        Original = 0,
        Max2048 = 1,
        Max1024 = 2,
        Max512 = 3
    }

    public enum BatchScanScopePolicy
    {
        AllProjectScenes = 0,
        LastOpenedSceneOnly = 1
    }

    public sealed class CompresserConfig
    {
        public const string DefaultArchiveDirectoryName = "ArchivedAssets";
        public const int MinJpegQuality = 60;
        public const int MaxJpegQuality = 98;
        public const int DefaultJpegQuality = 92;

        public ScanScopeMode ScanScope = ScanScopeMode.ActiveScene;
        public ArchiveSplitMode SplitMode = ArchiveSplitMode.SingleArchive;
        public ArchiveCompressionPreset CompressionPreset = ArchiveCompressionPreset.Optimal;
        public UiLanguage Language = UiLanguage.Japanese;

        public PngCompressionMode PngMode = PngCompressionMode.Lossless;
        public TextureMaxResolution PngMaxResolution = TextureMaxResolution.Original;
        public int PngJpegQuality = DefaultJpegQuality;
        public bool ProtectNormalMapsFromLossy = true;

        public BatchScanScopePolicy BatchScopePolicy = BatchScanScopePolicy.AllProjectScenes;
        public List<string> BatchScanRootFolders = new List<string>();

        public string ArchiveDirectoryName = DefaultArchiveDirectoryName;
        public bool ProtectAllSceneFiles = true;
        public bool DeleteEmptyFolders = true;
        public bool DeleteArchiveAfterFullRestore = false;
        public bool WarnOnUnsavedScenes = true;
        public long MinFileSizeBytes = 0;

        public List<string> ExcludedFolders = new List<string>();
        public List<string> ExcludedExtensions = new List<string>();

        public CompressionLevel GetZipCompressionLevel()
        {
            return CompressionPreset == ArchiveCompressionPreset.Fastest
                ? CompressionLevel.Fastest
                : CompressionLevel.Optimal;
        }

        public int GetMaxResolutionPixels()
        {
            switch (PngMaxResolution)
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

        public int GetClampedJpegQuality()
        {
            return ClampJpegQuality(PngJpegQuality);
        }

        public static int ClampJpegQuality(int quality)
        {
            if (quality < MinJpegQuality)
            {
                return MinJpegQuality;
            }
            if (quality > MaxJpegQuality)
            {
                return MaxJpegQuality;
            }
            return quality;
        }

        public CompresserConfig Clone()
        {
            return new CompresserConfig
            {
                ScanScope = ScanScope,
                SplitMode = SplitMode,
                CompressionPreset = CompressionPreset,
                Language = Language,
                PngMode = PngMode,
                PngMaxResolution = PngMaxResolution,
                PngJpegQuality = GetClampedJpegQuality(),
                ProtectNormalMapsFromLossy = ProtectNormalMapsFromLossy,
                BatchScopePolicy = BatchScopePolicy,
                BatchScanRootFolders = new List<string>(BatchScanRootFolders ?? new List<string>()),
                ArchiveDirectoryName = ArchiveDirectoryName,
                ProtectAllSceneFiles = ProtectAllSceneFiles,
                DeleteEmptyFolders = DeleteEmptyFolders,
                DeleteArchiveAfterFullRestore = DeleteArchiveAfterFullRestore,
                WarnOnUnsavedScenes = WarnOnUnsavedScenes,
                MinFileSizeBytes = MinFileSizeBytes,
                ExcludedFolders = new List<string>(ExcludedFolders ?? new List<string>()),
                ExcludedExtensions = new List<string>(ExcludedExtensions ?? new List<string>())
            };
        }

        public string ToJson()
        {
            var root = new Dictionary<string, object>
            {
                { "scanScope", ScanScope.ToString() },
                { "splitMode", SplitMode.ToString() },
                { "compressionPreset", CompressionPreset.ToString() },
                { "language", Language.ToString() },
                { "pngMode", PngMode.ToString() },
                { "pngMaxResolution", PngMaxResolution.ToString() },
                { "pngJpegQuality", GetClampedJpegQuality() },
                { "protectNormalMapsFromLossy", ProtectNormalMapsFromLossy },
                { "batchScopePolicy", BatchScopePolicy.ToString() },
                { "batchScanRootFolders", BatchScanRootFolders ?? new List<string>() },
                { "archiveDirectoryName", string.IsNullOrWhiteSpace(ArchiveDirectoryName) ? DefaultArchiveDirectoryName : ArchiveDirectoryName.Trim() },
                { "protectAllSceneFiles", ProtectAllSceneFiles },
                { "deleteEmptyFolders", DeleteEmptyFolders },
                { "deleteArchiveAfterFullRestore", DeleteArchiveAfterFullRestore },
                { "warnOnUnsavedScenes", WarnOnUnsavedScenes },
                { "minFileSizeBytes", MinFileSizeBytes },
                { "excludedFolders", ExcludedFolders ?? new List<string>() },
                { "excludedExtensions", ExcludedExtensions ?? new List<string>() }
            };

            return SimpleJson.Serialize(root, true);
        }

        public static CompresserConfig FromJson(string json)
        {
            var config = new CompresserConfig();
            if (string.IsNullOrWhiteSpace(json))
            {
                return config;
            }

            try
            {
                if (!(SimpleJson.Parse(json) is Dictionary<string, object> dict))
                {
                    return config;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "scanScope"), true, out ScanScopeMode scanScope))
                {
                    config.ScanScope = scanScope;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "splitMode"), true, out ArchiveSplitMode splitMode))
                {
                    config.SplitMode = splitMode;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "compressionPreset"), true, out ArchiveCompressionPreset compressionPreset))
                {
                    config.CompressionPreset = compressionPreset;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "language"), true, out UiLanguage language))
                {
                    config.Language = language;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "pngMode"), true, out PngCompressionMode pngMode))
                {
                    config.PngMode = pngMode;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "pngMaxResolution"), true, out TextureMaxResolution maxRes))
                {
                    config.PngMaxResolution = maxRes;
                }

                config.PngJpegQuality = ClampJpegQuality(SimpleJson.GetInt(dict, "pngJpegQuality", DefaultJpegQuality));
                config.ProtectNormalMapsFromLossy = SimpleJson.GetBool(dict, "protectNormalMapsFromLossy", true);

                if (Enum.TryParse(SimpleJson.GetString(dict, "batchScopePolicy"), true, out BatchScanScopePolicy batchScope))
                {
                    config.BatchScopePolicy = batchScope;
                }
                config.BatchScanRootFolders = SimpleJson.GetStringList(dict, "batchScanRootFolders");

                string dirName = SimpleJson.GetString(dict, "archiveDirectoryName", DefaultArchiveDirectoryName);
                config.ArchiveDirectoryName = string.IsNullOrWhiteSpace(dirName) ? DefaultArchiveDirectoryName : dirName.Trim();
                config.ProtectAllSceneFiles = SimpleJson.GetBool(dict, "protectAllSceneFiles", true);
                config.DeleteEmptyFolders = SimpleJson.GetBool(dict, "deleteEmptyFolders", true);
                config.DeleteArchiveAfterFullRestore = SimpleJson.GetBool(dict, "deleteArchiveAfterFullRestore", false);
                config.WarnOnUnsavedScenes = SimpleJson.GetBool(dict, "warnOnUnsavedScenes", true);
                config.MinFileSizeBytes = Math.Max(0, SimpleJson.GetLong(dict, "minFileSizeBytes", 0));
                config.ExcludedFolders = SimpleJson.GetStringList(dict, "excludedFolders");
                config.ExcludedExtensions = SimpleJson.GetStringList(dict, "excludedExtensions");
            }
            catch
            {
                return new CompresserConfig();
            }

            return config;
        }
    }
}
