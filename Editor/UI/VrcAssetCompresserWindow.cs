using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using VrcAssetCompresser.Core;
using VrcAssetCompresser.UnityIntegration;

namespace VrcAssetCompresser.UI
{
    public sealed class VrcAssetCompresserWindow : EditorWindow
    {
        private CompresserConfig _config;
        private int _activeTab;

        // Scan & Archive tab state
        private ScanReport _scanReport;
        private readonly FolderTreeView _scanTreeView = new FolderTreeView();
        private readonly List<TreeItemEntry> _scanTreeItems = new List<TreeItemEntry>();
        private bool _useTreeView = true;
        private string _scanSearchFilter = string.Empty;
        private Vector2 _scanScrollPos;

        // Restore tab state
        private List<ArchiveInfoSummary> _archives = new List<ArchiveInfoSummary>();
        private readonly Dictionary<string, bool> _expandedArchives = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, FolderTreeView> _archiveTrees = new Dictionary<string, FolderTreeView>(StringComparer.OrdinalIgnoreCase);
        private string _restoreSearchFilter = string.Empty;
        private Vector2 _restoreScrollPos;

        // Settings tab state
        private Vector2 _settingsScrollPos;
        private string _newExcludedFolder = string.Empty;
        private string _newExcludedExtension = string.Empty;

        // Multi-Project Batch tab state
        private const string VpmRepositoryUrl = "https://raw.githubusercontent.com/ryo-qwq/vrc-asset-compresser/main/vpm.json";
        private readonly MultiProjectBatchRunner _batchRunner = new MultiProjectBatchRunner();
        private List<DiscoveredProject> _discoveredProjects = new List<DiscoveredProject>();
        private string _newBatchScanRoot = string.Empty;
        private Vector2 _batchScrollPos;

        [MenuItem("Tools/VRC Asset Compresser")]
        public static void OpenWindow()
        {
            VrcAssetCompresserWindow window = GetWindow<VrcAssetCompresserWindow>();
            window.minSize = new Vector2(640f, 480f);
            window.Show();
        }

        private void OnEnable()
        {
            _config = SettingsStore.Load();
            titleContent = new GUIContent(T("window.title"));
            RefreshArchiveList();
        }

        private void OnDisable()
        {
            _batchRunner.DetachUiCallbacks();
        }

        private void OnGUI()
        {
            if (_config == null)
            {
                _config = SettingsStore.Load();
            }

            DrawHeader();

            string[] tabLabels =
            {
                T("tab.scan"),
                T("tab.restore"),
                T("tab.settings"),
                T("tab.batch")
            };

            int nextTab = GUILayout.Toolbar(_activeTab, tabLabels, GUILayout.Height(26f));
            if (nextTab != _activeTab)
            {
                _activeTab = nextTab;
                if (_activeTab == 1)
                {
                    RefreshArchiveList();
                }
                else if (_activeTab == 3 && (_discoveredProjects == null || _discoveredProjects.Count == 0))
                {
                    RefreshDiscoveredProjects();
                }
            }

            EditorGUILayout.Space(6f);

            switch (_activeTab)
            {
                case 0:
                    DrawScanTab();
                    break;
                case 1:
                    DrawRestoreTab();
                    break;
                case 2:
                    DrawSettingsTab();
                    break;
                case 3:
                    DrawBatchTab();
                    break;
            }
        }

        private void DrawHeader()
        {
            EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);
            GUILayout.Label("VRC Asset Compresser  v0.3.0", EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            string langLabel = _config.Language == UiLanguage.Japanese ? "日本語 / EN" : "EN / 日本語";
            if (GUILayout.Button(langLabel, EditorStyles.toolbarButton, GUILayout.Width(84f)))
            {
                _config.Language = _config.Language == UiLanguage.Japanese ? UiLanguage.English : UiLanguage.Japanese;
                SettingsStore.Save(_config);
            }
            EditorGUILayout.EndHorizontal();
        }

        // =========================================================================
        // Tab 1: Scan & Archive
        // =========================================================================

