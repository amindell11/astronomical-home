#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Substrate;
using Substrate.Services.Locales;
using Tests.PlayMode.Common.Locales;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation
{
    [Category("Sectors")]
    public sealed class LocaleSkyPlayModeTests
    {
        private const string SkyTrianglePath = "Assets/Visuals/Locales/Sky/SkyTriangle.asset";

        private readonly List<GameObject> roots = new();
        private GameObject cameraRoot;
        private Texture2D texture;
        private Material material;
        private RenderTexture target;
        private LightingSnapshot bootLighting;

        [SetUp]
        public void SetUp()
        {
            Assert.That(LayerIds.Sky, Is.GreaterThanOrEqualTo(0), "test premise: the Sky layer exists");
            bootLighting = LightingSnapshot.Capture();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var root in roots) Object.Destroy(root);
            roots.Clear();
            if (cameraRoot) Object.Destroy(cameraRoot);
            if (material) Object.Destroy(material);
            if (texture) Object.Destroy(texture);
            if (target) { target.Release(); Object.Destroy(target); }
            bootLighting.Restore();
        }

        [UnityTest]
        public IEnumerator SetVisible_EnablesOnlyTheShownLocalesLayers()
        {
            var a = BuildLocale(null, out var aLayer);
            var b = BuildLocale(null, out var bLayer);
            Wake(a, b);
            a.SetVisible(true);
            b.SetVisible(false);
            yield return null;
            Assert.IsTrue(aLayer.enabled, "the shown locale's sky layers draw");
            Assert.IsFalse(bLayer.enabled, "a loaded locale that is not shown keeps its sky layers off");

            a.SetVisible(false);
            b.SetVisible(true);
            yield return null;
            Assert.IsFalse(aLayer.enabled, "the previously shown locale's sky layers turn off");
            Assert.IsTrue(bLayer.enabled, "the newly shown locale's sky layers turn on");
        }

        [UnityTest]
        public IEnumerator SetVisible_EnablesOnlyTheShownLocalesVolumeAndLight()
        {
            var a = BuildLocale(null, out _);
            var b = BuildLocale(null, out _);
            var aVolume = AddFollower<Volume>(a);
            var bVolume = AddFollower<Volume>(b);
            var aLight = AddFollower<Light>(a);
            var bLight = AddFollower<Light>(b);
            Wake(a, b);
            a.SetVisible(true);
            b.SetVisible(false);
            yield return null;
            Assert.IsTrue(aVolume.enabled && aLight.enabled, "the shown locale grades and lights the world");
            Assert.IsFalse(bVolume.enabled || bLight.enabled, "a preloaded locale's volume and light stay off");

            a.SetVisible(false);
            b.SetVisible(true);
            yield return null;
            Assert.IsFalse(aVolume.enabled || aLight.enabled, "the previously shown locale stops grading and lighting");
            Assert.IsTrue(bVolume.enabled && bLight.enabled, "the newly shown locale grades and lights the world");
        }

        [UnityTest, Category("RequiresGraphics")]
        public IEnumerator BackdropRender_UsesEachImagesOwnVolumeAndLighting_ThenRestoresTheShownLocale()
        {
            var a = BuildLocale(null, out _, new Color(0.3f, 0.1f, 0.1f));
            var b = BuildLocale(null, out _, new Color(0.1f, 0.3f, 0.1f));
            var aVolume = AddFollower<Volume>(a);
            var bVolume = AddFollower<Volume>(b);
            Wake(a, b);
            a.SetVisible(true);
            a.ApplyLighting();
            b.SetVisible(false);
            cameraRoot = new GameObject("Backdrop camera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
            target = new RenderTexture(16, 16, 24);
            target.Create();
            var pairRoot = new GameObject("Locale backdrop pair");
            pairRoot.transform.SetParent(cameraRoot.transform);
            var pair = pairRoot.AddComponent<LocaleBackdropPair>();
            pair.Initialize(a, b, () => { });
            var rendered = new List<string>();
            void Record(ScriptableRenderContext _, Camera current)
            {
                if (current == camera)
                    rendered.Add($"first {aVolume.enabled}, second {bVolume.enabled}, ambient {RenderSettings.ambientLight}");
            }
            var arrival = RenderTexture.GetTemporary(target.descriptor);
            RenderPipelineManager.beginCameraRendering += Record;
            try { pair.Render(camera, target, arrival); }
            finally
            {
                RenderPipelineManager.beginCameraRendering -= Record;
                RenderTexture.ReleaseTemporary(arrival);
            }
            Assert.That(rendered, Is.EqualTo(new[]
            {
                $"first True, second False, ambient {new Color(0.3f, 0.1f, 0.1f)}",
                $"first False, second True, ambient {new Color(0.1f, 0.3f, 0.1f)}"
            }), "each travel image renders under its own locale's volume and lighting");
            Assert.IsTrue(aVolume.enabled && !bVolume.enabled, "the shown locale alone grades the world after the backdrop renders");
            Assert.AreEqual(new Color(0.3f, 0.1f, 0.1f), RenderSettings.ambientLight, "the shown locale's lighting returns");
            yield return null;
        }

        [UnityTest, Category("RequiresGraphics")]
        public IEnumerator FlightCameraFarFromOrigin_DrawsSkyInBothSharedLocaleTravelImages()
        {
            texture = new Texture2D(4, 4, TextureFormat.RGBAHalf, false, true);
            var colors = new Color[16];
            for (var i = 0; i < colors.Length; i++) colors[i] = new Color(2, 0.25f, 0.125f, 1);
            texture.SetPixels(colors);
            texture.Apply();
            material = new Material(Shader.Find("Locales/Flat Background")) { mainTexture = texture };
            var sky = BuildLocale(material, out _);
            Wake(sky);
            sky.SetVisible(true);

            cameraRoot = new GameObject("Flight camera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 7;
            camera.cullingMask = 1 << LayerIds.Sky;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = true;
            target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGBHalf);
            target.Create();
            camera.targetTexture = target;

            foreach (var position in new[] { new Vector3(800000, -800000, -10), new Vector3(-800000, 800000, -10) })
            {
                cameraRoot.transform.position = position;
                yield return null;
                yield return null;
                Assert.That(ReadCenter().r, Is.GreaterThan(1.5f), $"the sky layer must still draw with the camera at {position}");
            }

            var pairRoot = new GameObject("Shared locale backdrop");
            pairRoot.transform.SetParent(cameraRoot.transform);
            var pair = pairRoot.AddComponent<LocaleBackdropPair>();
            pair.Initialize(sky, sky, () => { });
            var arrival = RenderTexture.GetTemporary(target.descriptor);
            try
            {
                pair.Render(camera, target, arrival);
                Assert.That(ReadCenter().r, Is.GreaterThan(1.5f), "Shared departure still renders its sky.");
                Graphics.Blit(arrival, target);
                Assert.That(ReadCenter().r, Is.GreaterThan(1.5f), "Shared arrival renders the same sky.");
            }
            finally { RenderTexture.ReleaseTemporary(arrival); }
        }

        [UnityTest, Category("RequiresGraphics")]
        public IEnumerator SkySplit_PreservesHdrOcclusionAndDistinctBackdropImages()
        {
            material = new Material(Shader.Find("Locales/Flat Background"));
            material.SetColor("_BaseColor", new Color(2f, 0f, 0f, 1f));
            material.SetFloat("_TextureStrength", 0f);
            var incomingMaterial = new Material(material);
            incomingMaterial.SetColor("_BaseColor", new Color(0f, 2f, 0f, 1f));
            var closeMaterial = new Material(Shader.Find("Custom/Nebula")) { renderQueue = 2990 };
            closeMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);
            closeMaterial.SetFloat("_CloudOpacity", 1f);
            closeMaterial.SetFloat("_CloudBankTileSize", 1f);
            texture = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true);
            texture.SetPixel(0, 0, new Color(0.25f, 0f, 0f, 0.5f));
            texture.Apply();
            closeMaterial.SetTexture("_CloudBankTile", texture);
            var opaqueMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            opaqueMaterial.SetColor("_BaseColor", Color.blue);
            var a = BuildLocale(material, out _);
            var b = BuildLocale(incomingMaterial, out _);
            AddSkyLayer(a, closeMaterial);
            AddSkyLayer(b, closeMaterial);
            Wake(a, b);
            a.SetVisible(true);
            b.SetVisible(false);

            cameraRoot = new GameObject("Sky split camera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 2f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.cullingMask = (1 << LayerIds.Sky) | 1;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = true;
            camera.allowMSAA = true;
            target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGBHalf) { antiAliasing = 4 };
            target.Create();
            camera.targetTexture = target;

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roots.Add(cube);
            cube.transform.position = Vector3.zero;
            cube.GetComponent<MeshRenderer>().sharedMaterial = opaqueMaterial;
            var sceneryCube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roots.Add(sceneryCube);
            sceneryCube.transform.position = new Vector3(1.2f, 0f, 6f);
            sceneryCube.GetComponent<MeshRenderer>().sharedMaterial = opaqueMaterial;
            var pair = cameraRoot.AddComponent<LocaleBackdropPair>();
            pair.Initialize(a, b, () => { });
            var arrival = RenderTexture.GetTemporary(target.descriptor);
            try
            {
                pair.Render(camera, target, arrival);
                var center = ReadCenter();
                Assert.That(center.b, Is.EqualTo(1f).Within(0.02f), "Close nebula is rejected by Z = 0 geometry.");
                Assert.That(center.r, Is.EqualTo(0f).Within(0.02f), "Far sky must not overwrite Z = 0 geometry.");
                var scenery = ReadPixel(target, 51, 32);
                Assert.That(scenery.b, Is.EqualTo(0.5f).Within(0.02f), "Close nebula blends over fly-over scenery once.");
                Assert.That(scenery.r, Is.EqualTo(0.25f).Within(0.02f), "Far sky must not overwrite fly-over scenery.");
                Assert.That(ReadPixel(target, 8, 8).r, Is.EqualTo(new Color(2f, 0f, 0f).linear.r * 0.5f + 0.25f).Within(0.02f), "Departure HDR sky");
                Assert.That(ReadPixel(arrival, 8, 8).g, Is.EqualTo(new Color(0f, 2f, 0f).linear.g * 0.5f).Within(0.02f), "Arrival HDR sky");
                Assert.That(ReadPixel(arrival, 8, 8).r, Is.EqualTo(0.25f).Within(0.02f), "Departure must not draw in arrival.");

                camera.cullingMask = 1;
                camera.Render();
                Assert.That(ReadPixel(target, 8, 8).maxColorComponent, Is.LessThan(0.02f),
                    "A camera that excludes the Sky layer must not draw a sky.");
            }
            finally
            {
                RenderTexture.ReleaseTemporary(arrival);
                Object.Destroy(incomingMaterial);
                Object.Destroy(opaqueMaterial);
                Object.Destroy(closeMaterial);
            }
            yield return null;
        }

        [UnityTest, Category("RequiresGraphics")]
        public IEnumerator SkySplit_RendersSkyInCompatibilityMode()
        {
            var graphSettings = GraphicsSettings.GetRenderPipelineSettings<RenderGraphSettings>();
            Assert.IsNotNull(graphSettings, "URP RenderGraphSettings must exist.");
            var hasGlobal = GraphicsSettings.TryGetCurrentRenderPipelineGlobalSettings(out var globalSettings);
            var wasCompat = graphSettings.enableRenderCompatibilityMode;
            var wasDirty = hasGlobal && EditorUtility.IsDirty(globalSettings);

            material = new Material(Shader.Find("Locales/Flat Background"));
            material.SetColor("_BaseColor", new Color(2f, 0f, 0f, 1f));
            material.SetFloat("_TextureStrength", 0f);
            var closeMaterial = new Material(Shader.Find("Custom/Nebula")) { renderQueue = 2990 };
            closeMaterial.SetFloat("_ZTest", (float)CompareFunction.Always);
            closeMaterial.SetFloat("_CloudOpacity", 1f);
            closeMaterial.SetFloat("_CloudBankTileSize", 1f);
            texture = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true);
            texture.SetPixel(0, 0, new Color(0.25f, 0f, 0f, 0.5f));
            texture.Apply();
            closeMaterial.SetTexture("_CloudBankTile", texture);
            var opaqueMaterial = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            opaqueMaterial.SetColor("_BaseColor", Color.blue);

            var sky = BuildLocale(material, out _);
            AddSkyLayer(sky, closeMaterial);
            Wake(sky);
            sky.SetVisible(true);

            cameraRoot = new GameObject("Compatibility sky camera");
            var camera = cameraRoot.AddComponent<Camera>();
            camera.enabled = false;
            camera.orthographic = true;
            camera.orthographicSize = 2f;
            camera.transform.position = new Vector3(0f, 0f, -10f);
            camera.cullingMask = (1 << LayerIds.Sky) | 1;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = true;
            target = new RenderTexture(64, 64, 24, RenderTextureFormat.ARGBHalf);
            target.Create();
            camera.targetTexture = target;

            var cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            roots.Add(cube);
            cube.GetComponent<MeshRenderer>().sharedMaterial = opaqueMaterial;

            try
            {
                graphSettings.enableRenderCompatibilityMode = true;
                camera.Render();
                var center = ReadCenter();
                Assert.That(center.b, Is.EqualTo(0.5f).Within(0.02f), "Close nebula blends over opaque geometry in compatibility mode.");
                Assert.That(center.r, Is.EqualTo(0.25f).Within(0.02f), "Far sky must not overwrite opaque geometry in compatibility mode.");
                Assert.That(ReadPixel(target, 8, 8).r, Is.EqualTo(new Color(2f, 0f, 0f).linear.r * 0.5f + 0.25f).Within(0.02f),
                    "Compatibility mode must still render the sky layer.");
            }
            finally
            {
                graphSettings.enableRenderCompatibilityMode = wasCompat;
                if (hasGlobal && !wasDirty) EditorUtility.ClearDirty(globalSettings);
                Object.Destroy(opaqueMaterial);
                Object.Destroy(closeMaterial);
            }
            yield return null;
        }

        private static void AddSkyLayer(LocaleSky sky, Material layerMaterial)
        {
            var layer = new GameObject("Close nebula") { layer = LayerIds.Sky };
            layer.transform.SetParent(sky.transform, false);
            layer.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SkyTrianglePath);
            layer.AddComponent<MeshRenderer>().sharedMaterial = layerMaterial;
        }

        private LocaleSky BuildLocale(Material layerMaterial, out MeshRenderer layer, Color ambient = default)
        {
            var root = new GameObject("Locale");
            root.SetActive(false);
            roots.Add(root);
            var layerObject = new GameObject("Layer") { layer = LayerIds.Sky };
            layerObject.transform.SetParent(root.transform, false);
            layerObject.AddComponent<MeshFilter>().sharedMesh = AssetDatabase.LoadAssetAtPath<Mesh>(SkyTrianglePath);
            layer = layerObject.AddComponent<MeshRenderer>();
            layer.sharedMaterial = layerMaterial;
            var sky = root.AddComponent<LocaleSky>();
            var lighting = new SerializedObject(sky);
            lighting.FindProperty("lighting.ambientMode").intValue = (int)AmbientMode.Flat;
            lighting.FindProperty("lighting.ambientSkyColor").colorValue = ambient;
            lighting.ApplyModifiedPropertiesWithoutUndo();
            return sky;
        }

        private static void Wake(params LocaleSky[] skies)
        {
            foreach (var sky in skies) sky.gameObject.SetActive(true);
        }

        // A locale finds its followers once, when it wakes, so they join while it is still inactive.
        private static T AddFollower<T>(LocaleSky sky) where T : Behaviour
        {
            var follower = new GameObject(typeof(T).Name);
            follower.transform.SetParent(sky.transform, false);
            var component = follower.AddComponent<T>();
            var volume = component as Volume;
            if (volume) volume.isGlobal = true;
            return component;
        }

        private Color ReadCenter() => ReadPixel(target, 32, 32);

        private static Color ReadPixel(RenderTexture source, int x, int y)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = source;
            var readback = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            readback.ReadPixels(new Rect(x, y, 1, 1), 0, 0);
            readback.Apply();
            var result = readback.GetPixel(0, 0);
            Object.Destroy(readback);
            RenderTexture.active = previous;
            return result;
        }
    }
}
#endif
