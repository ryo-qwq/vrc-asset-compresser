using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace VrcAssetCompresser.Core
{
    public static class ProjectDiscoveryService
    {
        private const int MaxCustomScanDepth = 3;

        private static readonly Regex EditorVersionRegex = new Regex(
            @"(?m)^\s*m_EditorVersion:\s*(\S+)",
            RegexOptions.Compiled);

        private static readonly HashSet<string> SkippedScanDirectories = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Assets",
            "Library",
            "Temp",
            "Packages",
            "ProjectSettings",
            "UserSettings",
            "Logs",
            "obj",
            "bin",
            "Build",
            "Builds",
            "ArchivedAssets",
            ".git",
            ".vs",
            ".idea",
            "node_modules"
        };

        public static List<DiscoveredProject> DiscoverProjects(
            string currentProjectRoot,
            IEnumerable<string> customRootFolders,
            string vccSettingsJsonPath = null,
            string unityHubProjectsJsonPath = null,
            string defaultVrcProjectsDir = null)
        {
            var results = new List<DiscoveredProject>();
            var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            string normCurrent = NormalizeDir(currentProjectRoot);
            if (!string.IsNullOrEmpty(normCurrent) && IsUnityProjectDirectory(normCurrent))
            {
                AddDiscoveredProject(normCurrent, "Current", normCurrent, seenPaths, results);
            }

            // 1. VCC / ALCOM settings.json (userProjects + defaultProjectPath)
            string resolvedVccSettings = ResolveVccSettingsPath(vccSettingsJsonPath);
            if (!string.IsNullOrEmpty(resolvedVccSettings) && File.Exists(resolvedVccSettings))
            {
                CollectFromVccSettings(resolvedVccSettings, normCurrent, seenPaths, results);
            }

            // 2. Default %LOCALAPPDATA%/VRChatProjects immediate children
            string resolvedDefaultVrcDir = !string.IsNullOrWhiteSpace(defaultVrcProjectsDir)
                ? defaultVrcProjectsDir
                : GetDefaultVrcProjectsDirectory();
            if (!string.IsNullOrEmpty(resolvedDefaultVrcDir) && Directory.Exists(resolvedDefaultVrcDir))
            {
                ScanImmediateChildren(resolvedDefaultVrcDir, "VCC Default", normCurrent, seenPaths, results);
            }

            // 3. Unity Hub projects-v1.json
            string resolvedUnityHubJson = ResolveUnityHubProjectsPath(unityHubProjectsJsonPath);
            if (!string.IsNullOrEmpty(resolvedUnityHubJson) && File.Exists(resolvedUnityHubJson))
            {
                CollectFromUnityHubProjects(resolvedUnityHubJson, normCurrent, seenPaths, results);
            }

            // 4. Custom parent folders (depth up to 3)
            if (customRootFolders != null)
            {
                foreach (string rootFolder in customRootFolders)
                {
                    string normRoot = NormalizeDir(rootFolder);
                    if (!string.IsNullOrEmpty(normRoot) && Directory.Exists(normRoot))
                    {
                        ScanDirectoryRecursive(normRoot, 0, "Folder", normCurrent, seenPaths, results);
                    }
                }
            }

            results.Sort((a, b) =>
            {
                if (a.IsCurrentProject != b.IsCurrentProject)
                {
                    return a.IsCurrentProject ? -1 : 1;
                }
                return string.Compare(a.ProjectName, b.ProjectName, StringComparison.OrdinalIgnoreCase);
            });

            return results;
        }

        public static string TryReadVccUnityExePath(string vccSettingsJsonPath = null)
        {
            string resolved = ResolveVccSettingsPath(vccSettingsJsonPath);
            if (string.IsNullOrEmpty(resolved) || !File.Exists(resolved))
            {
                return string.Empty;
            }

            try
            {
                string json = File.ReadAllText(resolved, Encoding.UTF8);
                if (SimpleJson.Parse(json) is Dictionary<string, object> dict)
                {
                    string exe = SimpleJson.GetString(dict, "pathToUnityExe");
                    return string.IsNullOrWhiteSpace(exe) ? string.Empty : exe.Trim();
                }
            }
            catch
            {
                // Ignore read failure
            }

            return string.Empty;
        }

        public static bool IsUnityProjectDirectory(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir))
            {
                return false;
            }

            try
            {
                if (!Directory.Exists(dir))
                {
                    return false;
                }

                string assetsDir = Path.Combine(dir, "Assets");
                string projectVersionFile = Path.Combine(dir, "ProjectSettings", "ProjectVersion.txt");
                return Directory.Exists(assetsDir) && File.Exists(projectVersionFile);
            }
            catch
            {
                return false;
            }
        }

        public static string ReadProjectUnityVersion(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                return string.Empty;
            }

            string versionPath = Path.Combine(projectRoot, "ProjectSettings", "ProjectVersion.txt");
            if (!File.Exists(versionPath))
            {
                return string.Empty;
            }

            try
            {
                string content = File.ReadAllText(versionPath, Encoding.UTF8);
                Match m = EditorVersionRegex.Match(content);
                return m.Success ? m.Groups[1].Value.Trim() : string.Empty;
            }
            catch
            {
                return string.Empty;
            }
        }

        public static bool IsUnity2022_3OrNewer(string version)
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                return false;
            }

            string[] parts = version.Trim().Split('.');
            if (parts.Length < 2)
            {
                return false;
            }

            if (!int.TryParse(parts[0], out int major) || !int.TryParse(parts[1], out int minor))
            {
                return false;
            }

            if (major >= 2023)
            {
                return true;
            }

            return major == 2022 && minor >= 3;
        }

        public static bool IsProjectLocked(string projectRoot, bool isCurrentProject)
        {
            if (isCurrentProject || string.IsNullOrWhiteSpace(projectRoot))
            {
                return false;
            }

            string lockFile = Path.Combine(projectRoot, "Temp", "UnityLockfile");
            if (!File.Exists(lockFile))
            {
                return false;
            }

            try
            {
                using (var fs = new FileStream(lockFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return false;
                }
            }
            catch (IOException)
            {
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static string ParseLastActiveScenePath(string projectRoot)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                return string.Empty;
            }

            string setupPath = Path.Combine(projectRoot, "Library", "LastSceneManagerSetup.txt");
            if (!File.Exists(setupPath))
            {
                return string.Empty;
            }

            try
            {
                string[] lines = File.ReadAllLines(setupPath, Encoding.UTF8);
                string currentPath = string.Empty;
                bool currentLoaded = false;
                bool currentActive = false;

                string firstLoadedPath = string.Empty;
                string firstValidPath = string.Empty;

                for (int i = 0; i <= lines.Length; i++)
                {
                    bool isEnd = i == lines.Length;
                    string trimmed = isEnd ? string.Empty : lines[i].Trim();

                    if (isEnd || trimmed.StartsWith("- path:", StringComparison.Ordinal))
                    {
                        if (!string.IsNullOrEmpty(currentPath))
                        {
                            string normScene = PathUtils.NormalizeAssetPath(currentPath);
                            if (PathUtils.IsSafeAssetsRelativePath(normScene) &&
                                normScene.EndsWith(".unity", StringComparison.OrdinalIgnoreCase))
                            {
                                string fullScene = PathUtils.ResolveSafeFullPath(projectRoot, normScene);
                                if (File.Exists(fullScene))
                                {
                                    if (currentActive && currentLoaded)
                                    {
                                        return normScene;
                                    }

                                    if (currentLoaded && string.IsNullOrEmpty(firstLoadedPath))
                                    {
                                        firstLoadedPath = normScene;
                                    }

                                    if (string.IsNullOrEmpty(firstValidPath))
                                    {
                                        firstValidPath = normScene;
                                    }
                                }
                            }
                        }

                        if (!isEnd)
                        {
                            currentPath = trimmed.Substring("- path:".Length).Trim().Trim('\'', '"');
                            currentLoaded = false;
                            currentActive = false;
                        }
                        continue;
                    }

                    if (trimmed.StartsWith("isLoaded:", StringComparison.Ordinal))
                    {
                        string val = trimmed.Substring("isLoaded:".Length).Trim();
                        currentLoaded = val == "1" || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);
                    }
                    else if (trimmed.StartsWith("isActive:", StringComparison.Ordinal))
                    {
                        string val = trimmed.Substring("isActive:".Length).Trim();
                        currentActive = val == "1" || string.Equals(val, "true", StringComparison.OrdinalIgnoreCase);
                    }
                }

                if (!string.IsNullOrEmpty(firstLoadedPath))
                {
                    return firstLoadedPath;
                }

                return firstValidPath;
            }
            catch
            {
                return string.Empty;
            }
        }

        private static void CollectFromVccSettings(
            string settingsPath,
            string normCurrent,
            HashSet<string> seenPaths,
            List<DiscoveredProject> results)
        {
            try
            {
                string json = File.ReadAllText(settingsPath, Encoding.UTF8);
                if (!(SimpleJson.Parse(json) is Dictionary<string, object> dict))
                {
                    return;
                }

                List<string> userProjects = SimpleJson.GetStringList(dict, "userProjects");
                for (int i = 0; i < userProjects.Count; i++)
                {
                    string projDir = NormalizeDir(userProjects[i]);
                    AddDiscoveredProject(projDir, "VCC/ALCOM", normCurrent, seenPaths, results);
                }

                string defaultProjParent = NormalizeDir(SimpleJson.GetString(dict, "defaultProjectPath"));
                if (!string.IsNullOrEmpty(defaultProjParent) && Directory.Exists(defaultProjParent))
                {
                    ScanImmediateChildren(defaultProjParent, "VCC Default", normCurrent, seenPaths, results);
                }
            }
            catch
            {
                // Ignore invalid or inaccessible VCC settings
            }
        }

        private static void CollectFromUnityHubProjects(
            string projectsJsonPath,
            string normCurrent,
            HashSet<string> seenPaths,
            List<DiscoveredProject> results)
        {
            try
            {
                string json = File.ReadAllText(projectsJsonPath, Encoding.UTF8);
                if (!(SimpleJson.Parse(json) is Dictionary<string, object> root))
                {
                    return;
                }

                if (root.TryGetValue("data", out object dataObj) && dataObj is Dictionary<string, object> dataDict)
                {
                    foreach (KeyValuePair<string, object> kv in dataDict)
                    {
                        string candidatePath = kv.Key;
                        if (kv.Value is Dictionary<string, object> entryDict)
                        {
                            string innerPath = SimpleJson.GetString(entryDict, "path");
                            if (!string.IsNullOrWhiteSpace(innerPath))
                            {
                                candidatePath = innerPath;
                            }
                        }

                        AddDiscoveredProject(NormalizeDir(candidatePath), "Unity Hub", normCurrent, seenPaths, results);
                    }
                }
            }
            catch
            {
                // Ignore invalid or inaccessible Unity Hub project registry
            }
        }

        private static void ScanImmediateChildren(
            string parentDir,
            string sourceLabel,
            string normCurrent,
            HashSet<string> seenPaths,
            List<DiscoveredProject> results)
        {
            try
            {
                string[] children = Directory.GetDirectories(parentDir);
                for (int i = 0; i < children.Length; i++)
                {
                    AddDiscoveredProject(NormalizeDir(children[i]), sourceLabel, normCurrent, seenPaths, results);
                }
            }
            catch
            {
                // Ignore inaccessible directories
            }
        }

        private static void ScanDirectoryRecursive(
            string dir,
            int depth,
            string sourceLabel,
            string normCurrent,
            HashSet<string> seenPaths,
            List<DiscoveredProject> results)
        {
            if (IsUnityProjectDirectory(dir))
            {
                AddDiscoveredProject(dir, sourceLabel, normCurrent, seenPaths, results);
                return; // Never recurse into a Unity project directory itself
            }

            if (depth >= MaxCustomScanDepth)
            {
                return;
            }

            string[] children;
            try
            {
                children = Directory.GetDirectories(dir);
            }
            catch
            {
                return;
            }

            for (int i = 0; i < children.Length; i++)
            {
                string child = NormalizeDir(children[i]);
                string name = Path.GetFileName(child);
                if (string.IsNullOrEmpty(name) ||
                    name.StartsWith(".", StringComparison.Ordinal) ||
                    SkippedScanDirectories.Contains(name))
                {
                    continue;
                }

                ScanDirectoryRecursive(child, depth + 1, sourceLabel, normCurrent, seenPaths, results);
            }
        }

        private static void AddDiscoveredProject(
            string projectDir,
            string sourceLabel,
            string normCurrent,
            HashSet<string> seenPaths,
            List<DiscoveredProject> results)
        {
            if (string.IsNullOrEmpty(projectDir) || !IsUnityProjectDirectory(projectDir))
            {
                return;
            }

            if (!seenPaths.Add(projectDir))
            {
                return;
            }

            bool isCurrent = !string.IsNullOrEmpty(normCurrent) &&
                             string.Equals(projectDir, normCurrent, StringComparison.OrdinalIgnoreCase);
            string editorVersion = ReadProjectUnityVersion(projectDir);
            bool isCompatible = IsUnity2022_3OrNewer(editorVersion);
            bool isLocked = IsProjectLocked(projectDir, isCurrent);

            ProjectInstallerService.InspectInstallation(projectDir, out ToolInstallKind installKind, out string installedVer);

            results.Add(new DiscoveredProject
            {
                ProjectName = Path.GetFileName(projectDir),
                ProjectPath = projectDir,
                EditorVersion = editorVersion,
                DiscoverySource = sourceLabel,
                IsCurrentProject = isCurrent,
                IsLockedByUnity = isLocked,
                IsCompatibleUnity = isCompatible,
                InstallKind = installKind,
                InstalledToolVersion = installedVer,
                Selected = !isCurrent && isCompatible && !isLocked
            });
        }

        private static string ResolveVccSettingsPath(string overridePath)
        {
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                return overridePath;
            }

            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localAppData))
            {
                string candidate = Path.Combine(localAppData, "VRChatCreatorCompanion", "settings.json");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home))
            {
                string macLinuxCandidate = Path.Combine(home, ".local", "share", "VRChatCreatorCompanion", "settings.json");
                if (File.Exists(macLinuxCandidate))
                {
                    return macLinuxCandidate;
                }
            }

            return string.Empty;
        }

        private static string GetDefaultVrcProjectsDirectory()
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (!string.IsNullOrEmpty(localAppData))
            {
                return Path.Combine(localAppData, "VRChatProjects");
            }
            return string.Empty;
        }

        private static string ResolveUnityHubProjectsPath(string overridePath)
        {
            if (!string.IsNullOrWhiteSpace(overridePath))
            {
                return overridePath;
            }

            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (!string.IsNullOrEmpty(appData))
            {
                string candidate = Path.Combine(appData, "UnityHub", "projects-v1.json");
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (!string.IsNullOrEmpty(home))
            {
                string unixCandidate = Path.Combine(home, ".config", "UnityHub", "projects-v1.json");
                if (File.Exists(unixCandidate))
                {
                    return unixCandidate;
                }
            }

            return string.Empty;
        }

        private static string NormalizeDir(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            try
            {
                return Path.GetFullPath(path.Trim()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            }
            catch
            {
                return string.Empty;
            }
        }
    }
}
