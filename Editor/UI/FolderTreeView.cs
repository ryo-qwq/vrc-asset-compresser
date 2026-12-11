using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UI
{
    public sealed class TreeItemEntry
    {
        public string AssetPath = string.Empty;
        public long FileSizeBytes;
        public bool Selected = true;
    }

    /// <summary>
    /// Reusable hierarchical folder tree drawer for IMGUI EditorWindows with tri-state folder checkboxes,
    /// search filtering, size summaries, and optional per-file ping actions.
    /// </summary>
    public sealed class FolderTreeView
    {
        private sealed class TreeNode
        {
            public string Name = string.Empty;
            public string FullPath = string.Empty;
            public bool IsFolder;
            public bool Expanded = true;
            public TreeItemEntry FileEntry;
            public readonly List<TreeNode> Children = new List<TreeNode>();
            public readonly Dictionary<string, TreeNode> ChildMap = new Dictionary<string, TreeNode>(StringComparer.OrdinalIgnoreCase);
            public long CachedTotalBytes;
            public int CachedFileCount;
        }

        private readonly TreeNode _root = new TreeNode { Name = "Root", FullPath = string.Empty, IsFolder = true, Expanded = true };
        private readonly List<TreeItemEntry> _allItems = new List<TreeItemEntry>();

        public int TotalCount
        {
            get { return _allItems.Count; }
        }

        public void Build(IEnumerable<TreeItemEntry> entries, bool expandByDefault = true)
        {
            _root.Children.Clear();
            _root.ChildMap.Clear();
            _allItems.Clear();

            if (entries == null)
            {
                return;
            }

            foreach (TreeItemEntry entry in entries)
            {
                if (entry == null || string.IsNullOrEmpty(entry.AssetPath))
                {
                    continue;
                }

                _allItems.Add(entry);
                string normalized = PathUtils.NormalizeAssetPath(entry.AssetPath);
                string[] parts = normalized.Split('/');

                TreeNode current = _root;
                string runningPath = string.Empty;
                for (int i = 0; i < parts.Length; i++)
                {
                    string part = parts[i];
                    runningPath = string.IsNullOrEmpty(runningPath) ? part : runningPath + "/" + part;
                    bool isLeaf = i == parts.Length - 1;

                    if (!current.ChildMap.TryGetValue(part, out TreeNode child))
                    {
                        child = new TreeNode
                        {
                            Name = part,
                            FullPath = runningPath,
                            IsFolder = !isLeaf,
                            Expanded = expandByDefault,
                            FileEntry = isLeaf ? entry : null
                        };
                        current.ChildMap[part] = child;
                        current.Children.Add(child);
                    }
                    else if (isLeaf)
                    {
                        child.FileEntry = entry;
                    }

                    current = child;
                }
            }

            SortAndAggregate(_root);
        }

        public void SetAllSelected(bool selected)
        {
            for (int i = 0; i < _allItems.Count; i++)
            {
                _allItems[i].Selected = selected;
            }
        }

        public void SetAllExpanded(bool expanded)
        {
            SetExpandedRecursive(_root, expanded);
            _root.Expanded = true;
        }

        public void GetSelectionStats(out int selectedCount, out long selectedBytes)
        {
            selectedCount = 0;
            selectedBytes = 0;
            for (int i = 0; i < _allItems.Count; i++)
            {
                if (_allItems[i].Selected)
                {
                    selectedCount++;
                    selectedBytes += _allItems[i].FileSizeBytes;
                }
            }
        }

        public List<string> GetSelectedPaths()
        {
            var selected = new List<string>();
            for (int i = 0; i < _allItems.Count; i++)
            {
                if (_allItems[i].Selected)
                {
                    selected.Add(_allItems[i].AssetPath);
                }
            }
            return selected;
        }

        public void Draw(string searchFilter, Action<string> onPingAsset = null)
        {
            string filter = string.IsNullOrWhiteSpace(searchFilter) ? string.Empty : searchFilter.Trim();
            for (int i = 0; i < _root.Children.Count; i++)
            {
                DrawNode(_root.Children[i], 0, filter, onPingAsset);
            }
        }

        private void DrawNode(TreeNode node, int depth, string filter, Action<string> onPingAsset)
        {
            if (!MatchesFilter(node, filter))
            {
                return;
            }

            EditorGUILayout.BeginHorizontal();
            GUILayout.Space(depth * 16f);

            if (node.IsFolder)
            {
                GetFolderSelectionState(node, out bool allSelected, out bool anySelected);
                bool mixed = anySelected && !allSelected;

                EditorGUI.showMixedValue = mixed;
                EditorGUI.BeginChangeCheck();
                bool nextState = EditorGUILayout.Toggle(allSelected, GUILayout.Width(16f));
                bool changed = EditorGUI.EndChangeCheck();
                EditorGUI.showMixedValue = false;

                if (changed)
                {
                    SetFolderSelectedRecursive(node, nextState);
                }

                string label = string.Format("{0}  ({1}, {2})", node.Name, node.CachedFileCount, FormatUtils.FormatBytes(node.CachedTotalBytes));
                node.Expanded = EditorGUILayout.Foldout(node.Expanded, label, true);
                EditorGUILayout.EndHorizontal();

                if (node.Expanded)
                {
                    for (int i = 0; i < node.Children.Count; i++)
                    {
                        DrawNode(node.Children[i], depth + 1, filter, onPingAsset);
                    }
                }
            }
            else if (node.FileEntry != null)
            {
                node.FileEntry.Selected = EditorGUILayout.Toggle(node.FileEntry.Selected, GUILayout.Width(16f));
                GUILayout.Label(new GUIContent(node.Name, node.FileEntry.AssetPath), GUILayout.ExpandWidth(true));
                GUILayout.Label(FormatUtils.FormatBytes(node.FileEntry.FileSizeBytes), EditorStyles.miniLabel, GUILayout.Width(72f));

                if (onPingAsset != null)
                {
                    if (GUILayout.Button("Ping", EditorStyles.miniButton, GUILayout.Width(40f)))
                    {
                        onPingAsset(node.FileEntry.AssetPath);
                    }
                }

                EditorGUILayout.EndHorizontal();
            }
            else
            {
                EditorGUILayout.EndHorizontal();
            }
        }

        private static bool MatchesFilter(TreeNode node, string filter)
        {
            if (string.IsNullOrEmpty(filter))
            {
                return true;
            }

            if (!node.IsFolder)
            {
                return node.FileEntry != null &&
                       node.FileEntry.AssetPath.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
            }

            for (int i = 0; i < node.Children.Count; i++)
            {
                if (MatchesFilter(node.Children[i], filter))
                {
                    return true;
                }
            }

            return false;
        }

        private static void SortAndAggregate(TreeNode node)
        {
            if (!node.IsFolder)
            {
                node.CachedFileCount = node.FileEntry != null ? 1 : 0;
                node.CachedTotalBytes = node.FileEntry != null ? node.FileEntry.FileSizeBytes : 0;
                return;
            }

            long sumBytes = 0;
            int sumFiles = 0;
            for (int i = 0; i < node.Children.Count; i++)
            {
                SortAndAggregate(node.Children[i]);
                sumBytes += node.Children[i].CachedTotalBytes;
                sumFiles += node.Children[i].CachedFileCount;
            }

            node.CachedTotalBytes = sumBytes;
            node.CachedFileCount = sumFiles;

            // Folders first (largest first), then files (largest first)
            node.Children.Sort((a, b) =>
            {
                if (a.IsFolder != b.IsFolder)
                {
                    return a.IsFolder ? -1 : 1;
                }

                int sizeCmp = b.CachedTotalBytes.CompareTo(a.CachedTotalBytes);
                if (sizeCmp != 0)
                {
                    return sizeCmp;
                }

                return string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
            });
        }

        private static void GetFolderSelectionState(TreeNode node, out bool allSelected, out bool anySelected)
        {
            allSelected = true;
            anySelected = false;
            CollectSelectionState(node, ref allSelected, ref anySelected);
            if (!anySelected)
            {
                allSelected = false;
            }
        }

        private static void CollectSelectionState(TreeNode node, ref bool allSelected, ref bool anySelected)
        {
            if (!node.IsFolder)
            {
                if (node.FileEntry != null)
                {
                    if (node.FileEntry.Selected)
                    {
                        anySelected = true;
                    }
                    else
                    {
                        allSelected = false;
                    }
                }
                return;
            }

            for (int i = 0; i < node.Children.Count; i++)
            {
                CollectSelectionState(node.Children[i], ref allSelected, ref anySelected);
            }
        }

        private static void SetFolderSelectedRecursive(TreeNode node, bool selected)
        {
            if (!node.IsFolder)
            {
                if (node.FileEntry != null)
                {
                    node.FileEntry.Selected = selected;
                }
                return;
            }

            for (int i = 0; i < node.Children.Count; i++)
            {
                SetFolderSelectedRecursive(node.Children[i], selected);
            }
        }

        private static void SetExpandedRecursive(TreeNode node, bool expanded)
        {
            if (!node.IsFolder)
            {
                return;
            }

            node.Expanded = expanded;
            for (int i = 0; i < node.Children.Count; i++)
            {
                SetExpandedRecursive(node.Children[i], expanded);
            }
        }
    }
}
