using System;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Scopa.Tests {
    public sealed class MeknasaEntitySchemaTests {
        private GameObject prefab;

        [SetUp]
        public void SetUp() => prefab = new GameObject("mover prefab");

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(prefab);

        [Test]
        public void MarkerPropertiesAppearInExportWithTargetLinksAndDefaults() {
            var marker = prefab.AddComponent<MeknasaEntity>();
            marker.properties = new[] {
                Property("targetname", ScopaFgdConfig.FgdPropertyType.String, "Name", ""),
                Property("target", ScopaFgdConfig.FgdPropertyType.String, "First point", ""),
                Property("speed", ScopaFgdConfig.FgdPropertyType.Float, "Speed", "2")
            };
            string exported = Definition().ToString();
            StringAssert.Contains("targetname(target_source)", exported);
            StringAssert.Contains("target(target_destination)", exported);
            StringAssert.Contains("speed(float): \"Speed\" : \"2\"", exported);
        }

        [Test]
        public void RegistryPropertyOverridesThePrefabSchema() {
            var marker = prefab.AddComponent<MeknasaEntity>();
            marker.properties = new[] { Property("speed", ScopaFgdConfig.FgdPropertyType.Float, "Prefab speed", "2") };
            var definition = Definition();
            definition.properties = new[] { Property("speed", ScopaFgdConfig.FgdPropertyType.Float, "Registry speed", "3") };
            string exported = definition.ToString();
            StringAssert.Contains("Registry speed", exported);
            StringAssert.DoesNotContain("Prefab speed", exported);
        }

        [Test]
        public void DuplicateOrInvalidMarkerKeysAreRejected() {
            var marker = prefab.AddComponent<MeknasaEntity>();
            marker.properties = new[] {
                Property("target", ScopaFgdConfig.FgdPropertyType.String, "", ""),
                Property("TARGET", ScopaFgdConfig.FgdPropertyType.String, "", "")
            };
            StringAssert.Contains("more than once", Assert.Throws<InvalidOperationException>(() => Definition().ToString()).Message);
            marker.properties = new[] { Property(" bad ", ScopaFgdConfig.FgdPropertyType.String, "", "") };
            StringAssert.Contains("invalid", Assert.Throws<InvalidOperationException>(() => Definition().ToString()).Message);
        }

        private ScopaFgdConfig.FgdClass Definition() => new ScopaFgdConfig.FgdClass("oc_mover", ScopaFgdConfig.FgdClassType.SolidClass) {
            entityPrefab = prefab,
            baseIncludes = Array.Empty<string>(),
            properties = Array.Empty<ScopaFgdConfig.FgdProperty>()
        };

        private static ScopaFgdConfig.FgdProperty Property(string key, ScopaFgdConfig.FgdPropertyType type, string label, string value) =>
            new ScopaFgdConfig.FgdProperty(key, type, label, "", value);
    }
}
