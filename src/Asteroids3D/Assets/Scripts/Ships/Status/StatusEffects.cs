using System;
using UnityEngine;

namespace Ships.Status
{
    // Values index the timers; append new effects at the end.
    public enum StatusEffect
    {
        Stunned = 0,
        WeaponsJammed = 1,
        EnginesOut = 2,
        Suppressed = 3,
        Stalled = 4,
        Exposed = 5,
    }

    /// <summary>
    /// Timed effects other ships put on this one. Movement, the weapons and the keystone read the
    /// Can* gates; the ship advances the clock each fixed step, never <c>Time.time</c>, so effects
    /// replay identically across arenas like the keystone's cooldown. Re-applying an effect keeps
    /// whichever timer ends later. A diminishing effect remembers its last application, so a repeat
    /// within the window lasts less. Slam vulnerability is a separate timer that scales asteroid
    /// collision damage until it ends. A separate attribution window credits the shooter,
    /// even when the pull does not increase damage. A thrust-drag window scales engine
    /// output until it ends.
    /// </summary>
    public sealed class StatusEffects
    {
        private const int Count = 6;

        private readonly float[] endsAt = new float[Count];
        private readonly float[] lastApplied = new float[Count];
        private float clock;
        private float slamEndsAt = float.NegativeInfinity;
        private float slamMultiplier = 1f;
        private Ship slamAttacker;
        private float slamCreditEndsAt = float.NegativeInfinity;
        private float thrustDragEndsAt = float.NegativeInfinity;
        private float thrustDragScale = 1f;

        public StatusEffects()
        {
            ForgetApplications();
        }

        public bool Has(StatusEffect effect) => clock < endsAt[(int)effect];

        public float Remaining(StatusEffect effect) => Mathf.Max(0f, endsAt[(int)effect] - clock);

        public bool CanThrust => !Has(StatusEffect.Stunned) && !Has(StatusEffect.EnginesOut) && !Has(StatusEffect.Stalled);

        public bool CanTurn => !Has(StatusEffect.Stunned) && !Has(StatusEffect.Stalled);

        public bool CanFire => !Has(StatusEffect.Stunned) && !Has(StatusEffect.WeaponsJammed) && !Has(StatusEffect.Stalled);

        public bool CanLock => CanFire;

        public bool CanKeystone => !Has(StatusEffect.Stunned) && !Has(StatusEffect.Suppressed) && !Has(StatusEffect.Stalled);

        public bool CanRegenShield => !Has(StatusEffect.Stalled);

        public bool Slowed => Has(StatusEffect.Suppressed);

        public float SlamDamageScale => clock < slamEndsAt ? slamMultiplier : 1f;
        public Ship SlamAttacker => clock < slamCreditEndsAt && slamAttacker ? slamAttacker : null;
        public float ThrustScale => clock < thrustDragEndsAt ? thrustDragScale : 1f;

        public void Apply(StatusEffect effect, float seconds)
        {
            if (!(seconds > 0f))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, $"A {effect} effect lasts a positive time.");
            var index = (int)effect;
            endsAt[index] = Mathf.Max(endsAt[index], clock + seconds);
        }

        public void ApplyDiminishing(StatusEffect effect, float seconds, float repeatWindow, float repeatScale)
        {
            var index = (int)effect;
            var repeat = clock - lastApplied[index] < repeatWindow;
            lastApplied[index] = clock;
            Apply(effect, repeat ? seconds * repeatScale : seconds);
        }

        public void ApplySlamVulnerability(float multiplier, float seconds)
        {
            if (!(seconds > 0f))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Slam vulnerability lasts a positive time.");
            if (multiplier < 1f)
                throw new ArgumentOutOfRangeException(nameof(multiplier), multiplier, "Slam vulnerability multiplier must be at least 1.");
            slamMultiplier = clock < slamEndsAt ? Mathf.Max(slamMultiplier, multiplier) : multiplier;
            slamEndsAt = Mathf.Max(slamEndsAt, clock + seconds);
        }

        public void ApplySlamAttribution(Ship attacker, float seconds)
        {
            if (!(seconds > 0f))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Slam attribution lasts a positive time.");
            slamCreditEndsAt = slamAttacker == attacker ? Mathf.Max(slamCreditEndsAt, clock + seconds) : clock + seconds;
            slamAttacker = attacker;
        }

        public void ApplyThrustDrag(float scale, float seconds)
        {
            if (!(seconds > 0f))
                throw new ArgumentOutOfRangeException(nameof(seconds), seconds, "Thrust drag lasts a positive time.");
            if (scale < 0f || scale > 1f)
                throw new ArgumentOutOfRangeException(nameof(scale), scale, "Thrust drag scale is a fraction from 0 to 1.");
            thrustDragScale = clock < thrustDragEndsAt ? Mathf.Min(thrustDragScale, scale) : scale;
            thrustDragEndsAt = Mathf.Max(thrustDragEndsAt, clock + seconds);
        }

        public void Tick(float dt) => clock += dt;

        public void Clear()
        {
            clock = 0f;
            slamEndsAt = float.NegativeInfinity;
            slamMultiplier = 1f;
            slamAttacker = null;
            slamCreditEndsAt = float.NegativeInfinity;
            thrustDragEndsAt = float.NegativeInfinity;
            thrustDragScale = 1f;
            Array.Clear(endsAt, 0, Count);
            ForgetApplications();
        }

        private void ForgetApplications()
        {
            for (var i = 0; i < Count; i++)
                lastApplied[i] = float.NegativeInfinity;
        }
    }
}
