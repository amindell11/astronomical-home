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
            var leftTransform = image.transform.Find("Left charge");
            Assert.IsNotNull(leftTransform, "Two charges should add the left arc");
            var left = leftTransform.GetComponent<Image>();
            var rightShadeTransform = image.transform.Find("Right charge shade");
            var leftShadeTransform = image.transform.Find("Left charge shade");
            Assert.IsNotNull(rightShadeTransform, "Two charges should shade the unlit part of the right half");
            Assert.IsNotNull(leftShadeTransform, "Two charges should shade the unlit part of the left half");
            var rightShade = rightShadeTransform.GetComponent<Image>();
            var leftShade = leftShadeTransform.GetComponent<Image>();
            Assert.AreEqual(0.48f, image.fillAmount, 0.001f, "The right half should be full while both charges are ready");
            Assert.IsTrue(left.enabled, "The left arc should show while both charges are ready");
            // Arcs span .48 of the circle from top and bottom, so the gaps sit 3.6 degrees before each pole.
            Assert.AreEqual(356.4f, image.rectTransform.localEulerAngles.z, 0.01f,
                "Half a gap clockwise should centre both gaps on the vertical axis");
            Assert.AreEqual(Quaternion.identity, left.rectTransform.localRotation, "The arcs should turn with the gauge");
            Assert.AreEqual(Quaternion.identity, leftShade.rectTransform.localRotation, "The shades should turn with the gauge");
            Assert.AreEqual(0.48f, left.fillAmount, 0.001f, "The left half should be full while both charges are ready");
            Assert.AreEqual((int)Image.Origin360.Bottom, left.fillOrigin, "The left arc should start at the bottom");
            Assert.AreEqual(image.fillClockwise, left.fillClockwise, "The left arc should match the gauge image's fill direction");
            Assert.IsTrue(rightShade.enabled, "Both shades should show while two charges are ready");
            Assert.IsTrue(leftShade.enabled, "Both shades should show while two charges are ready");
            Assert.AreEqual(0.02f, rightShade.fillAmount, 0.001f, "Both ready should shade only each gap");
            Assert.AreEqual(0.02f, leftShade.fillAmount, 0.001f, "Both ready should shade only each gap");
            Assert.IsFalse(rightShade.fillClockwise, "The right shade should grow counter-clockwise");
            Assert.IsFalse(leftShade.fillClockwise, "The left shade should grow counter-clockwise");
            Assert.AreEqual((int)Image.Origin360.Bottom, rightShade.fillOrigin, "The right shade should start at the bottom");
            Assert.AreEqual((int)Image.Origin360.Top, leftShade.fillOrigin, "The left shade should start at the top");

            status.KeystoneFollowUpOpen = true;
            yield return null;
            Assert.AreEqual(0f, left.fillAmount, 0.001f, "The left half should be empty while the follow-up is open");
            Assert.AreEqual(0.48f, image.fillAmount, 0.001f, "The right half should stay full while the follow-up is open");
            Assert.AreEqual(0.5f, leftShade.fillAmount, 0.001f, "The spent left half should be fully shaded");
            Assert.AreEqual(0.02f, rightShade.fillAmount, 0.001f, "The ready right half should shade only its gap");

            status.KeystoneFollowUpOpen = false;
            status.BoostAvailable = false;
            status.BoostCooldownPct = 0.75f;
            yield return null;
            Assert.AreEqual(0.24f, left.fillAmount, 0.001f, "The left half should refill first");
            Assert.AreEqual(0f, image.fillAmount, 0.001f, "The right half should wait until the left is full");
            Assert.AreEqual(0.26f, leftShade.fillAmount, 0.001f, "The left shade should cover what the left arc has not reached");
            Assert.AreEqual(0.5f, rightShade.fillAmount, 0.001f, "The waiting right half should be fully shaded");

            status.BoostCooldownPct = 0.25f;
            yield return null;
            Assert.AreEqual(0.48f, left.fillAmount, 0.001f, "The left half should be full partway through the cooldown");
            Assert.AreEqual(0.24f, image.fillAmount, 0.001f, "The right half should refill next");
            Assert.AreEqual(0.02f, leftShade.fillAmount, 0.001f, "A full left half should shade only its gap");
            Assert.AreEqual(0.26f, rightShade.fillAmount, 0.001f, "The right shade should cover what the right arc has not reached");

            status.KeystoneCharges = 1;
            status.BoostAvailable = true;
            status.BoostCooldownPct = 0f;
            yield return null;
            Assert.IsFalse(left.enabled, "One charge should hide the left arc");
            Assert.AreEqual(Quaternion.identity, image.rectTransform.localRotation, "One charge should stand the gauge upright again");
            Assert.AreEqual(1f, image.fillAmount, 0.001f, "One charge should fill the whole circle");
            Assert.IsFalse(rightShade.enabled, "One charge should hide both shades");
            Assert.IsFalse(leftShade.enabled, "One charge should hide both shades");
        }
    }
}
