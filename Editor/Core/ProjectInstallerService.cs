using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace VrcAssetCompresser.Core
{
    public static class ProjectInstallerService
    {
        public const string PackageId = "com.ryo-qwq.vrc-asset-compresser";
        public const string RootFolderMetaGuid = "89b68c23a819942e14d3402bf0ec521f";
        public const string CurrentToolVersion = "0.3.0";

        private static readonly Regex ArchiveManifestVersionRegex = new Regex(
            @"ToolVersion\s*=\s*""([^""]+)""",
            RegexOptions.Compiled);

        public static void InspectInstallation(string projectRoot, out ToolInstallKind kind, out string installedVersion)
        {
            kind = ToolInstallKind.NotInstalled;
            installedVersion = string.Empty;

            if (string.IsNullOrWhiteSpace(projectRoot) || !Directory.Exists(projectRoot))
            {
                return;
            }

            // 1. Check VPM/UPM manifests first so we never collide with a package installation
            string vpmManifestPath = Path.Combine(projectRoot, "Packages", "vpm-manifest.json");
            if (TryDetectPackageInManifest(vpmManifestPath, out string vpmVersion))
            {
                kind = ToolInstallKind.UpmOrVpmPackage;
                installedVersion = vpmVersion;
                return;
            }

            string upmManifestPath = Path.Combine(projectRoot, "Packages", "manifest.json");
            if (TryDetectPackageInManifest(upmManifestPath, out string upmVersion))
            {
                kind = ToolInstallKind.UpmOrVpmPackage;
                installedVersion = upmVersion;
                return;
            }

            // 2. Check Assets/VrcAssetCompresser installation
            string asmdefPath = Path.Combine(projectRoot, "Assets", "VrcAssetCompresser", "Editor", "VrcAssetCompresser.Editor.asmdef");
            if (File.Exists(asmdefPath))
            {
                kind = ToolInstallKind.AssetsFolder;
                string manifestCsPath = Path.Combine(projectRoot, "Assets", "VrcAssetCompresser", "Editor", "Core", "ArchiveManifest.cs");
                installedVersion = TryReadToolVersionFromSource(manifestCsPath);
                if (string.IsNullOrEmpty(installedVersion))
                {
                    installedVersion = "0.1.x";
                }
            }
        }

        public static bool InstallOrUpdate(string sourceToolRoot, string targetProjectRoot, out string statusMessage)
        {
            statusMessage = string.Empty;

            if (string.IsNullOrWhiteSpace(sourceToolRoot) || !Directory.Exists(sourceToolRoot))
            {
                statusMessage = "Source tool directory not found: " + sourceToolRoot;
                return false;
            }

            string sourceEditorDir = Path.Combine(sourceToolRoot, "Editor");
            string sourceAsmdef = Path.Combine(sourceEditorDir, "VrcAssetCompresser.Editor.asmdef");
            if (!File.Exists(sourceAsmdef))
            {
                statusMessage = "Source Editor/VrcAssetCompresser.Editor.asmdef not found in: " + sourceToolRoot;
                return false;
            }

            if (!ProjectDiscoveryService.IsUnityProjectDirectory(targetProjectRoot))
            {
                statusMessage = "Invalid Unity project directory: " + targetProjectRoot;
                return false;
            }

            string editorVersion = ProjectDiscoveryService.ReadProjectUnityVersion(targetProjectRoot);
            if (!ProjectDiscoveryService.IsUnity2022_3OrNewer(editorVersion))
            {
                statusMessage = "Incompatible Unity version (" + (string.IsNullOrEmpty(editorVersion) ? "unknown" : editorVersion) + ")";
                return false;
            }

            InspectInstallation(targetProjectRoot, out ToolInstallKind existingKind, out string existingVer);
            if (existingKind == ToolInstallKind.UpmOrVpmPackage)
            {
                statusMessage = string.IsNullOrEmpty(existingVer)
                    ? "UPM/VPM 経由で導入済み"
                    : "UPM/VPM 経由で導入済み (" + existingVer + ")";
                return true;
            }

            string destToolRoot = Path.Combine(targetProjectRoot, "Assets", "VrcAssetCompresser");
            string normSrc = NormalizeDirForCompare(sourceToolRoot);
            string normDst = NormalizeDirForCompare(destToolRoot);
            if (string.Equals(normSrc, normDst, StringComparison.OrdinalIgnoreCase))
            {
                statusMessage = "v" + CurrentToolVersion + " (現在開いている元プロジェクト)";
                return true;
            }

            try
            {
                Directory.CreateDirectory(destToolRoot);

                // Ensure Assets/VrcAssetCompresser.meta exists
                string destRootMeta = destToolRoot + ".meta";
                string srcRootMeta = normSrc + ".meta";
                if (File.Exists(srcRootMeta))
                {
                    File.Copy(srcRootMeta, destRootMeta, true);
                }
                else if (!File.Exists(destRootMeta))
                {
                    File.WriteAllText(destRootMeta, BuildFolderMeta(RootFolderMetaGuid), new UTF8Encoding(false));
                }

                // Copy Editor/ tree and track expected relative paths so obsolete scripts from older versions are removed cleanly
                string destEditorDir = Path.Combine(destToolRoot, "Editor");
                var expectedRelativeFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                CopyEditorTree(sourceEditorDir, destEditorDir, "", expectedRelativeFiles);

                // Copy Editor.meta if present, or write deterministic folder meta
                string srcEditorMeta = Path.Combine(sourceToolRoot, "Editor.meta");
                string destEditorMeta = Path.Combine(destToolRoot, "Editor.meta");
                if (File.Exists(srcEditorMeta))
                {
                    File.Copy(srcEditorMeta, destEditorMeta, true);
                }
                else if (!File.Exists(destEditorMeta))
                {
                    File.WriteAllText(destEditorMeta, BuildFolderMeta("05afd3b34a1fc6a8eb337023cf2210b8"), new UTF8Encoding(false));
                }

                // Cleanup stale files inside destEditorDir that no longer exist in sourceEditorDir
                RemoveStaleFiles(destEditorDir, "", expectedRelativeFiles);

                // Copy README.md and LICENSE (+ .meta if present)
                CopyOptionalRootFile(sourceToolRoot, destToolRoot, "README.md");
                CopyOptionalRootFile(sourceToolRoot, destToolRoot, "LICENSE");

                statusMessage = "v" + CurrentToolVersion + " 導入・更新完了";
                return true;
            }
            catch (Exception ex)
            {
                statusMessage = "導入失敗: " + ex.Message;
                return false;
            }
        }

        private static void CopyEditorTree(
            string srcDir,
            string dstDir,
            string relPrefix,
            HashSet<string> expectedRelativeFiles)
        {
            Directory.CreateDirectory(dstDir);

            string[] files = Directory.GetFiles(srcDir);
            for (int i = 0; i < files.Length; i++)
            {
                string srcFile = files[i];
                string fileName = Path.GetFileName(srcFile);
                if (string.IsNullOrEmpty(fileName) || fileName.StartsWith(".", StringComparison.Ordinal))
                {
                    continue;
                }

                string relPath = string.IsNullOrEmpty(relPrefix) ? fileName : relPrefix + "/" + fileName;
                string dstFile = Path.Combine(dstDir, fileName);
                File.Copy(srcFile, dstFile, true);
                expectedRelativeFiles.Add(relPath);
            }

            string[] subDirs = Directory.GetDirectories(srcDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                string subDir = subDirs[i];
                string dirName = Path.GetFileName(subDir);
                if (string.IsNullOrEmpty(dirName) ||
                    dirName.StartsWith(".", StringComparison.Ordinal) ||
                    dirName.EndsWith("~", StringComparison.Ordinal))
                {
                    continue;
                }

                string nextRelPrefix = string.IsNullOrEmpty(relPrefix) ? dirName : relPrefix + "/" + dirName;
                string nextDstDir = Path.Combine(dstDir, dirName);

                // If folder .meta exists in source, it was already copied above if placed at parent level,
                // and its relative path is tracked by expectedRelativeFiles.
                CopyEditorTree(subDir, nextDstDir, nextRelPrefix, expectedRelativeFiles);
            }
        }

        private static void RemoveStaleFiles(string dstDir, string relPrefix, HashSet<string> expectedRelativeFiles)
        {
            if (!Directory.Exists(dstDir))
            {
                return;
            }

            string[] files = Directory.GetFiles(dstDir);
            for (int i = 0; i < files.Length; i++)
            {
                string file = files[i];
                string fileName = Path.GetFileName(file);
                string relPath = string.IsNullOrEmpty(relPrefix) ? fileName : relPrefix + "/" + fileName;
                if (!expectedRelativeFiles.Contains(relPath))
                {
                    try
                    {
                        File.Delete(file);
                    }
                    catch
                    {
                        // Ignore deletion failure
                    }
                }
            }

            string[] subDirs = Directory.GetDirectories(dstDir);
            for (int i = 0; i < subDirs.Length; i++)
            {
                string subDir = subDirs[i];
                string dirName = Path.GetFileName(subDir);
                string nextRelPrefix = string.IsNullOrEmpty(relPrefix) ? dirName : relPrefix + "/" + dirName;
                RemoveStaleFiles(subDir, nextRelPrefix, expectedRelativeFiles);

                try
                {
                    if (Directory.GetFileSystemEntries(subDir).Length == 0)
                    {
                        Directory.Delete(subDir, false);
                    }
                }
                catch
                {
                    // Ignore
                }
            }
        }

        private static void CopyOptionalRootFile(string srcRoot, string dstRoot, string fileName)
        {
            string srcFile = Path.Combine(srcRoot, fileName);
            if (!File.Exists(srcFile))
            {
                return;
            }

            File.Copy(srcFile, Path.Combine(dstRoot, fileName), true);
            string srcMeta = srcFile + ".meta";
            if (File.Exists(srcMeta))
            {
                File.Copy(srcMeta, Path.Combine(dstRoot, fileName + ".meta"), true);
            }
        }

        private static bool TryDetectPackageInManifest(string manifestPath, out string version)
        {
            version = string.Empty;
            if (!File.Exists(manifestPath))
            {
                return false;
            }

            try
            {
                string json = File.ReadAllText(manifestPath, Encoding.UTF8);
                if (json.IndexOf(PackageId, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    return false;
                }

                if (SimpleJson.Parse(json) is Dictionary<string, object> root)
                {
                    if (root.TryGetValue("locked", out object lockedObj) &&
                        lockedObj is Dictionary<string, object> lockedDict &&
                        lockedDict.TryGetValue(PackageId, out object pkgObj) &&
                        pkgObj is Dictionary<string, object> pkgDict)
                    {
                        version = SimpleJson.GetString(pkgDict, "version");
                        return true;
                    }

                    if (root.TryGetValue("dependencies", out object depsObj) &&
                        depsObj is Dictionary<string, object> depsDict &&
                        depsDict.TryGetValue(PackageId, out object depVal))
                    {
                        if (depVal is Dictionary<string, object> depDict)
                        {
                            version = SimpleJson.GetString(depDict, "version");
                        }
                        else if (depVal is string s)
                        {
                            version = s;
                        }
                        return true;
                    }
                }

                return true;
            }
            catch
            {
                return false;
            }
        }

        private static string TryReadToolVersionFromSource(string archiveManifestCsPath)
        {
            if (!File.Exists(archiveManifestCsPath))
            {
                return string.Empty;
            }

            try
            {
                string text = File.ReadAllText(archiveManifestCsPath, Encoding.UTF8);
                Match m = ArchiveManifestVersionRegex.Match(text);
                return m.Success ? m.Groups[1].Value.Trim() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static string BuildFolderMeta(string guid)
        {
            return "fileFormatVersion: 2\n"
                   + "guid: " + guid + "\n"
                   + "folderAsset: yes\n"
                   + "DefaultImporter:\n"
                   + "  externalObjects: {}\n"
                   + "  userData: \n"
                   + "  assetBundleName: \n"
                   + "  assetBundleVariant: \n";
        }

        private static string NormalizeDirForCompare(string path)
        {
            return Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
    }
}
