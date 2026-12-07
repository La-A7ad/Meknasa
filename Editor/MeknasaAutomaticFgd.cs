using System;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Scopa.Editor
{
    /// <summary>Exports the configured registry after a successful automatic synchronization.</summary>
    internal static class MeknasaAutomaticFgd
    {
        [MenuItem("Tools/Meknasa/Set Automatic FGD Export Path")]
        private static void SetExportPath()
        {
            var settings = ScopaProjectSettings.Get();
            if (settings == null || settings.automaticEntityRegistry == null)
            {
                Debug.LogError("[Meknasa] Set an automatic entity registry before choosing an FGD export path.");
                return;
            }

            string path = EditorUtility.SaveFilePanel("Choose automatic FGD export", "", "MeknasaEntities", "fgd");
            if (string.IsNullOrEmpty(path)) return;
            Undo.RecordObject(settings, "Set Meknasa FGD Export Path");
            settings.automaticFgdExportPath = path;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            // Saving the settings schedules the same validation and sync as subsequent changes.
            AssetDatabase.ImportAsset("Assets/Resources/" + ScopaProjectSettings.SettingsPath);
        }

        internal static bool ContainsRegistryChange(params string[][] batches)
        {
            var settingsPath = "Assets/Resources/" + ScopaProjectSettings.SettingsPath;
            var settings = AssetDatabase.LoadAssetAtPath<ScopaProjectSettings>(settingsPath);
            if (settings == null || settings.automaticEntityRegistry == null) return false;
            var registry = settings.automaticEntityRegistry;
            string registryPath = AssetDatabase.GetAssetPath(registry);
            foreach (var paths in batches)
                foreach (string path in paths)
                {
                    if (path == settingsPath || path == registryPath) return true;
                    if (registry.config == null || registry.config.includeFgds == null) continue;
                    foreach (var include in registry.config.includeFgds)
                        if (include != null && path == AssetDatabase.GetAssetPath(include)) return true;
                }
            return false;
        }

        internal static void Export(ScopaProjectSettings settings, ScopaFgdConfigAsset registry)
        {
            if (string.IsNullOrWhiteSpace(settings.automaticFgdExportPath)) return;
            string temporaryPath = null;
            try
            {
                registry.BuildEntityIndex();
                string path = settings.automaticFgdExportPath;
                if (!Path.IsPathRooted(path))
                    path = Path.Combine(Directory.GetParent(Application.dataPath).FullName, path);
                path = Path.GetFullPath(path);
                if (!string.Equals(Path.GetExtension(path), ".fgd", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidOperationException("The automatic export path must end in .fgd.");
                string contents = registry.config.ToString();
                string folder = Path.GetDirectoryName(path);
                if (!Directory.Exists(folder)) throw new DirectoryNotFoundException(folder);
                if (File.Exists(path) && string.Equals(File.ReadAllText(path), contents, StringComparison.Ordinal))
                    return;

                // Generate the complete file first. Replacing it only after successful generation
                // keeps the last usable FGD when validation, generation, or writing fails.
                temporaryPath = Path.Combine(folder, ".meknasa-" + Guid.NewGuid().ToString("N") + ".tmp");
                File.WriteAllText(temporaryPath, contents, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temporaryPath, path, null);
                else File.Move(temporaryPath, path);
                temporaryPath = null;
                Debug.Log($"[Meknasa] Automatically exported FGD to '{path}'.", registry);
            }
            catch (Exception exception)
            {
                Debug.LogError($"[Meknasa] Automatic FGD export failed: {exception.Message}", registry);
            }
            finally
            {
                if (temporaryPath != null)
                    try { File.Delete(temporaryPath); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
            }
        }
    }
}
