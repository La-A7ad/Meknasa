using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Scopa.Editor
{
    /// Adds discovered prefab entities to a selected FGD registry without replacing existing definitions.
    internal static class MeknasaRegistrySync
    {
        [MenuItem("Tools/Meknasa/Add Discovered Prefabs To Selected Registry")]
        private static void SyncSelected()
        {
            var registry = Selection.activeObject as ScopaFgdConfigAsset;
            if (registry == null || registry.config == null)
            {
                Debug.LogError("[Meknasa] Select an FGD Config Asset with a valid config in the Project window.");
                return;
            }

            var definitions = new List<ScopaFgdConfig.FgdClass>(registry.config.entityTypes ?? Array.Empty<ScopaFgdConfig.FgdClass>());
            var existing = new Dictionary<string, ScopaFgdConfig.FgdClass>(StringComparer.OrdinalIgnoreCase);
            var sources = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            if (!IndexDefinitions(registry, existing, sources)) return;
            if (registry.config.includeFgds != null)
                foreach (var include in registry.config.includeFgds)
                    if (include != null && !IndexDefinitions(include, existing, sources)) return;

            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            Array.Sort(guids, StringComparer.Ordinal);
            var discovered = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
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
                    Debug.LogError($"[Meknasa] Prefab '{path}' needs a class name without surrounding whitespace.", prefab);
                    return;
                }
                if (discovered.TryGetValue(key, out string firstPath))
                {
                    Debug.LogError($"[Meknasa] Duplicate class '{key}': '{firstPath}' and '{path}'. No registry changes were made.", prefab);
                    return;
                }
                discovered.Add(key, path);
                if (existing.TryGetValue(key, out var entry))
                {
                    if (entry.entityPrefab != prefab || entry.classType != marker.classType)
                    {
                        Debug.LogError($"[Meknasa] Class '{key}' from '{path}' conflicts with registry '{sources[key]}'. No registry changes were made.", prefab);
                        return;
                    }
                    continue;
                }
                var definition = new ScopaFgdConfig.FgdClass(key, marker.classType)
                {
                    entityPrefab = prefab,
                    baseIncludes = Array.Empty<string>(),
                    properties = Array.Empty<ScopaFgdConfig.FgdProperty>()
                };
                definitions.Add(definition);
                existing.Add(key, definition);
                sources.Add(key, AssetDatabase.GetAssetPath(registry));
                added++;
            }
            if (added == 0)
            {
                Debug.Log("[Meknasa] Registry already contains all discovered entity prefabs.", registry);
                return;
            }
            Undo.RecordObject(registry, "Add Meknasa Entity Prefabs");
            registry.config.entityTypes = definitions.ToArray();
            EditorUtility.SetDirty(registry);
            AssetDatabase.SaveAssetIfDirty(registry);
            Debug.Log($"[Meknasa] Added {added} entity prefab(s) to '{AssetDatabase.GetAssetPath(registry)}'.", registry);
        }

        private static bool IndexDefinitions(ScopaFgdConfigAsset asset,
            Dictionary<string, ScopaFgdConfig.FgdClass> existing, Dictionary<string, string> sources)
        {
            if (asset.config == null || asset.config.entityTypes == null) return true;
            string path = AssetDatabase.GetAssetPath(asset);
            foreach (var entry in asset.config.entityTypes)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.className) || entry.className != entry.className.Trim())
                {
                    Debug.LogError($"[Meknasa] Registry '{path}' contains an invalid entity class. No registry changes were made.", asset);
                    return false;
                }
                if (existing.ContainsKey(entry.className))
                {
                    Debug.LogError($"[Meknasa] Duplicate class '{entry.className}' in registries '{sources[entry.className]}' and '{path}'. No registry changes were made.", asset);
                    return false;
                }
                existing.Add(entry.className, entry);
                sources.Add(entry.className, path);
            }
            return true;
        }
    }
}
