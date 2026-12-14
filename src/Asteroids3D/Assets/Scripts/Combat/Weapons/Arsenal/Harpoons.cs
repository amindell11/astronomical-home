using System;
using System.Collections.Generic;
using Balance;
using Combat.Projectiles;
using Combat.Tethers;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Damage;
using Ships;
using Ships.Presentation;
using Ships.Status;
using Substrate;
using Substrate.Services.Projectiles;
using UnityEngine;

namespace Combat.Weapons.Arsenal
{
    public enum HarpoonMode { Yank, Whip, Pin, Trawl }

    public readonly struct TetherVisualState
    {
        public readonly bool Active;
        public readonly Vector3 From;
        public readonly Vector3 To;
        public readonly float Tension;
        public readonly bool IsBeacon;

        public TetherVisualState(bool active, Vector3 from, Vector3 to, float tension, bool isBeacon)
        {
            Active = active;
            From = from;
            To = to;
            Tension = tension;
            IsBeacon = isBeacon;
        }
    }

    /// <summary>
    /// Cursor-aimed ordnance. A shot hooks a ship or asteroid and deals no direct damage.
    /// Trawl, the base mode, holds a cable that drags a ship's engines and throws that ship at
    /// the cursor, or slings the shooter past an asteroid. Boulder Sling reels a loose rock and
    /// throws it. Anchor Pin turns the mount into a two-point winch with boosted rock-slam
    /// damage. Cable Scythe anchors Trawl's cable on any rock; the taut line cuts what it crosses and ion-stalls freshly sliced ships.
    /// Yank pulls both hulls together, and Whip holds a rope until the trigger is
    /// pressed again. Releasing the trigger while the shot is in flight does not cancel it.
    /// </summary>
    public class Harpoons : WeaponBase<Harpoon>
    {
        [Header("Mode")]
        [Tooltip("Authored harpoon mode. Trawl, the prefab default, holds a cable on a ship that drags its engines, then throws that ship at the cursor on the next press, and slings the shooter past an asteroid. Yank pulls both hulls together after a short delay and cuts a ship's engines, or slings the shooter past an asteroid. Whip holds a rope until the trigger is pressed again. Pin anchors the first hook, then ropes it to the second. Holding Anchor Pin overrides this to Pin. Holding Boulder Sling changes how Trawl treats a loose rock; it leaves this mode alone.")]
        [Stat, SerializeField] private HarpoonMode mode = HarpoonMode.Trawl;

        [Header("Behaviour Mods")]
        [Tooltip("Behaviour mod that switches this harpoon into Anchor Pin. The next two hooks rope those bodies together, the shooter stays off the rope, and rock-slam damage on the pinned ships uses the slam multiplier.")]
        [SerializeField] private WeaponBehaviourMod anchorPin;

        [Tooltip("Behaviour mod read while this mount is in Trawl. Held, a loose moving asteroid is reeled on the cable and thrown at the cursor, and its later hits use the slam multiplier. Not held, an asteroid still slings the shooter past the rock. A fixed asteroid always slings. The reference is the mod asset; holding that asset turns the throw on.")]
        [SerializeField] private WeaponBehaviourMod boulderSling;

        [Header("Yank")]
        [Tooltip("Seconds after the hook lands before the yank impulse. Range 0-0.5; higher values leave a longer beat before both hulls are pulled. Zero yanks on the next physics step.")]
        [Stat, SerializeField, Min(0f)] private float yankDelaySeconds = 0.18f;

        [Tooltip("Impulse in newton-seconds applied to each hull when the yank lands. Range 4000-30000; higher values close the gap faster. The lighter hull takes more of the speed. A ship is pulled along the line between centers. An asteroid slings the shooter past the rock instead.")]
        [Stat, SerializeField, Min(0f)] private float yankImpulse = 14000f;

        [Tooltip("Seconds the hooked ship's engines stay cut after a yank. Range 0-2; higher values keep it from thrusting longer. Zero skips the cut. Asteroids are unchanged.")]
        [Stat, SerializeField, Min(0f)] private float yankEnginesOutSeconds = 0.45f;

        [Tooltip("Extra distance in units past an asteroid's radius that a yank aims the shooter. Range 0-8; higher values swing the slingshot wider of the rock. Zero aims along the rock's own edge. A hooked ship is still pulled center to center.")]
        [Stat, SerializeField, Min(0f)] private float yankRockClearance = 2.5f;

        [Tooltip("Extra distance in units past the hook distance during the yank delay that snaps the hook before the impulse lands. Range 0-30; higher values tolerate more target movement or Blink distance before breaking. Zero never snaps during the delay.")]
        [Stat, SerializeField, Min(0f)] private float yankMaxStretch = 12f;

        [Header("Whip")]
        [Tooltip("Spring force in newtons per unit of stretch past the distance where the hook landed. Range 10000-80000; higher values pull a taut rope harder. A slack rope, shorter than that distance, pulls nothing.")]
        [Stat, SerializeField, Min(0f)] private float whipStiffness = 45000f;

