using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace Scopa.Tests.Editor
{
    public sealed class MeknasaIdentityReconcilerTests
    {
        private static MeknasaIdentityMatcher.Entry Entry(string fingerprint, string id, string kind, string shape, float x) =>
            new MeknasaIdentityMatcher.Entry { fingerprint = fingerprint, id = id, className = kind, shape = shape, hasPosition = true, x = x };

        [Test]
        public void ExactLegacyEntriesAreUpgradedWithoutChangingTheirIds()
        {
            var previous = new[] { new MeknasaIdentityMatcher.Entry { fingerprint = "old", id = "mek_1" } };
            var current = new[] { Entry("old", null, "oc_gate", "box", 2) };
            var result = MeknasaIdentityReconciler.Reconcile(current, previous, null);
            Assert.That(result[0].id, Is.EqualTo("mek_1"));
            Assert.That(result[0].className, Is.EqualTo("oc_gate"));
            Assert.That(result[0].x, Is.EqualTo(2));
        }

        [Test]
        public void UniqueMoveAndPropertyEditPreserveIds()
        {
            var previous = new[] { Entry("gate-before", "mek_gate", "oc_gate", "box", 0), Entry("key-before", "mek_key", "oc_key", "pickup", 5) };
            var current = new[] { Entry("key-after", null, "oc_key", "changed", 5), Entry("gate-after", null, "oc_gate", "box", 10) };
            var result = MeknasaIdentityReconciler.Reconcile(current, previous, null);
            Assert.That(result[0].id, Is.EqualTo("mek_key"));
            Assert.That(result[1].id, Is.EqualTo("mek_gate"));
        }

        [Test]
        public void MultipleCandidateMovesStopWithoutChangingInputs()
        {
            var previous = new[] { Entry("a", "mek_a", "gate", "box", 1), Entry("b", "mek_b", "gate", "box", 2) };
            var current = new[] { Entry("c", null, "gate", "box", 3), Entry("d", null, "gate", "box", 4) };
            Assert.Throws<MeknasaIdentityReconciler.AmbiguousIdentityException>(() => MeknasaIdentityReconciler.Reconcile(current, previous, null));
            Assert.That(previous[0].id, Is.EqualTo("mek_a"));
            Assert.That(current[0].id, Is.Null);
        }

        [Test]
        public void AdditionsAndRemovalsDoNotChangeExistingIds()
        {
            var old = new[] { Entry("kept", "mek_old", "gate", "box", 0) };
            var added = MeknasaIdentityReconciler.Reconcile(new[] { Entry("kept", null, "gate", "box", 0), Entry("new", null, "key", "point", 5) }, old, new[] { "reserved" });
            Assert.That(added[0].id, Is.EqualTo("mek_old"));
            Assert.That(added[1].id, Is.Not.EqualTo("mek_old"));
            Assert.That(added[1].id, Is.Not.EqualTo("reserved"));
            var removed = MeknasaIdentityReconciler.Reconcile(new[] { Entry("kept", null, "gate", "box", 0) }, added, null);
            Assert.That(removed[0].id, Is.EqualTo("mek_old"));
        }

        [Test]
        public void UnrelatedClassDeletionAndAdditionCanProceed()
        {
            var previous = new[] { Entry("old", "mek_gate", "gate", "box", 0) };
            var current = new[] { Entry("new", null, "pickup", "point", 0) };
            var result = MeknasaIdentityReconciler.Reconcile(current, previous, null);
            Assert.That(result[0].id, Is.Not.EqualTo("mek_gate"));
        }

        [Test]
        public void UnknownLegacyAndDuplicateFingerprintsRequireResolution()
        {
            var legacy = new[] { new MeknasaIdentityMatcher.Entry { fingerprint = "old", id = "mek_old" } };
            Assert.Throws<MeknasaIdentityReconciler.AmbiguousIdentityException>(() => MeknasaIdentityReconciler.Reconcile(new[] { Entry("new", null, "gate", "box", 0) }, legacy, null));
            Assert.Throws<MeknasaIdentityReconciler.AmbiguousIdentityException>(() => MeknasaIdentityReconciler.Reconcile(new[] { Entry("same", null, "gate", "box", 0), Entry("same", null, "gate", "box", 0) }, Array.Empty<MeknasaIdentityMatcher.Entry>(), null));
        }
    }
}