        private void DrawScanTab()
        {
            EditorGUILayout.HelpBox(T("scan.infoBanner"), MessageType.Info);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Scan scope selector
            string[] scopeLabels =
            {
                T("scan.scope.active"),
                T("scan.scope.loaded"),
                T("scan.scope.allScenes"),
                T("scan.scope.selected")
            };
            EditorGUI.BeginChangeCheck();
            int scopeIdx = EditorGUILayout.Popup(T("scan.scope"), (int)_config.ScanScope, scopeLabels);
            if (EditorGUI.EndChangeCheck())
            {
                _config.ScanScope = (ScanScopeMode)scopeIdx;
                SettingsStore.Save(_config);
            }

            // ZIP split mode selector
            string[] splitLabels =
            {
                T("scan.splitMode.single"),
                T("scan.splitMode.folder")
            };
            EditorGUI.BeginChangeCheck();
            int splitIdx = EditorGUILayout.Popup(T("scan.splitMode"), (int)_config.SplitMode, splitLabels);
            if (EditorGUI.EndChangeCheck())
            {
                _config.SplitMode = (ArchiveSplitMode)splitIdx;
                SettingsStore.Save(_config);
            }

            // PNG compression mode selector
            string[] pngModeLabels = GetPngModeLabels();
            EditorGUI.BeginChangeCheck();
            int pngModeIdx = EditorGUILayout.Popup(T("scan.pngMode"), (int)_config.PngMode, pngModeLabels);
            if (EditorGUI.EndChangeCheck())
            {
                _config.PngMode = (PngCompressionMode)pngModeIdx;
                SettingsStore.Save(_config);
            }

            // PNG max-resolution downscaling selector
            string[] maxResLabels = GetMaxResLabels();
            EditorGUI.BeginChangeCheck();
            int maxResIdx = EditorGUILayout.Popup(T("scan.maxRes"), (int)_config.PngMaxResolution, maxResLabels);
            if (EditorGUI.EndChangeCheck())
            {
                _config.PngMaxResolution = (TextureMaxResolution)maxResIdx;
                SettingsStore.Save(_config);
            }

            EditorGUILayout.Space(4f);
            if (GUILayout.Button(T("scan.button"), GUILayout.Height(30f)))
            {
                ExecuteScan();
            }

            EditorGUILayout.EndVertical();

            if (_scanReport == null)
            {
                EditorGUILayout.Space(12f);
                EditorGUILayout.HelpBox(T("scan.noResult"), MessageType.None);
                return;
            }

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField(
                TF("scan.summary",
                    _scanReport.TotalAssetFiles,
                    _scanReport.ProtectedAssetCount,
                    _scanReport.Candidates.Count,
                    FormatUtils.FormatBytes(_scanReport.TotalCandidateBytes)),
                EditorStyles.boldLabel);

            if (_scanReport.Candidates.Count == 0)
            {
                EditorGUILayout.HelpBox(T("scan.emptyUnused"), MessageType.Info);
                return;
            }

            // Extension breakdown strip (top 6)
            DrawExtensionBreakdown(_scanReport.ExtensionBreakdown);

            // Toolbar: view toggle, search, selection actions
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Toggle(_useTreeView, T("scan.viewTree"), EditorStyles.miniButtonLeft, GUILayout.Width(96f)))
            {
                _useTreeView = true;
            }
            if (GUILayout.Toggle(!_useTreeView, T("scan.viewList"), EditorStyles.miniButtonRight, GUILayout.Width(104f)))
            {
                _useTreeView = false;
            }

            GUILayout.Space(8f);
            if (GUILayout.Button(T("scan.selectAll"), EditorStyles.miniButton, GUILayout.Width(80f)))
            {
                SetAllCandidatesSelected(true);
            }
            if (GUILayout.Button(T("scan.selectNone"), EditorStyles.miniButton, GUILayout.Width(80f)))
            {
                SetAllCandidatesSelected(false);
            }

            if (_useTreeView)
            {
                if (GUILayout.Button(T("scan.expandAll"), EditorStyles.miniButton, GUILayout.Width(82f)))
                {
                    _scanTreeView.SetAllExpanded(true);
                }
                if (GUILayout.Button(T("scan.collapseAll"), EditorStyles.miniButton, GUILayout.Width(96f)))
                {
                    _scanTreeView.SetAllExpanded(false);
                }
            }

            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            _scanSearchFilter = EditorGUILayout.TextField(T("scan.search"), _scanSearchFilter);

            // Scrollable candidate list / tree
            _scanScrollPos = EditorGUILayout.BeginScrollView(_scanScrollPos, EditorStyles.helpBox);
            if (_useTreeView)
            {
                _scanTreeView.Draw(_scanSearchFilter, PingAssetInProject);
            }
            else
            {
                DrawCandidateSizeList();
            }
            EditorGUILayout.EndScrollView();

            // Footer action bar
            GetScanSelectionStats(out int selectedCount, out long selectedBytes);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(
                TF("scan.selectedSummary", selectedCount, FormatUtils.FormatBytes(selectedBytes)),
                EditorStyles.boldLabel);

            using (new EditorGUI.DisabledScope(selectedCount == 0))
            {
                if (GUILayout.Button(T("scan.archiveButton"), GUILayout.Height(30f), GUILayout.Width(260f)))
                {
                    ExecuteArchiveSelected(selectedCount, selectedBytes);
                }
            }
            EditorGUILayout.EndHorizontal();
        }

        private void DrawExtensionBreakdown(List<ExtensionBreakdownItem> breakdown)
        {
            if (breakdown == null || breakdown.Count == 0)
            {
                return;
            }

            var sb = new StringBuilder();
            int limit = Math.Min(6, breakdown.Count);
            for (int i = 0; i < limit; i++)
            {
                if (i > 0)
                {
                    sb.Append("  |  ");
                }
                ExtensionBreakdownItem item = breakdown[i];
                sb.AppendFormat("{0}: {1} ({2})", item.Extension, FormatUtils.FormatBytes(item.TotalBytes), item.Count);
            }

            EditorGUILayout.LabelField(T("scan.extBreakdown") + ": " + sb.ToString(), EditorStyles.miniLabel);
        }

