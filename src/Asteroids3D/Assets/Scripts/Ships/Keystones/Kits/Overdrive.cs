using System.Collections.Generic;
using Balance;
using Damage;
using Movement;
using Ships.Mods;
using Substrate;
using UnityEngine;
using Utils;
using Ships.Presentation;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// Valis's kit raises speed, forward thrust, turning and lateral thrust during its active window.
    /// The ship reads the scales live in its physics and the dynamics the solver plans with;
    /// after the window the cap bleeds back down, so the speed it built is the kit's cost to shed.
    /// Orbit makes rocks a speed source: each rock skimmed, in or out of the window, adds a stack of
    /// speed and thrust until the stacks lapse; inside the window the hull passes through rocks and the
    /// course bends around one the pilot turns toward, and a hull the window leaves inside a rock keeps
    /// passing through while it is eased out, then goes solid. Relentless makes the window a charge: forward
    /// thrust grows as the nose points at the nearest enemy and shrinks as it points away. Afterburner
    /// ribbon leaves a short-lived wake that drags and burns enemies crossing it.
    /// </summary>
    public sealed class Overdrive : Keystone
    {
        private static readonly Color OrbitInk = new(1f, .7f, .3f);

        [Tooltip("Seconds after activation during which speed, thrust and maneuverability stay raised.")]
        [Stat, SerializeField] private float window = 3f;

        [Tooltip("Multiplier on the speed cap during the window.")]
        [Stat, SerializeField] private float speedScale = 1.35f;

        [Tooltip("Multiplier on forward thrust during the window; must lift drag-limited top speed past the raised cap.")]
        [Stat, SerializeField] private float thrustScale = 1.5f;

        [Tooltip("Multiplier on yaw torque, maximum yaw rate and lateral thrust during the window.")]
        [Stat, SerializeField] private float maneuverabilityScale = 1.5f;

        [Tooltip("The Orbit keystone mod, whose holding turns skimmed rocks into speed and lets the window pass through rocks.")]
        [SerializeField] private KeystoneMod orbit;

        [Tooltip("With Orbit, the widest gap, in units, between the hull and a rock's surface at which the course bends around it.")]
        [Stat, SerializeField] private float orbitReach = 4f;

        [Tooltip("With Orbit, the smallest rock radius, in units, that bends the course or counts as a skim.")]
        [Stat, SerializeField] private float orbitMinRadius = 2f;

        [Tooltip("With Orbit, the widest gap, in units, between the hull and a rock's surface that counts as a skim.")]
        [Stat, SerializeField] private float skimReach = 3f;

        [Tooltip("With Orbit, the speed cap and forward thrust each skim stack adds, as a fraction.")]
        [Stat, SerializeField, Range(0f, 0.5f)] private float skimGain = 0.08f;

        [Tooltip("With Orbit, the most skim stacks held at once.")]
        [Stat, SerializeField, Min(1)] private int skimMaxStacks = 5;

        [Tooltip("With Orbit, seconds away from every rock before all skim stacks lapse.")]
        [Stat, SerializeField] private float skimHold = 2f;

        [Tooltip("With Orbit, seconds before the window ends that the hull's ghost tell flickers.")]
        [Stat, SerializeField, Min(0f)] private float ghostTellLead = 0.5f;

        [Tooltip("With Orbit, the acceleration, in units per second squared, that eases a hull the window left inside a rock back out of it.")]
        [Stat, SerializeField] private float pushOutAcceleration = 10f;

        [Tooltip("The Relentless keystone mod, whose holding strengthens thrust toward the nearest enemy during the window and weakens it away.")]
        [SerializeField] private KeystoneMod relentless;

        [Tooltip("With Relentless, how far forward thrust swings: it scales by 1 plus this times the cosine between the nose and the nearest enemy.")]
        [Stat, SerializeField, Range(0f, 1f)] private float relentlessGain = 0.5f;

        [Tooltip("With Relentless, the farthest an enemy may be, in units, to count as the nearest.")]
        [Stat, SerializeField] private float relentlessRange = 60f;

        [Tooltip("The Afterburner ribbon keystone mod; Overdrive leaves a hot wake that slows and burns enemy ships.")]
        [SerializeField] private KeystoneMod afterburnerRibbon;

        [Tooltip("Seconds each wake point stays hot after being laid. Longer lifetimes leave longer hazardous trails.")]
        [Stat, SerializeField, Min(0.01f)] private float ribbonLifetime = 2.5f;

        [Tooltip("Minimum distance in world units between wake points. Smaller spacing follows tighter curves at higher cost.")]
        [Stat, SerializeField, Min(0.01f)] private float ribbonSpacing = 1.25f;

        [Tooltip("Wake half-width in world units, measured from its centreline. Raise to make crossing harder to avoid.")]
        [Stat, SerializeField, Min(0.01f)] private float ribbonHalfWidth = 1.6f;

        [Tooltip("Damage per discrete burn tick on an enemy inside the wake. Higher values increase damage per second.")]
        [Stat, SerializeField, Min(0f)] private float ribbonBurnDamage = 4.5f;

        [Tooltip("Seconds between burn ticks on the same enemy. Shorter intervals deal damage and trigger hit feedback more often.")]
        [Stat, SerializeField, Min(0.01f)] private float ribbonBurnTickSeconds = 0.25f;

        [Tooltip("Acceleration opposing an enemy's motion inside the wake, in units per second squared. Raise for stronger braking.")]
        [Stat, SerializeField, Min(0f)] private float ribbonDragAcceleration = 10f;

        private readonly AfterburnerRibbonWake ribbon = new();
        private readonly Collider[] ribbonHulls = new Collider[128];
        private readonly HashSet<Ship> ribbonEnemies = new();
        private readonly Dictionary<Ship, float> nextBurn = new();
        private readonly Collider[] nearby = new Collider[16];
        private float charge = 1f;
        private int skims;
        private Collider skimmed;
        private float sinceSkim;
        private bool embedded;
        private bool ghosted;

        public override string DisplayName => "Overdrive";
        public float Window => window;
        public override bool Active => SinceActivation < window;
        public override float SpeedScale => (Active ? speedScale : 1f) * SkimScale;
        public override float ThrustScale => (Active ? thrustScale * charge : 1f) * SkimScale;
        public override float ManeuverabilityScale => Active ? maneuverabilityScale : 1f;
        public override bool PassesRocks => Behaviours.Holds(orbit) && (Active || embedded);
        public override float PeakSpeedScale => speedScale * PeakSkimScale;
        public override float PeakThrustScale =>
            thrustScale * (Behaviours.Holds(relentless) ? 1f + relentlessGain : 1f) * PeakSkimScale;
        public bool GhostTelling => Behaviours.Holds(orbit) && Active && window - SinceActivation <= ghostTellLead;
        public int SkimStacks => skims;
        public IReadOnlyList<AfterburnerRibbonWake.Node> RibbonNodes => ribbon.Nodes;
        public float RibbonLifetime => ribbonLifetime;
        public float RibbonHalfWidth => ribbonHalfWidth;
        public float RibbonAge(AfterburnerRibbonWake.Node node) => Clock - node.LaidAt;
        private float SkimScale => 1f + skimGain * skims;
        private float PeakSkimScale => Behaviours.Holds(orbit) ? 1f + skimGain * skimMaxStacks : 1f;

        internal float ActiveRemaining => Active ? Mathf.Max(0f, window - SinceActivation) : 0f;
        internal float WindowSpeedScale => speedScale;
        internal float WindowThrustScale => thrustScale * charge;
        internal float WindowManeuverabilityScale => maneuverabilityScale;

        protected override KeystoneEffect Activate(in Kinematics kinematics, Vector2? target) => default;

        protected override KeystoneEffect Sustain(in Kinematics kinematics, float dt, float baseMaxSpeed)
        {
            StepRibbon(in kinematics, dt);
            charge = Active && Behaviours.Holds(relentless) ? Charge(in kinematics) : 1f;
            var orbiting = Behaviours.Holds(orbit);
            Skim(in kinematics, dt, orbiting);
            var outward = Vector2.zero;
            embedded = orbiting && !Active && ghosted && TryOutOfRocks(in kinematics, out outward);
            ghosted = PassesRocks;
            if (embedded) return new KeystoneEffect(Vector2.zero, Vector2.zero, outward * pushOutAcceleration);
            if (!Active) return default;
            if (kinematics.Speed > baseMaxSpeed) CreditActivation();
            return orbiting ? Orbit(in kinematics, dt) : default;
        }

        protected override void OnReset()
        {
            ribbon.Clear();
            nextBurn.Clear();
            charge = 1f;
            skims = 0;
            skimmed = null;
            sinceSkim = 0f;
            embedded = false;
            ghosted = false;
        }

        private void StepRibbon(in Kinematics kinematics, float dt)
        {
            ribbon.Prune(Clock - ribbonLifetime);
            if (Active && Behaviours.Holds(afterburnerRibbon))
                ribbon.Record(kinematics.pos, Clock, Activations, ribbonSpacing);
            if (!ribbon.TryBounds(ribbonHalfWidth, out var centre, out var radius))
            {
                nextBurn.Clear();
                return;
            }

            ribbonEnemies.Clear();
            var count = Physics.OverlapSphereNonAlloc(GamePlane.PlanePointToWorld(centre), radius,
                ribbonHulls, 1 << LayerIds.Ship, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!TryEnemy(ribbonHulls[i], out var enemy) || !ribbonEnemies.Add(enemy)) continue;
                var body = enemy.Rigidbody;
                var at = GamePlane.WorldPointToPlane(body.worldCenterOfMass);
                if (!ribbon.Contains(at, ribbonHalfWidth)) continue;

                var velocity = GamePlane.PlaneDirToWorld(GamePlane.WorldDirToPlane(body.linearVelocity));
                var acceleration = Mathf.Min(ribbonDragAcceleration, velocity.magnitude / dt);
                body.AddForce(-velocity.normalized * acceleration, ForceMode.Acceleration);
                if (nextBurn.TryGetValue(enemy, out var due) && Clock < due) continue;
                nextBurn[enemy] = Clock + ribbonBurnTickSeconds;
                enemy.Damage.TakeDamage(new DamageInfo(ribbonBurnDamage, DamageKind.ConcussionWave, Host.Ship.Id,
                    0f, Vector3.zero, GamePlane.PlanePointToWorld(at), attacker: Host.Ship));
            }
        }

        // Each new nearest rock in reach adds a stack; staying in reach holds them, leaving every rock lets them lapse.
        private void Skim(in Kinematics kinematics, float dt, bool orbiting)
        {
            if (!orbiting)
            {
                skims = 0;
                skimmed = null;
                return;
            }
            var near = TryNearestRock(kinematics.pos, skimReach, out _, out var rock);
            if (near && rock != skimmed)
            {
                var stacked = Mathf.Min(skims + 1, skimMaxStacks);
                if (stacked > skims) Pop(new Word($"ORBIT x{stacked}", OrbitInk), Body.worldCenterOfMass);
                skims = stacked;
            }
            skimmed = near ? rock : null;
            sinceSkim = near ? 0f : sinceSkim + dt;
            if (sinceSkim >= skimHold) skims = 0;
        }

        private float Charge(in Kinematics kinematics)
        {
            if (!TryNearestEnemy(kinematics.pos, out var enemy)) return 1f;
            var toward = enemy - kinematics.pos;
            if (toward.sqrMagnitude < 1e-6f) return 1f;
            return 1f + relentlessGain * Vector2.Dot(kinematics.Forward, toward.normalized);
        }

        // A concealed enemy is hidden from the charge as from every other sensor.
        private bool TryNearestEnemy(Vector2 pos, out Vector2 at)
        {
            at = default;
            var found = false;
            var nearest = float.PositiveInfinity;
            var hulls = PhysicsBuffers.GetColliderBuffer(64);
            var count = Physics.OverlapSphereNonAlloc(GamePlane.PlanePointToWorld(pos), relentlessRange, hulls,
                1 << LayerIds.Ship, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                if (!TryEnemy(hulls[i], out var enemy) || enemy.Lock.IsConcealed) continue;
                var enemyPos = GamePlane.WorldPointToPlane(enemy.Rigidbody.worldCenterOfMass);
                var distance = (enemyPos - pos).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                at = enemyPos;
                found = true;
            }
            return found;
        }

        // The course turns toward the tangent of the circle around the rock, at most the rate that
        // circle needs, and only once the rock is abeam; ahead of abeam the course already clears it.
        private KeystoneEffect Orbit(in Kinematics kinematics, float dt)
        {
            var speed = kinematics.Speed;
            if (Turn == 0f || speed < 1e-3f || !TryNearestRock(kinematics.pos, orbitReach, out var centre, out _)) return default;
            var toRock = centre - kinematics.pos;
            var distance = toRock.magnitude;
            if (distance < 1e-3f || Vector2.Dot(kinematics.Forward, toRock) < 0f) return default;
            var side = Mathf.Sign(kinematics.vel.x * toRock.y - kinematics.vel.y * toRock.x);
            if (side != Mathf.Sign(Turn)) return default;

            var inward = toRock / distance;
            var tangent = side > 0f ? new Vector2(inward.y, -inward.x) : new Vector2(-inward.y, inward.x);
            var bend = Vector2.SignedAngle(kinematics.vel, tangent);
            if (Mathf.Sign(bend) != side) return default;
            var turn = side * Mathf.Min(Mathf.Abs(bend), speed * dt / distance * Mathf.Rad2Deg);
            var bent = (Vector2)(Quaternion.AngleAxis(turn, Vector3.forward) * kinematics.vel);
            return new KeystoneEffect(Vector2.zero, Vector2.zero, (bent - kinematics.vel) / dt);
        }

        // Along the penetration out of every rock the hull colliders overlap; false once they overlap none.
        private bool TryOutOfRocks(in Kinematics kinematics, out Vector2 outward)
        {
            outward = default;
            var touching = false;
            foreach (var hull in Host.Ship.Hulls)
            {
                var bounds = hull.bounds;
                var count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, nearby, Quaternion.identity,
                    1 << LayerIds.Asteroid, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < count; i++)
                {
                    var rock = nearby[i];
                    if (!Physics.ComputePenetration(hull, hull.transform.position, hull.transform.rotation,
                            rock, rock.transform.position, rock.transform.rotation, out var normal, out _))
                        continue;
                    touching = true;
                    outward += GamePlane.WorldDirToPlane(normal);
                }
            }
            if (!touching) return false;
            outward = outward.sqrMagnitude > 1e-6f ? outward.normalized : kinematics.Forward;
            return true;
        }

        public override bool CountsForOrbit(Collider rock) => Behaviours.Holds(orbit) && BigEnoughToOrbit(rock.bounds);

        public override float OrbitReach => skimReach;

        private bool BigEnoughToOrbit(Bounds bounds)
        {
            var extents = GamePlane.WorldDirToPlane(bounds.extents);
            return (Mathf.Abs(extents.x) + Mathf.Abs(extents.y)) * 0.5f >= orbitMinRadius;
        }

        private bool TryNearestRock(Vector2 pos, float reach, out Vector2 centre, out Collider rock)
        {
            centre = default;
            rock = null;
            var found = false;
            var nearest = float.PositiveInfinity;
            var count = Physics.OverlapSphereNonAlloc(GamePlane.PlanePointToWorld(pos), Host.Radius + reach, nearby,
                1 << LayerIds.Asteroid, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < count; i++)
            {
                var bounds = nearby[i].bounds;
                if (!BigEnoughToOrbit(bounds)) continue;
                var at = GamePlane.WorldPointToPlane(bounds.center);
                var distance = (at - pos).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                centre = at;
                rock = nearby[i];
                found = true;
            }
            return found;
        }
    }
}
