#if UNITY_EDITOR
using System.Collections.Generic;
using System.Linq;
using Asteroids.Spawning;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Rendering
{
    [Category("Camera")]
    public sealed class DrawnContourEditModeTests
    {
        private const int Size = 768;
        private const int Layer = 31;

        private readonly List<Object> resources = new();
        private RenderTexture priorTarget;
        private bool priorAsync;

        [SetUp]
        public void SetUp()
        {
            priorTarget = RenderTexture.active;
            priorAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
        }

        [TearDown]
        public void TearDown()
        {
            RenderTexture.active = priorTarget;
            ShaderUtil.allowAsyncCompilation = priorAsync;
            foreach (var resource in resources)
                Object.DestroyImmediate(resource);
            resources.Clear();
        }

        [TestCase("Paint", 0.3403712f, 0.5011027f, 0.1985515f, -0.7704679f, false)]
        [TestCase("Paint", 0.05013389f, 0.07380714f, 0.02924529f, -0.9955822f, false)]
        [TestCase("Paint", -0.2176847f, -0.3204816f, -0.1269832f, -0.9131157f, false)]
        [TestCase("Form", 0.3403712f, 0.5011027f, 0.1985515f, -0.7704679f, false)]
        [TestCase("Paint", 0.3403712f, 0.5011027f, 0.1985515f, -0.7704679f, true)]
        [Category("RequiresGraphics")]
        public void AsteroidContour_RingsTheSurface_AndLeavesItsInteriorClear(
            string shader, float x, float y, float z, float w, bool overScenery)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<AsteroidSpawnSettings>(
                "Assets/Settings/Asteroids/SpawnSettings.asset").meshInfos[0].mesh;
            var rotation = new Quaternion(x, y, z, w);
            var surface = Draw("Surface", mesh, shader == "Paint" ? GlowingPaint(Color.white) : NewMaterial(shader), rotation);
            var ink = NewMaterial("Contour");
            ink.SetColor("_ContourColor", Color.black);
            ink.SetFloat("_ContourMinimum", 1);
            ink.SetFloat("_ContourPixels", 3.2f);
            var outline = Draw("Contour", mesh, ink, rotation);
            if (overScenery)
            {
                var scenery = GlowingPaint(Color.gray);
                scenery.SetColor("_BaseColor", Color.black);
                scenery.SetFloat("_SpecularStrength", 0);
                scenery.SetFloat("_ContourMaskWrite", 0);
                var backdrop = Draw("Scenery", Resources.GetBuiltinResource<Mesh>("Quad.fbx"), scenery,
                    Quaternion.Euler(0, 180, 0));
                backdrop.transform.position = Vector3.back * 6;
                backdrop.transform.localScale = Vector3.one * 40;
            }

            outline.SetActive(false);
            surface.SetActive(false);
            var read = Viewer();
            var empty = read();
            surface.SetActive(true);
            var filled = read();
            outline.SetActive(true);
            var contoured = read();

            var surfacePixels = Enumerable.Range(0, Size * Size).Select(i => !filled[i].Equals(empty[i])).ToArray();
            var inkPixels = Enumerable.Range(0, Size * Size).Where(i => !contoured[i].Equals(filled[i])).ToArray();
            Assert.That(surfacePixels.Count(drawn => drawn), Is.GreaterThan(10000), "The surface must render.");
            Assert.That(inkPixels.Length, Is.GreaterThan(200), "The contour must remain visible.");
            Assert.That(inkPixels.Where(i => IsInterior(surfacePixels, i)), Is.Empty,
                "The contour must not paint fragmented marks inside the surface.");
        }

        private static bool IsInterior(bool[] surfacePixels, int pixel)
        {
            const int margin = 8;
            int row = pixel / Size, column = pixel % Size;
            if (row < margin || row >= Size - margin || column < margin || column >= Size - margin) return false;
            for (var y = row - margin; y <= row + margin; y++)
            for (var x = column - margin; x <= column + margin; x++)
                if (!surfacePixels[y * Size + x]) return false;
            return true;
        }

        private GameObject Draw(string name, Mesh mesh, Material material, Quaternion rotation)
        {
            var subject = Keep(new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)));
            subject.layer = Layer;
            subject.transform.rotation = rotation;
            subject.GetComponent<MeshFilter>().sharedMesh = mesh;
            subject.GetComponent<MeshRenderer>().sharedMaterial = material;
            return subject;
        }

        private Material GlowingPaint(Color color)
        {
            var material = NewMaterial("Paint");
            material.SetTexture("_EmissionMap", Texture2D.whiteTexture);
            material.SetColor("_EmissionColor", color);
            material.SetFloat("_EmissionStrength", 1);
            return material;
        }

        private Material NewMaterial(string shader) => Keep(new Material(Shader.Find("Astronomical/Drawn/" + shader)));

        private System.Func<Color32[]> Viewer()
        {
            var camera = Keep(new GameObject("Contour camera", typeof(Camera))).GetComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, 6);
            camera.transform.LookAt(Vector3.zero);
            camera.cullingMask = 1 << Layer;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.magenta;
            camera.allowHDR = false;
            camera.allowMSAA = false;
            var key = Keep(new GameObject("Key", typeof(Light))).GetComponent<Light>();
            key.type = LightType.Directional;
            key.cullingMask = 1 << Layer;
            key.transform.rotation = camera.transform.rotation;
            var target = Keep(new RenderTexture(Size, Size, 24));
            camera.targetTexture = target;
            var image = Keep(new Texture2D(Size, Size, TextureFormat.RGB24, false));
            return () =>
            {
                camera.Render();
                RenderTexture.active = target;
                image.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
                image.Apply();
                return image.GetPixels32();
            };
        }

        private T Keep<T>(T resource) where T : Object
        {
            resources.Add(resource);
            return resource;
        }
    }
}
#endif
