using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tests.EditMode.Rendering.Illustrated
{
    [Category("Ships"), Category("RequiresGraphics")]
    public sealed class DrawnFormEditModeTests
    {
        private GameObject root;
        private Renderer subject;
        private Camera camera;
        private Light key;
        private Material form;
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
            form = new Material(Shader.Find("Astronomical/Drawn/Form"));
            subject.sharedMaterial = form;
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
            Object.DestroyImmediate(form);
        }

        [Test]
        public void Form_CompilesItsFourUrpPassesWithNeutralInputs()
        {
            var shader = form.shader;
            Assert.That(shader.passCount, Is.EqualTo(4));
            foreach (var mode in new[] {"UniversalForwardOnly", "ShadowCaster", "DepthNormalsOnly", "DepthOnly"})
            {
                var pass = mode == "UniversalForwardOnly" ? "DrawnForm" : mode == "DepthNormalsOnly" ? "DepthNormals" : mode;
                var index = form.FindPass(pass);
                Assert.That(index, Is.GreaterThanOrEqualTo(0), pass);
                Assert.That(shader.FindPassTagValue(index, new ShaderTagId("LightMode")).name, Is.EqualTo(mode).IgnoreCase);
                ShaderUtil.CompilePass(form, index, true);
            }
            Assert.That(ShaderUtil.ShaderHasError(shader), Is.False);
            Assert.That(shader.GetPropertyTextureDefaultName(shader.FindPropertyIndex("_BaseMap")), Is.EqualTo("white"));
            Assert.That(shader.GetPropertyTextureDefaultName(shader.FindPropertyIndex("_SurfaceMask")), Is.EqualTo("white"));
            Assert.That(shader.GetPropertyTextureDefaultName(shader.FindPropertyIndex("_BumpMap")), Is.EqualTo("bump"));
            Assert.That(form.GetColor("_BaseColor"), Is.EqualTo(Color.white));
            Assert.That(form.GetFloat("_BumpScale"), Is.EqualTo(1));
            Assert.That(form.GetFloat("_DebrisVisibility"), Is.EqualTo(1));
            foreach (var property in new[] {"_InkFadeRadius", "_SootStrength", "_DamageFlash"})
                Assert.That(form.GetFloat(property), Is.Zero, property);
        }

        [TestCase(false), TestCase(true)]
        public void ShadowCaster_FadesAtTheViewingCamerasPixelRadius(bool orthographic)
        {
            camera.orthographic = orthographic;
            camera.fieldOfView = 55;
            camera.farClipPlane = 10;
            key.shadows = LightShadows.Hard;
            key.shadowBias = .01f;
            key.shadowNormalBias = 0;
            key.transform.rotation = Quaternion.Euler(0, 15, 0);
            subject.transform.localScale = Vector3.one * 2;
            form.SetFloat("_CastShadowStrength", 1);
            var caster = GameObject.CreatePrimitive(PrimitiveType.Cube);
            caster.transform.SetParent(root.transform, false);
            caster.transform.localPosition = Vector3.back * .45f;
            caster.transform.localScale = Vector3.one * .5f;
            caster.layer = 31;
            var renderer = caster.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
            var material = new Material(form);
            try
            {
                renderer.sharedMaterial = material;
                renderer.enabled = false;
                var clear = Read();
                renderer.enabled = true;
                var shadow = Read();
                int sample = -1;
                for (int i = 0; i < shadow.Length; i++)
                {
                    if (clear[i].r - shadow[i].r <= 60) continue;
                    sample = i;
                    break;
                }
                Assert.That(sample, Is.GreaterThanOrEqualTo(0), "The caster must darken the receiver.");
                material.SetFloat("_InkFadeRadius", 1);
                Assert.That(Read()[sample], Is.EqualTo(shadow[sample]), "A large on-screen caster keeps its shadow.");
                float centerX = camera.WorldToScreenPoint(renderer.bounds.center).x;
                float radius = camera.WorldToScreenPoint(renderer.bounds.center + Vector3.right * renderer.bounds.extents.x).x - centerX;
                material.SetFloat("_InkFadeRadius", radius * 4f / 3f);
                var partial = Read();
                float totalShadow = 0;
                float partialShadow = 0;
                for (int i = 0; i < clear.Length; i++)
                {
                    totalShadow += clear[i].r - shadow[i].r;
                    partialShadow += clear[i].r - partial[i].r;
                }
                Assert.That(partialShadow / totalShadow, Is.InRange(.1f, .9f), "The camera target sets the fade scale.");
                material.SetFloat("_InkFadeRadius", 1000);
                Assert.That(Read()[sample].r, Is.EqualTo(clear[sample].r).Within(2), "A faded caster loses its shadow.");
            }
            finally
            {
                Object.DestroyImmediate(material);
            }
        }

        [Test]
        public void ForwardPass_WritesTheBitReadByDrawnContour()
        {
            var overlay = GameObject.CreatePrimitive(PrimitiveType.Quad);
            overlay.transform.SetParent(root.transform, false);
            overlay.layer = 31;
            overlay.transform.localPosition = Vector3.back * .1f;
            overlay.transform.localRotation = Quaternion.Euler(0, 180, 0);
            overlay.transform.localScale = Vector3.one * 1.5f;
            var ink = new Material(Shader.Find("Astronomical/Drawn/Contour"));
            try
            {
                ink.SetColor("_ContourColor", Color.black);
                overlay.GetComponent<Renderer>().sharedMaterial = ink;
                overlay.SetActive(false);
                var baseline = Read();
                Assert.That(baseline[32 * 64 + 32].r, Is.GreaterThan(50));
                overlay.SetActive(true);
                var stencil = Read();
                Assert.That(stencil[32 * 64 + 32], Is.EqualTo(baseline[32 * 64 + 32]));
                Assert.That(stencil[32 * 64 + 12].r, Is.LessThan(5), "The same overlay must draw outside the form.");
            }
            finally
            {
                Object.DestroyImmediate(ink);
            }
        }

        [TestCase(0f, 0f, 1f)]
        [TestCase(.4f, .6f, .65f)]
        public void MatteForm_MatchesPaint(float flash, float soot, float visibility)
        {
            var paint = new Material(Shader.Find("Astronomical/Drawn/Paint"));
            try
            {
                paint.SetColor("_PaperColor", Color.white);
                paint.SetFloat("_SpecularStrength", 0);
                paint.SetFloat("_LineStrength", 0);
                foreach (var strength in new[] {"_SatinStrength", "_SpecularStrength", "_EdgeStrength", "_RimStrength"})
                    form.SetFloat(strength, 0);
                form.SetFloat("_BumpScale", 0);
                foreach (var material in new[] {form, paint})
                {
                    material.SetTexture("_BaseMap", Texture2D.grayTexture);
                    material.SetColor("_BaseColor", new Color(.8f, .6f, .5f));
                    material.SetFloat("_DamageFlash", flash);
                    material.SetFloat("_SootStrength", soot);
                    material.SetFloat("_DebrisVisibility", visibility);
                }
                subject.sharedMaterial = paint;
                var baseline = Read();
                Assert.That(System.Array.Exists(baseline, pixel => !pixel.Equals(baseline[0])), Is.True);
                subject.sharedMaterial = form;
                CollectionAssert.AreEqual(baseline, Read());
            }
            finally
            {
                Object.DestroyImmediate(paint);
            }
        }

        [Test]
        public void Finish_FollowsTheKeyAndRespectsMaskCoverage()
        {
            form.SetColor("_BaseColor", Color.black);
            key.intensity = 1;
            var front = Read()[32 * 64 + 32];
            key.transform.rotation = Quaternion.Euler(0, 75, 0);
            var grazing = Read()[32 * 64 + 32];
            Assert.That(front.b, Is.GreaterThan(grazing.b + 10));
            key.transform.rotation = Quaternion.identity;
            form.SetTexture("_SurfaceMask", Texture2D.blackTexture);
            var matte = Read()[32 * 64 + 32];
            Assert.That(matte.b, Is.LessThan(front.b - 10), "A black mask must remove the finish.");
            form.SetTexture("_SurfaceMask", Texture2D.whiteTexture);
            key.color = Color.black;
            Assert.That(Read()[32 * 64 + 32].b, Is.EqualTo(matte.b).Within(1), "A black key contributes no sheen.");
        }

        [TestCase("Paint"), TestCase("Canopy"), TestCase("Form")]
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

        [TestCase("Paint"), TestCase("Canopy"), TestCase("Form")]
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
