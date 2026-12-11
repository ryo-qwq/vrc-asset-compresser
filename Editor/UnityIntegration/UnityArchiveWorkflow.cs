using System;
using System.Collections.Generic;
using UnityEditor;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UnityIntegration
{
    /// <summary>
    /// Coordinates Core ArchiveService operations with Unity progress bars and AssetDatabase refresh.
    /// </summary>
    public static class UnityArchiveWorkflow
    {
        public static string GetArchiveDirectoryFullPath(CompresserConfig config)
        {
            string projectRoot = SettingsStore.GetProjectRoot();
            string dirName = config != null ? config.ArchiveDirectoryName : CompresserConfig.DefaultArchiveDirectoryName;
            return ArchiveService.ResolveArchiveDirectory(projectRoot, dirName);
        }

        public static ScanReport RunScan(CompresserConfig config)
        {
            try
            {
                return DependencyScanner.Scan(config, (progress, info) =>
                {
                    EditorUtility.DisplayProgressBar("VRC Asset Compresser", info, progress);
                });
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        public static ArchiveBatchResult RunArchive(
            CompresserConfig config,
            IEnumerable<string> assetPaths,
            string sceneSummary)
        {
            string projectRoot = SettingsStore.GetProjectRoot();
            string archiveDir = GetArchiveDirectoryFullPath(config);

            AssetDatabase.SaveAssets();

            try
            {
                PngArchiveOptions pngOptions = PngArchiveOptions.FromConfig(config);
                ArchiveBatchResult result = ArchiveService.CreateArchives(
                    projectRoot,
                    archiveDir,
                    assetPaths,
                    config.SplitMode,
                    config.GetZipCompressionLevel(),
                    config.DeleteEmptyFolders,
                    sceneSummary,
                    pngOptions,
                    UnityPngTranscoder.Instance,
                    (progress, info) =>
                    {
                        EditorUtility.DisplayProgressBar("VRC Asset Compresser - Archiving", info, progress);
                    });

                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
                return result;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        public static List<ArchiveInfoSummary> ListArchives(CompresserConfig config)
        {
            string archiveDir = GetArchiveDirectoryFullPath(config);
            return ArchiveService.ListArchives(archiveDir);
        }

        public static RestorePreview PreviewRestore(
            string zipFullPath,
            IEnumerable<string> selectedPathsOrFolders = null)
        {
            string projectRoot = SettingsStore.GetProjectRoot();
            return ArchiveService.PreviewRestore(zipFullPath, projectRoot, selectedPathsOrFolders);
        }

        public static RestoreResult RunRestore(
            CompresserConfig config,
            string zipFullPath,
            IEnumerable<string> selectedPathsOrFolders,
            RestoreConflictPolicy conflictPolicy)
        {
            string projectRoot = SettingsStore.GetProjectRoot();
            bool deleteAfterFull = config != null && config.DeleteArchiveAfterFullRestore;

            try
            {
                RestoreResult result = ArchiveService.RestoreFromArchive(
                    zipFullPath,
                    projectRoot,
                    selectedPathsOrFolders,
                    conflictPolicy,
                    deleteAfterFull,
                    (progress, info) =>
                    {
                        EditorUtility.DisplayProgressBar("VRC Asset Compresser - Restoring", info, progress);
                    },
                    UnityPngTranscoder.Instance);

                EditorUtility.ClearProgressBar();
                AssetDatabase.Refresh();
                return result;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }
    }
}
