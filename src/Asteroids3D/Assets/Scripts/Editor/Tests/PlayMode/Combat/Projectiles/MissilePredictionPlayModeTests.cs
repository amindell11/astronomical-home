using System.Collections;
using AI.Navigation;
using AI.Navigation.MPC;
using Combat;
using Combat.Projectiles;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using Tests.PlayMode.Common;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode
{
    [Category("AI"), LockedPacing]
    public sealed class MissilePredictionPlayModeTests : PlayModeWorldFixture
    {
        private GameObject shooter;
        private GameObject crossing;
        private Missile missile;

        private sealed class StationaryShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public ShipId Id => ShipId.Invalid;
        }

        private sealed class CrossingTarget : MonoBehaviour, ITargetable
        {
            public Transform TargetPoint => transform;
            public LockChannel Lock { get; } = new();
        }

        public override void TearDown()
        {
            DestroyTestObject(missile);
            DestroyTestObject(crossing);
            DestroyTestObject(shooter);
            SimplePool<Missile>.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator SolverMissile_MatchesARealMissileChasingACrossingTarget()
        {
            shooter = new GameObject("StationaryShooter");
            crossing = new GameObject("CrossingTarget");
            var target = crossing.AddComponent<CrossingTarget>();
            var targetPos = new Vector2(0f, 32f);
            var crossingVelocity = new Vector2(8f, 0f);
            target.transform.position = GamePlane.PlanePointToWorld(targetPos);
            var direction = GamePlane.PlaneDirToWorld(Vector2.up);
            var prefab = TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab");
            missile = Object.Instantiate(prefab, Vector3.zero, Quaternion.LookRotation(GamePlane.Normal, direction));
            missile.Initialize(shooter.AddComponent<StationaryShooter>());
            missile.Launch(direction, target.transform.position);
            missile.SetTarget(target, holdFor: 0f);
            missile.GetComponent<KinematicsPoller>().Poll();

            var tick = Time.fixedDeltaTime;
            var targetKin = new Kinematics(targetPos, crossingVelocity, 0f, 0f, 0f);
            var watch = new MissileWatch();
            watch.Observe(in targetKin, target.Lock.Trackers, 0d, true, out _);
            var threat = watch.Observe(in targetKin, target.Lock.Trackers, 1d, true, out _);
            Assert.That(threat.active, Is.EqualTo(1));
            var input = default(CostInput);
            var predicted = threat.Begin();
            var ticks = Mathf.RoundToInt(1.2f / tick);
            var stepCap = Mathf.Max(1, Mathf.FloorToInt(0.060001f / tick));
            for (var i = 0; i < ticks;)
            {
                var from = new State { pos = targetPos, vel = crossingVelocity };
                var count = Mathf.Min(stepCap, ticks - i);
                for (var j = 0; j < count; j++)
                {
                    yield return new WaitForFixedUpdate();
                    targetPos += crossingVelocity * tick;
                    target.transform.position = GamePlane.PlanePointToWorld(targetPos);
                }

                var to = new State { pos = targetPos, vel = crossingVelocity };
                threat.Advance(ref predicted, in from, in to, 0f, in input,
                    i * tick, count * tick, concealed: false, terminal: false, weight: 0f);
                i += count;
                float2 actual = GamePlane.WorldPointToPlane(missile.transform.position);
                Assert.That(predicted.alive, Is.EqualTo(1));
                Assert.That(math.distance(predicted.pos, actual), Is.LessThanOrEqualTo(1.5f),
                    $"path error after {i * tick:F2} s");
            }
        }
    }
}
