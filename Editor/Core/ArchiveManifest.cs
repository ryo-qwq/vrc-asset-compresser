using System;
using System.Collections.Generic;

namespace VrcAssetCompresser.Core
{
    public sealed class ArchiveEntryRecord
    {
        public const string StorageKindRaw = "Raw";
        public const string StorageKindTranscodedJpg = "TranscodedJpg";

        public string AssetPath = string.Empty;
        public bool HasMeta;
        public long OriginalBytes;
        public long CompressedBytes;
        public string Guid = string.Empty;

        public string StorageKind = StorageKindRaw;
        public string PayloadEntryPath = string.Empty;
        public string AlphaEntryPath = string.Empty;
        public int OriginalWidth;
        public int OriginalHeight;
        public int ArchivedWidth;
        public int ArchivedHeight;

        public bool IsTranscoded
        {
            get
            {
                return string.Equals(StorageKind, StorageKindTranscodedJpg, StringComparison.OrdinalIgnoreCase);
            }
        }

        public bool IsDownscaled
        {
            get
            {
                return OriginalWidth > 0 && ArchivedWidth > 0 &&
                       (ArchivedWidth < OriginalWidth || ArchivedHeight < OriginalHeight);
            }
        }
    }

    public sealed class ArchiveManifest
    {
        public const int CurrentFormatVersion = 2;
        public const string ManifestEntryPath = ".vrc-asset-compresser/manifest.json";

        public int FormatVersion = CurrentFormatVersion;
        public string ArchiveId = string.Empty;
        public string CreatedAtUtc = string.Empty;
        public string SplitMode = ArchiveSplitMode.SingleArchive.ToString();
        public string SplitGroup = "All";
        public string SceneSummary = string.Empty;
        public string ToolVersion = "0.2.0";
        public List<string> FolderMetaPaths = new List<string>();
        public List<ArchiveEntryRecord> Entries = new List<ArchiveEntryRecord>();

        public long TotalOriginalBytes
        {
            get
            {
                long sum = 0;
                for (int i = 0; i < Entries.Count; i++)
                {
                    sum += Entries[i].OriginalBytes;
                }
                return sum;
            }
        }

