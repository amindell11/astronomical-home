using System.Collections;
using System.Collections.Generic;
using Combat;
using Combat.Projectiles;
using Damage;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Mods;
using Ships.Status;
using Ships.Keystones.Tells;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class GuardDashPlayModeTests : PlayModeWorldFixture
    {
        private const string VanguardPrefabPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const string MissilePrefabPath = "Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab";
        private const string RipostePath = "Assets/Settings/Ships/Keystones/Mods/Riposte.asset";
        private const string ShockCounterPath = "Assets/Settings/Ships/Keystones/Mods/ShockCounter.asset";
        private const string DoubleDashPath = "Assets/Settings/Ships/Keystones/Mods/DoubleDash.asset";
        private const float TargetAlong = 4f;
        private const int MaxSteps = 60;

        private static readonly Vector3 WorldAim = GamePlane.PlaneDirToWorld(Vector2.up);

        private readonly List<GameObject> spawned = new();
        private Ship ship;
        private Ship rival;

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public global::Ships.Registry.ShipId Id => global::Ships.Registry.ShipId.Invalid;
        }

        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            ShipTestFactory.DestroyShip(ship);
            ShipTestFactory.DestroyShip(rival);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator MissileInsideTheWindow_AppliesNothing_AndIsReportedBlocked()
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var blocked = new List<DamageInfo>();
            ship.Damage.OnBlocked += blocked.Add;
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;

            yield return Dash();
            Assert.That(guard.Guarding, Is.True);
            Hold();
            var missile = LaunchMissileAtShip();

            for (var i = 0; i < MaxSteps && blocked.Count == 0 && missile; i++)
            {
                Hold();
                yield return new WaitForFixedUpdate();
            }

            Assert.That(guard.Guarding, Is.True, "the missile detonated inside the window");
            Assert.That(blocked, Is.Not.Empty, "the detonation reached the ship and was dropped");
            Assert.That(ship.Damage.Health.CurrentValue, Is.EqualTo(health), "no hull damage inside the window");
            Assert.That(ship.Damage.Shield.CurrentValue, Is.EqualTo(shield), "no shield damage inside the window");
        }

        [UnityTest]
        public IEnumerator MissileAfterTheWindow_AppliesFully()
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var applied = new List<AppliedDamage>();
            ship.Damage.OnDamaged += applied.Add;

            yield return Dash();
            while (guard.Guarding)
                yield return new WaitForFixedUpdate();
            Hold();
            var health = ship.Damage.Health.CurrentValue;
            var missile = LaunchMissileAtShip();
            var direct = missile.Damage;

            for (var i = 0; i < MaxSteps && applied.Count == 0 && missile; i++)
            {
                Hold();
                yield return new WaitForFixedUpdate();
            }

            Assert.That(applied, Is.Not.Empty, "the detonation reached the ship");
            Assert.That(health - ship.Damage.Health.CurrentValue, Is.EqualTo(direct).Within(0.01f),
                "the direct hit lands in full, past the shield");
        }

        [UnityTest]
        public IEnumerator Riposte_FiresABlockedShotBackDownItsLine_IntoTheShooter_WithItsDamage([Values] bool held)
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            if (held) guard.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(RipostePath) });
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), WorldAim * (TargetAlong + 20f), GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            var struck = new List<AppliedDamage>();
            rival.Damage.OnDamaged += struck.Add;

            yield return Dash();
            Hold();
            const float amount = 15f;
            var hull = WorldAim * (TargetAlong + 1f);
            ship.Damage.TakeDamage(new DamageInfo(amount, DamageKind.Laser, rival.Id, 0.1f, -WorldAim * 60f, hull));
            Assert.That(guard.Ripostes, Is.EqualTo(held ? 1 : 0), "only Riposte fires the blocked shot back");
            if (held)
            {
                Laser riposte = null;
                Projectiles.ForEachLive(live => { var shot = live as Laser; if (shot) riposte = shot; });
                Assert.That(riposte.Tint.HasValue, "the returned shot wears the Riposte tint");
            }

            for (var i = 0; i < MaxSteps && struck.Count == 0; i++)
            {
                Hold();
                yield return new WaitForFixedUpdate();
            }

            if (!held)
            {
                Assert.That(struck, Is.Empty, "without Riposte the block is the end of the shot");
                yield break;
            }
            Assert.That(struck, Has.Count.EqualTo(1), "the reflected shot flies back into its shooter");
            Assert.That(struck[0].Info.AttackerId, Is.EqualTo(ship.Id), "as the Vanguard's own shot");
            Assert.That(struck[0].Info.Amount, Is.EqualTo(amount).Within(1e-3f), "carrying the blocked damage");
        }

        [UnityTest]
        public IEnumerator ShockCounter_ShovesAndJamsOncePerDash_OnlyWhileHeld([Values] bool held)
        {
            yield return SpawnVanguard();
            var guard = (GuardDash)ship.Keystone;
            var keys = new List<BehaviourMod> { TestAssets.Load<KeystoneMod>(DoubleDashPath) };
            if (held) keys.Add(TestAssets.Load<KeystoneMod>(ShockCounterPath));
            guard.Behaviours.Set(keys);
            ship.Movement.enabled = false;
            var center = GamePlane.WorldPointOnPlane(ship.Rigidbody.worldCenterOfMass);
            var outward = GamePlane.Right;
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), center + outward * 8f, GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            rival.Movement.enabled = false;
            rival.Rigidbody.linearDamping = 0f;
            rival.Rigidbody.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();

            var discharges = 0;
            guard.ShockCountered += (at, radius) =>
            {
                discharges++;
                Assert.That(Vector3.Distance(at, center), Is.LessThan(0.1f));
                Assert.That(radius, Is.EqualTo(11f));
            };
            var hit = new DamageInfo(10f, DamageKind.Laser, rival.Id, 0.1f, -outward * 60f, center);
            var kin = ship.Kinematics;
            var dt = Time.fixedDeltaTime;
            guard.Step(in kin, 1f, dt, out _);
            ship.Damage.TakeDamage(in hit);
            ship.Damage.TakeDamage(in hit);

            Assert.That(guard.ShockCounters, Is.EqualTo(held ? 1 : 0));
            Assert.That(discharges, Is.EqualTo(held ? 1 : 0), "repeated blocked hits do not discharge twice");
            Assert.That(rival.Status.Has(StatusEffect.WeaponsJammed), Is.EqualTo(held));
            if (held)
                Assert.That(rival.Status.Remaining(StatusEffect.WeaponsJammed), Is.EqualTo(1.5f).Within(0.01f));
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var shove = Vector3.Dot(rival.Rigidbody.linearVelocity, outward);
            if (held) Assert.That(shove, Is.GreaterThan(0.1f));
            else Assert.That(shove, Is.EqualTo(0f).Within(0.01f));
            Assert.That(shove, Is.LessThanOrEqualTo(12.01f), "even light ships receive a bounded kick");

            rival.Rigidbody.position = center + outward * 8f;
            rival.Rigidbody.linearVelocity = Vector3.zero;
            rival.Status.Clear();
            Physics.SyncTransforms();
            guard.Step(in kin, 0f, dt, out _);
            guard.Step(in kin, 1f, dt, out _);
            Assert.That(guard.Activations, Is.EqualTo(2), "Double dash opens a distinct activation");
            ship.Damage.TakeDamage(in hit);
            ship.Damage.TakeDamage(in hit);
            Assert.That(guard.ShockCounters, Is.EqualTo(held ? 2 : 0));
            Assert.That(discharges, Is.EqualTo(held ? 2 : 0));
            Assert.That(rival.Status.Has(StatusEffect.WeaponsJammed), Is.EqualTo(held));

            var tell = guard.GetComponent<ShockCounterTell>();
            Assert.That(tell, Is.Not.Null);
            tell.ApplyPresentation(false);
            guard.ResetKeystone();
            Assert.That(guard.ShockCounters, Is.Zero);
            guard.Step(in kin, 1f, dt, out _);
            ship.Damage.TakeDamage(in hit);
            Assert.That(guard.ShockCounters, Is.EqualTo(held ? 1 : 0), "presentation-off and reset don't suppress gameplay");
        }

        [UnityTest]
        public IEnumerator Dash_HoldsEveryHullSurfaceWhiteForTheWindow_ThenRestoresIt()
        {
            yield return SpawnVanguard();
            yield return null;
            var surfaces = ship.VisualRig.Silhouette;
            Assert.That(surfaces, Is.Not.Empty);
            var block = new MaterialPropertyBlock();
            var baseColors = new Color[surfaces.Count];
            for (var i = 0; i < surfaces.Count; i++)
            {
                surfaces[i].GetPropertyBlock(block);
                baseColors[i] = block.HasColor(BaseColor) ? block.GetColor(BaseColor) : surfaces[i].sharedMaterial.GetColor(BaseColor);
            }

            yield return Dash();
            yield return null;
            foreach (var surface in surfaces)
            {
                surface.GetPropertyBlock(block);
                Assert.That(block.GetFloat(DamageFlash), Is.EqualTo(1f), $"{surface.name}: full flash inside the window");
                Assert.That(block.GetColor(BaseColor), Is.EqualTo(Color.white), $"{surface.name}: the guard's flash is white");
            }

            var guard = (GuardDash)ship.Keystone;
            while (guard.Guarding)
                yield return new WaitForFixedUpdate();
            var release = ship.Keystone.GetComponent<KeystoneFlash>().Release;
            yield return new WaitForSeconds(release);
            yield return null;

            for (var i = 0; i < surfaces.Count; i++)
            {
                surfaces[i].GetPropertyBlock(block);
                Assert.That(block.GetFloat(DamageFlash), Is.EqualTo(0f), $"{surfaces[i].name}: no flash after the window");
                Assert.That(block.GetColor(BaseColor), Is.EqualTo(baseColors[i]), $"{surfaces[i].name}: back to its base colour");
            }
        }

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int DamageFlash = Shader.PropertyToID("_DamageFlash");

        private IEnumerator SpawnVanguard()
        {
            var prefab = TestAssets.Load<Ship>(VanguardPrefabPath);
            Assert.IsNotNull(prefab, VanguardPrefabPath);
            // Nose toward the missile's launch point, so the dash closes on it rather than outrunning it.
            ship = Object.Instantiate(prefab, WorldAim * TargetAlong, GamePlane.PlanePose(GamePlane.Normal, -WorldAim));
            ship.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            Assert.That(ship.Keystone, Is.InstanceOf<GuardDash>(), "Vanguard carries the Guard Dash");
        }

        private IEnumerator Dash()
        {
            ship.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(ship.Keystone.Activations, Is.EqualTo(1));
        }

        // Pins the ship at its spot so the missile's straight flight meets it.
        private void Hold()
        {
            ship.Movement.Drive(default);
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.position = WorldAim * TargetAlong;
        }

        private Missile LaunchMissileAtShip()
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<Missile>(MissilePrefabPath);
            Assert.IsNotNull(prefab, MissilePrefabPath);
            var shooter = new GameObject("Shooter").AddComponent<StubShooter>();
            spawned.Add(shooter.gameObject);
            shooter.transform.position = -WorldAim * 20f;
            // The missile starts slow; launching half a unit off the hull keeps its flight inside the window.
            var shipCenter = WorldAim * TargetAlong;
            Assert.That(Physics.Raycast(shipCenter - WorldAim * 10f, WorldAim, out var surface, 20f, 1 << LayerIds.Ship),
                Is.True, "found the hull surface");
            var start = surface.point - WorldAim * 0.5f;
            var missile = Object.Instantiate(prefab, start, GamePlane.PlanePose(GamePlane.Normal, WorldAim));
            spawned.Add(missile.gameObject);
            missile.Initialize(shooter);
            missile.Launch(WorldAim, shipCenter);
            return missile;
#else
            Assert.Ignore("Requires Unity Editor assets.");
            return null;
#endif
        }
    }
}
