#if UNITY_EDITOR
using System;
using System.Collections;
using System.Linq;
using AI.Scanning;
using Combat.Targeting;
using Combat.Weapons.Arsenal;
using Damage;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>
    /// Veil's railgun rival in a held fight from its hold range: it lands beams on a hero that cruises across its
    /// line of sight or sits still, holds its charge while a rock blocks the line, and peeks around a rock that
    /// stays to land one.
    /// </summary>
    [TestFixture]
    [Category("AI")]
    public class VeilRailgunEngagementPlayModeTests : PlayModeWorldFixture
    {
        private const float FightSeconds = 20f;
        private const float StartDistance = 29f;
        private const int HitsToKeepUp = 4;

        private UnitService unitService;
        private GameObject unitServiceHost;
        private GameObject rock;
        private Ship hero;
        private Railguns rail;
        private bool firedThisStep;
        private int hits;
        private int blockedSteps;
        private int blockedStarts;
        private int blockedBeams;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            unitServiceHost = new GameObject("UnitService");
            unitService = unitServiceHost.AddComponent<UnitService>();
            ShipServices.Compose(unitService, unitServiceHost.transform, presentationEnabled: false);
        }

        [TearDown]
        public override void TearDown()
        {
            if (unitService) unitService.Clear();
            if (unitServiceHost) Object.DestroyImmediate(unitServiceHost);
            if (rock)
            {
                Object.DestroyImmediate(rock);
                Physics.SyncTransforms();
            }
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator HeroInTheOpen_TakesBeams([Values(0f, 15f)] float cruise)
        {
            SpawnFight();
            yield return Fight(FightSeconds, () => hits >= HitsToKeepUp, cruise);
            Assert.That(hits, Is.GreaterThanOrEqualTo(HitsToKeepUp), $"beams that landed in {FightSeconds} s");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RockInTheLine_StartsNoCharge_UntilTheLineClears()
        {
            PlaceRock();
            SpawnFight();
            yield return Fight(FightSeconds * 0.5f, () => false);
            Assert.That(blockedSteps, Is.GreaterThan(0), "test premise: the rock blocks the line");
            Assert.AreEqual(0, blockedStarts, "no charge starts into the rock");

            Object.DestroyImmediate(rock);
            Physics.SyncTransforms();
            hits = 0;
            yield return Fight(FightSeconds * 0.5f, () => hits > 0);
            Assert.That(hits, Is.GreaterThan(0), "with the line clear, a beam lands");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RockThatStays_PeeksPastItsEdge_ToLandABeam()
        {
            PlaceRock();
            SpawnFight();
            yield return Fight(FightSeconds * 0.5f, () => hits > 0);
            Assert.That(blockedSteps, Is.GreaterThan(0), "test premise: the rock blocks the line");
            Assert.AreEqual(0, blockedStarts, "no charge starts into the rock");
            Assert.AreEqual(0, blockedBeams, "no beam fires into the rock");
            Assert.That(hits, Is.GreaterThan(0), "the first cloak's peek past the rock's edge lands a beam");
        }

        private void PlaceRock()
        {
            rock = new GameObject("Rock") { layer = LayerIds.Asteroid };
            rock.transform.position = GamePlane.PlanePointToWorld(new Vector2(0f, StartDistance * 0.5f));
            rock.transform.localScale = Vector3.one * 10f;
            rock.AddComponent<SphereCollider>();
            Physics.SyncTransforms();
        }

        private void SpawnFight()
        {
            var veil = TestAssets.RunSector("veil").Faction;
            var rank = veil.Rival.Wielding(veil.waves.First(recipe => recipe.rival.kit as Railguns).rival.kit);

            hero = unitService.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(Vector2.zero), GamePlane.Rotation, null);
            hero.Damage.AlwaysInvulnerable = true;
            var at = new Vector2(0f, StartDistance);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            var scanned = rock ? new PlacedRock { Collider = rock.GetComponent<SphereCollider>() } : null;
            var enemy = unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                scanned, rank.Loadout);

            rail = enemy.Weapons.Primary as Railguns;
            Assert.IsTrue(rail, "test premise: the rival mounts a railgun");
            hits = blockedSteps = blockedStarts = blockedBeams = 0;
            rail.OnBeamFired += (_, _) => firedThisStep = true;
            hero.Damage.OnBlocked += hit =>
            {
                if (hit.Kind == DamageKind.Railgun) hits++;
            };
        }

        private IEnumerator Fight(float seconds, Func<bool> settled, float cruise = 0f)
        {
            for (var elapsed = 0f; elapsed < seconds && !settled(); elapsed += Time.fixedDeltaTime)
            {
                hero.Body.linearVelocity = GamePlane.Right * cruise;
                firedThisStep = false;
                var charged = rail.Charge.ChargePct > 0f;
                var blocked = rock && !TargetingMath.IsLineClear(rail.FireOrigin, hero.transform.position);
                yield return new WaitForFixedUpdate();
                if (!blocked) continue;
                blockedSteps++;
                if (!charged && rail.Charge.ChargePct > 0f) blockedStarts++;
                if (firedThisStep) blockedBeams++;
            }
        }

        private sealed class PlacedRock : IObstacleField
        {
            public SphereCollider Collider;

            public int QueryObstacles(Vector2 centerPlane, float halfExtent, DetectedObstacle[] buffer)
            {
                if (!Collider) return 0;
                var plane = GamePlane.WorldPointToPlane(Collider.transform.position);
                if (Mathf.Abs(plane.x - centerPlane.x) > halfExtent || Mathf.Abs(plane.y - centerPlane.y) > halfExtent)
                    return 0;
                buffer[0] = new DetectedObstacle(Collider.transform.position, Radius, Collider);
                return 1;
            }

            public bool AnyObstacleWithin(Vector2 centerPlane, float radius) =>
                Collider && Vector2.Distance(GamePlane.WorldPointToPlane(Collider.transform.position), centerPlane) <= radius + Radius;

            private float Radius => Collider.radius * Collider.transform.lossyScale.x;
        }
    }
}
#endif
