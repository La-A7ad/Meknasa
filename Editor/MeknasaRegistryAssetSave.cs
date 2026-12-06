using System;
using System.Collections.Generic;
using UnityEditor;

namespace Scopa.Editor
{
    /// <summary>Saves a registry while keeping external map configs alive during dependent reimports.</summary>
    internal static class MeknasaRegistryAssetSave
    {
        internal static void Save(ScopaFgdConfigAsset registry)
        {
            // Unity can otherwise load an external map config while it is transferring a
            // dependent ScriptedImporter and report a recursive-transfer assertion.
            var configs = new List<ScopaMapConfigAsset>();
            foreach (string guid in AssetDatabase.FindAssets("t:ScopaMapConfigAsset"))
            {
                var config = AssetDatabase.LoadAssetAtPath<ScopaMapConfigAsset>(AssetDatabase.GUIDToAssetPath(guid));
                if (config != null) configs.Add(config);
            }
            AssetDatabase.SaveAssetIfDirty(registry);
            GC.KeepAlive(configs);
        }
    }
}
