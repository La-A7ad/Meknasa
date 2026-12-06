using System;
using UnityEditor;
using UnityEngine;

namespace Scopa.Editor {
    [CustomEditor(typeof(MeknasaEntity)), CanEditMultipleObjects]
    public sealed class MeknasaEntityEditor : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            bool mapAuthored = false;
            foreach (var item in targets)
                if (item is Component component && IsMapAuthored(component)) {
                    mapAuthored = true;
                    break;
                }
            if (!mapAuthored) {
                DrawDefaultInspector();
                return;
            }

            EditorGUILayout.HelpBox("This component defines the entity class and FGD schema on the source prefab. Edit placed entity values in TrenchBroom.", MessageType.Info);
            using (new EditorGUI.DisabledScope(true)) DrawDefaultInspector();
        }

        private static bool IsMapAuthored(Component component) {
            for (Transform current = component.transform; current != null; current = current.parent) {
                if (IsMapPath(AssetDatabase.GetAssetPath(current.gameObject)) ||
                    IsMapPath(PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(current.gameObject))) return true;
                var source = PrefabUtility.GetCorrespondingObjectFromSource(current.gameObject);
                if (source != null && IsMapPath(AssetDatabase.GetAssetPath(source))) return true;
            }
            return false;
        }

        private static bool IsMapPath(string path) =>
            !string.IsNullOrEmpty(path) && path.EndsWith(".map", StringComparison.OrdinalIgnoreCase);
    }
}
