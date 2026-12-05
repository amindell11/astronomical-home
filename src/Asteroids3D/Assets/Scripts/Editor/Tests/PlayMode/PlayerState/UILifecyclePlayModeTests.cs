using System.Collections;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using UI.Weapons;
using Tests.PlayMode.Common;
using UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using UI.PlayerState;
using Ships.Registry;
using System.Collections.Generic;

namespace Tests.PlayMode.PlayerState
{
    [Category("UI")]
    public class UILifecyclePlayModeTests : PlayModeWorldFixture
    {
        private sealed class StubStatus : IShipStatus
        {
            public ShipId Id => default;
            public Transform Transform => null;
            public Kinematics Kinematics => default;
            public Dynamics Dynamics => default;
            public float HealthPct => 1f;
            public float ShieldPct => 1f;
            public bool BoostAvailable { get; set; }
            public bool KeystoneFollowUpOpen { get; set; }
            public int KeystoneCharges { get; set; } = 1;
            public float BoostCooldownRemaining { get; set; }
            public float BoostCooldownPct { get; set; }
            public float MaxSpeed => 10f;
            public float MaxYawRate => 90f;
            public IReadOnlyList<ITrackingMissile> TrackingMissiles => System.Array.Empty<ITrackingMissile>();
        }

        private GameObject ownedRoot;

        public override void TearDown()
        {
            DestroyTestObject(ownedRoot);
            base.TearDown();
        }

        private GameObject CreateRoot(string name) => ownedRoot = new GameObject(name);

        [UnityTest]
        public IEnumerator LockOnIndicator_Injected_RespondsToProgress_AndResubscribesOnReenable()
        {
            var channel = new LockChannel();

            var parent = CreateRoot("RigRoot");
            var indicatorGo = new GameObject("LockOnIndicator");
            indicatorGo.transform.SetParent(parent.transform, false);
            indicatorGo.AddComponent<CanvasGroup>();
            indicatorGo.AddComponent<Image>();
            var indicator = indicatorGo.AddComponent<LockOnIndicator>();
            var canvasGroup = indicatorGo.GetComponent<CanvasGroup>();

            yield return null; // Awake/Start (Hide)

            indicator.Initialize(channel, parent.transform, threat: false);
            yield return null;

            channel.RaiseProgress(0.4f);
            yield return null;
            Assert.AreEqual(1f, canvasGroup.alpha, 0.0001f, "Indicator should show when receiving lock progress");

            channel.RaiseReleased();
            yield return null;
            Assert.AreEqual(0f, canvasGroup.alpha, 0.0001f, "Indicator should hide on release");

            indicatorGo.SetActive(false);
            yield return null;
            indicatorGo.SetActive(true);
            yield return null;

            channel.RaiseProgress(0.6f);
            yield return null;
            Assert.AreEqual(1f, canvasGroup.alpha, 0.0001f,
                "Indicator should resubscribe and show again after disable/enable");
        }

        /// <summary>
        /// The boost gauge charges toward full as the cooldown runs down and recolors at the
        /// ready edge; Initialize seeds from current state so a rebind never shows stale fill.
        /// </summary>
        [UnityTest]
        public IEnumerator BoostGaugeUI_TracksCooldown_AndRecolorsAtReadyEdge()
        {
            var status = new StubStatus { BoostAvailable = false, BoostCooldownPct = 0.6f };

            var go = CreateRoot("BoostGauge");
            var image = go.AddComponent<Image>();
            var gauge = go.AddComponent<BoostGaugeUI>();

            gauge.Initialize(status);
            Assert.AreEqual(0.4f, image.fillAmount, 0.001f, "Fill should charge as the cooldown runs down");
            var coolingColor = image.color;

            status.BoostAvailable = true;
            status.BoostCooldownPct = 0f;
            yield return null;

            Assert.AreEqual(1f, image.fillAmount, 0.001f, "Fill should be full once boost is ready");
            Assert.AreNotEqual(coolingColor, image.color, "Gauge should recolor at the ready edge");
        }

