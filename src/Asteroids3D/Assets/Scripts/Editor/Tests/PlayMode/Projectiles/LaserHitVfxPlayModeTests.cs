using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat;
using Combat.Projectiles;
using Combat.Projectiles.Visual;
using Damage;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using Substrate.Services.Projectiles;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode.Projectiles
{
    [Category("Presentation")]
    public class LaserHitVfxPlayModeTests : PlayModeWorldFixture
    {
        private sealed class Shooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public ShipId Id => ShipId.Invalid;
        }

        private sealed class Target : MonoBehaviour, IDamageable
        {
            public float TakeDamage(in DamageInfo hit) => 0f;

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        private readonly List<GameObject> spawned = new();
        private Vector3? hitAt;

        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            foreach (var vfx in Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None))
                Object.DestroyImmediate(vfx.gameObject);
            SimplePool<PooledVFX>.Clear();
            SimplePool<Laser>.Clear();
            base.TearDown();
        }

        private static Laser[] BoltPrefabs()
        {
            var prefabs = AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Weapons/Projectiles" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Laser>(AssetDatabase.GUIDToAssetPath(guid)))
                .Where(bolt => bolt).ToArray();
            Assert.IsNotEmpty(prefabs, "test premise: bolts ship there");
            return prefabs;
        }

        [UnityTest]
        public IEnumerator LaserHit_UsesContactAndOrientation_ExpiresAndReplaysFromPool()
        {
            foreach (var prefab in BoltPrefabs())
            {
                PooledVFX last = null;
                foreach (var direction in new[] { Vector3.up, Vector3.right })
                {
                    Fire(prefab, direction, Projectiles);
                    yield return WaitForHit();
                    var impact = OnlyImpact();
                    Assert.Less(Vector3.Distance(impact.transform.position, hitAt.Value), 0.001f, prefab.name);
                    Assert.Less(Vector3.Angle(impact.transform.up, direction), 0.01f, prefab.name);
                    Assert.Greater(impact.GetComponent<ParticleSystem>().particleCount, 0, prefab.name);
                    if (last) Assert.AreSame(last, impact, $"{prefab.name}'s next hit reuses the expired impact");

                    yield return new WaitForSeconds(0.4f);
                    Assert.IsFalse(impact.gameObject.activeSelf, $"{prefab.name}'s short impact returns to its pool");
                    last = impact;
                }
            }
        }

        [UnityTest]
        public IEnumerator HeadlessProjectileHits_SpawnNoImpact()
        {
            var host = Track(new GameObject("Headless projectiles"));
            var headless = new ProjectileService(host.transform, presentationEnabled: false);
            foreach (var prefab in BoltPrefabs())
            {
                var projectile = Fire(prefab, Vector3.up, headless);
                foreach (var renderer in projectile.GetComponentsInChildren<Renderer>())
                    Assert.IsFalse(renderer.enabled, $"{prefab.name}'s renderer must be dark headless");
                yield return WaitForHit();
                Assert.IsEmpty(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None));
            }
        }

        [UnityTest]
        public IEnumerator Bolts_StayVisible_UntilTheyDespawnAtRangeEnd()
        {
            var prefabs = BoltPrefabs();
            var names = prefabs.Select(prefab => prefab.name).ToArray();
            var block = new MaterialPropertyBlock();
            var baseColor = Shader.PropertyToID("_BaseColor");
            var cutoff = Shader.PropertyToID("_Cutoff");
            var shooter = Track(new GameObject("Shooter")).AddComponent<Shooter>();
            var bolts = new Laser[names.Length];
            var renderers = new Renderer[names.Length][];
            var minAlpha = new float[names.Length];
            var maxClipRise = new float[names.Length];
            var lastNormalized = new float[names.Length];
            // A fixed frame clock stops a load hitch flying short bolts past range unsampled.
            Time.captureDeltaTime = Time.fixedDeltaTime / 2f;
            for (var i = 0; i < names.Length; i++)
            {
                bolts[i] = Fly(prefabs[i], shooter);
                renderers[i] = bolts[i].GetComponentsInChildren<Renderer>()
                    .Where(part => part.sharedMaterial.HasProperty(baseColor)).ToArray();
                minAlpha[i] = 1f;
            }

            var deadline = Time.time + 5f;
            while (System.Array.Exists(bolts, bolt => bolt.gameObject.activeSelf) && Time.time < deadline)
            {
                yield return null;
                for (var i = 0; i < bolts.Length; i++)
                {
                    if (!bolts[i].gameObject.activeSelf) continue;
                    lastNormalized[i] = bolts[i].DistanceTraveled / bolts[i].MaxDistance;
                    foreach (var renderer in renderers[i])
                    {
                        // Only the parts that fade carry a block; a slug's metal stays solid.
                        if (!renderer.HasPropertyBlock()) continue;
                        minAlpha[i] = Mathf.Min(minAlpha[i], ShareOfFullAlpha(renderer));
                        var material = renderer.sharedMaterial;
                        if (!material.IsKeywordEnabled("_ALPHATEST_ON")) continue;
                        // A pixel survives clipping when its texture alpha reaches cutoff / alpha.
                        var authored = material.GetFloat(cutoff) / material.color.a;
                        var effective = (block.HasFloat(cutoff) ? block.GetFloat(cutoff) : material.GetFloat(cutoff))
                                        / block.GetColor(baseColor).a;
                        maxClipRise[i] = Mathf.Max(maxClipRise[i], effective - authored);
                    }
                }
            }

            for (var i = 0; i < names.Length; i++)
            {
                Assert.IsFalse(bolts[i].gameObject.activeSelf, $"{names[i]} did not despawn");
                Assert.That(lastNormalized[i], Is.GreaterThanOrEqualTo(0.9f), $"{names[i]} samples must reach the end of range");
                Assert.That(minAlpha[i], Is.GreaterThanOrEqualTo(LaserVisual.AlphaAtRangeEnd - 0.001f),
                    $"{names[i]} must read until it despawns");
                Assert.That(maxClipRise[i], Is.LessThanOrEqualTo(0.001f),
                    $"{names[i]}'s alpha clip must keep its authored shape while it fades, not eat the bolt");
            }

            for (var i = 0; i < names.Length; i++)
                Assert.AreSame(bolts[i], Fly(prefabs[i], shooter), "test premise: the pool hands the spent bolt back");
            yield return null;
            for (var i = 0; i < names.Length; i++)
                foreach (var renderer in renderers[i].Where(part => part.HasPropertyBlock()))
                    Assert.Greater(ShareOfFullAlpha(renderer), minAlpha[i], $"{names[i]} starts its next flight still faded");

            float ShareOfFullAlpha(Renderer renderer)
            {
                renderer.GetPropertyBlock(block);
                return block.GetColor(baseColor).a / renderer.sharedMaterial.GetColor(baseColor).a;
            }
        }

        private Laser Fly(Laser prefab, Shooter shooter)
        {
            var bolt = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
            Projectiles.Register(bolt, bolt.ReturnToPoolImmediate);
            bolt.Initialize(shooter);
            bolt.Launch(Vector3.up, Vector3.up * 50f);
            return bolt;
        }

        private Laser Fire(Laser prefab, Vector3 direction, ProjectileService projectiles)
        {
            hitAt = null;
            var target = Track(new GameObject("Target") { layer = LayerIds.Ship });
            target.transform.position = direction * 3f;
            var collider = target.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 0.5f;
            DamageableColliderRegistration.Register(target.AddComponent<Target>());
            var shooter = Track(new GameObject("Shooter")).AddComponent<Shooter>();
            var projectile = SimplePool<Laser>.Get(prefab, Vector3.zero, GamePlane.PlanePose(GamePlane.Normal, direction));
            projectiles.Register(projectile, projectile.ReturnToPoolImmediate);
            projectile.Hit += RecordHit;
            projectile.ReturnedToPool += () => projectile.Hit -= RecordHit;
            projectile.Initialize(shooter);
            projectile.Launch(direction, target.transform.position);
            return projectile;
        }

        private void RecordHit(Vector3 point, IDamageable _) => hitAt = point;

        private IEnumerator WaitForHit()
        {
            for (var i = 0; i < 50 && !hitAt.HasValue; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(hitAt.HasValue, "the projectile actually reaches its target");
            yield return null;
        }

        private static PooledVFX OnlyImpact()
        {
            var effects = Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None);
            Assert.AreEqual(1, effects.Length, "one effect for one hit");
            return effects[0];
        }

        private GameObject Track(GameObject go)
        {
            spawned.Add(go);
            return go;
        }
    }
}
