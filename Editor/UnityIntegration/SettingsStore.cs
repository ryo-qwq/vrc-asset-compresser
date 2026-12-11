using System;
using System.IO;
using System.Text;
using UnityEngine;
using VrcAssetCompresser.Core;

namespace VrcAssetCompresser.UnityIntegration
{
    public static class SettingsStore
    {
        private const string SettingsFileName = "VrcAssetCompresserSettings.json";

        public static string GetProjectRoot()
        {
            return Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        }

        public static string GetSettingsFilePath()
        {
            return Path.Combine(GetProjectRoot(), "ProjectSettings", SettingsFileName);
        }

        public static CompresserConfig Load()
        {
            string path = GetSettingsFilePath();
            if (!File.Exists(path))
            {
                return new CompresserConfig();
            }

            try
            {
                string json = File.ReadAllText(path, Encoding.UTF8);
                return CompresserConfig.FromJson(json);
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[VRC Asset Compresser] Failed to load settings, using defaults: " + ex.Message);
                return new CompresserConfig();
            }
        }

        public static void Save(CompresserConfig config)
        {
            if (config == null)
            {
                return;
            }

            try
            {
                string path = GetSettingsFilePath();
                string dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir))
                {
                    Directory.CreateDirectory(dir);
                }

                File.WriteAllText(path, config.ToJson(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                Debug.LogError("[VRC Asset Compresser] Failed to save settings: " + ex.Message);
            }
        }
    }
}