        public bool HasTranscodedEntries
        {
            get
            {
                for (int i = 0; i < Entries.Count; i++)
                {
                    if (Entries[i].IsTranscoded)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public bool HasDownscaledEntries
        {
            get
            {
                for (int i = 0; i < Entries.Count; i++)
                {
                    if (Entries[i].IsDownscaled)
                    {
                        return true;
                    }
                }
                return false;
            }
        }

        public string ToJson()
        {
            var entryList = new List<object>(Entries.Count);
            for (int i = 0; i < Entries.Count; i++)
            {
                ArchiveEntryRecord entry = Entries[i];
                var entryObj = new Dictionary<string, object>
                {
                    { "assetPath", entry.AssetPath ?? string.Empty },
                    { "hasMeta", entry.HasMeta },
                    { "originalBytes", entry.OriginalBytes },
                    { "compressedBytes", entry.CompressedBytes },
                    { "guid", entry.Guid ?? string.Empty },
                    { "storageKind", string.IsNullOrEmpty(entry.StorageKind) ? ArchiveEntryRecord.StorageKindRaw : entry.StorageKind }
                };

                if (!string.IsNullOrEmpty(entry.PayloadEntryPath))
                {
                    entryObj["payloadEntryPath"] = entry.PayloadEntryPath;
                }
                if (!string.IsNullOrEmpty(entry.AlphaEntryPath))
                {
                    entryObj["alphaEntryPath"] = entry.AlphaEntryPath;
                }
                if (entry.OriginalWidth > 0 && entry.OriginalHeight > 0)
                {
                    entryObj["originalWidth"] = entry.OriginalWidth;
                    entryObj["originalHeight"] = entry.OriginalHeight;
                    entryObj["archivedWidth"] = entry.ArchivedWidth;
                    entryObj["archivedHeight"] = entry.ArchivedHeight;
                }

                entryList.Add(entryObj);
            }

            var root = new Dictionary<string, object>
            {
                { "formatVersion", FormatVersion },
                { "archiveId", ArchiveId ?? string.Empty },
                { "createdAtUtc", CreatedAtUtc ?? string.Empty },
                { "splitMode", SplitMode ?? string.Empty },
                { "splitGroup", SplitGroup ?? "All" },
                { "sceneSummary", SceneSummary ?? string.Empty },
                { "toolVersion", ToolVersion ?? "0.2.0" },
                { "folderMetaPaths", FolderMetaPaths ?? new List<string>() },
                { "entries", entryList }
            };

            return SimpleJson.Serialize(root, true);
        }

        public static ArchiveManifest FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return null;
            }

            if (!(SimpleJson.Parse(json) is Dictionary<string, object> dict))
            {
                return null;
            }

            var manifest = new ArchiveManifest
            {
                FormatVersion = SimpleJson.GetInt(dict, "formatVersion", 1),
                ArchiveId = SimpleJson.GetString(dict, "archiveId"),
                CreatedAtUtc = SimpleJson.GetString(dict, "createdAtUtc"),
                SplitMode = SimpleJson.GetString(dict, "splitMode", ArchiveSplitMode.SingleArchive.ToString()),
                SplitGroup = SimpleJson.GetString(dict, "splitGroup", "All"),
                SceneSummary = SimpleJson.GetString(dict, "sceneSummary"),
                ToolVersion = SimpleJson.GetString(dict, "toolVersion", "0.1.0"),
                FolderMetaPaths = SimpleJson.GetStringList(dict, "folderMetaPaths"),
                Entries = new List<ArchiveEntryRecord>()
            };

            if (dict.TryGetValue("entries", out object entriesObj) && entriesObj is List<object> rawEntries)
            {
                for (int i = 0; i < rawEntries.Count; i++)
                {
                    if (!(rawEntries[i] is Dictionary<string, object> entryDict))
                    {
                        continue;
                    }

                    string assetPath = PathUtils.NormalizeAssetPath(SimpleJson.GetString(entryDict, "assetPath"));
                    if (string.IsNullOrEmpty(assetPath))
                    {
                        continue;
                    }

                    string storageKind = SimpleJson.GetString(entryDict, "storageKind", ArchiveEntryRecord.StorageKindRaw);
                    if (string.IsNullOrWhiteSpace(storageKind))
                    {
                        storageKind = ArchiveEntryRecord.StorageKindRaw;
                    }

                    manifest.Entries.Add(new ArchiveEntryRecord
                    {
                        AssetPath = assetPath,
                        HasMeta = SimpleJson.GetBool(entryDict, "hasMeta", false),
                        OriginalBytes = SimpleJson.GetLong(entryDict, "originalBytes", 0),
                        CompressedBytes = SimpleJson.GetLong(entryDict, "compressedBytes", 0),
                        Guid = SimpleJson.GetString(entryDict, "guid"),
                        StorageKind = storageKind,
                        PayloadEntryPath = PathUtils.NormalizeAssetPath(SimpleJson.GetString(entryDict, "payloadEntryPath")),
                        AlphaEntryPath = PathUtils.NormalizeAssetPath(SimpleJson.GetString(entryDict, "alphaEntryPath")),
                        OriginalWidth = SimpleJson.GetInt(entryDict, "originalWidth", 0),
                        OriginalHeight = SimpleJson.GetInt(entryDict, "originalHeight", 0),
                        ArchivedWidth = SimpleJson.GetInt(entryDict, "archivedWidth", 0),
                        ArchivedHeight = SimpleJson.GetInt(entryDict, "archivedHeight", 0)
                    });
                }
            }

            return manifest;
        }
    }
}
