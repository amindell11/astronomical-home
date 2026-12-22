#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Objectives;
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
        // A brisk turn the hero can hold while the pack shoots at it.
        private const float CircleRate = 1f;
        private const float CircleSpeed = 14f;
        // Low enough that the fight rarely breaks the circle first.
        private const float CutTurn = 90f;

        private GameObject unitsHost;
        private UnitService units;
        private Temper temper;
        private readonly List<Temper> tempers = new();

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
            foreach (var copy in tempers) Object.DestroyImmediate(copy);
            tempers.Clear();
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

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ShoalWave_CutsAHeldCircleOnOneLockedCourse([Values(true, false)] bool circles)
        {
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var director = NewShoalWave(hero, out var sector);
            yield return Arrive(hero, director, sector);
            var wave = director.Spawned.ToArray();
            Assert.That(wave.Count(ship => !director.IsRival(ship.Id)), Is.EqualTo(3));
            var recoveryShots = 0;
            foreach (var ship in wave)
            {
                ship.Damage.AlwaysInvulnerable = true;
                ship.Weapons.Fired += _ => { if (ship.Flight.Posture == Posture.Spent) recoveryShots++; };
            }

            var angle = 0f;
            Ship cutter = null;
            var heading = Vector2.zero;
            var dashSeconds = 0f;
            var reverseFrom = Vector2.zero;
            var reversed = false;
            var noseOnCourse = false;
            var sawRecovery = false;
            var secondsHunted = 0f;
            for (var t = 0f; t < 16f; t += Time.fixedDeltaTime)
            {
                if (reverseFrom == Vector2.zero && dashSeconds >= 0.2f) reverseFrom = hero.Kinematics.vel;
                var turnRate = !circles ? 0f : reverseFrom == Vector2.zero ? CircleRate : -CircleRate;
                DriveHero(hero, ref angle, turnRate);
                yield return new WaitForFixedUpdate();

                var active = wave.Where(ship => ship.Flight.Posture is Posture.Committing or Posture.Spent).ToArray();
                Assert.That(active.Length, Is.LessThanOrEqualTo(1), "only one ship may cut at a time");
                if (hero.Kinematics.Speed > 8f && wave.Count(ship => ((AIFlight)ship.Flight).context.Senses.Target == hero) >= 3)
                    secondsHunted += Time.fixedDeltaTime;
                if (active.Length == 0)
                {
                    if (sawRecovery) break;
                    continue;
                }

                Assert.That(circles, Is.True, "straight flight draws no cut");
                var shipOnCourse = active[0];
                var flight = (AIFlight)shipOnCourse.Flight;
                var reference = flight.Navigator.CostVelocityReference;
                var velocity = new Vector2(reference.x, reference.y);
                if (!cutter)
                {
                    cutter = shipOnCourse;
                    heading = velocity.normalized;
                    Assert.That(velocity.magnitude, Is.LessThan(cutter.Dynamics.maxSpeed), "wind-up runs at a crawl");
                }
                Assert.That(shipOnCourse, Is.SameAs(cutter));
                sawRecovery |= flight.Posture == Posture.Spent;
                if (sawRecovery) continue;

                Assert.That(Vector2.Angle(heading, velocity), Is.LessThan(0.1f), "the course stays fixed after wind-up starts");
                Assert.That(flight.Navigator.costAimReference.live, Is.False, "the gunsight cannot steer the cutter");
                if (velocity.magnitude >= cutter.Dynamics.maxSpeed * 0.99f) dashSeconds += Time.fixedDeltaTime;
                if (reverseFrom == Vector2.zero) continue;
                reversed |= Vector2.SignedAngle(reverseFrom, hero.Kinematics.vel) < -10f;
                noseOnCourse = reversed && Vector2.Angle(heading, cutter.Kinematics.Forward) < 55f;
            }

            if (circles)
            {
                Assert.That(cutter, Is.Not.Null, "holding a circle draws a cut");
                Assert.That(reversed && noseOnCourse, Is.True, "the cutter keeps its course after the hero reverses");
                Assert.That(sawRecovery, Is.True, "the dash gives way to recovery");
                Assert.That(recoveryShots, Is.Zero, "the cutter never fires while recovering");
            }
            else
                Assert.That(secondsHunted, Is.GreaterThan(4f), "the wave hunted the hero in sustained straight flight");
            yield return sector.Teardown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ACutter_FinishesItsDash_ThenSearches_WhenTheHeroHides()
        {
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var director = NewShoalWave(hero, out var sector);
            yield return Arrive(hero, director, sector);
            foreach (var ship in director.Spawned) ship.Damage.AlwaysInvulnerable = true;

            var angle = 0f;
            Ship cutter = null;
            for (var t = 0f; !cutter; t += Time.fixedDeltaTime)
            {
                Assert.That(t, Is.LessThan(16f), "holding a circle draws a cut");
                DriveHero(hero, ref angle, CircleRate);
                yield return new WaitForFixedUpdate();
                cutter = director.Spawned.FirstOrDefault(ship => ship.Flight.Posture == Posture.Committing);
            }

            hero.Lock.Conceal();
            var pilot = Brain(cutter);
            var recovered = false;
            for (var t = 0f; pilot.CuttingCircle; t += Time.fixedDeltaTime)
            {
                Assert.That(t, Is.LessThan(8f), "the cut runs out");
                recovered |= cutter.Flight.Posture == Posture.Spent;
                yield return new WaitForFixedUpdate();
            }
            Assert.That(recovered, Is.True, "hiding does not call the dash off");

            for (var step = 0; step < 10; step++) yield return new WaitForFixedUpdate();
            Assert.That(pilot.Search is { Active: true, GaveUp: false }, Is.True, "it goes looking where the hero vanished");
            yield return sector.Teardown();
        }

        private IEnumerator Arrive(Ship hero, WaveDirector director, Sector sector)
        {
            var random = Random.state;
            try
            {
                Random.InitState(17);
                yield return sector.Setup();
                yield return Until(hero, () => director.Spawned.Count == 4, 5f, "the Shoal wave arrives");
            }
            finally { Random.state = random; }

            foreach (var ship in director.Spawned)
            {
                var copy = Object.Instantiate(Brain(ship).AuthoredTemper);
                tempers.Add(copy);
                copy.cutsCircles = true;
                copy.cutAfterDegrees = CutTurn;
                copy.cutWindup = 0.6f;
                copy.cutRecover = 1.5f;
                Brain(ship).ReplaceTemper(copy);
            }
        }

        private static void DriveHero(Ship hero, ref float angle, float turnRate)
        {
            var motion = hero.Kinematics;
            var dynamics = hero.Dynamics;
            var velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * CircleSpeed;
            var force = (Vector2.Perpendicular(velocity) * turnRate
                + (velocity - motion.vel) * 3.5f + motion.vel * dynamics.linearDrag) * dynamics.mass;
            var forward = Vector2.Dot(force, motion.Forward);
            hero.Movement.Drive(new FlightInput
            {
                thrust = Mathf.Clamp(forward / (forward >= 0f ? dynamics.forwardAcc : dynamics.reverseAcc), -1f, 1f),
                strafe = Mathf.Clamp(Vector2.Dot(force, -Vector2.Perpendicular(motion.Forward)) / dynamics.maxStrafeAcc, -1f, 1f),
                fullLateralThrust = true,
            });
            angle += turnRate * Time.fixedDeltaTime;
        }

        private WaveDirector NewShoalWave(Ship hero, out Sector sector)
        {
            var host = new GameObject("Circle Cut Sector");
            host.transform.SetParent(unitsHost.transform, false);
            sector = host.AddComponent<Sector>();
            var director = host.AddComponent<WaveDirector>();
            var objectives = host.AddComponent<ObjectiveService>();
            var faction = LoadFaction("Shoal");
            var sectorFaction = host.AddComponent<SectorFaction>();
            sectorFaction.Bind(faction);
            director.Configure(new[] { new SectorPhase
            {
                seconds = 100f, waveEvery = 100f, sendsWaves = true, fewestMinions = 3, mostMinions = 3,
            } }, spawnRadius: 30f, faction: sectorFaction);
            sector.SetManifest(null, new SectorSpawner[] { director }, new SectorModule[] { sectorFaction });
            sector.Initialize(units, objectives, false, default, hero, TestAssets.ScratchDealt(faction, sector));
            return director;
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
