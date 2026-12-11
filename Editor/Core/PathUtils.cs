using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace VrcAssetCompresser.Core
{
    public static class PathUtils
    {
        public static string NormalizeAssetPath(string path)
        {
            if (string.IsNullOrWhiteSpace(path))
            {
                return string.Empty;
            }

            string normalized = path.Trim().Replace('\\', '/');
            while (normalized.StartsWith("./", StringComparison.Ordinal))
            {
                normalized = normalized.Substring(2);
            }

            while (normalized.Contains("//"))
            {
                normalized = normalized.Replace("//", "/");
            }

            if (normalized.Length > 1 && normalized.EndsWith("/", StringComparison.Ordinal))
            {
                normalized = normalized.TrimEnd('/');
            }

            return normalized;
        }

        public static bool IsSafeAssetsRelativePath(string path)
        {
            string normalized = NormalizeAssetPath(path);
            if (string.IsNullOrEmpty(normalized))
            {
                return false;
            }

            if (normalized.StartsWith("/", StringComparison.Ordinal))
            {
                return false;
            }

            if (normalized.Contains(":"))
            {
                return false;
            }

            if (!normalized.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            string[] segments = normalized.Split('/');
            if (segments.Length < 2)
            {
                return false;
            }

            for (int i = 0; i < segments.Length; i++)
            {
                string seg = segments[i];
                if (string.IsNullOrEmpty(seg) || seg == "." || seg == "..")
                {
                    return false;
                }
            }

            return true;
        }

        public static string ResolveSafeFullPath(string projectRoot, string relativePath)
        {
            if (string.IsNullOrWhiteSpace(projectRoot))
            {
                throw new ArgumentException("Project root must not be empty.", nameof(projectRoot));
            }

            string normalized = NormalizeAssetPath(relativePath);
            if (!IsSafeAssetsRelativePath(normalized))
            {
                throw new InvalidOperationException("Unsafe asset relative path: " + relativePath);
            }

            string fullRoot = Path.GetFullPath(projectRoot);
            string rootWithSep = fullRoot.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal)
                ? fullRoot
                : fullRoot + Path.DirectorySeparatorChar;

            string combined = Path.GetFullPath(Path.Combine(fullRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (!combined.StartsWith(rootWithSep, StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Path escapes project root: " + relativePath);
            }

            return combined;
        }

        public static string GetTopLevelAssetsFolder(string assetsRelativePath)
        {
            string normalized = NormalizeAssetPath(assetsRelativePath);
            if (!IsSafeAssetsRelativePath(normalized))
            {
                return "_Root";
            }

            string[] segments = normalized.Split('/');
            // Assets/<file> -> length 2 (root level)
            // Assets/<TopFolder>/... -> length >= 3
            if (segments.Length < 3)
            {
                return "_Root";
            }

            return segments[1];
        }

        public static string GetParentAssetFolder(string assetsRelativePath)
        {
            string normalized = NormalizeAssetPath(assetsRelativePath);
            int lastSlash = normalized.LastIndexOf('/');
            if (lastSlash <= 0)
            {
                return string.Empty;
            }

            return normalized.Substring(0, lastSlash);
        }

        public static List<string> GetAncestorFoldersWithinAssets(string assetsRelativePath)
        {
            var result = new List<string>();
            string current = GetParentAssetFolder(assetsRelativePath);
            while (!string.IsNullOrEmpty(current) && !string.Equals(current, "Assets", StringComparison.OrdinalIgnoreCase))
            {
                result.Add(current);
                current = GetParentAssetFolder(current);
            }

            return result;
        }

        public static string SanitizeFileNameSegment(string segment)
        {
            if (string.IsNullOrWhiteSpace(segment))
            {
                return "_Root";
            }

            char[] invalidChars = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(segment.Length);
            for (int i = 0; i < segment.Length; i++)
            {
                char c = segment[i];
                bool isInvalid = c == '/' || c == '\\' || c == ':' || c == '*' || c == '?' || c == '"' || c == '<' || c == '>' || c == '|';
                if (!isInvalid)
                {
                    for (int j = 0; j < invalidChars.Length; j++)
                    {
                        if (invalidChars[j] == c)
                        {
                            isInvalid = true;
                            break;
                        }
                    }
                }

                sb.Append(isInvalid ? '_' : c);
            }

            string sanitized = sb.ToString().Trim().Trim('.');
            if (string.IsNullOrEmpty(sanitized))
            {
                return "_Root";
            }

            if (sanitized.Length > 48)
            {
                sanitized = sanitized.Substring(0, 48).TrimEnd('.');
            }

            return sanitized;
        }

        public static string TryReadGuidFromMeta(string metaFullPath)
        {
            if (string.IsNullOrEmpty(metaFullPath) || !File.Exists(metaFullPath))
            {
                return string.Empty;
            }

            try
            {
                using (var reader = new StreamReader(metaFullPath, Encoding.UTF8))
                {
                    int linesRead = 0;
                    string line;
                    while ((line = reader.ReadLine()) != null && linesRead < 20)
                    {
                        linesRead++;
                        string trimmed = line.Trim();
                        if (trimmed.StartsWith("guid:", StringComparison.Ordinal))
                        {
                            return trimmed.Substring(5).Trim();
                        }
                    }
                }
            }
            catch
            {
                // Ignore read failure and return empty GUID
            }

            return string.Empty;
        }
    }
}