        private void DrawCandidateSizeList()
        {
            string filter = string.IsNullOrWhiteSpace(_scanSearchFilter) ? string.Empty : _scanSearchFilter.Trim();
            for (int i = 0; i < _scanTreeItems.Count; i++)
            {
                TreeItemEntry item = _scanTreeItems[i];
                if (!string.IsNullOrEmpty(filter) &&
                    item.AssetPath.IndexOf(filter, StringComparison.OrdinalIgnoreCase) < 0)
                {
                    continue;
                }

                EditorGUILayout.BeginHorizontal();
                item.Selected = EditorGUILayout.Toggle(item.Selected, GUILayout.Width(16f));
                GUILayout.Label(new GUIContent(item.AssetPath, item.AssetPath), GUILayout.ExpandWidth(true));
                GUILayout.Label(FormatUtils.FormatBytes(item.FileSizeBytes), EditorStyles.miniLabel, GUILayout.Width(76f));
                if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(40f)))
                {
                    PingAssetInProject(item.AssetPath);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void ExecuteScan()
        {
            _scanReport = UnityArchiveWorkflow.RunScan(_config);
            _scanTreeItems.Clear();
            for (int i = 0; i < _scanReport.Candidates.Count; i++)
            {
                ScanCandidate c = _scanReport.Candidates[i];
                _scanTreeItems.Add(new TreeItemEntry
                {
                    AssetPath = c.AssetPath,
                    FileSizeBytes = c.FileSizeBytes,
                    Selected = c.Selected
                });
            }
            _scanTreeView.Build(_scanTreeItems, true);
        }

        private void ExecuteArchiveSelected(int selectedCount, long selectedBytes)
        {
            if (_config.WarnOnUnsavedScenes && _scanReport != null && _scanReport.HasUnsavedScenes)
            {
                bool proceedUnsaved = EditorUtility.DisplayDialog(
                    T("scan.unsavedWarningTitle"),
                    T("scan.unsavedWarningBody"),
                    T("restore.ok"),
                    T("restore.cancel"));
                if (!proceedUnsaved)
                {
                    return;
                }
            }

            string archiveDir = UnityArchiveWorkflow.GetArchiveDirectoryFullPath(_config);
            string confirmBody = TF("scan.confirmArchiveBody", selectedCount, FormatUtils.FormatBytes(selectedBytes), archiveDir);
            if (_config.PngMode != PngCompressionMode.Lossless || _config.PngMaxResolution != TextureMaxResolution.Original)
            {
                string[] pngLabels = GetPngModeLabels();
                string[] resLabels = GetMaxResLabels();
                confirmBody += TF(
                    "scan.confirmPngSummary",
                    pngLabels[(int)_config.PngMode],
                    resLabels[(int)_config.PngMaxResolution]);
            }

            bool confirmed = EditorUtility.DisplayDialog(
                T("scan.confirmArchiveTitle"),
                confirmBody,
                T("restore.ok"),
                T("restore.cancel"));

            if (!confirmed)
            {
                return;
            }

            List<string> selectedPaths = GetSelectedScanPaths();
            ArchiveBatchResult batch = UnityArchiveWorkflow.RunArchive(_config, selectedPaths, _scanReport != null ? _scanReport.SceneSummary : string.Empty);

            if (batch.Success)
            {
                long savedBytes = Math.Max(0, batch.TotalOriginalBytes - batch.TotalArchiveBytes);
                double percent = FormatUtils.CalculateReductionPercent(batch.TotalOriginalBytes, batch.TotalArchiveBytes);
                string successBody = TF("scan.archiveSuccessBody",
                    batch.TotalArchivedAssets,
                    batch.CreatedArchives.Count,
                    FormatUtils.FormatBytes(batch.TotalOriginalBytes),
                    FormatUtils.FormatBytes(batch.TotalArchiveBytes),
                    FormatUtils.FormatBytes(savedBytes),
                    percent);

                if (batch.TotalTranscodedPngs > 0 || batch.TotalDownscaledPngs > 0)
                {
                    successBody += TF("scan.archiveSuccessPngStats", batch.TotalTranscodedPngs, batch.TotalDownscaledPngs);
                }

                EditorUtility.DisplayDialog(
                    T("scan.archiveSuccessTitle"),
                    successBody,
                    "OK");

                RefreshArchiveList();
                ExecuteScan();
            }
            else
            {
                string errorSummary = string.Join("\n", batch.Errors);
                EditorUtility.DisplayDialog(T("scan.archiveFailedTitle"), errorSummary, "OK");
                RefreshArchiveList();
            }
        }

        private void SetAllCandidatesSelected(bool selected)
        {
            _scanTreeView.SetAllSelected(selected);
        }

        private void GetScanSelectionStats(out int count, out long bytes)
        {
            _scanTreeView.GetSelectionStats(out count, out bytes);
        }

        private List<string> GetSelectedScanPaths()
        {
            return _scanTreeView.GetSelectedPaths();
        }

        // =========================================================================
        // Tab 2: Restore
        // =========================================================================

        private void DrawRestoreTab()
        {
            EditorGUILayout.HelpBox(T("restore.infoBanner"), MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button(T("restore.refresh"), GUILayout.Height(24f), GUILayout.Width(180f)))
            {
                RefreshArchiveList();
            }
            if (GUILayout.Button(T("restore.openFolder"), GUILayout.Height(24f), GUILayout.Width(160f)))
            {
                string dir = UnityArchiveWorkflow.GetArchiveDirectoryFullPath(_config);
                Directory.CreateDirectory(dir);
                EditorUtility.RevealInFinder(dir);
            }
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();

            if (_archives.Count == 0)
            {
                EditorGUILayout.Space(12f);
                EditorGUILayout.HelpBox(
                    TF("restore.empty", UnityArchiveWorkflow.GetArchiveDirectoryFullPath(_config)),
                    MessageType.None);
                return;
            }

            _restoreSearchFilter = EditorGUILayout.TextField(T("scan.search"), _restoreSearchFilter);

            _restoreScrollPos = EditorGUILayout.BeginScrollView(_restoreScrollPos);
            for (int i = 0; i < _archives.Count; i++)
            {
                DrawArchiveCard(_archives[i]);
                EditorGUILayout.Space(4f);
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawArchiveCard(ArchiveInfoSummary archive)
        {
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Title & quick one-click buttons
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(archive.FileName, EditorStyles.boldLabel);

            if (GUILayout.Button(T("restore.restoreAll"), GUILayout.Width(116f), GUILayout.Height(22f)))
            {
                ExecuteOneClickRestore(archive.ZipFullPath, null);
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                return;
            }

            bool isExpanded = _expandedArchives.TryGetValue(archive.ZipFullPath, out bool exp) && exp;
            if (GUILayout.Button(isExpanded ? T("restore.hideContents") : T("restore.showContents"), GUILayout.Width(155f), GUILayout.Height(22f)))
            {
                isExpanded = !isExpanded;
                _expandedArchives[archive.ZipFullPath] = isExpanded;
                if (isExpanded && !_archiveTrees.ContainsKey(archive.ZipFullPath))
                {
                    BuildArchiveTree(archive);
                }
            }

            if (GUILayout.Button(T("restore.deleteZip"), GUILayout.Width(84f), GUILayout.Height(22f)))
            {
                if (EditorUtility.DisplayDialog(
                    T("restore.deleteZipConfirmTitle"),
                    TF("restore.deleteZipConfirmBody", archive.ZipFullPath),
                    T("restore.deleteZip"),
                    T("restore.cancel")))
                {
                    try
                    {
                        File.Delete(archive.ZipFullPath);
                        RefreshArchiveList();
                        EditorGUILayout.EndHorizontal();
                        EditorGUILayout.EndVertical();
                        return;
                    }
                    catch (Exception ex)
                    {
                        EditorUtility.DisplayDialog(T("restore.failedTitle"), ex.Message, "OK");
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            // Metadata line
            long originalBytes = archive.Manifest != null ? archive.Manifest.TotalOriginalBytes : 0;
            long savedBytes = Math.Max(0, originalBytes - archive.ArchiveFileBytes);
            string createdDisplay = FormatIsoTimestamp(archive.Manifest != null ? archive.Manifest.CreatedAtUtc : string.Empty);
            string splitGroup = archive.Manifest != null ? archive.Manifest.SplitGroup : "All";
            int fileCount = archive.Manifest != null ? archive.Manifest.Entries.Count : 0;

            EditorGUILayout.LabelField(
                TF("restore.archiveMeta",
                    createdDisplay,
                    splitGroup,
                    fileCount,
                    FormatUtils.FormatBytes(originalBytes),
                    FormatUtils.FormatBytes(archive.ArchiveFileBytes),
                    FormatUtils.FormatBytes(savedBytes)),
                EditorStyles.miniLabel);

            if (archive.Manifest != null)
            {
                if (archive.Manifest.HasTranscodedEntries)
                {
                    EditorGUILayout.LabelField(T("restore.pngTranscodedBadge"), EditorStyles.miniBoldLabel);
                }
                else if (archive.Manifest.HasDownscaledEntries)
                {
                    EditorGUILayout.LabelField(T("restore.pngDownscaledBadge"), EditorStyles.miniBoldLabel);
                }
            }

            // Expanded partial-restore tree
            if (isExpanded)
            {
                if (!_archiveTrees.TryGetValue(archive.ZipFullPath, out FolderTreeView tree))
                {
                    tree = BuildArchiveTree(archive);
                }

                EditorGUILayout.Space(4f);
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(T("scan.selectAll"), EditorStyles.miniButton, GUILayout.Width(80f)))
                {
                    tree.SetAllSelected(true);
                }
                if (GUILayout.Button(T("scan.selectNone"), EditorStyles.miniButton, GUILayout.Width(80f)))
                {
                    tree.SetAllSelected(false);
                }
                if (GUILayout.Button(T("scan.expandAll"), EditorStyles.miniButton, GUILayout.Width(82f)))
                {
                    tree.SetAllExpanded(true);
                }
                if (GUILayout.Button(T("scan.collapseAll"), EditorStyles.miniButton, GUILayout.Width(96f)))
                {
                    tree.SetAllExpanded(false);
                }
                GUILayout.FlexibleSpace();

                tree.GetSelectionStats(out int selCount, out long selBytes);
                using (new EditorGUI.DisabledScope(selCount == 0))
                {
                    if (GUILayout.Button(TF("restore.restoreSelected", selCount) + " (" + FormatUtils.FormatBytes(selBytes) + ")", GUILayout.Height(22f)))
                    {
                        List<string> selectedPaths = tree.GetSelectedPaths();
                        ExecuteOneClickRestore(archive.ZipFullPath, selectedPaths);
                    }
                }
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                tree.Draw(_restoreSearchFilter);
                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.EndVertical();
        }

        private FolderTreeView BuildArchiveTree(ArchiveInfoSummary archive)
        {
            var tree = new FolderTreeView();
            var items = new List<TreeItemEntry>();
            if (archive.Manifest != null)
            {
                for (int i = 0; i < archive.Manifest.Entries.Count; i++)
                {
                    ArchiveEntryRecord entry = archive.Manifest.Entries[i];
                    items.Add(new TreeItemEntry
                    {
                        AssetPath = entry.AssetPath,
                        FileSizeBytes = entry.OriginalBytes,
                        Selected = true
                    });
                }
            }
            tree.Build(items, true);
            _archiveTrees[archive.ZipFullPath] = tree;
            return tree;
        }

        private void ExecuteOneClickRestore(string zipFullPath, List<string> selectedPathsOrNull)
        {
            RestorePreview preview = UnityArchiveWorkflow.PreviewRestore(zipFullPath, selectedPathsOrNull);
            RestoreConflictPolicy policy = RestoreConflictPolicy.SkipExisting;

            // If there are no conflicts, execute true one-click restore immediately!
            if (preview.ConflictingAssetPaths.Count > 0)
            {
                int choice = EditorUtility.DisplayDialogComplex(
                    T("restore.conflictTitle"),
                    TF("restore.conflictBody", preview.ConflictingAssetPaths.Count),
                    T("restore.conflictOverwrite"),
                    T("restore.cancel"),
                    T("restore.conflictSkip"));

                if (choice == 1)
                {
                    return; // Cancelled
                }

                policy = choice == 0 ? RestoreConflictPolicy.OverwriteExisting : RestoreConflictPolicy.SkipExisting;
            }

            RestoreResult result = UnityArchiveWorkflow.RunRestore(_config, zipFullPath, selectedPathsOrNull, policy);
            if (result.Success)
            {
                EditorUtility.DisplayDialog(
                    T("restore.successTitle"),
                    TF("restore.successBody", result.RestoredAssetPaths.Count, result.SkippedAssetPaths.Count),
                    "OK");
                RefreshArchiveList();
            }
            else
            {
                EditorUtility.DisplayDialog(
                    T("restore.failedTitle"),
                    string.Join("\n", result.Errors),
                    "OK");
            }
        }

        private void RefreshArchiveList()
        {
            _archives = UnityArchiveWorkflow.ListArchives(_config);
            _archiveTrees.Clear();
        }

        // =========================================================================
        // Tab 3: Settings
        // =========================================================================

        private void DrawSettingsTab()
        {
            _settingsScrollPos = EditorGUILayout.BeginScrollView(_settingsScrollPos);

            EditorGUILayout.LabelField(T("settings.general"), EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();

            _config.Language = (UiLanguage)EditorGUILayout.EnumPopup(T("settings.language"), _config.Language);
            _config.ArchiveDirectoryName = EditorGUILayout.TextField(T("settings.archiveDir"), _config.ArchiveDirectoryName);
            _config.CompressionPreset = (ArchiveCompressionPreset)EditorGUILayout.EnumPopup(T("settings.compressionLevel"), _config.CompressionPreset);
            _config.ProtectAllSceneFiles = EditorGUILayout.Toggle(T("settings.protectScenes"), _config.ProtectAllSceneFiles);
            _config.DeleteEmptyFolders = EditorGUILayout.Toggle(T("settings.deleteEmptyFolders"), _config.DeleteEmptyFolders);
            _config.DeleteArchiveAfterFullRestore = EditorGUILayout.Toggle(T("settings.deleteZipOnFullRestore"), _config.DeleteArchiveAfterFullRestore);
            _config.WarnOnUnsavedScenes = EditorGUILayout.Toggle(T("settings.warnUnsaved"), _config.WarnOnUnsavedScenes);

            long minKb = _config.MinFileSizeBytes / 1024L;
            long nextMinKb = Math.Max(0L, EditorGUILayout.LongField(T("settings.minSizeKb"), minKb));
            _config.MinFileSizeBytes = nextMinKb * 1024L;

            if (EditorGUI.EndChangeCheck())
            {
                SettingsStore.Save(_config);
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(8f);

            // PNG compression & resize settings
            EditorGUILayout.LabelField(T("settings.pngSection"), EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            EditorGUI.BeginChangeCheck();
            _config.PngMode = (PngCompressionMode)EditorGUILayout.Popup(T("scan.pngMode"), (int)_config.PngMode, GetPngModeLabels());
            _config.PngMaxResolution = (TextureMaxResolution)EditorGUILayout.Popup(T("scan.maxRes"), (int)_config.PngMaxResolution, GetMaxResLabels());
            _config.PngJpegQuality = EditorGUILayout.IntSlider(
                T("settings.pngQuality"),
                _config.GetClampedJpegQuality(),
                CompresserConfig.MinJpegQuality,
                CompresserConfig.MaxJpegQuality);
            _config.ProtectNormalMapsFromLossy = EditorGUILayout.Toggle(T("settings.protectNormalMaps"), _config.ProtectNormalMapsFromLossy);

            if (EditorGUI.EndChangeCheck())
            {
                SettingsStore.Save(_config);
            }

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(8f);

            // User Exclusions
            EditorGUILayout.LabelField(T("settings.exclusions"), EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);

            // Excluded folders
            EditorGUILayout.LabelField(T("settings.excludedFolders"), EditorStyles.miniBoldLabel);
            for (int i = 0; i < _config.ExcludedFolders.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(_config.ExcludedFolders[i]);
                if (GUILayout.Button("×", GUILayout.Width(24f)))
                {
                    _config.ExcludedFolders.RemoveAt(i);
                    SettingsStore.Save(_config);
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            _newExcludedFolder = EditorGUILayout.TextField(_newExcludedFolder);
            if (GUILayout.Button("...", GUILayout.Width(30f)))
            {
                string picked = EditorUtility.OpenFolderPanel("Select Folder inside Assets", Application.dataPath, string.Empty);
                if (!string.IsNullOrEmpty(picked))
                {
                    string projectRoot = PathUtils.NormalizeAssetPath(SettingsStore.GetProjectRoot());
                    string normPicked = PathUtils.NormalizeAssetPath(picked);
                    if (normPicked.StartsWith(projectRoot + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        _newExcludedFolder = normPicked.Substring(projectRoot.Length + 1);
                    }
                }
            }
            if (GUILayout.Button(T("settings.addFolder"), GUILayout.Width(110f)))
            {
                string norm = PathUtils.NormalizeAssetPath(_newExcludedFolder);
                if (!string.IsNullOrEmpty(norm) && !_config.ExcludedFolders.Contains(norm))
                {
                    _config.ExcludedFolders.Add(norm);
                    _newExcludedFolder = string.Empty;
                    SettingsStore.Save(_config);
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(6f);

            // Excluded extensions
            EditorGUILayout.LabelField(T("settings.excludedExtensions"), EditorStyles.miniBoldLabel);
            for (int i = 0; i < _config.ExcludedExtensions.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField(_config.ExcludedExtensions[i]);
                if (GUILayout.Button("×", GUILayout.Width(24f)))
                {
                    _config.ExcludedExtensions.RemoveAt(i);
                    SettingsStore.Save(_config);
                    break;
                }
                EditorGUILayout.EndHorizontal();
            }

            EditorGUILayout.BeginHorizontal();
            _newExcludedExtension = EditorGUILayout.TextField(_newExcludedExtension);
            if (GUILayout.Button(T("settings.addExtension"), GUILayout.Width(80f)))
            {
                string ext = (_newExcludedExtension ?? string.Empty).Trim();
                if (!string.IsNullOrEmpty(ext))
                {
                    if (!ext.StartsWith(".", StringComparison.Ordinal))
                    {
                        ext = "." + ext;
                    }
                    if (!_config.ExcludedExtensions.Contains(ext))
                    {
                        _config.ExcludedExtensions.Add(ext);
                        _newExcludedExtension = string.Empty;
                        SettingsStore.Save(_config);
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(8f);

            // Built-in protection summary
            EditorGUILayout.LabelField(T("settings.builtinProtection"), EditorStyles.boldLabel);
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(
                T("settings.builtinFolders") + string.Join(", ", AssetSafetyRules.BuiltInCriticalFolders),
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.Space(2f);
            EditorGUILayout.LabelField(
                T("settings.builtinExtensions") + string.Join(", ", AssetSafetyRules.BuiltInCriticalExtensions),
                EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(8f);
            if (GUILayout.Button(T("settings.reset"), GUILayout.Width(140f)))
            {
                _config = new CompresserConfig();
                SettingsStore.Save(_config);
            }

            EditorGUILayout.EndScrollView();
        }

        private static void PingAssetInProject(string assetPath)
        {
            UnityEngine.Object asset = AssetDatabase.LoadMainAssetAtPath(assetPath);
            if (asset != null)
            {
                EditorGUIUtility.PingObject(asset);
                Selection.activeObject = asset;
            }
        }

        private void DrawBatchTab()
        {
            bool busy = _batchRunner != null && _batchRunner.IsRunning;

            EditorGUILayout.HelpBox(T("batch.infoBanner"), MessageType.Info);

            // VPM Repository quick-copy tip
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField(T("batch.vpmTip"), EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.TextField(VpmRepositoryUrl);
            if (GUILayout.Button(T("batch.copyVpmUrl"), GUILayout.Width(210f)))
            {
                EditorGUIUtility.systemCopyBuffer = VpmRepositoryUrl;
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.EndVertical();

            EditorGUILayout.Space(4f);

            // Additional scan root folders
            using (new EditorGUI.DisabledScope(busy))
            {
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(T("batch.scanRoots"), EditorStyles.boldLabel);

                if (_config.BatchScanRootFolders != null)
                {
                    for (int i = 0; i < _config.BatchScanRootFolders.Count; i++)
                    {
                        EditorGUILayout.BeginHorizontal();
                        GUILayout.Label(_config.BatchScanRootFolders[i], EditorStyles.miniLabel);
                        if (GUILayout.Button("X", GUILayout.Width(24f)))
                        {
                            _config.BatchScanRootFolders.RemoveAt(i);
                            SettingsStore.Save(_config);
                            RefreshDiscoveredProjects();
                            GUIUtility.ExitGUI();
                        }
                        EditorGUILayout.EndHorizontal();
                    }
                }

                EditorGUILayout.BeginHorizontal();
                _newBatchScanRoot = EditorGUILayout.TextField(_newBatchScanRoot);
                if (GUILayout.Button("...", GUILayout.Width(32f)))
                {
                    string picked = EditorUtility.OpenFolderPanel(T("batch.scanRoots"), string.Empty, string.Empty);
                    if (!string.IsNullOrEmpty(picked))
                    {
                        _newBatchScanRoot = picked;
                    }
                }
                if (GUILayout.Button(T("batch.addFolder"), GUILayout.Width(120f)))
                {
                    string candidateRoot = (_newBatchScanRoot ?? string.Empty).Trim();
                    if (!string.IsNullOrEmpty(candidateRoot) && Directory.Exists(candidateRoot))
                    {
                        bool exists = false;
                        for (int i = 0; i < _config.BatchScanRootFolders.Count; i++)
                        {
                            if (string.Equals(_config.BatchScanRootFolders[i], candidateRoot, StringComparison.OrdinalIgnoreCase))
                            {
                                exists = true;
                                break;
                            }
                        }

                        if (!exists)
                        {
                            _config.BatchScanRootFolders.Add(candidateRoot);
                            SettingsStore.Save(_config);
                        }

                        _newBatchScanRoot = string.Empty;
                        RefreshDiscoveredProjects();
                    }
                }
                EditorGUILayout.EndHorizontal();

                if (GUILayout.Button(T("batch.refreshProjects"), GUILayout.Height(24f)))
                {
                    RefreshDiscoveredProjects();
                }

                EditorGUILayout.EndVertical();

                EditorGUILayout.Space(4f);

                // Batch execution policy options
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.LabelField(T("batch.options"), EditorStyles.boldLabel);

                EditorGUI.BeginChangeCheck();
                string[] scopePolicyLabels =
                {
                    T("batch.scopePolicy.allScenes"),
                    T("batch.scopePolicy.lastScene")
                };
                _config.BatchScopePolicy = (BatchScanScopePolicy)EditorGUILayout.Popup(
                    T("batch.scopePolicy"),
                    (int)_config.BatchScopePolicy,
                    scopePolicyLabels);

                string[] splitLabels =
                {
                    T("scan.splitMode.single"),
                    T("scan.splitMode.folder")
                };
                _config.SplitMode = (ArchiveSplitMode)EditorGUILayout.Popup(
                    T("scan.splitMode"),
                    (int)_config.SplitMode,
                    splitLabels);

                _config.PngMode = (PngCompressionMode)EditorGUILayout.Popup(
                    T("scan.pngMode"),
                    (int)_config.PngMode,
                    GetPngModeLabels());

                _config.PngMaxResolution = (TextureMaxResolution)EditorGUILayout.Popup(
                    T("scan.maxRes"),
                    (int)_config.PngMaxResolution,
                    GetMaxResLabels());

                if (EditorGUI.EndChangeCheck())
                {
                    SettingsStore.Save(_config);
                }

                EditorGUILayout.EndVertical();
            }

            EditorGUILayout.Space(4f);

            // Selection bar
            int selectedCount = 0;
            int actionableCount = 0;
            if (_discoveredProjects != null)
            {
                for (int i = 0; i < _discoveredProjects.Count; i++)
                {
                    DiscoveredProject p = _discoveredProjects[i];
                    if (p != null && p.Selected)
                    {
                        selectedCount++;
                        if (p.IsCompatibleUnity && !p.IsCurrentProject)
                        {
                            actionableCount++;
                        }
                    }
                }
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(
                TF("batch.projectCount", _discoveredProjects != null ? _discoveredProjects.Count : 0, selectedCount),
                EditorStyles.boldLabel);
            GUILayout.FlexibleSpace();
            using (new EditorGUI.DisabledScope(busy))
            {
                if (GUILayout.Button(T("scan.selectAll"), EditorStyles.miniButtonLeft, GUILayout.Width(96f)))
                {
                    for (int i = 0; i < _discoveredProjects.Count; i++)
                    {
                        DiscoveredProject p = _discoveredProjects[i];
                        if (p != null)
                        {
                            p.Selected = p.IsCompatibleUnity && !p.IsCurrentProject;
                        }
                    }
                }
                if (GUILayout.Button(T("scan.selectNone"), EditorStyles.miniButtonRight, GUILayout.Width(84f)))
                {
                    for (int i = 0; i < _discoveredProjects.Count; i++)
                    {
                        DiscoveredProject p = _discoveredProjects[i];
                        if (p != null)
                        {
                            p.Selected = false;
                        }
                    }
                }
            }
            EditorGUILayout.EndHorizontal();

            // Project list
            _batchScrollPos = EditorGUILayout.BeginScrollView(_batchScrollPos, GUILayout.ExpandWidth(true));
            if (_discoveredProjects == null || _discoveredProjects.Count == 0)
            {
                EditorGUILayout.HelpBox(T("batch.noProjects"), MessageType.None);
            }
            else
            {
                for (int i = 0; i < _discoveredProjects.Count; i++)
                {
                    DiscoveredProject project = _discoveredProjects[i];
                    if (project == null)
                    {
                        continue;
                    }

                    EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                    EditorGUILayout.BeginHorizontal();

                    using (new EditorGUI.DisabledScope(busy || !project.IsCompatibleUnity))
                    {
                        project.Selected = EditorGUILayout.Toggle(project.Selected, GUILayout.Width(18f));
                    }

                    GUILayout.Label(project.ProjectName, EditorStyles.boldLabel, GUILayout.Width(160f));

                    string installBadge;
                    if (project.InstallKind == ToolInstallKind.UpmOrVpmPackage)
                    {
                        installBadge = T("batch.badge.upm");
                    }
                    else if (project.InstallKind == ToolInstallKind.AssetsFolder)
                    {
                        installBadge = TF(
                            "batch.badge.installed",
                            string.IsNullOrEmpty(project.InstalledToolVersion) ? "?" : project.InstalledToolVersion);
                    }
                    else
                    {
                        installBadge = T("batch.badge.notInstalled");
                    }
                    GUILayout.Label(installBadge, EditorStyles.miniLabel);

                    string unityBadge = project.IsCompatibleUnity
                        ? "[" + (string.IsNullOrEmpty(project.EditorVersion) ? "2022.3+" : project.EditorVersion) + "]"
                        : TF("batch.badge.incompatible", string.IsNullOrEmpty(project.EditorVersion) ? "?" : project.EditorVersion);
                    GUILayout.Label(unityBadge, EditorStyles.miniLabel);

                    if (project.IsCurrentProject)
                    {
                        GUILayout.Label(T("batch.badge.current"), EditorStyles.miniBoldLabel);
                    }
                    else if (project.IsLockedByUnity)
                    {
                        GUILayout.Label(T("batch.badge.locked"), EditorStyles.miniBoldLabel);
                    }

                    GUILayout.Label("[" + project.DiscoverySource + "]", EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();

                    if (GUILayout.Button(T("batch.openFolder"), EditorStyles.miniButton, GUILayout.Width(52f)))
                    {
                        EditorUtility.RevealInFinder(project.ProjectPath);
                    }

                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.BeginHorizontal();
                    GUILayout.Label(project.ProjectPath, EditorStyles.miniLabel);
                    if (!string.IsNullOrEmpty(project.LastStatusMessage))
                    {
                        GUILayout.FlexibleSpace();
                        string statusPrefix = string.Empty;
                        if (project.Status == BatchProjectStatus.Succeeded)
                        {
                            statusPrefix = "[OK] ";
                        }
                        else if (project.Status == BatchProjectStatus.Failed)
                        {
                            statusPrefix = "[ERR] ";
                        }
                        else if (project.Status == BatchProjectStatus.Running)
                        {
                            statusPrefix = "[RUN] ";
                        }
                        GUILayout.Label(statusPrefix + project.LastStatusMessage, EditorStyles.miniBoldLabel);
                    }
                    EditorGUILayout.EndHorizontal();

                    EditorGUILayout.EndVertical();
                }
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.Space(4f);

            // Live batch progress bar
            if (busy)
            {
                float progress = _batchRunner.TotalQueued > 0
                    ? Mathf.Clamp01((float)_batchRunner.CurrentIndex / _batchRunner.TotalQueued)
                    : 0f;
                Rect rect = EditorGUILayout.GetControlRect(false, 22f);
                string label = _batchRunner.StopRequested
                    ? T("batch.stopping")
                    : TF(
                        "batch.progress",
                        Math.Min(_batchRunner.CurrentIndex + 1, Math.Max(1, _batchRunner.TotalQueued)),
                        _batchRunner.TotalQueued,
                        _batchRunner.CurrentProjectName ?? string.Empty);
                EditorGUI.ProgressBar(rect, progress, label);

                using (new EditorGUI.DisabledScope(_batchRunner.StopRequested))
                {
                    if (GUILayout.Button(T("batch.stopBtn"), GUILayout.Height(24f)))
                    {
                        _batchRunner.RequestStopAfterCurrent();
                    }
                }
            }

            // Bottom action buttons
            using (new EditorGUI.DisabledScope(busy || actionableCount == 0))
            {
                EditorGUILayout.BeginHorizontal();
                if (GUILayout.Button(TF("batch.installOnlyBtn", actionableCount), GUILayout.Height(30f)))
                {
                    MultiProjectBatchRunner.InstallToolOnly(
                        _discoveredProjects,
                        out int okCount,
                        out int failCount,
                        out List<string> errors);

                    string body = TF("batch.installResultBody", okCount, failCount);
                    if (errors != null && errors.Count > 0)
                    {
                        body += "\n\n" + string.Join("\n", errors);
                    }
                    EditorUtility.DisplayDialog(T("batch.installResultTitle"), body, "OK");
                }

                if (GUILayout.Button(TF("batch.installAndCompressBtn", actionableCount), GUILayout.Height(30f)))
                {
                    if (EditorUtility.DisplayDialog(
                        T("batch.confirmBatchTitle"),
                        TF("batch.confirmBatchBody", actionableCount),
                        "OK",
                        "Cancel"))
                    {
                        bool started = _batchRunner.StartBatchCompress(
                            _discoveredProjects,
                            _config,
                            () => Repaint(),
                            ShowBatchCompletionDialog);

                        if (!started && !string.IsNullOrEmpty(_batchRunner.LastRunnerError))
                        {
                            EditorUtility.DisplayDialog(
                                T("scan.archiveFailedTitle"),
                                _batchRunner.LastRunnerError,
                                "OK");
                        }
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private void RefreshDiscoveredProjects()
        {
            string currentRoot = SettingsStore.GetProjectRoot();
            List<string> customRoots = _config != null ? _config.BatchScanRootFolders : null;
            _discoveredProjects = ProjectDiscoveryService.DiscoverProjects(currentRoot, customRoots);
        }

        private void ShowBatchCompletionDialog(MultiProjectBatchRunner runner)
        {
            Repaint();
            if (runner == null)
            {
                return;
            }

            EditorUtility.DisplayDialog(
                T("batch.doneTitle"),
                TF(
                    "batch.doneBody",
                    runner.SucceededCount,
                    runner.SkippedOrEmptyCount,
                    runner.FailedCount,
                    runner.TotalArchivedFiles,
                    MultiProjectBatchRunner.FormatBytes(runner.TotalSavedBytes)),
                "OK");
        }

        private static string FormatIsoTimestamp(string isoUtc)
        {
            if (string.IsNullOrWhiteSpace(isoUtc))
            {
                return "-";
            }

            if (DateTime.TryParse(isoUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime dt))
            {
                return dt.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            }

            return isoUtc;
        }

        private string[] GetPngModeLabels()
        {
            return new[]
            {
                T("scan.pngMode.lossless"),
                T("scan.pngMode.lossy")
            };
        }

        private string[] GetMaxResLabels()
        {
            return new[]
            {
                T("scan.maxRes.original"),
                T("scan.maxRes.2048"),
                T("scan.maxRes.1024"),
                T("scan.maxRes.512")
            };
        }

        private string T(string key)
        {
            return Localization.Get(_config != null ? _config.Language : UiLanguage.Japanese, key);
        }

        private string TF(string key, params object[] args)
        {
            return Localization.Format(_config != null ? _config.Language : UiLanguage.Japanese, key, args);
        }
    }
}
