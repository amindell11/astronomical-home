using System;
using System.Collections.Generic;
using Asteroids;
using Balance;
using Combat.Projectiles;
using Movement;
using Substrate;
using UnityEngine;
using Utils;

namespace Ships.Keystones.Kits
{
    /// <summary>
    /// Apsis prototype: a press opens a catch window that swallows nearby enemy shots and light rocks.
    /// Caught shots leave as host lasers when the window ends or a fresh press follows a release.
    /// Held rocks ride a spring-damper orbit, then take one throw impulse. Player use only.
    /// </summary>
    public sealed class EventHorizon : Keystone
    {
        private const float RestoreSeconds = 0.5f;
        private const float AimDeadzone = 0.5f;
        private const float ReleaseSeconds = 0.1f;

        [Tooltip("Seconds the catch window stays open after the press. Longer windows catch more shots and rocks; 1.5 to 3 is the playable band.")]
        [Stat, SerializeField, Min(0.01f)] private float window = 2f;

        [Tooltip("Catch reach in world units from the ship's centre of mass. Larger radii swallow shots and rocks from farther out; 5 to 10 reads as a close field.")]
        [Stat, SerializeField, Min(0.01f)] private float catchRadius = 7f;

        [Tooltip("Most enemy shots held at once. When full, later shots pass and can hit; 8 to 24 is the prototype band.")]
        [Stat, SerializeField, Min(1)] private int capacity = 16;

        [Tooltip("Heaviest rock, in kilograms, the field will hold. Raise to catch larger asteroids; rocks above this mass fly through.")]
        [Stat, SerializeField, Min(0.01f)] private float maxRockMass = 6000f;

        [Tooltip("Most rocks held at once. Extra light rocks inside the catch radius stay free; 2 to 6 is the prototype band.")]
        [Stat, SerializeField, Min(1)] private int rockCapacity = 4;

        [Tooltip("Orbit radius in world units around the ship. Held rocks spring toward this circle; keep it inside the catch radius.")]
        [Stat, SerializeField, Min(0.01f)] private float orbitRadius = 4.5f;

        [Tooltip("Orbit turn rate in degrees per second. Higher values spin held rocks faster around the hull.")]
        [Stat, SerializeField] private float orbitRate = 200f;

        [Tooltip("Spring stiffness pulling a held rock toward its orbit slot, in 1/s². Higher values snap rocks onto the circle faster.")]
        [Stat, SerializeField, Min(0f)] private float orbitSpring = 36f;

        [Tooltip("Damping on a held rock's velocity error relative to its orbit slot, in 1/s. Higher values kill leftover drift.")]
        [Stat, SerializeField, Min(0f)] private float orbitDamper = 10f;

        [Tooltip("Cap on the orbit acceleration, in units per second squared. Lower values keep a heavy rock from jerking.")]
        [Stat, SerializeField, Min(0.01f)] private float orbitMaxAccel = 60f;

        [Tooltip("Speed in units per second a thrown rock is brought to along the throw. Higher values hurl rocks harder.")]
        [Stat, SerializeField, Min(0.01f)] private float rockThrowSpeed = 28f;

        [Tooltip("Laser prefab fired for each caught shot. It carries that shot's recorded damage.")]
        [Stat, SerializeField] private Laser thrownShot;

        [Tooltip("Tint painted onto thrown lasers so they read as Apsis fire.")]
        [SerializeField] private Color thrownTint = new(0.35f, 0.95f, 0.9f, 1f);

        [Tooltip("Multiplier on the total caught damage when the shots are thrown. 1 conserves damage; raise to make the throw hit harder.")]
        [Stat, SerializeField, Min(0f)] private float thrownDamageScale = 1f;

        [Tooltip("Damage thrown for a caught shot that carries none of its own, such as a grenade or a mine. 24 matches one laser bolt.")]
        [Stat, SerializeField, Min(0f)] private float dudDamage = 24f;

        private readonly List<MonoBehaviour> live = new();
        private readonly List<float> caughtDamage = new();
        private readonly List<HeldRock> heldRocks = new();
        private readonly List<PendingRestore> restoring = new();
        private Collider[] shipColliders = Array.Empty<Collider>();
        private bool open;
        private bool releasedSinceOpen;
        private float lastHeldAt;
        private float orbitAngle;

