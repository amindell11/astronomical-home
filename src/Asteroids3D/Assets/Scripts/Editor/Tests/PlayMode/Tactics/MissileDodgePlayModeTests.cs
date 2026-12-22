using System.Collections;
using AI;
using AI.Navigation;
using AI.Scanning;
using Asteroids;
using Combat.Projectiles;
using Damage;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode.Tactics
{
    [Category("AI"), LockedPacing]
    public sealed class MissileDodgePlayModeTests : PlayModeWorldFixture
    {
        private GameObject unitsHost;
        private UnitService units;
        private Missile missile;
        private FixedCover cover;
        private Ship hero;
        private Ship rival;

        private sealed class CoverField : IObstacleField
        {
            internal DetectedObstacle obstacle;

            public int QueryObstacles(Vector2 centerPlane, float halfExtent, DetectedObstacle[] buffer)
            {
                buffer[0] = obstacle;
                return 1;
            }

            public bool AnyObstacleWithin(Vector2 centerPlane, float radius) =>
                Vector2.Distance(centerPlane, obstacle.position) <= radius + obstacle.radius;
        }

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("MissileDodgeUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
        }

        public override void TearDown()
        {
            DestroyTestObject(missile);
            DestroyTestObject(cover);
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            SimplePool<Missile>.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ShoalRival_DodgesAStandingShotAfterItsReactionDelay()
        {
            yield return StartFight();
            Launch(blocked: false);
            var flight = (AIFlight)rival.Flight;
            var launchTime = Time.fixedTimeAsDouble;
            var noticedAt = double.NaN;
            var hit = false;
            missile.Hit += (_, target) => hit |= target == rival.Damage;
            var detonated = false;
            missile.OnDetonated += _ => detonated = true;

            while (!detonated && Time.fixedTimeAsDouble - launchTime < 4f)
            {
                yield return new WaitForFixedUpdate();
                if (double.IsNaN(noticedAt) && flight.Navigator.solver.LastCostInput.missile.active != 0)
                    noticedAt = Time.fixedTimeAsDouble - launchTime;
            }

            Assert.That(noticedAt, Is.GreaterThanOrEqualTo(MissileWatch.ReactionDelay - 1e-5f),
                "the rival's plan only reacts after the noticing delay");
            Assert.That(detonated, Is.True, "the missile finished its flight");
            Assert.That(hit, Is.False, "the shot missed the rival's hull");
        }

        [UnityTest]
        public IEnumerator ShoalRival_StaysInTheFightWhenCoverStopsTheMissile()
        {
            yield return StartFight();
            Launch(blocked: true);
            var coverHit = false;
            var rivalHit = false;
            missile.Hit += (_, target) =>
            {
                coverHit |= target == cover;
                rivalHit |= target == rival.Damage;
            };
            var shots = 0;
            rival.Weapons.Fired += _ => shots++;
            for (var t = 0f; t < 2.5f; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();

            Assert.That(coverHit, Is.True, "the missile hit the intervening rock");
            Assert.That(rivalHit, Is.False);
            Assert.That(shots, Is.GreaterThan(0), "the rival kept firing in its fight");
        }

        private IEnumerator StartFight()
        {
            var rank = TestAssets.Load<Faction>("Assets/Settings/Factions/Shoal.asset").Rival;
            rival = units.SpawnShip(rank.ship, rank.pilot, 1, Vector3.zero, GamePlane.Rotation, Field, rank.Loadout);
            hero = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(rival.Kinematics.Forward * 18f), GamePlane.Rotation, null);
            rival.Damage.AlwaysInvulnerable = true;
            hero.Damage.AlwaysInvulnerable = true;
            var flight = (AIFlight)rival.Flight;
            Assert.That(flight.Navigator.mpcSettings.wMissile, Is.GreaterThan(0f));

            var fired = false;
            rival.Weapons.Fired += _ => fired = true;
            for (var step = 0; !fired; step++)
            {
                Assert.That(step, Is.LessThan(250), "the rival engages its normal target");
                yield return new WaitForFixedUpdate();
            }
        }

        private void Launch(bool blocked)
        {
            var at = rival.Kinematics.pos;
            var towardHero = (hero.Kinematics.pos - at).normalized;
            var along = new Vector2(-towardHero.y, towardHero.x);
            var origin = GamePlane.PlanePointToWorld(at - along * 25f);
            var direction = GamePlane.PlaneDirToWorld(along);

            if (blocked)
            {
                var rock = new GameObject("MissileCover") { layer = LayerIds.Asteroid };
                rock.transform.position = GamePlane.PlanePointToWorld(at - along * 12.5f);
                rock.AddComponent<Rigidbody>().isKinematic = true;
                var collider = rock.AddComponent<BoxCollider>();
                collider.size = new Vector3(6f, 6f, 4f);
                cover = rock.AddComponent<FixedCover>();
                cover.Initialize(new CollisionDamageLaw(0f, 0f, 1f));
                ObstacleField.Inner = new CoverField
                {
                    obstacle = new DetectedObstacle(rock.transform.position, 3f, collider, isAsteroid: true),
                };
                Physics.SyncTransforms();
            }

            var prefab = TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab");
            missile = Object.Instantiate(prefab, origin, Quaternion.LookRotation(GamePlane.Normal, direction));
            missile.Initialize(hero);
            missile.Launch(direction, GamePlane.PlanePointToWorld(at));
            missile.SetTarget(rival, holdFor: blocked ? 0.7f : 0f);
        }
    }
}
