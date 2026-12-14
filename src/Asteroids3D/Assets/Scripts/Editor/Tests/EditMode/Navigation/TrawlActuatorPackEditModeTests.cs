#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using AI.Navigation;
using AI.Navigation.MPC;
using AI.Strategy;
using Combat.Tethers;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Movement;
using NUnit.Framework;
using Ships.Command;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Navigation
{
    /// <summary>The coupled solver's read of a Shoal trawl: an active drag cable with no yank impulse, and a held trigger while the cable is live.</summary>
    [Category("MPC")]
    public class TrawlActuatorPackEditModeTests
    {
        private const string TrawlPath = "Assets/Prefabs/Weapons/Enemies/Shoal/ShoalHarpoonTrawl.prefab";

        private readonly List<Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void ShoalTrawl_PlansAnActiveDragCable_AndHoldsTheTriggerWhileTethered()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Harpoons>(TrawlPath);
            Assert.IsTrue(prefab, TrawlPath);
            var harpoons = Object.Instantiate(prefab);
            Track(harpoons.gameObject);
            var awake = typeof(Harpoons).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(awake, "Harpoons.Awake");
            awake.Invoke(harpoons, null);
            Assert.AreEqual(HarpoonMode.Trawl, harpoons.EffectiveMode);
            Assert.IsTrue(harpoons.Rounds, "ShoalHarpoonTrawl carries Rounds");
            Assert.IsTrue(harpoons.CooldownCondition, "ShoalHarpoonTrawl carries Cooldown");
            harpoons.Rounds.Reset();
            harpoons.CooldownCondition.Reset();

            var idle = Pack(harpoons);
            Assert.AreEqual(1, idle.secondary.active);
            Assert.AreEqual(harpoons.FireRange, idle.secondary.maxRange);
            Assert.AreEqual(1, idle.secondary.needsLos);
            Assert.AreEqual(harpoons.FireAngleTolerance * Mathf.Deg2Rad, idle.secondary.halfConeRad, 1e-4f);
            Assert.AreEqual(0f, idle.secondary.yankImpulse);
            Assert.AreEqual(0f, idle.secondary.yankDelay);
            var payoff = (1f - harpoons.TrawlThrustScale) * harpoons.TrawlSpec.MaxSeconds * 0.35f;
            Assert.That(payoff, Is.GreaterThan(0f));
            Assert.AreEqual(payoff, idle.secondary.yankEnginesOut, 1e-4f);
            Assert.That(idle.secondary.cadenceSeconds, Is.GreaterThanOrEqualTo(harpoons.TrawlSpec.MaxSeconds),
                "rollout cadence spans the cable life so one horizon cannot double-credit two trawls");
            Assert.AreEqual(1, idle.secondary.canTriggerNow, "an idle trawl can fire");

            var bodyA = Track(new GameObject("HookA")).AddComponent<Rigidbody>();
            var bodyB = Track(new GameObject("HookB")).AddComponent<Rigidbody>();
            bodyA.useGravity = false;
            bodyB.useGravity = false;
            var tether = new Tether(new HookTarget(bodyA), bodyA.worldCenterOfMass, true,
                new HookTarget(bodyB), bodyB.worldCenterOfMass, true, harpoons.TrawlSpec);
            var field = typeof(Harpoons).GetField("tether", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "tether");
            field.SetValue(harpoons, tether);

            var busy = Pack(harpoons);
            Assert.AreEqual(1, busy.secondary.active);
            Assert.AreEqual(0f, busy.secondary.yankImpulse);
            Assert.That(busy.secondary.yankEnginesOut, Is.GreaterThan(0f));
            Assert.AreEqual(0, busy.secondary.canTriggerNow, "a live cable holds the second press");
        }

        private static ActuatorPack Pack(Harpoons harpoons)
        {
            var dynamics = Dynamics.Default;
            return ActuatorPackBuilder.Build(new SecondaryMount(harpoons), null, dynamics, hasAnchor: true,
                engagePrimary: false, engageSecondary: true, KeystoneUse.Hold, canUseKeystone: false,
                targetRadius: 1.5f, targetMass: 100f, fireConfidence: 1f, out _);
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        private sealed class SecondaryMount : IWeaponContext
        {
            private static readonly WeaponSlot[] slots = { WeaponSlot.Secondary };
            private readonly WeaponComponent mount;
            public SecondaryMount(WeaponComponent mount) => this.mount = mount;
            public IReadOnlyList<WeaponSlot> Slots => slots;
            public float ProjectileSpeed(WeaponSlot slot) => mount ? mount.ProjectileSpeed : 0f;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) =>
                targetPos;
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, System.Span<AI.Scanning.DetectedObstacle.PlaneCircle> circles) => 0;
            public WeaponComponent Mount(WeaponSlot slot) => slot == WeaponSlot.Secondary ? mount : null;
            public Gunsight Sight(WeaponSlot slot) => null;
        }
    }
}
#endif
