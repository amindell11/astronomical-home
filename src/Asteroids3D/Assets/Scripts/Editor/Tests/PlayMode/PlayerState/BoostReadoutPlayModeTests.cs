using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using Substrate.Services.Objectives;
using UI.PlayerState;
using UnityEngine;
using UnityEngine.TestTools;
using Tests.Common;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.PlayerState
{
    /// <summary>The HUD lists each timed boost in force with its whole seconds left, one line each, shows a held boost as waiting for the next wave and flashes once as it starts, and hides once every boost is closed or cleared.</summary>
    [Category("UI")]
    public class BoostReadoutPlayModeTests
    {
        private GameObject root;
        private ObjectiveService service;
        private Text text;
        private Action tick;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Boost readout");
            service = root.AddComponent<ObjectiveService>();
            var canvas = new GameObject("HUD", typeof(RectTransform)).AddComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var readout = BoostReadout.Create(canvas.transform, Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null);
            readout.Initialize(service);
            text = readout.GetComponent<Text>();
            var lateUpdate = typeof(BoostReadout).GetMethod("LateUpdate", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(lateUpdate, "BoostReadout.LateUpdate");
            tick = (Action)lateUpdate.CreateDelegate(typeof(Action), readout);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        [UnityTest]
        public IEnumerator EachBoostInForce_ShowsALineWithItsSecondsLeft_UntilItCloses()
        {
            yield return null;
            Assert.IsFalse(text.enabled, "No boost, no readout.");

            var first = service.ShowBoost("Damage surge +100% damage", Time.time + 19.5f);
            yield return null;
            Assert.IsTrue(text.enabled);
            Assert.AreEqual("DAMAGE SURGE +100% DAMAGE  20s", text.text);

            service.ShowBoost("Shield surge +100% shield regen", Time.time + 4.5f);
            yield return null;
            Assert.AreEqual("DAMAGE SURGE +100% DAMAGE  20s|SHIELD SURGE +100% SHIELD REGEN  5s", Shown(),
                "Each boost counts down on its own line.");

            first.Close();
            yield return null;
            Assert.AreEqual("SHIELD SURGE +100% SHIELD REGEN  5s", Shown());

            service.ShowBoost("Damage surge +100% damage", Time.time + 9.5f);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual("SHIELD SURGE +100% SHIELD REGEN  4s|DAMAGE SURGE +100% DAMAGE  9s", Shown(),
                "A boost taken again joins the end of the list, and every line keeps counting.");

            service.ClearAll();
            yield return null;
            Assert.IsFalse(text.enabled, "Clearing the service hides the readout.");

            service.ShowBoost("Damage surge +100% damage", Time.time + 2.5f);
            yield return null;
            Assert.IsTrue(text.enabled, "The next boost brings the readout back.");
            Assert.AreEqual("DAMAGE SURGE +100% DAMAGE  3s", Shown());
        }

        [Test]
        public void SteadyVisibleFrame_AllocatesNothing()
        {
            var surgeEnds = Time.time + 5.5f;
            var shieldEnds = Time.time + 8.5f;
            service.ShowBoost("Surge", surgeEnds);
            service.ShowBoost("Shield", shieldEnds);
            var expected = Line("Surge", surgeEnds) + "|" + Line("Shield", shieldEnds);

            tick();
            Assert.IsTrue(text.enabled);
            Assert.AreEqual(expected, Shown());

            Assert.AreEqual(0, AllocationProbe.LowestBatchCount(tick));
            Assert.AreEqual(expected, Shown(), "the steady frame stays on the same whole second");
        }

        [UnityTest]
        public IEnumerator AHeldBoost_WaitsForTheNextWave_ThenFlashesOnceAndCountsDown()
        {
            var purple = text.color;
            var boost = service.HoldBoost("Damage surge +100% damage");
            tick();
            Assert.IsTrue(text.enabled);
            Assert.AreEqual("DAMAGE SURGE +100% DAMAGE \u00B7 NEXT WAVE", text.text, "A held boost shows no seconds.");
            Assert.AreEqual(purple, text.color, "A held boost does not flash.");

            boost.Start(Time.time, Time.time + 19.5f);
            tick();
            Assert.AreEqual("DAMAGE SURGE +100% DAMAGE  20s", text.text);
            Assert.Greater(text.color.g, .9f, "The line flashes near white as it starts.");

            yield return new WaitForSeconds(.5f);
            tick();
            Assert.AreEqual(purple, text.color, "The flash returns to the purple within its window.");
        }

        private static string Line(string label, float endsAt) =>
            $"{label.ToUpperInvariant()}  {Mathf.CeilToInt(Mathf.Max(0f, endsAt - Time.time))}s";

        private string Shown() => text.text.Replace("\r", string.Empty).Replace("\n", "|");
    }
}
