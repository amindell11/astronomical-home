#if UNITY_EDITOR
using System.Collections;
using AI;
using AI.Pilots;
using AI.Tactics;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Visuals;
using Substrate;
using Substrate.Presentation;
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
        // Long enough for several of a pilot's decisions.
        private const int JudgeSteps = 40;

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
            var jumpedAt = 0f;
            enemy.JumpRequested += () => jumpedAt = Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos);
            var fired = 0;
            enemy.Weapons.Fired += _ => fired++;

            var turned = false;
            var moving = 0;
            var sampled = 0;
            for (var t = 0f; t < 22f && jumpedAt == 0f; t += Time.fixedDeltaTime)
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
            Assert.That(jumpedAt, Is.GreaterThan(temper.jumpsBeyond - 1f), "the ship requests the jump only once it is out");
            Assert.AreEqual(0, fired, "a ship on its way out holds its fire");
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
        public IEnumerator BastionLastStand_ClosesInsideItsUsualRing_WithGunsHot()
        {
            var hero = SpawnHero();
            var enemy = Spawn(LoadFaction("Bastion").Minion, new Vector2(0f, 40f));
            DrainToHull(enemy, 0.12f);
            var pilot = Brain(enemy);
            var flight = (AIFlight)enemy.Flight;
            Assert.IsTrue(pilot.UsesOutlookTactics, "the Bastion minion flies the squad ring");
            var usualRing = flight.Navigator.mpcSettings.squadRingRadius;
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
                    stood = true;
                if (Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos) < usualRing)
                    inside = true;
            }

            Assert.IsTrue(stood, "pressure puts the Bastion on its last stand");
            Assert.IsTrue(inside, "the last stand closes inside the ring it usually keeps");
            Assert.That(fired, Is.GreaterThan(0), "guns stay hot on the way in");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator Rival_WarnsThenClosesOnAnOverheatedHero_AndReturnsWhenTheGunCools()
        {
            temper.rushesLockout = true;

            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var rival = LoadFaction("Bastion").Rival;
            var ring = rival.pilot.GetComponent<Navigator>().mpcSettings.squadRingRadius;
            var enemy = Spawn(rival, new Vector2(0f, ring));
            var flight = (AIFlight)enemy.Flight;
            Brain(enemy).ReplaceTemper(temper);
            float Range() => Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos);
            float RingScale() => flight.Navigator.sentence.squadMod.EffectiveRingScale;

            yield return Until(hero, () => flight.context.Senses.Target == hero, 4f, "the rival acquires the hero");
            yield return Fly(hero, JudgeSteps);
            var normalRange = Range();
            var normalRingScale = RingScale();

            var heat = ((Lasers)hero.Weapons.Primary).Heat;
            while (!heat.Overheated) heat.ProcessFire();

            yield return Until(hero, () => flight.Posture == Posture.Committing, 1f, "the rival warns of the rush");
            Assert.AreEqual(normalRingScale, RingScale(), "the cue comes before the rival aims for the tighter ring");
            var warnedAt = Time.fixedTime;

            yield return Until(hero, () => RingScale() < normalRingScale, temper.rushReaction + 1f, "the rush begins");
            Assert.That(Time.fixedTime - warnedAt, Is.GreaterThanOrEqualTo(temper.rushReaction - Time.fixedDeltaTime));
            yield return Until(hero, () => Range() < normalRange * 0.8f, 3f, "the rival flies inside its usual ring");
            Assert.IsTrue(heat.Overheated, "the rival closes before the gun comes back");

            yield return Until(hero, () => !heat.Overheated, 8f, "the hero's gun cools");
            yield return Until(hero, () => flight.Posture != Posture.Committing && RingScale() == normalRingScale,
                1f, "the rival drops the rush when the gun comes back");
            yield return Until(hero, () => Range() > normalRange * 0.9f, 8f, "the rival returns to its usual ring");
        }

        [UnityTest]
        public IEnumerator Rival_InterruptedWhileWarning_DoesNotWarnAgainForTheSameOverheat()
        {
            temper.rushesLockout = true;
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var enemy = Spawn(LoadFaction("Bastion").Rival, new Vector2(0f, 20f));
            var flight = (AIFlight)enemy.Flight;
            Brain(enemy).ReplaceTemper(temper);
            yield return Until(hero, () => flight.context.Senses.Target == hero, 4f, "the rival acquires the hero");

            var heat = ((Lasers)hero.Weapons.Primary).Heat;
            while (!heat.Overheated) heat.ProcessFire();
            yield return Until(hero, () => flight.Posture == Posture.Committing, 1f, "the rival warns");
            Brain(enemy).SteerTo(enemy.Kinematics.pos, 5f);
            yield return Fly(hero, 5);
            Brain(enemy).ClearSteer();
            for (var step = 0; step < JudgeSteps; step++)
            {
                yield return Fly(hero, 1);
                Assert.AreNotEqual(Posture.Committing, flight.Posture, "one overheat earns one rush");
            }
            Assert.IsTrue(heat.Overheated, "the gun is still locked");
        }

        [UnityTest]
        public IEnumerator AMinionRunningFromALostFight_KeepsRunningAndJumps_AfterItLosesSightOfItsTarget()
        {
            var rank = LoadFaction("Veil").Minion;
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var enemy = Spawn(rank, new Vector2(0f, 22f));
            var leader = Spawn(rank, new Vector2(90f, 90f));
            ((AIFlight)enemy.Flight).FollowLeader(leader, 1);
            leader.gameObject.SetActive(false);
            var pilot = Brain(enemy);
            yield return Until(hero, () => pilot.CurrentStance == TacticalStance.JumpOut, 8f,
                "leaderless against a full hero, the minion decides to leave");
            var jumpedAt = 0f;
            enemy.JumpRequested += () => jumpedAt = Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos);

            hero.Lock.Conceal();
            for (var t = 0f; jumpedAt == 0f; t += Time.fixedDeltaTime)
            {
                Assert.That(t, Is.LessThan(20f), "a minion that cannot see its target still gets away");
                Hold(hero);
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(TacticalStance.JumpOut, pilot.CurrentStance, "out of sight, it still means to leave");
            }

            Assert.That(jumpedAt, Is.GreaterThan(pilot.AuthoredTemper.jumpsBeyond - 1f),
                "it jumps once it is far enough from where it last saw its target");
        }

        [UnityTest]
        public IEnumerator ACorneredBastion_KeepsItsLastStand_WhenItsTargetHidesForAMoment()
        {
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var enemy = Spawn(LoadFaction("Bastion").Minion, new Vector2(0f, 22f));
            DrainToHull(enemy, 0.12f);
            enemy.Damage.AlwaysInvulnerable = true;
            var pilot = Brain(enemy);
            var senses = ((AIFlight)enemy.Flight).context.Senses;
            yield return Until(hero, () => pilot.CurrentStance == TacticalStance.LastStand, 8f,
                "a nearly dead Bastion makes its last stand");

            hero.Lock.Conceal();
            for (var step = 0; step < 50; step++)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
                Assert.AreEqual(TacticalStance.LastStand, pilot.CurrentStance, "losing its target does not end the stand");
            }
            Assert.IsFalse(senses.HasTarget, "it lost its target");

            hero.Lock.Reveal();
            yield return Until(hero, () => senses.Target == hero, 2f, "it takes the target back");
            Assert.AreEqual(TacticalStance.LastStand, pilot.CurrentStance);

            PresentationApplier.Apply(enemy.gameObject, true);
            yield return new WaitForSeconds(0.5f);
            var flame = enemy.VisualRig.GetComponentInChildren<EngineFlame>();
            var block = new MaterialPropertyBlock();
            flame.GetComponentInChildren<MeshRenderer>().GetPropertyBlock(block);
            Assert.That(block.GetColor("_BaseColor"), Is.Not.EqualTo(flame.Colour), "its plume shows the last stand");
        }

        [UnityTest]
        public IEnumerator AMinionJoinedByAMate_JudgesTheFightBetterThanAlone_AndSeesWhereItsMateWillFly()
        {
            var rank = LoadFaction("Shoal").Minion;
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var enemy = Spawn(rank, new Vector2(0f, 25f));
            enemy.Damage.AlwaysInvulnerable = true;
            var pilot = Brain(enemy);
            var flight = (AIFlight)enemy.Flight;
            yield return Until(hero, () => flight.context.Senses.HasTarget, 4f, "the minion takes its target");
            yield return Fly(hero, JudgeSteps);
            var alone = pilot.LastOutlook.score;

            var mate = Spawn(rank, enemy.Kinematics.pos + Vector2.right * 10f);
            mate.Damage.AlwaysInvulnerable = true;
            yield return Fly(hero, JudgeSteps);
            Assert.That(pilot.LastOutlook.score, Is.GreaterThan(alone), "company makes the fight look better");
            var plans = flight.Scout.SquadPlanScan;
            Assert.AreEqual(1, plans.mateCount);
            Assert.IsNotNull(plans.mates[0].predictedStates, "it can give way to its mate's planned path");

            mate.gameObject.SetActive(false);
            yield return Fly(hero, JudgeSteps);
            Assert.That(pilot.LastOutlook.score, Is.EqualTo(alone).Within(1e-3f), "left alone, it looks as bad as before");
        }

        private static IEnumerator Fly(Ship hero, int steps)
        {
            for (var step = 0; step < steps; step++)
            {
                Hold(hero);
                yield return new WaitForFixedUpdate();
            }
        }

        private static IEnumerator Until(Ship hero, System.Func<bool> happened, float seconds, string what)
        {
            for (var t = 0f; !happened(); t += Time.fixedDeltaTime)
            {
                Assert.That(t, Is.LessThan(seconds), what);
                Hold(hero);
                yield return new WaitForFixedUpdate();
            }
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
