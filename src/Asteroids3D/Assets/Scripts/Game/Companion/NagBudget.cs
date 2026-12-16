using System;
using Game.Moments;
using UI.Comms;

namespace Game.Companion
{
    /// <summary>
    /// Holds at most one waiting line and decides when it may speak: one line per interval, must-say lines
    /// skip the wait, a plain line never cuts one still held, and a line that cannot speak before it goes
    /// stale is dropped, never queued. A follow-up accepted with a line speaks when that line's hold ends,
    /// and the gap between lines then counts from it. A moment that must know its line showed rides with
    /// that waiting line: it is handed back only when the line is taken, and once no longer due the line drops.
    /// Reads the feel profile live, so tuning applies mid-playtest. Times are unscaled seconds, passed in.
    /// </summary>
    public sealed class NagBudget
    {
        private readonly CompanionFeelProfile feel;
        private float lastSpokenAt = float.NegativeInfinity;
        private float heldUntil = float.NegativeInfinity;
        private CommMessage? waiting;
        private bool waitingMustSay;
        private float offeredAt;
        private CommMessage? waitingFollowUp;
        private IHeardMoment waitingHeard;
        private CommMessage? armed;
        private float armedDueAt;

        public NagBudget(CompanionFeelProfile feel)
        {
            if (!feel) throw new ArgumentNullException(nameof(feel));
            this.feel = feel;
        }

        public void Offer(CommMessage line, bool mustSay, float now, CommMessage? followUp,
            IHeardMoment heard = null)
        {
            if (!mustSay && (now - lastSpokenAt < feel.MinLineIntervalSeconds || now < heldUntil ||
                    waiting != null && waitingMustSay))
                return;
            waiting = line;
            waitingMustSay = mustSay;
            offeredAt = now;
            waitingFollowUp = followUp;
            waitingHeard = heard;
        }

        public bool TryTake(float now, bool canSpeak, out CommMessage line, out IHeardMoment heard)
        {
            line = default;
            heard = null;
            if (armed != null && now >= armedDueAt)
            {
                line = armed.Value;
                armed = null;
                Spoke(line, now);
                return true;
            }

            if (waiting == null) return false;
            if (now - offeredAt > feel.StaleSeconds || waitingHeard != null && !waitingHeard.StillDue)
            {
                waiting = null;
                waitingFollowUp = null;
                waitingHeard = null;
                return false;
            }

            if (!canSpeak) return false;

            line = waiting.Value;
            heard = waitingHeard;
            var followUp = waitingFollowUp;
            waiting = null;
            waitingFollowUp = null;
            waitingHeard = null;
            armed = followUp;
            if (followUp != null)
                armedDueAt = now + feel.HoldFor(line.Plain);
            Spoke(line, now);
            return true;
        }

        public void DropUnspoken()
        {
            waiting = null;
            waitingFollowUp = null;
            waitingHeard = null;
            armed = null;
        }

        private void Spoke(CommMessage line, float now)
        {
            lastSpokenAt = now;
            heldUntil = now + feel.HoldFor(line.Plain);
        }
    }
}
