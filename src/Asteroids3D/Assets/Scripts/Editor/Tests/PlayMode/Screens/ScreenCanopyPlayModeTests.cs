#if UNITY_EDITOR
using System.Collections;
using Cameras;
using Combat.Weapons;
using Loot;
using NUnit.Framework;
using UI.Projection;
using UI.Screens;
using UI.Screens.Windows;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Screens
{
    /// <summary>The canopy's glitches obey the screen-shake setting and all three off switches, and a closed screen leaves nothing on the gameplay camera.</summary>
    [Category("UI")]
    public sealed class ScreenCanopyPlayModeTests
    {
        private GameObject root;
        private CanopyProjectionProfile profile;
        private float previousShakeScale;
        private bool previousCanopyEffects;

        [SetUp]
        public void SetUp()
        {
            previousShakeScale = CameraSettings.ShakeScale;
            previousCanopyEffects = CanopyEffectsSetting.Enabled;
            CanopyEffectsSetting.Enabled = true;
            root = new GameObject("Screen canopy");
            profile = ScriptableObject.CreateInstance<CanopyProjectionProfile>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(profile);
            CameraSettings.ShakeScale = previousShakeScale;
            CanopyEffectsSetting.Enabled = previousCanopyEffects;
        }

        [Test]
        public void EitherOffSwitch_TurnsEveryCanopyEffectOff(
            [Values] bool live, [Values] bool authored, [Values] bool setting)
        {
            // Inactive, so the projection never wakes to demand its render feature.
            var host = new GameObject("Projection");
            host.SetActive(false);
            host.transform.SetParent(root.transform, false);
            var projection = host.AddComponent<CanopyProjection>();
            Wire(projection);

            projection.PersonalityEnabled = live;
            profile.personalityEnabled = authored;
            CanopyEffectsSetting.Enabled = setting;

            Assert.AreEqual(live && authored && setting, projection.EffectsEnabled);
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator AWindowTear_FollowsTheScreenShakeSetting_LikeTheCanopysOtherGlitches()
        {
            const float tear = .5f;
            var projection = LiveProjection(out _);
            foreach (var scale in new[] { .5f, 0f })
            {
                CameraSettings.ShakeScale = scale;
                projection.Tear(tear);
                yield return null;
                Assert.That(projection.GlitchAge, Is.GreaterThanOrEqualTo(0f));
                Assert.That(projection.GlitchStrength, Is.EqualTo(tear * scale).Within(1e-5f));
            }
        }

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator DestroyingAScreen_RemovesItsUnderCanvas()
        {
            var projection = LiveProjection(out var sceneCamera);
            var screen = WeaponPickScreen.Create(root.transform, new[] { Weapon("Lasers"), Weapon("Grenades") },
                Weapon("Rippers"), null, new LullModStack(),
                new ScreenCameras(projection.Camera, sceneCamera, projection));
            var under = screen.GetComponent<ScreenLayers>().Under;
            yield return null;
            Assert.IsTrue(under && under != screen.transform, "the screen fades the game from its own canvas below");

            Object.Destroy(screen.gameObject);
            yield return null;
            Assert.IsFalse(under);
        }

        private CanopyProjection LiveProjection(out Camera sceneCamera)
        {
            sceneCamera = new GameObject("Scene camera", typeof(Camera), typeof(UniversalAdditionalCameraData))
                .GetComponent<Camera>();
            sceneCamera.transform.SetParent(root.transform, false);
            var projection = Object.Instantiate(
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Cameras/UI Cam.prefab"), root.transform)
                .GetComponent<CanopyProjection>();
            projection.Initialize(sceneCamera);
            return projection;
        }

        private void Wire(CanopyProjection projection)
        {
            using var serialized = new SerializedObject(projection);
            serialized.FindProperty("profile").objectReferenceValue = profile;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static WeaponComponent Weapon(string name) =>
            AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
    }
}
#endif
