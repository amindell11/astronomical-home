using System;
using Balance;
using Combat.Projectiles;
using Damage;
using Movement;
using Ships.Command;
using Ships.Mods;
using Ships.Status;
using UnityEngine;
using Ships.Presentation;
using Utils;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// Nightshade's concealment breaks locks and raises the ship's speed cap and thrust until it
    /// fires or the window ends. Exposure reveals it outside the dodge. Ambush budgets extra shot
    /// damage, Silent running counts thrust time under a cap, and Quiet ordnance lets secondary fire
    /// preserve concealment. Mirage Split replaces pilot activation with an elite escalation that
    /// forks the ship and a hologram while both vanish. Once they return, a hit on either hull
    /// reveals the real ship.
    /// </summary>
    public sealed class Stealth : Keystone
    {
        private static readonly Color AmbushInk = new(.8f, .45f, 1f);
        private const float MirageVanishSeconds = 0.5f;
        private const float MirageFireHoldSeconds = 0.5f;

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

        [Tooltip("Mirage Split keystone mod. While held, only elite escalation starts concealment and forks the ship from its hologram.")]
        [SerializeField] private KeystoneMod mirageSplit;

        [Tooltip("Required when Mirage Split is assigned. The hologram flies the other branch of the fork and shatters on enemy fire.")]
        [SerializeField] private CloakDecoy decoyPrefab;

        [Tooltip("Required when Mirage Split is assigned. The hologram detonates this ion blast when an enemy hit shatters it.")]
        [Stat, SerializeField] private IonBlast decoyIonBlastPrefab;

        [Tooltip("Degrees the real ship and the hologram each peel away from the heading at the split. 5 is a narrow fork, 75 a wide one.")]
        [Stat, SerializeField, Range(5f, 75f)] private float mirageSplitAngleDegrees = 35f;

        [Tooltip("Seconds for the hologram to settle onto its heading and the real ship to take the split kick. 0 snaps the hologram across and skips the kick.")]
        [Stat, SerializeField, Min(0f)] private float mirageSplitKickSeconds = 0.25f;

        [Tooltip("Total impulse, in newton-seconds, applied to the real ship along its split heading. 0 leaves it unpushed; higher kicks a given mass faster.")]
        [Stat, SerializeField, Min(0f)] private float mirageSplitImpulse = 600f;

        [Tooltip("Slowest speed, in meters per second, the hologram cruises at. Higher makes a slow ship still leave a fast clone.")]
        [Stat, SerializeField, Min(0f)] private float mirageDecoyMinSpeed = 12f;

        private bool concealed;
        private float ambushBudgetRemaining;
        private float thrustedFor;
        private float revealedAt = float.NegativeInfinity;
        private CloakDecoy activeDecoy;
        private float mirageKickRemaining;
        private Vector2 mirageKickDir;
        private StealthVeil veil;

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

        public bool HasMirage => mirageSplit && Behaviours.Holds(mirageSplit);
        public bool Miraging => concealed && HasMirage;
        internal bool Vanishing => Miraging && SinceActivation < MirageVanishSeconds;
        protected override bool AcceptsPilotActivation => !HasMirage;
        internal override bool HoldsFire => HasMirage && SinceActivation < MirageVanishSeconds + MirageFireHoldSeconds;
        internal override bool LetsShotsPass => Vanishing;
        public override bool BlocksEffects => Vanishing;
        internal CloakDecoy ActiveDecoy => activeDecoy;

        public override bool Blocks(in DamageInfo hit) => Vanishing &&
            hit.Kind is not (DamageKind.Collision or DamageKind.FixedCoverCollision or DamageKind.HarpoonSlam);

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

        private void Awake()
        {
            veil = GetComponent<StealthVeil>();
            if (mirageSplit && (!decoyPrefab || !decoyIonBlastPrefab || !veil))
                throw new InvalidOperationException($"{name} needs a decoy, an ion blast, and a stealth veil for Mirage Split.");
        }

        public override void NotifyFired(WeaponSlot slot)
        {
            if (!concealed || !BreaksConcealment(slot)) return;
            Reveal();
        }

        public override void NotifyDamaged(AppliedDamage hit)
        {
            if (!Miraging || Vanishing) return;
            if (hit.Hull <= 0f && hit.Shield <= 0f) return;
            Reveal();
        }

        internal void TriggerMirage(in Kinematics kinematics)
        {
            if (!Host.Ship || Host.Projectiles == null)
                throw new InvalidOperationException($"{name} needs a ship and a projectile service to start Mirage Split.");
            DismissDecoy();
            Commit(in kinematics, null);

            var sign = UnityEngine.Random.value < 0.5f ? 1 : -1;
            var splitAngle = sign * mirageSplitAngleDegrees;
            var decoyHeading = Quaternion.Euler(0f, 0f, -splitAngle) * kinematics.Forward;
            mirageKickDir = Quaternion.Euler(0f, 0f, splitAngle) * kinematics.Forward;
            mirageKickRemaining = mirageSplitKickSeconds;
            var cruise = (Vector2)decoyHeading * Mathf.Max(mirageDecoyMinSpeed, kinematics.Speed);
            var ship = Host.Ship;
            activeDecoy = SimplePool<CloakDecoy>.Get(decoyPrefab, ship.transform.position, ship.transform.rotation);
            Host.Projectiles.Register(activeDecoy, activeDecoy.ReturnToPoolImmediate);
            activeDecoy.Launch(ship, Host.Projectiles, decoyIonBlastPrefab, Host.Radius, veil.MirageHull,
                kinematics.vel, cruise, -splitAngle, mirageSplitKickSeconds, OnDecoyEnded);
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
            if (!Vanishing)
            {
                if (Host.Ship && Host.Ship.Status.Has(StatusEffect.Exposed))
                {
                    Reveal();
                    return default;
                }
                if (Thrusting) thrustedFor += dt;
                if (Left <= 0f) Reveal();
            }
            if (mirageKickRemaining <= 0f) return default;
            var slice = Mathf.Min(dt, mirageKickRemaining);
            mirageKickRemaining -= slice;
            return mirageKickDir * (mirageSplitImpulse * (slice / mirageSplitKickSeconds));
        }

        // Seconds until the window ends, as the pilot flies now.
        private float Left
        {
            get
            {
                var elapsed = HasMirage ? Mathf.Max(0f, SinceActivation - MirageVanishSeconds) : SinceActivation;
                return Behaviours.Holds(silentRunning)
                    ? Mathf.Min(window - thrustedFor, silentRunningCap - elapsed)
                    : window - elapsed;
            }
        }

        protected override void OnReset()
        {
            ambushBudgetRemaining = 0f;
            if (concealed) Reveal();
            revealedAt = float.NegativeInfinity;
        }

        private void OnDisable()
        {
            if (Miraging) Reveal();
        }

        private void OnDecoyEnded(bool shattered)
        {
            activeDecoy = null;
            if (shattered) Reveal();
        }

        private void Reveal()
        {
            concealed = false;
            revealedAt = SinceActivation;
            DismissDecoy();
            Host.Lock.Reveal();
        }

        private void DismissDecoy()
        {
            if (activeDecoy) activeDecoy.ReturnToPoolImmediate();
            mirageKickRemaining = 0f;
        }
    }
}
