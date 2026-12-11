using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UnitTests
{
    public static class MultiProjectTests
    {
        public static void TestProjectDiscoveryService()
        {
            string tempRoot = CreateTempDirectory("disc");
            try
            {
                string currentProj = Path.Combine(tempRoot, "CurrentAvatar");
                string vccUserProj = Path.Combine(tempRoot, "VccVpmAvatar");
                string defaultVrcDir = Path.Combine(tempRoot, "VRChatProjects");
                string defaultChildProj = Path.Combine(defaultVrcDir, "HubDefaultAvatar");
                string hubOldProj = Path.Combine(tempRoot, "Legacy2019Avatar");
                string customRoot = Path.Combine(tempRoot, "CustomAvatars");
                string nestedProj = Path.Combine(customRoot, "CategoryA", "DeepAvatar");

                CreateSyntheticUnityProject(currentProj, "2022.3.22f1");
                CreateSyntheticUnityProject(vccUserProj, "2022.3.22f1");
                CreateSyntheticUnityProject(defaultChildProj, "2022.3.6f1");
                CreateSyntheticUnityProject(hubOldProj, "2019.4.31f1");
                CreateSyntheticUnityProject(nestedProj, "2022.3.22f1");

                // Mark vccUserProj as UPM/VPM installed
                Directory.CreateDirectory(Path.Combine(vccUserProj, "Packages"));
                File.WriteAllText(
                    Path.Combine(vccUserProj, "Packages", "vpm-manifest.json"),
                    "{\n  \"locked\": {\n    \"com.ryo-qwq.vrc-asset-compresser\": { \"version\": \"0.3.0\" }\n  }\n}\n",
                    new UTF8Encoding(false));

                // Create scenes + LastSceneManagerSetup.txt in defaultChildProj
                Directory.CreateDirectory(Path.Combine(defaultChildProj, "Assets", "Scenes"));
                File.WriteAllText(Path.Combine(defaultChildProj, "Assets", "Scenes", "UnusedScene.unity"), "%YAML 1.1", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(defaultChildProj, "Assets", "Scenes", "UploadScene.unity"), "%YAML 1.1", new UTF8Encoding(false));
                Directory.CreateDirectory(Path.Combine(defaultChildProj, "Library"));
                File.WriteAllText(
                    Path.Combine(defaultChildProj, "Library", "LastSceneManagerSetup.txt"),
                    "sceneSetups:\n" +
                    "- path: Assets/Scenes/UnusedScene.unity\n" +
                    "  isLoaded: 0\n" +
                    "  isActive: 0\n" +
                    "- path: Assets/Scenes/UploadScene.unity\n" +
                    "  isLoaded: 1\n" +
                    "  isActive: 1\n",
                    new UTF8Encoding(false));

                string parsedLastScene = ProjectDiscoveryService.ParseLastActiveScenePath(defaultChildProj);
                AssertEqual("Assets/Scenes/UploadScene.unity", parsedLastScene, "ParseLastActiveScenePath");

                // Write mock VCC settings.json
                string vccJsonPath = Path.Combine(tempRoot, "vcc_settings.json");
                string mockUnityExe = Path.Combine(tempRoot, "Unity.exe");
                File.WriteAllText(mockUnityExe, "exe", new UTF8Encoding(false));
                File.WriteAllText(
                    vccJsonPath,
                    SimpleJson.Serialize(new Dictionary<string, object>
                    {
                        { "pathToUnityExe", mockUnityExe },
                        { "defaultProjectPath", defaultVrcDir },
                        { "userProjects", new List<object> { currentProj, vccUserProj } }
                    }),
                    new UTF8Encoding(false));

                AssertEqual(mockUnityExe, ProjectDiscoveryService.TryReadVccUnityExePath(vccJsonPath), "TryReadVccUnityExePath");

                // Write mock Unity Hub projects-v1.json (duplicated nestedProj + hubOldProj)
                string hubJsonPath = Path.Combine(tempRoot, "projects-v1.json");
                File.WriteAllText(
                    hubJsonPath,
                    SimpleJson.Serialize(new Dictionary<string, object>
                    {
                        {
                            "data",
                            new Dictionary<string, object>
                            {
                                { hubOldProj, new Dictionary<string, object> { { "path", hubOldProj } } },
                                { nestedProj, new Dictionary<string, object> { { "path", nestedProj } } }
                            }
                        }
                    }),
                    new UTF8Encoding(false));

                List<DiscoveredProject> discovered = ProjectDiscoveryService.DiscoverProjects(
                    currentProj,
                    new[] { customRoot },
                    vccJsonPath,
                    hubJsonPath,
                    defaultVrcDir);

                AssertEqual(5, discovered.Count, "Discovered unique project count");
                AssertTrue(discovered[0].IsCurrentProject, "Current project sorts first");

                DiscoveredProject foundVcc = FindByName(discovered, "VccVpmAvatar");
                AssertTrue(foundVcc != null, "VCC project found");
                AssertEqual(ToolInstallKind.UpmOrVpmPackage, foundVcc.InstallKind, "UPM/VPM kind detected");
                AssertEqual("0.3.0", foundVcc.InstalledToolVersion, "UPM/VPM version detected");
                AssertTrue(foundVcc.IsCompatibleUnity, "2022.3.22f1 is compatible");

                DiscoveredProject foundOld = FindByName(discovered, "Legacy2019Avatar");
                AssertTrue(foundOld != null, "Old Unity project found");
                AssertTrue(!foundOld.IsCompatibleUnity, "2019.4.31f1 marked incompatible");
                AssertTrue(!foundOld.Selected, "Incompatible project unselected by default");

                AssertTrue(ProjectDiscoveryService.IsUnity2022_3OrNewer("2022.3.22f1"), "2022.3.22f1 compatible");
                AssertTrue(ProjectDiscoveryService.IsUnity2022_3OrNewer("2022.3.0f1"), "2022.3.0f1 compatible");
                AssertTrue(ProjectDiscoveryService.IsUnity2022_3OrNewer("2023.2.0f1"), "2023.2.0f1 compatible");
                AssertTrue(ProjectDiscoveryService.IsUnity2022_3OrNewer("6000.0.1f1"), "6000.0.1f1 compatible");
                AssertTrue(!ProjectDiscoveryService.IsUnity2022_3OrNewer("2022.2.1f1"), "2022.2.1f1 incompatible");
                AssertTrue(!ProjectDiscoveryService.IsUnity2022_3OrNewer("2019.4.31f1"), "2019.4.31f1 incompatible");
            }
            finally
            {
                SafeDeleteDirectory(tempRoot);
            }
        }

        public static void TestProjectInstallerService()
        {
            string tempRoot = CreateTempDirectory("inst");
            try
            {
                string sourceRoot = Path.Combine(tempRoot, "SourceTool");
                Directory.CreateDirectory(Path.Combine(sourceRoot, "Editor", "Core"));
                Directory.CreateDirectory(Path.Combine(sourceRoot, "Editor", "UI"));

                File.WriteAllText(
                    Path.Combine(sourceRoot, "Editor", "VrcAssetCompresser.Editor.asmdef"),
                    "{ \"name\": \"VrcAssetCompresser.Editor\" }",
                    new UTF8Encoding(false));
                File.WriteAllText(
                    Path.Combine(sourceRoot, "Editor", "Core", "ArchiveManifest.cs"),
                    "public class ArchiveManifest { public string ToolVersion = \"0.3.0\"; }",
                    new UTF8Encoding(false));
                File.WriteAllText(
                    Path.Combine(sourceRoot, "Editor", "UI", "Window.cs"),
                    "// UI",
                    new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(sourceRoot, "README.md"), "# README", new UTF8Encoding(false));
                File.WriteAllText(Path.Combine(sourceRoot, "LICENSE"), "MIT", new UTF8Encoding(false));

                // 1. Target project with stale files
                string targetAssetsProj = Path.Combine(tempRoot, "TargetAssets");
                CreateSyntheticUnityProject(targetAssetsProj, "2022.3.22f1");
                string staleDir = Path.Combine(targetAssetsProj, "Assets", "VrcAssetCompresser", "Editor", "Obsolete");
                Directory.CreateDirectory(staleDir);
                string staleFile = Path.Combine(staleDir, "LegacyOldScript.cs");
                File.WriteAllText(staleFile, "// old", new UTF8Encoding(false));

                bool okAssets = ProjectInstallerService.InstallOrUpdate(sourceRoot, targetAssetsProj, out string msgAssets);
                AssertTrue(okAssets, "InstallOrUpdate succeeded on Assets target: " + msgAssets);
                AssertTrue(!File.Exists(staleFile), "Stale file removed during update");
                AssertTrue(
                    File.Exists(Path.Combine(targetAssetsProj, "Assets", "VrcAssetCompresser", "Editor", "Core", "ArchiveManifest.cs")),
                    "Manifest source copied");
                AssertTrue(
                    File.Exists(Path.Combine(targetAssetsProj, "Assets", "VrcAssetCompresser.meta")),
                    "Root VrcAssetCompresser.meta created");

                string rootMetaText = File.ReadAllText(Path.Combine(targetAssetsProj, "Assets", "VrcAssetCompresser.meta"), Encoding.UTF8);
                AssertTrue(rootMetaText.Contains(ProjectInstallerService.RootFolderMetaGuid), "Root folder meta preserves fixed GUID");

                ProjectInstallerService.InspectInstallation(targetAssetsProj, out ToolInstallKind assetsKind, out string assetsVer);
                AssertEqual(ToolInstallKind.AssetsFolder, assetsKind, "Inspect AssetsFolder install");
                AssertEqual("0.3.0", assetsVer, "Inspect installed tool version");

                // 2. Target project already managed via VPM/UPM -> skip copying into Assets
                string targetUpmProj = Path.Combine(tempRoot, "TargetUpm");
                CreateSyntheticUnityProject(targetUpmProj, "2022.3.22f1");
                Directory.CreateDirectory(Path.Combine(targetUpmProj, "Packages"));
                File.WriteAllText(
                    Path.Combine(targetUpmProj, "Packages", "manifest.json"),
                    "{\n  \"dependencies\": {\n    \"com.ryo-qwq.vrc-asset-compresser\": \"https://github.com/ryo-qwq/vrc-asset-compresser.git\"\n  }\n}\n",
                    new UTF8Encoding(false));

                bool okUpm = ProjectInstallerService.InstallOrUpdate(sourceRoot, targetUpmProj, out string msgUpm);
                AssertTrue(okUpm, "InstallOrUpdate cleanly acknowledges UPM project: " + msgUpm);
                AssertTrue(!Directory.Exists(Path.Combine(targetUpmProj, "Assets", "VrcAssetCompresser")), "No duplicate Assets copy in UPM project");

                // 3. Incompatible Unity version rejected
                string targetOldProj = Path.Combine(tempRoot, "TargetOldUnity");
                CreateSyntheticUnityProject(targetOldProj, "2021.3.15f1");
                bool okOld = ProjectInstallerService.InstallOrUpdate(sourceRoot, targetOldProj, out _);
                AssertTrue(!okOld, "InstallOrUpdate rejects pre-2022.3 project");
            }
            finally
            {
                SafeDeleteDirectory(tempRoot);
            }
        }

        public static void TestBatchRequestAndResultSerialization()
        {
            CompresserConfig cfg = new CompresserConfig
            {
                BatchScopePolicy = BatchScanScopePolicy.LastOpenedSceneOnly,
                SplitMode = ArchiveSplitMode.SplitByTopFolder,
                PngMode = PngCompressionMode.HighQualityLossy,
                PngMaxResolution = TextureMaxResolution.Max1024,
                BatchScanRootFolders = new List<string> { "D:\\VRChat\\Avatars", "/home/user/アバター" }
            };

            string cfgJson = cfg.ToJson();
            CompresserConfig cfgRoundTrip = CompresserConfig.FromJson(cfgJson);
            AssertEqual(BatchScanScopePolicy.LastOpenedSceneOnly, cfgRoundTrip.BatchScopePolicy, "BatchScopePolicy round-trip");
            AssertEqual(2, cfgRoundTrip.BatchScanRootFolders.Count, "BatchScanRootFolders count");
            AssertEqual("/home/user/アバター", cfgRoundTrip.BatchScanRootFolders[1], "Unicode folder path round-trip");

            BatchJobRequest req = new BatchJobRequest
            {
                ScopePolicy = BatchScanScopePolicy.LastOpenedSceneOnly,
                Config = cfg
            };
            BatchJobRequest reqRoundTrip = BatchJobRequest.FromJson(req.ToJson());
            AssertEqual(BatchScanScopePolicy.LastOpenedSceneOnly, reqRoundTrip.ScopePolicy, "Request ScopePolicy");
            AssertEqual(PngCompressionMode.HighQualityLossy, reqRoundTrip.Config.PngMode, "Request nested Config.PngMode");
            AssertEqual(TextureMaxResolution.Max1024, reqRoundTrip.Config.PngMaxResolution, "Request nested Config.MaxRes");

            BatchJobResult res = new BatchJobResult
            {
                Completed = true,
                StatusCode = "Succeeded",
                Message = "Compressed OK",
                TotalAssetsScanned = 500,
                ArchivedAssetCount = 120,
                TranscodedPngCount = 45,
                DownscaledPngCount = 12,
                OriginalBytes = 1000000000L,
                ArchiveBytes = 250000000L
            };
            BatchJobResult resRoundTrip = BatchJobResult.FromJson(res.ToJson());
            AssertTrue(resRoundTrip.Completed, "Result Completed");
            AssertEqual("Succeeded", resRoundTrip.StatusCode, "Result StatusCode");
            AssertEqual(120, resRoundTrip.ArchivedAssetCount, "Result ArchivedAssetCount");
            AssertEqual(750000000L, resRoundTrip.SavedBytes, "Result SavedBytes calculation");
        }

        private static DiscoveredProject FindByName(List<DiscoveredProject> list, string name)
        {
            for (int i = 0; i < list.Count; i++)
            {
                if (string.Equals(list[i].ProjectName, name, StringComparison.Ordinal))
                {
                    return list[i];
                }
            }
            return null;
        }

        private static void CreateSyntheticUnityProject(string rootDir, string unityVersion)
        {
            Directory.CreateDirectory(Path.Combine(rootDir, "Assets"));
            Directory.CreateDirectory(Path.Combine(rootDir, "ProjectSettings"));
            File.WriteAllText(
                Path.Combine(rootDir, "ProjectSettings", "ProjectVersion.txt"),
                "m_EditorVersion: " + unityVersion + "\nm_EditorVersionWithRevision: " + unityVersion + " (000000000000)\n",
                new UTF8Encoding(false));
        }

        private static string CreateTempDirectory(string suffix)
        {
            string dir = Path.Combine(Path.GetTempPath(), "vrc_ac_test_" + suffix + "_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            return dir;
        }

        private static void SafeDeleteDirectory(string dir)
        {
            try
            {
                if (Directory.Exists(dir))
                {
                    Directory.Delete(dir, true);
                }
            }
            catch
            {
            }
        }

        private static void AssertTrue(bool condition, string message)
        {
            if (!condition)
            {
                throw new Exception("Assertion failed: " + message);
            }
        }

        private static void AssertEqual<T>(T expected, T actual, string label)
        {
            if (!EqualityComparer<T>.Default.Equals(expected, actual))
            {
                throw new Exception(string.Format(
                    "Assertion failed ({0}): expected <{1}> but got <{2}>",
                    label,
                    expected,
                    actual));
            }
        }
    }
}
