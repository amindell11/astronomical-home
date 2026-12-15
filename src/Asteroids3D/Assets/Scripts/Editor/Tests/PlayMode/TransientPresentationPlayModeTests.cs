using System.Collections;
using Combat.Projectiles;
using Combat.Projectiles.Visual;
using NUnit.Framework;
using Ships.Registry;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
using Substrate.Services.Projectiles;

namespace Tests.PlayMode
{
    /// <summary>
    /// Session presentation policy on pooled transients: a headless session's ProjectileService darkens
    /// what it checks out, the same pooled instance lights back up when a presenting session checks it
    /// out next (the pool is process-wide and crosses sessions), and that darkening is the whole gate —
    /// a darkened part spawns no effects, with no second check inside the part.
    /// </summary>
    [Category("Presentation")]
    public class TransientPresentationPlayModeTests : PlayModeWorldFixture
    {
        private const string ConcussionWavePrefabPath = "Assets/Prefabs/Weapons/Projectiles/ConcussionWave.prefab";

        private ProjectileService headless;

        public override void SetUp()
        {
            base.SetUp();
            var host = new GameObject("[HeadlessHost]");
            headlessHost = host;
            headless = new ProjectileService(host.transform, presentationEnabled: false);
        }

        public override void TearDown()
        {
            DestroyTestObject(headlessHost);
            headless = null;
            base.TearDown();
        }

        private GameObject headlessHost;

        [UnityTest]
        public IEnumerator LaserCheckout_IsDarkHeadless_ThenRestoredByPresentingSession()
        {
            var prefab = TestAssets.Load<Laser>("Assets/Prefabs/Weapons/Projectiles/Laser.prefab");
            var laser = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                headless.Register(laser, laser.ReturnToPoolImmediate);

                Assert.IsFalse(laser.GetComponent<LaserVisual>().enabled);
                foreach (var renderer in laser.GetComponentsInChildren<Renderer>(true))
                    Assert.IsFalse(renderer.enabled, $"renderer '{renderer.name}' still enabled headless");

                laser.ReturnToPoolImmediate();
                yield return null;

                var reused = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
                Assert.AreSame(laser, reused, "expected the pool to hand back the darkened instance");
                Projectiles.Register(reused, reused.ReturnToPoolImmediate);

                Assert.IsTrue(reused.GetComponent<LaserVisual>().enabled);
                foreach (var renderer in reused.GetComponentsInChildren<Renderer>(true))
                    Assert.IsTrue(renderer.enabled, $"renderer '{renderer.name}' not restored");

                reused.ReturnToPoolImmediate();
            }
            finally
            {
                SimplePool<Laser>.Clear();
            }
        }

        [UnityTest]
        public IEnumerator MissileCheckout_StopsTheBurningExhaust_InAHeadlessSession()
        {
            var prefab = TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab");
            var missile = SimplePool<Missile>.Get(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var exhaust = missile.GetComponentInChildren<ParticleSystem>();
                yield return null;
                Assert.IsTrue(exhaust.isPlaying, "test premise: the exhaust burns from checkout");

                headless.Register(missile, missile.ReturnToPoolImmediate);

                Assert.IsFalse(exhaust.isPlaying, "the exhaust still simulates headless");
                missile.ReturnToPoolImmediate();
            }
            finally
            {
                SimplePool<Missile>.Clear();
            }
        }

        [UnityTest]
        public IEnumerator ConcussionWave_PoolsItsBurst_OnlyInAPresentingSession()
        {
            var prefab = TestAssets.Load<ConcussionWave>(ConcussionWavePrefabPath);
            var wave = SimplePool<ConcussionWave>.Get(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                var before = ActiveVfxCount();
                headless.Register(wave, wave.ReturnToPoolImmediate);
                wave.Begin(new ShipId(1));
                yield return null;
                Assert.AreEqual(before, ActiveVfxCount(), "a headless session must pool no burst VFX on detonation");

                wave.ReturnToPoolImmediate();
                wave = SimplePool<ConcussionWave>.Get(prefab, Vector3.zero, Quaternion.identity);
                Projectiles.Register(wave, wave.ReturnToPoolImmediate);
                wave.Begin(new ShipId(1));
                yield return null;
                Assert.Greater(ActiveVfxCount(), before, "the same wave pools its burst in a presenting session");
                wave.ReturnToPoolImmediate();
            }
            finally
            {
                SimplePool<ConcussionWave>.Clear();
            }
        }

        [UnityTest]
        public IEnumerator ConcussionWave_IsDrawnAsWideAsItReaches_AndAReusedOneStartsFromNothing()
        {
            var prefab = TestAssets.Load<ConcussionWave>(ConcussionWavePrefabPath);
            var wave = SimplePool<ConcussionWave>.Get(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                Projectiles.Register(wave, wave.ReturnToPoolImmediate);
                wave.Begin(new ShipId(1));
                for (var frame = 0; frame < 4; frame++)
                {
                    yield return null;
                    Assert.AreEqual(wave.Radius, wave.transform.localScale.x, 0.0001f, "the drawn front is the one that hurts");
                }
                Assert.Greater(wave.Radius, 0f, "test premise: the wave is spreading");

                wave.ReturnToPoolImmediate();
                var reused = SimplePool<ConcussionWave>.Get(prefab, Vector3.zero, Quaternion.identity);
                Assert.AreSame(wave, reused, "expected the pool to hand back the spent wave");
                Assert.AreEqual(Vector3.zero, reused.transform.localScale);
                reused.ReturnToPoolImmediate();
            }
            finally
            {
                SimplePool<ConcussionWave>.Clear();
            }
        }

        private static int ActiveVfxCount() =>
            Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None).Length;
    }
}
