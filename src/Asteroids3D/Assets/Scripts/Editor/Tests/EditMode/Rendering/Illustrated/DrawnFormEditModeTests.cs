using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tests.EditMode.Rendering.Illustrated
{
    [Category("Ships")]
    public sealed class DrawnFormEditModeTests
    {
        private GameObject root;
        private Renderer subject;
        private Camera camera;
        private Light key;
        private Texture2D image;
        private RenderTexture target;
        private RenderTexture priorTarget;
        private RenderPipelineAsset priorPipeline;
        private Light priorSun;
        private bool priorAsync;

        [SetUp]
        public void SetUp()
        {
            priorPipeline = QualitySettings.renderPipeline;
            priorTarget = RenderTexture.active;
            priorSun = RenderSettings.sun;
            priorAsync = ShaderUtil.allowAsyncCompilation;
            QualitySettings.renderPipeline = AssetDatabase.LoadAssetAtPath<RenderPipelineAsset>(
                "Assets/Settings/Rendering/URP-HighFidelity.asset");
            ShaderUtil.allowAsyncCompilation = false;
            root = new GameObject("Drawn form test");
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.transform.SetParent(root.transform, false);
            quad.layer = 31;
            subject = quad.GetComponent<Renderer>();
            target = new RenderTexture(64, 64, 24);
            image = new Texture2D(64, 64, TextureFormat.RGB24, false);
            camera = new GameObject("Camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.localPosition = Vector3.back * 2;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.gray;
            camera.orthographic = true;
            camera.orthographicSize = 1;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.targetTexture = target;
            key = new GameObject("Key", typeof(Light)).GetComponent<Light>();
            key.transform.SetParent(root.transform, false);
            key.type = LightType.Directional;
            key.cullingMask = 1 << 31;
            RenderSettings.sun = key;
        }

        [TearDown]
        public void TearDown()
        {
            QualitySettings.renderPipeline = priorPipeline;
            RenderTexture.active = priorTarget;
            RenderSettings.sun = priorSun;
            ShaderUtil.allowAsyncCompilation = priorAsync;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }

        [TestCase("Paint"), TestCase("Canopy"), TestCase("Form"), Category("RequiresGraphics")]
        public void Hit_FlashesTheSurfaceAndRestoresIt_AndSpentDebrisDisappears(string family)
        {
            var material = new Material(Shader.Find("Astronomical/Drawn/" + family));
            try
            {
                subject.sharedMaterial = material;
                const int center = 32 * 64 + 32;
                var baseline = Read();
                var block = new MaterialPropertyBlock();
                block.SetColor("_BaseColor", Color.red);
                block.SetFloat("_DamageFlash", 1);
                subject.SetPropertyBlock(block);
                var flash = Read()[center];
                Assert.That(flash.r - flash.g, Is.GreaterThan(baseline[center].r - baseline[center].g + 50),
                    "A hit must turn the surface toward the flash colour.");
                block.SetColor("_BaseColor", Color.white);
                block.SetFloat("_DamageFlash", 0);
                subject.SetPropertyBlock(block);
                AssertSamePixels(baseline, Read(), "The surface must return to its own colours.");
                block.SetFloat("_DebrisVisibility", 0);
                subject.SetPropertyBlock(block);
                var spent = Read();
                subject.enabled = false;
                AssertSamePixels(Read(), spent, "Spent debris must leave only the background.");
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }

        [TestCase("Paint"), TestCase("Canopy"), TestCase("Form"), Category("RequiresGraphics")]
        public void LocaleTint_LerpsFromTheMaterialShadowToTheAuthoredTint(string family)
        {
            int tint = Shader.PropertyToID("_DrawnLocaleShadowTint");
            int strength = Shader.PropertyToID("_DrawnLocaleShadowStrength");
            var priorTint = Shader.GetGlobalVector(tint);
            float priorStrength = Shader.GetGlobalFloat(strength);
            var materialShadow = new Color(.2f, .6f, .9f);
            var authored = new Color(.9f, .3f, .1f);
            var material = new Material(Shader.Find("Astronomical/Drawn/" + family));
            try
            {
                subject.sharedMaterial = material;
                key.transform.rotation = Quaternion.Euler(0, 100, 0);
                if (family == "Canopy") material.SetColor("_GlassColor", Color.white);
                Shader.SetGlobalFloat(strength, 0);
                Shader.SetGlobalVector(tint, Vector4.zero);
                material.SetColor("_ShadowColor", authored);
                var authoredShadow = Read();
                material.SetColor("_ShadowColor", materialShadow);
                var original = Read();
                Assert.That(original[32 * 64 + 32].r, Is.LessThan(authoredShadow[32 * 64 + 32].r - 20),
                    "test premise: the material and authored shadows render apart");

                Shader.SetGlobalVector(tint, authored.linear);
                CollectionAssert.AreEqual(original, Read(), "Strength 0 keeps the material's own shadow.");
                Shader.SetGlobalFloat(strength, 1);
                AssertSamePixels(authoredShadow, Read(), "Strength 1 replaces the material shadow with the tint.");
            }
            finally
            {
                Shader.SetGlobalVector(tint, priorTint);
                Shader.SetGlobalFloat(strength, priorStrength);
                Object.DestroyImmediate(material);
            }
        }

        [TestCase("Paint"), TestCase("Canopy"), TestCase("Form"), Category("RequiresGraphics")]
        public void BackgroundVeil_AppliesAtFlyOverDepth_AndLeavesGamePlaneUntouched(string family)
        {
            int veilColor = Shader.PropertyToID("_DrawnBackgroundVeilColor");
            int strength = Shader.PropertyToID("_DrawnBackgroundVeilStrength");
            var priorVeil = Shader.GetGlobalVector(veilColor);
            float priorStrength = Shader.GetGlobalFloat(strength);
            bool priorFog = RenderSettings.fog;
            var material = new Material(Shader.Find("Astronomical/Drawn/" + family));
            try
            {
                RenderSettings.fog = false;
                subject.sharedMaterial = material;
                subject.transform.position = Vector3.zero;
                var gameVeil = new Color(0.9f, 0.2f, 0.8f);
                Shader.SetGlobalFloat(strength, 0);
                var gamePlaneOff = Read();
                Shader.SetGlobalVector(veilColor, gameVeil.linear);
                Shader.SetGlobalFloat(strength, 1);
                CollectionAssert.AreEqual(gamePlaneOff, Read(), "Strength 1 must not veil Z = 0 geometry.");

                subject.transform.position = new Vector3(0, 0, 6f);
                var veil = new Color(0.9f, 0.1f, 0.8f);
                Shader.SetGlobalVector(veilColor, veil.linear);
                Shader.SetGlobalFloat(strength, 0);
                var flyOverOff = Read();
                Shader.SetGlobalFloat(strength, 1);
                var flyOverOn = Read();
                int center = 32 * 64 + 32;
                Color32 expected = veil;
                Assert.That(flyOverOn[center].r, Is.EqualTo(expected.r).Within(2), "Fly-over depth takes the veil.");
                Assert.That(flyOverOn[center].g, Is.EqualTo(expected.g).Within(2), "Fly-over depth takes the veil.");
                Assert.That(flyOverOn[center].b, Is.EqualTo(expected.b).Within(2), "Fly-over depth takes the veil.");
                Assert.That(Mathf.Abs(flyOverOn[center].r - flyOverOff[center].r) > 20
                    || Mathf.Abs(flyOverOn[center].g - flyOverOff[center].g) > 20, Is.True,
                    "test premise: the veil and the un-veiled fly-over render apart");
            }
            finally
            {
                subject.transform.position = Vector3.zero;
                RenderSettings.fog = priorFog;
                Shader.SetGlobalVector(veilColor, priorVeil);
                Shader.SetGlobalFloat(strength, priorStrength);
                Object.DestroyImmediate(material);
            }
        }

        // One step of slack absorbs half-precision rounding.
        private static void AssertSamePixels(Color32[] expected, Color32[] actual, string message)
        {
            for (var i = 0; i < expected.Length; i++)
            {
                Assert.That(actual[i].r, Is.EqualTo(expected[i].r).Within(1), $"{message} Pixel {i} red.");
                Assert.That(actual[i].g, Is.EqualTo(expected[i].g).Within(1), $"{message} Pixel {i} green.");
                Assert.That(actual[i].b, Is.EqualTo(expected[i].b).Within(1), $"{message} Pixel {i} blue.");
            }
        }

        private Color32[] Read()
        {
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 64, 64), 0, 0);
            image.Apply();
            return image.GetPixels32();
        }
    }
}
