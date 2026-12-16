#if UNITY_EDITOR
using System.Collections.Generic;
using AI;
using AI.Gunnery;
using Combat;
using Combat.Targeting;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode
{
    /// <summary>Pins which aim settings the flight hands its Gunner: the aim slot weapon's override when it carries one, the pilot's otherwise.</summary>
    [Category("AI")]
    public class AIFlightAimSettingsEditModeTests
    {
        private const string ShipPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";

        private sealed class StubThrusters : IThrusters
        {
            public void Drive(in FlightInput cmd) { }
        }

        private sealed class NullWeapons : IWeapons
        {
            public void Fire(WeaponSlot slot, in WeaponCommand cmd) { }
        }

        private sealed class MountedWeaponContext : IWeaponContext
        {
            private static readonly WeaponSlot[] slots = { WeaponSlot.Primary };
            private readonly WeaponComponent mount;
            public MountedWeaponContext(WeaponComponent mount) => this.mount = mount;
            public IReadOnlyList<WeaponSlot> Slots => slots;
            public float ProjectileSpeed(WeaponSlot slot) => 0f;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) =>
                targetPos;
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, System.Span<AI.Scanning.DetectedObstacle.PlaneCircle> circles) => 0;
            public WeaponComponent Mount(WeaponSlot slot) => slot == WeaponSlot.Primary ? mount : null;
            public Gunsight Sight(WeaponSlot slot) => null;
        }

        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AimSlotWeaponOverride_ReplacesThePilotsAimSettings(bool weaponCarriesItsOwn)
        {
            var loose = Track(ScriptableObject.CreateInstance<AimSettings>());
            loose.startingError = 5f;
            var gunner = InitializeWith(weaponCarriesItsOwn ? loose : null);
            Assert.AreEqual(weaponCarriesItsOwn, gunner.FireConfidence < 1f,
                "a weapon's own loose aim replaces the pilot's perfect aim, and nothing else does");
        }

        private Gunner InitializeWith(AimSettings weaponOverride)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ShipPrefabPath);
            Assert.That(ship, Is.Not.Null, $"Missing ship prefab at {ShipPrefabPath}");

            var mountHost = Track(new GameObject("Mount"));
            var mount = mountHost.AddComponent<Railguns>();
            var serialized = new SerializedObject(mount);
            serialized.FindProperty("aimSettingsOverride").objectReferenceValue = weaponOverride;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var host = Track(new GameObject("AimSettingsFlight"));
            var gunner = host.AddComponent<Gunner>();
            var flight = host.AddComponent<TestableFlight>();
            flight.CallAwake();
            flight.aimSettings = TestAimSettings.Perfect;
            var status = new StubShipStatus { transform = host.transform, dynamics = ship.ResolveStats().Dynamics };
            flight.SetSensing(new StubShipRegistry(), null);
            flight.Initialize(new ShipControl(status, new StubThrusters(), new SeedScope(1),
                new MountedWeaponContext(mount), new NullWeapons()));
            Track(flight.Navigator.mpcSettings);
            return gunner;
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }
    }
}
#endif
