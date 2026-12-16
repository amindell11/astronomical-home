using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tests.EditMode.Rendering.Illustrated
{
    [Category("Ships")]
    public sealed class DrawnCanopyEditModeTests
    {
        private GameObject root;
        private Renderer subject;
        private Camera camera;
        private Light key;
        private Material material;
        private Mesh surfaceMesh;
        private RenderTexture target;
        private Texture2D image;
        private RenderPipelineAsset priorPipeline;
        private RenderTexture priorTarget;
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
            root = new GameObject("Canopy test");
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.transform.SetParent(root.transform, false);
            quad.layer = 31;
            subject = quad.GetComponent<Renderer>();
            target = new RenderTexture(128, 128, 24);
            image = new Texture2D(128, 128, TextureFormat.RGB24, false);
            camera = new GameObject("Canopy camera", typeof(Camera)).GetComponent<Camera>();
            camera.transform.SetParent(root.transform, false);
            camera.transform.position = new Vector3(0, 0, -2);
            camera.orthographic = true;
            camera.orthographicSize = .6f;
            camera.cullingMask = 1 << 31;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            camera.targetTexture = target;
            key = new GameObject("Canopy key", typeof(Light)).GetComponent<Light>();
            key.transform.SetParent(root.transform, false);
            key.type = LightType.Directional;
            key.cullingMask = 1 << 31;
            key.intensity = 1;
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
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(surfaceMesh);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(image);
        }

        // A colour drawing, painted glass and the procedural stripe are the shader's three reflection paths.
        [TestCase("Crimson/Canopy/Canopy.mat", false)]
        [TestCase("Crimson/Canopy/Canopy.mat", true)]
        [TestCase("Nightshade/Canopy/Canopy.mat", false)]
        [TestCase("Vanguard/Materials/Canopy.mat", false)]
        [Category("RequiresGraphics")]
        public void Reflection_MovesAcrossGlassWhenLightTurns(string path, bool underside)
        {
            UseMaterial(path, underside);
            key.transform.rotation = Quaternion.Euler(0, -20, 0);
            float left = LuminanceCentroid(ReadReflection());
            key.transform.rotation = Quaternion.Euler(0, 20, 0);
            float right = LuminanceCentroid(ReadReflection());
            Assert.That(left - right, Is.GreaterThan(.06f), "The drawing must move, not only brighten.");
        }

        [Test, Category("RequiresGraphics")]
        public void Reflection_MovesWithTheSlopeOfTheGlass()
        {
            UseMaterial("Crimson/Canopy/Canopy.mat");
            var filter = subject.GetComponent<MeshFilter>();
            surfaceMesh = Object.Instantiate(filter.sharedMesh);
            filter.sharedMesh = surfaceMesh;
            camera.transform.position = Quaternion.Euler(50, 0, 0) * new Vector3(0, 0, -2);
            camera.transform.LookAt(Vector3.zero);
            key.transform.rotation = camera.transform.rotation;
            surfaceMesh.normals = Enumerable.Repeat(new Vector3(.6f, 0, -.8f), surfaceMesh.vertexCount).ToArray();
            float right = LuminanceCentroid(ReadReflection());
            surfaceMesh.normals = Enumerable.Repeat(new Vector3(-.6f, 0, -.8f), surfaceMesh.vertexCount).ToArray();
            float left = LuminanceCentroid(ReadReflection());
            Assert.That(right - left, Is.GreaterThan(.04f),
                "Equal lighting on opposite slopes must still displace the reflected drawing.");
        }

        [TestCase("Bulwark/Materials/plum-bone/Bulwark Glass.mat", -65)]
        [TestCase("Bulwark/Materials/plum-bone/Bulwark Glass.mat", 65)]
        [TestCase("Crimson/Canopy/Canopy.mat", -60)]
        [TestCase("Crimson/Canopy/Canopy.mat", 60)]
        [Category("RequiresGraphics")]
        public void Reflection_ReachesBothEndsOfTheGlassAtExtremePitch(string path, float pitch)
        {
            UseMaterial(path);
            key.transform.rotation = Quaternion.Euler(pitch, 0, 0);
            var pixels = ReadReflection();
            foreach (int row in new[] { 12, 115 })
                Assert.That(pixels.Skip(row * 128 + 32).Take(64).Max(c => c.grayscale), Is.GreaterThan(.03f),
                    "The moving reflection must not expose the texture's top or bottom cutoff.");
        }

        private void UseMaterial(string path, bool underside = false)
        {
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>("Assets/Visuals/Ships/" + path));
            material.SetVector("_ReflectionBounds", new Vector4(0, 0, 1, 1));
            subject.sharedMaterial = material;
            if (underside)
            {
                var filter = subject.GetComponent<MeshFilter>();
                surfaceMesh = Object.Instantiate(filter.sharedMesh);
                surfaceMesh.normals = surfaceMesh.normals.Select(n => -n).ToArray();
                surfaceMesh.triangles = surfaceMesh.triangles.Reverse().ToArray();
                filter.sharedMesh = surfaceMesh;
                subject.transform.localRotation = Quaternion.Euler(0, 180, 0);
            }
        }

        private Color[] Read()
        {
            camera.Render();
            camera.Render();
            RenderTexture.active = target;
            image.ReadPixels(new Rect(0, 0, 128, 128), 0, 0);
            image.Apply();
            return image.GetPixels();
        }

        private Color[] ReadReflection()
        {
            float strength = material.GetFloat("_DrawnReflectionStrength");
            material.SetFloat("_DrawnReflectionStrength", 0);
            var glass = Read();
            material.SetFloat("_DrawnReflectionStrength", strength);
            var reflected = Read();
            return reflected.Select((color, i) => new Color(Mathf.Max(0, color.r - glass[i].r),
                Mathf.Max(0, color.g - glass[i].g), Mathf.Max(0, color.b - glass[i].b))).ToArray();
        }

        private static float LuminanceCentroid(Color[] pixels)
        {
            float energy = 0, weightedX = 0;
            for (int i = 0; i < pixels.Length; i++)
            {
                float luminance = pixels[i].grayscale;
                energy += luminance;
                weightedX += luminance * (i % 128) / 128;
            }
            Assert.That(energy, Is.GreaterThan(10), "The reflection render must contain visible artwork.");
            return weightedX / energy;
        }
    }
}
