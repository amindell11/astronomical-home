#if UNITY_EDITOR
using System.Collections.Generic;
using AI;
using AI.Navigation.MPC;
using AI.Scanning;
using AI.Strategy;
using Combat.Projectiles;
using Combat.Weapons;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Registry;
using Substrate;
using Substrate.Services.Projectiles;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>Pins the fire lane: the trigger is held while the pilot engages a target its gunsight passes, and let go the step it stops engaging.</summary>
    [Category("AI")]
    public class AIFlightFireLaneEditModeTests
    {
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private static readonly ShipId AnchorId = new(4242);

        private sealed class StubThrusters : IThrusters
        {
            public void Drive(in FlightInput cmd) { }
        }

        private sealed class SpyWeapons : IWeapons
        {
            public bool held;
            public void Fire(WeaponSlot slot, in WeaponCommand cmd) => held = cmd.held;
        }

        private sealed class ScriptedWeapon : WeaponComponent
        {
            public bool inSight;
            public override bool HoldTrigger(TargetingContext context) => inSight;
            public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles) => null;
        }

        private sealed class SightedWeaponContext : IWeaponContext
        {
            private static readonly WeaponSlot[] slots = { WeaponSlot.Primary };
            private readonly Gunsight sight;
            public SightedWeaponContext(Gunsight sight) => this.sight = sight;
            public IReadOnlyList<WeaponSlot> Slots => slots;
            public float ProjectileSpeed(WeaponSlot slot) => 0f;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) => targetPos;
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, System.Span<DetectedObstacle.PlaneCircle> circles) => 0;
            public Gunsight Sight(WeaponSlot slot) => sight;
        }

        private GameObject host;
        private GameObject anchorHost;
        private TestableFlight flight;
        private ScriptedWeapon weapon;
        private SpyWeapons triggers;
        private ScriptedBrain brain;
        private MpcSettings createdSettings;

        [SetUp]
        public void SetUp()
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");

            host = new GameObject("FireLaneFlight");
            host.AddComponent<Gunner>();
            weapon = host.AddComponent<ScriptedWeapon>();
            flight = host.AddComponent<TestableFlight>();
            flight.CallAwake(); // EditMode: Unity does not run Awake, so cache the composed parts explicitly.
            brain = flight.InstallBrain<ScriptedBrain>();

            anchorHost = new GameObject("Anchor");
            var registry = new StubShipRegistry();
            registry.Ships[AnchorId] = anchorHost.AddComponent<Ship>();

            // A bare Ship reads as still at the plane's origin; this one faces it from below.
            var below = new Vector2(0f, -10f);
            host.transform.position = GamePlane.PlanePointToWorld(below);
            var status = new StubShipStatus
            {
                transform = host.transform,
                dynamics = ship.ResolveStats().Dynamics,
                kinematics = new Kinematics(below, Vector2.zero, 0f, 0f, 0f),
            };
            triggers = new SpyWeapons();
            flight.aimSettings = TestAimSettings.Perfect;
            flight.SetSensing(registry, null);
            flight.Initialize(new ShipControl(status, new StubThrusters(), new SeedScope(1),
                new SightedWeaponContext(new Gunsight(weapon, () => status.kinematics)), triggers));
            createdSettings = flight.Navigator.mpcSettings;
        }

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
            if (anchorHost) Object.DestroyImmediate(anchorHost);
            if (createdSettings) Object.DestroyImmediate(createdSettings);
        }

        private bool HoldsTheTrigger(bool engage, bool inSight)
        {
            weapon.inSight = inSight;
            brain.decision = new BrainDecision(NavObjective.Anchored(AnchorId).Facing(0f, 1f), engagePrimary: engage);
            flight.Step();
            return triggers.held;
        }

        [Test]
        public void EngagedWithTheTargetInSight_HoldsTheTrigger_AndDisengagingReleasesIt()
        {
            Assert.IsFalse(HoldsTheTrigger(engage: true, inSight: false), "engaged, but the gunsight does not pass the target");
            Assert.IsTrue(HoldsTheTrigger(engage: true, inSight: true), "engaged with the target in sight");
            Assert.IsFalse(HoldsTheTrigger(engage: false, inSight: true), "disengaging lets go on the next step");
        }
    }
}
#endif
