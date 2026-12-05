using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Scopa.Editor
{
    /// <summary>Reports prefab-root entity markers without modifying assets.</summary>
    internal static class MeknasaEntityDiscovery
    {
        [MenuItem("Tools/Meknasa/Discover Entity Prefabs")]
        private static void Discover()
        {
            string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" });
            var paths = new List<string>(guids.Length);
            foreach (string guid in guids)
                paths.Add(AssetDatabase.GUIDToAssetPath(guid));
            paths.Sort(StringComparer.Ordinal);

            var names = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int found = 0;
            int errors = 0;
            foreach (string path in paths)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) continue;
                MeknasaEntity entity = prefab.GetComponent<MeknasaEntity>();
                if (entity == null) continue;
                found++;

                if (string.IsNullOrWhiteSpace(entity.className))
                {
                    Debug.LogError($"[Meknasa] Entity prefab '{path}' has no class name.", prefab);
                    errors++;
                    continue;
                }
                if (entity.className != entity.className.Trim())
                {
                    Debug.LogError($"[Meknasa] Entity prefab '{path}' has whitespace around its class name.", prefab);
                    errors++;
                    continue;
                }
                if (names.TryGetValue(entity.className, out string existingPath))
                {
                    Debug.LogError($"[Meknasa] Duplicate class '{entity.className}': '{existingPath}' and '{path}'.", prefab);
                    errors++;
                    continue;
                }
                names.Add(entity.className, path);
                Debug.Log($"[Meknasa] '{entity.className}' ({entity.classType}): {path}", prefab);
            }
            Debug.Log($"[Meknasa] Scanned {paths.Count} prefabs; found {found} entity markers, {errors} errors.");
        }
    }
}
