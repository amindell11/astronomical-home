using System;
using AI.Context;
using AI.Gunnery;
using AI.Navigation.MPC;
using Combat;
using Combat.Weapons;
using Movement;
using Ships.Command;
using UnityEngine;
using Combat.Targeting;
using Ships.Registry;
using Substrate;
using Utils;

namespace AI
{
    public class Gunner : MonoBehaviour
    {
        private const float FriendlyCrossingTolerance = 0.2f;

        internal IWeaponContext weapons;
        private IWeapons actuator;
        private Func<Kinematics> pose;
        private AimPerception perception;
        private IShipRegistry registry;
        private ShipId selfId;
        private int shipMask;
        private readonly RaycastHit[] laneHits = new RaycastHit[16];

        private Vector2 targetPos;
        private Vector2 targetVel;
        private bool hasTarget;
        private bool prevPrimaryHeld;
        private bool prevSecondaryHeld;
        private float primaryLaneBlockedFor;
        private float secondaryLaneBlockedFor;

        /// <summary>The aim slot's intercept point (world space), for diagnostics/gizmos.</summary>
        internal Vector3 Target { get; private set; }
        public bool HasTarget => hasTarget;
        public float FireConfidence => perception.FireConfidence;

        private void ClearTarget() => Target = Vector3.zero;

        public void Initialize(IWeaponContext weapons, IWeapons actuator, Func<Kinematics> poseFunc,
            AimSettings aimSettings, SeedScope aimScope, ShipId selfId, IShipRegistry registry)
        {
            if (!aimSettings)
                throw new ArgumentNullException(nameof(aimSettings),
                    $"{name}: an armed AI pilot needs AimSettings, assigned on its AIFlight.");
            this.weapons = weapons;
            this.actuator = actuator;
            pose = poseFunc;
            this.selfId = selfId;
            this.registry = registry;
            shipMask = LayerIds.Mask(LayerIds.Ship);
            perception = new AimPerception(aimSettings, aimScope);
        }

        /// <summary>Drops the tracked target and aim point, restoring the freshly-initialized gunner.</summary>
        public void ResetState()
        {
            hasTarget = false;
            targetPos = default;
            targetVel = default;
            prevPrimaryHeld = false;
            prevSecondaryHeld = false;
            primaryLaneBlockedFor = 0f;
            secondaryLaneBlockedFor = 0f;
            perception.Reset();
            ClearTarget();
        }

        /// <summary>Pushes each slot's raw trigger every step; pressed marks only the step held rises.</summary>
        public void Fire(bool engagePrimary, bool engageSecondary)
        {
            var slots = weapons.Slots;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var engage = slot == WeaponSlot.Primary ? engagePrimary : engageSecondary;
                Trigger(slot, engage && hasTarget, AimPointFor(slot), null);
            }
        }

        /// <summary>Shoots the weapon slot at a body the pilot knows exactly, such as the rock a tether pins it to, and holds the ordnance. Perception, which reads a target ship, is skipped, and the tracked target stays for after.</summary>
        public void FireAt(Vector2 pos, Vector2 vel, Transform body)
        {
            var slots = weapons.Slots;
            for (var i = 0; i < slots.Count; i++)
            {
                var slot = slots[i];
                var aim = GamePlane.PlanePointToWorld(weapons.AimPoint(slot, pose(), pos, vel));
                Trigger(slot, slot == WeaponSlot.Primary, aim, body);
            }
        }

        private void Trigger(WeaponSlot slot, bool engage, Vector3 aim, Transform aimedBody)
        {
            var sight = weapons.Sight(slot);
            var mount = weapons.Mount(slot);
            var rearDrop = mount && mount.DropsBehindShip;
            ref var laneBlockedFor = ref slot == WeaponSlot.Primary ? ref primaryLaneBlockedFor : ref secondaryLaneBlockedFor;
            var held = engage && sight != null
                && (rearDrop || LaneClear(sight.FirePoint, aim, mount, ref laneBlockedFor))
                && (aimedBody ? sight.Evaluate(aim, aimedBody) : sight.Evaluate(aim));
            if (slot == WeaponSlot.Primary) FireSlot(slot, held, aim, ref prevPrimaryHeld);
            else FireSlot(slot, held, aim, ref prevSecondaryHeld);
        }

