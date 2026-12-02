#if UNITY_EDITOR
using AI;
using Combat.Weapons;
using Combat;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Utils;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using Ships.Registry;
using AI.Strategy;
using Substrate;

namespace Tests.EditMode
{
    /// <summary>Pins the flight's referent wiring: an AIM slot on the anchor aims the gunner at the anchor.</summary>
    [Category("AI")]
    public class AIFlightReferentEditModeTests
    {
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private static readonly ShipId AnchorId = new(4242);

        private sealed class StubThrusters : IThrusters
        {
            public void Drive(in FlightInput cmd) { }
        }

        private sealed class NoWeapons : IWeapons
        {
            public void Fire(WeaponSlot slot, in WeaponCommand cmd) { }
        }

        private GameObject host;
        private GameObject anchorHost;
        private TestableFlight flight;
        private Gunner gunner;
        private ScriptedBrain brain;
        private MpcSettings createdSettings;

        [SetUp]
        public void SetUp()
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");

            host = new GameObject("ReferentFlight");
            gunner = host.AddComponent<Gunner>();
            flight = host.AddComponent<TestableFlight>();
            flight.CallAwake(); // EditMode: Unity does not run Awake, so cache the composed parts explicitly.
            brain = flight.InstallBrain<ScriptedBrain>();

            anchorHost = new GameObject("Anchor");
            var registry = new StubShipRegistry();
            registry.Ships[AnchorId] = anchorHost.AddComponent<Ship>();

            var status = new StubShipStatus { transform = host.transform, dynamics = ship.ResolveStats().Dynamics };
            flight.aimSettings = TestAimSettings.Perfect;
            flight.SetSensing(registry, null);
            flight.Initialize(new ShipControl(status, new StubThrusters(), new SeedScope(1),
                new StubWeaponContext(), new NoWeapons()));
            createdSettings = flight.Navigator.mpcSettings;
        }

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
            if (anchorHost) Object.DestroyImmediate(anchorHost);
            if (createdSettings) Object.DestroyImmediate(createdSettings);
        }

        [Test]
        public void AimOnTheAnchor_AimsTheGunnerAtTheAnchor()
        {
            // A bare Ship anchor reports default kinematics (plane origin).
            brain.decision = new BrainDecision(
                NavObjective.Anchored(AnchorId).Facing(0f, 1f), engagePrimary: true);
            flight.Step();

            Assert.That(gunner.HasTarget, "an armed AIM on the anchor gives the fire lane a target");
            var anchorPoint = GamePlane.PlanePointToWorld(Vector2.zero);
            Assert.That(Vector3.Distance(gunner.Target, anchorPoint), Is.LessThan(1e-3f),
                "a stationary anchor's intercept point is the anchor itself");
        }
    }
}
#endif
