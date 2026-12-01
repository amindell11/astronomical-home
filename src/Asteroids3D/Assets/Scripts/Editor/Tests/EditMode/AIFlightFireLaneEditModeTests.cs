#if UNITY_EDITOR
using System.Collections.Generic;
using Combat.Weapons;
using AI;
using Combat;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Utils;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using AI.Strategy;

namespace Tests.EditMode
{
    /// <summary>Pins the flight's fire-lane routing: the Gunner is the sole path from an AI ship to the weapon actuator — engaged or disengaged, every step pushes each slot's command through it.</summary>
    [Category("AI")]
    public class AIFlightFireLaneEditModeTests
    {
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";

        private sealed class StubThrusters : IThrusters
        {
            public void Drive(in FlightInput cmd) { }
        }

        private sealed class SpyWeapons : IWeapons
        {
            public readonly List<(WeaponSlot slot, WeaponCommand cmd)> Commands = new();
            public void Fire(WeaponSlot slot, in WeaponCommand cmd) => Commands.Add((slot, cmd));
        }

        private GameObject host;
        private TestableFlight flight;
        private Gunner gunner;
        private SpyWeapons weapons;
        private ScriptedBrain brain;
        private MpcSettings createdSettings;

        [SetUp]
        public void SetUp()
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");

            host = new GameObject("FireLaneFlight");
            gunner = host.AddComponent<Gunner>();
            flight = host.AddComponent<TestableFlight>();
            flight.CallAwake(); // EditMode: Unity does not run Awake, so cache the composed parts explicitly.

            brain = flight.InstallBrain<ScriptedBrain>();

            weapons = new SpyWeapons();
            var status = new StubShipStatus { transform = host.transform, dynamics = ship.ResolveStats().Dynamics };
            flight.aimSettings = TestAimSettings.Perfect;
            flight.SetSensing(new StubShipRegistry(), null);
            flight.Initialize(new ShipControl(status, new StubThrusters(), new SeedScope(1),
                new StubWeaponContext(), weapons));
            createdSettings = flight.Navigator.mpcSettings;
        }

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
            if (createdSettings) Object.DestroyImmediate(createdSettings);
        }

        private static BrainDecision Decision(bool engagePrimary) => new(
            NavObjective.Planar(Vector2.zero), engagePrimary: engagePrimary);

        [Test]
        public void EveryStep_PushesEachSlotThroughTheGunner_EngagedOrNot()
        {
            brain.decision = Decision(engagePrimary: true);
            flight.Step();
            Assert.AreEqual(1, weapons.Commands.Count, "an engaged step pushes exactly one primary command");

            brain.decision = Decision(engagePrimary: false);
            flight.Step();
            Assert.AreEqual(2, weapons.Commands.Count,
                "a disengaged slot still receives a released trigger, not silence");
            Assert.IsFalse(weapons.Commands[^1].cmd.held);

            foreach (var (slot, _) in weapons.Commands)
                Assert.AreEqual(WeaponSlot.Primary, slot);
        }

        [Test]
        public void WithoutAGunner_TheFlightNeverTouchesTheActuator()
        {
            Object.DestroyImmediate(gunner);
            brain.decision = Decision(engagePrimary: true);
            flight.Step();
            Assert.IsEmpty(weapons.Commands,
                "the Gunner is the sole path from an AI ship to the weapon actuator");
        }
    }
}
#endif
