using System.Collections.Generic;
using Game.Companion;
using Game.Moments;
using NUnit.Framework;
using UI.Comms;
using UnityEngine;

namespace Tests.EditMode.Companion
{
    [Category("UI")]
    public class NagBudgetEditModeTests
    {
        private CompanionFeelProfile feel;
        private NagBudget budget;

        [SetUp]
        public void SetUp()
        {
            feel = ScriptableObject.CreateInstance<CompanionFeelProfile>();
            budget = new NagBudget(feel);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(feel);

        private static CommMessage M(string text) => new CommMessage("Companion", Color.white, text);

        private string Speak(float now, bool canSpeak = true) =>
            budget.TryTake(now, canSpeak, out var line, out _) ? line.Text : null;

        [Test]
        public void LineInsideTheInterval_IsDropped()
        {
            budget.Offer(M("first"), mustSay: false, now: 0f, null);
            Assert.AreEqual("first", Speak(0f), "test premise: the first line speaks");

            budget.Offer(M("second"), mustSay: false, now: feel.MinLineIntervalSeconds - 1f, null);
            Assert.IsNull(Speak(feel.MinLineIntervalSeconds - 1f));
            Assert.IsNull(Speak(feel.MinLineIntervalSeconds + 1f), "a dropped line never comes back");
        }

        [Test]
        public void LinePastTheIntervalButInsideALongHold_IsDropped()
        {
            var longLine = new string('x', 1000);
            Assert.Greater(feel.HoldFor(M(longLine).Plain), feel.MinLineIntervalSeconds + 1f, "test premise: the hold outlasts the gap");
            budget.Offer(M(longLine), mustSay: false, now: 0f, null);
            Assert.AreEqual(longLine, Speak(0f));

            var pastTheGap = feel.MinLineIntervalSeconds + .5f;
            budget.Offer(M("second"), mustSay: false, now: pastTheGap, null);
            Assert.IsNull(Speak(pastTheGap), "a plain line never cuts one still held");
        }

        [Test]
        public void MustSayLineInsideTheInterval_Speaks()
        {
            budget.Offer(M("first"), mustSay: false, now: 0f, null);
            Speak(0f);

            budget.Offer(M("must"), mustSay: true, now: 1f, null);
            Assert.AreEqual("must", Speak(1f));
        }

        [Test]
        public void WaitingLinePastStale_IsDroppedWithItsFollowUpAndNeverHeard()
        {
            budget.Offer(M("late"), mustSay: true, now: 0f, M("reply"), new Crew());
            Assert.IsNull(Speak(1f, canSpeak: false), "test premise: it cannot speak yet");

            var stale = feel.StaleSeconds + .1f;
            Assert.IsFalse(budget.TryTake(stale, true, out _, out var heard), "a line that waited past stale is gone");
            Assert.IsNull(heard);
            Assert.IsNull(Speak(stale + feel.HoldFor(M("late").Plain)), "its follow-up never speaks");
        }

        [Test]
        public void WaitingLine_SpeaksOnceItCanWithinTheStaleWindow()
        {
            budget.Offer(M("waiting"), mustSay: false, now: 0f, null);
            Assert.IsNull(Speak(.5f, canSpeak: false));

            Assert.AreEqual("waiting", Speak(feel.StaleSeconds - .1f));
            Assert.IsNull(Speak(feel.StaleSeconds), "a spoken line is taken once");
        }

        [Test]
        public void PlainOffer_DoesNotReplaceAWaitingMustSayLine()
        {
            budget.Offer(M("must"), mustSay: true, now: 0f, null);
            budget.Offer(M("plain"), mustSay: false, now: .1f, null);

            Assert.AreEqual("must", Speak(.2f));
        }

        [TestCase(4)]
        [TestCase(120)]
        public void FollowUp_IsTakenWhenTheOpenersHoldEnds_HoweverLongItHolds(int letters)
        {
            var opener = new string('x', letters);
            var hold = feel.HoldFor(M(opener).Plain);
            budget.Offer(M(opener), mustSay: false, now: 0f, M("reply"));
            Assert.AreEqual(opener, Speak(0f));

            Assert.IsNull(Speak(hold - .1f), "the follow-up waits out the hold");
            Assert.AreEqual("reply", Speak(hold));
        }

        [Test]
        public void FollowUp_IsTakenWhileTheHudIsHidden()
        {
            budget.Offer(M("open"), mustSay: false, now: 0f, M("reply"));
            Assert.AreEqual("open", Speak(0f));

            Assert.AreEqual("reply", Speak(feel.HoldFor(M("open").Plain), canSpeak: false));
        }

        [Test]
        public void FollowUp_ResetsTheGap()
        {
            budget.Offer(M("open"), mustSay: false, now: 0f, M("reply"));
            Assert.AreEqual("open", Speak(0f));
            Assert.AreEqual("reply", Speak(feel.HoldFor(M("open").Plain)));

            var stillInsideTheReplyGap = feel.HoldFor(M("open").Plain) + feel.MinLineIntervalSeconds - 1f;
            budget.Offer(M("plain"), mustSay: false, now: stillInsideTheReplyGap, null);
            Assert.IsNull(Speak(stillInsideTheReplyGap), "the gap counts from the reply");
        }

        [Test]
        public void FollowUp_OfARefusedOffer_IsNeverTaken()
        {
            budget.Offer(M("first"), mustSay: false, now: 0f, null);
            Assert.AreEqual("first", Speak(0f));

            budget.Offer(M("second"), mustSay: false, now: 1f, M("reply"));
            Assert.IsNull(Speak(1f), "the offer is refused inside the gap");
            Assert.IsNull(Speak(1f + feel.HoldFor(M("open").Plain)));
            Assert.IsNull(Speak(feel.MinLineIntervalSeconds + 1f));
        }

        [Test]
        public void MustSayTakenBeforeTheFollowUpIsDue_DropsTheFollowUp()
        {
            budget.Offer(M("open"), mustSay: false, now: 0f, M("reply"));
            Assert.AreEqual("open", Speak(0f));

            budget.Offer(M("must"), mustSay: true, now: 1f, null);
            Assert.AreEqual("must", Speak(1f));
            Assert.IsNull(Speak(feel.HoldFor(M("open").Plain)), "taking the must-say drops the armed follow-up");
        }

        [Test]
        public void SupersededLine_NeverHandsBackItsMoment()
        {
            budget.Offer(M("crew"), mustSay: false, now: 0f, null, new Crew());
            budget.Offer(M("must"), mustSay: true, now: .1f, null);

            Assert.IsTrue(budget.TryTake(.1f, true, out var line, out var heard));
            Assert.AreEqual("must", line.Text);
            Assert.IsNull(heard, "the replacing line carries no moment of its own");
        }

        [Test]
        public void LineNoLongerDue_IsDroppedSilently()
        {
            var crew = new Crew { Due = false };
            budget.Offer(M("crew"), mustSay: false, now: 0f, null, crew);

            Assert.IsNull(Speak(0f));
            crew.Due = true;
            Assert.IsNull(Speak(.1f), "a dropped line never comes back");
        }

        private sealed class Crew : IHeardMoment
        {
            public bool Due = true;
            public string Slot => "test";
            public IReadOnlyDictionary<string, string> Facts { get; } = new Dictionary<string, string>();
            public bool StillDue => Due;
            public void Heard(float readSeconds) { }
        }
    }
}
