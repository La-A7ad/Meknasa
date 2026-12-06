using System;
using System.Collections.Generic;

namespace Scopa
{
    /// <summary>Matches identity records conservatively. The source map never needs to be rewritten.</summary>
    public static class MeknasaIdentityReconciler
    {
        public sealed class AmbiguousIdentityException : InvalidOperationException
        {
            public AmbiguousIdentityException(string message) : base(message) { }
        }

        /// <summary>Returns fresh records in current-map order, retaining IDs for unambiguous matches.</summary>
        public static List<MeknasaIdentityMatcher.Entry> Reconcile(
            IReadOnlyList<MeknasaIdentityMatcher.Entry> current,
            IReadOnlyList<MeknasaIdentityMatcher.Entry> previous,
            IEnumerable<string> reservedIds)
        {
            if (current == null) throw new ArgumentNullException(nameof(current));
            if (previous == null) throw new ArgumentNullException(nameof(previous));
            var usedIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (reservedIds != null)
                foreach (string id in reservedIds)
                    if (!string.IsNullOrWhiteSpace(id)) usedIds.Add(id);
            var oldByFingerprint = new Dictionary<string, int>(StringComparer.Ordinal);
            for (int i = 0; i < previous.Count; i++)
            {
                var entry = previous[i];
                if (entry == null || string.IsNullOrWhiteSpace(entry.fingerprint) || string.IsNullOrWhiteSpace(entry.id) ||
                    oldByFingerprint.ContainsKey(entry.fingerprint) || !usedIds.Add(entry.id))
                    throw new InvalidOperationException("Identity sidecar contains invalid or duplicate IDs or fingerprints.");
                oldByFingerprint.Add(entry.fingerprint, i);
            }
            var currentFingerprints = new HashSet<string>(StringComparer.Ordinal);
            foreach (var entry in current)
                if (entry == null || string.IsNullOrWhiteSpace(entry.fingerprint) || !currentFingerprints.Add(entry.fingerprint))
                    throw new AmbiguousIdentityException("Two current map entities have identical identity fingerprints. Make them distinguishable before importing.");
            var matchedOld = new bool[previous.Count];
            var match = new int[current.Count];
            for (int i = 0; i < match.Length; i++) match[i] = -1;
            for (int i = 0; i < current.Count; i++)
                if (oldByFingerprint.TryGetValue(current[i].fingerprint, out int index))
                {
                    match[i] = index;
                    matchedOld[index] = true;
                }

            // Only accept one-to-one strong candidates; never use nearest-neighbour guessing.
            bool progress;
            do
            {
                progress = false;
                for (int i = 0; i < current.Count; i++)
                {
                    if (match[i] >= 0) continue;
                    int candidate = -1, count = 0;
                    for (int j = 0; j < previous.Count; j++)
                        if (!matchedOld[j] && StrongMatch(current[i], previous[j])) { candidate = j; count++; }
                    if (count != 1) continue;
                    int reverseCount = 0;
                    for (int k = 0; k < current.Count; k++)
                        if (match[k] < 0 && StrongMatch(current[k], previous[candidate])) reverseCount++;
                    if (reverseCount != 1) continue;
                    match[i] = candidate;
                    matchedOld[candidate] = true;
                    progress = true;
                }
            } while (progress);

            int unmatchedCurrent = 0, unmatchedOld = 0;
            for (int i = 0; i < current.Count; i++) if (match[i] < 0) unmatchedCurrent++;
            for (int i = 0; i < previous.Count; i++) if (!matchedOld[i]) unmatchedOld++;
            if (unmatchedCurrent > 0 && unmatchedOld > 0)
                for (int i = 0; i < current.Count; i++)
                    if (match[i] < 0)
                        for (int j = 0; j < previous.Count; j++)
                            if (!matchedOld[j] && (string.IsNullOrEmpty(previous[j].className) ||
                                string.IsNullOrEmpty(current[i].className) ||
                                string.Equals(current[i].className, previous[j].className, StringComparison.OrdinalIgnoreCase)))
                                throw new AmbiguousIdentityException($"Cannot safely match {unmatchedCurrent} current and {unmatchedOld} previous entities. Select the map and use Tools > Meknasa > Resolve Map Identities.");
            var result = new List<MeknasaIdentityMatcher.Entry>(current.Count);
            for (int i = 0; i < current.Count; i++)
            {
                var item = current[i];
                string id;
                if (match[i] >= 0) id = previous[match[i]].id;
                else do { id = "mek_" + Guid.NewGuid().ToString("N"); } while (!usedIds.Add(id));
                result.Add(new MeknasaIdentityMatcher.Entry { fingerprint = item.fingerprint, id = id, className = item.className,
                    shape = item.shape, label = item.label, hasPosition = item.hasPosition, x = item.x, y = item.y, z = item.z });
            }
            return result;
        }

        private static bool StrongMatch(MeknasaIdentityMatcher.Entry current, MeknasaIdentityMatcher.Entry previous)
        {
            if (string.IsNullOrEmpty(current.className) || !string.Equals(current.className, previous.className, StringComparison.OrdinalIgnoreCase)) return false;
            bool samePosition = current.hasPosition && previous.hasPosition && current.x == previous.x && current.y == previous.y && current.z == previous.z;
            bool sameShape = !string.IsNullOrEmpty(current.shape) && string.Equals(current.shape, previous.shape, StringComparison.Ordinal);
            return samePosition || sameShape;
        }
    }
}
