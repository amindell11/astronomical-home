#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Projectiles;
using Damage;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Status;
using Substrate;
using Substrate.Sectors.Elements.Phases;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode.Weapons.Mods
{
    [Category("Weapons")]
    public sealed class WeaponReworkPlayModeTests : PlayModeWorldFixture
    {
        private readonly List<GameObject> spawned = new();

        public override void TearDown()
        {
            Projectiles.ReturnAllToPool();
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        private Ship ShipAt(Vector3 at, int team)
        {
            var ship = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), at, GamePlane.Rotation);
            spawned.Add(ship.gameObject);
            ship.Initialize(team, 0, Projectiles);
            return ship;
        }

        private T Mount<T>(Ship ship, string weapon, params string[] keys) where T : WeaponComponent
        {
            ship.Reequip(TestAssets.Load<T>($"Assets/Prefabs/Weapons/{weapon}.prefab"), null);
            var gun = (T)ship.Weapons.Primary;
            gun.Behaviours.Set(keys.Select(key => TestAssets.Load<WeaponBehaviourMod>(
                $"Assets/Settings/Weapons/Mods/Behaviours/{key}.asset")).ToArray());
            return gun;
        }

        private static Collider Hull(Ship ship) => ship.GetComponentsInChildren<Collider>()
            .First(c => c.gameObject.layer == LayerIds.Ship && c.enabled && !c.isTrigger);

        private static Dictionary<Ship, float> TrackLaserDamage(params Ship[] ships)
        {
            var taken = ships.ToDictionary(ship => ship, _ => 0f);
            foreach (var ship in ships)
                ship.Damage.OnDamaged += hit => { if (hit.Info.Kind == DamageKind.Laser) taken[ship] += hit.Info.Amount; };
            return taken;
        }

        private static Vector3 Ahead(WeaponComponent gun) => gun.FireOrigin + gun.FireDirection * 10f;

        private List<T> Live<T>() where T : MonoBehaviour
        {
            var items = new List<T>();
            Projectiles.ForEachLive(item =>
            {
                var match = item as T;
                if (match) items.Add(match);
            });
            return items;
        }

        [UnityTest]
        public IEnumerator DragonbreathSweep_BurnsABastionPylon()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "DragonbreathSweep");
            yield return null;
            var pylon = StrongpointPylon.Spawn(null, GamePlane.WorldPointToPlane(Ahead(gun)), 1, false, default);
            spawned.Add(pylon.gameObject);
            Physics.SyncTransforms();
            var initial = pylon.Health;
            gun.Fire(Ahead(gun), Projectiles);
            yield return new WaitForFixedUpdate();
            Assert.Less(pylon.Health, initial);
        }

        [UnityTest]
        public IEnumerator FlakCurtain_DamagesABastionPylonOnOpeningAndWhileActive()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var pylon = StrongpointPylon.Spawn(null, Vector2.up * 10f, 1, false, default);
            spawned.Add(pylon.gameObject);
            Physics.SyncTransforms();
            var cloud = SimplePool<FlakCloud>.Get(
                TestAssets.Load<FlakCloud>("Assets/Prefabs/Weapons/Projectiles/FlakCloud.prefab"),
                pylon.transform.position, GamePlane.Rotation);
            Projectiles.Register(cloud, cloud.ReturnToPoolImmediate);
            var initial = pylon.Health;
            cloud.Begin(shooter, 1f, 20f);
            var afterOpening = pylon.Health;
            yield return new WaitForFixedUpdate();
            Assert.Less(afterOpening, initial);
            Assert.Less(pylon.Health, afterOpening);
        }

        [UnityTest]
        public IEnumerator FlakCurtain_LeavesARegisteredWallThatDamagesEnemiesNotAllies()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "FlakCurtain");
            yield return null;
            gun.Fire(Ahead(gun), Projectiles);
            for (var i = 0; i < 20 && Live<FlakCloud>().Count < gun.Pellets; i++)
                yield return new WaitForFixedUpdate();
            var wall = Live<FlakCloud>();
            Assert.AreEqual(gun.Pellets, wall.Count);
            foreach (var cloud in wall)
                Assert.That(Vector3.Distance(gun.FireOrigin, cloud.transform.position), Is.EqualTo(10f).Within(0.3f));

            var enemy = ShipAt(wall[0].transform.position, 1);
            var ally = ShipAt(wall[wall.Count - 1].transform.position, 0);
            yield return null;
            var enemyHits = 0;
            var allyHits = 0;
            enemy.Damage.OnDamaged += hit => { if (hit.Info.Kind == DamageKind.Laser) enemyHits++; };
            ally.Damage.OnDamaged += hit => { if (hit.Info.Kind == DamageKind.Laser) allyHits++; };
            for (var i = 0; i < 8; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(enemyHits, 1);
            Assert.AreEqual(0, allyHits);
            Projectiles.ReturnAllToPool();
            Assert.AreEqual(0, Projectiles.ActiveCount);
            Assert.IsTrue(wall.All(cloud => !cloud.gameObject.activeSelf));
        }

        [UnityTest]
        public IEnumerator FlakCurtain_OpeningPopSlowsAndShredsACrossingShip()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "FlakCurtain");
            yield return null;
            var enemy = ShipAt(gun.FireOrigin + gun.FireDirection * 8f, 1);
            yield return null;

            var side = Vector3.Cross(gun.FireDirection, GamePlane.Normal).normalized;
            enemy.Body.linearVelocity = side * 4f;
            var crossing = enemy.Body.linearVelocity.magnitude;
            var taken = TrackLaserDamage(enemy);
            var cloud = SimplePool<FlakCloud>.Get(
                TestAssets.Load<FlakCloud>("Assets/Prefabs/Weapons/Projectiles/FlakCloud.prefab"),
                enemy.transform.position, GamePlane.Rotation);
            Projectiles.Register(cloud, cloud.ReturnToPoolImmediate);
            const float pelletDamage = 40f;
            const float seconds = 1.5f;
            cloud.Begin(shooter, seconds, pelletDamage);
            Assert.Greater(taken[enemy], 0f, "the cloud pops damage the moment it opens on a ship inside it");

            for (var i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            Assert.Less(enemy.Status.ThrustScale, 1f, "a ship inside the cloud loses thrust");
            Assert.Less(enemy.Body.linearVelocity.magnitude, crossing * 0.8f, "the cloud damps a crossing ship's speed");

            enemy.Body.linearVelocity = Vector3.zero;
            enemy.Body.position = cloud.transform.position;
            enemy.transform.position = cloud.transform.position;
            Physics.SyncTransforms();
            var burned = taken[enemy];
            const int burnSteps = 8;
            for (var i = 0; i < burnSteps; i++) yield return new WaitForFixedUpdate();
            var sustained = (taken[enemy] - burned) / (burnSteps * Time.fixedDeltaTime);
            Assert.Greater(sustained, pelletDamage / seconds * 2f,
                "lingering damage is stronger than spreading the pellet across the cloud's life");
        }

        [UnityTest]
        public IEnumerator ChokeFocus_HoldingNarrowsTheFanAndReleaseFiresExtendedRangePellets()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "ChokeFocus");
            yield return null;
            var target = Ahead(gun);
            var held = new WeaponCommand { held = true, pressed = true, targetPoint = target };
            gun.HandleTrigger(in held, Projectiles);
            var wide = gun.ChokeSpread;
            held.pressed = false;
            for (var i = 0; i < 40; i++) gun.HandleTrigger(in held, Projectiles);
            Assert.AreEqual(0, Projectiles.ActiveCount);
            Assert.Less(gun.ChokeSpread, wide);
            Assert.That(gun.ChokeFocusProgress, Is.EqualTo(1f));
            var release = new WeaponCommand { targetPoint = target };
            gun.HandleTrigger(in release, Projectiles);
            var pellets = Live<Laser>();
            Assert.AreEqual(gun.Pellets, pellets.Count);
            Assert.AreEqual(0f, gun.ChokeFocusProgress);
            Assert.That(pellets[0].MaxDistance, Is.EqualTo(gun.Range * 1.55f).Within(0.01f));
            Assert.That(Vector3.Angle(pellets[0].rb.linearVelocity, pellets[pellets.Count - 1].rb.linearVelocity),
                Is.EqualTo(4f).Within(0.1f));
        }

        [UnityTest]
        public IEnumerator ChokeFocus_AHoldCutOffByAPauseOrAStall_FiresNothing([Values] bool paused)
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "ChokeFocus");
            yield return null;
            var weapons = shooter.Weapons.Arm(Projectiles);
            var release = new WeaponCommand { targetPoint = Ahead(gun) };
            if (paused) shooter.AddFlight(TestAssets.LoadPlayerPilot());

            weapons.Fire(WeaponSlot.Primary, new WeaponCommand { held = true, pressed = true, targetPoint = Ahead(gun) });
            Assert.IsTrue(gun.ChokeFocusing, "test premise: the held trigger focuses the gun");
            // No step runs before the pause: the flight reads input, which batch mode leaves null.
            if (paused) shooter.Flight.enabled = false;
            else shooter.Status.Apply(StatusEffect.Stalled, 5f * Time.fixedDeltaTime);

            for (var i = 0; i < 20 && !shooter.Status.CanFire; i++)
            {
                weapons.Fire(WeaponSlot.Primary, in release);
                yield return new WaitForFixedUpdate();
            }
            Assert.IsTrue(shooter.Status.CanFire, "test premise: the gun can fire again");
            weapons.Fire(WeaponSlot.Primary, in release);

            Assert.AreEqual(0, Projectiles.ActiveCount, "nobody let go of the trigger to fire");
        }

        [UnityTest]
        public IEnumerator FlakCurtain_WithChokeFocus_HoldMergesIntoLargerExtendedCloud()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "FlakCurtain", "ChokeFocus");
            yield return null;
            var far = gun.FireOrigin + gun.FireDirection * (gun.Range * 1.4f);
            var held = new WeaponCommand { held = true, pressed = true, targetPoint = far };
            for (var i = 0; i < 40; i++) gun.HandleTrigger(in held, Projectiles);
            var release = new WeaponCommand { targetPoint = far };
            gun.HandleTrigger(in release, Projectiles);
            var merged = Live<Laser>().Single();
            var mergedScale = merged.DamageScale;
            for (var i = 0; i < 80 && Live<FlakCloud>().Count == 0; i++)
                yield return new WaitForFixedUpdate();
            var heavy = Live<FlakCloud>().Single();
            Assert.That(Vector3.Distance(gun.FireOrigin, heavy.transform.position), Is.EqualTo(gun.Range * 1.4f).Within(0.5f),
                "the held burst reaches past the base range");
            Assert.That(heavy.RadiusScale, Is.EqualTo(gun.ChokeFlakRadiusScale).Within(0.001f));
            Assert.Greater(heavy.EffectiveRadius, heavy.Radius * 2f);

            Projectiles.ReturnAllToPool();
            gun.Reset();
            var tap = new WeaponCommand { held = true, pressed = true, targetPoint = far };
            gun.HandleTrigger(in tap, Projectiles);
            gun.HandleTrigger(in release, Projectiles);
            var wall = Live<Laser>();
            Assert.AreEqual(gun.Pellets, wall.Count, "a tap keeps the wide multi-cloud wall");
            Assert.That(mergedScale, Is.EqualTo(wall[0].DamageScale * gun.Pellets).Within(0.001f),
                "the merged cloud carries the whole shell's damage");
            for (var i = 0; i < 80 && Live<FlakCloud>().Count < gun.Pellets; i++)
                yield return new WaitForFixedUpdate();
            var clouds = Live<FlakCloud>();
            Assert.AreEqual(gun.Pellets, clouds.Count);
            foreach (var cloud in clouds)
            {
                Assert.AreEqual(1f, cloud.RadiusScale);
                Assert.That(Vector3.Distance(gun.FireOrigin, cloud.transform.position), Is.EqualTo(gun.Range).Within(0.5f));
            }
        }

        [UnityTest]
        public IEnumerator PlasmaLoom_FiresSlowLongLivedLargeHitboxBubble()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Rippers>(shooter, "Rippers", "PlasmaLoom");
            var enemy = ShipAt(gun.FireOrigin + gun.FireDirection * 6f, 1);
            yield return null;
            shooter.Body.linearVelocity = Vector3.zero;
            var taken = TrackLaserDamage(enemy);
            var popper = gun.Fire(enemy.transform.position, Projectiles) as PlasmaBubble;
            Assert.IsTrue(popper, "Plasma Loom fires a bubble, not a slug");
            Assert.AreEqual(0, Live<Laser>().Count);
            for (var i = 0; i < 100 && popper.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(popper.gameObject.activeSelf, "the bubble pops on the enemy hull");
            Assert.Greater(taken[enemy], 0f);

            Object.DestroyImmediate(enemy.gameObject);
            gun.Reset();
            var bubble = (PlasmaBubble)gun.Fire(Ahead(gun), Projectiles);
            Assert.GreaterOrEqual(bubble.Radius, 0.9f, "the hitbox is far larger than a slug's");
            var glide = bubble.rb.linearVelocity.magnitude;
            Assert.That(glide, Is.EqualTo(8.5f).Within(0.5f));
            for (var i = 0; i < 50; i++) yield return new WaitForFixedUpdate();
            Assert.IsTrue(bubble.gameObject.activeSelf, "the bubble still lingers after a second");
            var eased = bubble.rb.linearVelocity.magnitude;
            Assert.Less(eased, glide, "drag eases the bubble as it glides");
            Assert.Greater(eased, 5f, "light drag leaves the bubble moving through the lane");
            var steps = Mathf.CeilToInt(bubble.Lifetime / Time.fixedDeltaTime) + 10;
            for (var i = 0; i < steps && bubble.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(bubble.gameObject.activeSelf, "the bubble expires by time");
            Assert.AreEqual(0, Projectiles.ActiveCount);
        }

        [UnityTest]
        public IEnumerator PlasmaLoom_CurvesInOnANearbyEnemy()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Rippers>(shooter, "Rippers", "PlasmaLoom");
            yield return null;
            shooter.Body.linearVelocity = Vector3.zero;
            var bubble = (PlasmaBubble)gun.Fire(gun.FireOrigin + gun.FireDirection * 40f, Projectiles);
            Assert.IsFalse(bubble.Seeking);
            var launch = bubble.rb.linearVelocity;
            var side = Vector3.Cross(gun.FireDirection, GamePlane.Normal).normalized;
            var enemy = ShipAt(bubble.transform.position + gun.FireDirection * 4f + side * 4f, 1);
            Physics.SyncTransforms();
            for (var i = 0; i < 8 && bubble.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(bubble.gameObject.activeSelf, "the bubble is still drifting when it starts to curve");
            Assert.IsTrue(bubble.Seeking, "a bubble inside seek range wakes toward an enemy ship");
            var toward = GamePlane.WorldDirOnPlane(enemy.transform.position - bubble.transform.position);
            var steered = GamePlane.WorldDirOnPlane(bubble.rb.linearVelocity);
            var launched = GamePlane.WorldDirOnPlane(launch);
            Assert.Greater(Vector3.Dot(steered, toward), Vector3.Dot(launched, toward),
                "the bubble curves its velocity toward the enemy ship");
        }

        [UnityTest]
        public IEnumerator ArcWeb_NodesOnTwoTargetsArcLightningAndDamageCrossingEnemy()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Rippers>(shooter, "Rippers", "ArcWeb");
            var side = Vector3.Cross(gun.FireDirection, GamePlane.Normal).normalized;
            var first = ShipAt(Ahead(gun) - side * 4f, 1);
            var second = ShipAt(Ahead(gun) + side * 4f, 1);
            var crossing = ShipAt(Ahead(gun), 1);
            yield return null;

            foreach (var target in new[] { first, second })
            {
                for (var i = 0; i < 200 && !gun.CanFire(); i++) yield return new WaitForFixedUpdate();
                var slug = (Laser)gun.Fire(target.transform.position, Projectiles);
                var hull = Hull(target);
                slug.transform.position = hull.ClosestPoint(slug.transform.position);
                slug.SendMessage("OnTriggerEnter", hull);
            }
            Assert.AreEqual(2, gun.ArcNodeCount);

            var taken = TrackLaserDamage(first, second, crossing);
            for (var i = 0; i < 10; i++) yield return new WaitForFixedUpdate();
            Assert.AreEqual(1, gun.ArcLinkCount);
            Assert.Greater(taken[first], 0f, "the arc shocks its first anchor");
            Assert.Greater(taken[second], 0f, "the arc shocks its second anchor");
            Assert.Greater(taken[crossing], 0f, "the lightning fence shocks a ship crossing it");

            Projectiles.ReturnAllToPool();
            Assert.AreEqual(0, Projectiles.ActiveCount, "the nodes flush with the episode");
            yield return new WaitForFixedUpdate();
            Assert.AreEqual(0, gun.ArcNodeCount);
        }

        [UnityTest]
        public IEnumerator DragonbreathSweep_SweepingFlameConeDamagesTargetsInFrontOfNose()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "DragonbreathSweep");
            var side = Vector3.Cross(gun.FireDirection, GamePlane.Normal).normalized;
            var ahead = ShipAt(gun.FireOrigin + gun.FireDirection * 5f, 1);
            var flank = ShipAt(gun.FireOrigin + side * 6f, 1);
            var behind = ShipAt(gun.FireOrigin - gun.FireDirection * 6f, 1);
            yield return null;
            var taken = TrackLaserDamage(ahead, flank, behind);

            Assert.IsNull(gun.Fire(Ahead(gun), Projectiles), "the flame launches no pellets");
            Assert.IsTrue(gun.DragonbreathActive);
            Assert.AreEqual(0, Live<Laser>().Count);
            for (var i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(taken[ahead], 0f, "the cone burns what is in front of the nose");
            Assert.AreEqual(0f, taken[flank], "the flank sits outside the cone before the sweep");

            var turn = Vector3.SignedAngle(gun.FireDirection, flank.transform.position - gun.FireOrigin, GamePlane.Normal);
            var rotation = Quaternion.AngleAxis(turn, GamePlane.Normal) * shooter.transform.rotation;
            shooter.transform.rotation = rotation;
            shooter.Body.rotation = rotation;
            shooter.Body.angularVelocity = Vector3.zero;
            for (var i = 0; i < 6; i++) yield return new WaitForFixedUpdate();
            Assert.Greater(taken[flank], 0f, "turning the hull sweeps the flame across the flank");

            while (gun.DragonbreathActive) yield return new WaitForFixedUpdate();
            Assert.AreEqual(0f, taken[behind], "nothing behind the nose burns");
            Assert.Less(taken[ahead] + taken[flank], 90f * 0.55f * 1.2f, "one burn deals about a shell's worth per target");
        }

        [UnityTest]
        public IEnumerator DragonbreathSweep_HeldTriggerWaitsForBurnToFinish_BeforeSpendingNextShell()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Scatterguns>(shooter, "Scattergun", "DragonbreathSweep", "FlakCurtain");
            yield return null;
            var startAmmo = gun.Rounds.AmmoCount;
            var hold = new WeaponCommand { held = true, pressed = true, targetPoint = Ahead(gun) };

            gun.HandleTrigger(in hold, Projectiles);
            Assert.IsTrue(gun.DragonbreathActive);
            Assert.AreEqual(startAmmo - 1, gun.Rounds.AmmoCount);

            var elapsed = 0f;
            while (elapsed < 0.50f)
            {
                yield return new WaitForFixedUpdate();
                elapsed += Time.fixedDeltaTime;
                gun.HandleTrigger(in hold, Projectiles);
                Assert.IsTrue(gun.DragonbreathActive, "the first burn stays active past the scattergun cooldown");
                Assert.AreEqual(startAmmo - 1, gun.Rounds.AmmoCount, "holding fire does not spend another shell mid-burn");
            }

            var safety = 0;
            while (gun.DragonbreathActive && safety++ < 20)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(gun.DragonbreathActive, "the first burn completes cleanly");
            Assert.AreEqual(3, Live<FlakCloud>().Count, "completing the burn spawns its flak curtain clouds");

            gun.HandleTrigger(in hold, Projectiles);
            Assert.IsTrue(gun.DragonbreathActive, "holding fire starts the next burn once the first ends");
            Assert.AreEqual(startAmmo - 2, gun.Rounds.AmmoCount);
        }

        [UnityTest]
        public IEnumerator AirburstDetonator_RequiresReleaseAndSplitsTheLiveShellWithoutAnotherShot()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Cannons>(shooter, "Cannon", "AirburstDetonator");
            yield return null;
            var target = Ahead(gun);
            var press = new WeaponCommand { held = true, pressed = true, targetPoint = target };
            gun.HandleTrigger(in press, Projectiles);
            var shell = Live<Laser>().Single();
            Assert.IsTrue(shell.AirburstArmed);
            gun.HandleTrigger(in press, Projectiles);
            Assert.AreSame(shell, Live<Laser>().Single());
            yield return new WaitForFixedUpdate();
            var release = new WeaponCommand { targetPoint = target };
            gun.HandleTrigger(in release, Projectiles);
            var forward = shell.rb.linearVelocity.normalized;
            gun.HandleTrigger(in press, Projectiles);
            Assert.IsFalse(shell.gameObject.activeSelf);
            var fan = Live<Laser>();
            Assert.AreEqual(7, fan.Count);
            Assert.IsFalse(gun.CanFire(), "airburst did not reset the cannon cooldown");
            foreach (var fragment in fan)
                Assert.Less(Vector3.Angle(forward, fragment.rb.linearVelocity), 23f);
        }

        [UnityTest]
        public IEnumerator SiegeBrace_StationaryGunHasNoRecoilAndFiresFasterThanMovingGun()
        {
            var shooter = ShipAt(Vector3.zero, 0);
            var gun = Mount<Cannons>(shooter, "Cannon", "SiegeBrace");
            yield return null;
            shooter.Body.linearVelocity = Vector3.zero;
            Assert.IsTrue(gun.SiegeBraced);
            var bracedReported = gun.ProjectileSpeed;
            var braced = (Laser)gun.Fire(Ahead(gun), Projectiles);
            var fast = braced.rb.linearVelocity.magnitude;
            Assert.That(bracedReported, Is.EqualTo(fast).Within(0.05f), "reported ProjectileSpeed reflects Siege brace");
            Assert.IsFalse(gun.StallsThrusters);
            yield return new WaitForFixedUpdate();
            Assert.That(shooter.Body.linearVelocity.magnitude, Is.LessThan(0.1f));

            gun.Reset();
            shooter.Body.linearVelocity = Vector3.Cross(gun.FireDirection, GamePlane.Normal) * 5f;
            Assert.IsFalse(gun.SiegeBraced);
            var movingReported = gun.ProjectileSpeed;
            var moving = (Laser)gun.Fire(Ahead(gun), Projectiles);
            Assert.That(fast / moving.rb.linearVelocity.magnitude, Is.EqualTo(1.85f).Within(0.05f));
            Assert.That(bracedReported / movingReported, Is.EqualTo(1.85f).Within(0.05f));
            Assert.IsTrue(gun.StallsThrusters);
        }
    }
}
#endif