        /// <summary>Whether the nearest ship between fire point and aim, the shooter aside, is friendly.</summary>
        private bool FriendlyInFiringLane(Vector3 from, Vector3 aim)
        {
            var toAim = aim - from;
            var count = Physics.RaycastNonAlloc(from, toAim, laneHits, toAim.magnitude, shipMask,
                QueryTriggerInteraction.Ignore);
            var nearest = float.MaxValue;
            var friendly = false;
            for (var i = 0; i < count; i++)
            {
                var hit = laneHits[i];
                var resolved = registry.TryGetShipId(hit.collider, out var id);
                if ((resolved && id == selfId) || hit.distance >= nearest) continue;
                nearest = hit.distance;
                friendly = resolved && registry.IsFriendly(selfId, id);
            }
            return friendly;
        }

        // A friendly crossing mid-charge gets a moment to clear; a fresh charge or the discharge needs a clear lane.
        private bool LaneClear(Vector3 from, Vector3 aim, WeaponComponent mount, ref float blockedFor)
        {
            if (!FriendlyInFiringLane(from, aim))
            {
                blockedFor = 0f;
                return true;
            }
            blockedFor += Time.fixedDeltaTime;
            var charge = mount ? mount.Charge : null;
            var midCharge = charge && charge.ChargePct > 0f && !charge.FullAfterHeldStep(Time.fixedDeltaTime);
            return midCharge && blockedFor <= FriendlyCrossingTolerance;
        }

        private void FireSlot(WeaponSlot slot, bool held, Vector3 aim, ref bool prevHeld)
        {
            var cmd = new WeaponCommand { held = held, pressed = held && !prevHeld, targetPoint = aim };
            prevHeld = held;
            actuator.Fire(slot, cmd);
        }

        /// <summary>Bearing to the aim slot's aim point and its rate; none without a target.</summary>
        public AimReference PrimaryAimReference() =>
            hasTarget ? AimReferenceAt(SeenPos(weapons.AimSlot), targetVel) : AimReference.None;

        /// <summary>Bearing to the aim slot's aim point at a known position and velocity, and its rate.</summary>
        public AimReference AimReferenceAt(Vector2 pos, Vector2 vel)
        {
            var self = pose();
            var slot = weapons.AimSlot;
            var toAim = TargetingMath.AimPoint(in self, pos, vel, weapons.ProjectileSpeed(slot),
                out var aimVel) - self.pos;
            var rangeSq = toAim.sqrMagnitude;
            // On top of the aim point the bearing is undefined.
            if (rangeSq < 0.01f) return AimReference.None;

            var relVel = aimVel - self.vel;
            return new AimReference(Mathf.Atan2(-toAim.x, toAim.y),
                (toAim.x * relVel.y - toAim.y * relVel.x) / rangeSq);
        }

        internal Vector3 AimPointFor(WeaponSlot slot) =>
            GamePlane.PlanePointToWorld(weapons.AimPoint(slot, pose(), SeenPos(slot), targetVel));

        // A hitscan shot lands now, so it leads the late sighting by its age; a later jink still beats it.
        private Vector2 SeenPos(WeaponSlot slot) =>
            weapons.ProjectileSpeed(slot) > 0f ? targetPos : targetPos + targetVel * perception.SeenAge;

        /// <summary>Stores the fire lane's anchor as perceived, for per-slot firing solutions and the aim reference.</summary>
        public void Aim(in EnemyTarget anchor)
        {
            var aimed = weapons.Mount(weapons.AimSlot);
            perception.Perceive(pose(), in anchor, Time.fixedTimeAsDouble, aimed ? aimed.FireRange : 0f,
                out targetPos, out targetVel);
            hasTarget = true;
            Target = AimPointFor(weapons.AimSlot);
        }

        /// <summary>Drops the aim without dropping the weapons: the slots stay the gunner's, it just has nothing to shoot at.</summary>
        public void HoldFire()
        {
            hasTarget = false;
            ClearTarget();
        }
    }
}
