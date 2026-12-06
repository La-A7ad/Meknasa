using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using Sledge.Formats.Map.Objects;
using UnityEngine;
using Path = System.IO.Path;

namespace Scopa.Editor
{
    /// <summary>Persists IDs outside the source map and adds them to parsed entity data.</summary>
    internal sealed class MeknasaMapIdentity
    {
        [Serializable]
        internal sealed class IdentityFile
        {
            public int version = 2;
            public string mapGuid;
            public List<MeknasaIdentityMatcher.Entry> entries = new List<MeknasaIdentityMatcher.Entry>();
        }

        private readonly string path;
        private readonly IdentityFile identities;
        internal string expectedSource;
        internal bool verifySource;
        private bool preserveLegacy;
        internal MeknasaMapIdentity(string path, IdentityFile identities) { this.path = path; this.identities = identities; }

        internal static MeknasaMapIdentity Prepare(MapFile map, string mapGuid, string projectDirectory)
        {
            if (map == null || map.Worldspawn == null) throw new ArgumentException("Map has no worldspawn.");
            if (string.IsNullOrWhiteSpace(mapGuid)) throw new ArgumentException("Map asset has no GUID.");
            string directory = Path.Combine(projectDirectory, "ProjectSettings", "MeknasaIdentities");
            string path = Path.Combine(directory, mapGuid + ".json");
            string source = File.Exists(path) ? File.ReadAllText(path) : null;
            IdentityFile previous = source != null ? JsonUtility.FromJson<IdentityFile>(source) : null;
            if (source != null && (previous == null || (previous.version != 1 && previous.version != 2) || previous.mapGuid != mapGuid || previous.entries == null))
                throw new InvalidOperationException("Invalid Meknasa identity sidecar: " + path);
            bool legacy = previous != null && previous.version == 1;
            if (previous == null) previous = new IdentityFile { mapGuid = mapGuid };

            var entities = new List<Entity>();
            Collect(map.Worldspawn, entities);
            var unnamed = new List<Entity>();
            var snapshots = new List<MeknasaIdentityMatcher.Entry>();
            var reserved = new List<string>();
            foreach (var entity in entities)
            {
                if (entity.Properties.TryGetValue("targetname", out string target) && !string.IsNullOrWhiteSpace(target))
                {
                    reserved.Add(target.Trim());
                    continue;
                }
                unnamed.Add(entity);
                snapshots.Add(MeknasaIdentitySnapshot.Describe(entity));
            }
            var matched = MeknasaIdentityReconciler.Reconcile(snapshots, previous.entries, reserved);
            for (int i = 0; i < unnamed.Count; i++)
                unnamed[i].Properties["_meknasa_id"] = matched[i].id;
            return new MeknasaMapIdentity(path, new IdentityFile { mapGuid = mapGuid, entries = matched })
            { expectedSource = source, verifySource = true, preserveLegacy = legacy };
        }

        internal void Save()
        {
            string json = JsonUtility.ToJson(identities, true) + "\n";
            string current = File.Exists(path) ? File.ReadAllText(path) : null;
            if (verifySource && current != expectedSource)
                throw new InvalidOperationException("The identity sidecar changed during import; reimport the map.");
            if (current == json) return;
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, ".meknasa-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (verifySource && (File.Exists(path) ? File.ReadAllText(path) : null) != expectedSource)
                    throw new InvalidOperationException("The identity sidecar changed during import; reimport the map.");
                if (preserveLegacy && File.Exists(path))
                {
                    string backup = path + ".v1-backup";
                    if (!File.Exists(backup)) File.Copy(path, backup);
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        internal static void Collect(Entity parent, List<Entity> entities)
        {
            foreach (var child in parent.Children)
            {
                if (!(child is Entity entity)) continue;
                // TrenchBroom groups and layers are editor metadata, not gameplay entities.
                if (entity.ClassName != "func_group") entities.Add(entity);
                Collect(entity, entities);
            }
        }

        internal static string Fingerprint(Entity entity)
        {
            var parts = new List<string> { "class=" + entity.ClassName, "spawnflags=" + entity.SpawnFlags.ToString(CultureInfo.InvariantCulture) };
            foreach (var property in entity.Properties)
                if (property.Key != "targetname" && !property.Key.StartsWith("_tb_", StringComparison.Ordinal) && property.Key != "_meknasa_id")
                    parts.Add("p:" + property.Key + "=" + property.Value);
            foreach (var child in entity.Children)
                if (child is Solid solid)
                {
                    var faces = new List<string>();
                    foreach (var face in solid.Faces)
                    {
                        var plane = face.Plane;
                        faces.Add(plane.Normal.X.ToString("R", CultureInfo.InvariantCulture) + "," +
                                  plane.Normal.Y.ToString("R", CultureInfo.InvariantCulture) + "," +
                                  plane.Normal.Z.ToString("R", CultureInfo.InvariantCulture) + "," +
                                  plane.D.ToString("R", CultureInfo.InvariantCulture));
                    }
                    faces.Sort(StringComparer.Ordinal);
                    parts.Add("solid:" + string.Join(";", faces));
                }
            parts.Sort(StringComparer.Ordinal);
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("\n", parts)));
                var result = new StringBuilder(hash.Length * 2);
                foreach (byte b in hash) result.Append(b.ToString("x2", CultureInfo.InvariantCulture));
                return result.ToString();
            }
        }
    }
}
