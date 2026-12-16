#if UNITY_EDITOR && ASTRO_FMOD
using System.Collections;
using System.Collections.Generic;
using Combat;
using Combat.Projectiles;
using Damage;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using Tests.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Audio
{
    [Category("Audio")]
    public class LaserImpactAudioPlayModeTests : FmodEvidenceFixture
    {
        private const string LaserPath = "Assets/Prefabs/Weapons/Projectiles/Laser.prefab";
        private const float TargetDistance = 3f;
        private const int MaxSteps = 50;

        private static readonly Vector3 WorldAim = GamePlane.PlaneDirToWorld(Vector2.up);

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public ShipId Id => ShipId.Invalid;
        }

        private sealed class InertTarget : MonoBehaviour, IDamageable
        {
            public float TakeDamage(in DamageInfo hit) => 0f;

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        private readonly List<GameObject> spawned = new();

        [TearDown]
        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator LaserHit_PlaysOneLaserImpact()
        {
            var impact = Fresh("event:/Weapons/Laser/Impact");
            Target(WorldAim * TargetDistance);
            var projectile = Fire();
            Vector3? hitAt = null;
            projectile.Hit += (point, _) => hitAt = point;

            for (var i = 0; i < MaxSteps && !hitAt.HasValue; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(hitAt.HasValue, "the laser reaches the target");
            yield return Flush();

            var instances = Instances(impact);
            Assert.AreEqual(1, instances.Length, "one impact per hit");
            Assert.Less(Vector3.Distance(Position(instances[0]), hitAt.Value), 0.01f, "played at the hit point");
            AssertPlaying(instances[0], "the impact still sounds a frame later");
        }

        private void Target(Vector3 position)
        {
            var go = new GameObject("Target") { layer = LayerIds.Ship };
            spawned.Add(go);
            go.transform.position = position;
            var sphere = go.AddComponent<SphereCollider>();
            sphere.isTrigger = true;
            sphere.radius = 0.5f;
            DamageableColliderRegistration.Register(go.AddComponent<InertTarget>());
        }

        private Laser Fire()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Laser>(LaserPath);
            Assert.IsNotNull(prefab, $"Failed to load {LaserPath}");

            var shooter = new GameObject("Shooter").AddComponent<StubShooter>();
            spawned.Add(shooter.gameObject);
            var projectile = Object.Instantiate(prefab, Vector3.zero, GamePlane.PlanePose(GamePlane.Normal, WorldAim));
            spawned.Add(projectile.gameObject);
            projectile.Initialize(shooter);
            projectile.Launch(WorldAim, WorldAim * TargetDistance);
            return projectile;
        }
    }
}
#endif
