using System;
using System.Collections.Generic;

namespace Scopa
{
    /// <summary>Matches map entity fingerprints to persisted IDs without guessing ambiguous identities.</summary>
    public static class MeknasaIdentityMatcher
    {
        [Serializable]
        public sealed class Entry
        {
            public string fingerprint;
            public string id;
            public string className;
            public string shape;
            public string label;
            public bool hasPosition;
            public float x;
            public float y;
            public float z;
        }

        /// <summary>
        /// Returns one ID per current fingerprint. Existing matches retain their IDs; additions receive new IDs.
        /// Throws when duplicate fingerprints or simultaneous unmatched additions and removals prevent safe matching.
        /// The caller persists the returned entries only after the map has imported successfully.
        /// </summary>
        public static List<Entry> Match(IReadOnlyList<string> fingerprints, IReadOnlyList<Entry> previous,
            IEnumerable<string> reservedIds)
        {
            if (fingerprints == null) throw new ArgumentNullException(nameof(fingerprints));
            if (previous == null) throw new ArgumentNullException(nameof(previous));
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (reservedIds != null)
                foreach (string id in reservedIds)
                    if (!string.IsNullOrWhiteSpace(id)) used.Add(id);
            var old = new Dictionary<string, Entry>(StringComparer.Ordinal);
            foreach (var entry in previous)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.fingerprint) || string.IsNullOrWhiteSpace(entry.id))
                    throw new InvalidOperationException("Identity file contains an invalid entry.");
                if (old.ContainsKey(entry.fingerprint) || !used.Add(entry.id))
                    throw new InvalidOperationException("Identity file contains an ambiguous fingerprint or duplicate ID.");
                old.Add(entry.fingerprint, entry);
            }
            var current = new HashSet<string>(StringComparer.Ordinal);
            int newCount = 0;
            foreach (string fingerprint in fingerprints)
            {
                if (string.IsNullOrWhiteSpace(fingerprint) || !current.Add(fingerprint))
                    throw new InvalidOperationException("Map contains entities with ambiguous fingerprints; identity matching requires manual resolution.");
                if (!old.ContainsKey(fingerprint)) newCount++;
            }
            int removedCount = 0;
            foreach (var pair in old)
                if (!current.Contains(pair.Key)) removedCount++;
            if (newCount > 0 && removedCount > 0)
                throw new InvalidOperationException("Map entities changed in a way that cannot be matched safely; identity matching requires manual resolution.");

            var result = new List<Entry>(fingerprints.Count);
            foreach (string fingerprint in fingerprints)
            {
                string id;
                if (old.TryGetValue(fingerprint, out var entry)) id = entry.id;
                else
                {
                    do { id = "mek_" + Guid.NewGuid().ToString("N"); } while (!used.Add(id));
                }
                result.Add(new Entry { fingerprint = fingerprint, id = id });
            }
            return result;
        }
    }
}
