using Balance;
using Movement;
using Ships.Command;
using Ships.Mods;
using Ships.Status;
using UnityEngine;
using Ships.Presentation;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// Nightshade's kit: no impulse, a window in which the ship is concealed, ended early by its own
    /// first shot. Concealment is one flag on the ship's lock channel, raised as an event, so every
    /// lock and seeker on the ship lets go on the step it starts. An exposed ship cannot stay concealed.
    /// Projectiles still hit; stealth hides the ship, it does not dodge, but it raises the cap and
    /// thrust like Overdrive so the ship can leave where it was last seen. It pays when it breaks a
    /// missile's track.
    /// Over the last moments of the window the hull tells that the ship is about to show. With Ambush,
    /// the ship's shots share a limited bonus damage budget from concealment until shortly after it shows. With Silent
    /// running the window counts only the time the pilot thrusts, under a hard cap on the time hidden;
    /// with Quiet ordnance only the primary weapon's shots break stealth.
    /// </summary>
    public sealed class Stealth : Keystone
    {
        private static readonly Color AmbushInk = new(.8f, .45f, 1f);

        [Tooltip("Seconds the ship stays concealed unless it fires first.")]
        [Stat, SerializeField] private float window = 3f;

        [Tooltip("Seconds before the window ends that the tell plays.")]
        [Stat, SerializeField, Min(0f)] private float tellLead = 0.4f;

        [Tooltip("Multiplier on the speed cap while concealed.")]
        [Stat, SerializeField] private float speedScale = 1.3f;

        [Tooltip("Multiplier on forward thrust while concealed; must lift drag-limited top speed past the raised cap.")]
        [Stat, SerializeField] private float thrustScale = 1.45f;

        [Tooltip("The Ambush keystone mod, whose holding makes the ship's shots hit harder as it leaves stealth.")]
        [SerializeField] private KeystoneMod ambush;

        [Tooltip("Maximum seconds after revealing that Ambush can grant bonus damage; 0 ends it on reveal, longer windows allow more time to spend the budget.")]
        [Stat, SerializeField, Min(0f)] private float ambushWindow = 1.5f;

        [Tooltip("Maximum damage multiplier per shot while Ambush has budget left; 1 adds no damage, 2 doubles a shot before the budget cap.")]
        [Stat, SerializeField, Min(1f)] private float ambushDamageScale = 2f;

        [Tooltip("Total extra damage available per stealth activation; 0 disables the bonus, higher values empower more shots.")]
        [Stat, SerializeField, Min(0f)] private float ambushBonusBudget = 45f;

        [Tooltip("The Silent running keystone mod, whose holding runs the window only while the pilot thrusts.")]
        [SerializeField] private KeystoneMod silentRunning;

        [Tooltip("With Silent running, the most seconds the ship stays concealed, thrusting or not.")]
        [Stat, SerializeField] private float silentRunningCap = 6f;

        [Tooltip("The Quiet ordnance keystone mod, whose holding lets ordnance fire without breaking stealth.")]
        [SerializeField] private KeystoneMod quietOrdnance;

        private bool concealed;
        private float ambushBudgetRemaining;
        private float thrustedFor;
        private float revealedAt = float.NegativeInfinity;

        public override string DisplayName => "Stealth";
        public float Window => window;
        public bool Telling => concealed && Left <= tellLead;
        public override bool Active => concealed;
        public override float SpeedScale => concealed ? speedScale : 1f;
        public override float ThrustScale => concealed ? thrustScale : 1f;
        public override float PeakSpeedScale => speedScale;
        public override float PeakThrustScale => thrustScale;

        // Concealment counts too: the shot that breaks stealth leaves before the reveal it causes.
        public bool Ambushing => Behaviours.Holds(ambush) && ambushBudgetRemaining > 0f && (concealed || SinceActivation - revealedAt < ambushWindow);
        public override float ShotDamageScale => Ambushing ? ambushDamageScale : 1f;
        public bool AmbushLingering => Ambushing && !concealed;

        public override Word? ShotWord => Ambushing ? new Word("AMBUSH", AmbushInk) : (Word?)null;

        public override float ClaimShotDamageScale(float baseDamage)
        {
            if (!Ambushing || baseDamage <= 0f) return 1f;
            var granted = Mathf.Min(baseDamage * (ambushDamageScale - 1f), ambushBudgetRemaining);
            ambushBudgetRemaining -= granted;
            return 1f + granted / baseDamage;
        }

        internal float ActiveRemaining => Active ? Mathf.Max(0f, Left) : 0f;
        internal float WindowThrustScale => thrustScale;
        internal float WindowSpeedScale => speedScale;
        internal float AmbushDamageScale => Behaviours.Holds(ambush) ? ambushDamageScale : 1f;
        internal bool BreaksConcealment(WeaponSlot slot) => !(slot == WeaponSlot.Secondary && Behaviours.Holds(quietOrdnance));

        public override void NotifyFired(WeaponSlot slot)
        {
            if (!concealed || (slot == WeaponSlot.Secondary && Behaviours.Holds(quietOrdnance))) return;
            Reveal();
        }

        protected override KeystoneEffect Activate(in Kinematics kinematics, Vector2? target)
        {
            if (Host.Lock.Trackers.Count > 0) CreditActivation();
            ambushBudgetRemaining = ambushBonusBudget;
            concealed = true;
            thrustedFor = 0f;
            Host.Lock.Conceal();
            return default;
        }

        protected override KeystoneEffect Sustain(in Kinematics kinematics, float dt, float baseMaxSpeed)
        {
            if (!concealed) return default;
            if (Host.Ship && Host.Ship.Status.Has(StatusEffect.Exposed))
            {
                Reveal();
                return default;
            }
            if (Thrusting) thrustedFor += dt;
            if (Left <= 0f) Reveal();
            return default;
        }

        // Seconds until the window ends, as the pilot flies now.
        private float Left => Behaviours.Holds(silentRunning)
            ? Mathf.Min(window - thrustedFor, silentRunningCap - SinceActivation)
            : window - SinceActivation;

        protected override void OnReset()
        {
            ambushBudgetRemaining = 0f;
            if (concealed) Reveal();
            revealedAt = float.NegativeInfinity;
        }

        private void Reveal()
        {
            concealed = false;
            revealedAt = SinceActivation;
            Host.Lock.Reveal();
        }
    }
}
