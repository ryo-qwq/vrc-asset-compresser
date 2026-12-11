using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using VrcAssetCompresser.Core;
using Debug = UnityEngine.Debug;

namespace VrcAssetCompresser.UnityIntegration
{
    /// <summary>
    /// Non-blocking orchestrator that installs/updates VRC Asset Compresser across selected Unity projects
    /// and optionally executes sequential background Unity -batchmode compression jobs.
    /// </summary>
    public sealed class MultiProjectBatchRunner
    {
        private readonly List<DiscoveredProject> _queue = new List<DiscoveredProject>();
        private DiscoveredProject _activeProject;
        private CompresserConfig _batchConfig;
        private string _sourceToolRoot;
        private string _vccUnityExePath;
        private Process _activeProcess;
        private Action _onStateChanged;
        private Action<MultiProjectBatchRunner> _onAllFinished;
        private bool _hookedUpdate;

        public bool IsRunning { get; private set; }
        public bool StopRequested { get; private set; }
        public int CurrentIndex { get; private set; }
        public int TotalQueued { get; private set; }
        public string CurrentProjectName { get; private set; }
        public string LastRunnerError { get; private set; }

        public int SucceededCount { get; private set; }
        public int SkippedOrEmptyCount { get; private set; }
        public int FailedCount { get; private set; }
        public int TotalArchivedFiles { get; private set; }
        public long TotalSavedBytes { get; private set; }

        public static string LocateSelfToolRoot()
        {
            string projectRoot = SettingsStore.GetProjectRoot();

            if (!string.IsNullOrEmpty(projectRoot))
            {
                string assetsCandidate = Path.Combine(projectRoot, "Assets", "VrcAssetCompresser");
                if (File.Exists(Path.Combine(assetsCandidate, "Editor", "VrcAssetCompresser.Editor.asmdef")))
                {
                    return assetsCandidate;
                }

                string packagesCandidate = Path.Combine(projectRoot, "Packages", ProjectInstallerService.PackageId);
                if (File.Exists(Path.Combine(packagesCandidate, "Editor", "VrcAssetCompresser.Editor.asmdef")))
                {
                    return packagesCandidate;
                }
            }

            string[] asmdefGuids = AssetDatabase.FindAssets("VrcAssetCompresser.Editor");
            if (asmdefGuids != null && asmdefGuids.Length > 0)
            {
                for (int i = 0; i < asmdefGuids.Length; i++)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(asmdefGuids[i]);
                    if (string.IsNullOrEmpty(assetPath))
                    {
                        continue;
                    }

                    string normalized = assetPath.Replace('/', Path.DirectorySeparatorChar);
                    string fullAsmdefPath = !string.IsNullOrEmpty(projectRoot)
                        ? Path.GetFullPath(Path.Combine(projectRoot, normalized))
                        : Path.GetFullPath(normalized);

                    string editorDir = Path.GetDirectoryName(fullAsmdefPath);
                    string toolRoot = !string.IsNullOrEmpty(editorDir) ? Path.GetDirectoryName(editorDir) : null;
                    if (!string.IsNullOrEmpty(toolRoot)
                        && File.Exists(Path.Combine(toolRoot, "Editor", "VrcAssetCompresser.Editor.asmdef")))
                    {
                        return toolRoot;
                    }
                }
            }

