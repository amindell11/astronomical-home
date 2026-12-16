using System;
using System.Collections.Generic;
using Balance;
using Damage;
using Ships;
using Ships.Damage;
using Ships.Registry;
using Substrate;
using Utils;
using Combat.Projectiles;
using UnityEngine;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Ships.Mods;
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

        [Header("Arrival Nova")]
        [Tooltip("Combo key that fires a 360-degree pellet starburst wherever a Blink lands while this gun is loaded.")]
        [SerializeField] private ComboMod arrivalNova;
        [Tooltip("Number of pellets fired in a 360-degree starburst on Blink arrival. Range 4-48; higher values close the gaps in the ring and spend more damage per blink.")]
        [Stat, SerializeField, Min(4)] private int arrivalNovaPellets = 16;

        [Header("Flak Curtain")]
        [Tooltip("Behaviour key that replaces pellets with lingering flak clouds.")]
        [SerializeField] private WeaponBehaviourMod flakCurtain;
        [Tooltip("Pooled cloud left behind by each pellet when the flak curtain opens.")]
        [Stat, SerializeField] private FlakCloud flakCloud;
        [Tooltip("Closest curtain distance from the muzzle, in metres; increase to keep clouds further from the shooter.")]
        [Stat, SerializeField, Min(0f)] private float flakMinDistance = 4f;
        [Tooltip("Cloud lifetime in seconds. Longer holds the area closed for more time.")]
        [Stat, SerializeField, Min(0.01f)] private float flakDuration = 1.5f;

        [Tooltip("With Choke focus also held at 80 percent focus or more: radius multiplier of the single merged flak cloud. 1 matches a normal cloud; higher opens a wider, denser burst.")]
        [Stat, SerializeField, Min(1f)] private float chokeFlakRadiusScale = 2.15f;

        [Header("Dragonbreath Sweep")]
        [Tooltip("Behaviour key that swaps the pellet volley for a nose-anchored flame cone.")]
        [SerializeField] private WeaponBehaviourMod dragonbreathSweep;
        [Tooltip("Seconds each trigger pull keeps the flame burning. Longer burns sweep more space per shell; around 0.4 to 0.8 reads as a roar rather than a beam.")]
        [Stat, SerializeField, Min(0.05f)] private float dragonbreathDuration = 0.55f;
        [Tooltip("Reach of the flame cone from the muzzle in metres. Raising it lets the flame catch targets further out; around 8 to 12 keeps it a close-range weapon.")]
        [Stat, SerializeField, Min(0.5f)] private float dragonbreathRange = 9.5f;
        [Tooltip("Full width of the flame cone in degrees. Wider catches more targets per sweep but makes aim matter less.")]
        [Stat, SerializeField, Range(1f, 120f)] private float dragonbreathAngleDegrees = 46f;
        [Tooltip("With Choke focus held at 80 percent focus or more: full width of the narrowed blowtorch lance in degrees; its reach also stretches by the choke range multiplier.")]
        [Stat, SerializeField, Range(1f, 120f)] private float dragonbreathLanceAngleDegrees = 18f;
        [Tooltip("Damage per second to each target inside the cone, before damage mods. 90 over a 0.55 second burn is about 50 per target.")]
        [Stat, SerializeField, Min(0f)] private float dragonbreathDps = 90f;
        [Tooltip("Seconds an enemy missile must sit in the flame before it is destroyed. Lower makes the flame a stronger missile screen.")]
        [Stat, SerializeField, Min(0.01f)] private float dragonbreathMissileBurn = 0.05f;

        [Header("Choke Focus")]
        [Tooltip("Behaviour key that changes the trigger to hold-to-focus, release-to-fire.")]
        [SerializeField] private WeaponBehaviourMod chokeFocus;
        [Tooltip("Seconds to narrow the fan fully; larger values require holding the trigger longer.")]
        [Stat, SerializeField, Min(0.01f)] private float chokeFocusTime = 0.65f;
        [Tooltip("Full pellet fan width in degrees at the start of focus.")]
        [Stat, SerializeField, Range(0f, 90f)] private float chokeWideSpread = 28f;
        [Tooltip("Full pellet fan width in degrees when fully focused; smaller is tighter.")]
        [Stat, SerializeField, Range(0f, 90f)] private float chokeTightSpread = 4f;
        [Tooltip("Travel range multiplier at 80 percent focus or more; 1 leaves range unchanged.")]
        [Stat, SerializeField, Min(1f)] private float chokeRangeScale = 1.55f;
        [Tooltip("Maximum breakable asteroid mass in kg a focused pellet can pierce once; larger admits bigger rocks.")]
        [Stat, SerializeField, Min(0f)] private float maxPierceAsteroidMass = 150f;

        private const float FocusedThreshold = 0.8f;
        private const float PointBlank = 1.2f;
        private const float FlameFadeSeconds = 0.15f;

        private readonly HashSet<IDamageable> burned = new();
        private readonly Dictionary<Missile, float> missileExposure = new();
        private Collider[] flameBuffer = new Collider[64];
        private IProjectileService burnProjectiles;
        private float burnDamageFactor;

        public bool ChokeFocusing { get; private set; }
        public float ChokeFocusProgress { get; private set; }
        public float ChokeSpread => Mathf.Lerp(chokeWideSpread, chokeTightSpread, ChokeFocusProgress);
        public bool DragonbreathActive => DragonbreathRemaining > 0f;
        public float DragonbreathRemaining { get; private set; }
        public float DragonbreathRange { get; private set; }
        public float DragonbreathHalfAngle { get; private set; }
        public float DragonbreathIntensity => Mathf.Clamp01(DragonbreathRemaining / FlameFadeSeconds);
        public float ChokeFlakRadiusScale => chokeFlakRadiusScale;
        private bool Focused => chokeFocus && Behaviours.Holds(chokeFocus) && ChokeFocusProgress >= FocusedThreshold;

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

        /// <summary>An Arrival Nova starburst left from this point.</summary>
        public event Action<Vector3> ArrivalNovaFired;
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
            if (!DragonbreathActive) return;
            var dt = Mathf.Min(Time.fixedDeltaTime, DragonbreathRemaining);
            DragonbreathRemaining -= dt;
            Burn(dt);
            if (!DragonbreathActive) EndBurn();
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

        public override void DropHold()
        {
            base.DropHold();
            ChokeFocusing = false;
            ChokeFocusProgress = 0f;
        }

        protected override void Prime(Laser pellet)
        {
            if (Focused)
                pellet.TuneFlight(1f, chokeRangeScale, 1f, maxPierceAsteroidMass);
        }

        public override bool CanFire() => !DragonbreathActive && base.CanFire();

        public override void Reset()
        {
            base.Reset();
            ChokeFocusing = false;
            ChokeFocusProgress = 0f;
            StopBurn();
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            if (!TrySpendFireConditions()) return null;

            if (dragonbreathSweep && Behaviours.Holds(dragonbreathSweep))
            {
                Ignite(projectiles);
                InvokeOnFire();
                return null;
            }

            var muzzle = Muzzles[0];
            var blast = Behaviours.Holds(stoppingPower) ? new PelletBlast(stoppingShove) : null;
            if (blast != null) blast.Landed += (point, count) => PelletLanded?.Invoke(point, count);
            Laser first = null;
            var half = (chokeFocus && Behaviours.Holds(chokeFocus) ? ChokeSpread : spreadDegrees) * 0.5f;
            var flak = flakCurtain && Behaviours.Holds(flakCurtain);
            var merged = flak && Focused;
            var reach = merged ? Range * chokeRangeScale : Range;
            var distance = Mathf.Clamp(Vector3.Distance(GamePlane.WorldPointOnPlane(targetPoint), FireOrigin), flakMinDistance, reach);
            var shots = merged ? 1 : pellets;
            var last = shots - 1;
            for (var i = 0; i < shots; i++)
            {
                var yaw = last <= 0 ? 0f : Mathf.Lerp(-half, half, i / (float)last);
                var pellet = Launch(muzzle, targetPoint, projectiles, yaw, merged ? pellets : 1f);
                if (flak) pellet.ArmFlak(flakCloud, distance, flakDuration, merged ? chokeFlakRadiusScale : 1f);
                if (blast != null) ((Pellet)pellet).JoinBlast(blast);
                if (!first) first = pellet;
            }
            InvokeOnFire();
            return first;
        }

        // Spends one shell, like a trigger pull, and claims each pellet's damage the same way.
        public override void OnKeystoneArrived(Vector3 arrivalPosition, IProjectileService projectiles)
        {
            if (!arrivalNova || !Behaviours.Holds(arrivalNova) || projectiles == null) return;
            if (!TrySpendFireConditions()) return;

            var muzzle = Muzzles[0];
            var step = 360f / arrivalNovaPellets;
            for (var i = 0; i < arrivalNovaPellets; i++)
            {
                var rotation = Quaternion.AngleAxis(step * i, GamePlane.Normal) * muzzle.rotation;
                LaunchFrom(arrivalPosition, rotation,
                    arrivalPosition + GamePlane.WorldDirOnPlane(rotation * Vector3.up) * Range, projectiles);
            }

            ArrivalNovaFired?.Invoke(arrivalPosition);
            InvokeOnFire();
        }

        private void Ignite(IProjectileService projectiles)
        {
            var lance = Focused;
            burnProjectiles = projectiles;
            burnDamageFactor = ClaimShotDamageFactor(dragonbreathDps * dragonbreathDuration, out _);
            DragonbreathRemaining = dragonbreathDuration;
            DragonbreathRange = lance ? dragonbreathRange * chokeRangeScale : dragonbreathRange;
            DragonbreathHalfAngle = (lance ? dragonbreathLanceAngleDegrees : dragonbreathAngleDegrees) * 0.5f;
            missileExposure.Clear();
        }

        private void Burn(float dt)
        {
            var origin = FireOrigin;
            var forward = FireDirection;
            var attacker = shooter as Ship;
            var team = attacker ? attacker.teamNumber : int.MinValue;
            var attackerId = shooter?.Id ?? ShipId.Invalid;
            var ownBody = shooter?.Body;
            var mask = LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid, LayerIds.Missile);
            var count = Physics.OverlapSphereNonAlloc(origin, DragonbreathRange, flameBuffer, mask, QueryTriggerInteraction.Collide);
            while (count == flameBuffer.Length)
            {
                Array.Resize(ref flameBuffer, flameBuffer.Length * 2);
                count = Physics.OverlapSphereNonAlloc(origin, DragonbreathRange, flameBuffer, mask, QueryTriggerInteraction.Collide);
            }

            burned.Clear();
            for (var i = 0; i < count; i++)
            {
                var collider = flameBuffer[i];
                if (ownBody && collider.attachedRigidbody == ownBody) continue;
                if (!DamageableColliders.TryGet(collider, out var target) || burned.Contains(target)) continue;
                if (!InFlame(collider, origin, forward, out var point)) continue;
                burned.Add(target);
                var info = new DamageInfo(dragonbreathDps * burnDamageFactor * dt, DamageKind.Laser, attackerId,
                    0f, Vector3.zero, point, attacker: attacker ? attacker : null);

                var hull = target as DamageController;
                if (hull)
                {
                    if (hull.Ship && hull.Ship != attacker && hull.Ship.teamNumber != team) hull.TakeDamage(info);
                    continue;
                }
                var missile = target as Missile;
                if (missile)
                {
                    BurnMissile(missile, info, dt, team);
                    continue;
                }
                if (target is Asteroids.AsteroidDamage || collider.gameObject.layer == LayerIds.Ship)
                    target.TakeDamage(info);
            }
        }

        private void BurnMissile(Missile missile, in DamageInfo info, float dt, int team)
        {
            if (!missile.gameObject.activeSelf || missile.Dead || missile.Shooter == shooter) return;
            var owner = missile.Shooter as Ship;
            if (owner && owner.teamNumber == team) return;
            missileExposure.TryGetValue(missile, out var time);
            time += dt;
            missileExposure[missile] = time;
            if (time < dragonbreathMissileBurn) return;
            missileExposure.Remove(missile);
            missile.TakeDamage(info);
        }

        // Generous on close hulls: any of the nearest point or the body centre inside the cone counts.
        private bool InFlame(Collider collider, Vector3 origin, Vector3 forward, out Vector3 point)
        {
            var mesh = collider as MeshCollider;
            point = GamePlane.WorldPointOnPlane(mesh && !mesh.convex ? collider.bounds.ClosestPoint(origin) : collider.ClosestPoint(origin));
            var toPoint = point - origin;
            if (toPoint.magnitude > DragonbreathRange) return false;
            if (toPoint.magnitude <= PointBlank) return true;
            if (Vector3.Angle(forward, toPoint) <= DragonbreathHalfAngle) return true;
            var toCentre = GamePlane.WorldPointOnPlane(collider.bounds.center) - origin;
            return toCentre.magnitude <= DragonbreathRange && Vector3.Angle(forward, toCentre) <= DragonbreathHalfAngle;
        }

        private void EndBurn()
        {
            if (flakCurtain && Behaviours.Holds(flakCurtain) && flakCloud && burnProjectiles != null)
                for (var side = -1; side <= 1; side++)
                {
                    var tip = FireOrigin + Quaternion.AngleAxis(side * DragonbreathHalfAngle, GamePlane.Normal) * FireDirection * DragonbreathRange;
                    var cloud = SimplePool<FlakCloud>.Get(flakCloud, tip, GamePlane.Rotation);
                    cloud.Begin(shooter, flakDuration, Damage * burnDamageFactor);
                    burnProjectiles.Register(cloud, cloud.ReturnToPoolImmediate);
                }
            StopBurn();
        }

        private void StopBurn()
        {
            DragonbreathRemaining = 0f;
            burnProjectiles = null;
            missileExposure.Clear();
            burned.Clear();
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
