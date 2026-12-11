using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UnityIntegration
{
    /// <summary>
    /// Entry point invoked via Unity -batchmode -quit -executeMethod
    /// VrcAssetCompresser.UnityIntegration.BatchCli.RunFromCommandLine.
    /// </summary>
    public static class BatchCli
    {
        public const string RequestFileName = "VrcAssetCompresserBatchRequest.json";
        public const string ResultFileName = "VrcAssetCompresserBatchResult.json";

        public static string GetRequestFilePath(string projectRoot)
        {
            string root = projectRoot ?? string.Empty;
            return Path.Combine(root, "Logs", RequestFileName);
        }

        public static string GetResultFilePath(string projectRoot)
        {
            string root = projectRoot ?? string.Empty;
            return Path.Combine(root, "Logs", ResultFileName);
        }

        public static void RunFromCommandLine()
        {
            string projectRoot = SettingsStore.GetProjectRoot();
            string requestPath = GetRequestFilePath(projectRoot);
            string resultPath = GetResultFilePath(projectRoot);

            BatchJobResult result = new BatchJobResult();
            bool shouldExitWithError = false;

            try
            {
                BatchJobRequest request = null;
                if (File.Exists(requestPath))
                {
                    string reqJson = File.ReadAllText(requestPath, Encoding.UTF8);
                    request = BatchJobRequest.FromJson(reqJson);
                }

                CompresserConfig config = (request != null && request.Config != null)
                    ? request.Config.Clone()
                    : SettingsStore.Load();

                BatchScanScopePolicy scopePolicy = request != null
                    ? request.ScopePolicy
                    : config.BatchScopePolicy;

                string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
                if (sceneGuids == null || sceneGuids.Length == 0)
                {
                    result.Completed = true;
                    result.StatusCode = "SkippedNoScene";
                    result.Message = "No .unity scenes found under Assets.";
                    return;
                }

                string lastScene = ProjectDiscoveryService.ParseLastActiveScenePath(projectRoot);
                bool hasValidLastScene = !string.IsNullOrEmpty(lastScene)
                    && File.Exists(Path.Combine(projectRoot, lastScene.Replace('/', Path.DirectorySeparatorChar)));

                if (scopePolicy == BatchScanScopePolicy.LastOpenedSceneOnly)
                {
                    if (!hasValidLastScene)
                    {
                        result.Completed = true;
                        result.StatusCode = "SkippedNoScene";
                        result.Message = "Last opened scene is missing or unknown.";
                        return;
                    }

                    EditorSceneManager.OpenScene(lastScene, OpenSceneMode.Single);
                    config.ScanScope = ScanScopeMode.ActiveScene;
                }
                else
                {
                    if (hasValidLastScene)
                    {
                        try
                        {
                            EditorSceneManager.OpenScene(lastScene, OpenSceneMode.Single);
                        }
                        catch (Exception ex)
                        {
                            Debug.LogWarning("[VRC Asset Compresser][Batch] Failed to open last active scene: " + ex.Message);
                        }
                    }

                    config.ScanScope = ScanScopeMode.AllProjectScenes;
                }

                ScanReport report = DependencyScanner.Scan(config);
                result.TotalAssetsScanned = report != null ? report.TotalAssetFiles : 0;

                if (report == null || report.Candidates == null || report.Candidates.Count == 0)
                {
                    result.Completed = true;
                    result.StatusCode = "NoUnusedAssets";
                    result.Message = "No unused assets to archive.";
                    return;
                }

                List<string> targetPaths = new List<string>(report.Candidates.Count);
                for (int i = 0; i < report.Candidates.Count; i++)
                {
                    ScanCandidate candidate = report.Candidates[i];
                    if (candidate != null && !string.IsNullOrEmpty(candidate.AssetPath))
                    {
                        targetPaths.Add(candidate.AssetPath);
                    }
                }

                if (targetPaths.Count == 0)
                {
                    result.Completed = true;
                    result.StatusCode = "NoUnusedAssets";
                    result.Message = "No unused assets to archive.";
                    return;
                }

                string archiveDir = ArchiveService.ResolveArchiveDirectory(projectRoot, config.ArchiveDirectoryName);
                ArchiveBatchResult batchResult = ArchiveService.CreateArchives(
                    projectRoot,
                    archiveDir,
                    targetPaths,
                    config.SplitMode,
                    config.GetZipCompressionLevel(),
                    config.DeleteEmptyFolders,
                    report.SceneSummary,
                    PngArchiveOptions.FromConfig(config),
                    UnityPngTranscoder.Instance);

                AssetDatabase.Refresh();

                result.ArchivedAssetCount = batchResult.TotalArchivedAssets;
                result.TranscodedPngCount = batchResult.TotalTranscodedPngs;
                result.DownscaledPngCount = batchResult.TotalDownscaledPngs;
                result.OriginalBytes = batchResult.TotalOriginalBytes;
                result.ArchiveBytes = batchResult.TotalArchiveBytes;

                if (batchResult.Success)
                {
                    result.Completed = true;
                    result.StatusCode = batchResult.TotalArchivedAssets > 0 ? "Succeeded" : "NoUnusedAssets";
                    result.Message = batchResult.TotalArchivedAssets > 0
                        ? string.Format(
                            CultureInfo.InvariantCulture,
                            "{0} assets archived, saved {1} bytes",
                            batchResult.TotalArchivedAssets,
                            result.SavedBytes)
                        : "No unused assets to archive.";
                }
                else
                {
                    result.Completed = true;
                    result.StatusCode = "Failed";
                    result.Message = (batchResult.Errors != null && batchResult.Errors.Count > 0)
                        ? string.Join("; ", batchResult.Errors)
                        : "Archive creation failed.";
                    shouldExitWithError = true;
                }
            }
            catch (Exception ex)
            {
                result.Completed = true;
                result.StatusCode = "Failed";
                result.Message = ex.Message;
                shouldExitWithError = true;
                Debug.LogError("[VRC Asset Compresser][Batch] Unexpected error: " + ex);
            }
            finally
            {
                try
                {
                    string resultDir = Path.GetDirectoryName(resultPath);
                    if (!string.IsNullOrEmpty(resultDir) && !Directory.Exists(resultDir))
                    {
                        Directory.CreateDirectory(resultDir);
                    }

                    File.WriteAllText(resultPath, result.ToJson(), new UTF8Encoding(false));
                }
                catch (Exception writeEx)
                {
                    Debug.LogError("[VRC Asset Compresser][Batch] Failed to write result JSON: " + writeEx);
                }

                if (shouldExitWithError && Application.isBatchMode)
                {
                    EditorApplication.Exit(1);
                }
            }
        }
    }
}
