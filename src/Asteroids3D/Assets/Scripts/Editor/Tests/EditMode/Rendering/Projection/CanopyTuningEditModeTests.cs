using System;
using System.Linq;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UI.Projection;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Rendering.Projection
{
    [Category("UI")]
    public sealed class CanopyTuningEditModeTests
    {
        private CanopyProjectionProfile profile;
        private string export;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<CanopyProjectionProfile>();
            export = AssetDatabase.LoadAssetAtPath<TextAsset>(
                "Assets/Scripts/Editor/Tests/EditMode/Rendering/Projection/OwnerSettings.json").text;
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(profile);

        [TestCase(CanopyState.Base)]
        [TestCase(CanopyState.LowHull)]
        public void Import_ReplacesEveryExportedKnob_AndLeavesTheRest(CanopyState target)
        {
            profile.personalityEnabled = false;
            profile.baseSettings = Every(.25f);
            profile.lowHull.settings = Every(.75f);
            profile.lowHull.fields = CanopyFields.HaloReach;
            profile.lowHull.blendInSeconds = .7f;
            profile.lowHull.blendOutSeconds = 1.2f;
            var expected = Knobs(profile.Resolve(target));
            expected.Merge(JObject.Parse(export)["personality"]);

            CanopyTunerSettings.Parse(export).Apply(profile, target);

            Assert.That(profile.Resolve(target), Is.EqualTo(JsonUtility.FromJson<CanopySettings>(expected.ToString())));
            Assert.That(profile.personalityEnabled, Is.True);
            Assert.That(profile.lowHull.blendInSeconds, Is.EqualTo(.7f));
            Assert.That(profile.lowHull.blendOutSeconds, Is.EqualTo(1.2f));
            if (target != CanopyState.Base) Assert.That(profile.baseSettings, Is.EqualTo(Every(.25f)));
        }

        [TestCase("personality.glow", "-0.1")]
        [TestCase("personality.glow", "2.01")]
        [TestCase("personality.glow", "NaN")]
        [TestCase("personality.glow", "Infinity")]
        [TestCase("personality.glow", "null")]
        [TestCase("personality.glow", "true")]
        [TestCase("personality.glow", "\"0.5\"")]
        [TestCase("personality.glow", null)]
        [TestCase("schemaVersion", "2")]
        public void InvalidOrMissingValueThrowsBeforeApplyingAnything(string key, string token)
        {
            var root = JObject.Parse(export);
            if (token == null) root.SelectToken(key).Parent.Remove();
            else root.SelectToken(key).Replace(JToken.Parse(token));
            var before = JsonUtility.ToJson(profile);
            Assert.Throws<FormatException>(() => CanopyTunerSettings.Parse(root.ToString()).Apply(profile, CanopyState.Base));
            Assert.That(JsonUtility.ToJson(profile), Is.EqualTo(before));
        }

        [Test]
        public void WinningStateInheritsOnlyFromBase_AndAnExplicitZeroOverridesIt()
        {
            profile.baseSettings.glow = .8f;
            profile.baseSettings.aberration = 6f;
            profile.lowHull.fields = CanopyFields.Glow | CanopyFields.Aberration;
            profile.lowHull.settings.glow = .3f;
            profile.lowHull.settings.aberration = 2f;
            profile.bigMoment.fields = CanopyFields.Glow;
            profile.bigMoment.settings.glow = 0f;
            var selected = CanopyStateBlend.Select(true, true);
            Assert.That(selected, Is.EqualTo(CanopyState.BigMoment));
            Assert.That(profile.Resolve(selected).glow, Is.Zero);
            Assert.That(profile.Resolve(selected).aberration, Is.EqualTo(6f));
            Assert.That(CanopyStateBlend.Select(true, false), Is.EqualTo(CanopyState.LowHull));
            Assert.That(CanopyStateBlend.Select(false, false), Is.EqualTo(CanopyState.Base));
        }

        [Test]
        public void InterruptedBlendStartsFromDisplayedValues_AndExitUsesTheLeavingBlock()
        {
            profile.baseSettings.glow = 0f;
            profile.lowHull.fields = profile.bigMoment.fields = CanopyFields.Glow;
            profile.lowHull.settings.glow = 1f;
            profile.bigMoment.settings.glow = 2f;
            profile.lowHull.blendInSeconds = 1f;
            profile.bigMoment.blendInSeconds = .5f;
            profile.bigMoment.blendOutSeconds = 2f;
            var blend = new CanopyStateBlend(profile);
            blend.Tick(CanopyState.LowHull, .5f);
            Assert.That(blend.Settings.glow, Is.EqualTo(.5f));
            blend.Tick(CanopyState.BigMoment, 0f);
            Assert.That(blend.Settings.glow, Is.EqualTo(.5f));
            blend.Tick(CanopyState.BigMoment, .25f);
            Assert.That(blend.Settings.glow, Is.EqualTo(1.25f));
            blend.Tick(CanopyState.LowHull, 1f);
            Assert.That(blend.Settings.glow, Is.EqualTo(1.125f));
            blend.Tick(CanopyState.LowHull, 1f);
            Assert.That(blend.Settings.glow, Is.EqualTo(1f));
            profile.lowHull.settings.glow = .7f;
            blend.Tick(CanopyState.LowHull, 0f);
            Assert.That(blend.Settings.glow, Is.EqualTo(.7f), "live edits reach a settled state");
        }

        [Test]
        public void EveryKnob_ComesFromTheStateOnlyWhenFlagged_AndBlends()
        {
            var flags = Enum.GetValues(typeof(CanopyFields)).Cast<CanopyFields>()
                .Where(flag => flag != CanopyFields.None && flag != CanopyFields.All).ToArray();
            profile.baseSettings = Every(0f);
            profile.lowHull.settings = Every(1f);
            var before = Knobs(profile.baseSettings);
            Assert.That(before.Properties().Select(knob => knob.Name),
                Is.EquivalentTo(flags.Select(flag => flag.ToString())).IgnoreCase, "Every knob needs its own flag.");
            foreach (var flag in flags)
            {
                profile.lowHull.fields = flag;
                var resolved = Knobs(profile.Resolve(CanopyState.LowHull)).Properties();
                Assert.That(resolved.Where(knob => !JToken.DeepEquals(knob.Value, before[knob.Name])).Select(knob => knob.Name),
                    Is.EqualTo(new[] { flag.ToString() }).IgnoreCase);
            }
            profile.lowHull.fields = CanopyFields.All;
            Assert.That(profile.Resolve(CanopyState.LowHull), Is.EqualTo(Every(1f)));
            Assert.That(CanopySettings.Lerp(Every(0f), Every(1f), .5f), Is.EqualTo(Every(.5f)));
        }

        private static JObject Knobs(CanopySettings settings) => JObject.Parse(JsonUtility.ToJson(settings));

        private static CanopySettings Every(float value)
        {
            var knobs = Knobs(default);
            foreach (var number in knobs.Descendants().OfType<JValue>()) number.Value = value;
            return JsonUtility.FromJson<CanopySettings>(knobs.ToString());
        }
    }
}
