using NUnit.Framework;
using Ships.Visuals;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Ships.Visuals
{
    [TestFixture]
    [Category("Ships")]
    public sealed class RcsJetFeelEditModeTests
    {
        private RcsJetFeel feel;

        [SetUp]
        public void SetUp() => feel = ScriptableObject.CreateInstance<RcsJetFeel>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(feel);

        [Test]
        public void Write_HandsEveryKnobToTheShader_InItsSlot()
        {
            using (var knobs = new SerializedObject(feel))
            {
                Set(knobs, "length", 0.5f);
                Set(knobs, "width", 0.7f);
                Set(knobs, "nozzle", 0.2f);
                Set(knobs, "flareCurve", 1.5f);
                Set(knobs, "endRound", 0.3f);
                Set(knobs, "headRound", 0.1f);
                knobs.FindProperty("notches").intValue = 5;
                Set(knobs, "notchDepth", 0.4f);
                Set(knobs, "wisp", 0.9f);
                Set(knobs, "midWidth", 0.55f);
                Set(knobs, "midLength", 0.8f);
                Set(knobs, "coreWidth", 0.25f);
                Set(knobs, "coreLength", 0.4f);
                Set(knobs, "tailFade", 0.6f);
                Set(knobs, "softness", 3.2f);
                Set(knobs, "coreMinPixels", 1.5f);
                Set(knobs, "rimShade", 0.5f);
                Set(knobs, "rimAlpha", 0.25f);
                Set(knobs, "midAlpha", 0.6f);
                Set(knobs, "coreAlpha", 0.8f);
                Set(knobs, "glow", 0.4f);
                Set(knobs, "glowRadius", 8f);
                Set(knobs, "endOnBoost", 0.7f);
                Set(knobs, "hazeEdge", 0.5f);
                Set(knobs, "hazeTailStart", 0.2f);
                Set(knobs, "lengthWobble", 0.1f);
                Set(knobs, "widthWobble", 0.2f);
                knobs.ApplyModifiedPropertiesWithoutUndo();
            }
            var block = new MaterialPropertyBlock();

            feel.Write(block);

            AssertVector(block, "_ShapeA", 0.5f, 0.7f, 0.2f, 1.5f);
            AssertVector(block, "_ShapeB", 0.3f, 0.1f, 5f, 0.4f);
            AssertVector(block, "_ShapeC", 0.9f, 0.55f, 0.8f, 0.25f);
            AssertVector(block, "_ShapeD", 0.4f, 0.6f, 3.2f / 160f, 1.5f);
            AssertVector(block, "_LookA", 0.5f, 0.25f, 0.6f, 0.8f);
            AssertVector(block, "_LookB", 0.4f, 8f / 160f, 0.7f, 0.5f);
            // The card reaches past the widest gas by two and a half glow falloffs.
            AssertVector(block, "_LookC", 0.2f, 0.1f, 0.2f, 0.7f * 1.2f * 0.4f + 2.5f * 8f / 160f);
        }

        private static void Set(SerializedObject knobs, string field, float value) => knobs.FindProperty(field).floatValue = value;

        private static void AssertVector(MaterialPropertyBlock block, string property, float x, float y, float z, float w)
        {
            var v = block.GetVector(property);
            Assert.That(v.x, Is.EqualTo(x).Within(1e-5f), property + ".x");
            Assert.That(v.y, Is.EqualTo(y).Within(1e-5f), property + ".y");
            Assert.That(v.z, Is.EqualTo(z).Within(1e-5f), property + ".z");
            Assert.That(v.w, Is.EqualTo(w).Within(1e-5f), property + ".w");
        }
    }
}