        [UnityTest]
        public IEnumerator BoostGaugeUI_TwoCharges_DrawsOneHalfArcPerCharge()
        {
            var status = new StubStatus { BoostAvailable = true, BoostCooldownPct = 0f, KeystoneCharges = 2 };

            var go = CreateRoot("BoostGauge");
            var image = go.AddComponent<Image>();
            var gauge = go.AddComponent<BoostGaugeUI>();

            gauge.Initialize(status);
            var secondTransform = image.transform.Find("Second charge");
            Assert.IsNotNull(secondTransform, "Two charges should add a second arc");
            var second = secondTransform.GetComponent<Image>();
            var firstShadeTransform = image.transform.Find("First charge shade");
            var secondShadeTransform = image.transform.Find("Second charge shade");
            Assert.IsNotNull(firstShadeTransform, "Two charges should shade the unlit part of the first half");
            Assert.IsNotNull(secondShadeTransform, "Two charges should shade the unlit part of the second half");
            var firstShade = firstShadeTransform.GetComponent<Image>();
            var secondShade = secondShadeTransform.GetComponent<Image>();
            Assert.AreEqual(0.48f, image.fillAmount, 0.001f, "Each ready charge should fill one half");
            Assert.IsTrue(second.enabled, "The second arc should show while both charges are ready");
            Assert.AreEqual(0.48f, second.fillAmount, 0.001f, "Each ready charge should fill one half");
            Assert.AreEqual((int)Image.Origin360.Bottom, second.fillOrigin, "The second arc should start at the bottom");
            Assert.IsTrue(firstShade.enabled, "Both shades should show while two charges are ready");
            Assert.IsTrue(secondShade.enabled, "Both shades should show while two charges are ready");
            Assert.AreEqual(0.02f, firstShade.fillAmount, 0.001f, "Both ready should shade only each gap");
            Assert.AreEqual(0.02f, secondShade.fillAmount, 0.001f, "Both ready should shade only each gap");
            Assert.IsFalse(firstShade.fillClockwise, "Shades should grow counter-clockwise");
            Assert.IsFalse(secondShade.fillClockwise, "Shades should grow counter-clockwise");
            Assert.AreEqual((int)Image.Origin360.Bottom, firstShade.fillOrigin, "The first shade should start at the bottom");
            Assert.AreEqual((int)Image.Origin360.Top, secondShade.fillOrigin, "The second shade should start at the top");

            status.KeystoneFollowUpOpen = true;
            yield return null;
            Assert.AreEqual(0f, image.fillAmount, 0.001f, "The spent charge should be empty while the follow-up is open");
            Assert.AreEqual(0.48f, second.fillAmount, 0.001f, "The remaining charge should stay full");
            Assert.AreEqual(0.5f, firstShade.fillAmount, 0.001f, "A spent charge should shade its whole half");
            Assert.AreEqual(0.02f, secondShade.fillAmount, 0.001f, "The ready charge should shade only its gap");

            status.KeystoneFollowUpOpen = false;
            status.BoostAvailable = false;
            status.BoostCooldownPct = 0.75f;
            yield return null;
            Assert.AreEqual(0.24f, image.fillAmount, 0.001f, "The first half should refill first");
            Assert.AreEqual(0f, second.fillAmount, 0.001f, "The second half should wait until the first is full");
            Assert.AreEqual(0.26f, firstShade.fillAmount, 0.001f, "The first shade should cover what the first arc has not reached");
            Assert.AreEqual(0.5f, secondShade.fillAmount, 0.001f, "The waiting half should be fully shaded");

            status.BoostCooldownPct = 0.25f;
            yield return null;
            Assert.AreEqual(0.48f, image.fillAmount, 0.001f, "The first half should be full partway through the cooldown");
            Assert.AreEqual(0.24f, second.fillAmount, 0.001f, "The second half should refill next");
            Assert.AreEqual(0.02f, firstShade.fillAmount, 0.001f, "A full half should shade only its gap");
            Assert.AreEqual(0.26f, secondShade.fillAmount, 0.001f, "The second shade should cover what the second arc has not reached");

            status.KeystoneCharges = 1;
            status.BoostAvailable = true;
            status.BoostCooldownPct = 0f;
            yield return null;
            Assert.IsFalse(second.enabled, "One charge should hide the second arc");
            Assert.AreEqual(1f, image.fillAmount, 0.001f, "One charge should fill the whole circle");
            Assert.IsFalse(firstShade.enabled, "One charge should hide both shades");
            Assert.IsFalse(secondShade.enabled, "One charge should hide both shades");
        }
    }
}