        public override string DisplayName => "Event Horizon";
        public float CatchRadius => catchRadius;
        public float OrbitRadius => orbitRadius;
        public int Capacity => capacity;
        public int CaughtShots => caughtDamage.Count;
        public float OrbitAngle => orbitAngle;
        public float WindowLeft => open ? Mathf.Clamp01(1f - SinceActivation / window) : 0f;
        public override bool Active => open;
        public override bool FollowUpOpen => open;
        internal override bool HoldsFire => open;
        protected override bool TakesPressOnCooldown => open;

        public event Action Caught;
        public event Action Thrown;

        protected override KeystoneEffect Activate(in Kinematics kinematics, Vector2? target)
        {
            DropAll();
            open = true;
            releasedSinceOpen = false;
            lastHeldAt = Clock;
            orbitAngle = 0f;
            CacheShipColliders();
            return default;
        }

        // A held press reads as released on every extra fixed step in a frame, so a release must last.
        protected override KeystoneEffect Idle(in Kinematics kinematics, float input)
        {
            if (!open) return default;
            if (input == 0f)
            {
                releasedSinceOpen |= Clock - lastHeldAt >= ReleaseSeconds;
                return default;
            }
            lastHeldAt = Clock;
            if (!releasedSinceOpen) return default;
            Throw(in kinematics);
            return default;
        }

        protected override KeystoneEffect Sustain(in Kinematics kinematics, float dt, float baseMaxSpeed)
        {
            TickRestores();
            if (!open) return default;
            orbitAngle = Mathf.Repeat(orbitAngle + orbitRate * dt, 360f);
            CatchShots();
            CatchRocks();
            HoldRocks();
            if (SinceActivation >= window) Throw(in kinematics);
            return default;
        }

        protected override void OnReset() => DropAll();

        private void OnDisable() => DropAll();

        private void CatchShots()
        {
            if (Host.Projectiles == null)
                throw new InvalidOperationException($"{name} catches shots on a host that tracks none.");

            live.Clear();
            Host.Projectiles.ForEachLive(live.Add);
            var center = GamePlane.WorldPointOnPlane(Body.worldCenterOfMass);
            for (var i = 0; i < live.Count; i++)
            {
                if (caughtDamage.Count >= capacity) return;
                var shot = live[i] as ProjectileBase;
                if (!TryCatch(shot, center)) continue;
                caughtDamage.Add(shot.FullDamage > 0f ? shot.FullDamage : dudDamage);
                shot.ReturnToPoolImmediate();
                Caught?.Invoke();
            }
        }

        private bool TryCatch(ProjectileBase shot, Vector3 center)
        {
            if (!shot || !shot.gameObject.activeInHierarchy || shot.Dead) return false;
            if (Host.Shooter != null && shot.Shooter == Host.Shooter) return false;
            var owner = shot.Shooter as Ship;
            if (owner && Host.Ship && owner.teamNumber == Host.Ship.teamNumber) return false;
            if (!Catchable(shot)) return false;
            var offset = GamePlane.WorldPointOnPlane(shot.transform.position) - center;
            return offset.sqrMagnitude <= catchRadius * catchRadius;
        }

        // Plasma bubbles stay uncaught: they are neither bolts, pellets, missiles, nor the named ordnance.
        private static bool Catchable(ProjectileBase shot) =>
            shot is Laser or Missile or Grenade or IonMine or Harpoon;

