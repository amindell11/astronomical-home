using AI.Context;
using AI.Gunnery;
using AI.Navigation;
using AI.Scanning;
using System;
using Combat.Tethers;
using Movement;
using AI.Navigation.MPC;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Unity.Mathematics;
using UnityEngine;
using Ships.Registry;
using AI.Strategy;
using AI.Tactics;
using Substrate;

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

        // Per-slot engage gates, latched from the last decision. A weapon fires only when the MPC's engagePrimary and the Gunner's gunsight both agree.
        private bool engagePrimary;
        private bool engageSecondary;
        // The keystone lane, latched beside the triggers.
        private KeystoneUse keystoneUse;
        private bool hasEngaged;
        private bool holdsCourse;
        private float engagedFor;
        private EnemyTarget anchorTarget;

        internal AIContext context;
        private LimpingShip limpingShip;
        private LimpingShip limpingHull;
        private bool jumpRequested;

        public Scout Scout { get; private set; }
        public Navigator Navigator { get; private set; }
        // Held only for an armed ship, assigned when that Gunner is initialized.
        public Gunner Gunner { get; private set; }
        private Gunner gunnerComponent;
        // Brain is optional too: the harness pilots author none and install one per episode.
        public Brain Brain { get; private set; }
        internal bool ShootingFree { get; private set; }

        public override Posture Posture => (Brain ? Brain.CommittedPosture : null)
            ?? ((Brain ? Brain.CurrentStance : TacticalStance.Engage) switch
        {
            TacticalStance.Engage => Posture.Steady,
            TacticalStance.Press => Posture.Pressing,
            TacticalStance.LastStand => Posture.LastStand,
            TacticalStance.Withdraw or TacticalStance.JumpOut => Posture.Withdrawing,
            var stance => throw new ArgumentOutOfRangeException(nameof(stance), stance, "No posture for this tactical stance."),
        });

        protected virtual void Awake()
        {
            Navigator = GetComponent<Navigator>();
            Scout = GetComponent<Scout>();
            Brain = GetComponent<Brain>();
            gunnerComponent = GetComponent<Gunner>();
        }

        /// <summary>Swaps the decision component, retiring whatever was installed before. The sole install path: an AddComponent that went around it would leave a ship whose decisions nothing reads.</summary>
        internal T InstallBrain<T>() where T : Brain
        {
            if (Brain) DestroyImmediate(Brain);
            var installed = gameObject.AddComponent<T>();
            Brain = installed;
            return installed;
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

        internal void DropTarget() => context.Senses.ClearTarget();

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
            var mpcSettings = Navigator.mpcSettings;
            Scout.Initialize(self.Transform, self.Id, PeakDynamics(self), registry, field, control.Weapons,
                usesSquadRibbon: mpcSettings && mpcSettings.wSquadRibbon > 0f);
            Navigator.Initialize(limpingHull, limpingHull.Dynamics, Scout, seed.Derive(NavStream),
                control.Weapons?.ProjectileSpeed(control.Weapons.AimSlot) ?? 0f);
            Gunner = control.IsArmed ? gunnerComponent : null;
            var aimMount = control.Weapons?.Mount(control.Weapons.AimSlot);
            if (Gunner)
                Gunner.Initialize(control.Weapons, control.WeaponActuator, pose,
                    aimMount && aimMount.AimSettingsOverride ? aimMount.AimSettingsOverride : aimSettings,
                    seed.Derive(GunnerStream), self.Id, registry);

            context = new AIContext(limpingShip, Scout, AimSlotHoldRange());

            systemsInitialized = true;
        }

        internal void WarmNavigation()
        {
            var pose = control.Ship.Kinematics;
            var dynamics = limpingHull.Dynamics;
            var range = dynamics.shipRadius * 4f;
            var target = new EnemyTarget
            {
                kinematics = new Kinematics(pose.pos + pose.Forward * range, Vector2.zero, pose.yaw, 0f, 0f),
                dynamics = dynamics,
            };
            NavObjective objective = NavObjective.Anchored(ShipId.Invalid).Facing(0f, 1f);
            Navigator.ApplyObjective(in objective, in target);

            var pack = ActuatorPackBuilder.Build(control.Weapons, control.Keystone, dynamics,
                hasAnchor: true, engagePrimary: true, engageSecondary: true, keystoneUse: KeystoneUse.Hold,
                canUseKeystone: false, targetRadius: dynamics.shipRadius, targetMass: dynamics.mass,
                fireConfidence: 1f, out var baseDynamics);
            Navigator.ComputeCommand(AimReference.None, in pack, ShipId.Invalid, baseDynamics);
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
            holdsCourse = false;
            keystoneUse = KeystoneUse.Hold;
            jumpRequested = false;
            hasEngaged = false;
            engagedFor = 0f;
            context = new AIContext(limpingShip, Scout, AimSlotHoldRange());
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

            var canUseKeystone = !suppressKeystone && !held && limpingShip.CanKeystone;
            ShootingFree = PinningRock(out var rock);
            var pack = ActuatorPackBuilder.Build(control.Weapons, keystone, limpingHull.Dynamics, anchored.HasValue && !holdsCourse,
                engagePrimary && !ShootingFree, engageSecondary && !ShootingFree, keystoneUse, canUseKeystone,
                anchorTarget.dynamics.shipRadius, anchorTarget.dynamics.mass, Gunner ? Gunner.FireConfidence : 1f,
                out var baseDynamics);

            // A ram flies the navigator's heading; the aim servo would yaw the dash off the sight.
            var aimRef = ShootingFree ? Gunner.AimReferenceAt(rock.pos, rock.vel)
                : holdsCourse || keystone && keystone.FliesNavigatorHeading || !Gunner
                    ? AimReference.None
                    : Gunner.PrimaryAimReference();
            var command = Navigator.ComputeCommand(in aimRef, in pack, anchored ?? ShipId.Invalid, baseDynamics,
                ShootingFree);
            if (seeking) command.thrust = 1f;
            command.abilityTarget = Navigator.PlanEnd;

            var navResult = Navigator.LastResult;
            var mpcOwnsActuators = navResult.actuatorControlled != 0;
            command.keystone = canUseKeystone && (keystoneUse == KeystoneUse.Press
                || keystoneUse == KeystoneUse.OnSight && OnSightFires(keystone, in pack, in navResult)) ? 1f : 0f;
            if (limpingShip.Limping && command.thrust > 0f) command.thrust *= LimpScale;
            control.Thrusters.Drive(command);

            if (ShootingFree)
            {
                Gunner.FireAt(rock.pos, rock.vel, rock.body);
                return;
            }
            var firePrimary = engagePrimary && (!mpcOwnsActuators || pack.primary.active == 0 || navResult.engagePrimary != 0);
            var fireSecondary = engageSecondary && (!mpcOwnsActuators || pack.secondary.active == 0 || navResult.engageSecondary != 0);
            if (Gunner) Gunner.Fire(firePrimary, fireSecondary, cutOff: holdsCourse && !engagePrimary && !engageSecondary);
        }

        private bool PinningRock(out (Vector2 pos, Vector2 vel, Transform body) rock)
        {
            rock = default;
            if (holdsCourse || !Gunner || !control.Weapons.Mount(WeaponSlot.Primary)) return false;
            var self = control.Ship.Id;
            var tethers = control.Ship.LiveTethers;
            for (var i = 0; i < tethers.Count; i++)
            {
                var tether = tethers[i];
                var selfIsA = tether.EndA.Ship && tether.EndA.Ship.Id == self;
                var far = selfIsA ? tether.EndB : tether.EndA;
                if (!far.Breakable || !far.Alive) continue;
                rock = (GamePlane.WorldPointToPlane(far.CenterOfMass), GamePlane.WorldDirToPlane(far.Body.linearVelocity),
                    far.Body.transform);
                return true;
            }
            return false;
        }

        /// <summary>Opens one decision and hands each lane to its own consumer; nothing consumes the decision whole. The anchor resolves once here, so the nav and fire lanes cannot aim at different moments of the same tick, and a held decision re-resolves fresh each tick (extrapolation only ever bridges one tick).</summary>
        private void Route(BrainDecision? decision)
        {
            holdsCourse = decision is { nav: { HoldsCourse: true } };
            var concealed = false;
            if (decision.HasValue && decision.Value.nav.lastSeen)
            {
                HuntLastSeen(decision.Value.nav);
                return;
            }

            var anchor = default(EnemyTarget);
            Ship anchorShip = null;
            var anchorResolved = decision.HasValue
                && TryResolveAnchor(decision.Value.nav, out anchor, out anchorShip, out concealed);
            if (!anchorResolved && !holdsCourse)
            {
                Navigator.ResetNavigation();
                // No decision: the gunner keeps its last aim, unless the target concealed itself.
                engagePrimary = !concealed;
                engageSecondary = !concealed;
                if (concealed && Gunner) Gunner.HoldFire();
                keystoneUse = KeystoneUse.Hold;
                context.BindAnchor(null, null, default);
                return;
            }

            var decided = decision.Value;
            if (decided.recall)
                context.Senses.Recall();
            var nav = decided.nav;
            Navigator.ApplyObjective(nav, anchor);
            engagePrimary = anchorResolved && decided.engagePrimary;
            engageSecondary = anchorResolved && decided.engageSecondary;
            keystoneUse = decided.keystone;
            // A search after the cut needs the anchor that hid.
            if (!concealed)
                context.BindAnchor(anchorResolved && nav.TryGetAnchorId(out var bound) ? bound : null, anchorShip, anchor.kinematics);
            anchorTarget = anchor;
            if (decided.jump && !jumpRequested)
            {
                jumpRequested = true;
                control.Jump.RequestJump();
            }

            if (!Gunner) return;
            if (anchorResolved && nav.hasAnchor) Gunner.Aim(anchor);
            else Gunner.HoldFire();
        }

        private void HuntLastSeen(in NavObjective nav)
        {
            if (!nav.TryGetAnchorId(out var id) || context.Anchor != id)
                throw new InvalidOperationException($"{name} hunts a last-seen point only for the anchor it last resolved.");
            Navigator.ApplyObjective(nav, default);
            engagePrimary = false;
            engageSecondary = false;
            keystoneUse = KeystoneUse.Hold;
            if (Gunner) Gunner.HoldFire();
        }

        private bool Engaged => context.Anchor.HasValue && (engagePrimary || engageSecondary);

        // A kit the pack models fires on the solver's trigger; others fire by sight while engaged.
        private bool OnSightFires(Keystone keystone, in ActuatorPack pack, in MpcResult navResult) =>
            pack.keystone.active != 0
                ? navResult.triggerKeystone != 0
                : keystone && Engaged && keystone.ShouldActivate(new KeystoneContext(control.Ship.Kinematics, Navigator.PlanEnd));

        private float? AimSlotHoldRange() => control.Weapons?.HoldRange(control.Weapons.AimSlot);

        // The scout sizes its look-ahead once, so it must cover the keystone's raised cap.
        private Dynamics PeakDynamics(IShipStatus self) =>
            control.Keystone ? self.Dynamics.Scaled(control.Keystone.PeakSpeedScale, control.Keystone.PeakThrustScale) : self.Dynamics;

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
    }
}
