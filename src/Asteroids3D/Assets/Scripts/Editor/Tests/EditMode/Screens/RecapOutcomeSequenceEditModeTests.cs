using System;
using System.Linq;
using Game.Runs;
using NUnit.Framework;
using UI.Recap;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Screens
{
    [Category("UI")]
    public class RecapOutcomeSequenceEditModeTests
    {
        private static readonly Scoreboard Board =
            new(Array.Empty<Scoreboard.Row>(), new Scoreboard.Row(3, 4, 500f, DateTime.UtcNow));

        private RecapFeelProfile feel;

        [SetUp]
        public void SetUp()
        {
            feel = ScriptableObject.CreateInstance<RecapFeelProfile>();
            foreach (var knob in new[]
                     {
                         "hudFadeSeconds", "bannerInSeconds", "bannerOutSeconds", "gapSeconds", "breakdownInSeconds",
                         "breakdownOutSeconds",
                     })
                Set(knob, 2f);
            Set("deathRevealDelaySeconds", 6f);
        }

        [TearDown]
        public void TearDown() => UnityEngine.Object.DestroyImmediate(feel);

        [Test]
        public void AnOutcome_HoldsTheBannerForAPress_ThenTheBreakdownForItsReleaseAndContinue([Values] bool won)
        {
            var sequence = Outcome(won);

            CollectionAssert.AreEqual(new[]
            {
                (RecapPhase.HudFade, RecapHold.None), (RecapPhase.BannerIn, RecapHold.None),
                (RecapPhase.BannerHold, RecapHold.Press), (RecapPhase.BannerOut, RecapHold.None),
                (RecapPhase.Gap, RecapHold.None), (RecapPhase.BreakdownIn, RecapHold.Release),
                (RecapPhase.Breakdown, RecapHold.Continue),
            }, Enumerable.Range(0, sequence.SpanCount).Select(i => (sequence.Span(i).Phase, sequence.Span(i).Hold)));
            Assert.AreEqual(won ? 2f : 6f, sequence.Span(0).Seconds, "only a death waits for the explosion before the banner");
        }

        [Test]
        public void TheHudClears_WhileTheFightPlaysOnUnderAHeldCamera([Values] bool won)
        {
            var sequence = Outcome(won);
            Assert.AreEqual(1f, sequence.StateAt(0, 0f).HudAlpha);
            Assert.AreEqual(1f, sequence.StateAt(0, 0f).ShipHudAlpha);
            Assert.That(sequence.StateAt(0, 1f).HudAlpha, Is.InRange(.1f, .9f), "the HUD fades, it does not cut");
            Assert.AreEqual(0f, sequence.StateAt(0, 2f).HudAlpha);
            Assert.AreEqual(0f, sequence.StateAt(0, 2f).ShipHudAlpha);

            for (var i = 0; i < sequence.SpanCount; i++)
            {
                Assert.IsFalse(sequence.StateAt(i, 0f).SimulationFrozen, "survivors keep flying in every phase");
                Assert.IsTrue(sequence.StateAt(i, 0f).CameraHeld);
                if (i > 0) Assert.AreEqual(0f, sequence.StateAt(i, 0f).HudAlpha, "the HUD stays away");
            }
        }

        [Test]
        public void TheBannerThenTheBreakdown_FadeThrough_AndTakeAPressOnlyOnceFullyShown()
        {
            var sequence = Outcome(true);
            float Banner(int span, float seconds) => sequence.StateAt(span, seconds).BannerAlpha;
            float Breakdown(int span, float seconds) => sequence.StateAt(span, seconds).BreakdownAlpha;

            Assert.AreEqual(0f, Banner(1, 0f));
            Assert.That(Banner(1, 1f), Is.InRange(.1f, .9f));
            Assert.AreEqual(1f, Banner(1, 2f));
            Assert.IsFalse(sequence.StateAt(1, 2f).BannerPrompt, "the prompt waits for the fade to finish");
            Assert.AreEqual(1f, Banner(2, 9f), "the banner holds until the press");
            Assert.IsTrue(sequence.StateAt(2, 9f).BannerPrompt);
            Assert.IsFalse(sequence.StateAt(3, 0f).BannerPrompt, "the prompt goes with the press");
            Assert.That(Banner(3, 1f), Is.InRange(.1f, .9f));
            Assert.AreEqual(0f, Banner(3, 2f));
            Assert.AreEqual(0f, Banner(4, 1f), "nothing shows in the gap");
            Assert.AreEqual(0f, Breakdown(4, 1f), "nothing shows in the gap");

            Assert.AreEqual(0f, Breakdown(5, 0f));
            Assert.That(Breakdown(5, 1f), Is.InRange(.1f, .9f));
            Assert.IsFalse(sequence.StateAt(5, 2f).BreakdownInteractable, "a held press never lands on Continue");
            Assert.AreEqual(1f, Breakdown(6, 0f));
            Assert.IsTrue(sequence.StateAt(6, 0f).BreakdownInteractable);
        }

        [Test]
        public void AnExtraction_FadesTheCardInAndOut_WithShipBarsStillShowing()
        {
            var sequence = new RecapOutcomeSequence(feel, RecapOutcomeContext.Extraction(new[] { "Valis" }, 2, 222.8f));
            Assert.AreEqual(3, sequence.SpanCount);
            Assert.AreEqual(RecapPhase.BreakdownIn, sequence.Span(0).Phase);
            Assert.AreEqual(RecapHold.Continue, sequence.Span(1).Hold);
            Assert.AreEqual(0f, sequence.StateAt(0, 0f).BreakdownAlpha);
            Assert.AreEqual(.5f, sequence.StateAt(0, feel.BreakdownInSeconds * .5f).BreakdownAlpha);
            Assert.AreEqual(.5f, sequence.StateAt(2, feel.BreakdownOutSeconds * .5f).BreakdownAlpha);
            Assert.AreEqual(0f, sequence.StateAt(2, feel.BreakdownOutSeconds).BreakdownAlpha);
            Assert.IsFalse(sequence.StateAt(2, 0f).BreakdownInteractable);
            var state = sequence.StateAt(1, 0f);
            Assert.AreEqual(0f, state.HudAlpha, "the player's overlay hides");
            Assert.AreEqual(1f, state.ShipHudAlpha, "ship bars stay");
            Assert.IsFalse(state.CameraHeld, "the camera keeps following");
            Assert.IsTrue(state.SimulationFrozen);
            Assert.AreEqual(1f, state.BreakdownAlpha);
            Assert.IsTrue(state.BreakdownInteractable);
            Assert.AreEqual(0f, state.BannerAlpha);
        }

        [Test]
        public void AZeroSecondFade_IsInstant()
        {
            Set("bannerInSeconds", 0f);

            Assert.AreEqual(1f, Outcome(true).StateAt(1, 0f).BannerAlpha);
        }

        private RecapOutcomeSequence Outcome(bool won) => new(feel, won
            ? RecapOutcomeContext.Victory(Array.Empty<string>(), 3, 3, Board)
            : RecapOutcomeContext.Defeat(Array.Empty<string>(), 1, 3, Board, Vector2.zero));

        private void Set(string knob, float seconds)
        {
            using var serialized = new SerializedObject(feel);
            serialized.FindProperty(knob).floatValue = seconds;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
