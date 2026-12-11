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

    public sealed class CompresserConfig
    {
        public const string DefaultArchiveDirectoryName = "ArchivedAssets";

        public ScanScopeMode ScanScope = ScanScopeMode.ActiveScene;
        public ArchiveSplitMode SplitMode = ArchiveSplitMode.SingleArchive;
        public ArchiveCompressionPreset CompressionPreset = ArchiveCompressionPreset.Optimal;
        public UiLanguage Language = UiLanguage.Japanese;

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

        public CompresserConfig Clone()
        {
            return new CompresserConfig
            {
                ScanScope = ScanScope,
                SplitMode = SplitMode,
                CompressionPreset = CompressionPreset,
                Language = Language,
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
