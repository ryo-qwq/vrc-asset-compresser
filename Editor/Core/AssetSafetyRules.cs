using System;
using System.Collections.Generic;
using System.IO;

namespace VrcAssetCompresser.Core
{
    public enum ProtectionReason
    {
        None = 0,
        OutsideAssetsFolder = 1,
        MetaFile = 2,
        UsedByHierarchyOrDependency = 3,
        BuildCriticalExtension = 4,
        BuildCriticalFileName = 5,
        BuildCriticalFolder = 6,
        SceneFileProtected = 7,
        UserExcludedFolder = 8,
        UserExcludedExtension = 9,
        BelowMinimumFileSize = 10
    }

    public readonly struct SafetyEvaluation
    {
        public bool IsProtected { get; }
        public ProtectionReason Reason { get; }
        public string Detail { get; }

        public SafetyEvaluation(bool isProtected, ProtectionReason reason, string detail)
        {
            IsProtected = isProtected;
            Reason = reason;
            Detail = detail ?? string.Empty;
        }

        public static SafetyEvaluation Allowed()
        {
            return new SafetyEvaluation(false, ProtectionReason.None, string.Empty);
        }

        public static SafetyEvaluation Protected(ProtectionReason reason, string detail = "")
        {
            return new SafetyEvaluation(true, reason, detail);
        }
    }

    /// <summary>
    /// Determines whether an asset file is safe to archive without breaking Unity compilation or VRChat SDK avatar uploads.
    /// </summary>
    public static class AssetSafetyRules
    {
        // Code, native binaries, shaders, and editor UI assets that can cause compile errors or VRCSDK upload failures if removed.
        private static readonly HashSet<string> CriticalExtensions = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            // C# scripts, assemblies, compiler config
            ".cs", ".dll", ".asmdef", ".asmref", ".rsp", ".pdb", ".winmd",
            // Native plugins
            ".so", ".dylib", ".bundle", ".a", ".jslib", ".c", ".cpp", ".h", ".mm", ".m", ".aar", ".jar", ".framework",
            // Shaders & shader includes (lilToon, Poiyomi, VRCSDK, etc. rely on Shader.Find / #include / fallback variants)
            ".shader", ".hlsl", ".cginc", ".glslinc", ".compute", ".shadergraph", ".shadersubgraph", ".raytrace", ".shadervariants",
            // Unity Editor / VRCSDK UI Toolkit resources
            ".uxml", ".uss",
            // Lighting & occlusion data that may be referenced implicitly by scenes
            ".lighting"
        };

        private static readonly HashSet<string> CriticalFileNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "package.json",
            "link.xml",
            "csc.rsp",
            "mcs.rsp",
            "gmcs.rsp",
            "smcs.rsp",
            "version.txt"
        };

        // Any asset under a path segment matching these folders is protected to keep Unity, VRCSDK, and editor tools functional.
        private static readonly HashSet<string> CriticalFolderSegments = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Editor",
            "Editor Default Resources",
            "Resources",
            "StreamingAssets",
            "Plugins",
            "Gizmos",
            "Standard Assets",
            "VRCSDK",
            "VRChat Examples",
            "Udon",
            "VrcAssetCompresser",
            "ArchivedAssets",
            ".git"
        };

        public static IReadOnlyCollection<string> BuiltInCriticalExtensions
        {
            get { return CriticalExtensions; }
        }

        public static IReadOnlyCollection<string> BuiltInCriticalFolders
        {
            get { return CriticalFolderSegments; }
        }

        public static SafetyEvaluation Evaluate(
            string assetPath,
            long fileSizeBytes,
            HashSet<string> usedAssetPaths,
            CompresserConfig config)
        {
            string normalized = PathUtils.NormalizeAssetPath(assetPath);
            if (!PathUtils.IsSafeAssetsRelativePath(normalized))
            {
                return SafetyEvaluation.Protected(ProtectionReason.OutsideAssetsFolder, normalized);
            }

            if (normalized.EndsWith(".meta", StringComparison.OrdinalIgnoreCase))
            {
                return SafetyEvaluation.Protected(ProtectionReason.MetaFile, normalized);
            }

            if (usedAssetPaths != null && usedAssetPaths.Contains(normalized))
            {
                return SafetyEvaluation.Protected(ProtectionReason.UsedByHierarchyOrDependency, normalized);
            }

            string fileName = Path.GetFileName(normalized);
            if (CriticalFileNames.Contains(fileName))
            {
                return SafetyEvaluation.Protected(ProtectionReason.BuildCriticalFileName, fileName);
            }

            string extension = Path.GetExtension(normalized);
            if (!string.IsNullOrEmpty(extension) && CriticalExtensions.Contains(extension))
            {
                return SafetyEvaluation.Protected(ProtectionReason.BuildCriticalExtension, extension);
            }

            // Protect scene files unless explicitly disabled
            if ((config == null || config.ProtectAllSceneFiles) &&
                string.Equals(extension, ".unity", StringComparison.OrdinalIgnoreCase))
            {
                return SafetyEvaluation.Protected(ProtectionReason.SceneFileProtected, ".unity");
            }

            // Check critical folder segments along the path (excluding "Assets" and the file name itself)
            string[] segments = normalized.Split('/');
            for (int i = 1; i < segments.Length - 1; i++)
            {
                if (CriticalFolderSegments.Contains(segments[i]))
                {
                    return SafetyEvaluation.Protected(ProtectionReason.BuildCriticalFolder, segments[i]);
                }
            }

            if (config != null)
            {
                // User-excluded folders
                if (config.ExcludedFolders != null)
                {
                    for (int i = 0; i < config.ExcludedFolders.Count; i++)
                    {
                        string excluded = PathUtils.NormalizeAssetPath(config.ExcludedFolders[i]);
                        if (string.IsNullOrEmpty(excluded))
                        {
                            continue;
                        }

                        if (string.Equals(normalized, excluded, StringComparison.OrdinalIgnoreCase) ||
                            normalized.StartsWith(excluded + "/", StringComparison.OrdinalIgnoreCase))
                        {
                            return SafetyEvaluation.Protected(ProtectionReason.UserExcludedFolder, excluded);
                        }
                    }
                }

                // User-excluded extensions
                if (!string.IsNullOrEmpty(extension) && config.ExcludedExtensions != null)
                {
                    for (int i = 0; i < config.ExcludedExtensions.Count; i++)
                    {
                        string ext = (config.ExcludedExtensions[i] ?? string.Empty).Trim();
                        if (string.IsNullOrEmpty(ext))
                        {
                            continue;
                        }

                        if (!ext.StartsWith(".", StringComparison.Ordinal))
                        {
                            ext = "." + ext;
                        }

                        if (string.Equals(extension, ext, StringComparison.OrdinalIgnoreCase))
                        {
                            return SafetyEvaluation.Protected(ProtectionReason.UserExcludedExtension, ext);
                        }
                    }
                }

                if (config.MinFileSizeBytes > 0 && fileSizeBytes < config.MinFileSizeBytes)
                {
                    return SafetyEvaluation.Protected(ProtectionReason.BelowMinimumFileSize, FormatUtils.FormatBytes(config.MinFileSizeBytes));
                }
            }

            return SafetyEvaluation.Allowed();
        }
    }
}
