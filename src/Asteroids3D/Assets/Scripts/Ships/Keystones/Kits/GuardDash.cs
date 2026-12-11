using System;
using System.Collections.Generic;
using Balance;
using Combat.Projectiles;
using Damage;
using Movement;
using Ships.Mods;
using Ships.Status;
using Substrate;
using UnityEngine;
using Utils;
using Ships.Presentation;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// Vanguard's kit: a dash whose window drops every hit on the ship. With Riposte, each shot the
    /// guard drops fires back down the line it came in on, as the ship's own shot carrying the
    /// dropped damage. With Double dash, a fresh press soon after the dash fires a second one, and the
    /// cooldown starts from the second, or from when its chance runs out. Shock Counter discharges
    /// on the first blocked hit of each dash, shoving and jamming nearby enemies.
    /// </summary>
    public sealed class GuardDash : Dash
    {
        private static readonly Word RiposteWord = new("RIPOSTE", new Color(1f, .85f, .5f));

        [Tooltip("Seconds after activation during which every hit on the ship is dropped.")]
        [Stat, SerializeField] private float window = 0.4f;

        [Tooltip("The Riposte keystone mod, whose holding fires blocked shots back at their shooter.")]
        [SerializeField] private KeystoneMod riposte;

        [Tooltip("With Riposte, the shot a blocked hit fires back; it carries the blocked hit's damage.")]
        [SerializeField] private Laser riposteShot;

        [Tooltip("With Riposte, multiplies the returned shot's colour so it reads as Vanguard's.")]
        [SerializeField] private Color riposteTint = new(1f, 0.8f, 0.3f, 1f);

        [Tooltip("The Double dash keystone mod, whose holding lets the dash fire twice before its cooldown starts.")]
        [SerializeField] private KeystoneMod doubleDash;

        [Tooltip("With Double dash, seconds after the first dash during which a fresh press fires the second.")]
        [Stat, SerializeField] private float doubleDashWindow = 3f;

        [Tooltip("The Shock counter keystone mod; its first blocked hit each dash discharges a radial shove and weapon jam.")]
        [SerializeField] private KeystoneMod shockCounter;

        [Tooltip("Shock counter's reach in world units. Larger radii catch more distant enemies; positive values only.")]
        [Stat, SerializeField, Min(0.01f)] private float shockCounterRadius = 11f;

        [Tooltip("Maximum outward impulse in N*s at the discharge centre, falling to zero at the radius. Raise for a stronger shove.")]
        [Stat, SerializeField, Min(0f)] private float shockCounterImpulse = 7000f;

        [Tooltip("Maximum added outward speed in units per second per discharge. Lower values limit the kick on light ships.")]
        [Stat, SerializeField, Min(0f)] private float shockCounterMaxKnockbackSpeed = 12f;

        [Tooltip("Seconds enemy weapons remain jammed after a discharge. Longer durations deny firing and locking for longer.")]
        [Stat, SerializeField, Min(0.01f)] private float shockCounterJamSeconds = 1.5f;

        private readonly Collider[] counterHulls = new Collider[128];
        private readonly HashSet<Ship> counterEnemies = new();
        private int shockCounterActivation;

        // The first dash fired with Double dash: pending until the press is released, then armed.
        private bool secondPending;
        private bool secondArmed;

        public override string DisplayName => "Dash";
        public float Window => window;
        public bool Guarding => SinceActivation < window;
        public int Ripostes { get; private set; }
        public int ShockCounters { get; private set; }
        public event Action<Vector3, float> ShockCountered;

        public override bool Active => Guarding;
        public override bool FollowUpOpen => secondPending || secondArmed;
        public override int Charges => Behaviours.Holds(doubleDash) ? 2 : 1;

        public override bool Blocks(in DamageInfo hit) => Guarding;

        public override bool BlocksEffects => Guarding;

        public override void NotifyBlocked(DamageInfo hit)
        {
            if (!Guarding) return;
            CreditActivation();
            if (Behaviours.Holds(riposte)) Riposte(in hit);
            if (Behaviours.Holds(shockCounter) && shockCounterActivation != Activations) DischargeCounter();
        }

        public override void NotifyEffectBlocked()
        {
            if (Guarding) CreditActivation();
        }

        protected override KeystoneEffect Activate(in Kinematics kinematics, Vector2? target)
        {
            secondPending = !secondArmed && Behaviours.Holds(doubleDash);
            secondArmed = false;
            return base.Activate(in kinematics, target);
        }

        // The press that dashed can stay held past its step, so only a press after a release fires the second.
        protected override KeystoneEffect Idle(in Kinematics kinematics, float input)
        {
            if (!secondPending || input != 0f) return default;
            secondPending = false;
            secondArmed = true;
            ShortenCooldown(0f);
            return default;
        }

        // Step tests the press before Sustain, so the chance closes a step early, on the window's last step.
        protected override KeystoneEffect Sustain(in Kinematics kinematics, float dt, float baseMaxSpeed)
        {
            if ((!secondPending && !secondArmed) || SinceActivation + dt < doubleDashWindow) return default;
            secondPending = false;
            secondArmed = false;
            RestartCooldown();
            return default;
        }

        protected override void OnReset()
        {
            Ripostes = 0;
            ShockCounters = 0;
            shockCounterActivation = 0;
            secondPending = false;
            secondArmed = false;
        }

        private void DischargeCounter()
        {
            shockCounterActivation = Activations;
            ShockCounters++;
            var center = GamePlane.WorldPointOnPlane(Body.worldCenterOfMass);
            counterEnemies.Clear();
            var count = Physics.OverlapSphereNonAlloc(center, shockCounterRadius, counterHulls,
                1 << LayerIds.Ship, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!TryEnemy(counterHulls[i], out var enemy) || !counterEnemies.Add(enemy)) continue;
                var body = enemy.Rigidbody;
                var outward = GamePlane.WorldPointOnPlane(body.worldCenterOfMass) - center;
                var distance = outward.magnitude;
                if (distance > shockCounterRadius) continue;
                var impulse = Mathf.Min(shockCounterImpulse * (1f - distance / shockCounterRadius),
                    body.mass * shockCounterMaxKnockbackSpeed);
                body.AddForce(outward.normalized * impulse, ForceMode.Impulse);
                enemy.Status.Apply(StatusEffect.WeaponsJammed, shockCounterJamSeconds);
                Pop(new Word("JAMMED", StatusTint.Jammed), body.worldCenterOfMass);
            }
            ShockCountered?.Invoke(center, shockCounterRadius);
        }

        // A blast's or a collision's velocity points away from its source, not back along a shot.
        private void Riposte(in DamageInfo hit)
        {
            if (hit.Kind is DamageKind.Collision or DamageKind.HarpoonSlam or DamageKind.ConcussionWave || !hit.AttackerId.IsValid) return;
            var back = -GamePlane.WorldDirOnPlane(hit.HitVelocity);
            if (back.sqrMagnitude < 1e-6f) return;
            if (Host.Shooter == null || Host.Projectiles == null)
                throw new InvalidOperationException($"{name} holds Riposte on a host that fires nothing.");

            back.Normalize();
            var from = GamePlane.WorldPointOnPlane(hit.HitPoint);
            var shot = SimplePool<Laser>.Get(riposteShot, from, GamePlane.PlanePose(GamePlane.Normal, back));
            shot.Initialize(Host.Shooter);
            shot.SetDamageScale(hit.Amount / shot.Damage);
            shot.Paint(riposteTint);
            shot.PopOnHit(RiposteWord);
            Host.Projectiles.Register(shot, shot.ReturnToPoolImmediate);
            shot.Launch(back, from + back);
            Ripostes++;
        }
    }
}
