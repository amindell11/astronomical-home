using System;
using System.Collections;
using System.Collections.Generic;
using Cameras;
using Cameras.Shake;
using Damage;
using NUnit.Framework;
using Objectives;
using Ships.Damage;
using Ships.Registry;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UI.PlayerState;
using UI.Projection;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Rendering.Projection
{
    [Category("UI")]
    [Category("RequiresGraphics")]
    public sealed class CanopyEventsPlayModeTests
    {
        private sealed class DamageSource : IDamageEvents
        {
            public event Action<AppliedDamage> OnDamaged;
            public event Action<ShipId, DamageInfo> OnDeath { add { } remove { } }
            public Resource Health { get; } = new(100f);
            public RegenResource Shield { get; } = new(100f, 0f, 999f);
            public void Hit() => OnDamaged?.Invoke(default);
            public void Hit(float hull) => OnDamaged?.Invoke(new AppliedDamage(default, 0f, hull));
        }

        private sealed class Step : ObjectiveState
        {
            private readonly ObjectiveType type;
            public bool Complete;
            public Step(ObjectiveType type) => this.type = type;
            public override ObjectiveType StateType => type;
            public override bool IsComplete => Complete;
            public override void Tick(float deltaTime) { }
        }

        private GameObject root;
        private CanopyProjection projection;
        private CanopyProjectionProfile profile;
        private CanopyPersonality personality;
        private ObjectiveService objectives;
        private DamageSource damage;
        private ShakeChannel channel;
        private CameraShakeProfile shakeProfile;
        private bool visible;
        private float previousShakeScale;
        private bool previousCanopyEffects;

        [SetUp]
        public void SetUp()
        {
            previousShakeScale = CameraSettings.ShakeScale;
            CameraSettings.ShakeScale = 1f;
            previousCanopyEffects = CanopyEffectsSetting.Enabled;
            CanopyEffectsSetting.Enabled = true;
            root = new GameObject("Canopy events");
            var camera = Child("Scene camera").AddComponent<Camera>();
            camera.gameObject.AddComponent<UniversalAdditionalCameraData>();
            projection = Object.Instantiate(TestAssets.Load<GameObject>("Assets/Prefabs/Cameras/UI Cam.prefab"),
                root.transform).GetComponent<CanopyProjection>();
            profile = Object.Instantiate(projection.Profile);
            profile.bigMomentSeconds = .15f;
            using (var serialized = new UnityEditor.SerializedObject(projection))
            {
                serialized.FindProperty("profile").objectReferenceValue = profile;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            objectives = Child("Objectives").AddComponent<ObjectiveService>();
            visible = true;
            personality = CanopyPersonality.Create(root, objectives, projection, () => visible);
            damage = new DamageSource();
            channel = new ShakeChannel();
            shakeProfile = ScriptableObject.CreateInstance<CameraShakeProfile>();
            personality.Initialize(damage, channel);
            projection.Initialize(camera, personality.Observe);
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(profile);
            Object.DestroyImmediate(shakeProfile);
            Time.timeScale = 1f;
            CameraSettings.ShakeScale = previousShakeScale;
            CanopyEffectsSetting.Enabled = previousCanopyEffects;
        }

        private GameObject Child(string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root.transform, false);
            return go;
        }

        private (PhaseSpineModule, WaveDirector) Phase()
        {
            var director = Child("Director").AddComponent<WaveDirector>();
            director.Configure(new[] { new SectorPhase { seconds = 40f }, new SectorPhase { seconds = 40f } }, 5f);
            director.BeginSchedule(0f);
            var module = Child("Phase").AddComponent<PhaseSpineModule>();
            module.Bind(director, null, null);
            return (module, director);
        }

        private Step InstallSpine()
        {
            var survive = new Step(ObjectiveType.Survive);
            objectives.SetSpineObjective(new MissionDefinition(PhaseSpineModule.StepSurvive,
                new Dictionary<string, string> { [PhaseSpineModule.StepSurvive] = PhaseSpineModule.StepExtract }),
                new Dictionary<string, Func<ObjectiveState>>
                {
                    [PhaseSpineModule.StepSurvive] = () => survive,
                    [PhaseSpineModule.StepExtract] = () => new Step(ObjectiveType.ExtractionChallenge)
                }, root.transform);
            return survive;
        }

        [UnityTest]
        public IEnumerator HitsHullAndRebinding_UseUnscaledClocks_AndHiddenOrOffEventsDoNotReplay()
        {
            Time.timeScale = 0f;
            damage.Hit();
            Assert.That(personality.Observe().HitAge, Is.EqualTo(0f).Within(.001f));
            yield return new WaitForSecondsRealtime(.08f);
            var age = personality.Observe().HitAge;
            personality.Initialize(damage, channel);
            Assert.That(personality.Observe().HitAge, Is.GreaterThanOrEqualTo(age));
            damage.Hit();
            Assert.That(personality.Observe().HitAge, Is.EqualTo(0f).Within(.001f));
            damage.Health.SetFraction(StatusBarUI.LowThreshold);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.LowHull));
            damage.Health.SetFraction(0f);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.Base));
            var previous = damage;
            damage = new DamageSource();
            personality.Initialize(damage, channel);
            previous.Hit();
            Assert.That(personality.Observe().HitAge, Is.EqualTo(-1f));
            damage.Hit();
            visible = false;
            Assert.That(personality.Observe().HitAge, Is.EqualTo(-1f));
            damage.Hit();
            visible = true;
            Assert.That(personality.Observe().HitAge, Is.EqualTo(-1f));
            profile.personalityEnabled = false;
            damage.Hit();
            Assert.That(personality.Observe().HitAge, Is.EqualTo(-1f));
            profile.personalityEnabled = true;
            Assert.That(personality.Observe().HitAge, Is.EqualTo(-1f));
            damage.Hit();
            yield return null;
            Assert.That(projection.Frame.HitAge, Is.GreaterThanOrEqualTo(0f));
        }

        [UnityTest]
        public IEnumerator Moments_StartAtLivePhasesAndExtraction_PreservePriorityAndSourceIdentity()
        {
            damage.Health.SetFraction(.2f);
            var (phase, director) = Phase();
            personality.EnterSector(phase);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.BigMoment));
            yield return new WaitForSecondsRealtime(.17f);
            personality.Initialize(damage, channel);
            personality.EnterSector(phase);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.LowHull));
            director.Advance(41f);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.LowHull), "A lull names the next phase");
            director.Advance(45f);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.BigMoment));
            personality.EnterSector(null);
            Assert.That(personality.Observe().TransitionAge, Is.EqualTo(-1f));
            visible = false;
            var (replacement, _) = Phase();
            personality.EnterSector(replacement);
            personality.Observe();
            visible = true;
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.LowHull), "Hidden phase starts do not replay");
            var (next, _) = Phase();
            personality.EnterSector(next);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.BigMoment), "Source replacement starts its own phase zero");
            personality.EnterSector(null);
            var survive = InstallSpine();
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.LowHull));
            survive.Complete = true;
            objectives.Tick(0f);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.BigMoment));
            yield return new WaitForSecondsRealtime(.17f);
            personality.Initialize(damage, channel);
            Assert.That(personality.Observe().State, Is.EqualTo(CanopyState.LowHull));
            visible = false;
            survive = InstallSpine();
            survive.Complete = true;
            objectives.Tick(0f);
            personality.Observe();
            visible = true;
            Assert.That(personality.Observe().TransitionAge, Is.EqualTo(-1f));
        }

        [UnityTest]
        public IEnumerator ExtractionAppearance_MultipliesExistingFade_AndUsesResolvedWorkingProfile()
        {
            profile.baseSettings.flicker = 1f;
            profile.bigMoment.fields &= ~CanopyFields.Flicker;
            // One base tick first, so the extraction surge blends from flicker 1.
            yield return null;
            var canvas = Child("HUD").AddComponent<Canvas>();
            var readout = ObjectiveStatusReadout.Create(canvas.transform,
                TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/IBMPlexSans.ttf"),
                TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Michroma.ttf"),
                TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/DSEG14Classic.ttf"),
                TestAssets.Load<Material>("Assets/Visuals/Ui/Projection/CanopyText.mat"), projection, () => visible);
            readout.Initialize(objectives);
            var survive = InstallSpine();
            survive.Complete = true;
            objectives.Tick(0f);
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<UnityEngine.UI.Text>();
            var appearance = readout.GetComponentInChildren<InstrumentAppear>().GetComponent<CanvasGroup>();
            var sawDip = false;
            var end = Time.unscaledTime + .5f;
            while (Time.unscaledTime < end)
            {
                yield return null;
                if (appearance.alpha >= 1f) continue;
                sawDip = true;
                Assert.That(appearance.alpha, Is.EqualTo(.83f).Within(.001f));
                Assert.That(announcement.color.a * announcement.canvasRenderer.GetInheritedAlpha(),
                    Is.EqualTo(announcement.color.a * appearance.alpha).Within(.001f));
                Assert.That(announcement.color.a * appearance.alpha, Is.LessThan(announcement.color.a));
            }
            Assert.That(sawDip, Is.True);
            Assert.That(announcement.color.a, Is.EqualTo(1f));
            profile.personalityEnabled = false;
            yield return null;
            Assert.That(appearance.alpha, Is.EqualTo(1f));
            Assert.That(announcement.color.a, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator LowHull_BrownsOutInPlace_AndOnlyARealHitShudders()
        {
            damage.Hit(12.5f);
            Assert.That(personality.Observe().HitSize, Is.EqualTo(.5f).Within(.001f));
            yield return new WaitForSecondsRealtime(.75f);
            damage.Health.SetFraction(StatusBarUI.LowThreshold);
            var low = personality.Observe();
            Assert.That(low.HitAge, Is.EqualTo(-1f));
            Assert.That(low.BrownoutAge, Is.GreaterThanOrEqualTo(0f).And.LessThan(.6f));
            damage.Hit(1f);
            Assert.That(personality.Observe().HitAge, Is.GreaterThanOrEqualTo(0f));
        }

        [Test]
        public void ShakeGlitch_FiresOnRaiseAndRelease_AndDropsForAnotherChannelOrAHiddenHud()
        {
            shakeProfile.glitch = 0f;
            shakeProfile.releaseGlitch = 0f;
            channel.Raise(shakeProfile, shakeProfile, Vector2.up);
            channel.Release(shakeProfile);
            Assert.That(personality.Observe().GlitchAge, Is.EqualTo(-1f));

            shakeProfile.glitch = .5f;
            new ShakeChannel().Raise(shakeProfile, shakeProfile, Vector2.up);
            Assert.That(personality.Observe().GlitchAge, Is.EqualTo(-1f));

            visible = false;
            channel.Raise(shakeProfile, shakeProfile, Vector2.up);
            visible = true;
            Assert.That(personality.Observe().GlitchAge, Is.EqualTo(-1f));

            channel.Raise(shakeProfile, shakeProfile, Vector2.up);
            var raisedFrame = personality.Observe();
            Assert.That(raisedFrame.GlitchAge, Is.EqualTo(0f).Within(.001f));
            Assert.That(raisedFrame.GlitchStrength, Is.EqualTo(.5f));
            Assert.That(raisedFrame.State, Is.EqualTo(CanopyState.Base));

            shakeProfile.releaseGlitch = .8f;
            channel.Release(shakeProfile);
            Assert.That(personality.Observe().GlitchStrength, Is.EqualTo(.8f));
        }

        [Test]
        public void ShakeScale_HalvesHitSizeAndGlitchStrength()
        {
            CameraSettings.ShakeScale = .5f;
            damage.Hit(12.5f);
            Assert.That(personality.Observe().HitSize, Is.EqualTo(.25f).Within(.001f));

            shakeProfile.glitch = .8f;
            channel.Raise(shakeProfile, shakeProfile, Vector2.up);
            Assert.That(personality.Observe().GlitchStrength, Is.EqualTo(.4f).Within(.001f));
        }
    }
}