        [Tooltip("Newtons per unit of speed pulling the ends apart along the rope. Range 0-12000; higher values kill a fast separation sooner. Speed that is closing the gap adds no force.")]
        [Stat, SerializeField, Min(0f)] private float whipDamping = 4000f;

        [Tooltip("Cap on the rope's pull in newtons. Range 5000-60000; higher values let a hard stretch yank harder before the cap. Zero leaves the pull uncapped.")]
        [Stat, SerializeField, Min(0f)] private float whipMaxForce = 32000f;

        [Tooltip("Extra distance past the hook length, in units, that snaps the rope. Range 4-30; higher values let it stretch farther before it breaks. Zero never snaps from stretch.")]
        [Stat, SerializeField, Min(0f)] private float whipMaxStretch = 14f;

        [Tooltip("Seconds the rope lasts after the hook. Range 0.5-8; higher values keep the whip up longer. Pressing the trigger again drops it early.")]
        [Stat, SerializeField, Min(0f)] private float whipMaxSeconds = 4f;

        [Tooltip("Fraction of the target's sideways speed added again when the whip is released, as an instant velocity change. Range 0-1; higher values fling a lighter target harder off the line. Zero adds no fling. A target heavier than twice the shooter is not flung.")]
        [Stat, SerializeField, Min(0f)] private float whipReleaseKick = 0.25f;

        [Header("Pin")]
        [Tooltip("Seconds the first hook stays planted while waiting for the second shot. Range 1-6; higher values give longer to fire the other end. The anchor drops when this expires or its body is gone.")]
        [Stat, SerializeField, Min(0f)] private float pinWindowSeconds = 3.5f;

        [Tooltip("Max distance in units from the shooter to a waiting pin anchor before that anchor drops. Range 0-120; higher values let the shooter travel farther before the plant is lost. Zero waits out the anchor window with no range limit.")]
        [Stat, SerializeField, Min(0f)] private float pinMaxAnchorRange = 45f;

        [Tooltip("Spring force in newtons per unit of stretch on the rope between the two pinned bodies. Range 10000-90000; higher values pull a taut pin harder. The shooter is not on this rope.")]
        [Stat, SerializeField, Min(0f)] private float pinStiffness = 50000f;

        [Tooltip("Newtons per unit of speed pulling the two pinned bodies apart. Range 0-14000; higher values kill a fast separation sooner. Closing speed adds no force.")]
        [Stat, SerializeField, Min(0f)] private float pinDamping = 5000f;

        [Tooltip("Cap on the pin rope's pull in newtons. Range 5000-70000; higher values let a hard stretch haul harder before the cap. Zero leaves the pull uncapped.")]
        [Stat, SerializeField, Min(0f)] private float pinMaxForce = 36000f;

        [Tooltip("Units per second the pin rope shortens. Range 0-40; higher values haul the two bodies together faster. Zero holds the length where the second hook landed.")]
        [Stat, SerializeField, Min(0f)] private float pinReelRate = 18f;

        [Tooltip("Shortest pin rope length in units. Range 0.5-6; higher values stop the haul farther apart. The rope never lengthens.")]
        [Stat, SerializeField, Min(0f)] private float pinMinLength = 1.5f;

        [Tooltip("Extra distance past the rope length, in units, that snaps the pin. Range 4-40; higher values let the two bodies get farther apart before the rope breaks. Zero never snaps from stretch.")]
        [Stat, SerializeField, Min(0f)] private float pinMaxStretch = 18f;

        [Tooltip("Seconds the pin rope lasts after the second hook. Range 0.5-8; higher values keep hauling longer. The anchor's own window is separate and only waits for that second hook.")]
        [Stat, SerializeField, Min(0f)] private float pinMaxSeconds = 3.5f;

        [Header("Trawl")]
        [Tooltip("Spring force in newtons per unit of stretch past the cable's rest length. Range 0-20000; higher values pull a taut cable harder. A slack cable, shorter than that length, pulls nothing. Zero holds the line with no spring.")]
        [Stat, SerializeField, Min(0f)] private float trawlStiffness = 5000f;

        [Tooltip("Newtons per unit of speed pulling the ends apart along the cable. Range 0-8000; higher values kill a fast separation sooner. Speed that is closing the gap adds no force. Zero leaves separation undamped.")]
        [Stat, SerializeField, Min(0f)] private float trawlDamping = 1800f;

        [Tooltip("Cap on the cable's pull in newtons. Range 0-40000; higher values let a hard stretch haul harder before the cap. Zero leaves the pull uncapped.")]
        [Stat, SerializeField, Min(0f)] private float trawlMaxForce = 14000f;

        [Tooltip("Units per second the cable shortens. Range 0-20; higher values haul the hooked body in faster. Zero holds the length where the hook landed.")]
        [Stat, SerializeField, Min(0f)] private float trawlReelRate = 3.5f;

        [Tooltip("Shortest cable length in units. Range 0-30; higher values stop the haul farther apart. The cable never lengthens.")]
        [Stat, SerializeField, Min(0f)] private float trawlMinLength = 9f;

