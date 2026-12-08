#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using AI;
using Combat.Weapons.Arsenal;
using Damage;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>The Veil Kill Box rival's railgun in a held fight: from its hold range, it charges, keeps its charges and lands beams on a hero that cruises across its line of sight or sits still.</summary>
    [TestFixture]
    [Category("AI")]
    public class VeilRailgunEngagementPlayModeTests : PlayModeWorldFixture
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const float FightSeconds = 20f;
        private const float StartDistance = 29f;

        private UnitService unitService;
        private GameObject unitServiceHost;

        private struct Tally
        {
            public int starts, mpcAborts, brainAborts, sightAborts, beams, hits;

            public override string ToString() =>
                $"starts={starts} aborts(mpc={mpcAborts} brain={brainAborts} sight={sightAborts}) beams={beams} hits={hits}";
        }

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
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator CruisingHero_TakesBeams()
        {
            Tally tally = default;
            yield return Fight(new Vector2(15f, 0f), t => tally = t);
            Assert.AreEqual(0, tally.mpcAborts, $"the solver never drops a live charge: {tally}");
            Assert.That(tally.beams, Is.GreaterThanOrEqualTo(4), $"the rival keeps its charges to discharge: {tally}");
            Assert.That(tally.hits, Is.GreaterThanOrEqualTo(4), $"a steady crossing target is trackable: {tally}");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator StationaryHero_TakesBeams()
        {
            Tally tally = default;
            yield return Fight(Vector2.zero, t => tally = t);
            Assert.AreEqual(0, tally.mpcAborts, $"the solver never drops a live charge: {tally}");
            Assert.That(tally.beams, Is.GreaterThanOrEqualTo(4), $"the rival keeps its charges to discharge: {tally}");
            Assert.That(tally.hits, Is.GreaterThanOrEqualTo(4), $"a stalled target is trackable: {tally}");
        }

        private IEnumerator Fight(Vector2 heroVelocity, System.Action<Tally> report)
        {
            var veil = Deal().Select(dealt => dealt.Faction).Single(f => f.id == "veil");
            var killBox = veil.waves.Single(recipe => recipe.name == "Kill Box");
            var rank = veil.Rival.Wielding(killBox.rival.kit);

            var hero = unitService.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(Vector2.zero), GamePlane.Rotation, null);
            hero.Damage.AlwaysInvulnerable = true;
            var at = new Vector2(0f, StartDistance);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            var enemy = unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                null, rank.Loadout);

            var rail = enemy.Weapons.Primary as Railguns;
            Assert.IsTrue(rail, "the Kill Box rival mounts a railgun");
            var flight = (AIFlight)enemy.Flight;
            var brainEngage = typeof(AIFlight).GetField("engagePrimary",
                System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);

            var tally = new Tally();
            var firedThisStep = false;
            rail.OnBeamFired += (_, _) =>
            {
                tally.beams++;
                firedThisStep = true;
            };
            hero.Damage.OnBlocked += hit =>
            {
                if (hit.Kind == DamageKind.Railgun) tally.hits++;
            };

            var prevCharge = 0f;
            for (var elapsed = 0f; elapsed < FightSeconds; elapsed += Time.fixedDeltaTime)
            {
                hero.Body.linearVelocity = GamePlane.PlaneDirToWorld(heroVelocity.normalized) * heroVelocity.magnitude;
                firedThisStep = false;
                yield return new WaitForFixedUpdate();
                if (!enemy) break;

                var charge = rail.Charge.ChargePct;
                if (prevCharge <= 0f && charge > 0f) tally.starts++;
                if (prevCharge > 0f && charge <= 0f && !firedThisStep)
                {
                    if (flight.Navigator.LastResult.actuatorControlled != 0 && flight.Navigator.LastResult.engagePrimary == 0)
                        tally.mpcAborts++;
                    else if (!(bool)brainEngage.GetValue(flight))
                        tally.brainAborts++;
                    else
                        tally.sightAborts++;
                }
                prevCharge = charge;
            }

            TestContext.WriteLine($"hero velocity {heroVelocity}: {tally}");
            report(tally);
        }

        private static DealtSector[] Deal()
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            Assert.IsTrue(run, RunPath);
            return run.InOrder().ToArray();
        }
    }
}
#endif
