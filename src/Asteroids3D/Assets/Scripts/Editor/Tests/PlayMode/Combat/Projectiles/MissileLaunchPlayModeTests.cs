using System.Collections;
using Combat;
using Combat.Projectiles;
using Combat.Targeting;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace Tests.PlayMode
{
    /// <summary>
    /// Launch velocity of the shipped missile prefab from a moving shooter: the missile inherits only
    /// the shooter's motion along the aim, never a sideways or backward component, and the homing
    /// speed cap still bounds it one physics step later. The lock range equals the distance a missile
    /// fired from a standstill covers before it expires. Arc: #576.
    /// </summary>
    [Category("Weapons")]
    public class MissileLaunchPlayModeTests : PlayModeWorldFixture
    {
        private const string MissilePrefabPath = "Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab";
        private const string MissilesPrefabPath = "Assets/Prefabs/Weapons/Missiles.prefab";

        // Shipped launch speed, restated so the inheritance cases read as numbers.
        private const float InitialSpeed = 1f;

        // Forward shooter speed the launch adds in full.
        private const float ForwardShooterSpeed = 34f;

        private static readonly Vector2 Aim = Vector2.up;
        private static readonly Vector2 Across = Vector2.right;

        private Missile missile;
        private StubShooter shooter;
        private Missiles weapon;

        protected override bool AccelerateTime => true;

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            private Rigidbody body;
            public Vector3 Velocity { get; set; }
            public Rigidbody Body => body;
            public Ships.Registry.ShipId Id => Ships.Registry.ShipId.Invalid;
            private void Awake() => body = GetComponent<Rigidbody>();
        }

        public override void TearDown()
        {
            DestroyTestObject(missile);
            DestroyTestObject(weapon);
            DestroyTestObject(shooter);
            base.TearDown();
        }

        [TestCase(25f, 0f, InitialSpeed, 0f, TestName = "Strafing_LaunchesAlongTheAim")]
        [TestCase(0f, -25f, InitialSpeed, 0f, TestName = "DriftingBackward_LaunchesForwardAtInitialSpeed")]
        [TestCase(0f, ForwardShooterSpeed, InitialSpeed + ForwardShooterSpeed, 0f, TestName = "FlyingForward_AddsTheShooterSpeed")]
        public void Launch_InheritsOnlyTheShooterMotionAlongTheAim(
            float shooterAcross, float shooterAlong, float expectedAlong, float expectedAcross)
        {
            Fire(shooterAcross, shooterAlong);

            var (along, across) = LaunchComponents();
            TestContext.WriteLine($"shooter=({shooterAcross},{shooterAlong}) launch: along={along:F2} across={across:F2}");
            Assert.That(along, Is.EqualTo(expectedAlong).Within(0.05f), "along-aim launch speed");
            Assert.That(across, Is.EqualTo(expectedAcross).Within(0.05f), "across-aim launch speed");
        }

        [Test]
        public void FirePointTiltedOutOfPlane_LaunchesInThePlaneAtFullSpeed()
        {
            shooter = new GameObject("Shooter").AddComponent<StubShooter>();
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<Missiles>(MissilesPrefabPath);
            Assert.IsNotNull(prefab, $"Failed to load {MissilesPrefabPath}");
            var weapon = Object.Instantiate(prefab, shooter.transform);
            var aim = GamePlane.PlaneDirToWorld(Aim);
            var across = GamePlane.PlaneDirToWorld(Across);
            weapon.transform.SetPositionAndRotation(GamePlane.Normal * 0.8f,
                Quaternion.AngleAxis(30f, across) * GamePlane.Rotation);
            Assume.That(Vector3.Angle(weapon.firePoint.up, aim), Is.EqualTo(30f).Within(0.01f),
                "the fire point tilts out of the plane");

            missile = weapon.Fire(weapon.FireOrigin + aim, Projectiles) as Missile;
            Assert.IsNotNull(missile, "the missile launched");

            Assert.AreEqual(0f, Vector3.Dot(missile.transform.position - GamePlane.Origin, GamePlane.Normal), 0.001f,
                "the missile spawns in the plane");
            var velocity = missile.GetComponent<Rigidbody>().linearVelocity;
            Assert.That(Vector3.Distance(velocity, aim * InitialSpeed), Is.LessThan(0.001f),
                "velocity lies in the plane at full speed along the aim");
#else
            Assert.Ignore("Requires Unity Editor assets.");
#endif
        }

        [UnityTest]
        public IEnumerator LockRange_IsTheDistanceAShippedMissileFlies()
        {
            shooter = new GameObject("Shooter").AddComponent<StubShooter>();
#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<Missiles>(MissilesPrefabPath);
            Assert.IsNotNull(prefab, $"Failed to load {MissilesPrefabPath}");
            weapon = Object.Instantiate(prefab, shooter.transform);
            weapon.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(Vector2.zero), GamePlane.Rotation);

            var lockRange = weapon.GetComponent<LockOnSensor>().MaxLockDistance;
            var aim = GamePlane.PlaneDirToWorld(Aim);
            missile = weapon.Fire(weapon.FireOrigin + aim, Projectiles) as Missile;
            Assert.IsNotNull(missile, "the missile launched");

            var start = missile.transform.position;
            Vector3? end = null;
            missile.OnDetonated += p => end = p;
            for (var t = 0f; end == null && t < 4.5f; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();

            Assert.That(end, Is.Not.Null, "Missile did not detonate within its lifetime");
            Assert.That(Vector3.Distance(start, end.Value), Is.EqualTo(lockRange).Within(2f).Percent);
#else
            Assert.Ignore("Requires Unity Editor assets.");
            yield break;
#endif
        }

        [UnityTest]
        public IEnumerator Cruise_AdvancesEvenlyBetweenPhysicsSteps()
        {
            var savedCaptureDelta = Time.captureDeltaTime;
            var savedTimeScale = Time.timeScale;
            try
            {
                Time.timeScale = 1f;
                Time.captureDeltaTime = Time.fixedDeltaTime / 2f;
                Fire(0f, 0f);
                yield return new WaitForFixedUpdate();
                Assert.That(LaunchComponents().along, Is.InRange(missile.InitialSpeed + 0.01f, missile.HomingSpeed - 0.01f));

                // A tenth past the ramp the missile is at its cap.
                var ramp = (missile.HomingSpeed - missile.InitialSpeed) / missile.Acceleration;
                yield return new WaitForSeconds(ramp + 0.1f);
                Assert.That(LaunchComponents().along, Is.EqualTo(missile.HomingSpeed).Within(0.01f));

                const int framesPerLeg = 8;
                var previous = missile.transform.position;
                var offToTheSide = previous + GamePlane.PlaneDirToWorld(Across) * 10f;
                var initialHeading = missile.transform.up;
                for (var frame = 0; frame < framesPerLeg * 2; frame++)
                {
                    if (frame == framesPerLeg) missile.Wire(() => offToTheSide);
                    yield return null;
                    var position = missile.transform.position;
                    var advance = Vector3.Distance(position, previous);
                    Assert.That(advance, Is.EqualTo(missile.HomingSpeed * Time.captureDeltaTime).Within(0.01f),
                        $"cruise displacement on rendered frame {frame}");
                    previous = position;
                }
                Assert.That(Vector3.Angle(initialHeading, missile.transform.up), Is.GreaterThan(1f));
            }
            finally
            {
                Time.captureDeltaTime = savedCaptureDelta;
                Time.timeScale = savedTimeScale;
            }
        }

        [UnityTest]
        public IEnumerator FlyingForwardFasterThanHoming_IsCappedAtHomingSpeedNextStep()
        {
#if UNITY_EDITOR
            var authored = AssetDatabase.LoadAssetAtPath<Missile>(MissilePrefabPath);
            Assert.IsNotNull(authored, MissilePrefabPath);
            // Ten past the cap, so the next step sheds the excess.
            Fire(0f, authored.HomingSpeed - authored.InitialSpeed + 10f);
#else
            Assert.Ignore("Requires Unity Editor assets.");
            yield break;
#endif
            yield return new WaitForFixedUpdate();

            var speed = missile.GetComponent<Rigidbody>().linearVelocity.magnitude;
            TestContext.WriteLine($"speed after one physics step={speed:F2}");
            Assert.That(speed, Is.EqualTo(missile.HomingSpeed).Within(0.05f));
        }

        private void Fire(float shooterAcross, float shooterAlong)
        {
            shooter = new GameObject("Shooter").AddComponent<StubShooter>();
            shooter.Velocity = GamePlane.PlaneDirToWorld(Across * shooterAcross + Aim * shooterAlong);

#if UNITY_EDITOR
            var prefab = AssetDatabase.LoadAssetAtPath<Missile>(MissilePrefabPath);
            Assert.IsNotNull(prefab, $"Failed to load {MissilePrefabPath}");
            var worldAim = GamePlane.PlaneDirToWorld(Aim);
            missile = Object.Instantiate(prefab, Vector3.zero, Quaternion.LookRotation(GamePlane.Normal, worldAim));
            missile.Initialize(shooter);
            missile.Launch(worldAim, missile.transform.position + worldAim);
#else
            Assert.Ignore("Requires Unity Editor assets.");
#endif
        }

        private (float along, float across) LaunchComponents()
        {
            var v = GamePlane.WorldDirToPlane(missile.GetComponent<Rigidbody>().linearVelocity);
            return (Vector2.Dot(v, Aim), Vector2.Dot(v, Across));
        }
    }
}
