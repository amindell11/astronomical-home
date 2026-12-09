using System.Collections;
using System.Collections.Generic;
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

        [UnityTest]
        public IEnumerator LaserHit_UsesContactAndOrientation_ExpiresAndReplaysFromPool()
        {
            yield return HitCycle("Laser", "LaserImpact");
        }

        [UnityTest]
        public IEnumerator TurboLaserHit_UsesItsOwnImpact_ExpiresAndReplaysFromPool()
        {
            yield return HitCycle("TurboLaser", "TurboLaserImpact");
        }

        [UnityTest]
        public IEnumerator RipperHit_UsesItsOwnImpact_ExpiresAndReplaysFromPool()
        {
            yield return HitCycle("RipperSlug", "RipperImpact");
        }

        private IEnumerator HitCycle(string projectileName, string effectName)
        {
            Fire(projectileName, Vector3.up, Projectiles);
            yield return WaitForHit();
            var first = OnlyImpact();
            var material = AssetDatabase.LoadAssetAtPath<Material>($"Assets/Visuals/Vfx/{effectName}/Materials/{effectName}.mat");
            Assert.IsTrue(material);
            Assert.AreSame(material, first.GetComponent<ParticleSystemRenderer>().sharedMaterial);
            Assert.Less(Vector3.Distance(first.transform.position, hitAt.Value), 0.001f);
            Assert.Less(Vector3.Angle(first.transform.up, Vector3.up), 0.01f);
            Assert.Greater(first.GetComponent<ParticleSystem>().particleCount, 0);

            yield return new WaitForSeconds(0.4f);
            Assert.IsFalse(first.gameObject.activeSelf, "the short impact returns to its pool");

            Fire(projectileName, Vector3.right, Projectiles);
            yield return WaitForHit();
            var second = OnlyImpact();
            Assert.AreSame(first, second, "the next hit reuses the expired impact");
            Assert.Less(Vector3.Distance(second.transform.position, hitAt.Value), 0.001f);
            Assert.Less(Vector3.Angle(second.transform.up, Vector3.right), 0.01f);
            Assert.Greater(second.GetComponent<ParticleSystem>().particleCount, 0);
        }

        [UnityTest]
        public IEnumerator HeadlessProjectileHits_SpawnNoImpact()
        {
            var host = Track(new GameObject("Headless projectiles"));
            var headless = new ProjectileService(host.transform, presentationEnabled: false);
            foreach (var name in new[] { "Laser", "TurboLaser", "RipperSlug" })
            {
                var projectile = Fire(name, Vector3.up, headless);
                foreach (var renderer in projectile.GetComponentsInChildren<Renderer>())
                    Assert.IsFalse(renderer.enabled, $"{name}'s renderer must be dark headless");
                yield return WaitForHit();
                Assert.IsEmpty(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None));
            }
        }

        [UnityTest]
        public IEnumerator RipperVisual_FadesDuringFlight_AndRestoresOnReuse()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Laser>("Assets/Prefabs/Weapons/Projectiles/RipperSlug.prefab");
            var shooter = Track(new GameObject("Shooter")).AddComponent<Shooter>();
            var projectile = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
            Projectiles.Register(projectile, projectile.ReturnToPoolImmediate);
            projectile.Initialize(shooter);
            projectile.Launch(Vector3.up, Vector3.up * 50f);
            var renderer = projectile.transform.Find("Slug").GetComponent<Renderer>();
            var block = new MaterialPropertyBlock();
            var baseColor = Shader.PropertyToID("_BaseColor");
            while (projectile.gameObject.activeSelf && projectile.DistanceTraveled < projectile.MaxDistance * .85f)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(projectile.gameObject.activeSelf, "sample the moving slug before range expiry");
            yield return null;
            renderer.GetPropertyBlock(block);
            Assert.That(block.GetColor(baseColor).a, Is.InRange(0.01f, .9f));
            projectile.ReturnToPoolImmediate();
            var reused = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
            Assert.AreSame(projectile, reused);
            Projectiles.Register(reused, reused.ReturnToPoolImmediate);
            reused.Initialize(shooter);
            reused.Launch(Vector3.up, Vector3.up * 50f);
            yield return null;
            renderer.GetPropertyBlock(block);
            Assert.Greater(block.GetColor(baseColor).a, .95f, "the reused child must regain full opacity");
            reused.ReturnToPoolImmediate();
        }

        [UnityTest]
        public IEnumerator Bolts_StayVisible_UntilTheyDespawnAtRangeEnd()
        {
            string[] names =
            {
                "Laser", "TurboLaser", "RipperSlug", "ScatterPellet", "CannonSlug",
                "Enemies/BastionTurboLaser", "Enemies/LightLaser", "Enemies/LightRipperSlug",
                "Enemies/ShoalScatterPellet", "Enemies/BastionCannonSlug", "Enemies/BastionBossCannonSlug",
            };
            var block = new MaterialPropertyBlock();
            var baseColor = Shader.PropertyToID("_BaseColor");
            var cutoff = Shader.PropertyToID("_Cutoff");
            var shooter = Track(new GameObject("Shooter")).AddComponent<Shooter>();
            var bolts = new Laser[names.Length];
            var renderers = new Renderer[names.Length][];
            var minAlpha = new float[names.Length];
            var maxClipRise = new float[names.Length];
            var lastNormalized = new float[names.Length];
            var savedCaptureDelta = Time.captureDeltaTime;
            try
            {
                // A fixed frame clock stops a load hitch flying short bolts past range unsampled.
                Time.captureDeltaTime = Time.fixedDeltaTime / 2f;
                for (var i = 0; i < names.Length; i++)
                {
                    var prefab = AssetDatabase.LoadAssetAtPath<Laser>($"Assets/Prefabs/Weapons/Projectiles/{names[i]}.prefab");
                    Assert.IsTrue(prefab, $"{names[i]} prefab");
                    bolts[i] = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
                    Projectiles.Register(bolts[i], bolts[i].ReturnToPoolImmediate);
                    bolts[i].Initialize(shooter);
                    bolts[i].Launch(Vector3.up, Vector3.up * 50f);
                    renderers[i] = bolts[i].GetComponentsInChildren<Renderer>();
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
                            renderer.GetPropertyBlock(block);
                            var alpha = block.GetColor(baseColor).a;
                            minAlpha[i] = Mathf.Min(minAlpha[i], alpha);
                            var material = renderer.sharedMaterial;
                            if (!material.IsKeywordEnabled("_ALPHATEST_ON")) continue;
                            // A pixel survives clipping when its texture alpha reaches cutoff / alpha.
                            var authored = material.GetFloat(cutoff) / material.color.a;
                            var effective = (block.HasFloat(cutoff) ? block.GetFloat(cutoff) : material.GetFloat(cutoff)) / alpha;
                            maxClipRise[i] = Mathf.Max(maxClipRise[i], effective - authored);
                        }
                    }
                }
            }
            finally
            {
                Time.captureDeltaTime = savedCaptureDelta;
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
        }

        private Laser Fire(string prefabName, Vector3 direction, ProjectileService projectiles)
        {
            hitAt = null;
            var target = Track(new GameObject("Target") { layer = LayerIds.Ship });
            target.transform.position = direction * 3f;
            var collider = target.AddComponent<SphereCollider>();
            collider.isTrigger = true;
            collider.radius = 0.5f;
            DamageableColliderRegistration.Register(target.AddComponent<Target>());
            var shooter = Track(new GameObject("Shooter")).AddComponent<Shooter>();
            var prefab = AssetDatabase.LoadAssetAtPath<Laser>($"Assets/Prefabs/Weapons/Projectiles/{prefabName}.prefab");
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
