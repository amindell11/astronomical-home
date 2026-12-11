#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Combat.Projectiles.Visual;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class ScattergunPlayModeTests : PlayModeWorldFixture
    {
        private const string PrefabPath = "Assets/Prefabs/Weapons/Scattergun.prefab";
        private const string StoppingPowerPath = "Assets/Settings/Weapons/Mods/Behaviours/StoppingPower.asset";

        private readonly List<GameObject> spawned = new();
        private readonly List<int> landed = new();
        private float savedTimeScale;
        private float savedCaptureDelta;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            savedTimeScale = Time.timeScale;
            savedCaptureDelta = Time.captureDeltaTime;
        }

        [TearDown]
        public override void TearDown()
        {
            Time.timeScale = savedTimeScale;
            Time.captureDeltaTime = savedCaptureDelta;
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            landed.Clear();
            base.TearDown();
        }

        [Test]
        public void OnePull_LaunchesEveryPelletInsideTheCone()
        {
            var gun = Spawn();
            var fires = 0;
            gun.OnFire += () => fires++;
            var before = gun.Rounds.AmmoCount;

            var first = gun.Fire(Ahead(gun), Projectiles);

            Assert.IsNotNull(first);
            Assert.AreEqual(1, fires);
            Assert.AreEqual(before - 1, gun.Rounds.AmmoCount);
            Assert.AreEqual(gun.Pellets, Projectiles.ActiveCount);

            var half = gun.SpreadDegrees * 0.5f;
            var directions = new List<Vector3>();
            Projectiles.ForEachLive(live =>
            {
                var body = live.GetComponent<Rigidbody>();
                Assert.IsNotNull(body, live.name);
                Assert.Greater(body.linearVelocity.sqrMagnitude, 0f, live.name);
                Assert.LessOrEqual(Vector3.Angle(body.linearVelocity, gun.FireDirection), half + 0.01f, live.name);
                directions.Add(body.linearVelocity);
            });

            Assert.AreEqual(gun.Pellets, directions.Count);
            if (directions.Count < 2) return;

            var widest = 0f;
            for (var i = 0; i < directions.Count; i++)
            for (var j = i + 1; j < directions.Count; j++)
                widest = Mathf.Max(widest, Vector3.Angle(directions[i], directions[j]));
            Assert.AreEqual(gun.SpreadDegrees, widest, 0.1f);
        }

        [UnityTest]
        public IEnumerator Pellets_ReturnToThePoolAtTheirRange()
        {
            var gun = Spawn();
            Assert.Greater(gun.ProjectileSpeed, 0f);
            Assert.Greater(gun.Range, 0f);
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(gun.Pellets, Projectiles.ActiveCount);

            var halfFlight = 0.5f * gun.Range / gun.ProjectileSpeed;
            var bound = Mathf.CeilToInt(gun.Range / gun.ProjectileSpeed / Time.fixedDeltaTime) + 5;
            var liveShortOfRange = -1;
            for (var step = 1; step <= bound; step++)
            {
                yield return new WaitForFixedUpdate();
                if (liveShortOfRange >= 0 || step * Time.fixedDeltaTime < halfFlight) continue;

                liveShortOfRange = Projectiles.ActiveCount;
                Projectiles.ForEachLive(live =>
                {
                    var shot = live as ProjectileBase;
                    Assert.IsNotNull(shot, live.name);
                    Assert.Less(shot.DistanceTraveled, gun.Range * 0.75f, live.name);
                });
            }

            Assert.AreEqual(gun.Pellets, liveShortOfRange, "still in flight well short of range");
            Assert.AreEqual(0, Projectiles.ActiveCount);

            var parked = SimplePool<Laser>.PoolSize;
            yield return Until(() => gun.CanFire(), Mathf.CeilToInt(1f / Time.fixedDeltaTime));
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(parked - gun.Pellets, SimplePool<Laser>.PoolSize, "the next pull reuses the returned pellets");
        }

        [UnityTest]
        public IEnumerator Magazine_EmptiesThenReloads()
        {
            // One Update per fixed step, so the magazine timer and the cooldown advance together.
            Time.timeScale = 1f;
            Time.captureDeltaTime = Time.fixedDeltaTime;

            var gun = Spawn();
            var rounds = gun.Rounds;
            var cooldown = gun.GetComponent<Cooldown>();
            Assert.IsNotNull(rounds);
            Assert.IsNotNull(cooldown);
            Assert.Greater(rounds.MaxAmmo, 0);
            Assert.Greater(rounds.ReloadTime, 0f);
            Assert.AreEqual(Rounds.RefillMode.Magazine, rounds.Refill);
            var gapSteps = Mathf.CeilToInt(cooldown.SecondsBetweenShots / Time.fixedDeltaTime) + 1;

            for (var shot = 0; shot < rounds.MaxAmmo; shot++)
            {
                if (shot > 0)
                    yield return Until(() => gun.CanFire(), gapSteps);
                Assert.IsTrue(gun.CanFire(), $"pull {shot}");
                Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles), $"pull {shot}");
            }

            Assert.AreEqual(0, rounds.AmmoCount);
            Assert.IsFalse(rounds.CanFire());
            Assert.IsTrue(rounds.IsReloading, "an empty magazine starts its own reload");
            Assert.IsNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(0, rounds.AmmoCount);

            var reloadSteps = Mathf.CeilToInt((rounds.ReloadTime + cooldown.SecondsBetweenShots) / Time.fixedDeltaTime) + 3;
            yield return Until(() => rounds.AmmoCount == rounds.MaxAmmo && gun.CanFire(), reloadSteps);
            Assert.IsFalse(rounds.IsReloading);
            Assert.AreEqual(rounds.MaxAmmo, rounds.AmmoCount);
            Assert.IsTrue(gun.CanFire());
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
        }

        [Test]
        public void AiShip_MountsAndFiresIt()
        {
            var prefab = TestAssets.Load<Scatterguns>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(0, 0, Projectiles);
            ship.Reequip(prefab, null);

            var primary = (Scatterguns)ship.Weapons.Primary;
            var sight = ship.Weapons.Context.Sight(WeaponSlot.Primary);
            Assert.IsNotNull(sight);
            var near = primary.FireOrigin + primary.FireDirection * 8f;
            var far = primary.FireOrigin + primary.FireDirection * (primary.FireRange + 5f);
            Assert.IsTrue(sight.Evaluate(near), "inside fire distance and angle");
            Assert.IsFalse(sight.Evaluate(far), "past fire distance");
            Assert.AreEqual(prefab.HoldRange, ship.Weapons.Context.HoldRange(WeaponSlot.Primary));

            ship.Weapons.Arm(Projectiles).Fire(WeaponSlot.Primary, new WeaponCommand { held = true, targetPoint = near });
            Assert.AreEqual(primary.Pellets, Projectiles.ActiveCount);
        }

        [UnityTest]
        public IEnumerator Pellets_KnockTheirTargetBackAlongTheShot()
        {
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), Vector3.zero, GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            shooter.Reequip(TestAssets.Load<Scatterguns>(PrefabPath), null);
            var gun = (Scatterguns)shooter.Weapons.Primary;

            var target = Object.Instantiate(TestAssets.LoadCrimsonPrefab(),
                gun.FireOrigin + gun.FireDirection * 6f, GamePlane.Rotation);
            spawned.Add(target.gameObject);
            target.Initialize(1, 0, Projectiles);
            var shieldAndHull = target.ShieldPct + target.HealthPct;

            Assert.IsNotNull(gun.Fire(target.transform.position, Projectiles));
            for (var step = 0; step < 30 && target.ShieldPct + target.HealthPct >= shieldAndHull; step++)
                yield return new WaitForFixedUpdate();

            Assert.Less(target.ShieldPct + target.HealthPct, shieldAndHull, "a pellet hit the target");
            Assert.Greater(Vector3.Dot(target.Rigidbody.linearVelocity, gun.FireDirection), 0f,
                "the hit pushed the target along the shot");
        }

        [UnityTest]
        public IEnumerator StoppingPower_ShovesAPointBlankTargetFarHarder()
        {
            var plain = new List<float>();
            yield return BlastAlongTheShot(Vector3.zero, false, plain);
            Assert.That(landed, Is.Empty, "without Stopping power no landing is announced");
            var stopping = new List<float>();
            yield return BlastAlongTheShot(GamePlane.PlaneDirToWorld(new Vector2(80f, 0f)), true, stopping);

            Assert.Greater(plain[0], 0f, "the bare pellets still knock the target back");
            Assert.Greater(stopping[0], plain[0] * 1.5f, "landing together, the pellets shove harder than their sum");
            Assert.That(landed, Has.Count.GreaterThan(1), "each landing pellet is announced, for the shake and spark");
            Assert.That(landed, Is.EqualTo(Enumerable.Range(1, landed.Count)), "counting up as they land");
        }

        [Test]
        public void Fire_TriggersMuzzleVfx_AndHonorsPresentationToggle()
        {
            var gun = Spawn();
            var before = ActiveFlashes();
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            var flashed = NewFlashes(before);
            Assert.AreEqual(1, flashed.Count, "one muzzle flash per shot");
            Assert.IsTrue(flashed[0].gameObject.activeInHierarchy, "the muzzle flash is live");
            Assert.Less(Vector3.Distance(flashed[0].transform.position, gun.FireOrigin), 1.25f,
                "the flash sits on the muzzle");

            gun.GetComponent<WeaponMuzzleVfx>().ApplyPresentation(false);
            gun.Reset();
            var hidden = ActiveFlashes();
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles), "the gun still fires with the flash hidden");
            Assert.AreEqual(0, NewFlashes(hidden).Count, "a hidden muzzle spawns no flash");
        }

        [UnityTest]
        public IEnumerator Pellets_CycleChunkMeshes_TumbleInFlight_AndResetOnReturn()
        {
            Time.captureDeltaTime = Time.fixedDeltaTime;
            var gun = Spawn();
            Assert.GreaterOrEqual(gun.Pellets, 3, "a volley has to be long enough to reach every chunk");
            Assert.IsNotNull(gun.Fire(Ahead(gun), Projectiles));
            Assert.AreEqual(gun.Pellets, Projectiles.ActiveCount);

            var seen = new HashSet<string>();
            var pellets = new List<ProjectileBase>();
            var pivots = new List<Transform>();
            Projectiles.ForEachLive(live =>
            {
                var shot = live as ProjectileBase;
                Assert.IsNotNull(shot, live.name);
                var visual = shot.GetComponent<ScatterFlakVisual>();
                Assert.IsNotNull(visual, shot.name);
                Transform pivot;
                MeshFilter filter;
                using (var serialized = new SerializedObject(visual))
                {
                    pivot = serialized.FindProperty("chunkPivot").objectReferenceValue as Transform;
                    filter = serialized.FindProperty("chunkMeshFilter").objectReferenceValue as MeshFilter;
                }

                Assert.IsNotNull(pivot, $"{shot.name} chunk pivot");
                Assert.IsNotNull(filter, $"{shot.name} chunk mesh");
                Assert.IsNotNull(filter.sharedMesh, $"{shot.name} chunk mesh");
                seen.Add(filter.sharedMesh.name);
                pellets.Add(shot);
                pivots.Add(pivot);
            });

            Assert.That(seen, Is.EquivalentTo(new[] { "FlakChunkA", "FlakChunkB", "FlakChunkC" }));
            var before = pivots[0].localRotation;
            var spun = false;
            for (var i = 0; i < 10 && !spun; i++)
            {
                yield return null;
                if (pellets[0].gameObject.activeSelf)
                    spun = Quaternion.Angle(before, pivots[0].localRotation) > 0.5f;
            }

            Assert.IsTrue(pellets[0].gameObject.activeSelf, "the pellet stays in flight while it tumbles");
            Assert.IsTrue(spun, "the chunk tumbles in flight");
            for (var i = 0; i < pellets.Count; i++)
            {
                pellets[i].ReturnToPoolImmediate();
                Assert.Less(Quaternion.Angle(pivots[i].localRotation, Quaternion.identity), 0.01f,
                    $"{pellets[i].name} chunk rotation settles when the pellet returns");
                Assert.Less(pivots[i].localPosition.magnitude, 1e-4f,
                    $"{pellets[i].name} chunk stagger resets when the pellet returns");
            }
        }

        [UnityTest]
        public IEnumerator PelletStreak_StaysVisibleUntilRangeEnd_AndRestoresOnReuse()
        {
            Time.captureDeltaTime = Time.fixedDeltaTime / 2f;
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), new Vector3(0f, -50f, 0f), GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            var baseColor = Shader.PropertyToID("_BaseColor");
            var block = new MaterialPropertyBlock();

            foreach (var pelletPath in new[]
                     {
                         "Assets/Prefabs/Weapons/Projectiles/ScatterPellet.prefab",
                         "Assets/Prefabs/Weapons/Projectiles/Enemies/ShoalScatterPellet.prefab",
                     })
            {
                var prefabGo = AssetDatabase.LoadMainAssetAtPath(pelletPath) as GameObject;
                Assert.IsNotNull(prefabGo, pelletPath);
                var prefab = prefabGo.GetComponent<Laser>();
                Assert.IsNotNull(prefab, pelletPath);
                var pellet = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
                Projectiles.Register(pellet, pellet.ReturnToPoolImmediate);
                pellet.Initialize(shooter);
                pellet.Launch(Vector3.up, Vector3.up * pellet.LaserSpeed);

                var visual = pellet.GetComponent<ScatterFlakVisual>();
                Assert.IsNotNull(visual, pelletPath);
                Renderer streak;
                using (var serialized = new SerializedObject(visual))
                    streak = serialized.FindProperty("streakRenderer").objectReferenceValue as Renderer;
                Assert.IsNotNull(streak, pelletPath);
                var baseAlpha = streak.sharedMaterial.GetColor(baseColor).a;
                var minAlpha = baseAlpha;
                var maxNormalized = 0f;

                var deadline = Time.time + 3f;
                while (pellet.gameObject.activeSelf && Time.time < deadline)
                {
                    yield return null;
                    if (!pellet.gameObject.activeSelf) break;
                    maxNormalized = Mathf.Max(maxNormalized, pellet.DistanceTraveled / pellet.MaxDistance);
                    streak.GetPropertyBlock(block);
                    minAlpha = Mathf.Min(minAlpha, block.GetColor(baseColor).a);
                }

                Assert.IsFalse(pellet.gameObject.activeSelf, $"{pelletPath} despawned at range end");
                Assert.Greater(maxNormalized, 0.7f, $"{pelletPath} sampled near range end");
                Assert.GreaterOrEqual(minAlpha, baseAlpha * LaserVisual.AlphaAtRangeEnd - 0.01f,
                    $"{pelletPath} streak stayed visible to range end");

                var reused = SimplePool<Laser>.Get(prefab, Vector3.zero, Quaternion.identity);
                Assert.AreSame(pellet, reused, $"{pelletPath} returned to pool and was reused");
                Projectiles.Register(reused, reused.ReturnToPoolImmediate);
                reused.Initialize(shooter);
                reused.Launch(Vector3.up, Vector3.up * reused.LaserSpeed);
                yield return null;
                streak.GetPropertyBlock(block);
                Assert.GreaterOrEqual(block.GetColor(baseColor).a, baseAlpha * 0.95f,
                    $"{pelletPath} reused streak regains full opacity");
                reused.ReturnToPoolImmediate();
            }
        }

        private IEnumerator BlastAlongTheShot(Vector3 at, bool stoppingPower, List<float> speedAlongShot)
        {
            var shooter = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            spawned.Add(shooter.gameObject);
            shooter.Initialize(0, 0, Projectiles);
            shooter.Reequip(TestAssets.Load<Scatterguns>(PrefabPath), null);
            var gun = (Scatterguns)shooter.Weapons.Primary;
            if (stoppingPower)
                gun.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(StoppingPowerPath) });
            gun.PelletLanded += (_, count) => landed.Add(count);

            var target = Object.Instantiate(TestAssets.LoadCrimsonPrefab(),
                gun.FireOrigin + gun.FireDirection * 4f, GamePlane.Rotation);
            spawned.Add(target.gameObject);
            target.Initialize(1, 0, Projectiles);

            Assert.IsNotNull(gun.Fire(target.transform.position, Projectiles));
            for (var step = 0; step < 20; step++)
                yield return new WaitForFixedUpdate();
            speedAlongShot.Add(Vector3.Dot(target.Rigidbody.linearVelocity, gun.FireDirection));
        }

        private static List<PooledVFX> ActiveFlashes() =>
            new(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None));

        private static List<PooledVFX> NewFlashes(List<PooledVFX> before)
        {
            var known = new HashSet<PooledVFX>(before);
            var added = new List<PooledVFX>();
            foreach (var flash in ActiveFlashes())
                if (!known.Contains(flash)) added.Add(flash);
            return added;
        }

        private Scatterguns Spawn()
        {
            var prefab = TestAssets.Load<Scatterguns>(PrefabPath);
            Assert.IsNotNull(prefab, PrefabPath);
            var gun = Object.Instantiate(prefab, Vector3.zero, GamePlane.Rotation);
            spawned.Add(gun.gameObject);
            return gun;
        }

        private static Vector3 Ahead(WeaponComponent gun) => gun.FireOrigin + gun.FireDirection * 10f;

        private static IEnumerator Until(Func<bool> ready, int maxSteps)
        {
            for (var step = 0; step < maxSteps && !ready(); step++)
                yield return new WaitForFixedUpdate();
        }
    }
}
#endif