        [Tooltip("Extra distance past the cable length, in units, that snaps it. Range 0-30; higher values let the ends get farther apart, including a Blink, before the cable breaks. Zero never snaps from stretch.")]
        [Stat, SerializeField, Min(0f)] private float trawlMaxStretch = 10f;

        [Tooltip("Seconds the cable lasts after the hook. Range 0-12; higher values keep the trawl up longer. The next trigger press throws early and drops the cable.")]
        [Stat, SerializeField, Min(0f)] private float trawlMaxSeconds = 6.5f;

        [Tooltip("Fraction of the hooked ship's thrust that still applies while the cable holds. Range 0-1; higher values leave more of its engines. One leaves thrust unchanged. Zero cuts thrust for as long as the cable is up.")]
        [Stat, SerializeField, Range(0f, 1f)] private float trawlThrustScale = 0.5f;

        [Tooltip("Speed in units per second a thrown ship is sent toward the cursor. Range 0-80; higher values fling it faster. Zero drops the cable with no throw. A heavy ship is limited by the throw impulse cap.")]
        [Stat, SerializeField, Min(0f)] private float trawlThrowSpeed = 30f;

        [Tooltip("Cap on a ship throw's impulse in newton-seconds. Range 0-80000; higher values let a heavier ship reach the throw speed. Zero leaves the throw uncapped.")]
        [Stat, SerializeField, Min(0f)] private float trawlThrowMaxImpulse = 24000f;

        [Tooltip("Seconds the thrown ship's engines stay cut. Range 0-3; higher values keep it from thrusting longer after the throw. Zero skips the cut. An asteroid throw does not cut engines.")]
        [Stat, SerializeField, Min(0f)] private float trawlThrowEnginesOutSeconds = 0.9f;

        [Tooltip("Speed in units per second Boulder Sling sends a loose asteroid toward the cursor. Range 0-80; higher values fling the rock faster. Zero drops a reeled rock with no throw. A fixed asteroid stays a slingshot.")]
        [Stat, SerializeField, Min(0f)] private float boulderThrowSpeed = 28f;

        [Tooltip("Cap on a boulder throw's impulse in newton-seconds. Range 0-400000; higher values let a heavier rock reach the throw speed. Zero leaves the throw uncapped.")]
        [Stat, SerializeField, Min(0f)] private float boulderThrowMaxImpulse = 150000f;

        [Header("Cable Scythe")]
        [Tooltip("Behaviour key that ignites taut harpoon cables in a slicing plasma sheath. Held in Trawl, a hooked asteroid becomes a live anchor instead of a slingshot.")]
        [SerializeField] private WeaponBehaviourMod cableScythe;

        [Tooltip("Damage per second dealt to enemy ships swept by the plasma cable. Range 10-200; higher values cut through hulls faster as the line drags across them.")]
        [Stat, SerializeField, Min(1f)] private float scytheDps = 85f;

        [Tooltip("Instant slice damage dealt the moment the plasma cable first cuts across an enemy ship on a pass. Range 0-80; higher values make each fresh cut land a heavier burst.")]
        [Stat, SerializeField, Min(0f)] private float scytheEntryDamage = 20f;

        [Tooltip("Seconds an enemy ship sliced by the plasma cable is ion-stalled. Range 0-4; zero disables the stall.")]
        [Stat, SerializeField, Min(0f)] private float scytheStallSeconds = 1.4f;

        [Tooltip("Seconds after a stall during which a repeat slice stall on the same ship is shortened. Range 0-10; higher values guard longer against stunlock.")]
        [Stat, SerializeField, Min(0f)] private float scytheStallRepeatWindow = 4f;

        [Tooltip("Fraction of the stall a repeat slice inside the repeat window applies. Range 0-1; lower values shrink back-to-back stalls faster.")]
        [Stat, SerializeField, Range(0f, 1f)] private float scytheStallRepeatScale = 0.5f;

        [Tooltip("Seconds before the same enemy ship can take another entry burst and stall from the cable. Range 0-6; higher values space out repeat slices.")]
        [Stat, SerializeField, Min(0f)] private float scytheSliceCooldown = 1.5f;

        [Tooltip("Half-width in world units of the slicing plasma sheath along the cable. Range 0.1-2; higher values catch targets farther off the drawn line.")]
        [Stat, SerializeField, Min(0.1f)] private float scytheHalfWidth = 0.65f;

        [Tooltip("Damage multiplier against asteroids crossed by the plasma cable. Range 0.5-6; higher values carve rocks apart faster than ships. The anchor rock is never cut.")]
        [Stat, SerializeField, Min(0.5f)] private float scytheAsteroidMultiplier = 2f;

        [Header("Slam")]
        [Tooltip("Multiplier on rock-slam damage. Range 1-6; higher values make the hit harder. One leaves the knock at stock collision damage. Whip and Anchor Pin apply it to a hooked ship. Boulder Sling applies it to a thrown asteroid for the slam window. Yank and a Trawl throw at a ship credit the shooter at stock damage. The shooting ship is never included.")]
        [Stat, SerializeField, Min(1f)] private float slamDamageMultiplier = 2.5f;

