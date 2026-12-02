using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;

namespace Tests.PlayMode.Rendering.Projection.CanopyZeroDistortionScratch
{
    [Category("UI")]
    [Category("RequiresGraphics")]
    public sealed class CanopyZeroDistortionScratchProbe
    {
        private const int Width = 3840;
        private const int Height = 2160;
        private const float FixedClock = 4.75f;
        private const float PartialStrength = 0.334f;
        private const string BaselineShader = "Hidden/UI/CanopyProjectionScratchBaseline";
        private const string CandidateShader = "Hidden/UI/CanopyProjection";

        private readonly List<UnityEngine.Object> owned = new();
        private readonly Color[] upload = new Color[Width * Height];
        private Material baseline;
        private Material candidate;
        private MaterialPropertyBlock properties;

        [SetUp]
        public void SetUp()
        {
            var baselineShader = Shader.Find(BaselineShader);
            var candidateShader = Shader.Find(CandidateShader);
            Assert.That(baselineShader, Is.Not.Null);
            Assert.That(candidateShader, Is.Not.Null);
            baseline = Own(new Material(baselineShader));
            candidate = Own(new Material(candidateShader));
            properties = new MaterialPropertyBlock();
            properties.SetVector("_Resolution", new Vector4(Width, Height, 0f, 0f));
            properties.SetVector("_Screen", new Vector4(Width, Height, Width, Height));
            properties.SetVector("_BlitScaleBias", new Vector4(1f, 1f, 0f, 0f));
            properties.SetFloat("_PersonalityEnabled", 1f);
            properties.SetFloat("_Clock", FixedClock);
            // wear 0 keeps the grain multiply at zero
            properties.SetVector("_Phosphor", Vector4.zero);
            properties.SetVector("_Beam", Vector4.zero);
            properties.SetVector("_Halo", Vector4.zero);
            properties.SetVector("_Bleed", Vector4.zero);
            properties.SetVector("_CoolTint", Vector4.one);
            properties.SetVector("_HaloTexel", Vector4.zero);
            properties.SetFloat("_Decay", 0f);
            properties.SetFloat("_AppearAge", -1f);
            properties.SetFloat("_TransitionAge", -1f);
            properties.SetFloat("_HitAge", -1f);
            properties.SetFloat("_HitSize", 0f);
            properties.SetFloat("_GlitchAge", -1f);
            properties.SetFloat("_GlitchStrength", 0f);

            var scene = Upload(SceneAt, "scene");
            var hudLight = Upload(HudLightAt, "HUD light");
            var hudCoverage = Upload(HudCoverageAt, "HUD coverage");
            Assert.That(Same(scene.GetPixel(3, 5), hudLight.GetPixel(3, 5)), Is.False, "scene and HUD light differ");
            Assert.That(Same(scene.GetPixel(3, 5), hudCoverage.GetPixel(3, 5)), Is.False, "scene and HUD coverage differ");
            properties.SetTexture("_SceneImage", scene);
            properties.SetTexture("_PreviousInk", hudLight);
            properties.SetTexture("_HudInk", hudCoverage);
            properties.SetTexture("_HaloLight", Solid(Color.black));
        }

        [TearDown]
        public void TearDown()
        {
            var active = RenderTexture.active;
            if (active) RenderTexture.active = null;
            for (var i = owned.Count - 1; i >= 0; i--)
                if (owned[i]) UnityEngine.Object.DestroyImmediate(owned[i]);
            owned.Clear();
        }

        [Test]
        public void Composite_AtZeroAndPartialStrength_MatchesBaseline_AndWarpChangesPixels()
        {
            Compare("Canopy composite");
        }

        [Test]
        public void Image_AtZeroAndPartialStrength_MatchesBaseline_AndWarpChangesPixels()
        {
            Compare("Canopy image");
        }

        private void Compare(string passName)
        {
            var pass = candidate.FindPass(passName);
            Assert.That(pass, Is.GreaterThanOrEqualTo(0), passName);
            Assert.That(baseline.FindPass(passName), Is.EqualTo(pass), passName);

            var baselineZero = Draw(baseline, pass, 0f);
            var candidateZero = Draw(candidate, pass, 0f);
            var zeroVaried = AssertIdentical(baselineZero, candidateZero, passName + " strength 0");
            Assert.That(zeroVaried, Is.True, passName + " strength 0 output is nonuniform");
            Release(baselineZero);

            var baselinePartial = Draw(baseline, pass, PartialStrength);
            var candidatePartial = Draw(candidate, pass, PartialStrength);
            AssertIdentical(baselinePartial, candidatePartial, passName + " strength .334");
            Release(baselinePartial);
            Assert.That(Differs(candidateZero, candidatePartial), Is.True,
                passName + " strength .334 changes output");
            Release(candidateZero);
            Release(candidatePartial);
        }

