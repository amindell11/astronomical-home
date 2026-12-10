using System;
using Balance;
using Substrate;
using Utils;
using Combat.Projectiles;
using UnityEngine;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate.Services.Projectiles;

namespace Combat.Weapons.Arsenal
{
    /// <summary>Short-range spread gun: one trigger pull fans its pellets across a cone and spends one shell.</summary>
    public class Scatterguns : WeaponBase<Laser>
    {
        [Header("Spread")]
        [Tooltip("Pellets per trigger pull.")]
        [Stat, SerializeField, Min(1)] private int pellets = 8;
        [Tooltip("Full width of the fan.")]
        [Stat, SerializeField, Range(0f, 90f)] private float spreadDegrees = 20f;

        [Header("AI Firing")]
        [Tooltip("Max distance at which an AI gunner will open fire.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 12f;
        [Tooltip("Max aim error (degrees) at which an AI gunner will open fire.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 10f;
        [Tooltip("Distance an AI pilot carrying this weapon holds from its target.")]
        [Stat, SerializeField, Min(0f)] private float holdRange = 8f;

        [Header("Stopping Power")]
        [SerializeField] private WeaponBehaviourMod stoppingPower;
        [Tooltip("With Stopping power held: extra impulse (N·s) per pellet, times how many of the pull's pellets have landed on that body so far.")]
        [Stat, SerializeField, Min(0f)] private float stoppingShove = 150f;

        [Header("Flak Curtain")]
        [Tooltip("Behaviour key that replaces pellets with lingering flak clouds.")]
        [SerializeField] private WeaponBehaviourMod flakCurtain;
        [Tooltip("Pooled cloud left behind by each pellet when the flak curtain opens.")]
        [SerializeField] private FlakCloud flakCloud;
        [Tooltip("Closest curtain distance from the muzzle, in metres; increase to keep clouds further from the shooter.")]
        [SerializeField, Min(0f)] private float flakMinDistance = 4f;
        [Tooltip("Cloud lifetime in seconds. Longer holds the area closed for more time.")]
        [SerializeField, Min(0.01f)] private float flakDuration = 1.5f;

        [Header("Breech Kick")]
        [Tooltip("Behaviour key that gives each shot a backward recoil burst.")]
        [SerializeField] private WeaponBehaviourMod breechKick;
        [Tooltip("Backward impulse in N·s per shot. Dividing by hull mass gives the velocity change in m/s.")]
        [SerializeField, Min(0f)] private float breechRecoil = 4500f;
        [Tooltip("Seconds before flight assist brakes the recoil drift; increase for a longer coast.")]
        [SerializeField, Min(0f)] private float breechAssistPause = 0.35f;
        [Tooltip("Seconds thrust and strafe are stalled after firing. Keep short to let the pilot regain control.")]
        [SerializeField, Min(0f)] private float breechThrustStall = 0.05f;

        [Header("Choke Focus")]
        [Tooltip("Behaviour key that changes the trigger to hold-to-focus, release-to-fire.")]
        [SerializeField] private WeaponBehaviourMod chokeFocus;
        [Tooltip("Seconds to narrow the fan fully; larger values require holding the trigger longer.")]
        [SerializeField, Min(0.01f)] private float chokeFocusTime = 0.65f;
        [Tooltip("Full pellet fan width in degrees at the start of focus.")]
        [SerializeField, Range(0f, 90f)] private float chokeWideSpread = 28f;
        [Tooltip("Full pellet fan width in degrees when fully focused; smaller is tighter.")]
        [SerializeField, Range(0f, 90f)] private float chokeTightSpread = 4f;
        [Tooltip("Travel range multiplier at 80 percent focus or more; 1 leaves range unchanged.")]
        [SerializeField, Min(1f)] private float chokeRangeScale = 1.55f;
        [Tooltip("Maximum breakable asteroid mass in kg a focused pellet can pierce once; larger admits bigger rocks.")]
        [SerializeField, Min(0f)] private float maxPierceAsteroidMass = 150f;

        private float stallLeft;
        private float assistLeft;
        private float capBoost;
        private int capSteps;
        public override bool StallsThrusters => stallLeft > 0f;
        public override bool PausesFlightAssist => assistLeft > 0f;
        public override float SpeedCapBoost => capSteps > 0 ? capBoost : 0f;
        public bool ChokeFocusing { get; private set; }
        public float ChokeFocusProgress { get; private set; }
        public float ChokeSpread => Mathf.Lerp(chokeWideSpread, chokeTightSpread, ChokeFocusProgress);
        public event Action BreechKicked;

        [Header("Conditions")]
        [Stat, SerializeField] private Rounds rounds;
        [Stat, SerializeField] private Cooldown cooldown;

        public override FirePattern FirePattern => FirePattern.Single;
        public override float ProjectileSpeed => projectilePrefab.LaserSpeed;
        public override float FireRange => fireDistance;
        public override float? HoldRange => holdRange;
        public Rounds Rounds => rounds;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public float Damage => projectilePrefab.Damage;
        public float Range => projectilePrefab.MaxDistance;
        public int Pellets => pellets;
        public float SpreadDegrees => spreadDegrees;

        /// <summary>With Stopping power held, per pellet landing: the point, and how many of the pull's pellets that body has taken.</summary>
        public event Action<Vector3, int> PelletLanded;
        public float? ShotsPerSecond =>
            cooldown && cooldown.SecondsBetweenShots > 0f ? 1f / cooldown.SecondsBetweenShots : (float?)null;

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
            if (flakCloud) SimplePool<FlakCloud>.Warm(flakCloud);
        }

        private void FixedUpdate()
        {
            stallLeft = Mathf.Max(0f, stallLeft - Time.fixedDeltaTime);
            assistLeft = Mathf.Max(0f, assistLeft - Time.fixedDeltaTime);
            if (capSteps > 0) capSteps--;
        }

        public override void HandleTrigger(in WeaponCommand cmd, IProjectileService projectiles)
        {
            if (!chokeFocus || !Behaviours.Holds(chokeFocus))
            {
                ChokeFocusing = false;
                ChokeFocusProgress = 0f;
                base.HandleTrigger(in cmd, projectiles);
                return;
            }

            if (cmd.held)
            {
                if (!CanFire()) return;
                ChokeFocusing = true;
                ChokeFocusProgress = Mathf.Clamp01(ChokeFocusProgress + Time.fixedDeltaTime / chokeFocusTime);
                return;
            }
            if (ChokeFocusing) Fire(cmd.targetPoint, projectiles);
            ChokeFocusing = false;
            ChokeFocusProgress = 0f;
        }

        protected override void Prime(Laser pellet)
        {
            if (chokeFocus && Behaviours.Holds(chokeFocus) && ChokeFocusProgress >= 0.8f)
                pellet.TuneFlight(1f, chokeRangeScale, 1f, maxPierceAsteroidMass);
        }

        public override void Reset()
        {
            base.Reset();
            ChokeFocusing = false;
            ChokeFocusProgress = stallLeft = assistLeft = capBoost = 0f;
            capSteps = 0;
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            if (!TrySpendFireConditions()) return null;

            var muzzle = Muzzles[0];
            var blast = Behaviours.Holds(stoppingPower) ? new PelletBlast(stoppingShove) : null;
            if (blast != null) blast.Landed += (point, count) => PelletLanded?.Invoke(point, count);
            Laser first = null;
            var half = (chokeFocus && Behaviours.Holds(chokeFocus) ? ChokeSpread : spreadDegrees) * 0.5f;
            var flak = flakCurtain && Behaviours.Holds(flakCurtain);
            var distance = Mathf.Clamp(Vector3.Distance(GamePlane.WorldPointOnPlane(targetPoint), FireOrigin), flakMinDistance, Range);
            var last = pellets - 1;
            for (var i = 0; i < pellets; i++)
            {
                var yaw = last <= 0 ? 0f : Mathf.Lerp(-half, half, i / (float)last);
                var pellet = Launch(muzzle, targetPoint, projectiles, yaw);
                if (flak) pellet.ArmFlak(flakCloud, distance, flakDuration);
                if (blast != null) ((Pellet)pellet).JoinBlast(blast);
                if (!first) first = pellet;
            }

            if (breechKick && Behaviours.Holds(breechKick))
            {
                var body = shooter?.Body;
                if (body)
                {
                    body.AddForce(-FireDirection * breechRecoil, ForceMode.Impulse);
                    stallLeft = breechThrustStall;
                    assistLeft = breechAssistPause;
                    capBoost = breechRecoil / body.mass;
                    capSteps = 2;
                }
                BreechKicked?.Invoke();
            }
            InvokeOnFire();
            return first;
        }

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        public override bool HoldTrigger(TargetingContext context) =>
            Rounds && Rounds.CanFire() && InEnvelope(in context)
            && (!ChokeFocusing || ChokeFocusProgress < 1f);

        internal float BaseDamage => Damage * BaseShotDamageFactor * pellets;
        internal float FireAngleTolerance => fireAngleTolerance;
        internal Cooldown CooldownCondition => cooldown;
    }
}
