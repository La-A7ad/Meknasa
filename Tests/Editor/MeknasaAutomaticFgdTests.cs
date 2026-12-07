using System;
using System.IO;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Scopa.Tests
{
    public sealed class MeknasaAutomaticFgdTests
    {
        private ScopaProjectSettings settings;
        private ScopaFgdConfigAsset registry;
        private string output;

        [SetUp]
        public void SetUp()
        {
            settings = ScriptableObject.CreateInstance<ScopaProjectSettings>();
            registry = ScriptableObject.CreateInstance<ScopaFgdConfigAsset>();
            registry.config.includeFgds = Array.Empty<ScopaFgdConfigAsset>();
            registry.config.entityBases = Array.Empty<ScopaFgdConfig.FgdClassBase>();
            registry.config.worldspawn.baseIncludes = Array.Empty<string>();
            registry.config.worldspawn.properties = Array.Empty<ScopaFgdConfig.FgdProperty>();
            registry.config.entityTypes = new[] {
                new ScopaFgdConfig.FgdClass("test_entity", ScopaFgdConfig.FgdClassType.PointClass) {
                    baseIncludes = Array.Empty<string>(), properties = Array.Empty<ScopaFgdConfig.FgdProperty>()
                }
            };
        }

        [TearDown]
        public void TearDown()
        {
            if (!string.IsNullOrEmpty(output) && File.Exists(output)) File.Delete(output);
            Object.DestroyImmediate(settings);
            Object.DestroyImmediate(registry);
        }

        [Test]
        public void RelativePathUsesProjectRootAndUnchangedExportIsNotRewritten()
        {
            string filename = "Meknasa-fgd-test-" + Guid.NewGuid().ToString("N") + ".fgd";
            output = Path.Combine(Directory.GetParent(Application.dataPath).FullName, filename);
            settings.automaticFgdExportPath = filename;
            string oldWorkingDirectory = Directory.GetCurrentDirectory();
            try
            {
                Directory.SetCurrentDirectory(Path.GetTempPath());
                Export();
                Assert.That(File.Exists(output), Is.True);
                string contents = File.ReadAllText(output);
                StringAssert.Contains("worldspawn", contents);
                StringAssert.Contains("test_entity", contents);
                StringAssert.DoesNotContain("// generated on", contents);
                StringAssert.DoesNotContain("\r", contents);
                Assert.That(contents.EndsWith("\n\n", StringComparison.Ordinal), Is.False);
                foreach (string line in contents.Split('\n')) Assert.That(line, Is.EqualTo(line.TrimEnd()));

                File.SetLastWriteTimeUtc(output, new DateTime(2001, 1, 1, 0, 0, 0, DateTimeKind.Utc));
                DateTime previousWrite = File.GetLastWriteTimeUtc(output);
                Export();
                Assert.That(File.ReadAllText(output), Is.EqualTo(contents));
                Assert.That(File.GetLastWriteTimeUtc(output), Is.EqualTo(previousWrite));
            }
            finally
            {
                Directory.SetCurrentDirectory(oldWorkingDirectory);
            }
        }

        [Test]
        public void AbsoluteExportPathsRemainSupported()
        {
            output = Path.Combine(Path.GetTempPath(), "Meknasa-fgd-test-" + Guid.NewGuid().ToString("N") + ".fgd");
            settings.automaticFgdExportPath = output;
            Export();
            Assert.That(File.Exists(output), Is.True);
            StringAssert.Contains("test_entity", File.ReadAllText(output));
        }

        private void Export()
        {
            Type exporter = Type.GetType("Scopa.Editor.MeknasaAutomaticFgd, Scopa.Editor");
            Assert.That(exporter, Is.Not.Null);
            MethodInfo method = exporter.GetMethod("Export", BindingFlags.Static | BindingFlags.NonPublic);
            Assert.That(method, Is.Not.Null);
            method.Invoke(null, new object[] { settings, registry });
        }
    }
}
