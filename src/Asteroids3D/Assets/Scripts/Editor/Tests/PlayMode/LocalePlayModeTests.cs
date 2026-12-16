#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Services.Locales;
using Tests.PlayMode.Common.Locales;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    /// <summary>
    /// PlayMode coverage for <see cref="LocaleService"/>: showing a locale instantiates it under the root and applies
    /// its lighting, a repeat show keeps the instance, a different locale replaces it, and showing none restores the
    /// boot lighting. The active scene never changes.
    /// Locales are runtime-built templates, so the tests depend on no locale asset.
    /// </summary>
    [TestFixture]
    [Category("Sectors")]
    public class LocalePlayModeTests
    {
        private static readonly Color AmbientA = new(0.3f, 0.1f, 0.1f);
        private static readonly Color AmbientB = new(0.1f, 0.3f, 0.1f);
        private const float LocaleShadow = 0.6f;
        private const float LocaleVeil = 0.7f;

        private Scene boot;
        private GameObject templates;
        private GameObject root;
        private LocaleSky localeA;
        private LocaleSky localeB;
        private LightingSnapshot bootLighting;
        private readonly List<Material> cloudMaterials = new();

        [SetUp]
        public void SetUp()
        {
            boot = SceneManager.GetActiveScene();
            bootLighting = LightingSnapshot.Capture();
            templates = new GameObject("Locale templates");
            templates.SetActive(false);
            localeA = Template("LocaleTestA", AmbientA);
            localeB = Template("LocaleTestB", AmbientB);
            root = new GameObject("Locale root");
        }

        [TearDown]
        public void TearDown()
        {
            Object.Destroy(root);
            Object.Destroy(templates);
            foreach (var material in cloudMaterials) Object.Destroy(material);
            cloudMaterials.Clear();
            bootLighting.Restore();
        }

        [UnityTest]
        public IEnumerator Show_InstantiatesTheLocaleUnderTheRoot_AndAppliesItsLighting()
        {
            var locales = new LocaleService(root.transform);
            locales.Show(localeA);
            yield return null;
            Assert.That(Instances().Select(i => i.name), Is.EqualTo(new[] { localeA.name }));
            Assert.IsTrue(Instances()[0].Shown);
            Assert.AreEqual(AmbientA, RenderSettings.ambientLight);
            Assert.AreEqual(boot, SceneManager.GetActiveScene(), "showing a locale never changes the active scene");
        }

        [UnityTest]
        public IEnumerator ShowTheSameLocaleOrNone_KeepsTheInstance()
        {
            var locales = new LocaleService(root.transform);
            locales.Show(localeA);
            var shown = Instances().Single();
            locales.Show(localeA);
            locales.Show(null);
            yield return null;
            Assert.That(Instances(), Is.EqualTo(new[] { shown }));
        }

        [UnityTest]
        public IEnumerator ShowDifferentLocale_ReplacesTheInstance()
        {
            var locales = new LocaleService(root.transform);
            locales.Show(localeA);
            locales.Show(localeB);
            yield return null;
            Assert.That(Instances().Select(i => i.name), Is.EqualTo(new[] { localeB.name }),
                "The previous locale must be destroyed when a different one is shown.");
            Assert.AreEqual(AmbientB, RenderSettings.ambientLight);
        }

        [UnityTest]
        public IEnumerator ShowingNoLocale_DestroysTheShownOne_AndLeavesNoTraceInTheLighting([Values] bool byClearing)
        {
            new LocaleLighting
            {
                ambientMode = AmbientMode.Flat, ambientSkyColor = AmbientB,
                shadowTint = AmbientB, shadowStrength = 0.4f,
                backgroundVeilColor = AmbientB, backgroundVeilStrength = 0.2f,
            }.Apply();
            var before = LocaleLighting.Capture();
            var locales = new LocaleService(root.transform);

            locales.Show(localeA);
            var lit = LocaleLighting.Capture();
            Assert.AreEqual(LocaleShadow, lit.shadowStrength, "the locale tints the shadows");
            Assert.AreEqual(LocaleVeil, lit.backgroundVeilStrength, "the locale veils the background");

            if (byClearing) locales.Clear();
            else locales.ShowIdle();
            yield return null;

            Assert.That(Instances(), Is.Empty);
            Assert.AreEqual(before, LocaleLighting.Capture());
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator RevisitedLocale_ReusesItsBakedTile_AndClearReleasesIt()
        {
            AddCloudBank(localeA);
            var locales = new LocaleService(root.transform, localeA);
            locales.ShowIdle();
            var old = Instances().Single();
            var tile = BakedTile(old);
            Assert.IsTrue(tile.IsCreated());
            locales.Show(localeB);
            yield return null;
            Assert.IsFalse(old, "the locale instance itself must still be destroyed");
            Assert.IsTrue(tile && tile.IsCreated(), "the retired tile stays available for the next visit");
            locales.ShowIdle();
            yield return null;
            Assert.AreSame(tile, BakedTile(Instances().Single()));
            locales.Clear();
            yield return null;
            yield return null;
            Assert.IsFalse(tile, "clearing the service releases even a tile reused by the active locale");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator ChangedMaterial_RebakesInsteadOfReusingStaleTile()
        {
            var material = AddCloudBank(localeA);
            var locales = new LocaleService(root.transform);
            locales.Show(localeA);
            var oldTile = BakedTile(Instances().Single());
            locales.Show(localeB);
            yield return null;
            material.SetFloat("_Seed", 42f);
            locales.Show(localeA);
            yield return null;
            Assert.AreNotSame(oldTile, BakedTile(Instances().Single()));
            Assert.IsFalse(oldTile, "a mismatched cached tile is discarded");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator RetiredTiles_AreBounded_AndRootDestructionReleasesAll()
        {
            var locales = new LocaleService(root.transform);
            var tiles = new List<RenderTexture>();
            for (var i = 0; i < 5; i++)
            {
                var template = Template("Cloud locale " + i, AmbientA);
                AddCloudBank(template);
                locales.Show(template);
                yield return null;
                tiles.Add(BakedTile(Instances().Single()));
            }
            yield return null;
            Assert.IsFalse(tiles[0], "the fourth retired tile exceeds the cache budget");
            Assert.IsTrue(tiles.Skip(1).All(tile => tile && tile.IsCreated()));
            Object.Destroy(root);
            yield return null;
            yield return null;
            Assert.IsTrue(tiles.All(tile => !tile), "scene teardown releases both retired and active tiles");
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator ReleasedTexture_RebakesOnTheNextVisit()
        {
            AddCloudBank(localeA);
            var locales = new LocaleService(root.transform);
            locales.Show(localeA);
            var oldTile = BakedTile(Instances().Single());
            locales.Show(localeB);
            yield return null;
            oldTile.Release();
            locales.Show(localeA);
            yield return null;
            var newTile = BakedTile(Instances().Single());
            Assert.AreNotSame(oldTile, newTile);
            Assert.IsTrue(newTile.IsCreated());
            Assert.IsFalse(oldTile);
        }
        private Material AddCloudBank(LocaleSky locale)
        {
            var material = new Material(Shader.Find("Custom/Nebula"));
            material.SetFloat("_CloudOpacity", 0.85f);
            material.SetFloat("_NebulaStrength", 1f);
            cloudMaterials.Add(material);
            var layer = new GameObject("Cloud bank", typeof(MeshRenderer));
            layer.transform.SetParent(locale.transform, false);
            layer.GetComponent<Renderer>().sharedMaterial = material;
            layer.AddComponent<CloudBankTile>();
            return material;
        }

        private static RenderTexture BakedTile(LocaleSky locale)
        {
            var block = new MaterialPropertyBlock();
            locale.GetComponentInChildren<CloudBankTile>().GetComponent<Renderer>().GetPropertyBlock(block);
            return (RenderTexture)block.GetTexture("_CloudBankTile");
        }
        private LocaleSky[] Instances() => root.GetComponentsInChildren<LocaleSky>(true);

        private LocaleSky Template(string name, Color ambient)
        {
            var go = new GameObject(name);
            go.transform.SetParent(templates.transform, false);
            var sky = go.AddComponent<LocaleSky>();
            var lighting = new SerializedObject(sky);
            lighting.FindProperty("lighting.ambientMode").intValue = (int)AmbientMode.Flat;
            lighting.FindProperty("lighting.ambientSkyColor").colorValue = ambient;
            lighting.FindProperty("lighting.shadowStrength").floatValue = LocaleShadow;
            lighting.FindProperty("lighting.backgroundVeilStrength").floatValue = LocaleVeil;
            lighting.ApplyModifiedPropertiesWithoutUndo();
            return sky;
        }
    }
}
#endif
