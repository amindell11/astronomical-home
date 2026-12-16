using System.Linq;
using NUnit.Framework;
using Substrate.Services.Locales;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tests.EditMode.Rendering.Locales
{
    [Category("Sectors")]
    public sealed class LocaleSkyRenderTests
    {
        private const int Width = 384;
        private const int Height = 216;
        private const float Visible = .00005f;

        private Material material;
        private Mesh mesh;
        private Texture2D planet;
        private Texture2D readback;
        private RenderTexture target;
        private RenderTexture previousTarget;
        private Vector4 previousCamera;
        private Vector4 previousTime;
        private CommandBuffer commands;
        private GameObject cloudBank;
        private MaterialPropertyBlock tileProperties;

        [SetUp]
        public void SetUp()
        {
            previousTarget = RenderTexture.active;
            previousCamera = Shader.GetGlobalVector("_WorldSpaceCameraPos");
            previousTime = Shader.GetGlobalVector("_Time");
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Visuals/Locales/Sky/Planets/Planet.shader");
            material = new Material(shader);
            material.SetVector("_PlanetCenter", new Vector4(0, 0, 100000, 0));
            material.SetFloat("_PlanetRadius", 18000);
            material.SetVector("_LightDirection", new Vector4(0, 0, -1, 0));
            material.SetFloat("_AxialTilt", 0);
            planet = new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true);
            planet.SetPixel(0, 0, new Color(.4f, .2f, .1f, 0));
            planet.Apply();
            material.SetTexture("_MainTex", planet);
            mesh = new Mesh
            {
                vertices = new[] { new Vector3(-1, -1), new Vector3(-1, 3), new Vector3(3, -1) },
                triangles = new[] { 0, 1, 2 }
            };
            target = new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGBFloat, RenderTextureReadWrite.Linear);
            target.Create();
            readback = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
            commands = new CommandBuffer();
        }

        [TearDown]
        public void TearDown()
        {
            RenderTexture.active = previousTarget;
            Shader.SetGlobalVector("_WorldSpaceCameraPos", previousCamera);
            Shader.SetGlobalVector("_Time", previousTime);
            commands?.Release();
            if (cloudBank) Object.DestroyImmediate(cloudBank);
            tileProperties = null;
            if (target) target.Release();
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(readback);
            Object.DestroyImmediate(planet);
            Object.DestroyImmediate(mesh);
            Object.DestroyImmediate(material);
        }

        [TestCaseSource(typeof(LocaleSkyWiringEditModeTests), nameof(LocaleSkyWiringEditModeTests.LocalePrefabPaths))]
        [Category("RequiresGraphics")]
        public void EveryLocaleLayer_DrawsAndSlidesAndMovesAtItsOwnSpeed(string path)
        {
            foreach (var layer in Layers(path))
            {
                Use(layer);
                var view = FirstDrawnView();
                if (layer.shader.name == "Locales/Flat Background") continue;
                var still = Render(Color.clear, view);
                Assert.That(Difference(still, Render(Color.clear, view + 1000)), Is.GreaterThan(Visible),
                    $"{layer.name} is stuck to the camera.");

                var speed = IsPlanet(layer) ? "_RotationSpeed" : "_NebulaSpeed";
                if (!layer.HasProperty(speed)) continue;
                var moves = layer.GetFloat(speed) > 0;
                Assert.That(Difference(still, Render(Color.clear, view, time: 300)) > Visible, Is.EqualTo(moves),
                    $"{layer.name} must move exactly when it has a speed.");
            }
        }

        [TestCaseSource(typeof(LocaleSkyWiringEditModeTests), nameof(LocaleSkyWiringEditModeTests.LocalePrefabPaths))]
        [Category("RequiresGraphics")]
        public void CloudBanks_HideStarsBehindThem_AndLeaveGaps(string path)
        {
            foreach (var bank in Layers(path).Where(IsCloudBank))
            {
                Use(bank);
                var starlight = Render(Color.white).Zip(Render(Color.black), (lit, dark) => lit.r - dark.r).ToArray();
                Assert.That(starlight.Min(), Is.LessThan(1 - bank.GetFloat("_CloudOpacity") / 2), $"{bank.name} hides no stars.");
                Assert.That(starlight.Max(), Is.GreaterThan(.95f), $"{bank.name} covers the whole sky.");
            }
        }

        // Speed changes the zoom all flight long, so a layer that answers it breathes.
        [TestCaseSource(typeof(LocaleSkyWiringEditModeTests), nameof(LocaleSkyWiringEditModeTests.LocalePrefabPaths))]
        [Category("RequiresGraphics")]
        public void SpeedZoom_LeavesEveryLocaleLayerAlone(string path)
        {
            foreach (var layer in Layers(path))
            {
                Use(layer);
                var view = FirstDrawnView();
                foreach (var time in new[] { 0f, 30f })
                {
                    var still = Render(Color.clear, view, time: time);
                    var tolerance = still.Max(Peak) * .01f;
                    foreach (var halfHeight in new[] { 3.5f, 28f })
                        Assert.That(Difference(still, Render(Color.clear, view, halfHeight, time)),
                            Is.LessThanOrEqualTo(tolerance), $"{layer.name} at half height {halfHeight}");
                }
            }
        }

        [Test, Category("RequiresGraphics")]
        public void CloudBankTile_WrapsWithoutASeam()
        {
            Object.DestroyImmediate(material);
            material = new Material(AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Visuals/Locales/Sky/NebulaMaterial.mat"));
            material.SetFloat("_CloudOpacity", 0.95f);
            material.SetFloat("_CloudCoverage", 0.55f);
            material.SetFloat("_NebulaScale", 0.25f);
            material.SetFloat("_NebulaStrength", 0.6f);
            material.SetFloat("_CloudGlow", 1.5f);
            BakeTile();
            var tile = (RenderTexture)tileProperties.GetTexture("_CloudBankTile");
            var last = tile.width - 2;
            foreach (var columns in new[] { true, false })
            {
                var low = ReadStrip(tile, 0, columns);
                var high = ReadStrip(tile, last, columns);
                var seam = 0f;
                var step = 0f;
                for (var i = 0; i < tile.width; i++)
                {
                    seam = Mathf.Max(seam, Step(high[i * 2 + 1], low[i * 2]));
                    step = Mathf.Max(step, Mathf.Max(Step(low[i * 2], low[i * 2 + 1]), Step(high[i * 2], high[i * 2 + 1])));
                }
                Assert.Greater(step, 0.001f, "The tile must hold clouds.");
                Assert.Less(seam, step * 2, columns ? "Left and right edges must meet." : "Top and bottom edges must meet.");
            }
        }

        [Test, Category("RequiresGraphics")]
        public void SphereBlocksStarlightIndependentlyOfSurfaceAlphaWhileItsRimTransmits()
        {
            var dark = Render(Color.black);
            var lit = Render(Color.white);
            var center = Height / 2 * Width + Width / 2;
            Assert.That(dark[center].r, Is.EqualTo(.4f).Within(.001f));
            Assert.That(lit[center].r - dark[center].r, Is.LessThan(.0001f),
                "Surface-map alpha must not let stars shine through solid geometry.");
            Assert.That(lit[0].r - dark[0].r, Is.EqualTo(1).Within(.0001f));
            Assert.That(lit.Where((color, i) => color.r - dark[i].r > .1f && color.r - dark[i].r < .9f).Count(),
                Is.GreaterThan(20), "The atmospheric rim must retain partial transmission.");
        }

        [Test, Category("RequiresGraphics")]
        public void PlanetIsRoundAndKeepsItsApparentSizeThroughZoom()
        {
            var baseline = Render(Color.black);
            Assert.That(Difference(baseline, Render(Color.black, halfHeight: 3.5f)), Is.LessThan(.0001f));
            Assert.That(Difference(baseline, Render(Color.black, halfHeight: 28)), Is.LessThan(.0001f));
            var horizontal = Enumerable.Range(0, Width).Count(x => baseline[Height / 2 * Width + x].r > .01f);
            var vertical = Enumerable.Range(0, Height).Count(y => baseline[y * Width + Width / 2].r > .01f);
            Assert.That(horizontal, Is.GreaterThan(50), "A blank render cannot establish scale.");
            Assert.That(horizontal, Is.EqualTo(vertical).Within(2), "A widescreen camera must not stretch the disc.");
        }

        [Test, Category("RequiresGraphics")]
        public void LocaleOffsetCarriesItsPlanetButTurningTheCameraDoesNot()
        {
            var baseline = Render(Color.black);
            Assert.That(Difference(baseline, Render(Color.black, cameraX: 20000, localeX: 20000)), Is.Zero,
                "A session offset must carry the distant anchor with its locale.");
            Assert.That(Render(Color.black, cameraYaw: 90).Max(c => c.maxColorComponent), Is.Zero,
                "Looking away from a fixed sphere must remove it from view.");
        }

        [TestCaseSource(nameof(LocalesWithAPlanet)), Category("RequiresGraphics")]
        public void OrdinaryTravel_SlidesThePlanetMoreThanTheSkyBehindItAndLessThanTheCloseClouds(string path)
        {
            var layers = Layers(path);
            Use(layers.Single(IsPlanet));
            var planetTravel = LeftLimb(Render(Color.clear, cameraZ: -100)) -
                               LeftLimb(Render(Color.clear, cameraX: 120, cameraZ: -100));
            Assert.That(planetTravel, Is.Positive, "Ordinary flight must visibly move the planet.");
            Assert.That(Render(Color.clear, cameraX: -500000).Max(Peak), Is.Zero,
                "Leaving the one planet behind must not repeat or smear it.");

            foreach (var layer in layers.Where(layer => !IsPlanet(layer) && layer.shader.name != "Locales/Flat Background"))
            {
                Use(layer);
                var view = FirstDrawnView();
                var travel = FeatureTravel(Render(Color.black, view), Render(Color.black, view + 120));
                if (layer.HasProperty("_ZTest") && layer.GetFloat("_ZTest") == (float)CompareFunction.Always)
                    Assert.That(travel, Is.GreaterThan(planetTravel), $"{layer.name} must pass ahead of the planet.");
                else
                    Assert.That(travel, Is.LessThan(planetTravel), $"{layer.name} must remain behind the planet.");
            }
        }

        private static string[] LocalesWithAPlanet() =>
            LocaleSkyWiringEditModeTests.LocalePrefabPaths().Where(path => Layers(path).Any(IsPlanet)).ToArray();

        private static Material[] Layers(string path) =>
            AssetDatabase.LoadAssetAtPath<LocaleSky>(path).GetComponentsInChildren<Renderer>(true)
                .Select(layer => layer.sharedMaterial).ToArray();

        private static bool IsPlanet(Material layer) => layer.shader.name == "Locales/Planet";

        private static bool IsCloudBank(Material layer) =>
            layer.HasProperty("_CloudOpacity") && layer.GetFloat("_CloudOpacity") > 0;

        private void Use(Material layer)
        {
            Object.DestroyImmediate(material);
            material = new Material(layer);
            tileProperties = null;
            if (IsCloudBank(material)) BakeTile();
        }

        private void BakeTile()
        {
            if (cloudBank) Object.DestroyImmediate(cloudBank);
            cloudBank = new GameObject("CloudBank", typeof(MeshRenderer));
            var renderer = cloudBank.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            cloudBank.AddComponent<CloudBankTile>();
            tileProperties = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(tileProperties);
        }

        // Close wisps are sparse, so many views hold none.
        private float FirstDrawnView()
        {
            for (var cameraX = 0; cameraX < 40000; cameraX += 1000)
                if (Render(Color.clear, cameraX).Count(color => Peak(color) > Visible) > 200)
                    return cameraX;
            Assert.Fail($"{material.name} draws nothing.");
            return 0;
        }

        private static int LeftLimb(Color[] view) =>
            Enumerable.Range(0, Width).First(x => view[Height / 2 * Width + x].a > .95f);

        private static int FeatureTravel(Color[] before, Color[] after)
        {
            var bestError = float.PositiveInfinity;
            var travel = 0;
            for (var shift = 0; shift <= 24; shift++)
            {
                var error = 0f;
                for (var y = 12; y < Height - 12; y += 2)
                for (var x = 24; x < Width - 24; x += 2)
                {
                    var difference = before[y * Width + x] - after[y * Width + x - shift];
                    error += Mathf.Abs(difference.r) + Mathf.Abs(difference.g) + Mathf.Abs(difference.b);
                }
                if (error >= bestError) continue;
                bestError = error;
                travel = shift;
            }
            return travel;
        }

        // Two texel lines at an edge, interleaved per position along it.
        private static Color[] ReadStrip(RenderTexture tile, int start, bool columns)
        {
            var previous = RenderTexture.active;
            RenderTexture.active = tile;
            var width = columns ? 2 : tile.width;
            var height = columns ? tile.height : 2;
            var strip = new Texture2D(width, height, TextureFormat.RGBAFloat, false, true);
            strip.ReadPixels(new Rect(columns ? start : 0, columns ? 0 : start, width, height), 0, 0);
            strip.Apply();
            RenderTexture.active = previous;
            var texels = strip.GetPixels();
            Object.DestroyImmediate(strip);
            if (columns) return texels;
            var interleaved = new Color[texels.Length];
            for (var i = 0; i < tile.width; i++)
            {
                interleaved[i * 2] = texels[i];
                interleaved[i * 2 + 1] = texels[tile.width + i];
            }
            return interleaved;
        }

        private static float Step(Color a, Color b) =>
            Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b), Mathf.Abs(a.a - b.a));

        private Color[] Render(Color background, float cameraX = 0, float halfHeight = 7, float time = 0,
            float localeX = 0, float cameraYaw = 0, float cameraZ = -10)
        {
            var cameraPosition = new Vector3(cameraX, 0, cameraZ);
            var halfWidth = halfHeight * Width / Height;
            commands.Clear();
            commands.SetRenderTarget(target);
            commands.ClearRenderTarget(true, true, background);
            commands.SetViewProjectionMatrices(
                Matrix4x4.Scale(new Vector3(1, 1, -1)) * Matrix4x4.TRS(cameraPosition,
                    Quaternion.Euler(0, cameraYaw, 0), Vector3.one).inverse,
                GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(-halfWidth, halfWidth, -halfHeight, halfHeight, .1f, 100), true));
            commands.SetGlobalVector("_WorldSpaceCameraPos", cameraPosition);
            commands.SetGlobalVector("_Time", new Vector4(time / 20, time, time * 2, time * 3));
            commands.DrawMesh(mesh, Matrix4x4.Translate(new Vector3(localeX, 0, 0)), material, 0, 0, tileProperties);
            Graphics.ExecuteCommandBuffer(commands);
            RenderTexture.active = target;
            readback.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
            readback.Apply();
            Assert.IsFalse(ShaderUtil.ShaderHasError(material.shader));
            return readback.GetPixels();
        }

        private static float Peak(Color color) => Mathf.Max(color.maxColorComponent, color.a);

        private static float Difference(Color[] first, Color[] second) =>
            first.Zip(second, (a, b) => Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b))).Max();
    }
}
