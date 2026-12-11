using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UnityIntegration
{
    public sealed class ScanCandidate
    {
        public string AssetPath = string.Empty;
        public string Extension = string.Empty;
        public long FileSizeBytes;
        public bool Selected = true;
    }

    public sealed class ExtensionBreakdownItem
    {
        public string Extension = string.Empty;
        public int Count;
        public long TotalBytes;
    }

    public sealed class ScanReport
    {
        public int TotalAssetFiles;
        public int ProtectedAssetCount;
        public bool HasUnsavedScenes;
        public string SceneSummary = string.Empty;
        public HashSet<string> UsedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        public List<ScanCandidate> Candidates = new List<ScanCandidate>();
        public List<ExtensionBreakdownItem> ExtensionBreakdown = new List<ExtensionBreakdownItem>();

        public long TotalCandidateBytes
        {
            get
            {
                long sum = 0;
                for (int i = 0; i < Candidates.Count; i++)
                {
                    sum += Candidates[i].FileSizeBytes;
                }
                return sum;
            }
        }
    }

    /// <summary>
    /// Scans Hierarchy objects, SerializedProperties, indirect AssetDatabase dependencies, and project graphics/scene
    /// settings so that nothing required for VRChat SDK avatar upload is mistakenly marked as unused.
    /// </summary>
    public static class DependencyScanner
    {
        public static ScanReport Scan(CompresserConfig config, Action<float, string> progressCallback = null)
        {
            if (config == null)
            {
                config = new CompresserConfig();
            }

            string projectRoot = SettingsStore.GetProjectRoot();
            var report = new ScanReport();

            // Check unsaved scenes
            var loadedSceneNames = new List<string>();
            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene scene = SceneManager.GetSceneAt(i);
                if (scene.IsValid() && scene.isLoaded)
                {
                    if (scene.isDirty)
                    {
                        report.HasUnsavedScenes = true;
                    }
                    loadedSceneNames.Add(string.IsNullOrEmpty(scene.name) ? "(Untitled)" : scene.name);
                }
            }

            report.SceneSummary = loadedSceneNames.Count > 0
                ? string.Join(", ", loadedSceneNames)
                : "(No Loaded Scene)";

            progressCallback?.Invoke(0.1f, "Collecting Hierarchy & dependency graph...");

            // 1. Collect all directly and indirectly referenced asset paths
            HashSet<string> usedAssets = CollectUsedAssetPaths(config, progressCallback);
            report.UsedAssetPaths = usedAssets;

            progressCallback?.Invoke(0.65f, "Scanning Assets folder...");

            // 2. Enumerate all files inside Assets/ and evaluate safety rules
            string[] allAssetPaths = AssetDatabase.GetAllAssetPaths();
            var extStats = new Dictionary<string, ExtensionBreakdownItem>(StringComparer.OrdinalIgnoreCase);

            for (int i = 0; i < allAssetPaths.Length; i++)
            {
                string rawPath = allAssetPaths[i];
                string normalized = PathUtils.NormalizeAssetPath(rawPath);
                if (!PathUtils.IsSafeAssetsRelativePath(normalized))
                {
                    continue;
                }

                if (AssetDatabase.IsValidFolder(normalized))
                {
                    continue;
                }

                string fullPath;
                try
                {
                    fullPath = PathUtils.ResolveSafeFullPath(projectRoot, normalized);
                }
                catch
                {
                    continue;
                }

                if (!File.Exists(fullPath))
                {
                    continue;
                }

                report.TotalAssetFiles++;
                long fileSize = 0;
                try
                {
                    fileSize = new FileInfo(fullPath).Length;
                }
                catch
                {
                    fileSize = 0;
                }

                SafetyEvaluation eval = AssetSafetyRules.Evaluate(normalized, fileSize, usedAssets, config);
                if (eval.IsProtected)
                {
                    report.ProtectedAssetCount++;
                    continue;
                }

                string ext = Path.GetExtension(normalized);
                if (string.IsNullOrEmpty(ext))
                {
                    ext = "(none)";
                }
                else
                {
                    ext = ext.ToLowerInvariant();
                }

                report.Candidates.Add(new ScanCandidate
                {
                    AssetPath = normalized,
                    Extension = ext,
                    FileSizeBytes = fileSize,
                    Selected = true
                });

                if (!extStats.TryGetValue(ext, out ExtensionBreakdownItem item))
                {
                    item = new ExtensionBreakdownItem { Extension = ext };
                    extStats[ext] = item;
                }

                item.Count++;
                item.TotalBytes += fileSize;
            }

            report.Candidates.Sort((a, b) => b.FileSizeBytes.CompareTo(a.FileSizeBytes));
            report.ExtensionBreakdown.AddRange(extStats.Values);
            report.ExtensionBreakdown.Sort((a, b) => b.TotalBytes.CompareTo(a.TotalBytes));

            progressCallback?.Invoke(1f, "Scan complete.");
            return report;
        }

        private static HashSet<string> CollectUsedAssetPaths(CompresserConfig config, Action<float, string> progressCallback)
        {
            var seedAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rootObjectsToInspect = new List<GameObject>();

            // Collect roots according to scope mode
            switch (config.ScanScope)
            {
                case ScanScopeMode.SelectedObjects:
                    GameObject[] selected = Selection.gameObjects;
                    if (selected != null)
                    {
                        for (int i = 0; i < selected.Length; i++)
                        {
                            if (selected[i] != null)
                            {
                                rootObjectsToInspect.Add(selected[i]);
                            }
                        }
                    }
                    break;

                case ScanScopeMode.AllLoadedScenes:
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        Scene scene = SceneManager.GetSceneAt(i);
                        CollectSceneRootsAndPath(scene, rootObjectsToInspect, seedAssetPaths);
                    }
                    break;

                case ScanScopeMode.AllProjectScenes:
                    // Include all loaded scenes (captures unsaved changes)
                    for (int i = 0; i < SceneManager.sceneCount; i++)
                    {
                        Scene scene = SceneManager.GetSceneAt(i);
                        CollectSceneRootsAndPath(scene, rootObjectsToInspect, seedAssetPaths);
                    }

                    // Also include every .unity scene file in Assets/
                    string[] sceneGuids = AssetDatabase.FindAssets("t:Scene", new[] { "Assets" });
                    for (int i = 0; i < sceneGuids.Length; i++)
                    {
                        string scenePath = PathUtils.NormalizeAssetPath(AssetDatabase.GUIDToAssetPath(sceneGuids[i]));
                        if (PathUtils.IsSafeAssetsRelativePath(scenePath))
                        {
                            seedAssetPaths.Add(scenePath);
                        }
                    }
                    break;

                case ScanScopeMode.ActiveScene:
                default:
                    Scene activeScene = SceneManager.GetActiveScene();
                    CollectSceneRootsAndPath(activeScene, rootObjectsToInspect, seedAssetPaths);
                    break;
            }

            // Inspect all Hierarchy GameObjects (including inactive children)
            var visitedObjects = new HashSet<int>();
            for (int i = 0; i < rootObjectsToInspect.Count; i++)
            {
                CollectFromGameObjectHierarchy(rootObjectsToInspect[i], visitedObjects, seedAssetPaths);
            }

            // Protect global lighting / skybox references in the active scene
            if (RenderSettings.skybox != null)
            {
                AddObjectAssetPath(RenderSettings.skybox, seedAssetPaths);
            }

            progressCallback?.Invoke(0.35f, "Resolving indirect AssetDatabase dependencies...");

            // Fixed-point recursive expansion:
            // Combine AssetDatabase.GetDependencies(path, true) with SerializedObject inspection of loaded
            // ScriptableObjects/Animators/Prefabs so VRC ExpressionMenu/Parameters, Modular Avatar, VRCFury, etc.
            // are never missed.
            var expanded = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var queue = new Queue<string>();

            foreach (string seed in seedAssetPaths)
            {
                if (expanded.Add(seed))
                {
                    queue.Enqueue(seed);
                }
            }

            while (queue.Count > 0)
            {
                string currentPath = queue.Dequeue();

                // 1. Unity native dependency graph (recursive)
                string[] deps = AssetDatabase.GetDependencies(currentPath, true);
                for (int i = 0; i < deps.Length; i++)
                {
                    string depNorm = PathUtils.NormalizeAssetPath(deps[i]);
                    if (PathUtils.IsSafeAssetsRelativePath(depNorm) && expanded.Add(depNorm))
                    {
                        queue.Enqueue(depNorm);
                    }
                }

                // 2. Extra SerializedObject safety pass for Unity serialized assets (VRC menus, controllers, prefabs, ScriptableObjects)
                string ext = Path.GetExtension(currentPath);
                if (ShouldInspectSerializedSubAssets(ext))
                {
                    UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(currentPath);
                    if (subAssets != null)
                    {
                        for (int s = 0; s < subAssets.Length; s++)
                        {
                            UnityEngine.Object subObj = subAssets[s];
                            if (subObj == null)
                            {
                                continue;
                            }

                            CollectSerializedObjectReferences(subObj, expanded, queue);
                        }
                    }
                }
            }

            return expanded;
        }

        private static void CollectSceneRootsAndPath(
            Scene scene,
            List<GameObject> rootObjects,
            HashSet<string> seedAssetPaths)
        {
            if (!scene.IsValid() || !scene.isLoaded)
            {
                return;
            }

            if (!string.IsNullOrEmpty(scene.path))
            {
                string normScene = PathUtils.NormalizeAssetPath(scene.path);
                if (PathUtils.IsSafeAssetsRelativePath(normScene))
                {
                    seedAssetPaths.Add(normScene);
                }
            }

            GameObject[] roots = scene.GetRootGameObjects();
            for (int r = 0; r < roots.Length; r++)
            {
                if (roots[r] != null)
                {
                    rootObjects.Add(roots[r]);
                }
            }
        }

        private static void CollectFromGameObjectHierarchy(
            GameObject root,
            HashSet<int> visitedObjectIds,
            HashSet<string> seedAssetPaths)
        {
            if (root == null)
            {
                return;
            }

            // Collect prefab source if this GameObject is a prefab instance
            UnityEngine.Object prefabSource = PrefabUtility.GetCorrespondingObjectFromSource(root);
            if (prefabSource != null)
            {
                AddObjectAssetPath(prefabSource, seedAssetPaths);
            }

            // Include inactive children by walking Transform hierarchy explicitly
            var stack = new Stack<Transform>();
            stack.Push(root.transform);

            while (stack.Count > 0)
            {
                Transform tr = stack.Pop();
                if (tr == null)
                {
                    continue;
                }

                GameObject go = tr.gameObject;
                if (!visitedObjectIds.Add(go.GetInstanceID()))
                {
                    continue;
                }

                UnityEngine.Object goPrefab = PrefabUtility.GetCorrespondingObjectFromSource(go);
                if (goPrefab != null)
                {
                    AddObjectAssetPath(goPrefab, seedAssetPaths);
                }

                Component[] components = go.GetComponents<Component>();
                for (int c = 0; c < components.Length; c++)
                {
                    Component comp = components[c];
                    if (comp == null)
                    {
                        continue;
                    }

                    // Unity built-in dependency collector
                    UnityEngine.Object[] nativeDeps = EditorUtility.CollectDependencies(new UnityEngine.Object[] { comp });
                    for (int d = 0; d < nativeDeps.Length; d++)
                    {
                        AddObjectAssetPath(nativeDeps[d], seedAssetPaths);
                    }

                    // SerializedObject walk for custom VRChat / NDMF / Modular Avatar / VRCFury fields
                    CollectSerializedObjectReferencesToSet(comp, seedAssetPaths);
                }

                for (int childIndex = 0; childIndex < tr.childCount; childIndex++)
                {
                    stack.Push(tr.GetChild(childIndex));
                }
            }
        }

        private static void CollectSerializedObjectReferencesToSet(UnityEngine.Object target, HashSet<string> targetSet)
        {
            if (target == null)
            {
                return;
            }

            try
            {
                using (var so = new SerializedObject(target))
                {
                    SerializedProperty prop = so.GetIterator();
                    bool enterChildren = true;
                    while (prop.Next(enterChildren))
                    {
                        enterChildren = true;
                        if (prop.propertyType == SerializedPropertyType.ObjectReference)
                        {
                            AddObjectAssetPath(prop.objectReferenceValue, targetSet);
                        }
                    }
                }
            }
            catch
            {
                // Ignore objects that cannot be wrapped in SerializedObject
            }
        }

        private static void CollectSerializedObjectReferences(
            UnityEngine.Object target,
            HashSet<string> expanded,
            Queue<string> queue)
        {
            if (target == null)
            {
                return;
            }

            try
            {
                using (var so = new SerializedObject(target))
                {
                    SerializedProperty prop = so.GetIterator();
                    bool enterChildren = true;
                    while (prop.Next(enterChildren))
                    {
                        enterChildren = true;
                        if (prop.propertyType == SerializedPropertyType.ObjectReference && prop.objectReferenceValue != null)
                        {
                            string path = PathUtils.NormalizeAssetPath(AssetDatabase.GetAssetPath(prop.objectReferenceValue));
                            if (PathUtils.IsSafeAssetsRelativePath(path) && expanded.Add(path))
                            {
                                queue.Enqueue(path);
                            }
                        }
                    }
                }
            }
            catch
            {
                // Ignore non-serializable sub-assets
            }
        }

        private static void AddObjectAssetPath(UnityEngine.Object obj, HashSet<string> targetSet)
        {
            if (obj == null)
            {
                return;
            }

            string path = PathUtils.NormalizeAssetPath(AssetDatabase.GetAssetPath(obj));
            if (PathUtils.IsSafeAssetsRelativePath(path))
            {
                targetSet.Add(path);
            }
        }

        private static bool ShouldInspectSerializedSubAssets(string extension)
        {
            if (string.IsNullOrEmpty(extension))
            {
                return false;
            }

            return string.Equals(extension, ".asset", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".controller", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".overrideController", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".prefab", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".mat", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(extension, ".anim", StringComparison.OrdinalIgnoreCase);
        }
    }
}
