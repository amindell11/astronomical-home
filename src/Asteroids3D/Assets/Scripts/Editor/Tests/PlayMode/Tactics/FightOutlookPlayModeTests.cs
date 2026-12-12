#if UNITY_EDITOR
using System.Collections;
using AI;
using AI.Navigation.MPC;
using AI.Pilots;
using AI.Tactics;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Tactics
{
    [Category("AI")]
    public class FightOutlookPlayModeTests : AIIntegrationFixture
    {
        private const int AcquireSteps = 200;
        private const float BastionRing = 19f;

        private GameObject unitsHost;
        private UnitService units;
        private Temper temper;

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("OutlookUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
            temper = ScriptableObject.CreateInstance<Temper>();
        }

        public override void TearDown()
        {
            if (units) units.Clear();
            if (unitsHost) Object.DestroyImmediate(unitsHost);
            if (temper) Object.DestroyImmediate(temper);
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator WithdrawThenJumpOut_TurnsAway_OpensPastJumpsBeyond_AndJumps()
        {
            temper.breakBehavior = BreakBehavior.WithdrawThenJumpOut;
            temper.minimumHold = 0f;
            temper.outlookSelfWeight = 0f;
            temper.outlookTargetWeight = 0f;
            temper.outlookAllyWeight = 0f;
            temper.outlookLeaderWeight = 0f;
            temper.outlookNerveBias = -0.5f;
            temper.breakBelow = -0.2f;
            temper.routBelow = -0.95f;
            temper.reengageAbove = 0.5f;
            temper.withdrawMaxSeconds = 6f;
            temper.withdrawBudgetSeconds = 30f;
            temper.maxWithdraws = 3;
            temper.escapeAuthority = 8f;
            temper.jumpsBeyond = 55f;

            var hero = SpawnHero();
            var enemy = Spawn(LoadFaction("Shoal").Minion, new Vector2(0f, 28f));
            var pilot = Brain(enemy);
            pilot.ReplaceTemper(temper);
            Assert.IsTrue(pilot.UsesOutlookTactics, "the Shoal minion flies the squad ring");
            var jumped = false;
            enemy.JumpRequested += () => jumped = true;

            var turned = false;
            var moving = 0;
            var sampled = 0;
            for (var t = 0f; t < 22f && !(jumped && Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos) > temper.jumpsBeyond); t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                if (!enemy || !pilot) break;
                var away = enemy.Kinematics.pos - hero.Kinematics.pos;
                if (away.sqrMagnitude > 1f && Vector2.Dot(enemy.Kinematics.Forward, away.normalized) > 0.15f)
                    turned = true;
                if (pilot.CurrentStance is TacticalStance.Withdraw or TacticalStance.JumpOut)
                {
                    sampled++;
                    if (enemy.Kinematics.vel.magnitude > 4f) moving++;
                }
            }

            Assert.IsTrue(turned, "the nose turns away from the target");
            Assert.That(pilot.CurrentStance, Is.EqualTo(TacticalStance.JumpOut));
            Assert.That(Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos), Is.GreaterThan(temper.jumpsBeyond));
            Assert.IsTrue(jumped, "the ship requests the jump once it is out");
            Assert.That(moving, Is.GreaterThan(sampled / 4), "the run does not stall on the way out");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator VeilMinion_AfterTheLeaderDies_FinishesAWeakHero_AndJumpsAFullOne()
        {
            var faction = LoadFaction("Veil");
            var hero = SpawnHero();
            DrainToHull(hero, 0.12f);
            var enemy = Spawn(faction.Minion, new Vector2(0f, 18f));
            var leader = Spawn(faction.Minion, new Vector2(80f, 80f));
            var flight = (AIFlight)enemy.Flight;
            flight.FollowLeader(leader, 1);
            leader.gameObject.SetActive(false);
            var pilot = Brain(enemy);
            Assert.IsTrue(pilot.UsesOutlookTactics, "the Veil minion flies the squad ring");

            for (var step = 0; flight.context?.Senses.Target != hero; step++)
            {
                Assert.Less(step, AcquireSteps, "the minion acquires the weak hero");
                Hold(hero);
                yield return new WaitForFixedUpdate();
            }

            var hot = 0;
            for (var t = 0f; t < 4f; t += Time.fixedDeltaTime)
            {
                if (!hero || !hero.gameObject.activeInHierarchy) break;
                Hold(hero);
                yield return new WaitForFixedUpdate();
                if (!hero || !hero.gameObject.activeInHierarchy) break;
                Assert.That(pilot.CurrentStance, Is.EqualTo(TacticalStance.Engage).Or.EqualTo(TacticalStance.Press));
                Assert.AreEqual(Tactic.AttackRun, pilot.CurrentTactic);
                if (pilot.CurrentTactic == Tactic.AttackRun) hot++;
            }
            Assert.That(hot, Is.GreaterThan(0));

            enemy.gameObject.SetActive(false);
            hero.gameObject.SetActive(false);
            var full = SpawnHeroAt(new Vector2(0f, 0f));
            var runner = Spawn(faction.Minion, new Vector2(0f, 22f));
            var runnerFlight = (AIFlight)runner.Flight;
            var spare = Spawn(faction.Minion, new Vector2(90f, 90f));
            runnerFlight.FollowLeader(spare, 1);
            spare.gameObject.SetActive(false);
            var running = Brain(runner);
            for (var step = 0; runnerFlight.context?.Senses.Target != full; step++)
            {
                Assert.Less(step, AcquireSteps, "the minion acquires the full hero");
                Hold(full);
                yield return new WaitForFixedUpdate();
            }
            var left = false;
            for (var t = 0f; t < 4f && !left; t += Time.fixedDeltaTime)
            {
                Hold(full);
                yield return new WaitForFixedUpdate();
                left = running.CurrentStance == TacticalStance.JumpOut;
            }
            Assert.IsTrue(left, "alone against a full hero, the minion jumps out");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator BastionLastStand_ClosesInsideTheRing_WithGunsHot()
        {
            var hero = SpawnHero();
            var enemy = Spawn(LoadFaction("Bastion").Minion, new Vector2(0f, 40f));
            DrainToHull(enemy, 0.12f);
            var pilot = Brain(enemy);
            var flight = (AIFlight)enemy.Flight;
            Assert.IsTrue(pilot.UsesOutlookTactics, "the Bastion minion flies the squad ring");
            var fired = 0;
            enemy.Weapons.Fired += _ => fired++;

            var stood = false;
            var inside = false;
            for (var t = 0f; t < 25f && !(inside && fired > 0); t += Time.fixedDeltaTime)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                if (!enemy) break;
                if (pilot.CurrentStance == TacticalStance.LastStand)
                {
                    stood = true;
                    Assert.AreEqual(Tactic.Charge, pilot.CurrentTactic);
                    Assert.AreEqual(SquadMod.LastStand.ringScale, flight.Navigator.sentence.squadMod.ringScale, 1e-4f);
                }
                if (Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos) < BastionRing)
                    inside = true;
            }

            Assert.IsTrue(stood, "pressure puts the Bastion on its last stand");
            Assert.IsTrue(inside, "the last stand closes inside the 19 u ring");
            Assert.That(fired, Is.GreaterThan(0), "guns stay hot on the way in");
        }

        private void DrainToHull(Ship ship, float hullPct)
        {
            var guard = 0;
            while (ship && ship.gameObject.activeInHierarchy && ship.HealthPct > hullPct && guard++ < 80)
            {
                var remaining = ship.HealthPct * ship.maxHealth;
                var room = remaining - ship.maxHealth * hullPct;
                if (room <= 1f) break;
                DealDamage(ship, Mathf.Min(Mathf.Max(1f, ship.maxHealth * 0.08f), room * 0.5f));
            }
            Assert.That(ship.HealthPct, Is.LessThan(0.2f), "the hull was brought down");
            Assert.That(ship.HealthPct, Is.GreaterThan(0.02f), "the ship is still alive");
        }

        private Ship SpawnHero() => SpawnHeroAt(Vector2.zero);

        private Ship SpawnHeroAt(Vector2 at) =>
            units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0, GamePlane.PlanePointToWorld(at),
                GamePlane.Rotation, null);

        private Ship Spawn(FactionRank rank, Vector2 at)
        {
            var facing = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            return units.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facing, null, rank.Loadout);
        }

        private static void Hold(Ship hero)
        {
            if (hero && hero.Body) hero.Body.linearVelocity = Vector3.zero;
        }

        private static Pilot Brain(Ship ship) => ship.Flight.GetComponent<Pilot>();

        private static Faction LoadFaction(string id)
        {
            var faction = UnityEditor.AssetDatabase.LoadAssetAtPath<Faction>($"Assets/Settings/Factions/{id}.asset");
            Assert.IsTrue(faction, id);
            return faction;
        }
    }
}
#endif
