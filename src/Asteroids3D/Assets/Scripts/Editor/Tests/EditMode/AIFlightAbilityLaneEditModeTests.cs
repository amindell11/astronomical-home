#if UNITY_EDITOR
using System.Collections.Generic;
using Combat.Weapons;
using AI;
using Combat;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Movement;
using Utils;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using Ships.Registry;
using AI.Strategy;

namespace Tests.EditMode
{
    /// <summary>Pins the two lanes the flight owns outright once boost leaves the solver: the ability lane reaches the actuator as the decision's boost and nothing else, and the anchor is re-resolved from the registry every tick — so a decision held across its 5 Hz interval never steers at the enemy's decision-time pose.</summary>
    [Category("AI")]
    public class AIFlightAbilityLaneEditModeTests
    {
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private static readonly ShipId AnchorId = new(4242);

        private sealed class SpyPilot : IThrusters
        {
            public readonly List<FlightInput> Commands = new();
            public void Drive(in FlightInput cmd) => Commands.Add(cmd);
            public FlightInput Last => Commands[^1];
        }

        private sealed class NoWeapons : IWeapons
        {
            public void Fire(WeaponSlot slot, in WeaponCommand cmd) { }
        }

        private sealed class ScriptedKeystone : Keystone
        {
            public bool sight;
            public bool seeks;
            public override string DisplayName => "Scripted";
            public override bool SeeksContact => seeks;
            public override bool ShouldActivate(in KeystoneContext context) => sight;
            protected override KeystoneEffect Activate(in Kinematics kinematics, Vector2? target) => default;
        }

        private GameObject host;
        private GameObject anchorHost;
        private GameObject kitHost;
        private ScriptedKeystone kit;
        private TestableFlight flight;
        private ScriptedBrain brain;
        private SpyPilot pilot;
        private StubShipRegistry registry;
        private MpcSettings createdSettings;

        [SetUp]
        public void SetUp()
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");

            host = new GameObject("AbilityLaneFlight");
            flight = host.AddComponent<TestableFlight>();
            flight.CallAwake(); // EditMode: Unity does not run Awake, so cache the composed parts explicitly.
            brain = flight.InstallBrain<ScriptedBrain>();

            // A bare Ship is enough to be resolvable — the anchor's kinematics are the Navigator's concern, not the flight's.
            anchorHost = new GameObject("Anchor");
            registry = new StubShipRegistry();
            registry.Ships[AnchorId] = anchorHost.AddComponent<Ship>();