        [Tooltip("Seconds a harpoon's rock-slam credit lasts. Range 0-6; higher values keep the shooter credited longer after the cable drops. Zero disables the credit and the damage multiplier. Whip and Anchor Pin refresh it while the rope is up and again when it drops, and they apply the multiplier. Trawl refreshes it on a cabled ship and again when that ship is thrown, at stock damage. Boulder Sling starts it when a loose rock is thrown, with the multiplier. Yank starts it when the pull lands, at stock damage.")]
        [Stat, SerializeField, Min(0f)] private float slamWindowSeconds = 1.5f;

        [Header("AI Firing")]
        [Tooltip("Max distance in units at which an AI gunner fires this harpoon. Range 5-40; keep within the harpoon projectile's max distance so AI shots can reach.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 30f;

        [Tooltip("Max aim angle error in degrees from the hull nose at which an AI gunner fires this harpoon. Range 5-180; lower values force an AI ship to face closer to its target before firing, giving a readable tell.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 40f;

        [Header("Conditions")]
        [Tooltip("Magazine this mount spends. Yank, Whip and Trawl spend one round per shot. The press that throws a trawled body or drops a whip spends no round. Pin spends one round for the pair: the second shot is free while the anchor is live.")]
        [Stat, SerializeField] private Rounds rounds;

        [Tooltip("Delay before another spent shot can leave. The pin's second shot does not wait on this and does not spend a round.")]
        [Stat, SerializeField] private Cooldown cooldown;

        private Tether tether;
        private Harpoon inFlight;
        private bool inFlightFreePin;
        private PendingAnchor pendingYank;
        private PendingAnchor pinAnchor;
        private Vector3 lastAimPoint;
        private bool hasAimPoint;
        private readonly Collider[] scytheBuffer = new Collider[32];
        private readonly HashSet<IDamageable> scytheStruck = new();
        private readonly Dictionary<Ship, float> scytheSlicedAt = new();

        public event Action<HookTarget> Hooked;
        public event Action YankCompleted;
        public event Action PinFormed;

        public HarpoonMode Mode => mode;
        public HarpoonMode EffectiveMode => anchorPin && Behaviours.Holds(anchorPin) ? HarpoonMode.Pin : mode;
        private bool HoldsBoulderSling => boulderSling && Behaviours.Holds(boulderSling);
        public bool HoldsCableScythe => cableScythe && Behaviours.Holds(cableScythe);
        public bool ScytheActive => HoldsCableScythe && tether != null;
        public Rounds Rounds => rounds;
        public Tether Tether => tether;
        public Harpoon InFlight => inFlight;
        public bool HasPendingYank => pendingYank != null;
        public bool HasPinAnchor => pinAnchor != null;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public override bool IsOrdnance => true;
        public override bool AutoFire => false;
        public override bool Supports(WeaponModField field) => field != WeaponModField.Damage && base.Supports(field);
        public override float ProjectileSpeed => projectilePrefab ? projectilePrefab.LaunchSpeed : 0f;
        public override float FireRange => fireDistance;
        internal Harpoon ProjectilePrefab => projectilePrefab;
        internal float YankDelaySeconds => yankDelaySeconds;
        internal float YankImpulse => yankImpulse;
        internal float YankEnginesOutSeconds => yankEnginesOutSeconds;
        internal float TrawlThrustScale => trawlThrustScale;
        internal float TrawlThrowSpeed => trawlThrowSpeed;
        internal float TrawlThrowMaxImpulse => trawlThrowMaxImpulse;
        internal float TrawlThrowEnginesOutSeconds => trawlThrowEnginesOutSeconds;
        internal float FireAngleTolerance => fireAngleTolerance;
        internal Cooldown CooldownCondition => cooldown;

        public override bool InEnvelope(in TargetingContext context) =>
            context.Within(fireDistance, fireAngleTolerance);

        // False while a shot is busy, so the gunner's press edge re-arms.
        public override bool HoldTrigger(TargetingContext context) =>
            CanFire() && !inFlight && pendingYank == null && tether == null && InEnvelope(in context);

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
        }

        public override void HandleTrigger(in WeaponCommand cmd, IProjectileService projectiles)
        {
            lastAimPoint = cmd.targetPoint;
            hasAimPoint = true;
            if (!cmd.pressed) return;
            switch (EffectiveMode)
            {
                case HarpoonMode.Yank:
                    if (inFlight || pendingYank != null) return;
                    Fire(cmd.targetPoint, projectiles);
                    break;
                case HarpoonMode.Trawl:
                    if (tether != null)
                    {
                        ReleaseTrawl(cmd.targetPoint);
                        return;
                    }
                    if (inFlight || pendingYank != null) return;
                    Fire(cmd.targetPoint, projectiles);
                    break;
                case HarpoonMode.Whip:
                    if (tether != null)
                    {
                        ReleaseWhip();
                        return;
                    }
                    if (inFlight) return;
                    Fire(cmd.targetPoint, projectiles);
                    break;
                case HarpoonMode.Pin:
                    if (inFlight) return;
                    if (pinAnchor != null)
                    {
                        if (!pinAnchor.Target.Alive)
                            pinAnchor = null;
                        else
                        {
                            FireFreeAnchorShot(cmd.targetPoint, projectiles);
                            return;
                        }
                    }
                    Fire(cmd.targetPoint, projectiles);
                    break;
            }
        }

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            if (!TrySpendFireConditions()) return null;
            var harpoon = Launch(Muzzles[0], targetPoint, projectiles, AimYawDegrees(targetPoint));
            if (!harpoon) return null;
            InvokeOnFire();
            Track(harpoon);
            return harpoon;
        }

        private void FireFreeAnchorShot(Vector3 targetPoint, IProjectileService projectiles)
        {
            if (projectiles == null) throw new ArgumentNullException(nameof(projectiles));
            var harpoon = Launch(Muzzles[0], targetPoint, projectiles, AimYawDegrees(targetPoint));
            if (!harpoon) return;
            InvokeOnFire();
            Track(harpoon, freePin: true);
        }

        private float AimYawDegrees(Vector3 targetPoint)
        {
            var toTarget = GamePlane.WorldDirToPlane(targetPoint - FireOrigin);
            if (toTarget.sqrMagnitude <= 1e-4f) return 0f;
            var aimDir = GamePlane.PlaneDirToWorld(toTarget.normalized);
            return Vector3.SignedAngle(FireDirection, aimDir, GamePlane.Normal);
        }

        private void OnHooked(HookTarget target, Vector3 point)
        {
            if (shooter == null || !shooter.Body) return;
            Hooked?.Invoke(target);
            switch (EffectiveMode)
            {
                case HarpoonMode.Yank:
                {
                    var from = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
                    pendingYank = new PendingAnchor(target, target.Body.transform.InverseTransformPoint(point), yankDelaySeconds,
                        Vector3.Distance(from, target.CenterOfMass));
                    break;
                }
                case HarpoonMode.Trawl:
                {
                    var grabRock = target.IsAsteroid && !target.Body.isKinematic && HoldsBoulderSling;
                    if (target.IsAsteroid && !grabRock && HoldsCableScythe)
                        Retether(new Tether(new HookTarget(shooter.Body, null, shooter as Ship),
                            shooter.Body.worldCenterOfMass, true, target, point, false, WhipSpec));
                    else if (target.IsAsteroid && !grabRock)
                    {
                        var from = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
                        pendingYank = new PendingAnchor(target, target.Body.transform.InverseTransformPoint(point), yankDelaySeconds,
                            Vector3.Distance(from, target.CenterOfMass));
                    }
                    else
                    {
                        Retether(new Tether(new HookTarget(shooter.Body, null, shooter as Ship),
                            shooter.Body.worldCenterOfMass, true, target, point, true, TrawlSpec));
                        MarkSlamAttribution(target.Ship);
                    }
                    break;
                }
                case HarpoonMode.Whip:
                    var shooterTarget = new HookTarget(shooter.Body, null, shooter as Ship);
                    Retether(new Tether(shooterTarget, shooter.Body.worldCenterOfMass, true, target, point, false, WhipSpec));
                    MarkSlamVulnerable(target.Ship);
                    break;
                case HarpoonMode.Pin:
                    var anchorLive = pinAnchor != null && pinAnchor.Target.Alive;
                    if (!anchorLive)
                    {
                        if (inFlightFreePin) return;
                        pinAnchor = new PendingAnchor(target, target.Body.transform.InverseTransformPoint(point), pinWindowSeconds, 0f);
                    }
                    else if (pinAnchor.Target.Body == target.Body)
                    {
                        // Same body keeps the anchor; a second body is what gets roped.
                        pinAnchor = new PendingAnchor(target, target.Body.transform.InverseTransformPoint(point), pinWindowSeconds, 0f);
                    }
                    else
                    {
                        Retether(new Tether(pinAnchor.Target, pinAnchor.WorldPoint, false, target, point, false, PinSpec));
                        MarkSlamVulnerable(pinAnchor.Target.Ship);
                        MarkSlamVulnerable(target.Ship);
                        pinAnchor = null;
                        PinFormed?.Invoke();
                    }
                    break;
            }
        }

        private void ReleaseWhip()
        {
            if (tether == null) return;
            MarkSlamVulnerable(tether.EndB.Ship);
            if (tether.EndA.Alive && tether.EndB.Alive && whipReleaseKick > 0f &&
                tether.EndB.Body.mass <= tether.EndA.Body.mass * 2f)
            {
                var radial = tether.ForcePointB - tether.ForcePointA;
                var kick = TetherLaw.TangentialReleaseKick(tether.EndB.Body.linearVelocity, tether.EndA.Body.linearVelocity,
                    radial, whipReleaseKick);
                if (kick.sqrMagnitude > 0f)
                    tether.EndB.Body.AddForce(kick, ForceMode.VelocityChange);
            }
            Retether(null);
        }

        private void ReleaseTrawl(Vector3 targetPoint)
        {
            if (tether == null) return;
            if (!tether.EndB.IsAsteroid && HookedShipBlocks(tether.EndB.Ship))
            {
                Retether(null);
                return;
            }
            if (tether.EndA.Alive && tether.EndB.Alive)
            {
                if (tether.EndB.IsAsteroid)
                {
                    if (HoldsBoulderSling && !tether.EndB.Body.isKinematic && boulderThrowSpeed > 0f)
                    {
                        var delta = TetherLaw.WebThrowVelocityChange(tether.EndB.CenterOfMass, tether.EndB.Body.linearVelocity,
                            tether.EndA.CenterOfMass, targetPoint, boulderThrowSpeed, tether.EndB.Body.mass, boulderThrowMaxImpulse);
                        if (delta.sqrMagnitude > 0f)
                            tether.EndB.Body.AddForce(delta, ForceMode.VelocityChange);
                        if (tether.EndB.Asteroid && shooter is Ship shooterShip && shooterShip && slamWindowSeconds > 0f)
                            tether.EndB.Asteroid.MarkHarpoonThrown(shooterShip, slamWindowSeconds, slamDamageMultiplier);
                    }
                }
                else if (trawlThrowSpeed > 0f)
                {
                    var delta = TetherLaw.WebThrowVelocityChange(tether.EndB.CenterOfMass, tether.EndB.Body.linearVelocity,
                        tether.EndA.CenterOfMass, targetPoint, trawlThrowSpeed, tether.EndB.Body.mass, trawlThrowMaxImpulse);
                    if (delta.sqrMagnitude > 0f)
                        tether.EndB.Body.AddForce(delta, ForceMode.VelocityChange);
                    MarkSlamAttribution(tether.EndB.Ship);
                    if (tether.EndB.Ship && trawlThrowEnginesOutSeconds > 0f)
                        tether.EndB.Ship.Status.Apply(StatusEffect.EnginesOut, trawlThrowEnginesOutSeconds);
                }
            }
            Retether(null);
        }

        private void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            if (pendingYank != null)
            {
                if (shooter == null || !shooter.Body || !pendingYank.Target.Alive || HookedShipBlocks(pendingYank.Target.Ship))
                    pendingYank = null;
                else
                {
                    var from = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
                    var to = pendingYank.Target.CenterOfMass;
                    var dist = Vector3.Distance(from, to);
                    if (TetherLaw.Overloaded(dist, pendingYank.InitialDistance, yankMaxStretch))
                        pendingYank = null;
                    else
                    {
                        pendingYank.Remaining -= dt;
                        if (pendingYank.Remaining <= 0f)
                        {
                            if (pendingYank.Target.IsAsteroid)
                            {
                                var dir = TetherLaw.SlingshotDirection(from, shooter.Body.linearVelocity, to,
                                    pendingYank.WorldPoint, pendingYank.Target.Radius, yankRockClearance);
                                if (dir.sqrMagnitude > 1e-6f)
                                {
                                    shooter.Body.AddForce(dir * yankImpulse, ForceMode.Impulse);
                                    pendingYank.Target.Body.AddForce(-dir * yankImpulse, ForceMode.Impulse);
                                }
                            }
                            else
                            {
                                var offset = to - from;
                                if (offset.sqrMagnitude > 1e-6f)
                                {
                                    var dir = offset.normalized;
                                    shooter.Body.AddForce(dir * yankImpulse, ForceMode.Impulse);
                                    pendingYank.Target.Body.AddForce(-dir * yankImpulse, ForceMode.Impulse);
                                }
                                MarkSlamAttribution(pendingYank.Target.Ship);
                                if (pendingYank.Target.Ship && yankEnginesOutSeconds > 0f)
                                    pendingYank.Target.Ship.Status.Apply(StatusEffect.EnginesOut, yankEnginesOutSeconds);
                            }
                            pendingYank = null;
                            YankCompleted?.Invoke();
                        }
                    }
                }
            }

            if (pinAnchor != null)
            {
                pinAnchor.Remaining -= dt;
                if (pinAnchor.Remaining <= 0f || !pinAnchor.Target.Alive
                    || (pinMaxAnchorRange > 0f && Vector3.Distance(FireOrigin, pinAnchor.WorldPoint) > pinMaxAnchorRange))
                    pinAnchor = null;
            }

            if (tether != null)
            {
                if (TetheredTargetBlocks())
                    Retether(null);
                else
                {
                    if (EffectiveMode == HarpoonMode.Whip)
                        MarkSlamVulnerable(tether.EndB.Ship);
                    else if (EffectiveMode == HarpoonMode.Pin)
                    {
                        MarkSlamVulnerable(tether.EndA.Ship);
                        MarkSlamVulnerable(tether.EndB.Ship);
                    }
                    else if (EffectiveMode == HarpoonMode.Trawl)
                    {
                        var targetShip = tether.EndB.Ship;
                        MarkSlamAttribution(targetShip);
                        if (targetShip && trawlThrustScale < 1f)
                            targetShip.Status.ApplyThrustDrag(trawlThrustScale, dt * 2f);
                    }

                    if (tether.Step(dt) != TetherEnd.None)
                        Retether(null);
                    else if (ScytheActive)
                        SweepScythe(dt);
                }
            }
        }

        private void SweepScythe(float dt)
        {
            if (shooter == null || !shooter.Body) return;
            var shooterShip = shooter as Ship;
            var count = Physics.OverlapCapsuleNonAlloc(tether.PointA, tether.PointB, scytheHalfWidth, scytheBuffer,
                LayerIds.Mask(LayerIds.Ship, LayerIds.Asteroid), QueryTriggerInteraction.Ignore);
            scytheStruck.Clear();
            for (var i = 0; i < count; i++)
            {
                var collider = scytheBuffer[i];
                var body = collider.attachedRigidbody;
                if (body && (body == shooter.Body || body == tether.EndA.Body || body == tether.EndB.Body)) continue;
                if (!DamageableColliders.TryGet(collider, out var target) || !scytheStruck.Add(target)) continue;
                var rock = target as Asteroids.AsteroidDamage;
                var amount = scytheDps * dt;
                if (rock)
                    amount *= scytheAsteroidMultiplier;
                else
                {
                    var hull = target as Ships.Damage.DamageController;
                    if (!hull || !hull.Ship || hull.Ship == shooterShip) continue;
                    if (shooterShip && hull.Ship.teamNumber == shooterShip.teamNumber) continue;
                    SliceEntry(hull, ClosestOnCable(GamePlane.WorldPointOnPlane(collider.bounds.center)), shooterShip);
                }
                var point = ClosestOnCable(GamePlane.WorldPointOnPlane(collider.bounds.center));
                target.TakeDamage(new DamageInfo(amount, DamageKind.Laser, shooter.Id, 0f, Vector3.zero, point,
                    attacker: shooterShip));
            }
        }

        // A fresh cut across a ship bursts and ion-stalls it once per slice cooldown.
        private void SliceEntry(Ships.Damage.DamageController hull, Vector3 point, Ship shooterShip)
        {
            var ship = hull.Ship;
            if (scytheSlicedAt.TryGetValue(ship, out var lastSlice) && Time.fixedTime - lastSlice < scytheSliceCooldown) return;
            var sliceHit = new DamageInfo(scytheEntryDamage, DamageKind.Laser, shooter.Id, 0f, Vector3.zero, point,
                attacker: shooterShip);
            if (hull.BlocksHitEffect(in sliceHit)) return;
            scytheSlicedAt[ship] = Time.fixedTime;
            if (scytheEntryDamage > 0f) hull.TakeDamage(in sliceHit);
            if (scytheStallSeconds <= 0f) return;
            ship.Status.ApplyDiminishing(StatusEffect.Stalled, scytheStallSeconds * ship.StallDurationScale,
                scytheStallRepeatWindow, scytheStallRepeatScale);
            if (shooterShip) shooterShip.Words.Raise(new Word("STALLED", StatusTint.Stalled), point);
        }

        private Vector3 ClosestOnCable(Vector3 point)
        {
            var from = tether.PointA;
            var span = tether.PointB - from;
            var lengthSq = span.sqrMagnitude;
            if (lengthSq <= 1e-6f) return from;
            return from + span * Mathf.Clamp01(Vector3.Dot(point - from, span) / lengthSq);
        }

        public bool TryGetThrowCue(out Vector3 targetCenter, out float targetRadius, out Vector3 anchorCenter,
            out Vector3 aimPoint)
        {
            targetCenter = default;
            targetRadius = 0f;
            anchorCenter = default;
            aimPoint = default;
            if (EffectiveMode != HarpoonMode.Trawl || tether == null || !tether.EndA.Alive || !tether.EndB.Alive)
                return false;
            var throwable = tether.EndB.IsAsteroid
                ? HoldsBoulderSling && !tether.EndB.Body.isKinematic && boulderThrowSpeed > 0f
                : trawlThrowSpeed > 0f;
            if (!throwable) return false;
            targetCenter = tether.EndB.CenterOfMass;
            targetRadius = tether.EndB.Radius > 0f ? tether.EndB.Radius : 1.25f;
            anchorCenter = tether.EndA.CenterOfMass;
            aimPoint = hasAimPoint ? lastAimPoint : targetCenter;
            return true;
        }

        public bool TryGetBoulderPreview(out Vector3 aimOrigin, out Vector3 aimPoint, out float reach,
            out Rigidbody shooterBody)
        {
            aimOrigin = default;
            aimPoint = default;
            reach = 0f;
            shooterBody = null;
            if (EffectiveMode != HarpoonMode.Trawl || !HoldsBoulderSling || !(boulderThrowSpeed > 0f)
                || tether != null || pendingYank != null || inFlight || !CanFire() || !hasAimPoint)
                return false;
            var shooterShip = shooter as Ship;
            if (!shooterShip || !shooterShip.CompareTag(TagNames.Player))
                return false;
            aimOrigin = FireOrigin;
            aimPoint = lastAimPoint;
            reach = projectilePrefab ? projectilePrefab.MaxDistance : fireDistance;
            shooterBody = shooterShip.Body;
            return true;
        }

        public TetherVisualState GetVisualState()
        {
            if (pendingYank != null && pendingYank.Target.Alive)
            {
                var t = yankDelaySeconds > 0f ? 1f - Mathf.Clamp01(pendingYank.Remaining / yankDelaySeconds) : 1f;
                return new TetherVisualState(true, FireOrigin, pendingYank.WorldPoint, Mathf.Lerp(0.4f, 1f, t), false);
            }

            if (tether != null && tether.EndA.Alive && tether.EndB.Alive)
            {
                var from = EffectiveMode == HarpoonMode.Whip ? FireOrigin : tether.PointA;
                return new TetherVisualState(true, from, tether.PointB, tether.TensionRatio, false);
            }

            if (inFlight)
                return new TetherVisualState(true, FireOrigin, GamePlane.WorldPointOnPlane(inFlight.transform.position), 0f, false);

            if (pinAnchor != null && pinAnchor.Target.Alive)
                return new TetherVisualState(true, pinAnchor.WorldPoint, pinAnchor.WorldPoint, 0f, true);

            return default;
        }

        public override void Reset()
        {
            base.Reset();
            hasAimPoint = false;
            ClearState();
        }

        private void OnDisable()
        {
            hasAimPoint = false;
            ClearState();
        }

        private void Track(Harpoon harpoon, bool freePin = false)
        {
            if (inFlight)
            {
                inFlight.Hooked -= OnHooked;
                inFlight.ReturnedToPool -= OnShotReturned;
            }
            inFlight = harpoon;
            inFlightFreePin = freePin;
            harpoon.Hooked += OnHooked;
            harpoon.ReturnedToPool += OnShotReturned;
        }

        private void OnShotReturned()
        {
            if (!inFlight) return;
            inFlight.Hooked -= OnHooked;
            inFlight.ReturnedToPool -= OnShotReturned;
            inFlight = null;
            inFlightFreePin = false;
        }

        private void ClearState()
        {
            if (inFlight)
            {
                var flying = inFlight;
                flying.Hooked -= OnHooked;
                flying.ReturnedToPool -= OnShotReturned;
                inFlight = null;
                if (flying.gameObject.activeSelf)
                    flying.ReturnToPoolImmediate();
            }
            inFlightFreePin = false;
            Retether(null);
            scytheSlicedAt.Clear();
            pendingYank = null;
            pinAnchor = null;
        }

        // Trawl and Whip put the shooter on EndA; only Pin hooks a target there.
        private bool TetheredTargetBlocks()
        {
            var blocked = HookedShipBlocks(tether.EndB.Ship);
            if (EffectiveMode == HarpoonMode.Pin)
                blocked |= HookedShipBlocks(tether.EndA.Ship);
            return blocked;
        }

        private static bool HookedShipBlocks(Ship ship) => ship && ship.Damage && ship.Damage.TryBlockEffect();

        // Each hooked ship reads the tether only while this mount still steps it.
        private void Retether(Tether next)
        {
            if (tether != null)
            {
                if (tether.EndA.Ship) tether.EndA.Ship.Tethers.Release(tether);
                if (tether.EndB.Ship) tether.EndB.Ship.Tethers.Release(tether);
            }
            tether = next;
            if (tether == null) return;
            if (tether.EndA.Ship) tether.EndA.Ship.Tethers.Bind(tether);
            if (tether.EndB.Ship) tether.EndB.Ship.Tethers.Bind(tether);
        }

        private void MarkSlamVulnerable(Ship targetShip)
        {
            if (!targetShip || slamWindowSeconds <= 0f || targetShip == (shooter as Ship)) return;
            MarkSlamAttribution(targetShip);
            if (slamDamageMultiplier > 1f)
                targetShip.Status.ApplySlamVulnerability(slamDamageMultiplier, slamWindowSeconds);
        }

        private void MarkSlamAttribution(Ship targetShip)
        {
            if (targetShip && shooter is Ship shooterShip && shooterShip && targetShip != shooterShip && slamWindowSeconds > 0f)
                targetShip.Status.ApplySlamAttribution(shooterShip, slamWindowSeconds);
        }

        private TetherSpec WhipSpec => new TetherSpec(whipStiffness, whipDamping, whipMaxForce, 0f, 0f, whipMaxStretch,
            whipMaxSeconds);

        private TetherSpec PinSpec => new TetherSpec(pinStiffness, pinDamping, pinMaxForce, pinReelRate, pinMinLength,
            pinMaxStretch, pinMaxSeconds);

        internal TetherSpec TrawlSpec => new TetherSpec(trawlStiffness, trawlDamping, trawlMaxForce, trawlReelRate,
            trawlMinLength, trawlMaxStretch, trawlMaxSeconds);

        private sealed class PendingAnchor
        {
            public readonly HookTarget Target;
            public readonly float InitialDistance;
            private readonly Vector3 localPoint;
            public float Remaining;

            public PendingAnchor(HookTarget target, Vector3 localPoint, float remaining, float initialDistance)
            {
                Target = target;
                this.localPoint = localPoint;
                Remaining = remaining;
                InitialDistance = initialDistance;
            }

            public Vector3 WorldPoint => Target.WorldPoint(localPoint);
        }
    }
}
