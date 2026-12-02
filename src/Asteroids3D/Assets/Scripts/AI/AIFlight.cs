using AI.Context;
using AI.Gunnery;
using AI.Navigation;
using AI.Scanning;
using System;
using Movement;
using AI.Navigation.MPC;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Unity.Mathematics;
using UnityEngine;
using Ships.Registry;
using AI.Strategy;

namespace AI
{
    [RequireComponent(typeof(Navigator))]
    [RequireComponent(typeof(Scout))]

    // Before MovementController (50), so the pilot command drives the same physics tick.
    [DefaultExecutionOrder(10)]
    public class AIFlight : Flight
    {
        private const uint NavStream = 1;
        private const uint GunnerStream = 2;
        // Fraction of its ship's top speed and thrust a limping pilot flies at.
        private const float LimpScale = 0.6f;

        [Header("Keystone")]
        [Tooltip("Never fires the ship's keystone. Every minion pilot sets it.")]
        [SerializeField] internal bool suppressKeystone;

        [Header("Gunnery")]
        [Tooltip("How well this pilot's Gunner sees its target. An armed pilot without one fails at spawn.")]
        [SerializeField] internal AimSettings aimSettings;

        [Header("Limp")]
        [Tooltip("Hull % below which this pilot flies its ship slower and never fires its keystone. 0 never limps.")]
        [SerializeField, Range(0f, 100f)] private float limpBelowHull;

        protected ShipControl control;
        protected IShipRegistry registry;
        protected IObstacleField field;
        private bool sensingWired;
        protected bool systemsInitialized;

        // Per-slot engage gates, latched from the last decision; the Gunner owns trigger timing.
        private bool engagePrimary;
        private bool engageSecondary;
        // The keystone lane, latched beside the triggers.
        private KeystoneUse keystoneUse;
        private bool hasEngaged;
        private float engagedFor;
        private EnemyTarget anchorTarget;

        internal AIContext context;
        private LimpingShip limpingShip;
        private LimpingShip limpingHull;
        private bool jumpRequested;

        public Scout Scout { get; private set; }
        public Navigator Navigator { get; private set; }
        // Gunner is optional: an unarmed (peaceful) ship has no Gunner component.
        public Gunner Gunner { get; private set; }
        // Brain is optional too: the harness pilots author none and install one per episode.
        public Brain Brain { get; private set; }

        protected virtual void Awake()
        {
            Navigator = GetComponent<Navigator>();
            Scout = GetComponent<Scout>();
            Gunner = GetComponent<Gunner>();
            Brain = GetComponent<Brain>();
        }

        /// <summary>Swaps the decision component, retiring whatever was installed before. The sole install path: an AddComponent that went around it would leave a ship whose decisions nothing reads.</summary>
        internal T InstallBrain<T>() where T : Brain => (T)InstallBrain(host => host.AddComponent<T>());

        /// <summary>Install overload for callers whose brain type is only known at runtime — the archetype switch hands its own attach step in rather than reproducing the swap.</summary>
        internal Brain InstallBrain(Func<GameObject, Brain> attach)
        {
            if (Brain) DestroyImmediate(Brain);
            Brain = attach(gameObject);
            return Brain;
        }

        internal void FollowLeader(Ship leader, int place)
        {
            if (!systemsInitialized)
                throw new InvalidOperationException($"{name} cannot follow a leader before its systems initialise.");
            context.FollowLeader(leader, place);
        }

        internal void HuntBySight(Ship known)
        {
            if (!systemsInitialized)
                throw new InvalidOperationException($"{name} cannot hunt by sight before its systems initialise.");
            context.Senses.LimitToSight(known);
        }

        /// <summary>What this ship senses: the registry it scans for ships and the obstacle field it scans for rocks (null for none). Set by the unit service at wiring, before the systems initialise.</summary>
        public void SetSensing(IShipRegistry shipRegistry, IObstacleField obstacleField)
        {
            registry = shipRegistry ?? throw new ArgumentNullException(nameof(shipRegistry));
            field = obstacleField;
            sensingWired = true;
            TryInitializeSystems();
        }

        public override void Initialize(in ShipControl control)
        {
            this.control = control;
            TryInitializeSystems();
        }

        private void TryInitializeSystems()
        {
            if (systemsInitialized || control.Ship == null || !sensingWired) return;
            var self = control.Ship;
            limpingShip = new LimpingShip(self, limpBelowHull, LimpScale, LimpScale);
            // The motion model keeps the hull's real speed cap; only the pilot's chosen speed drops.
            limpingHull = new LimpingShip(self, limpBelowHull, 1f, LimpScale);
            Func<Kinematics> pose = () => self.Kinematics;
            var seed = control.DecisionSeed;

            // Dynamics is captured by value: an AI ship cannot live-re-equip.
            Scout.Initialize(self.Transform, self.Id, PeakDynamics(self), registry, field, control.Weapons);
            Navigator.Initialize(limpingHull, limpingHull.Dynamics, Scout, seed.Derive(NavStream),
                control.Weapons?.ProjectileSpeed(WeaponSlot.Primary) ?? 0f);
            if (Gunner && control.IsArmed)
                Gunner.Initialize(control.Weapons, control.WeaponActuator, pose, aimSettings,
                    seed.Derive(GunnerStream), self.Id, registry);

            context = new AIContext(limpingShip, Scout, PrimaryHoldRange());

            systemsInitialized = true;
        }