            pilot = new SpyPilot();
            var status = new StubShipStatus { transform = host.transform, dynamics = ship.ResolveStats().Dynamics };
            flight.SetSensing(registry, null);
            kitHost = new GameObject("Kit");
            kit = kitHost.AddComponent<ScriptedKeystone>();
            flight.Initialize(new ShipControl(status, pilot, new SeedScope(1),
                new StubWeaponContext(), new NoWeapons(), kit));
            createdSettings = flight.Navigator.mpcSettings;
        }

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
            if (anchorHost) Object.DestroyImmediate(anchorHost);
            if (kitHost) Object.DestroyImmediate(kitHost);
            if (createdSettings) Object.DestroyImmediate(createdSettings);
        }

        private static KeystoneUse Use(bool press) => press ? KeystoneUse.Press : KeystoneUse.OnSight;

        private static BrainDecision Drifting(bool keystone) =>
            new(NavObjective.Planar(Vector2.zero), keystone: Use(keystone));

        private static BrainDecision Anchored(bool engage = false, bool keystone = false) =>
            new(NavObjective.Anchored(AnchorId).Velocity(1f, 0f, 1f).Facing(0f, 1f), engagePrimary: engage, keystone: Use(keystone));

        [Test]
        public void KeystoneSight_AddsAnActivation_WhenEngagedOnAnAnchor()
        {
            kit.sight = true;
            Assert.AreEqual(1f, StepBoost(Anchored(engage: true)));
        }

        [Test]
        public void KeystoneSight_StaysSilent_WithoutEngage()
        {
            kit.sight = true;
            Assert.AreEqual(0f, StepBoost(Anchored(engage: false)));
        }

        [Test]
        public void KeystoneSight_StaysSilent_WithoutAnAnchor()
        {
            kit.sight = true;
            Assert.AreEqual(0f, StepBoost(new BrainDecision(NavObjective.Planar(Vector2.zero), engagePrimary: true)));
        }

        [Test]
        public void KeystoneSight_NeverVetoesTheBrain()
        {
            kit.sight = false;
            Assert.AreEqual(1f, StepBoost(Anchored(engage: true, keystone: true)), "an escape dash passes whatever the sight says");
        }

        [Test]
        public void FirstEngageHold_KeepsTheKitCold_UntilItHasPassed()
        {
            SetFirstEngageHold(Time.fixedDeltaTime * 4.5f);
            kit.sight = true;
            for (var i = 1; i <= 4; i++)
                Assert.AreEqual(0f, StepBoost(Anchored(engage: true, keystone: true)), $"engaged step {i} is inside the hold");
            Assert.AreEqual(1f, StepBoost(Anchored(engage: true, keystone: true)), "the hold has passed");
        }

        [Test]
        public void FirstEngageHold_CountsFromTheFirstEngagement_NotFromSpawn()
        {
            SetFirstEngageHold(Time.fixedDeltaTime * 1.5f);
            for (var i = 0; i < 10; i++)
                Assert.AreEqual(0f, StepBoost(Drifting(keystone: true)), "flying in, the kit stays cold");
            Assert.AreEqual(0f, StepBoost(Anchored(engage: true, keystone: true)), "the first engaged step is inside the hold");
            Assert.AreEqual(1f, StepBoost(Anchored(engage: true, keystone: true)));
        }

        private void SetFirstEngageHold(float seconds)
        {
            var so = new SerializedObject(kit);
            so.FindProperty("firstEngageHold").floatValue = seconds;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void SeekingContact_ExemptsTheAnchorFromAvoidance_OnlyWhileItLasts()
        {
            kit.seeks = true;
            StepBoost(Anchored());
            Assert.AreEqual(AnchorId, flight.Navigator.AvoidanceExempt);

            kit.seeks = false;
            StepBoost(Anchored());
            Assert.IsFalse(flight.Navigator.AvoidanceExempt.IsValid);
        }

        private float StepBoost(BrainDecision? decision)
        {
            brain.decision = decision;
            flight.Step();
            return pilot.Last.keystone;
        }

        [Test]
        public void AbilityLane_BoostReachesTheActuator()
        {
            Assert.AreEqual(1f, StepBoost(Drifting(keystone: true)));
        }

        [Test]
        public void AbilityLane_NoBoostDrivesZero_TheSolverContributesNothing()
        {
            Assert.AreEqual(0f, StepBoost(Drifting(keystone: false)),
                "boost left the solver: the only source is the decision");
        }

        [Test]
        public void AbilityLane_DoesNotLatchAcrossDecisions()
        {
            StepBoost(Drifting(keystone: true));
            Assert.AreEqual(0f, StepBoost(Drifting(keystone: false)),
                "a later decision without boost must drop the prior one");
        }

        [Test]
        public void AbilityLane_NoDecision_ClearsBoost()
        {
            StepBoost(Drifting(keystone: true));
            Assert.AreEqual(0f, StepBoost(null));
        }

        [Test]
        public void Anchor_ResolvesEveryTick_EvenWhileTheDecisionIsHeld()
        {
            // One decision object, re-routed each tick — exactly what a 5 Hz brain's cache hands the flight.
            brain.decision = Anchored();

            var before = registry.ShipLookups;
            flight.Step();
            flight.Step();
            flight.Step();

            Assert.AreEqual(before + 3, registry.ShipLookups,
                "a held decision must re-resolve its anchor per tick — a snapshot would resolve once");
        }

        [Test]
        public void Anchor_AnchorlessObjective_NeverTouchesTheRegistry()
        {
            brain.decision = Drifting(keystone: false);

            var before = registry.ShipLookups;
            flight.Step();

            Assert.AreEqual(before, registry.ShipLookups,
                "a world-frame objective names no ship, so there is nothing to resolve");
        }

        [Test]
        public void Anchor_UnresolvableShip_TakesTheNoDecisionPath()
        {
            brain.decision = Anchored();
            flight.Step();

            registry.Ships.Remove(AnchorId); // the enemy left between the decision and this tick
            flight.Step();

            Assert.That(flight.Navigator.ShouldIdle(), Is.True,
                "an anchor the registry cannot produce must idle the navigator, not steer at a stale pose");
            Assert.AreEqual(0f, pilot.Last.keystone);
        }
    }
}
#endif
