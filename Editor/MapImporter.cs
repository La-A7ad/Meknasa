using UnityEngine;
using UnityEditor;
using System.Diagnostics;

#if UNITY_2020_2_OR_NEWER
using UnityEditor.AssetImporters;
#else
using UnityEditor.Experimental.AssetImporters;
#endif

namespace Scopa.Editor {

    /// <summary>
    /// custom Unity importer that detects MAP, RMF, VMF, or JMF files in /Assets/
    /// and automatically imports them like any other 3D mesh
    /// </summary>
    [ScriptedImporter(1, new string[] {"map", "rmf", "vmf", "jmf"}, 6900)]
    public class MapImporter : ScriptedImporter
    {
        public ScopaMapConfigAsset externalConfig;
        public ScopaMapConfig config;

        [SerializeField, HideInInspector]
        bool firstImport = true;

        public override void OnImportAsset(AssetImportContext ctx)
        {
            if (firstImport) {
                var defaultConfig = ScopaProjectSettings.Get().defaultMapImportConfig;
                if (defaultConfig != null)
                    externalConfig = defaultConfig;
                firstImport = false;
            }

            var currentConfig = externalConfig != null ? externalConfig.config : config;

            if ( currentConfig == null ) {
                currentConfig = new ScopaMapConfig();
            }

            // Reimport maps when their shared configuration or registered entity prefabs change.
            RegisterDependency(ctx, externalConfig);
            RegisterEntityDependencies(ctx, currentConfig.fgdAsset);
            RegisterDependency(ctx, currentConfig.entityPrefab);
            RegisterDependency(ctx, currentConfig.meshPrefab);

            var filepath = Application.dataPath + ctx.assetPath.Substring("Assets".Length);

            MeknasaMapIdentity identity = null;
            byte[] mapHash = null;
            GameObject gameObject;
            System.Collections.Generic.List<IScopaMeshResult> meshList;
            if (System.IO.Path.GetExtension(filepath).Equals(".map", System.StringComparison.OrdinalIgnoreCase)) {
                if (currentConfig.fgdAsset != null) currentConfig.fgdAsset.BuildEntityIndex();
                ScopaProjectSettings.Recache();
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    mapHash = sha.ComputeHash(System.IO.File.ReadAllBytes(filepath));
                var map = ScopaCore.ParseMap(filepath, currentConfig);
                string mapGuid = AssetDatabase.AssetPathToGUID(ctx.assetPath);
                string projectDirectory = System.IO.Directory.GetParent(Application.dataPath).FullName;
                identity = MeknasaMapIdentity.Prepare(map, mapGuid, projectDirectory);
                gameObject = ScopaCore.BuildMapIntoGameObject(System.IO.Path.GetFileNameWithoutExtension(filepath), map, currentConfig, out meshList);
            } else {
                gameObject = ScopaCore.ImportMap(filepath, currentConfig, out meshList);
            }
            ctx.AddObjectToAsset(gameObject.name, gameObject);

            // we have to serialize every mesh as a subasset, or else it won't get saved
            foreach ( var meshResult in meshList ) {
                if (meshResult == null)
                    continue;
                    
                var mesh = meshResult.GetMesh();
                if (mesh != null) {
                    ctx.AddObjectToAsset(mesh.name, mesh);
                    EditorUtility.SetDirty(mesh);
                //    PrefabUtility.RecordPrefabInstancePropertyModifications(mesh);
                }
            }
            ctx.SetMainObject(gameObject);

            EditorUtility.SetDirty(gameObject);
            if (identity != null) {
                byte[] latestHash;
                using (var sha = System.Security.Cryptography.SHA256.Create())
                    latestHash = sha.ComputeHash(System.IO.File.ReadAllBytes(filepath));
                if (!System.Linq.Enumerable.SequenceEqual(mapHash, latestHash))
                    throw new System.InvalidOperationException("Map changed during import; identity data was not saved. Reimport the map.");
                identity.Save();
            }
        }

        private static void RegisterEntityDependencies(AssetImportContext ctx, ScopaFgdConfigAsset registry)
        {
            if (registry == null || registry.config == null) return;
            RegisterDependency(ctx, registry);
            RegisterEntityPrefabs(ctx, registry.config.entityTypes);
            if (registry.config.includeFgds == null) return;
            foreach (var include in registry.config.includeFgds)
            {
                if (include == null || include.config == null) continue;
                RegisterDependency(ctx, include);
                RegisterEntityPrefabs(ctx, include.config.entityTypes);
            }
        }

        private static void RegisterEntityPrefabs(AssetImportContext ctx, ScopaFgdConfig.FgdClass[] entities)
        {
            if (entities == null) return;
            foreach (var entity in entities)
            {
                if (entity == null) continue;
                RegisterDependency(ctx, entity.entityPrefab);
                RegisterDependency(ctx, entity.meshPrefab);
            }
        }

        private static void RegisterDependency(AssetImportContext ctx, Object asset)
        {
            if (asset == null) return;
            string path = AssetDatabase.GetAssetPath(asset);
            if (!string.IsNullOrEmpty(path)) ctx.DependsOnSourceAsset(path);
        }
    }

}