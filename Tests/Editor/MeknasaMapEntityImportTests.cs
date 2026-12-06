using System;
using System.IO;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Scopa.Tests {
    public sealed class MeknasaMapEntityImportTests {
        private string mapPath;
        private GameObject imported;
        private GameObject prefab;
        private string prefabPath;

        [SetUp]
        public void SetUp() {
            mapPath = Path.Combine(Path.GetTempPath(), "meknasa-import-" + Guid.NewGuid().ToString("N") + ".map");
            File.WriteAllText(mapPath, "{\n\"classname\" \"worldspawn\"\n}\n" +
                "{\n\"classname\" \"oc_gate\"\n\"targetname\" \"gate_a\"\n\"speed\" \"2.5\"\n}\n" +
                "{\n\"classname\" \"oc_key\"\n\"_meknasa_id\" \"generated-id\"\n}\n");
        }

        [TearDown]
        public void TearDown() {
            if (imported != null) UnityEngine.Object.DestroyImmediate(imported);
            if (prefab != null) UnityEngine.Object.DestroyImmediate(prefab);
            if (!string.IsNullOrEmpty(prefabPath)) AssetDatabase.DeleteAsset(prefabPath);
            // Import can throw after allocating its root.
            var orphan = GameObject.Find(Path.GetFileNameWithoutExtension(mapPath));
            if (orphan != null) UnityEngine.Object.DestroyImmediate(orphan);
            if (File.Exists(mapPath)) File.Delete(mapPath);
        }

        [Test]
        public void DefaultModePreservesLegacyComponent() {
            var config = new ScopaMapConfig { findMaterials = false };
            Assert.That(config.entityDataMode, Is.EqualTo(ScopaMapConfig.EntityDataMode.Legacy));
            imported = ScopaCore.ImportMap(mapPath, config, out _);
            var legacy = FindEntity("oc_gate");
            Assert.That(legacy.GetComponent<ScopaEntity>(), Is.Not.Null);
            Assert.That(legacy.GetComponent<MeknasaMapEntity>(), Is.Null);
        }

        [Test]
        public void MapDataModeImportsOnlyNeutralComponentAndRetainsProperties() {
            var config = new ScopaMapConfig { findMaterials = false, entityDataMode = ScopaMapConfig.EntityDataMode.MapData };
            imported = ScopaCore.ImportMap(mapPath, config, out _);
            var gate = FindEntity("oc_gate");
            var data = gate.GetComponent<MeknasaMapEntity>();
            Assert.That(data, Is.Not.Null);
            Assert.That(gate.GetComponent<ScopaEntity>(), Is.Null);
            Assert.That(gate.GetComponents<IScopaEntityData>().Length, Is.EqualTo(1));
            Assert.That(data.ClassName, Is.EqualTo("oc_gate"));
            Assert.That(data.InstanceId, Is.EqualTo("gate_a"));
            Assert.That(data.Data.TryGetFloat("speed", out var speed), Is.True);
            Assert.That(speed, Is.EqualTo(2.5f));
            Assert.That(FindEntity("oc_key").GetComponent<MeknasaMapEntity>().InstanceId, Is.EqualTo("generated-id"));
        }

        [Test]
        public void MapDataSurvivesUnitySerialization() {
            var config = new ScopaMapConfig { findMaterials = false, entityDataMode = ScopaMapConfig.EntityDataMode.MapData };
            imported = ScopaCore.ImportMap(mapPath, config, out _);
            var source = FindEntity("oc_gate").GetComponent<MeknasaMapEntity>();
            prefab = new GameObject("serialization target");
            var copy = prefab.AddComponent<MeknasaMapEntity>();
            EditorJsonUtility.FromJsonOverwrite(EditorJsonUtility.ToJson(source), copy);
            Assert.That(copy.ClassName, Is.EqualTo("oc_gate"));
            Assert.That(copy.InstanceId, Is.EqualTo("gate_a"));
            Assert.That(copy.Data.TryGetFloat("speed", out var speed), Is.True);
            Assert.That(speed, Is.EqualTo(2.5f));
        }

        [Test]
        public void MapDataRejectsPrefabWithLegacyDataComponent() {
            prefab = new GameObject("legacy prefab");
            prefab.AddComponent<ScopaEntity>();
            prefabPath = "Assets/MeknasaLegacy-" + Guid.NewGuid().ToString("N") + ".prefab";
            var prefabAsset = PrefabUtility.SaveAsPrefabAsset(prefab, prefabPath);
            var config = new ScopaMapConfig { findMaterials = false, entityPrefab = prefabAsset, entityDataMode = ScopaMapConfig.EntityDataMode.MapData };
            var error = Assert.Throws<InvalidOperationException>(() => ScopaCore.ImportMap(mapPath, config, out _));
            StringAssert.Contains("ScopaEntity", error.Message);
            StringAssert.Contains("Legacy", error.Message);
        }

        private GameObject FindEntity(string classname) {
            foreach (Transform child in imported.GetComponentsInChildren<Transform>())
                if (child.name.StartsWith(classname + "#", StringComparison.Ordinal))
                    return child.gameObject;
            Assert.Fail("Missing imported entity: " + classname);
            return null;
        }
    }
}