        private void CatchRocks()
        {
            if (heldRocks.Count >= rockCapacity) return;
            var center = GamePlane.WorldPointOnPlane(Body.worldCenterOfMass);
            var buffer = PhysicsBuffers.GetColliderBuffer(64);
            var hits = Physics.OverlapSphereNonAlloc(center, catchRadius, buffer, 1 << LayerIds.Asteroid,
                QueryTriggerInteraction.Ignore);
            while (hits == buffer.Length)
            {
                buffer = PhysicsBuffers.GetColliderBuffer(buffer.Length * 2);
                hits = Physics.OverlapSphereNonAlloc(center, catchRadius, buffer, 1 << LayerIds.Asteroid,
                    QueryTriggerInteraction.Ignore);
            }

            for (var i = 0; i < hits && heldRocks.Count < rockCapacity; i++)
            {
                var body = buffer[i].attachedRigidbody;
                if (!body || body.mass > maxRockMass) continue;
                var rock = buffer[i].GetComponentInParent<AsteroidController>();
                if (!rock || Holding(rock)) continue;
                var offset = GamePlane.WorldPointOnPlane(body.worldCenterOfMass) - center;
                if (offset.sqrMagnitude > catchRadius * catchRadius) continue;
                Hold(rock, buffer[i]);
            }
        }

        private bool Holding(AsteroidController rock)
        {
            for (var i = 0; i < heldRocks.Count; i++)
                if (heldRocks[i].Rock == rock) return true;
            return false;
        }

        private void Hold(AsteroidController rock, Collider collider)
        {
            var held = new HeldRock(rock, rock.SpawnEpoch, collider);
            heldRocks.Add(held);
            SetIgnore(held, true);
            Caught?.Invoke();
        }

        private void HoldRocks()
        {
            var center = GamePlane.WorldPointToPlane(Body.worldCenterOfMass);
            var shipVel = GamePlane.WorldDirToPlane(Body.linearVelocity);
            var count = heldRocks.Count;
            for (var i = count - 1; i >= 0; i--)
            {
                var held = heldRocks[i];
                if (!Alive(held))
                {
                    SetIgnore(held, false);
                    heldRocks.RemoveAt(i);
                    continue;
                }

                var slotAngle = (orbitAngle + 360f * i / count) * Mathf.Deg2Rad;
                var radial = new Vector2(Mathf.Cos(slotAngle), Mathf.Sin(slotAngle));
                var slot = center + radial * orbitRadius;
                var tangent = new Vector2(-radial.y, radial.x);
                var slotVel = shipVel + tangent * (orbitRate * Mathf.Deg2Rad * orbitRadius);
                var rockPos = GamePlane.WorldPointToPlane(held.Rock.Rb.worldCenterOfMass);
                var rockVel = GamePlane.WorldDirToPlane(held.Rock.Rb.linearVelocity);
                var accel = orbitSpring * (slot - rockPos) - orbitDamper * (rockVel - slotVel);
                accel = Vector2.ClampMagnitude(accel, orbitMaxAccel);
                held.Rock.Rb.AddForce(GamePlane.PlaneDirToWorld(accel), ForceMode.Acceleration);
            }
        }

        private static bool Alive(in HeldRock held) =>
            held.Rock && held.Rock.gameObject.activeInHierarchy && held.Rock.SpawnEpoch == held.Epoch;

        private void Throw(in Kinematics kinematics)
        {
            if (!open) return;
            open = false;
            var from = GamePlane.WorldPointToPlane(Body.worldCenterOfMass);
            var dir = ThrowDir(from, kinematics.Forward);
            var targetPoint = GamePlane.PlanePointToWorld(from + dir);
            if (Target is { } aim && (aim - from).magnitude >= AimDeadzone)
                targetPoint = GamePlane.PlanePointToWorld(aim);

            var thrown = 0;
            thrown += ThrowShots(from, dir, targetPoint);
            thrown += ThrowRocks(dir);
            if (thrown > 0) CreditActivation();
            Thrown?.Invoke();
        }

        private Vector2 ThrowDir(Vector2 from, Vector2 nose)
        {
            if (Target is { } aim)
            {
                var offset = aim - from;
                if (offset.magnitude >= AimDeadzone) return offset.normalized;
            }
            return nose.sqrMagnitude > 1e-8f ? nose.normalized : Vector2.up;
        }

