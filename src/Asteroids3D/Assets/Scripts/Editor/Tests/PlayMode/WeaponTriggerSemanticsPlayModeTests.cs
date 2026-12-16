using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using Combat;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Damage;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Registry;
using Tests.Common;
using Tests.PlayMode.Common;
using Substrate;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode
{
    /// <summary>
    /// Weapons own their trigger semantics: full-auto fires on held, semi-auto on pressed,
    /// charge weapons accumulate while held and auto-fire at full charge, and a charging
    /// railgun cuts its ship's engines. A reload command reloads only its own slot. The AI gunner
    /// aims each slot with that slot's ballistics — hitscan slots get no intercept lead.
    /// </summary>
    [Category("Weapons")]
    public class WeaponTriggerSemanticsPlayModeTests : PlayModeWorldFixture
    {
        private const string RippersPrefabPath = "Assets/Prefabs/Weapons/Rippers.prefab";
        private const string MissilesPrefabPath = "Assets/Prefabs/Weapons/Missiles.prefab";
        private const string OfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";
        private const string RailgunPrefabPath = "Assets/Prefabs/Weapons/Railgun.prefab";

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();

            base.TearDown();
        }

        private T InstantiateWeapon<T>(string path) where T : WeaponComponent
        {
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(prefab, $"Failed to load weapon prefab at {path}");
            var weapon = Object.Instantiate(prefab);
            spawned.Add(weapon.gameObject);
            return weapon;
#else
            Assert.Ignore("Requires Unity Editor assets.");
            return null;
#endif
        }

        [TestCase(RippersPrefabPath)]
        [TestCase(MissilesPrefabPath)]
        public void FirePointTiltedOutOfPlane_LaunchesInThePlaneAtFullSpeed(string path)
        {
            var weapon = InstantiateWeapon<WeaponComponent>(path);
            var aim = GamePlane.PlaneDirToWorld(Vector2.up);
            var across = GamePlane.PlaneDirToWorld(Vector2.right);
            weapon.transform.SetPositionAndRotation(GamePlane.Normal * 0.8f,
                Quaternion.AngleAxis(30f, across) * GamePlane.Rotation);
            Assume.That(Vector3.Angle(weapon.firePoint.up, aim), Is.EqualTo(30f).Within(0.01f),
                "the fire point tilts out of the plane");

            var proj = weapon.Fire(weapon.FireOrigin + aim, Projectiles);
            Assert.IsNotNull(proj, "the shot launched");

            Assert.AreEqual(0f, Vector3.Dot(proj.transform.position - GamePlane.Origin, GamePlane.Normal), 0.001f,
                "the projectile spawns in the plane");
            var velocity = proj.GetComponent<Rigidbody>().linearVelocity;
            Assert.AreEqual(0f, Vector3.Dot(velocity, GamePlane.Normal), 0.001f);
            var missile = proj as Missile;
            Assert.AreEqual(missile ? missile.InitialSpeed : weapon.ProjectileSpeed, velocity.magnitude, 0.001f);
            var rippers = weapon as Rippers;
            var halfSpread = rippers ? rippers.SpreadDegrees * 0.5f : 0f;
            Assert.That(Vector3.Angle(velocity, aim), Is.LessThanOrEqualTo(halfSpread + 0.01f));
        }

        [Test]
        public void AutoWeapon_FiresOnHeld_WithoutAPress()
        {
            var ripper = InstantiateWeapon<Rippers>(RippersPrefabPath);
            var fired = 0;
            ripper.OnFire += () => fired++;

            ripper.HandleTrigger(new WeaponCommand { pressed = false, held = true }, Projectiles);

            Assert.AreEqual(1, fired, "Full-auto fires from held state alone.");
        }

        [Test]
        public void SemiAutoWeapon_FiresOnPressOnly()
        {
            var missiles = InstantiateWeapon<Missiles>(MissilesPrefabPath);
            var fired = 0;
            missiles.OnFire += () => fired++;

            missiles.HandleTrigger(new WeaponCommand { pressed = false, held = true }, Projectiles);
            Assert.AreEqual(0, fired, "Semi-auto must not fire from held state alone.");

            missiles.HandleTrigger(new WeaponCommand { pressed = true, held = true }, Projectiles);
            Assert.AreEqual(1, fired, "Semi-auto fires on the press.");
        }

        [Test]
        public void ChargeWeapon_ChargesWhileHeld_AndAutoFiresAtFull()
        {
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);
            // 10 physics steps to full, independent of the project's fixed timestep.
            railgun.Charge.Configure(chargeTime: Time.fixedDeltaTime * 10f, minChargeToFire: 0.3f);
            var fired = 0;
            railgun.OnFire += () => fired++;

            railgun.HandleTrigger(new WeaponCommand { pressed = true, held = true }, Projectiles);
            Assert.AreEqual(0, fired, "Still charging — a press means nothing to a charge weapon.");

            for (var i = 0; i < 20 && fired == 0; i++)
                railgun.HandleTrigger(new WeaponCommand { pressed = false, held = true }, Projectiles);

            Assert.AreEqual(1, fired, "Full charge while held auto-fires.");
            Assert.AreEqual(0f, railgun.Charge.ChargePct, 0.0001f, "Firing consumed the charge.");
        }

        [UnityTest]
        public IEnumerator EveryOfferedWeapon_MountedOnAShip_FiresAndThenFiresAgain()
        {
            var shots = new Dictionary<WeaponComponent, int>();
            var rigs = new List<(IWeapons weapons, WeaponSlot slot, Vector3 aim)>();
            foreach (var prefab in TestAssets.Load<ItemSubset>(OfferPath).weapons)
            {
                var at = GamePlane.Right * (200f * rigs.Count);
                var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
                spawned.Add(ship.gameObject);
                ship.Initialize(0, 0, Projectiles);
                ship.Reequip(prefab.IsOrdnance ? null : prefab, prefab.IsOrdnance ? prefab : null);
                shots[prefab] = 0;
                ship.Weapons.Fired += _ => shots[prefab]++;
                rigs.Add((ship.Weapons.Arm(Projectiles), prefab.IsOrdnance ? WeaponSlot.Secondary : WeaponSlot.Primary,
                    at + GamePlane.Forward * 20f));
            }
            Assert.IsNotEmpty(shots, OfferPath);

            // Long enough for a laid mine to burn out and a second one to follow.
            for (var step = 0; step < 600 && shots.Values.Any(count => count < 2); step++)
            {
                foreach (var (weapons, slot, aim) in rigs)
                    weapons.Fire(slot, new WeaponCommand { held = true, pressed = step % 2 == 0, targetPoint = aim });
                yield return new WaitForFixedUpdate();
            }

            foreach (var (prefab, count) in shots)
                Assert.That(count, Is.GreaterThan(1), $"{prefab.name} fires, then fires again");
        }

        private sealed class DamageRecorder : MonoBehaviour, IDamageable
        {
            public float TotalDamage { get; private set; }

            public float TakeDamage(in DamageInfo hit)
            {
                TotalDamage += hit.Amount;
                return 0f;
            }

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        private sealed class TestShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => GetComponent<Rigidbody>();
            public Ships.Registry.ShipId Id => Ships.Registry.ShipId.Invalid;
        }

        private DamageRecorder CreateTarget(Vector3 position)
        {
            var go = new GameObject("BeamTarget") { layer = LayerIds.Ship };
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = Vector3.one;
            var recorder = go.AddComponent<DamageRecorder>();
            DamageableColliderRegistration.Register(recorder);
            return recorder;
        }

        [Test]
        public void Railgun_PrefabAuthoredChargeTime_ReachesFullAndFires()
        {
            // Drives the prefab's serialized values with real fixed steps, guarding the pinned-just-below-full float case.
            var railgun = InstantiateWeapon<Railguns>(RailgunPrefabPath);
            var target = CreateTarget(railgun.transform.position + Vector3.up * 5f);
            var fired = 0;
            railgun.OnFire += () => fired++;

            var steps = Mathf.CeilToInt(2f / Time.fixedDeltaTime);
            for (var i = 0; i < steps && fired == 0; i++)
                railgun.HandleTrigger(new WeaponCommand { pressed = false, held = true }, Projectiles);

            Assert.AreEqual(1, fired, "The prefab's authored charge time must reach full and auto-fire.");
            Assert.Greater(target.TotalDamage, 0f);
        }

        [Test]
        public void Railgun_BeamSkipsItsOwnShip()
        {
            // The weapon is mounted inside a ship whose collider surrounds the fire point; the
            // beam must pass through its own hull and hit the enemy beyond it.
            var ship = new GameObject("OwnShip") { layer = LayerIds.Ship };
            spawned.Add(ship);
            ship.AddComponent<Rigidbody>().isKinematic = true;
            ship.AddComponent<BoxCollider>().size = Vector3.one * 2f;
            ship.AddComponent<TestShooter>();
            var ownRecorder = ship.AddComponent<DamageRecorder>();
            DamageableColliderRegistration.Register(ownRecorder);

#if UNITY_EDITOR
            // Instantiated as a child so Awake resolves the shooter from the parent hierarchy.
            var prefab = AssetDatabase.LoadAssetAtPath<Railguns>(RailgunPrefabPath);
            Assert.IsNotNull(prefab);
            var mounted = Object.Instantiate(prefab, ship.transform);
            spawned.Add(mounted.gameObject);
#else
            Railguns mounted = null;
            Assert.Ignore("Requires Unity Editor assets.");
#endif

            var enemy = CreateTarget(ship.transform.position + Vector3.up * 6f);
            Assert.AreEqual(5.5f, Vector3.Distance(mounted.FireOrigin, mounted.FirstStrikePoint()), 0.01f,
                "The aim line also passes its own hull, to the enemy's near face.");

            mounted.Charge.Configure(chargeTime: Time.fixedDeltaTime, minChargeToFire: 1f);
            mounted.HandleTrigger(new WeaponCommand { pressed = false, held = true }, Projectiles);

            Assert.AreEqual(0f, ownRecorder.TotalDamage, 0.001f, "Never hit the ship that fired.");
            Assert.AreEqual(mounted.Damage, enemy.TotalDamage, 0.001f, "Beam continues past its own hull.");
        }

        [UnityTest]
        public IEnumerator Railgun_Charging_CutsTheEnginesAndKeystone_ButNotTurning()
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(0, 0, Projectiles);
            ship.Reequip(TestAssets.Load<Railguns>(RailgunPrefabPath), null);
            var railgun = (Railguns)ship.Weapons.Primary;
            // Long enough that the charge never fills and fires inside the test.
            railgun.Charge.Configure(chargeTime: 1f, minChargeToFire: 1f);
            yield return new WaitForFixedUpdate();

            for (var i = 0; i < 10; i++)
            {
                railgun.HandleTrigger(new WeaponCommand { held = true }, Projectiles);
                ship.Movement.Drive(new FlightInput { thrust = 1f, strafe = 1f, keystone = 1f, yawTorque = 1f });
                yield return new WaitForFixedUpdate();
            }

            Assert.Greater(railgun.Charge.ChargePct, 0f, "test premise: still charging");
            Assert.Less(ship.Rigidbody.linearVelocity.magnitude, 1e-3f, "No thrust or strafe while charging.");
            Assert.IsTrue(ship.BoostAvailable, "The keystone did not fire while charging.");
            Assert.Greater(Mathf.Abs(Vector3.Dot(ship.Rigidbody.angularVelocity, GamePlane.Normal)), 0.01f,
                "Turning still works while charging.");

            railgun.HandleTrigger(new WeaponCommand { held = false }, Projectiles);
            ship.Movement.Drive(new FlightInput { thrust = 1f });
            yield return new WaitForFixedUpdate();

            Assert.Greater(ship.Rigidbody.linearVelocity.magnitude, 1e-3f, "The engines answer once the charge drops.");
        }

        [Test]
        public void ReloadCommand_ReloadsOnlyItsSlot()
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(0, 0, Projectiles);
            ship.Reequip(TestAssets.Load<Rippers>(RippersPrefabPath), TestAssets.Load<Missiles>(MissilesPrefabPath));
            var primary = ((Rippers)ship.Weapons.Primary).Rounds;
            primary.ProcessFire();
            var weapons = ship.Weapons.Arm(Projectiles);

            weapons.Fire(WeaponSlot.Secondary, new WeaponCommand { reload = true });

            Assert.IsFalse(primary.IsReloading, "The secondary's reload leaves the primary ripper untouched.");
            Assert.AreEqual(primary.MaxAmmo - 1, primary.AmmoCount);

            weapons.Fire(WeaponSlot.Primary, new WeaponCommand { reload = true });

            Assert.IsTrue(primary.IsReloading, "The primary ripper reloads.");
            Assert.AreEqual(0, primary.AmmoCount);
        }

        private sealed class FakeWeaponContext : IWeaponContext
        {
            private readonly List<WeaponSlot> slots = new() { WeaponSlot.Primary, WeaponSlot.Secondary };
            public float PrimarySpeed = 20f;
            public float SecondarySpeed = 0f;

            public IReadOnlyList<WeaponSlot> Slots => slots;
            public float ProjectileSpeed(WeaponSlot slot) => slot == WeaponSlot.Primary ? PrimarySpeed : SecondarySpeed;
            public Vector2 AimPoint(WeaponSlot slot, in Kinematics shooter, Vector2 targetPos, Vector2 targetVel) =>
                Combat.Targeting.TargetingMath.AimPoint(in shooter, targetPos, targetVel, ProjectileSpeed(slot));
            public float? HoldRange(WeaponSlot slot) => null;
            public int KeepOutCircles(WeaponSlot slot, System.Span<AI.Scanning.DetectedObstacle.PlaneCircle> circles) => 0;
            public Combat.Weapons.Gunsight Sight(WeaponSlot slot) => null;
        }

        private sealed class CommandRecorder : IWeapons
        {
            public readonly List<(WeaponSlot slot, WeaponCommand cmd)> Commands = new();
            public void Fire(WeaponSlot slot, in WeaponCommand cmd) => Commands.Add((slot, cmd));
        }

        [Test]
        public void Gunner_ValidTargetAtWorldOrigin_HasTarget()
        {
            var go = new GameObject("GunnerOriginTest");
            spawned.Add(go);
            var gunner = go.AddComponent<AI.Gunner>();

            Kinematics Pose() => new(new Vector2(10f, 0f), Vector2.zero, 0f, 0f, 0f);
            gunner.Initialize(new FakeWeaponContext(), new CommandRecorder(), Pose, TestAimSettings.Perfect, new SeedScope(1),
                ShipId.Invalid, new StubShipRegistry());
            gunner.Aim(new AI.Context.EnemyTarget
            {
                kinematics = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f),
            });

            Assert.AreEqual(Vector3.zero, gunner.Target);
            Assert.IsTrue(gunner.HasTarget, "World origin is a valid aim point, not a no-target sentinel.");
        }

        [Test]
        public void Gunner_AimsEachSlotWithItsOwnBallistics_HitscanGetsNoLead()
        {
            var go = new GameObject("GunnerTest");
            spawned.Add(go);
            var gunner = go.AddComponent<AI.Gunner>();

            var context = new FakeWeaponContext();
            var recorder = new CommandRecorder();
            Kinematics Pose() => new(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            gunner.Initialize(context, recorder, Pose, TestAimSettings.Perfect, new SeedScope(1),
                ShipId.Invalid, new StubShipRegistry());

            var enemyPos = new Vector2(10f, 0f);
            var enemyVel = new Vector2(0f, 5f);
            gunner.Aim(new AI.Context.EnemyTarget
            {
                kinematics = new Kinematics(enemyPos, enemyVel, 0f, 0f, 0f),
            });

            // Hitscan slot (speed 0) aims at the target's present position.
            var hitscanAim = gunner.AimPointFor(WeaponSlot.Secondary);
            Assert.AreEqual(Substrate.GamePlane.PlanePointToWorld(enemyPos), hitscanAim);

            // Ballistic slot leads the moving target along its velocity.
            var ballisticAim = gunner.AimPointFor(WeaponSlot.Primary);
            var expectedLead = Combat.Targeting.TargetingMath.PredictIntercept(Pose(), enemyPos, enemyVel, context.PrimarySpeed);
            Assert.AreEqual(Substrate.GamePlane.PlanePointToWorld(expectedLead), ballisticAim);
            Assert.AreNotEqual(hitscanAim, ballisticAim, "A moving target separates lead from no-lead aim.");

            // Disengaging releases the trigger rather than going silent.
            gunner.Fire(engagePrimary: false, engageSecondary: false);
            Assert.AreEqual(2, recorder.Commands.Count);
            foreach (var (_, cmd) in recorder.Commands)
                Assert.IsFalse(cmd.held || cmd.pressed, "a disengaged slot pushes a released trigger");
        }
    }
}
