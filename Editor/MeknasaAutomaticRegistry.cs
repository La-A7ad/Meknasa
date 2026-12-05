using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Scopa.Editor
{
    /// <summary>Synchronizes marked prefab assets into the configured registry after Unity imports them.</summary>
    internal sealed class MeknasaAutomaticRegistry : AssetPostprocessor
    {
        private static bool scheduled;

        [MenuItem("Tools/Meknasa/Use Selected Registry For Automatic Sync")]
        private static void UseSelectedRegistry()
        {
            var registry = Selection.activeObject as ScopaFgdConfigAsset;
            if (registry == null)
            {
                Debug.LogError("[Meknasa] Select an FGD Config Asset in the Project window.");
                return;
            }
            var settings = ScopaProjectSettings.Get();
            if (settings == null) return;
            Undo.RecordObject(settings, "Set Meknasa Entity Registry");
            settings.automaticEntityRegistry = registry;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
            Schedule();
        }

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (ContainsPrefab(imported) || ContainsPrefab(deleted) || ContainsPrefab(moved) || ContainsPrefab(movedFrom) ||
                MeknasaAutomaticFgd.ContainsRegistryChange(imported, deleted, moved, movedFrom))
                Schedule();
        }

        private static bool ContainsPrefab(string[] paths)
        {
            foreach (string path in paths)
                if (path.StartsWith("Assets/", StringComparison.Ordinal) && path.EndsWith(".prefab", StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        private static void Schedule()
        {
            if (scheduled) return;
            scheduled = true;
            EditorApplication.delayCall += Synchronize;
        }

        private static void Synchronize()
        {
            scheduled = false;
            // Do not create project settings as a side effect of importing an unrelated prefab.
            var settings = AssetDatabase.LoadAssetAtPath<ScopaProjectSettings>("Assets/Resources/" + ScopaProjectSettings.SettingsPath);
            if (settings == null || settings.automaticEntityRegistry == null) return;
            var registry = settings.automaticEntityRegistry;
            if (registry.config == null)
            {
                Debug.LogError("[Meknasa] Automatic entity registry has no configuration.", registry);
                return;
            }

            var definitions = new List<ScopaFgdConfig.FgdClass>(registry.config.entityTypes ?? Array.Empty<ScopaFgdConfig.FgdClass>());
            var names = new Dictionary<string, ScopaFgdConfig.FgdClass>(StringComparer.OrdinalIgnoreCase);
            var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!IndexRegistry(registry, names, sources)) return;
            if (registry.config.includeFgds != null)
                foreach (var include in registry.config.includeFgds)
                    if (include != null && !IndexRegistry(include, names, sources)) return;

            var discovered = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            Array.Sort(guids, StringComparer.Ordinal);
            int added = 0;
            foreach (string guid in guids)
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                var marker = prefab.GetComponent<MeknasaEntity>();
                if (marker == null) continue;
                string key = marker.className;
                if (string.IsNullOrWhiteSpace(key) || key != key.Trim())
                {
                    Debug.LogError($"[Meknasa] Prefab '{path}' needs a class name without surrounding whitespace. Registry was not changed.", prefab);
                    return;
                }
                if (discovered.TryGetValue(key, out string first))
                {
                    Debug.LogError($"[Meknasa] Duplicate class '{key}': '{first}' and '{path}'. Registry was not changed.", prefab);
                    return;
                }
                discovered.Add(key, path);
                if (names.TryGetValue(key, out var existing))
                {
                    if (existing.entityPrefab != prefab || existing.classType != marker.classType)
                    {
                        Debug.LogError($"[Meknasa] '{path}' conflicts with class '{key}' in '{sources[key]}'. Registry was not changed.", prefab);
                        return;
                    }
                    continue;
                }
                // A renamed marker may be referenced by existing maps: do not silently change its class.
                foreach (var entry in definitions)
                    if (entry != null && entry.entityPrefab == prefab)
                    {
                        Debug.LogError($"[Meknasa] '{path}' is already registered as '{entry.className}', but its marker names '{key}'. Migrate map references before changing the registry. Registry was not changed.", prefab);
                        return;
                    }
                var definition = new ScopaFgdConfig.FgdClass(key, marker.classType)
                {
                    entityPrefab = prefab,
                    baseIncludes = Array.Empty<string>(),
                    properties = Array.Empty<ScopaFgdConfig.FgdProperty>()
                };
                definitions.Add(definition);
                names.Add(key, definition);
                sources.Add(key, AssetDatabase.GetAssetPath(registry));
                added++;
            }
            if (added == 0)
            {
                MeknasaAutomaticFgd.Export(settings, registry);
                return;
            }
            Undo.RecordObject(registry, "Synchronize Meknasa Entity Registry");
            registry.config.entityTypes = definitions.ToArray();
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssetIfDirty(registry);
            Debug.Log($"[Meknasa] Automatically added {added} prefab entity definition(s) to '{AssetDatabase.GetAssetPath(registry)}'.", registry);
            MeknasaAutomaticFgd.Export(settings, registry);
        }

        private static bool IndexRegistry(ScopaFgdConfigAsset registry,
            Dictionary<string, ScopaFgdConfig.FgdClass> names, Dictionary<string, string> sources)
        {
            if (registry.config == null || registry.config.entityTypes == null) return true;
            string path = AssetDatabase.GetAssetPath(registry);
            foreach (var definition in registry.config.entityTypes)
            {
                if (definition == null || string.IsNullOrWhiteSpace(definition.className) || definition.className != definition.className.Trim())
                {
                    Debug.LogError($"[Meknasa] Registry '{path}' contains an invalid class name. Registry was not changed.", registry);
                    return false;
                }
                if (names.ContainsKey(definition.className))
                {
                    Debug.LogError($"[Meknasa] Duplicate class '{definition.className}' in '{sources[definition.className]}' and '{path}'. Registry was not changed.", registry);
                    return false;
                }
                names.Add(definition.className, definition);
                sources.Add(definition.className, path);
            }
            return true;
        }
    }
}
