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
        private sealed class IdentityFile
        {
            public int version = 1;
            public string mapGuid;
            public List<MeknasaIdentityMatcher.Entry> entries = new List<MeknasaIdentityMatcher.Entry>();
        }

        private readonly string path;
        private readonly IdentityFile identities;
        private MeknasaMapIdentity(string path, IdentityFile identities) { this.path = path; this.identities = identities; }

        internal static MeknasaMapIdentity Prepare(MapFile map, string mapGuid, string projectDirectory)
        {
            if (map == null || map.Worldspawn == null) throw new ArgumentException("Map has no worldspawn.");
            if (string.IsNullOrWhiteSpace(mapGuid)) throw new ArgumentException("Map asset has no GUID.");
            string directory = Path.Combine(projectDirectory, "ProjectSettings", "MeknasaIdentities");
            string path = Path.Combine(directory, mapGuid + ".json");
            IdentityFile previous = File.Exists(path) ? JsonUtility.FromJson<IdentityFile>(File.ReadAllText(path)) : null;
            if (File.Exists(path) && (previous == null || previous.version != 1 || previous.mapGuid != mapGuid || previous.entries == null))
                throw new InvalidOperationException("Invalid Meknasa identity sidecar: " + path);
            if (previous == null) previous = new IdentityFile { mapGuid = mapGuid };

            var entities = new List<Entity>();
            Collect(map.Worldspawn, entities);
            var unnamed = new List<Entity>();
            var fingerprints = new List<string>();
            var reserved = new List<string>();
            foreach (var entity in entities)
            {
                if (entity.Properties.TryGetValue("targetname", out string target) && !string.IsNullOrWhiteSpace(target))
                {
                    reserved.Add(target.Trim());
                    continue;
                }
                unnamed.Add(entity);
                fingerprints.Add(Fingerprint(entity));
            }
            var matched = MeknasaIdentityMatcher.Match(fingerprints, previous.entries, reserved);
            for (int i = 0; i < unnamed.Count; i++)
                unnamed[i].Properties["_meknasa_id"] = matched[i].id;
            return new MeknasaMapIdentity(path, new IdentityFile { mapGuid = mapGuid, entries = matched });
        }

        internal void Save()
        {
            string json = JsonUtility.ToJson(identities, true) + "\n";
            if (File.Exists(path) && File.ReadAllText(path) == json) return;
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, ".meknasa-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        private static void Collect(Entity parent, List<Entity> entities)
        {
            foreach (var child in parent.Children)
            {
                if (!(child is Entity entity)) continue;
                // TrenchBroom groups and layers are editor metadata, not gameplay entities.
                if (entity.ClassName != "func_group") entities.Add(entity);
                Collect(entity, entities);
            }
        }

        private static string Fingerprint(Entity entity)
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