        private int ThrowShots(Vector2 from, Vector2 dir, Vector3 targetPoint)
        {
            if (caughtDamage.Count == 0) return 0;
            if (!thrownShot)
                throw new InvalidOperationException($"{name} throws with no laser prefab.");
            if (Host.Shooter == null || Host.Projectiles == null)
                throw new InvalidOperationException($"{name} throws shots on a host that fires nothing.");

            var count = caughtDamage.Count;
            var worldDir = GamePlane.PlaneDirToWorld(dir);
            for (var i = 0; i < count; i++)
            {
                var slotAngle = (orbitAngle + 360f * i / count) * Mathf.Deg2Rad;
                var slot = from + new Vector2(Mathf.Cos(slotAngle), Mathf.Sin(slotAngle)) * orbitRadius;
                var origin = GamePlane.PlanePointToWorld(slot);
                var aim = GamePlane.WorldDirOnPlane(targetPoint - origin);
                if (aim.sqrMagnitude < 1e-8f) aim = worldDir;
                var shot = SimplePool<Laser>.Get(thrownShot, origin, GamePlane.PlanePose(GamePlane.Normal, aim));
                shot.Initialize(Host.Shooter);
                shot.SetDamageScale(caughtDamage[i] * thrownDamageScale / shot.Damage);
                shot.Paint(thrownTint);
                Host.Projectiles.Register(shot, shot.ReturnToPoolImmediate);
                shot.Launch(aim, targetPoint);
            }
            caughtDamage.Clear();
            return count;
        }

        private int ThrowRocks(Vector2 dir)
        {
            var worldDir = GamePlane.PlaneDirToWorld(dir);
            var thrown = 0;
            for (var i = 0; i < heldRocks.Count; i++)
            {
                var held = heldRocks[i];
                if (!Alive(held))
                {
                    SetIgnore(held, false);
                    continue;
                }
                var along = Vector3.Dot(held.Rock.Rb.linearVelocity, worldDir);
                var delta = worldDir * (rockThrowSpeed - along);
                held.Rock.Rb.AddForce(delta * held.Rock.Rb.mass, ForceMode.Impulse);
                restoring.Add(new PendingRestore(held, Clock + RestoreSeconds));
                thrown++;
            }
            heldRocks.Clear();
            return thrown;
        }

        private void TickRestores()
        {
            var center = Body ? GamePlane.WorldPointOnPlane(Body.worldCenterOfMass) : Vector3.zero;
            for (var i = restoring.Count - 1; i >= 0; i--)
            {
                var pending = restoring[i];
                var gone = !Alive(pending.Held);
                var clear = gone || Clock >= pending.Until || ClearOfShip(pending.Held, center);
                if (!clear) continue;
                SetIgnore(pending.Held, false);
                restoring.RemoveAt(i);
            }
        }

        private bool ClearOfShip(in HeldRock held, Vector3 center)
        {
            if (!held.Rock) return true;
            var gap = Vector3.Distance(GamePlane.WorldPointOnPlane(held.Rock.Rb.worldCenterOfMass), center);
            return gap > Host.Radius + held.Rock.Radius + 0.25f;
        }

        private void DropAll()
        {
            open = false;
            releasedSinceOpen = false;
            caughtDamage.Clear();
            for (var i = 0; i < heldRocks.Count; i++)
                SetIgnore(heldRocks[i], false);
            heldRocks.Clear();
            for (var i = 0; i < restoring.Count; i++)
                SetIgnore(restoring[i].Held, false);
            restoring.Clear();
        }

        private void CacheShipColliders()
        {
            if (Host.Ship && Host.Ship.Colliders != null)
                shipColliders = Host.Ship.Colliders;
            else if (Body)
                shipColliders = Body.GetComponentsInChildren<Collider>();
        }

        private void SetIgnore(in HeldRock held, bool ignore)
        {
            if (!held.Collider) return;
            for (var i = 0; i < shipColliders.Length; i++)
                if (shipColliders[i]) Physics.IgnoreCollision(held.Collider, shipColliders[i], ignore);
        }

        private readonly struct HeldRock
        {
            public readonly AsteroidController Rock;
            public readonly int Epoch;
            public readonly Collider Collider;

            public HeldRock(AsteroidController rock, int epoch, Collider collider)
            {
                Rock = rock;
                Epoch = epoch;
                Collider = collider;
            }
        }

        private readonly struct PendingRestore
        {
            public readonly HeldRock Held;
            public readonly float Until;

            public PendingRestore(HeldRock held, float until)
            {
                Held = held;
                Until = until;
            }
        }
    }
}
