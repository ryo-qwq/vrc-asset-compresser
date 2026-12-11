using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.Tests
{
    internal static class Program
    {
        private static int _passed;
        private static int _failed;

        public static int Main()
        {
            RunTest("SafetyRules_ProtectsVrcUploadCriticalFilesAndFolders", TestSafetyRules);
            RunTest("SingleArchive_CompressVerifyDeleteAndFullOneClickRestore", TestSingleArchiveAndFullRestore);
            RunTest("SplitByTopFolder_CreatesIndependentZipsPerFolder", TestSplitByTopFolder);
            RunTest("PartialRestore_SingleFileAndFolderSubsetWithMeta", TestPartialRestore);
            RunTest("ConflictPolicies_SkipOverwriteAndAbort", TestConflictPolicies);
            RunTest("DeleteArchiveAfterFullRestore_OnlyDeletesOnFullSuccess", TestDeleteArchiveAfterFullRestore);
            RunTest("ZipSlipProtection_RejectsTraversalEntries", TestZipSlipProtection);
            RunTest("ConfigAndSimpleJson_UnicodeAndRoundTrip", TestConfigAndSimpleJson);
            RunTest("FallbackSummary_ReadsArchiveWithoutManifest", TestFallbackWithoutManifest);
            RunTest("FolderTreeView_BuildAndTriStateLogic", TestFolderTreeView);

            Console.WriteLine();
            Console.WriteLine("========================================");
            Console.WriteLine("Tests Passed: " + _passed + ", Failed: " + _failed);
            Console.WriteLine("========================================");
            return _failed == 0 ? 0 : 1;
        }

        private static void RunTest(string name, Action test)
        {
            try
            {
                test();
                _passed++;
                Console.WriteLine("[PASS] " + name);
            }
            catch (Exception ex)
            {
                _failed++;
                Console.Error.WriteLine("[FAIL] " + name + " -> " + ex.Message);
                Console.Error.WriteLine(ex.StackTrace);
            }
        }

        private static void Assert(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception("Assertion failed: " + message);
            }
        }

        private static string CreateTempWorkspace()
        {
            string dir = Path.Combine(Path.GetTempPath(), "vrc_compresser_test_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(dir, "Assets"));
            return dir;
        }

        private static void WriteAssetWithMeta(string projectRoot, string assetRelativePath, byte[] content, string guid)
        {
            string full = PathUtils.ResolveSafeFullPath(projectRoot, assetRelativePath);
            Directory.CreateDirectory(Path.GetDirectoryName(full));
            File.WriteAllBytes(full, content);

            string metaContent = "fileFormatVersion: 2\nguid: " + guid + "\nDefaultImporter:\n  userData: \n";
            File.WriteAllText(full + ".meta", metaContent, new UTF8Encoding(false));

            // Also ensure ancestor folder .meta files exist
            List<string> ancestors = PathUtils.GetAncestorFoldersWithinAssets(assetRelativePath);
            for (int i = 0; i < ancestors.Count; i++)
            {
                string folderFull = PathUtils.ResolveSafeFullPath(projectRoot, ancestors[i]);
                string folderMeta = folderFull + ".meta";
                if (!File.Exists(folderMeta))
                {
                    string folderGuid = ("f" + ancestors[i].GetHashCode().ToString("x8")).PadRight(32, '0').Substring(0, 32);
                    File.WriteAllText(folderMeta, "fileFormatVersion: 2\nguid: " + folderGuid + "\nfolderAsset: yes\n", new UTF8Encoding(false));
                }
            }
        }

        private static void TestSafetyRules()
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Assets/MyAvatar/Textures/Body.png",
                "Assets/MyAvatar/Mesh/Avatar.fbx"
            };
            var config = new CompresserConfig
            {
                ProtectAllSceneFiles = true,
                MinFileSizeBytes = 100,
                ExcludedFolders = new List<string> { "Assets/KeepMe" },
                ExcludedExtensions = new List<string> { ".unitypackage" }
            };

            // Used assets must be protected
            Assert(AssetSafetyRules.Evaluate("Assets/MyAvatar/Textures/Body.png", 5000, used, config).Reason == ProtectionReason.UsedByHierarchyOrDependency, "Used texture must be protected");

            // Scripts, shaders, assemblies, VRCSDK UI must be protected
            Assert(AssetSafetyRules.Evaluate("Assets/Tools/Helper.cs", 5000, used, config).Reason == ProtectionReason.BuildCriticalExtension, ".cs protected");
            Assert(AssetSafetyRules.Evaluate("Assets/lilToon/Shader/lilToon.shader", 5000, used, config).Reason == ProtectionReason.BuildCriticalExtension, ".shader protected");
            Assert(AssetSafetyRules.Evaluate("Assets/lilToon/Shader/Includes/lil_common.hlsl", 5000, used, config).Reason == ProtectionReason.BuildCriticalExtension, ".hlsl protected");
            Assert(AssetSafetyRules.Evaluate("Assets/MyLib/Lib.dll", 5000, used, config).Reason == ProtectionReason.BuildCriticalExtension, ".dll protected");
            Assert(AssetSafetyRules.Evaluate("Assets/MyLib/My.asmdef", 5000, used, config).Reason == ProtectionReason.BuildCriticalExtension, ".asmdef protected");
            Assert(AssetSafetyRules.Evaluate("Assets/UI/Panel.uxml", 5000, used, config).Reason == ProtectionReason.BuildCriticalExtension, ".uxml protected");
            Assert(AssetSafetyRules.Evaluate("Assets/SomePack/package.json", 5000, used, config).Reason == ProtectionReason.BuildCriticalFileName, "package.json protected");

            // Critical folders must be protected at any nesting depth
            Assert(AssetSafetyRules.Evaluate("Assets/SomeTool/Editor/Icons/icon.png", 5000, used, config).Reason == ProtectionReason.BuildCriticalFolder, "Editor/ protected");
            Assert(AssetSafetyRules.Evaluate("Assets/Avatar/Resources/DynamicTex.png", 5000, used, config).Reason == ProtectionReason.BuildCriticalFolder, "Resources/ protected");
            Assert(AssetSafetyRules.Evaluate("Assets/Plugins/Native/foo.png", 5000, used, config).Reason == ProtectionReason.BuildCriticalFolder, "Plugins/ protected");
            Assert(AssetSafetyRules.Evaluate("Assets/VrcAssetCompresser/Data/test.png", 5000, used, config).Reason == ProtectionReason.BuildCriticalFolder, "Self tool folder protected");

            // Scene files protected by default
            Assert(AssetSafetyRules.Evaluate("Assets/Scenes/Backup.unity", 5000, used, config).Reason == ProtectionReason.SceneFileProtected, ".unity protected");
            config.ProtectAllSceneFiles = false;
            Assert(!AssetSafetyRules.Evaluate("Assets/Scenes/Backup.unity", 5000, used, config).IsProtected, ".unity allowed when setting disabled");
            config.ProtectAllSceneFiles = true;

            // User exclusions & size filter
            Assert(AssetSafetyRules.Evaluate("Assets/KeepMe/Sub/Unused.psd", 5000, used, config).Reason == ProtectionReason.UserExcludedFolder, "User folder excluded");
            Assert(AssetSafetyRules.Evaluate("Assets/Downloads/Outfit.unitypackage", 5000, used, config).Reason == ProtectionReason.UserExcludedExtension, "User ext excluded");
            Assert(AssetSafetyRules.Evaluate("Assets/Unused/Tiny.png", 50, used, config).Reason == ProtectionReason.BelowMinimumFileSize, "Min size enforced");

            // Unused heavy files should be allowed
            Assert(!AssetSafetyRules.Evaluate("Assets/衣装パック/未使用テクスチャ.psd", 1024 * 1024, used, config).IsProtected, "Japanese unused PSD allowed");
            Assert(!AssetSafetyRules.Evaluate("Assets/OldAvatar/Unused Model.fbx", 2048, used, config).IsProtected, "Unused FBX with space allowed");
        }

        private static void TestSingleArchiveAndFullRestore()
        {
            string root = CreateTempWorkspace();
            try
            {
                byte[] psdBytes = Encoding.UTF8.GetBytes(new string('A', 20000));
                byte[] wavBytes = Encoding.UTF8.GetBytes(new string('B', 15000));
                string guid1 = "11111111111111111111111111111111";
                string guid2 = "22222222222222222222222222222222";

                WriteAssetWithMeta(root, "Assets/衣装A/Sub/Unused.psd", psdBytes, guid1);
                WriteAssetWithMeta(root, "Assets/Audio/UnusedVoice.wav", wavBytes, guid2);
                string folderMetaBefore = File.ReadAllText(Path.Combine(root, "Assets", "衣装A", "Sub") + ".meta");

                string archiveDir = ArchiveService.ResolveArchiveDirectory(root, "ArchivedAssets");
                ArchiveBatchResult batch = ArchiveService.CreateArchives(
                    root,
                    archiveDir,
                    new[] { "Assets/衣装A/Sub/Unused.psd", "Assets/Audio/UnusedVoice.wav" },
                    ArchiveSplitMode.SingleArchive,
                    CompressionLevel.Optimal,
                    deleteEmptyFolders: true,
                    sceneSummary: "MainAvatarScene");

                Assert(batch.Success, "Single archive batch should succeed");
                Assert(batch.CreatedArchives.Count == 1, "Should create 1 ZIP archive");
                Assert(batch.TotalArchivedAssets == 2, "Should archive 2 assets");
                Assert(batch.TotalArchiveBytes < batch.TotalOriginalBytes, "ZIP should compress repetitive data significantly");

                // Originals and empty folders must be deleted
                Assert(!File.Exists(Path.Combine(root, "Assets", "衣装A", "Sub", "Unused.psd")), "Original PSD deleted");
                Assert(!File.Exists(Path.Combine(root, "Assets", "衣装A", "Sub", "Unused.psd.meta")), "Original PSD meta deleted");
                Assert(!Directory.Exists(Path.Combine(root, "Assets", "衣装A", "Sub")), "Empty folder deleted");
                Assert(!Directory.Exists(Path.Combine(root, "Assets", "衣装A")), "Parent empty folder deleted");

                // Verify ZIP does not pollute Assets/ on manual extract (only Assets/* and .vrc-asset-compresser/manifest.json)
                string zipPath = batch.CreatedArchives[0].ZipFullPath;
                using (var fs = new FileStream(zipPath, FileMode.Open, FileAccess.Read))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Read, false, Encoding.UTF8))
                {
                    foreach (ZipArchiveEntry entry in zip.Entries)
                    {
                        bool valid = entry.FullName.StartsWith("Assets/", StringComparison.Ordinal) ||
                                     entry.FullName == ArchiveManifest.ManifestEntryPath;
                        Assert(valid, "Unexpected ZIP entry path: " + entry.FullName);
                    }
                }

                // ListArchives & One-click full restore
                List<ArchiveInfoSummary> archives = ArchiveService.ListArchives(archiveDir);
                Assert(archives.Count == 1 && archives[0].HasValidManifest, "ListArchives should read valid manifest");
                Assert(archives[0].Manifest.Entries.Count == 2, "Manifest should have 2 entries");

                RestoreResult restored = ArchiveService.RestoreFromArchive(
                    zipPath,
                    root,
                    selectedPathsOrFolders: null,
                    conflictPolicy: RestoreConflictPolicy.AbortOnConflict,
                    deleteArchiveIfFullyRestored: false);

                Assert(restored.Success, "Full restore should succeed");
                Assert(restored.RestoredAssetPaths.Count == 2, "Should restore both assets");
                Assert(File.Exists(zipPath), "Archive should remain when deleteArchiveIfFullyRestored is false");

                byte[] restoredPsd = File.ReadAllBytes(Path.Combine(root, "Assets", "衣装A", "Sub", "Unused.psd"));
                Assert(restoredPsd.Length == psdBytes.Length, "Restored PSD byte length matches");
                Assert(PathUtils.TryReadGuidFromMeta(Path.Combine(root, "Assets", "衣装A", "Sub", "Unused.psd.meta")) == guid1, "Restored PSD GUID matches");
                Assert(PathUtils.TryReadGuidFromMeta(Path.Combine(root, "Assets", "Audio", "UnusedVoice.wav.meta")) == guid2, "Restored WAV GUID matches");
                Assert(File.ReadAllText(Path.Combine(root, "Assets", "衣装A", "Sub") + ".meta") == folderMetaBefore, "Folder .meta GUID restored identically");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestSplitByTopFolder()
        {
            string root = CreateTempWorkspace();
            try
            {
                WriteAssetWithMeta(root, "Assets/AvatarA/Unused1.fbx", Encoding.UTF8.GetBytes("FBX_DATA_1"), "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa");
                WriteAssetWithMeta(root, "Assets/AvatarA/Sub/Unused2.psd", Encoding.UTF8.GetBytes("PSD_DATA_2"), "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb");
                WriteAssetWithMeta(root, "Assets/OutfitB/Tex.tga", Encoding.UTF8.GetBytes("TGA_DATA_3"), "cccccccccccccccccccccccccccccccc");
                WriteAssetWithMeta(root, "Assets/LooseFile.png", Encoding.UTF8.GetBytes("PNG_DATA_4"), "dddddddddddddddddddddddddddddddd");

                string archiveDir = ArchiveService.ResolveArchiveDirectory(root, "ArchivedAssets");
                ArchiveBatchResult batch = ArchiveService.CreateArchives(
                    root,
                    archiveDir,
                    new[]
                    {
                        "Assets/AvatarA/Unused1.fbx",
                        "Assets/AvatarA/Sub/Unused2.psd",
                        "Assets/OutfitB/Tex.tga",
                        "Assets/LooseFile.png"
                    },
                    ArchiveSplitMode.SplitByTopFolder,
                    CompressionLevel.Fastest,
                    deleteEmptyFolders: true,
                    sceneSummary: "TestScene");

                Assert(batch.Success, "Split archive batch should succeed");
                Assert(batch.CreatedArchives.Count == 3, "Should create 3 ZIPs (_Root, AvatarA, OutfitB)");

                List<ArchiveInfoSummary> listed = ArchiveService.ListArchives(archiveDir);
                Assert(listed.Count == 3, "ListArchives should find all 3 split ZIPs");

                // Restore just OutfitB ZIP in one click
                ArchiveInfoSummary outfitZip = listed.Find(a => a.Manifest.SplitGroup == "OutfitB");
                Assert(outfitZip != null, "OutfitB split archive should exist");
                RestoreResult res = ArchiveService.RestoreFromArchive(outfitZip.ZipFullPath, root, null, RestoreConflictPolicy.AbortOnConflict);
                Assert(res.Success && res.RestoredAssetPaths.Count == 1, "OutfitB restore should restore 1 file");
                Assert(File.Exists(Path.Combine(root, "Assets", "OutfitB", "Tex.tga")), "OutfitB file restored");
                Assert(!File.Exists(Path.Combine(root, "Assets", "AvatarA", "Unused1.fbx")), "AvatarA remains archived");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestPartialRestore()
        {
            string root = CreateTempWorkspace();
            try
            {
                WriteAssetWithMeta(root, "Assets/Pack/Hair/HairA.fbx", Encoding.UTF8.GetBytes("HAIR_A"), "10000000000000000000000000000001");
                WriteAssetWithMeta(root, "Assets/Pack/Hair/HairB.fbx", Encoding.UTF8.GetBytes("HAIR_B"), "10000000000000000000000000000002");
                WriteAssetWithMeta(root, "Assets/Pack/Shoes/Boots.fbx", Encoding.UTF8.GetBytes("BOOTS"), "10000000000000000000000000000003");

                string archiveDir = ArchiveService.ResolveArchiveDirectory(root, "ArchivedAssets");
                ArchiveBatchResult batch = ArchiveService.CreateArchives(
                    root,
                    archiveDir,
                    new[] { "Assets/Pack/Hair/HairA.fbx", "Assets/Pack/Hair/HairB.fbx", "Assets/Pack/Shoes/Boots.fbx" },
                    ArchiveSplitMode.SingleArchive,
                    CompressionLevel.Optimal,
                    deleteEmptyFolders: true,
                    sceneSummary: "PartialScene");

                string zipPath = batch.CreatedArchives[0].ZipFullPath;

                // Partial restore by folder prefix
                RestoreResult folderRestore = ArchiveService.RestoreFromArchive(
                    zipPath,
                    root,
                    new[] { "Assets/Pack/Hair" },
                    RestoreConflictPolicy.AbortOnConflict);

                Assert(folderRestore.Success && folderRestore.RestoredAssetPaths.Count == 2, "Folder partial restore should restore 2 Hair files");
                Assert(File.Exists(Path.Combine(root, "Assets", "Pack", "Hair", "HairA.fbx")), "HairA restored");
                Assert(File.Exists(Path.Combine(root, "Assets", "Pack", "Hair", "HairB.fbx")), "HairB restored");
                Assert(!File.Exists(Path.Combine(root, "Assets", "Pack", "Shoes", "Boots.fbx")), "Shoes should remain archived");

                // Partial restore single remaining file
                RestoreResult singleRestore = ArchiveService.RestoreFromArchive(
                    zipPath,
                    root,
                    new[] { "Assets/Pack/Shoes/Boots.fbx" },
                    RestoreConflictPolicy.AbortOnConflict);

                Assert(singleRestore.Success && singleRestore.RestoredAssetPaths.Count == 1, "Single file partial restore should succeed");
                Assert(File.Exists(Path.Combine(root, "Assets", "Pack", "Shoes", "Boots.fbx")), "Boots restored");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestConflictPolicies()
        {
            string root = CreateTempWorkspace();
            try
            {
                WriteAssetWithMeta(root, "Assets/Test/Item.png", Encoding.UTF8.GetBytes("OLD_VERSION"), "99999999999999999999999999999999");

                string archiveDir = ArchiveService.ResolveArchiveDirectory(root, "ArchivedAssets");
                ArchiveBatchResult batch = ArchiveService.CreateArchives(
                    root,
                    archiveDir,
                    new[] { "Assets/Test/Item.png" },
                    ArchiveSplitMode.SingleArchive,
                    CompressionLevel.Optimal,
                    deleteEmptyFolders: false,
                    sceneSummary: "ConflictScene");
                string zipPath = batch.CreatedArchives[0].ZipFullPath;

                // Create a newer conflicting file at the same path
                WriteAssetWithMeta(root, "Assets/Test/Item.png", Encoding.UTF8.GetBytes("NEW_VERSION"), "88888888888888888888888888888888");

                // Preview detects conflict
                RestorePreview preview = ArchiveService.PreviewRestore(zipPath, root);
                Assert(preview.ConflictingAssetPaths.Count == 1, "Preview should detect 1 conflict");

                // AbortOnConflict aborts without modifying file
                RestoreResult abortRes = ArchiveService.RestoreFromArchive(zipPath, root, null, RestoreConflictPolicy.AbortOnConflict);
                Assert(!abortRes.Success && abortRes.ConflictingAssetPaths.Count == 1, "AbortOnConflict should fail cleanly");
                Assert(File.ReadAllText(Path.Combine(root, "Assets", "Test", "Item.png")) == "NEW_VERSION", "File untouched on abort");

                // SkipExisting skips conflicting file
                RestoreResult skipRes = ArchiveService.RestoreFromArchive(zipPath, root, null, RestoreConflictPolicy.SkipExisting);
                Assert(skipRes.Success && skipRes.SkippedAssetPaths.Count == 1 && skipRes.RestoredAssetPaths.Count == 0, "SkipExisting should skip conflict");
                Assert(File.ReadAllText(Path.Combine(root, "Assets", "Test", "Item.png")) == "NEW_VERSION", "File untouched on skip");

                // OverwriteExisting restores archived file and GUID
                RestoreResult overwriteRes = ArchiveService.RestoreFromArchive(zipPath, root, null, RestoreConflictPolicy.OverwriteExisting);
                Assert(overwriteRes.Success && overwriteRes.RestoredAssetPaths.Count == 1, "OverwriteExisting should restore");
                Assert(File.ReadAllText(Path.Combine(root, "Assets", "Test", "Item.png")) == "OLD_VERSION", "File overwritten with archived version");
                Assert(PathUtils.TryReadGuidFromMeta(Path.Combine(root, "Assets", "Test", "Item.png.meta")) == "99999999999999999999999999999999", "GUID overwritten with archived GUID");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestDeleteArchiveAfterFullRestore()
        {
            string root = CreateTempWorkspace();
            try
            {
                WriteAssetWithMeta(root, "Assets/A/One.png", Encoding.UTF8.GetBytes("1"), "11111111111111111111111111111112");
                WriteAssetWithMeta(root, "Assets/A/Two.png", Encoding.UTF8.GetBytes("2"), "11111111111111111111111111111113");

                string archiveDir = ArchiveService.ResolveArchiveDirectory(root, "ArchivedAssets");
                ArchiveBatchResult batch = ArchiveService.CreateArchives(
                    root, archiveDir, new[] { "Assets/A/One.png", "Assets/A/Two.png" },
                    ArchiveSplitMode.SingleArchive, CompressionLevel.Optimal, true, "Scene");
                string zipPath = batch.CreatedArchives[0].ZipFullPath;

                // Partial restore must NOT delete the ZIP even if flag is true
                RestoreResult partial = ArchiveService.RestoreFromArchive(
                    zipPath, root, new[] { "Assets/A/One.png" }, RestoreConflictPolicy.OverwriteExisting, deleteArchiveIfFullyRestored: true);
                Assert(partial.Success && !partial.ArchiveDeleted && File.Exists(zipPath), "Partial restore must keep ZIP");

                // Full restore deletes ZIP when flag is true
                RestoreResult full = ArchiveService.RestoreFromArchive(
                    zipPath, root, null, RestoreConflictPolicy.OverwriteExisting, deleteArchiveIfFullyRestored: true);
                Assert(full.Success && full.ArchiveDeleted && !File.Exists(zipPath), "Full restore should delete ZIP when enabled");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestZipSlipProtection()
        {
            Assert(!PathUtils.IsSafeAssetsRelativePath("../outside.txt"), "Reject parent traversal");
            Assert(!PathUtils.IsSafeAssetsRelativePath("Assets/../../evil.txt"), "Reject traversal inside Assets");
            Assert(!PathUtils.IsSafeAssetsRelativePath("/etc/passwd"), "Reject rooted unix path");
            Assert(!PathUtils.IsSafeAssetsRelativePath("C:/Windows/win.ini"), "Reject drive path");
            Assert(!PathUtils.IsSafeAssetsRelativePath("Packages/com.foo/a.png"), "Reject non-Assets path");
            Assert(PathUtils.IsSafeAssetsRelativePath("Assets/Valid/File.png"), "Accept valid Assets path");

            string root = CreateTempWorkspace();
            try
            {
                string maliciousZip = Path.Combine(root, "malicious.zip");
                var badManifest = new ArchiveManifest
                {
                    Entries = new List<ArchiveEntryRecord>
                    {
                        new ArchiveEntryRecord { AssetPath = "Assets/../../escaped.txt", OriginalBytes = 5 }
                    }
                };
                using (var fs = new FileStream(maliciousZip, FileMode.Create, FileAccess.Write))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    ZipArchiveEntry m = zip.CreateEntry(ArchiveManifest.ManifestEntryPath);
                    using (var w = new StreamWriter(m.Open(), Encoding.UTF8)) w.Write(badManifest.ToJson());
                    ZipArchiveEntry e = zip.CreateEntry("Assets/../../escaped.txt");
                    using (var w = new StreamWriter(e.Open(), Encoding.UTF8)) w.Write("pwned");
                }

                RestoreResult res = ArchiveService.RestoreFromArchive(maliciousZip, root, null, RestoreConflictPolicy.OverwriteExisting);
                Assert(!res.Success && res.Errors.Count > 0, "Malicious ZipSlip archive must be rejected");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestConfigAndSimpleJson()
        {
            var cfg = new CompresserConfig
            {
                ScanScope = ScanScopeMode.AllProjectScenes,
                SplitMode = ArchiveSplitMode.SplitByTopFolder,
                CompressionPreset = ArchiveCompressionPreset.Fastest,
                Language = UiLanguage.English,
                ArchiveDirectoryName = "MyArchives/VRC",
                ProtectAllSceneFiles = false,
                DeleteEmptyFolders = false,
                DeleteArchiveAfterFullRestore = true,
                WarnOnUnsavedScenes = false,
                MinFileSizeBytes = 512 * 1024,
                ExcludedFolders = new List<string> { "Assets/大切なフォルダ", "Assets/Keep \"Quoted\"" },
                ExcludedExtensions = new List<string> { ".unitypackage", ".blend" }
            };

            string json = cfg.ToJson();
            CompresserConfig roundTripped = CompresserConfig.FromJson(json);

            Assert(roundTripped.ScanScope == cfg.ScanScope, "ScanScope roundtrip");
            Assert(roundTripped.SplitMode == cfg.SplitMode, "SplitMode roundtrip");
            Assert(roundTripped.CompressionPreset == cfg.CompressionPreset, "CompressionPreset roundtrip");
            Assert(roundTripped.Language == cfg.Language, "Language roundtrip");
            Assert(roundTripped.ArchiveDirectoryName == cfg.ArchiveDirectoryName, "ArchiveDirectoryName roundtrip");
            Assert(roundTripped.ProtectAllSceneFiles == cfg.ProtectAllSceneFiles, "ProtectAllSceneFiles roundtrip");
            Assert(roundTripped.DeleteEmptyFolders == cfg.DeleteEmptyFolders, "DeleteEmptyFolders roundtrip");
            Assert(roundTripped.DeleteArchiveAfterFullRestore == cfg.DeleteArchiveAfterFullRestore, "DeleteArchiveAfterFullRestore roundtrip");
            Assert(roundTripped.MinFileSizeBytes == cfg.MinFileSizeBytes, "MinFileSizeBytes roundtrip");
            Assert(roundTripped.ExcludedFolders.Count == 2 && roundTripped.ExcludedFolders[0] == "Assets/大切なフォルダ", "Japanese folder roundtrip");
            Assert(roundTripped.ExcludedFolders[1] == "Assets/Keep \"Quoted\"", "Escaped quote roundtrip");
            Assert(roundTripped.ExcludedExtensions.Count == 2 && roundTripped.ExcludedExtensions[1] == ".blend", "Extensions roundtrip");
        }

        private static void TestFallbackWithoutManifest()
        {
            string root = CreateTempWorkspace();
            try
            {
                string zipPath = Path.Combine(root, "manual.zip");
                using (var fs = new FileStream(zipPath, FileMode.Create, FileAccess.Write))
                using (var zip = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
                {
                    ZipArchiveEntry f = zip.CreateEntry("Assets/Manual/Tex.png");
                    using (var w = new StreamWriter(f.Open(), Encoding.UTF8)) w.Write("PNGDATA");
                    ZipArchiveEntry fm = zip.CreateEntry("Assets/Manual/Tex.png.meta");
                    using (var w = new StreamWriter(fm.Open(), Encoding.UTF8)) w.Write("fileFormatVersion: 2\nguid: abcdef0123456789abcdef0123456789\n");
                }

                ArchiveInfoSummary summary = ArchiveService.ReadArchiveSummary(zipPath);
                Assert(summary != null && !summary.HasValidManifest, "Should detect fallback mode");
                Assert(summary.Manifest.Entries.Count == 1 && summary.Manifest.Entries[0].HasMeta, "Fallback should detect entry and .meta");

                RestoreResult res = ArchiveService.RestoreFromArchive(zipPath, root, null, RestoreConflictPolicy.AbortOnConflict);
                Assert(res.Success && File.Exists(Path.Combine(root, "Assets", "Manual", "Tex.png")), "Fallback archive should restore cleanly");
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        private static void TestFolderTreeView()
        {
            var tree = new VrcAssetCompresser.UI.FolderTreeView();
            tree.Build(new[]
            {
                new VrcAssetCompresser.UI.TreeItemEntry { AssetPath = "Assets/A/One.psd", FileSizeBytes = 1000, Selected = true },
                new VrcAssetCompresser.UI.TreeItemEntry { AssetPath = "Assets/A/Two.psd", FileSizeBytes = 2000, Selected = false },
                new VrcAssetCompresser.UI.TreeItemEntry { AssetPath = "Assets/B/Three.fbx", FileSizeBytes = 3000, Selected = true }
            });

            tree.GetSelectionStats(out int count, out long bytes);
            Assert(count == 2 && bytes == 4000, "Initial tree selection stats");

            tree.SetAllSelected(false);
            tree.GetSelectionStats(out count, out bytes);
            Assert(count == 0 && bytes == 0, "Select none stats");

            tree.SetAllSelected(true);
            Assert(tree.GetSelectedPaths().Count == 3, "Select all paths count");
        }
    }
}
