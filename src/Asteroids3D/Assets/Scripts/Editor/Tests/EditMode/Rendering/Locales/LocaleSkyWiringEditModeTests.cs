using System.IO;
using System.Linq;
using NUnit.Framework;
using Substrate;
using Substrate.Services.Locales;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Tests.EditMode.Rendering.Locales
{
    /// <summary>
    /// What every locale prefab must satisfy, read from the asset: opening or instantiating one bakes its cloud tile,
    /// which takes seconds.
    /// </summary>
    [Category("Sectors")]
    public class LocaleSkyWiringEditModeTests
    {
        private const string BootScene = "Assets/Scenes/InitScene.unity";

        // The two locales whose own light tints ships; every other one leaves ship colours alone.
        private static readonly string[] TintedLocales = { "CopperTurquoise", "IllustratedBlue" };

        internal static string[] LocalePrefabPaths() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Locales" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, System.StringComparer.Ordinal)
                .ToArray();

        [TestCaseSource(nameof(LocalePrefabPaths))]
        public void Locale_HasOneSkyRoot_AndDrawsOnlyItsOwnMaterialsOnTheSkyLayer(string path)
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>(path);
            Assert.IsTrue(locale, "The locale service instantiates the prefab by the LocaleSky at its root.");
            Assert.That(locale.GetComponentsInChildren<LocaleSky>(true), Has.Length.EqualTo(1),
                "Two LocaleSky roots would draw every sky layer twice.");
            foreach (var layer in locale.GetComponentsInChildren<Renderer>(true))
            {
                Assert.That(layer.gameObject.layer, Is.EqualTo(LayerIds.Sky), $"{layer.name} layer");
                Assert.IsTrue(layer.sharedMaterial, $"{layer.name} has no material.");
                Assert.That(AssetDatabase.GetAssetPath(layer.sharedMaterial), Does.StartWith(OwnFolder(locale)),
                    $"Editing {layer.name} would recolour another locale.");
            }
        }

        [TestCaseSource(nameof(LocalePrefabPaths))]
        public void Locale_SortsBackgroundThenStarsAndCloudsThenPlanetThenCloseClouds(string path)
        {
            var layers = AssetDatabase.LoadAssetAtPath<LocaleSky>(path).GetComponentsInChildren<Renderer>(true)
                .Select(layer => layer.sharedMaterial).ToArray();
            var background = Drawing(layers, "Locales/Flat Background").Single();
            var stars = Drawing(layers, "Custom/StarField");
            var clouds = Drawing(layers, "Custom/Nebula");
            var closeClouds = clouds.Single(cloud => cloud.GetFloat("_ZTest") == (float)CompareFunction.Always);

            Assert.That(stars.Length, Is.GreaterThanOrEqualTo(2), "near and distant star layers");
            Assert.That(stars.Select(star => star.GetFloat("_Seed")), Is.Unique, "Star layers would lock into one pattern.");
            foreach (var star in stars)
            {
                Assert.That(star.GetFloat("_StarDensity"), Is.GreaterThan(0f), $"{star.name} draws no stars.");
                Assert.That(star.GetFloat("_ParallaxNear"), Is.GreaterThanOrEqualTo(star.GetFloat("_ParallaxFar")),
                    $"{star.name}: distant stars would slide past near ones.");
            }
            foreach (var layer in layers.Where(layer => layer != background))
                Assert.That(layer.renderQueue, Is.GreaterThan(background.renderQueue), $"The background covers {layer.name}.");
            foreach (var layer in layers.Where(layer => layer != closeClouds))
                Assert.That(layer.renderQueue, Is.LessThan(closeClouds.renderQueue), $"{layer.name} covers the close clouds.");
            foreach (var bank in clouds.Where(cloud => cloud != closeClouds))
                Assert.That(bank.renderQueue, Is.GreaterThan(stars.Min(star => star.renderQueue))
                    .And.LessThan(stars.Max(star => star.renderQueue)), $"{bank.name} must dim only the distant stars.");
            foreach (var planet in Drawing(layers, "Locales/Planet"))
                foreach (var layer in stars.Concat(clouds).Where(layer => layer != closeClouds))
                    Assert.That(planet.renderQueue, Is.GreaterThan(layer.renderQueue), $"{layer.name} shows through the planet.");
        }

        [TestCaseSource(nameof(LocalePrefabPaths))]
        public void Locale_BakesATileForExactlyItsCloudBanks(string path)
        {
            foreach (var layer in AssetDatabase.LoadAssetAtPath<LocaleSky>(path).GetComponentsInChildren<Renderer>(true))
            {
                var material = layer.sharedMaterial;
                var cloudBank = material.HasProperty("_CloudOpacity") && material.GetFloat("_CloudOpacity") > 0;
                Assert.That((bool)layer.GetComponent<CloudBankTile>(), Is.EqualTo(cloudBank),
                    $"{layer.name}: a cloud bank samples a baked tile, so exactly those carry CloudBankTile.");
                if (cloudBank)
                    Assert.That(material.GetFloat("_NebulaZoomResponse"), Is.Zero,
                        $"{layer.name}: a baked tile cannot respond to zoom.");
            }
        }

        [TestCaseSource(nameof(LocalePrefabPaths))]
        public void Locale_LightsShipsFromItsOwnAmbientReflectionAndSun(string path)
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>(path);
            var lighting = locale.Lighting;
            Assert.That(lighting.ambientMode, Is.EqualTo(AmbientMode.Flat));
            Assert.That(lighting.reflectionMode, Is.EqualTo(DefaultReflectionMode.Custom));
            Assert.That(lighting.reflection, Is.InstanceOf<Cubemap>());
            Assert.That(AssetDatabase.GetAssetPath(lighting.reflection), Does.StartWith(OwnFolder(locale)));
            if (lighting.sun)
                Assert.IsTrue(lighting.sun.transform.IsChildOf(locale.transform), "A locale's sun is its own light.");

            if (TintedLocales.Contains(locale.name)) return;
            Assert.IsTrue(IsGrey(lighting.ambientSkyColor), "The ambient light tints ships.");
            foreach (var light in locale.GetComponentsInChildren<Light>(true))
                Assert.IsTrue(IsGrey(light.color) && !light.useColorTemperature, $"{light.name} tints ships.");
            var reflection = (Cubemap)lighting.reflection;
            for (var face = 0; face < 6; face++)
                Assert.IsTrue(reflection.GetPixels((CubemapFace)face).All(IsGrey), "The reflection tints ships.");
        }

        // The hosted lane carries planet textures as LFS pointers, which import as no texture.
        [Test, Category("RequiresLfsPng")]
        public void EveryPlanetTexture_WrapsAroundItsGlobe()
        {
            foreach (var path in LocalePrefabPaths())
            {
                var layers = AssetDatabase.LoadAssetAtPath<LocaleSky>(path).GetComponentsInChildren<Renderer>(true);
                foreach (var planet in Drawing(layers.Select(layer => layer.sharedMaterial).ToArray(), "Locales/Planet"))
                {
                    Assert.IsTrue(planet.mainTexture, $"{path}: the planet has no surface texture.");
                    Assert.That(planet.mainTexture.wrapModeU, Is.EqualTo(TextureWrapMode.Repeat), path);
                    Assert.That(planet.mainTexture.wrapModeV, Is.EqualTo(TextureWrapMode.Clamp), path);
                }
            }
        }

        [Test]
        public void BootScene_LeavesTheBackdropAndLightingToTheLocale()
        {
            var previous = SceneManager.GetActiveScene();
            var scene = EditorSceneManager.OpenScene(BootScene, OpenSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                Assert.IsNull(RenderSettings.skybox, "The locale's sky layers are the only backdrop.");
                Assert.IsNull(RenderSettings.customReflectionTexture, "The locale brings its own reflection.");
                Assert.That(scene.GetRootGameObjects().Where(g => g.GetComponentInChildren<LocaleSky>(true)), Is.Empty,
                    "A sky in the boot scene draws behind every locale.");
                // Unity reads a missing lighting asset as null, but the stale reference still overrides the locale.
                Assert.That(File.ReadAllText(BootScene), Does.Contain("m_LightingDataAsset: {fileID: 0}"));
            }
            finally
            {
                SceneManager.SetActiveScene(previous);
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static string OwnFolder(LocaleSky locale) => $"Assets/Visuals/Locales/Sky/Locales/{locale.name}/";

        private static Material[] Drawing(Material[] layers, string shader) =>
            layers.Where(layer => layer.shader.name == shader).ToArray();

        private static bool IsGrey(Color color) =>
            Mathf.Max(color.r, color.g, color.b) - Mathf.Min(color.r, color.g, color.b) < .01f;
    }
}
