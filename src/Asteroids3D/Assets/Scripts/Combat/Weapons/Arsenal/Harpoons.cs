using System;
using Balance;
using Combat.Projectiles;
using Combat.Tethers;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Ships;
using Ships.Status;
using Substrate;
using Substrate.Services.Projectiles;
using UnityEngine;

namespace Combat.Weapons.Arsenal
{
    public enum HarpoonMode { Yank, Whip, Pin }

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
    /// Yank, the base mode, pulls a hooked ship after a short delay and cuts its engines, or
    /// slings the shooter past a hooked asteroid. Holding the Anchor Pin behaviour mod turns the
    /// same mount into a two-point remote winch between the hooked bodies, with boosted rock-slam
    /// damage on pinned ships. Whip remains available for tethered sling tuning. Releasing the
    /// trigger while the shot is in flight does not cancel it.
    /// </summary>
    public class Harpoons : WeaponBase<Harpoon>
    {
        [Header("Mode")]
        [Tooltip("Authored harpoon mode. Yank pulls both hulls together after a short delay and cuts a ship's engines, or slings the shooter past an asteroid. Whip holds a rope until the trigger is pressed again. Pin anchors the first hook, then ropes it to the second. The prefab default is Yank. Holding Anchor Pin overrides this to Pin.")]
        [Stat, SerializeField] private HarpoonMode mode = HarpoonMode.Yank;

        [Header("Anchor Pin")]
        [Tooltip("Behaviour mod that switches this harpoon into two-point Anchor Pin mode, chaining two hooked bodies together with boosted rock-slam damage on pinned ships.")]
        [SerializeField] private WeaponBehaviourMod anchorPin;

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

        [Header("Slam")]
        [Tooltip("Multiplier on asteroid collision damage for a ship Whip or Pin has hooked or just released. Range 1-6; higher values make rocks hit that ship harder. One leaves the knock unchanged. Yank leaves stock collision damage. The shooting ship is never included.")]
        [Stat, SerializeField, Min(1f)] private float slamDamageMultiplier = 2.5f;

        [Tooltip("Seconds a hooked ship's collision damage credits the harpoon shooter. Whip and Pin also apply the multiplier, refreshed while tethered and at release. Range 0-6; higher values extend credit after the pull. Zero disables both windows. Yank credits stock collision damage.")]
        [Stat, SerializeField, Min(0f)] private float slamWindowSeconds = 1.5f;

        [Header("AI Firing")]
        [Tooltip("Max distance in units at which an AI gunner fires this harpoon. Range 5-40; keep within the harpoon projectile's max distance so AI shots can reach.")]
        [Stat, SerializeField, Min(0f)] private float fireDistance = 30f;

        [Tooltip("Max aim angle error in degrees from the hull nose at which an AI gunner fires this harpoon. Range 5-180; lower values force an AI ship to face closer to its target before firing, giving a readable tell.")]
        [Stat, SerializeField, Range(0f, 180f)] private float fireAngleTolerance = 40f;

        [Header("Conditions")]
        [Tooltip("Magazine this mount spends. Yank and whip spend one round per shot. Pin spends one round for the pair: the second shot is free while the anchor is live.")]
        [Stat, SerializeField] private Rounds rounds;

        [Tooltip("Delay before another spent shot can leave. The pin's second shot does not wait on this and does not spend a round.")]
        [Stat, SerializeField] private Cooldown cooldown;

        private Tether tether;
        private Harpoon inFlight;
        private bool inFlightFreePin;
        private PendingAnchor pendingYank;
        private PendingAnchor pinAnchor;

        public event Action<HookTarget> Hooked;
        public event Action YankCompleted;
        public event Action PinFormed;

        public HarpoonMode Mode => mode;
        public HarpoonMode EffectiveMode => anchorPin && Behaviours.Holds(anchorPin) ? HarpoonMode.Pin : mode;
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
            if (!cmd.pressed) return;
            switch (EffectiveMode)
            {
                case HarpoonMode.Yank:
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

        private void FixedUpdate()
        {
            var dt = Time.fixedDeltaTime;
            if (pendingYank != null)
            {
                if (shooter == null || !shooter.Body || !pendingYank.Target.Alive)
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
                if (EffectiveMode == HarpoonMode.Whip)
                    MarkSlamVulnerable(tether.EndB.Ship);
                else if (EffectiveMode == HarpoonMode.Pin)
                {
                    MarkSlamVulnerable(tether.EndA.Ship);
                    MarkSlamVulnerable(tether.EndB.Ship);
                }

                if (tether.Step(dt) != TetherEnd.None)
                    Retether(null);
            }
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
            ClearState();
        }

        private void OnDisable() => ClearState();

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
            pendingYank = null;
            pinAnchor = null;
        }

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
