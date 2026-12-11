using System;
using System.Collections.Generic;

namespace VrcAssetCompresser.Core
{
    public enum ToolInstallKind
    {
        NotInstalled = 0,
        AssetsFolder = 1,
        UpmOrVpmPackage = 2
    }

    public enum BatchProjectStatus
    {
        Idle = 0,
        Queued = 1,
        Running = 2,
        Succeeded = 3,
        NoUnusedAssets = 4,
        Skipped = 5,
        Failed = 6
    }

    public sealed class DiscoveredProject
    {
        public string ProjectName = string.Empty;
        public string ProjectPath = string.Empty;
        public string EditorVersion = string.Empty;
        public string DiscoverySource = string.Empty;
        public bool IsCurrentProject;
        public bool IsLockedByUnity;
        public bool IsCompatibleUnity;
        public ToolInstallKind InstallKind = ToolInstallKind.NotInstalled;
        public string InstalledToolVersion = string.Empty;

        public bool Selected;
        public BatchProjectStatus Status = BatchProjectStatus.Idle;
        public string LastStatusMessage = string.Empty;
        public long LastSavedBytes;
        public int LastArchivedCount;
    }

    public sealed class BatchJobRequest
    {
        public BatchScanScopePolicy ScopePolicy = BatchScanScopePolicy.AllProjectScenes;
        public CompresserConfig Config = new CompresserConfig();

        public string ToJson()
        {
            object configObj = SimpleJson.Parse((Config ?? new CompresserConfig()).ToJson());
            var root = new Dictionary<string, object>
            {
                { "scopePolicy", ScopePolicy.ToString() },
                { "config", configObj ?? new Dictionary<string, object>() }
            };
            return SimpleJson.Serialize(root, true);
        }

        public static BatchJobRequest FromJson(string json)
        {
            var req = new BatchJobRequest();
            if (string.IsNullOrWhiteSpace(json))
            {
                return req;
            }

            try
            {
                if (!(SimpleJson.Parse(json) is Dictionary<string, object> dict))
                {
                    return req;
                }

                if (Enum.TryParse(SimpleJson.GetString(dict, "scopePolicy"), true, out BatchScanScopePolicy scopePolicy))
                {
                    req.ScopePolicy = scopePolicy;
                }

                if (dict.TryGetValue("config", out object cfgObj) && cfgObj is Dictionary<string, object> cfgDict)
                {
                    req.Config = CompresserConfig.FromJson(SimpleJson.Serialize(cfgDict, false));
                }
            }
            catch
            {
                return new BatchJobRequest();
            }

            return req;
        }
    }

    public sealed class BatchJobResult
    {
        public bool Completed;
        public string StatusCode = "Failed";
        public string Message = string.Empty;
        public int TotalAssetsScanned;
        public int ArchivedAssetCount;
        public int TranscodedPngCount;
        public int DownscaledPngCount;
        public long OriginalBytes;
        public long ArchiveBytes;

        public long SavedBytes
        {
            get
            {
                long diff = OriginalBytes - ArchiveBytes;
                return diff > 0 ? diff : 0;
            }
        }

        public string ToJson()
        {
            var root = new Dictionary<string, object>
            {
                { "completed", Completed },
                { "statusCode", StatusCode ?? "Failed" },
                { "message", Message ?? string.Empty },
                { "totalAssetsScanned", TotalAssetsScanned },
                { "archivedAssetCount", ArchivedAssetCount },
                { "transcodedPngCount", TranscodedPngCount },
                { "downscaledPngCount", DownscaledPngCount },
                { "originalBytes", OriginalBytes },
                { "archiveBytes", ArchiveBytes }
            };
            return SimpleJson.Serialize(root, true);
        }

        public static BatchJobResult FromJson(string json)
        {
            var res = new BatchJobResult();
            if (string.IsNullOrWhiteSpace(json))
            {
                return res;
            }

            try
            {
                if (!(SimpleJson.Parse(json) is Dictionary<string, object> dict))
                {
                    return res;
                }

                res.Completed = SimpleJson.GetBool(dict, "completed", false);
                res.StatusCode = SimpleJson.GetString(dict, "statusCode", "Failed");
                res.Message = SimpleJson.GetString(dict, "message", string.Empty);
                res.TotalAssetsScanned = SimpleJson.GetInt(dict, "totalAssetsScanned", 0);
                res.ArchivedAssetCount = SimpleJson.GetInt(dict, "archivedAssetCount", 0);
                res.TranscodedPngCount = SimpleJson.GetInt(dict, "transcodedPngCount", 0);
                res.DownscaledPngCount = SimpleJson.GetInt(dict, "downscaledPngCount", 0);
                res.OriginalBytes = SimpleJson.GetLong(dict, "originalBytes", 0);
                res.ArchiveBytes = SimpleJson.GetLong(dict, "archiveBytes", 0);
            }
            catch
            {
                return new BatchJobResult { Completed = false, StatusCode = "Failed", Message = "Invalid batch result JSON." };
            }

            return res;
        }
    }
}
