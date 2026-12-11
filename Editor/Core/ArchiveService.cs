using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace VrcAssetCompresser.Core
{
    public enum RestoreConflictPolicy
    {
        SkipExisting = 0,
        OverwriteExisting = 1,
        AbortOnConflict = 2
    }

    public sealed class CreatedArchiveInfo
    {
        public string ZipFullPath = string.Empty;
        public string SplitGroup = "All";
        public int AssetCount;
        public int TranscodedPngCount;
        public int DownscaledPngCount;
        public long OriginalBytes;
        public long ArchiveFileBytes;
        public List<string> ArchivedAssetPaths = new List<string>();
    }

    public sealed class ArchiveBatchResult
    {
        public bool Success;
        public List<CreatedArchiveInfo> CreatedArchives = new List<CreatedArchiveInfo>();
        public List<string> DeletedEmptyFolders = new List<string>();
        public List<string> Warnings = new List<string>();
        public List<string> Errors = new List<string>();

        public int TotalArchivedAssets
        {
            get
            {
                int total = 0;
                for (int i = 0; i < CreatedArchives.Count; i++)
                {
                    total += CreatedArchives[i].AssetCount;
                }
                return total;
            }
        }

        public int TotalTranscodedPngs
        {
            get
            {
                int total = 0;
                for (int i = 0; i < CreatedArchives.Count; i++)
                {
                    total += CreatedArchives[i].TranscodedPngCount;
                }
                return total;
            }
        }

        public int TotalDownscaledPngs
        {
            get
            {
                int total = 0;
                for (int i = 0; i < CreatedArchives.Count; i++)
                {
                    total += CreatedArchives[i].DownscaledPngCount;
                }
                return total;
            }
        }

        public long TotalOriginalBytes
        {
            get
            {
                long total = 0;
                for (int i = 0; i < CreatedArchives.Count; i++)
                {
                    total += CreatedArchives[i].OriginalBytes;
                }
                return total;
            }
        }

        public long TotalArchiveBytes
        {
            get
            {
                long total = 0;
                for (int i = 0; i < CreatedArchives.Count; i++)
                {
                    total += CreatedArchives[i].ArchiveFileBytes;
                }
                return total;
            }
        }
    }

    public sealed class ArchiveInfoSummary
    {
        public string ZipFullPath = string.Empty;
        public string FileName = string.Empty;
        public long ArchiveFileBytes;
        public ArchiveManifest Manifest = new ArchiveManifest();
        public bool HasValidManifest;
    }

    public sealed class RestorePreview
    {
        public List<string> TargetAssetPaths = new List<string>();
        public List<string> ConflictingAssetPaths = new List<string>();
        public long TotalEstimatedBytes;
    }

    public sealed class RestoreResult
    {
        public bool Success;
        public List<string> RestoredAssetPaths = new List<string>();
        public List<string> SkippedAssetPaths = new List<string>();
        public List<string> ConflictingAssetPaths = new List<string>();
        public List<string> Errors = new List<string>();
        public bool ArchiveDeleted;
    }

    /// <summary>
    /// Handles transactional ZIP creation (single or split-by-top-folder), integrity verification,
    /// .meta/GUID preservation, and one-click full or partial restoration.
    /// </summary>
    public static class ArchiveService
    {
        public static string ResolveArchiveDirectory(string projectRoot, string archiveDirectoryName)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("Project root must not be empty.", nameof(projectRoot));
            }

            string dirName = string.IsNullOrWhiteSpace(archiveDirectoryName)
                ? CompresserConfig.DefaultArchiveDirectoryName
                : archiveDirectoryName.Trim();

            if (Path.IsPathRooted(dirName))
            {
                return Path.GetFullPath(dirName);
            }

            return Path.GetFullPath(Path.Combine(projectRoot, dirName));
        }

        public static ArchiveBatchResult CreateArchives(
            string projectRoot,
            string archiveDirectory,
            IEnumerable<string> assetPaths,
            ArchiveSplitMode splitMode,
            CompressionLevel compressionLevel,
            bool deleteEmptyFolders,
            string sceneSummary,
            Action<float, string> progressCallback = null)
        {
            return CreateArchives(
                projectRoot,
                archiveDirectory,
                assetPaths,
                splitMode,
                compressionLevel,
                deleteEmptyFolders,
                sceneSummary,
                null,
                null,
                progressCallback);
        }

        public static ArchiveBatchResult CreateArchives(
            string projectRoot,
            string archiveDirectory,
            IEnumerable<string> assetPaths,
            ArchiveSplitMode splitMode,
            CompressionLevel compressionLevel,
            bool deleteEmptyFolders,
            string sceneSummary,
            PngArchiveOptions pngOptions,
            IPngTranscoder pngTranscoder,
            Action<float, string> progressCallback = null)
        {
            var result = new ArchiveBatchResult();
            if (string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot))
            {
                result.Errors.Add("Project root directory does not exist: " + projectRoot);
                return result;
            }

            // Normalize, validate, deduplicate
            var uniquePaths = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (assetPaths != null)
            {
                foreach (string raw in assetPaths)
                {
                    string normalized = PathUtils.NormalizeAssetPath(raw);
                    if (!PathUtils.IsSafeAssetsRelativePath(normalized))
                    {
                        result.Warnings.Add("Skipped unsafe or non-Assets path: " + raw);
                        continue;
                    }

                    if (normalized.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (seen.Add(normalized))
                    {
                        uniquePaths.Add(normalized);
                    }
                }
            }

            uniquePaths.Sort(StringComparer.OrdinalIgnoreCase);
            if (uniquePaths.Count == 0)
            {
                result.Errors.Add("No valid asset files were provided to archive.");
                return result;
            }

            Directory.CreateDirectory(archiveDirectory);

            // Partition into groups according to splitMode
            var groups = BuildGroups(uniquePaths, splitMode);
            string timestamp = DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture);

            int totalAssets = uniquePaths.Count;
            int processedAssets = 0;

            for (int g = 0; g < groups.Count; g++)
            {
                ArchiveGroup group = groups[g];
                string baseFileName = splitMode == ArchiveSplitMode.SplitByTopFolder
                    ? string.Format(CultureInfo.InvariantCulture, "vrc_archive_{0}__{1}.zip", timestamp, PathUtils.SanitizeFileNameSegment(group.GroupName))
                    : string.Format(CultureInfo.InvariantCulture, "vrc_archive_{0}.zip", timestamp);

                string finalZipPath = GetUniqueFilePath(archiveDirectory, baseFileName);
                string tempZipPath = finalZipPath + ".tmp";

                try
                {
                    CreatedArchiveInfo created = WriteVerifyAndDeleteGroup(
                        projectRoot,
                        finalZipPath,
                        tempZipPath,
                        group,
                        splitMode,
                        compressionLevel,
                        deleteEmptyFolders,
                        sceneSummary,
                        pngOptions,
                        pngTranscoder,
                        result,
                        ref processedAssets,
                        totalAssets,
                        progressCallback);

                    if (created != null)
                    {
                        result.CreatedArchives.Add(created);
                    }
                }
                catch (Exception ex)
                {
                    SafeDeleteFile(tempZipPath);
                    result.Errors.Add(string.Format(CultureInfo.InvariantCulture, "Failed to archive group '{0}': {1}", group.GroupName, ex.Message));
                }
            }

            result.Success = result.Errors.Count == 0 && result.CreatedArchives.Count > 0;
            return result;
        }

        public static List<ArchiveInfoSummary> ListArchives(string archiveDirectory)
        {
            var summaries = new List<ArchiveInfoSummary>();
            if (string.IsNullOrWhiteSpace(archiveDirectory) || !Directory.Exists(archiveDirectory))
            {
                return summaries;
            }

            string[] zipFiles = Directory.GetFiles(archiveDirectory, "*.zip", SearchOption.TopDirectoryOnly);
            Array.Sort(zipFiles, StringComparer.OrdinalIgnoreCase);
            Array.Reverse(zipFiles); // Newest timestamp first

            for (int i = 0; i < zipFiles.Length; i++)
            {
                string zipPath = zipFiles[i];
                try
                {
                    ArchiveInfoSummary summary = ReadArchiveSummary(zipPath);
                    if (summary != null)
                    {
                        summaries.Add(summary);
                    }
                }
                catch
                {
                    // Skip unreadable/corrupted non-archive zip files
                }
            }

            return summaries;
        }

        public static ArchiveInfoSummary ReadArchiveSummary(string zipFullPath)
        {
            if (string.IsNullOrWhiteSpace(zipFullPath) || !File.Exists(zipFullPath))
            {
                return null;
            }

            var fileInfo = new FileInfo(zipFullPath);
            var summary = new ArchiveInfoSummary
            {
                ZipFullPath = zipFullPath,
                FileName = fileInfo.Name,
                ArchiveFileBytes = fileInfo.Length
            };

            using (var stream = new FileStream(zipFullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8))
            {
                ZipArchiveEntry manifestEntry = zip.GetEntry(ArchiveManifest.ManifestEntryPath);
                if (manifestEntry != null)
                {
                    using (var reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8))
                    {
                        string json = reader.ReadToEnd();
                        ArchiveManifest parsed = ArchiveManifest.FromJson(json);
                        if (parsed != null)
                        {
                            summary.Manifest = parsed;
                            summary.HasValidManifest = true;
                            return summary;
                        }
                    }
                }

                // Fallback: construct manifest directly from Assets/* entries inside ZIP
                var fallback = new ArchiveManifest
                {
                    ArchiveId = Path.GetFileNameWithoutExtension(zipFullPath),
                    CreatedAtUtc = fileInfo.LastWriteTimeUtc.ToString("o", CultureInfo.InvariantCulture),
                    SplitGroup = "Unknown"
                };

                var metaSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var assetEntries = new List<ZipArchiveEntry>();

                for (int i = 0; i < zip.Entries.Count; i++)
                {
                    ZipArchiveEntry entry = zip.Entries[i];
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    string normalized = PathUtils.NormalizeAssetPath(entry.FullName);
                    if (!PathUtils.IsSafeAssetsRelativePath(normalized))
                    {
                        continue;
                    }

                    if (normalized.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
                    {
                        metaSet.Add(normalized);
                    }
                    else
                    {
                        assetEntries.Add(entry);
                    }
                }

                for (int i = 0; i < assetEntries.Count; i++)
                {
                    ZipArchiveEntry entry = assetEntries[i];
                    string assetPath = PathUtils.NormalizeAssetPath(entry.FullName);
                    fallback.Entries.Add(new ArchiveEntryRecord
                    {
                        AssetPath = assetPath,
                        HasMeta = metaSet.Contains(assetPath + ".meta"),
                        OriginalBytes = entry.Length,
                        CompressedBytes = entry.CompressedLength
                    });
                }

                fallback.Entries.Sort((a, b) => string.Compare(a.AssetPath, b.AssetPath, StringComparison.OrdinalIgnoreCase));
                summary.Manifest = fallback;
                summary.HasValidManifest = false;
            }

            return summary;
        }

        public static RestorePreview PreviewRestore(
            string zipFullPath,
            string projectRoot,
            IEnumerable<string> selectedPathsOrFolders = null)
        {
            var preview = new RestorePreview();
            ArchiveInfoSummary summary = ReadArchiveSummary(zipFullPath);
            if (summary == null || summary.Manifest == null)
            {
                return preview;
            }

            List<ArchiveEntryRecord> targets = FilterRestoreTargets(summary.Manifest.Entries, selectedPathsOrFolders);
            for (int i = 0; i < targets.Count; i++)
            {
                ArchiveEntryRecord rec = targets[i];
                if (!PathUtils.IsSafeAssetsRelativePath(rec.AssetPath))
                {
                    continue;
                }

                preview.TargetAssetPaths.Add(rec.AssetPath);
                preview.TotalEstimatedBytes += rec.OriginalBytes;

                string destPath = PathUtils.ResolveSafeFullPath(projectRoot, rec.AssetPath);
                if (File.Exists(destPath))
                {
                    preview.ConflictingAssetPaths.Add(rec.AssetPath);
                }
            }

            return preview;
        }

        public static RestoreResult RestoreFromArchive(
            string zipFullPath,
            string projectRoot,
            IEnumerable<string> selectedPathsOrFolders,
            RestoreConflictPolicy conflictPolicy,
            bool deleteArchiveIfFullyRestored = false,
            Action<float, string> progressCallback = null,
            IPngTranscoder pngTranscoder = null)
        {
            var result = new RestoreResult();
            if (string.IsNullOrWhiteSpace(zipFullPath) || !File.Exists(zipFullPath))
            {
                result.Errors.Add("Archive file does not exist: " + zipFullPath);
                return result;
            }

            if (string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot))
            {
                result.Errors.Add("Project root does not exist: " + projectRoot);
                return result;
            }

            ArchiveInfoSummary summary = ReadArchiveSummary(zipFullPath);
            if (summary == null || summary.Manifest == null)
            {
                result.Errors.Add("Failed to read archive metadata: " + zipFullPath);
                return result;
            }

            List<ArchiveEntryRecord> targets = FilterRestoreTargets(summary.Manifest.Entries, selectedPathsOrFolders);
            if (targets.Count == 0)
            {
                result.Errors.Add("No matching entries found in archive to restore.");
                return result;
            }

            bool isFullRestore = selectedPathsOrFolders == null || targets.Count == summary.Manifest.Entries.Count;

            // Pre-check conflicts if AbortOnConflict
            for (int i = 0; i < targets.Count; i++)
            {
                string assetPath = targets[i].AssetPath;
                if (!PathUtils.IsSafeAssetsRelativePath(assetPath))
                {
                    result.Errors.Add("Rejected unsafe path in archive: " + assetPath);
                    return result;
                }

                string destFull = PathUtils.ResolveSafeFullPath(projectRoot, assetPath);
                if (File.Exists(destFull))
                {
                    result.ConflictingAssetPaths.Add(assetPath);
                }
            }

            if (conflictPolicy == RestoreConflictPolicy.AbortOnConflict && result.ConflictingAssetPaths.Count > 0)
            {
                result.Success = false;
                return result;
            }

            using (var stream = new FileStream(zipFullPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8))
            {
                // Build case-insensitive lookup table for entries
                var entryLookup = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < zip.Entries.Count; i++)
                {
                    ZipArchiveEntry entry = zip.Entries[i];
                    if (string.IsNullOrEmpty(entry.Name))
                    {
                        continue;
                    }

                    string norm = PathUtils.NormalizeAssetPath(entry.FullName);
                    if (!entryLookup.ContainsKey(norm))
                    {
                        entryLookup[norm] = entry;
                    }
                }

                var restoredFolderMetas = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 0; i < targets.Count; i++)
                {
                    ArchiveEntryRecord rec = targets[i];
                    string assetPath = rec.AssetPath;
                    progressCallback?.Invoke((float)i / Math.Max(1, targets.Count), assetPath);

                    string destAssetFull = PathUtils.ResolveSafeFullPath(projectRoot, assetPath);
                    bool exists = File.Exists(destAssetFull);
                    if (exists && conflictPolicy == RestoreConflictPolicy.SkipExisting)
                    {
                        result.SkippedAssetPaths.Add(assetPath);
                        continue;
                    }

                    ZipArchiveEntry rawAssetEntry = null;
                    ZipArchiveEntry rgbPayloadEntry = null;
                    ZipArchiveEntry alphaPayloadEntry = null;

                    if (rec.IsTranscoded)
                    {
                        if (pngTranscoder == null)
                        {
                            result.Errors.Add("Cannot restore transcoded PNG '" + assetPath + "': PNG transcoder is not available.");
                            continue;
                        }

                        if (string.IsNullOrEmpty(rec.PayloadEntryPath) ||
                            !entryLookup.TryGetValue(rec.PayloadEntryPath, out rgbPayloadEntry))
                        {
                            result.Errors.Add("Missing transcoded RGB payload entry in ZIP: " + rec.PayloadEntryPath);
                            continue;
                        }

                        if (!string.IsNullOrEmpty(rec.AlphaEntryPath) &&
                            !entryLookup.TryGetValue(rec.AlphaEntryPath, out alphaPayloadEntry))
                        {
                            result.Errors.Add("Missing transcoded Alpha payload entry in ZIP: " + rec.AlphaEntryPath);
                            continue;
                        }
                    }
                    else if (!entryLookup.TryGetValue(assetPath, out rawAssetEntry))
                    {
                        result.Errors.Add("Missing asset entry in ZIP: " + assetPath);
                        continue;
                    }

                    try
                    {
                        // Ensure ancestor directories and missing ancestor folder .meta files are restored
                        List<string> ancestors = PathUtils.GetAncestorFoldersWithinAssets(assetPath);
                        for (int a = ancestors.Count - 1; a >= 0; a--)
                        {
                            string ancestorRel = ancestors[a];
                            string ancestorFull = PathUtils.ResolveSafeFullPath(projectRoot, ancestorRel);
                            Directory.CreateDirectory(ancestorFull);

                            string folderMetaRel = ancestorRel + ".meta";
                            if (restoredFolderMetas.Add(folderMetaRel) &&
                                entryLookup.TryGetValue(folderMetaRel, out ZipArchiveEntry folderMetaEntry))
                            {
                                string folderMetaFull = PathUtils.ResolveSafeFullPath(projectRoot, folderMetaRel);
                                if (!File.Exists(folderMetaFull))
                                {
                                    ExtractEntryToFile(folderMetaEntry, folderMetaFull);
                                }
                            }
                        }

                        string parentDir = Path.GetDirectoryName(destAssetFull);
                        if (!string.IsNullOrEmpty(parentDir))
                        {
                            Directory.CreateDirectory(parentDir);
                        }

                        if (rec.IsTranscoded)
                        {
                            byte[] rgbBytes = ReadEntryBytes(rgbPayloadEntry);
                            byte[] alphaBytes = alphaPayloadEntry != null ? ReadEntryBytes(alphaPayloadEntry) : null;
                            byte[] decodedPng = pngTranscoder.DecodeToPng(rgbBytes, alphaBytes);
                            if (decodedPng == null || decodedPng.Length == 0)
                            {
                                throw new InvalidDataException("Decoded PNG output was empty.");
                            }
                            File.WriteAllBytes(destAssetFull, decodedPng);
                        }
                        else
                        {
                            ExtractEntryToFile(rawAssetEntry, destAssetFull);
                        }

                        string metaRel = assetPath + ".meta";
                        if (entryLookup.TryGetValue(metaRel, out ZipArchiveEntry metaEntry))
                        {
                            string destMetaFull = PathUtils.ResolveSafeFullPath(projectRoot, metaRel);
                            ExtractEntryToFile(metaEntry, destMetaFull);
                        }

                        result.RestoredAssetPaths.Add(assetPath);
                    }
                    catch (Exception ex)
                    {
                        result.Errors.Add(string.Format(CultureInfo.InvariantCulture, "Failed to restore '{0}': {1}", assetPath, ex.Message));
                    }
                }
            }

            progressCallback?.Invoke(1f, "Done");
            result.Success = result.Errors.Count == 0;

            if (result.Success &&
                deleteArchiveIfFullyRestored &&
                isFullRestore &&
                result.SkippedAssetPaths.Count == 0 &&
                result.RestoredAssetPaths.Count == summary.Manifest.Entries.Count)
            {
                if (SafeDeleteFile(zipFullPath))
                {
                    result.ArchiveDeleted = true;
                }
            }

            return result;
        }

        private static CreatedArchiveInfo WriteVerifyAndDeleteGroup(
            string projectRoot,
            string finalZipPath,
            string tempZipPath,
            ArchiveGroup group,
            ArchiveSplitMode splitMode,
            CompressionLevel compressionLevel,
            bool deleteEmptyFolders,
            string sceneSummary,
            PngArchiveOptions pngOptions,
            IPngTranscoder pngTranscoder,
            ArchiveBatchResult batchResult,
            ref int processedAssets,
            int totalAssets,
            Action<float, string> progressCallback)
        {
            var manifest = new ArchiveManifest
            {
                ArchiveId = Path.GetFileNameWithoutExtension(finalZipPath),
                CreatedAtUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture),
                SplitMode = splitMode.ToString(),
                SplitGroup = group.GroupName,
                SceneSummary = sceneSummary ?? string.Empty
            };

            var expectedEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var folderMetaCandidates = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var archivedFullFilesToDelete = new List<string>();
            var archivedRelativePaths = new List<string>();
            int transcodedPngCount = 0;
            int downscaledPngCount = 0;

            // Phase 1: Write temporary ZIP archive
            using (var stream = new FileStream(tempZipPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, false, Encoding.UTF8))
            {
                for (int i = 0; i < group.AssetPaths.Count; i++)
                {
                    string assetPath = group.AssetPaths[i];
                    processedAssets++;
                    progressCallback?.Invoke((float)processedAssets / Math.Max(1, totalAssets), assetPath);

                    string fullAssetPath = PathUtils.ResolveSafeFullPath(projectRoot, assetPath);
                    if (!File.Exists(fullAssetPath))
                    {
                        batchResult.Warnings.Add("File not found during archiving (skipped): " + assetPath);
                        continue;
                    }

                    var fileInfo = new FileInfo(fullAssetPath);
                    DateTime lastWriteUtc = fileInfo.LastWriteTimeUtc;
                    string metaRelPath = assetPath + ".meta";
                    string fullMetaPath = fullAssetPath + ".meta";
                    bool hasMeta = File.Exists(fullMetaPath);
                    string guid = hasMeta ? PathUtils.TryReadGuidFromMeta(fullMetaPath) : string.Empty;

                    var entryRecord = new ArchiveEntryRecord
                    {
                        AssetPath = assetPath,
                        HasMeta = hasMeta,
                        OriginalBytes = fileInfo.Length,
                        CompressedBytes = 0, // Populated during verification pass
                        Guid = guid,
                        StorageKind = ArchiveEntryRecord.StorageKindRaw
                    };

                    PngTranscodeResult transcodeResult = null;
                    bool isPng = assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
                    if (isPng && pngOptions != null && pngOptions.IsActive && pngTranscoder != null)
                    {
                        try
                        {
                            byte[] rawPngBytes = File.ReadAllBytes(fullAssetPath);
                            string metaText = hasMeta ? File.ReadAllText(fullMetaPath, Encoding.UTF8) : null;
                            transcodeResult = pngTranscoder.TryProcessPng(rawPngBytes, assetPath, metaText, pngOptions);
                        }
                        catch (Exception ex)
                        {
                            batchResult.Warnings.Add(string.Format(
                                CultureInfo.InvariantCulture,
                                "PNG optimization failed for '{0}', falling back to raw file: {1}",
                                assetPath,
                                ex.Message));
                            transcodeResult = null;
                        }
                    }

                    if (transcodeResult != null &&
                        transcodeResult.Applied &&
                        transcodeResult.IsTranscodedJpg &&
                        transcodeResult.PrimaryBytes != null &&
                        transcodeResult.PrimaryBytes.Length > 0)
                    {
                        string payloadPath = string.Format(CultureInfo.InvariantCulture, ".vrc-asset-compresser/payloads/{0:D6}_rgb.jpg", i);
                        WriteBytesEntry(zip, payloadPath, transcodeResult.PrimaryBytes, lastWriteUtc, compressionLevel);
                        expectedEntries.Add(payloadPath);

                        entryRecord.StorageKind = ArchiveEntryRecord.StorageKindTranscodedJpg;
                        entryRecord.PayloadEntryPath = payloadPath;
                        entryRecord.OriginalWidth = transcodeResult.OriginalWidth;
                        entryRecord.OriginalHeight = transcodeResult.OriginalHeight;
                        entryRecord.ArchivedWidth = transcodeResult.OutputWidth;
                        entryRecord.ArchivedHeight = transcodeResult.OutputHeight;

                        if (transcodeResult.AlphaPngBytes != null && transcodeResult.AlphaPngBytes.Length > 0)
                        {
                            string alphaPath = string.Format(CultureInfo.InvariantCulture, ".vrc-asset-compresser/payloads/{0:D6}_alpha.png", i);
                            WriteBytesEntry(zip, alphaPath, transcodeResult.AlphaPngBytes, lastWriteUtc, compressionLevel);
                            expectedEntries.Add(alphaPath);
                            entryRecord.AlphaEntryPath = alphaPath;
                        }

                        transcodedPngCount++;
                        if (transcodeResult.WasDownscaled)
                        {
                            downscaledPngCount++;
                        }
                    }
                    else if (transcodeResult != null &&
                             transcodeResult.Applied &&
                             !transcodeResult.IsTranscodedJpg &&
                             transcodeResult.PrimaryBytes != null &&
                             transcodeResult.PrimaryBytes.Length > 0)
                    {
                        WriteBytesEntry(zip, assetPath, transcodeResult.PrimaryBytes, lastWriteUtc, compressionLevel);
                        expectedEntries.Add(assetPath);

                        entryRecord.OriginalWidth = transcodeResult.OriginalWidth;
                        entryRecord.OriginalHeight = transcodeResult.OriginalHeight;
                        entryRecord.ArchivedWidth = transcodeResult.OutputWidth;
                        entryRecord.ArchivedHeight = transcodeResult.OutputHeight;

                        if (transcodeResult.WasDownscaled)
                        {
                            downscaledPngCount++;
                        }
                    }
                    else
                    {
                        // Store original file untouched
                        AddFileToZip(zip, fullAssetPath, assetPath, compressionLevel);
                        expectedEntries.Add(assetPath);
                    }

                    archivedFullFilesToDelete.Add(fullAssetPath);

                    // Add companion .meta file if present
                    if (hasMeta)
                    {
                        AddFileToZip(zip, fullMetaPath, metaRelPath, compressionLevel);
                        expectedEntries.Add(metaRelPath);
                        archivedFullFilesToDelete.Add(fullMetaPath);
                    }

                    // Collect ancestor folder .meta files so folder GUIDs are preserved if empty folders are deleted
                    List<string> ancestors = PathUtils.GetAncestorFoldersWithinAssets(assetPath);
                    for (int a = 0; a < ancestors.Count; a++)
                    {
                        string folderMetaRel = ancestors[a] + ".meta";
                        if (folderMetaCandidates.Add(folderMetaRel))
                        {
                            string folderMetaFull = PathUtils.ResolveSafeFullPath(projectRoot, folderMetaRel);
                            if (File.Exists(folderMetaFull))
                            {
                                AddFileToZip(zip, folderMetaFull, folderMetaRel, compressionLevel);
                                expectedEntries.Add(folderMetaRel);
                                manifest.FolderMetaPaths.Add(folderMetaRel);
                            }
                        }
                    }

                    manifest.Entries.Add(entryRecord);
                    archivedRelativePaths.Add(assetPath);
                }

                if (manifest.Entries.Count == 0)
                {
                    batchResult.Warnings.Add("No existing files remained in group: " + group.GroupName);
                }
                else
                {
                    // Write initial manifest
                    WriteTextEntry(zip, ArchiveManifest.ManifestEntryPath, manifest.ToJson(), compressionLevel);
                    expectedEntries.Add(ArchiveManifest.ManifestEntryPath);
                }
            }

            if (manifest.Entries.Count == 0)
            {
                SafeDeleteFile(tempZipPath);
                return null;
            }

            // Phase 2: Verify ZIP readability and all expected entries before touching originals
            var compressedSizes = VerifyZipIntegrity(tempZipPath, expectedEntries);

            // Update manifest compressed sizes in-place so UI can display per-entry compressed bytes accurately
            for (int i = 0; i < manifest.Entries.Count; i++)
            {
                ArchiveEntryRecord rec = manifest.Entries[i];
                if (rec.IsTranscoded)
                {
                    long payloadComp = 0;
                    if (!string.IsNullOrEmpty(rec.PayloadEntryPath) &&
                        compressedSizes.TryGetValue(rec.PayloadEntryPath, out long rgbComp))
                    {
                        payloadComp += rgbComp;
                    }
                    if (!string.IsNullOrEmpty(rec.AlphaEntryPath) &&
                        compressedSizes.TryGetValue(rec.AlphaEntryPath, out long alphaComp))
                    {
                        payloadComp += alphaComp;
                    }
                    rec.CompressedBytes = payloadComp;
                }
                else if (compressedSizes.TryGetValue(rec.AssetPath, out long compBytes))
                {
                    rec.CompressedBytes = compBytes;
                }
            }

            UpdateManifestInZip(tempZipPath, manifest, compressionLevel);

            // Re-verify manifest readability after update
            VerifyZipIntegrity(tempZipPath, expectedEntries);

            // Phase 3: Commit temporary ZIP to final path
            File.Move(tempZipPath, finalZipPath);

            // Phase 4: Delete archived originals (and companion .meta files)
            var candidateEmptyDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < archivedFullFilesToDelete.Count; i++)
            {
                string fileToDelete = archivedFullFilesToDelete[i];
                try
                {
                    if (File.Exists(fileToDelete))
                    {
                        string dir = Path.GetDirectoryName(fileToDelete);
                        if (!string.IsNullOrEmpty(dir))
                        {
                            candidateEmptyDirs.Add(dir);
                        }

                        File.Delete(fileToDelete);
                    }
                }
                catch (Exception ex)
                {
                    batchResult.Warnings.Add("Archived successfully, but failed to delete original file '" + fileToDelete + "': " + ex.Message);
                }
            }

            // Optional Phase 5: Remove empty folders bottom-up within Assets/
            if (deleteEmptyFolders)
            {
                CleanupEmptyDirectories(projectRoot, candidateEmptyDirs, batchResult.DeletedEmptyFolders);
            }

            var finalInfo = new FileInfo(finalZipPath);
            return new CreatedArchiveInfo
            {
                ZipFullPath = finalZipPath,
                SplitGroup = group.GroupName,
                AssetCount = manifest.Entries.Count,
                TranscodedPngCount = transcodedPngCount,
                DownscaledPngCount = downscaledPngCount,
                OriginalBytes = manifest.TotalOriginalBytes,
                ArchiveFileBytes = finalInfo.Length,
                ArchivedAssetPaths = archivedRelativePaths
            };
        }

        private static Dictionary<string, long> VerifyZipIntegrity(string zipPath, HashSet<string> expectedEntries)
        {
            var compressedSizes = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            var foundEntries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            using (var stream = new FileStream(zipPath, FileMode.Open, FileAccess.Read, FileShare.Read))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Read, false, Encoding.UTF8))
            {
                var buffer = new byte[8192];
                for (int i = 0; i < zip.Entries.Count; i++)
                {
                    ZipArchiveEntry entry = zip.Entries[i];
                    string normalized = PathUtils.NormalizeAssetPath(entry.FullName);
                    foundEntries.Add(normalized);
                    compressedSizes[normalized] = entry.CompressedLength;

                    // Stream through each entry to validate CRC/decompression integrity
                    using (Stream entryStream = entry.Open())
                    {
                        while (entryStream.Read(buffer, 0, buffer.Length) > 0)
                        {
                        }
                    }
                }
            }

            foreach (string expected in expectedEntries)
            {
                if (!foundEntries.Contains(expected))
                {
                    throw new IOException("ZIP verification failed: missing entry '" + expected + "'.");
                }
            }

            return compressedSizes;
        }

        private static void UpdateManifestInZip(string zipPath, ArchiveManifest manifest, CompressionLevel compressionLevel)
        {
            using (var stream = new FileStream(zipPath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Update, false, Encoding.UTF8))
            {
                ZipArchiveEntry existing = zip.GetEntry(ArchiveManifest.ManifestEntryPath);
                existing?.Delete();
                WriteTextEntry(zip, ArchiveManifest.ManifestEntryPath, manifest.ToJson(), compressionLevel);
            }
        }

        private static void CleanupEmptyDirectories(
            string projectRoot,
            HashSet<string> seedDirs,
            List<string> deletedFoldersLog)
        {
            string assetsRootFull = Path.GetFullPath(Path.Combine(projectRoot, "Assets"));
            var allDirs = new List<string>();
            var visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (string seed in seedDirs)
            {
                string current = Path.GetFullPath(seed);
                while (!string.IsNullOrEmpty(current) &&
                       !string.Equals(current, assetsRootFull, StringComparison.OrdinalIgnoreCase) &&
                       current.StartsWith(assetsRootFull + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                {
                    if (visited.Add(current))
                    {
                        allDirs.Add(current);
                    }
                    current = Path.GetDirectoryName(current);
                }
            }

            // Sort deepest directories first
            allDirs.Sort((a, b) => b.Length.CompareTo(a.Length));

            for (int i = 0; i < allDirs.Count; i++)
            {
                string dir = allDirs[i];
                if (!Directory.Exists(dir))
                {
                    continue;
                }

                try
                {
                    bool hasAnyEntries = false;
                    using (IEnumerator<string> enumerator = Directory.EnumerateFileSystemEntries(dir).GetEnumerator())
                    {
                        if (enumerator.MoveNext())
                        {
                            hasAnyEntries = true;
                        }
                    }

                    if (!hasAnyEntries)
                    {
                        Directory.Delete(dir, false);
                        string folderMeta = dir + ".meta";
                        if (File.Exists(folderMeta))
                        {
                            File.Delete(folderMeta);
                        }

                        string relative = dir.Substring(Path.GetFullPath(projectRoot).Length).TrimStart(Path.DirectorySeparatorChar, '/').Replace('\\', '/');
                        deletedFoldersLog.Add(relative);
                    }
                }
                catch
                {
                    // Non-fatal: leave directory in place if locked or non-empty
                }
            }
        }

        private static List<ArchiveEntryRecord> FilterRestoreTargets(
            List<ArchiveEntryRecord> allEntries,
            IEnumerable<string> selectedPathsOrFolders)
        {
            if (selectedPathsOrFolders == null)
            {
                return new List<ArchiveEntryRecord>(allEntries);
            }

            var selectedExact = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var selectedFolderPrefixes = new List<string>();

            foreach (string raw in selectedPathsOrFolders)
            {
                string norm = PathUtils.NormalizeAssetPath(raw);
                if (string.IsNullOrEmpty(norm))
                {
                    continue;
                }

                selectedExact.Add(norm);
                selectedFolderPrefixes.Add(norm + "/");
            }

            var matched = new List<ArchiveEntryRecord>();
            for (int i = 0; i < allEntries.Count; i++)
            {
                ArchiveEntryRecord entry = allEntries[i];
                if (selectedExact.Contains(entry.AssetPath))
                {
                    matched.Add(entry);
                    continue;
                }

                for (int p = 0; p < selectedFolderPrefixes.Count; p++)
                {
                    if (entry.AssetPath.StartsWith(selectedFolderPrefixes[p], StringComparison.OrdinalIgnoreCase))
                    {
                        matched.Add(entry);
                        break;
                    }
                }
            }

            return matched;
        }

        private static List<ArchiveGroup> BuildGroups(List<string> normalizedPaths, ArchiveSplitMode splitMode)
        {
            if (splitMode == ArchiveSplitMode.SingleArchive)
            {
                return new List<ArchiveGroup>
                {
                    new ArchiveGroup("All", normalizedPaths)
                };
            }

            var map = new Dictionary<string, ArchiveGroup>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < normalizedPaths.Count; i++)
            {
                string path = normalizedPaths[i];
                string topFolder = PathUtils.GetTopLevelAssetsFolder(path);
                if (!map.TryGetValue(topFolder, out ArchiveGroup group))
                {
                    group = new ArchiveGroup(topFolder, new List<string>());
                    map[topFolder] = group;
                }

                group.AssetPaths.Add(path);
            }

            var groups = new List<ArchiveGroup>(map.Values);
            groups.Sort((a, b) => string.Compare(a.GroupName, b.GroupName, StringComparison.OrdinalIgnoreCase));
            return groups;
        }

        private static void AddFileToZip(ZipArchive zip, string sourceFullPath, string entryRelativePath, CompressionLevel compressionLevel)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryRelativePath, compressionLevel);
            entry.LastWriteTime = new DateTimeOffset(File.GetLastWriteTimeUtc(sourceFullPath), TimeSpan.Zero);
            using (var sourceStream = new FileStream(sourceFullPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (Stream entryStream = entry.Open())
            {
                sourceStream.CopyTo(entryStream);
            }
        }

        private static void WriteTextEntry(ZipArchive zip, string entryPath, string text, CompressionLevel compressionLevel)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryPath, compressionLevel);
            byte[] bytes = Encoding.UTF8.GetBytes(text);
            using (Stream entryStream = entry.Open())
            {
                entryStream.Write(bytes, 0, bytes.Length);
            }
        }

        private static void WriteBytesEntry(
            ZipArchive zip,
            string entryPath,
            byte[] data,
            DateTime lastWriteUtc,
            CompressionLevel compressionLevel)
        {
            ZipArchiveEntry entry = zip.CreateEntry(entryPath, compressionLevel);
            if (lastWriteUtc.Year >= 1980 && lastWriteUtc.Year <= 2107)
            {
                entry.LastWriteTime = new DateTimeOffset(DateTime.SpecifyKind(lastWriteUtc, DateTimeKind.Utc), TimeSpan.Zero);
            }

            using (Stream entryStream = entry.Open())
            {
                entryStream.Write(data, 0, data.Length);
            }
        }

        private static void ExtractEntryToFile(ZipArchiveEntry entry, string destinationFullPath)
        {
            using (Stream entryStream = entry.Open())
            using (var fileStream = new FileStream(destinationFullPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                entryStream.CopyTo(fileStream);
            }
        }

        private static byte[] ReadEntryBytes(ZipArchiveEntry entry)
        {
            using (Stream entryStream = entry.Open())
            using (var ms = new MemoryStream())
            {
                entryStream.CopyTo(ms);
                return ms.ToArray();
            }
        }

        private static string GetUniqueFilePath(string directory, string fileName)
        {
            string candidate = Path.Combine(directory, fileName);
            if (!File.Exists(candidate))
            {
                return candidate;
            }

            string nameWithoutExt = Path.GetFileNameWithoutExtension(fileName);
            string ext = Path.GetExtension(fileName);
            int counter = 1;
            while (true)
            {
                string next = Path.Combine(directory, string.Format(CultureInfo.InvariantCulture, "{0}_{1}{2}", nameWithoutExt, counter, ext));
                if (!File.Exists(next))
                {
                    return next;
                }
                counter++;
            }
        }

        private static bool SafeDeleteFile(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                {
                    File.Delete(path);
                    return true;
                }
            }
            catch
            {
                // Ignore cleanup failure
            }

            return false;
        }

        private sealed class ArchiveGroup
        {
            public readonly string GroupName;
            public readonly List<string> AssetPaths;

            public ArchiveGroup(string groupName, List<string> assetPaths)
            {
                GroupName = groupName;
                AssetPaths = assetPaths;
            }
        }
    }
}