        private RenderTexture Draw(Material material, int pass, float strength)
        {
            properties.SetVector("_Glass", new Vector4(strength, 0f, 0f, 0f));
            var target = Own(new RenderTexture(Width, Height, 0, RenderTextureFormat.ARGBFloat,
                RenderTextureReadWrite.Linear));
            target.Create();
            Assert.That(target.IsCreated(), Is.True);
            using (var commands = new CommandBuffer())
            {
                commands.SetRenderTarget(target);
                commands.DrawProcedural(Matrix4x4.identity, material, pass, MeshTopology.Triangles, 3, 1, properties);
                Graphics.ExecuteCommandBuffer(commands);
            }
            return target;
        }

        private bool AssertIdentical(RenderTexture leftRt, RenderTexture rightRt, string label)
        {
            var left = Read(leftRt);
            var right = Read(rightRt);
            Assert.That(right.Length, Is.EqualTo(left.Length));
            var varied = false;
            var origin = right[0];
            for (var i = 0; i < left.Length; i++)
            {
                if (!Same(left[i], right[i]))
                    Assert.Fail($"{label} pixel ({i % Width}, {i / Width}) baseline {left[i]} candidate {right[i]}");
                if (i > 0 && !Same(right[i], origin)) varied = true;
            }
            return varied;
        }

        private bool Differs(RenderTexture leftRt, RenderTexture rightRt)
        {
            var left = Read(leftRt);
            var right = Read(rightRt);
            for (var i = 0; i < left.Length; i++)
                if (!Same(left[i], right[i])) return true;
            return false;
        }

        private Color[] Read(RenderTexture source)
        {
            var previous = RenderTexture.active;
            var image = new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true);
            try
            {
                RenderTexture.active = source;
                image.ReadPixels(new Rect(0, 0, Width, Height), 0, 0);
                image.Apply();
                return image.GetPixels();
            }
            finally
            {
                RenderTexture.active = previous;
                UnityEngine.Object.DestroyImmediate(image);
            }
        }

        private Texture2D Upload(Func<int, int, Color> color, string label)
        {
            var origin = color(0, 0);
            var varied = false;
            for (var y = 0; y < Height; y++)
            for (var x = 0; x < Width; x++)
            {
                var sample = color(x, y);
                upload[y * Width + x] = sample;
                if ((x != 0 || y != 0) && !Same(sample, origin)) varied = true;
            }
            Assert.That(varied, Is.True, label + " input is nonuniform");
            var texture = Own(new Texture2D(Width, Height, TextureFormat.RGBAFloat, false, true));
            texture.filterMode = FilterMode.Bilinear;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.SetPixels(upload);
            texture.Apply(false);
            Assert.That(Same(texture.GetPixel(3, 5), color(3, 5)), Is.True, label + " upload kept the sample");
            return texture;
        }

        private Texture2D Solid(Color color)
        {
            var texture = Own(new Texture2D(1, 1, TextureFormat.RGBAFloat, false, true));
            texture.SetPixel(0, 0, color);
            texture.Apply(false);
            return texture;
        }

        private void Release(RenderTexture texture)
        {
            if (RenderTexture.active == texture) RenderTexture.active = null;
            owned.Remove(texture);
            UnityEngine.Object.DestroyImmediate(texture);
        }

        private T Own<T>(T value) where T : UnityEngine.Object
        {
            owned.Add(value);
            return value;
        }

        private static Color SceneAt(int x, int y) => new(
            x / (Width - 1f),
            y / (Height - 1f),
            ((x * 17 + y * 13) % 251) / 250f,
            1f);

        private static Color HudLightAt(int x, int y) => new(
            y / (Height - 1f),
            1f - x / (Width - 1f),
            ((x * 5 + y * 29) % 251) / 250f,
            1f);

        private static Color HudCoverageAt(int x, int y) => new(
            (x % 64) / 63f,
            (y % 64) / 63f,
            ((x + y) % 32) / 31f,
            x / 8 % 2 == 0 ? 1f : .15f);

        private static bool Same(Color left, Color right) =>
            Same(left.r, right.r) && Same(left.g, right.g) && Same(left.b, right.b) && Same(left.a, right.a);

        private static bool Same(float left, float right) =>
            left == right || (float.IsNaN(left) && float.IsNaN(right));
    }
}