        /// <summary>Resets the parts this flight composed, mirroring the Initialize cascade; RNG streams re-derive from the spawn seed.</summary>
        public override void ResetState()
        {
            if (!systemsInitialized) return;
            Scout.ResetState();
            Navigator.ResetState();
            if (Gunner) Gunner.ResetState();
            engagePrimary = false;
            engageSecondary = false;
            keystoneUse = KeystoneUse.Hold;
            jumpRequested = false;
            hasEngaged = false;
            engagedFor = 0f;
            context = new AIContext(limpingShip, Scout, PrimaryHoldRange());
            if (Brain) Brain.ResetState();
        }

        protected virtual void FixedUpdate()
        {
            if (!systemsInitialized) return;

            if (Brain && Brain.isActiveAndEnabled)
            {
                if (!Brain.SensesHeld) context.Update(Time.fixedDeltaTime);
                Route(Brain.Tick(context));
            }

            var keystone = control.Keystone;
            var anchored = context.Anchor;
            var seeking = keystone && anchored.HasValue && keystone.SeeksContact;
            Navigator.ExemptFromAvoidance(seeking ? anchored.Value : ShipId.Invalid);

            hasEngaged |= Engaged;
            if (hasEngaged) engagedFor += Time.fixedDeltaTime;
            // An arriving enemy fights a moment before its kit strikes, so the player can read it.
            var held = keystone && engagedFor < keystone.FirstEngageHold;

            var canUseKeystone = !suppressKeystone && !held && !limpingShip.Limping && control.Ship.CanKeystone;
            var aimingAtRock = Navigator.sentence.aim.armed && Navigator.sentence.aim.referent != 0;
            var coupledEnabled = Navigator.mpcSettings && Navigator.mpcSettings.wActuatorPayoff > 0f;
            Dynamics? baseDynamics = null;
            var pack = coupledEnabled
                ? ActuatorPackBuilder.Build(control.Weapons, keystone, limpingHull.Dynamics, anchored.HasValue,
                    aimingAtRock, engagePrimary, engageSecondary, keystoneUse, canUseKeystone,
                    anchorTarget.dynamics.shipRadius, Gunner ? Gunner.FireConfidence : 1f, out baseDynamics)
                : default;

            // A ram flies the navigator's heading; the aim servo would yaw the dash off the sight.
            var aimRef = keystone && keystone.FliesNavigatorHeading || !Gunner
                ? AimReference.None
                : Gunner.PrimaryAimReference();
            var command = Navigator.ComputeCommand(in aimRef, in pack, anchored ?? ShipId.Invalid, baseDynamics);
            if (seeking) command.thrust = 1f;
            command.abilityTarget = Navigator.PlanEnd;

            var navResult = Navigator.LastResult;
            var mpcOwnsActuators = navResult.actuatorControlled != 0;
            var mpcModelsKeystone = mpcOwnsActuators && pack.keystone.active != 0;
            var mpcTrigger = mpcModelsKeystone && navResult.triggerKeystone != 0;
            var sightTrigger = !mpcModelsKeystone && SightFires(keystone);
            command.keystone = canUseKeystone && (keystoneUse == KeystoneUse.Press
                || keystoneUse == KeystoneUse.OnSight && (mpcTrigger || sightTrigger)) ? 1f : 0f;
            if (limpingShip.Limping && command.thrust > 0f) command.thrust *= LimpScale;
            control.Thrusters.Drive(command);

            var firePrimary = engagePrimary && (!mpcOwnsActuators || pack.primary.active == 0 || navResult.engagePrimary != 0);
            var fireSecondary = engageSecondary && (!mpcOwnsActuators || pack.secondary.active == 0 || navResult.engageSecondary != 0);
            if (Gunner) Gunner.Fire(firePrimary, fireSecondary);
        }