            string[] cliGuids = AssetDatabase.FindAssets("BatchCli");
            if (cliGuids != null && cliGuids.Length > 0)
            {
                for (int i = 0; i < cliGuids.Length; i++)
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(cliGuids[i]);
                    if (string.IsNullOrEmpty(assetPath)
                        || !assetPath.EndsWith("BatchCli.cs", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    string normalized = assetPath.Replace('/', Path.DirectorySeparatorChar);
                    string fullCliPath = !string.IsNullOrEmpty(projectRoot)
                        ? Path.GetFullPath(Path.Combine(projectRoot, normalized))
                        : Path.GetFullPath(normalized);

                    string integrationDir = Path.GetDirectoryName(fullCliPath);
                    string editorDir = !string.IsNullOrEmpty(integrationDir) ? Path.GetDirectoryName(integrationDir) : null;
                    string toolRoot = !string.IsNullOrEmpty(editorDir) ? Path.GetDirectoryName(editorDir) : null;
                    if (!string.IsNullOrEmpty(toolRoot)
                        && File.Exists(Path.Combine(toolRoot, "Editor", "VrcAssetCompresser.Editor.asmdef")))
                    {
                        return toolRoot;
                    }
                }
            }

            return string.Empty;
        }

        public static string ResolveUnityExecutableForProject(DiscoveredProject project, string vccUnityExePath = null)
        {
            if (project == null || !project.IsCompatibleUnity)
            {
                return null;
            }

            string currentExe = EditorApplication.applicationPath;
            string runningVersion = Application.unityVersion;
            string targetVersion = project.EditorVersion;
            string runningMajorMinor = ExtractMajorMinor(runningVersion);
            string targetMajorMinor = ExtractMajorMinor(targetVersion);

            if (!string.IsNullOrEmpty(currentExe)
                && File.Exists(currentExe)
                && !string.IsNullOrEmpty(targetVersion)
                && string.Equals(targetVersion, runningVersion, StringComparison.OrdinalIgnoreCase))
            {
                return currentExe;
            }

            if (!string.IsNullOrEmpty(currentExe) && !string.IsNullOrEmpty(targetVersion))
            {
                if (!string.IsNullOrEmpty(runningVersion)
                    && currentExe.IndexOf(runningVersion, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    string siblingByReplace = ReplaceCaseInsensitive(currentExe, runningVersion, targetVersion);
                    if (!string.IsNullOrEmpty(siblingByReplace) && File.Exists(siblingByReplace))
                    {
                        return siblingByReplace;
                    }
                }

                string editorDir = Path.GetDirectoryName(currentExe);
                string versionDir = !string.IsNullOrEmpty(editorDir) ? Path.GetDirectoryName(editorDir) : null;
                string hubRoot = !string.IsNullOrEmpty(versionDir) ? Path.GetDirectoryName(versionDir) : null;
                string exeName = Path.GetFileName(currentExe);
                if (!string.IsNullOrEmpty(hubRoot) && !string.IsNullOrEmpty(exeName))
                {
                    string siblingExe = Path.Combine(hubRoot, targetVersion, "Editor", exeName);
                    if (File.Exists(siblingExe))
                    {
                        return siblingExe;
                    }
                }
            }

            if (!string.IsNullOrEmpty(vccUnityExePath) && File.Exists(vccUnityExePath))
            {
                if (!string.IsNullOrEmpty(targetVersion)
                    && vccUnityExePath.IndexOf(targetVersion, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return vccUnityExePath;
                }

                if (!string.IsNullOrEmpty(targetMajorMinor)
                    && vccUnityExePath.IndexOf(targetMajorMinor, StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    return vccUnityExePath;
                }
            }

            if (!string.IsNullOrEmpty(currentExe)
                && File.Exists(currentExe)
                && !string.IsNullOrEmpty(runningMajorMinor)
                && !string.IsNullOrEmpty(targetMajorMinor)
                && string.Equals(runningMajorMinor, targetMajorMinor, StringComparison.Ordinal))
            {
                return currentExe;
            }

            return null;
        }

        public static void InstallToolOnly(
            IList<DiscoveredProject> projects,
            out int successCount,
            out int failCount,
            out List<string> errors)
        {
            successCount = 0;
            failCount = 0;
            errors = new List<string>();

            if (projects == null || projects.Count == 0)
            {
                return;
            }

            string sourceToolRoot = LocateSelfToolRoot();
            if (string.IsNullOrEmpty(sourceToolRoot))
            {
                errors.Add("ツールのコピー元フォルダ (VrcAssetCompresser) を特定できませんでした。");
                failCount = 1;
                return;
            }

            for (int i = 0; i < projects.Count; i++)
            {
                DiscoveredProject project = projects[i];
                if (project == null || !project.Selected)
                {
                    continue;
                }

                project.IsLockedByUnity = ProjectDiscoveryService.IsProjectLocked(project.ProjectPath, project.IsCurrentProject);

                if (project.IsCurrentProject)
                {
                    project.Status = BatchProjectStatus.Skipped;
                    project.LastStatusMessage = "現在のプロジェクト自体はスキップしました";
                    continue;
                }

                if (!project.IsCompatibleUnity)
                {
                    project.Status = BatchProjectStatus.Skipped;
                    project.LastStatusMessage = string.Format(
                        CultureInfo.InvariantCulture,
                        "Unity {0} は非対応のためスキップ",
                        string.IsNullOrEmpty(project.EditorVersion) ? "unknown" : project.EditorVersion);
                    failCount++;
                    errors.Add(project.ProjectName + ": " + project.LastStatusMessage);
                    continue;
                }

                bool ok = ProjectInstallerService.InstallOrUpdate(sourceToolRoot, project.ProjectPath, out string statusMessage);
                ProjectInstallerService.InspectInstallation(project.ProjectPath, out ToolInstallKind updatedKind, out string updatedVersion);
                project.InstallKind = updatedKind;
                project.InstalledToolVersion = updatedVersion;

                if (ok)
                {
                    project.Status = updatedKind == ToolInstallKind.UpmOrVpmPackage
                        ? BatchProjectStatus.Skipped
                        : BatchProjectStatus.Succeeded;
                    project.LastStatusMessage = statusMessage;
                    successCount++;
                }
                else
                {
                    project.Status = BatchProjectStatus.Failed;
                    project.LastStatusMessage = statusMessage;
                    failCount++;
                    errors.Add(project.ProjectName + ": " + statusMessage);
                }
            }
        }

        public bool StartBatchCompress(
            IList<DiscoveredProject> projects,
            CompresserConfig config,
            Action onStateChanged,
            Action<MultiProjectBatchRunner> onAllFinished)
        {
            if (IsRunning)
            {
                return false;
            }

            string sourceToolRoot = LocateSelfToolRoot();
            if (string.IsNullOrEmpty(sourceToolRoot))
            {
                LastRunnerError = "ツールのコピー元フォルダ (VrcAssetCompresser) を特定できませんでした。";
                return false;
            }

            _queue.Clear();
            _activeProject = null;
            _activeProcess = null;
            _sourceToolRoot = sourceToolRoot;
            _batchConfig = config != null ? config.Clone() : new CompresserConfig();
            _vccUnityExePath = ProjectDiscoveryService.TryReadVccUnityExePath();
            _onStateChanged = onStateChanged;
            _onAllFinished = onAllFinished;

            StopRequested = false;
            LastRunnerError = string.Empty;
            CurrentIndex = 0;
            CurrentProjectName = string.Empty;
            SucceededCount = 0;
            SkippedOrEmptyCount = 0;
            FailedCount = 0;
            TotalArchivedFiles = 0;
            TotalSavedBytes = 0;

            if (projects != null)
            {
                for (int i = 0; i < projects.Count; i++)
                {
                    DiscoveredProject project = projects[i];
                    if (project == null || !project.Selected)
                    {
                        continue;
                    }

                    project.LastArchivedCount = 0;
                    project.LastSavedBytes = 0;

                    if (project.IsCurrentProject)
                    {
                        project.Status = BatchProjectStatus.Skipped;
                        project.LastStatusMessage = "現在のプロジェクトは「スキャン & 圧縮」タブから実行してください";
                        SkippedOrEmptyCount++;
                        continue;
                    }

                    if (!project.IsCompatibleUnity)
                    {
                        project.Status = BatchProjectStatus.Skipped;
                        project.LastStatusMessage = "Unity 2022.3 未満のためスキップ";
                        SkippedOrEmptyCount++;
                        continue;
                    }

                    project.IsLockedByUnity = ProjectDiscoveryService.IsProjectLocked(project.ProjectPath, false);
                    if (project.IsLockedByUnity)
                    {
                        project.Status = BatchProjectStatus.Skipped;
                        project.LastStatusMessage = "他の Unity で開いているためスキップ";
                        SkippedOrEmptyCount++;
                        continue;
                    }

                    project.Status = BatchProjectStatus.Queued;
                    project.LastStatusMessage = "待機中...";
                    _queue.Add(project);
                }
            }

            TotalQueued = _queue.Count;
            if (TotalQueued == 0)
            {
                IsRunning = false;
                _onStateChanged?.Invoke();
                _onAllFinished?.Invoke(this);
                return true;
            }

            IsRunning = true;
            HookUpdate();
            StartNextProject();
            return true;
        }

        public void RequestStopAfterCurrent()
        {
            if (IsRunning && !StopRequested)
            {
                StopRequested = true;
                _onStateChanged?.Invoke();
            }
        }

        public void DetachUiCallbacks()
        {
            _onStateChanged = null;
            _onAllFinished = null;
        }

        private void HookUpdate()
        {
            if (!_hookedUpdate)
            {
                EditorApplication.update += OnEditorUpdate;
                _hookedUpdate = true;
            }
        }

        private void UnhookUpdate()
        {
            if (_hookedUpdate)
            {
                EditorApplication.update -= OnEditorUpdate;
                _hookedUpdate = false;
            }
        }

        private void StartNextProject()
        {
            while (CurrentIndex < _queue.Count)
            {
                DiscoveredProject project = _queue[CurrentIndex];

                if (StopRequested)
                {
                    MarkRemainingCancelled();
                    CompleteBatch();
                    return;
                }

                project.IsLockedByUnity = ProjectDiscoveryService.IsProjectLocked(project.ProjectPath, false);
                if (project.IsLockedByUnity)
                {
                    project.Status = BatchProjectStatus.Skipped;
                    project.LastStatusMessage = "他の Unity で開いているためスキップ";
                    SkippedOrEmptyCount++;
                    CurrentIndex++;
                    _onStateChanged?.Invoke();
                    continue;
                }

                string unityExe = ResolveUnityExecutableForProject(project, _vccUnityExePath);
                if (string.IsNullOrEmpty(unityExe))
                {
                    project.Status = BatchProjectStatus.Failed;
                    project.LastStatusMessage = string.Format(
                        CultureInfo.InvariantCulture,
                        "Unity {0} の実行ファイルが見つかりません",
                        string.IsNullOrEmpty(project.EditorVersion) ? "2022.3+" : project.EditorVersion);
                    FailedCount++;
                    CurrentIndex++;
                    _onStateChanged?.Invoke();
                    continue;
                }

                bool installed = ProjectInstallerService.InstallOrUpdate(_sourceToolRoot, project.ProjectPath, out string installMsg);
                ProjectInstallerService.InspectInstallation(project.ProjectPath, out ToolInstallKind updatedKind, out string updatedVersion);
                project.InstallKind = updatedKind;
                project.InstalledToolVersion = updatedVersion;

                if (!installed)
                {
                    project.Status = BatchProjectStatus.Failed;
                    project.LastStatusMessage = installMsg;
                    FailedCount++;
                    CurrentIndex++;
                    _onStateChanged?.Invoke();
                    continue;
                }

                try
                {
                    string requestPath = BatchCli.GetRequestFilePath(project.ProjectPath);
                    string resultPath = BatchCli.GetResultFilePath(project.ProjectPath);
                    string requestDir = Path.GetDirectoryName(requestPath);
                    if (!string.IsNullOrEmpty(requestDir) && !Directory.Exists(requestDir))
                    {
                        Directory.CreateDirectory(requestDir);
                    }

                    if (File.Exists(resultPath))
                    {
                        File.Delete(resultPath);
                    }

                    BatchJobRequest request = new BatchJobRequest
                    {
                        ScopePolicy = _batchConfig.BatchScopePolicy,
                        Config = _batchConfig.Clone()
                    };
                    File.WriteAllText(requestPath, request.ToJson(), new UTF8Encoding(false));

                    string logPath = Path.Combine(project.ProjectPath, "Logs", "VrcAssetCompresserBatch.log");
                    string logDir = Path.GetDirectoryName(logPath);
                    if (!string.IsNullOrEmpty(logDir) && !Directory.Exists(logDir))
                    {
                        Directory.CreateDirectory(logDir);
                    }

                    ProcessStartInfo psi = new ProcessStartInfo
                    {
                        FileName = unityExe,
                        Arguments = string.Format(
                            CultureInfo.InvariantCulture,
                            "-batchmode -quit -projectPath \"{0}\" -executeMethod VrcAssetCompresser.UnityIntegration.BatchCli.RunFromCommandLine -logFile \"{1}\"",
                            project.ProjectPath,
                            logPath),
                        UseShellExecute = false,
                        CreateNoWindow = true
                    };

                    Process proc = Process.Start(psi);
                    if (proc == null)
                    {
                        project.Status = BatchProjectStatus.Failed;
                        project.LastStatusMessage = "Unity プロセスを起動できませんでした";
                        FailedCount++;
                        CurrentIndex++;
                        _onStateChanged?.Invoke();
                        continue;
                    }

                    _activeProcess = proc;
                    _activeProject = project;
                    CurrentProjectName = project.ProjectName;
                    project.Status = BatchProjectStatus.Running;
                    project.LastStatusMessage = "Unity バックグラウンド処理中...";
                    _onStateChanged?.Invoke();
                    return;
                }
                catch (Exception ex)
                {
                    project.Status = BatchProjectStatus.Failed;
                    project.LastStatusMessage = "起動エラー: " + ex.Message;
                    FailedCount++;
                    CurrentIndex++;
                    _onStateChanged?.Invoke();
                }
            }

            CompleteBatch();
        }

        private void OnEditorUpdate()
        {
            if (!IsRunning)
            {
                UnhookUpdate();
                return;
            }

            if (_activeProcess == null || _activeProject == null)
            {
                StartNextProject();
                return;
            }

            bool hasExited;
            try
            {
                hasExited = _activeProcess.HasExited;
            }
            catch
            {
                hasExited = true;
            }

            if (!hasExited)
            {
                return;
            }

            int exitCode = 0;
            try
            {
                exitCode = _activeProcess.ExitCode;
            }
            catch
            {
                exitCode = -1;
            }
            finally
            {
                try
                {
                    _activeProcess.Dispose();
                }
                catch
                {
                }
                _activeProcess = null;
            }

            FinalizeCompletedProject(_activeProject, exitCode);
            _activeProject = null;
            CurrentIndex++;

            if (StopRequested)
            {
                MarkRemainingCancelled();
                CompleteBatch();
                return;
            }

            StartNextProject();
        }

        private void FinalizeCompletedProject(DiscoveredProject project, int exitCode)
        {
            string resultPath = BatchCli.GetResultFilePath(project.ProjectPath);
            if (File.Exists(resultPath))
            {
                try
                {
                    string json = File.ReadAllText(resultPath, Encoding.UTF8);
                    BatchJobResult res = BatchJobResult.FromJson(json);

                    if (res != null && res.Completed)
                    {
                        project.LastArchivedCount = res.ArchivedAssetCount;
                        project.LastSavedBytes = res.SavedBytes;

                        if (string.Equals(res.StatusCode, "Succeeded", StringComparison.Ordinal))
                        {
                            project.Status = BatchProjectStatus.Succeeded;
                            project.LastStatusMessage = string.Format(
                                CultureInfo.InvariantCulture,
                                "{0} 件圧縮 / {1} 削減",
                                res.ArchivedAssetCount,
                                FormatBytes(res.SavedBytes));
                            SucceededCount++;
                            TotalArchivedFiles += res.ArchivedAssetCount;
                            TotalSavedBytes += res.SavedBytes;
                            return;
                        }

                        if (string.Equals(res.StatusCode, "NoUnusedAssets", StringComparison.Ordinal))
                        {
                            project.Status = BatchProjectStatus.NoUnusedAssets;
                            project.LastStatusMessage = "未使用アセットなし";
                            SkippedOrEmptyCount++;
                            return;
                        }

                        if (string.Equals(res.StatusCode, "SkippedNoScene", StringComparison.Ordinal))
                        {
                            project.Status = BatchProjectStatus.Skipped;
                            project.LastStatusMessage = string.IsNullOrEmpty(res.Message)
                                ? "対象シーンがないためスキップ"
                                : res.Message;
                            SkippedOrEmptyCount++;
                            return;
                        }

                        project.Status = BatchProjectStatus.Failed;
                        project.LastStatusMessage = string.IsNullOrEmpty(res.Message)
                            ? "失敗 (Exit=" + exitCode + ")"
                            : res.Message;
                        FailedCount++;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    Debug.LogWarning("[VRC Asset Compresser][Batch] Failed to parse batch result JSON: " + ex.Message);
                }
            }

            project.Status = BatchProjectStatus.Failed;
            project.LastStatusMessage = "結果ファイルが出力されませんでした (Exit=" + exitCode + ", Logs/VrcAssetCompresserBatch.log を確認)";
            FailedCount++;
        }

        private void MarkRemainingCancelled()
        {
            for (int i = CurrentIndex; i < _queue.Count; i++)
            {
                DiscoveredProject remaining = _queue[i];
                if (remaining.Status == BatchProjectStatus.Queued)
                {
                    remaining.Status = BatchProjectStatus.Skipped;
                    remaining.LastStatusMessage = "ユーザーにより中断";
                    SkippedOrEmptyCount++;
                }
            }
        }

        private void CompleteBatch()
        {
            IsRunning = false;
            CurrentProjectName = string.Empty;
            UnhookUpdate();
            _onStateChanged?.Invoke();
            _onAllFinished?.Invoke(this);
        }

        public static string FormatBytes(long bytes)
        {
            if (bytes <= 0)
            {
                return "0 B";
            }

            string[] suffixes = { "B", "KB", "MB", "GB", "TB" };
            double size = bytes;
            int idx = 0;
            while (size >= 1024d && idx < suffixes.Length - 1)
            {
                size /= 1024d;
                idx++;
            }

            return idx == 0
                ? string.Format(CultureInfo.InvariantCulture, "{0} {1}", bytes, suffixes[idx])
                : string.Format(CultureInfo.InvariantCulture, "{0:0.00} {1}", size, suffixes[idx]);
        }

        private static string ExtractMajorMinor(string version)
        {
            if (string.IsNullOrWhiteSpace(version))
            {
                return string.Empty;
            }

            string[] parts = version.Trim().Split('.');
            if (parts.Length < 2)
            {
                return string.Empty;
            }

            return parts[0] + "." + parts[1];
        }

        private static string ReplaceCaseInsensitive(string input, string search, string replacement)
        {
            if (string.IsNullOrEmpty(input) || string.IsNullOrEmpty(search))
            {
                return input;
            }

            int idx = input.IndexOf(search, StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
            {
                return input;
            }

            return input.Substring(0, idx) + replacement + input.Substring(idx + search.Length);
        }
    }
}
