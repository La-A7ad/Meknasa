using UnityEditor;
using UnityEngine;

namespace Scopa.Editor {
    [CustomEditor(typeof(MeknasaMapEntity))]
    public sealed class MeknasaMapEntityEditor : UnityEditor.Editor {
        public override void OnInspectorGUI() {
            var mapEntity = (MeknasaMapEntity)target;
            EditorGUILayout.HelpBox("This data comes from the map. Edit entity properties in TrenchBroom and save the map to update it.", MessageType.Info);
            if (mapEntity.Data == null) {
                EditorGUILayout.LabelField("No imported map data.");
                return;
            }

            EditorGUILayout.LabelField("Class", mapEntity.ClassName);
            EditorGUILayout.LabelField("Instance ID", mapEntity.InstanceId);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Map properties", EditorStyles.boldLabel);
            foreach (var property in mapEntity.Data.Properties)
                EditorGUILayout.SelectableLabel(property.Key + ": " + property.Value, EditorStyles.textField, GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }
    }
}