        /// <summary>Opens one decision and hands each lane to its own consumer; nothing consumes the decision whole. Every referent resolves once here, the anchor and the rock seats, so the nav and fire lanes cannot aim at different moments of the same tick, and a held decision re-resolves fresh each tick (extrapolation only ever bridges one tick).</summary>
        private void Route(BrainDecision? decision)
        {
            var concealed = false;
            if (decision.HasValue && decision.Value.nav.lastSeen)
            {
                HuntLastSeen(decision.Value.nav);
                return;
            }

            if (!decision.HasValue || !TryResolveAnchor(decision.Value.nav, out var anchor, out var anchorShip, out concealed))
            {
                Navigator.ResetNavigation();
                // No decision: the gunner keeps its last aim, unless the target concealed itself.
                engagePrimary = !concealed;
                engageSecondary = !concealed;
                if (concealed && Gunner) Gunner.HoldFire();
                keystoneUse = KeystoneUse.Hold;
                context.BindAnchor(null, null);
                return;
            }

            var decided = decision.Value;
            if (decided.recall)
                context.Senses.Recall();
            var nav = decided.nav;
            var seat1 = ResolveRock(nav.rockSeat1);
            var seat2 = ResolveRock(nav.rockSeat2);
            var seat3 = ResolveRock(nav.rockSeat3);
            Navigator.ApplyObjective(nav, anchor, seat1, seat2, seat3);
            engagePrimary = decided.engagePrimary;
            engageSecondary = decided.engageSecondary;
            keystoneUse = decided.keystone;
            context.BindAnchor(nav.TryGetAnchorId(out var bound) ? bound : null, anchorShip);
            anchorTarget = anchor;
            if (decided.jump && !jumpRequested)
            {
                jumpRequested = true;
                control.Jump.RequestJump();
            }

            if (!Gunner) return;
            var aim = nav.sentence.aim;
            if (aim.armed && aim.referent != 0)
            {
                // A dead rock holds fire until the next decision; its nav slot is already weight 0.
                var snapshot = aim.referent switch
                {
                    1 => seat1,
                    2 => seat2,
                    3 => seat3,
                    _ => default,
                };
                if (snapshot.valid)
                    Gunner.Aim(new Vector2(snapshot.pos.x, snapshot.pos.y), new Vector2(snapshot.vel.x, snapshot.vel.y));
                else
                    Gunner.HoldFire();
            }
            else if (nav.hasAnchor) Gunner.Aim(anchor);
            else Gunner.HoldFire();
        }

        // Binds the anchor to its last resolved pose, at rest, guns cold.
        private void HuntLastSeen(in NavObjective nav)
        {
            if (!nav.TryGetAnchorId(out var id) || context.Anchor != id)
                throw new InvalidOperationException($"{name} hunts a last-seen point only for the anchor it last resolved.");
            var seen = anchorTarget.kinematics;
            var lastSeen = anchorTarget;
            lastSeen.kinematics = new Kinematics(seen.pos, Vector2.zero, seen.yaw, 0f, 0f);
            Navigator.ApplyObjective(nav, lastSeen);
            engagePrimary = false;
            engageSecondary = false;
            keystoneUse = KeystoneUse.Hold;
            if (Gunner) Gunner.HoldFire();
        }

        private bool Engaged => context.Anchor.HasValue && (engagePrimary || engageSecondary);

        // The sight only adds an activation for an engaged flight; it never vetoes the brain's.
        private bool SightFires(Keystone keystone) =>
            keystone && Engaged
            && keystone.ShouldActivate(new KeystoneContext(control.Ship.Kinematics, control.Ship.Dynamics.mass, control.Ship.Dynamics.maxSpeed, anchorTarget.kinematics,
                Desired(Navigator.CostVelocityReference), Navigator.PlanEnd, control.Ship.ShieldPct,
                anchorTarget.dynamics.shipRadius));

        private float? PrimaryHoldRange() => control.Weapons?.HoldRange(WeaponSlot.Primary);

        // The scout sizes its look-ahead once, so it must cover the keystone's raised cap.
        private Dynamics PeakDynamics(IShipStatus self) =>
            control.Keystone ? self.Dynamics.Scaled(control.Keystone.PeakSpeedScale, control.Keystone.PeakThrustScale) : self.Dynamics;

        private static Vector2 Desired(float2 velocity) => new(velocity.x, velocity.y);

        /// <summary>A registry miss or a concealed target is "target gone" — callers take the no-decision path.</summary>
        private bool TryResolveAnchor(in NavObjective nav, out EnemyTarget anchor, out Ship ship, out bool concealed)
        {
            anchor = default;
            ship = null;
            concealed = false;
            if (!nav.TryGetAnchorId(out var id)) return true;
            if (!Scout.Registry.TryGetShip(id, out ship) || !ship) return false;
            if (ship.Lock.IsConcealed)
            {
                concealed = true;
                return false;
            }

            anchor = new EnemyTarget
            {
                kinematics = ship.Kinematics,
                dynamics = ship.Dynamics,
                id = id,
                boostCooldownRemaining = ship.BoostCooldownRemaining,
            };
            return true;
        }

        /// <summary>A rock seat as the solver will see it this tick; a dead or unbound rock is an invalid snapshot, dropping its slots to weight 0 until the next decision. Rocks have no facing, so yaw stays 0.</summary>
        private static ReferentSnapshot ResolveRock(in AsteroidRef rock)
        {
            if (!rock.TryResolve(out var pos, out var vel)) return default;
            return new ReferentSnapshot
            {
                valid = true,
                pos = new float2(pos.x, pos.y),
                vel = new float2(vel.x, vel.y),
            };
        }
    }
}
