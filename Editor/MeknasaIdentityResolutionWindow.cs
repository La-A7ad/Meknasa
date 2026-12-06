using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Sledge.Formats.Map.Objects;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using Path = System.IO.Path;

namespace Scopa.Editor
{
    /// <summary>Lets a mapper explicitly reconcile identities that cannot safely be matched.</summary>
    internal sealed class MeknasaIdentityResolutionWindow : EditorWindow
    {
        private string assetPath, sidecarPath, mapHash, sidecarHash, mapGuid;
        private List<MeknasaIdentityMatcher.Entry> current;
        private MeknasaMapIdentity.IdentityFile previous;
        private List<string> reserved;
        private int[] choices;
        private Vector2 scroll;

        [MenuItem("Tools/Meknasa/Resolve Map Identities")]
        private static void Open()
        {
            string path = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(path) || !path.EndsWith(".map", StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Meknasa identities", "Select a .map asset in the Project window first.", "OK");
                return;
            }
            var window = GetWindow<MeknasaIdentityResolutionWindow>("Resolve Map IDs");
            try { window.LoadMap(path); }
            catch (Exception exception) { window.Close(); EditorUtility.DisplayDialog("Could not load identities", exception.Message, "OK"); }
        }

        private void LoadMap(string path)
        {
            assetPath = path;
            string project = Directory.GetParent(Application.dataPath).FullName;
            string absolute = Path.Combine(project, path);
            mapGuid = AssetDatabase.AssetPathToGUID(path);
            sidecarPath = Path.Combine(project, "ProjectSettings", "MeknasaIdentities", mapGuid + ".json");
            if (!File.Exists(sidecarPath)) throw new InvalidOperationException("No saved identity file exists for this map.");
            byte[] mapBytes = File.ReadAllBytes(absolute);
            byte[] sidecarBytes = File.ReadAllBytes(sidecarPath);
            mapHash = Hash(mapBytes); sidecarHash = Hash(sidecarBytes);
            previous = JsonUtility.FromJson<MeknasaMapIdentity.IdentityFile>(Encoding.UTF8.GetString(sidecarBytes));
            if (previous == null || previous.mapGuid != mapGuid || previous.entries == null || (previous.version != 1 && previous.version != 2))
                throw new InvalidOperationException("The identity file is invalid or belongs to another map.");
            var importer = AssetImporter.GetAtPath(path) as MapImporter;
            var config = importer != null && importer.externalConfig != null ? importer.externalConfig.config : importer != null ? importer.config : null;
            if (config == null) config = new ScopaMapConfig();
            var map = ScopaCore.ParseMap(absolute, config);
            if (map == null || map.Worldspawn == null) throw new InvalidOperationException("Could not parse the map.");
            if (Hash(File.ReadAllBytes(absolute)) != mapHash) throw new InvalidOperationException("The map changed while loading. Open the window again.");
            var entities = new List<Entity>();
            MeknasaMapIdentity.Collect(map.Worldspawn, entities);
            current = new List<MeknasaIdentityMatcher.Entry>();
            reserved = new List<string>();
            foreach (var entity in entities)
            {
                if (entity.Properties.TryGetValue("targetname", out string name) && !string.IsNullOrWhiteSpace(name))
                    reserved.Add(name.Trim());
                else current.Add(MeknasaIdentitySnapshot.Describe(entity));
            }
            choices = new int[current.Count];
            // 0 = unresolved; 1 = new ID; index + 2 = a previous record.
            for (int i = 0; i < current.Count; i++)
                for (int j = 0; j < previous.entries.Count; j++)
                    if (previous.entries[j] != null && current[i].fingerprint == previous.entries[j].fingerprint)
                    { choices[i] = j + 2; break; }
        }

        private void OnGUI()
        {
            if (current == null || previous == null) return;
            EditorGUILayout.LabelField("Map", assetPath);
            EditorGUILayout.HelpBox("Choose the previous identity for each entity, or choose New ID. Old identities left unused are removed. Legacy records may only show an ID and fingerprint. Identical entities cannot be distinguished without changing the map.", MessageType.Info);
            var labels = new string[previous.entries.Count + 2];
            labels[0] = "Choose identity..."; labels[1] = "New ID";
            for (int j = 0; j < previous.entries.Count; j++)
            {
                var entry = previous.entries[j];
                labels[j + 2] = entry == null ? "Invalid entry" : (string.IsNullOrEmpty(entry.label) ? "Legacy " + entry.fingerprint : entry.label) + " — " + entry.id;
            }
            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < current.Count; i++)
                choices[i] = EditorGUILayout.Popup(current[i].label, choices[i], labels);
            EditorGUILayout.EndScrollView();
            if (GUILayout.Button("Save resolutions and reimport"))
            {
                try { Apply(); }
                catch (Exception exception) { EditorUtility.DisplayDialog("Could not resolve identities", exception.Message, "OK"); }
            }
        }

        private void Apply()
        {
            string absolute = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            byte[] currentSidecar = File.ReadAllBytes(sidecarPath);
            if (Hash(File.ReadAllBytes(absolute)) != mapHash || Hash(currentSidecar) != sidecarHash)
                throw new InvalidOperationException("The map or identity file changed while this window was open. Close and reopen it.");
            string expectedSidecar;
            using (var stream = new MemoryStream(currentSidecar))
            using (var reader = new StreamReader(stream, Encoding.UTF8, true)) expectedSidecar = reader.ReadToEnd();
            var usedIds = new HashSet<string>(reserved, StringComparer.OrdinalIgnoreCase);
            var fingerprints = new HashSet<string>(StringComparer.Ordinal);
            var entries = new List<MeknasaIdentityMatcher.Entry>();
            for (int i = 0; i < current.Count; i++)
            {
                if (!fingerprints.Add(current[i].fingerprint)) throw new InvalidOperationException("Two entities are identical. Change one in TrenchBroom before resolving IDs.");
                if (choices[i] == 0) throw new InvalidOperationException("Choose an identity or New ID for every entity.");
                string id;
                if (choices[i] == 1) do { id = "mek_" + Guid.NewGuid().ToString("N"); } while (usedIds.Contains(id));
                else
                {
                    var old = previous.entries[choices[i] - 2];
                    if (old == null || string.IsNullOrWhiteSpace(old.id)) throw new InvalidOperationException("Selected identity is invalid.");
                    id = old.id;
                }
                if (!usedIds.Add(id)) throw new InvalidOperationException("An identity is used more than once or conflicts with a named entity.");
                var item = current[i]; item.id = id; entries.Add(item);
            }
            // Preserve the previous identities even when the user elects to retire them.
            File.Copy(sidecarPath, sidecarPath + ".backup-" + Guid.NewGuid().ToString("N"));
            new MeknasaMapIdentity(sidecarPath, new MeknasaMapIdentity.IdentityFile { mapGuid = mapGuid, entries = entries })
            { expectedSource = expectedSidecar, verifySource = true }.Save();
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            Close();
        }

        private static string Hash(byte[] bytes)
        {
            using (var sha = SHA256.Create()) return Convert.ToBase64String(sha.ComputeHash(bytes));
        }
    }
}
