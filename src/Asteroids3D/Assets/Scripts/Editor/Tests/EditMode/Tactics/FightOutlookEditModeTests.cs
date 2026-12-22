#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using AI;
using AI.Context;
using AI.Pilots;
using Combat.Weapons.Arsenal;
using AI.Tactics;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Registry;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;
using Combat.Targeting;

namespace Tests.EditMode.Tactics
{
    [TestFixture]
    [Category("AI")]
    public class FightOutlookEditModeTests
    {
        private const string ShoalMinionTemperPath = "Assets/Settings/AI/Tactics/Factions/ShoalMinionTemper.asset";
        private const string VeilMinionTemperPath = "Assets/Settings/AI/Tactics/Factions/VeilMinionTemper.asset";
        private const string BastionPath = "Assets/Settings/Factions/Bastion.asset";

        private GameObject brainHost;
        private GameObject targetHost;
        private readonly List<UnityEngine.Object> created = new();

        [SetUp]
        public void SetUp()
        {
            brainHost = new GameObject("OutlookBrain");
            targetHost = new GameObject("OutlookTarget");
        }

        [TearDown]
        public void TearDown()
        {
            if (brainHost) UnityEngine.Object.DestroyImmediate(brainHost);
            if (targetHost) UnityEngine.Object.DestroyImmediate(targetHost);
            foreach (var item in created)
                if (item) UnityEngine.Object.DestroyImmediate(item);
        }

        [Test]
        public void HurtAloneOrLeaderless_ReadsAWorseFight_AndACriticalHullBreaksWithoutWaiting()
        {
            var temper = NewTemper();
            temper.outlookSelfWeight = 0.3f;
            temper.outlookTargetWeight = 0.3f;
            temper.outlookAllyWeight = 0.3f;
            temper.outlookLeaderWeight = 0.3f;
            temper.outlookNerveBias = 0f;
            temper.leaderShockDecaySeconds = 10f;
            temper.criticalHullPct = 25f;
            float Score(Situation fight) => FightOutlook.Evaluate(in fight, temper).score;

            Assert.That(Score(Fight(hull: 0.5f)), Is.LessThan(Score(Fight())), "a hurt ship reads a worse fight");
            Assert.That(Score(Fight(targetHull: 0.3f)), Is.GreaterThan(Score(Fight())), "a hurt target reads a better one");
            Assert.That(Score(Fight(shield: 0f, selfShield: true)), Is.LessThan(Score(Fight(selfShield: true))),
                "a spent shield counts");
            Assert.That(Score(Fight(shield: 0f)), Is.EqualTo(Score(Fight(shield: 1f))),
                "a ship without a shield ignores the gauge");

            Assert.That(Score(Fight(allies: 1)), Is.GreaterThan(Score(Fight())), "company steadies it");
            Assert.That(Score(Fight(allies: 2)), Is.GreaterThan(Score(Fight(allies: 1))));

            var shocked = Score(Fight(leader: LeaderState.Lost, sinceLost: 0f));
            var faded = Score(Fight(leader: LeaderState.Lost, sinceLost: 10f));
            Assert.That(shocked, Is.LessThan(faded), "the shock of losing its leader fades");
            Assert.That(faded, Is.LessThan(Score(Fight(leader: LeaderState.Alive))), "but a led ship still reads better");

            temper.breakBehavior = BreakBehavior.WithdrawThenJumpOut;
            temper.breakBelow = -1f;
            temper.routBelow = -1f;
            temper.minimumHold = 2f;
            TacticalStance Fresh(Situation fight) =>
                StanceRules.Next(default, FightOutlook.Evaluate(in fight, temper), temper, 0f).stance;
            Assert.AreEqual(TacticalStance.Withdraw, Fresh(Fight(hull: 0.2f)), "a critical hull breaks at once");
            Assert.AreEqual(TacticalStance.Engage, Fresh(Fight(hull: 0.2f, targetHull: 0.1f)),
                "a ship about to win stays to finish");
            Assert.AreEqual(TacticalStance.Engage, Fresh(Fight()));
        }

        [Test]
        public void LeaderLossClock_ResetsForTheNextLeader()
        {
            var ctx = new AIContext(new StubStatus(), brainHost.AddComponent<Scout>(), null);
            var leader = targetHost.AddComponent<Ship>();
            ctx.FollowLeader(leader, 1);
            Assert.AreEqual(LeaderState.Alive, ctx.LeaderState);
            targetHost.SetActive(false);
            ctx.Update(1f);
            ctx.Update(4f);
            Assert.AreEqual(4f, ctx.SecondsSinceLeaderLost);

            var replacement = new GameObject("ReplacementLeader").AddComponent<Ship>();
            replacement.transform.SetParent(brainHost.transform);
            ctx.FollowLeader(replacement, 1);
            Assert.AreEqual(LeaderState.Alive, ctx.LeaderState);
            Assert.AreEqual(float.PositiveInfinity, ctx.SecondsSinceLeaderLost);
            replacement.gameObject.SetActive(false);
            ctx.Update(1f);
            Assert.AreEqual(LeaderState.Lost, ctx.LeaderState);
            Assert.AreEqual(0f, ctx.SecondsSinceLeaderLost);
        }

        [Test]
        public void Stance_Holds_ThenBreaksAndReturns_AndPressesWithHysteresis()
        {
            var temper = NewTemper();
            temper.breakBehavior = BreakBehavior.WithdrawThenJumpOut;
            temper.minimumHold = 2f;
            temper.breakBelow = -0.2f;
            temper.routBelow = -0.8f;
            temper.reengageAbove = 0.2f;
            temper.pressAbove = 0.6f;
            temper.pressExitBelow = 0.3f;
            temper.withdrawMaxSeconds = 30f;
            temper.withdrawBudgetSeconds = 30f;
            temper.maxWithdraws = 4;

            var held = Step(default, temper, -0.5f, 0.5f);
            Assert.AreEqual(TacticalStance.Engage, held.stance, "a fresh engage waits out the hold");

            var broke = Step(new StanceMemory { stance = TacticalStance.Engage, stanceSeconds = 2f }, temper, -0.5f, 0f);
            Assert.AreEqual(TacticalStance.Withdraw, broke.stance);

            var between = Step(new StanceMemory { stance = TacticalStance.Withdraw, stanceSeconds = 2f }, temper, 0f, 0f);
            Assert.AreEqual(TacticalStance.Withdraw, between.stance, "between the thresholds the withdraw holds");

            var back = Step(new StanceMemory { stance = TacticalStance.Withdraw, stanceSeconds = 2f }, temper, 0.4f, 0f);
            Assert.AreEqual(TacticalStance.Engage, back.stance);

            temper.breakBehavior = BreakBehavior.None;
            var pressing = Step(new StanceMemory { stance = TacticalStance.Engage, stanceSeconds = 2f }, temper, 0.8f, 0f,
                targetShieldPct: 0f);
            Assert.AreEqual(TacticalStance.Press, pressing.stance);
            var still = Step(new StanceMemory { stance = TacticalStance.Press, stanceSeconds = 2f }, temper, 0.45f, 0f,
                targetShieldPct: 0f);
            Assert.AreEqual(TacticalStance.Press, still.stance, "between press thresholds the press holds");
            var dropped = Step(new StanceMemory { stance = TacticalStance.Press, stanceSeconds = 2f }, temper, 0.2f, 0f,
                targetShieldPct: 0f);
            Assert.AreEqual(TacticalStance.Engage, dropped.stance);
        }

        [Test]
        public void Press_WaitsForTheTargetShieldToDrop_AndEndsWhenItReturns()
        {
            var temper = NewTemper();
            temper.breakBehavior = BreakBehavior.None;
            var engaged = new StanceMemory { stance = TacticalStance.Engage, stanceSeconds = temper.minimumHold };
            var pressing = new StanceMemory { stance = TacticalStance.Press, stanceSeconds = temper.minimumHold };
            var between = (temper.pressShieldBelow + temper.pressShieldBack) / 2f;

            TacticalStance After(StanceMemory memory, float shield) =>
                Step(memory, temper, temper.pressAbove, 0f, shield).stance;

            Assert.AreEqual(TacticalStance.Engage, After(engaged, 100f), "a high score alone does not start a press");
            Assert.AreEqual(TacticalStance.Engage, After(engaged, between), "nor does a shield still partly up");
            Assert.AreEqual(TacticalStance.Press, After(engaged, 0f), "the shield is down");
            Assert.AreEqual(TacticalStance.Press, After(pressing, between), "a press holds while the shield starts back");
            Assert.AreEqual(TacticalStance.Engage, After(pressing, 100f), "the shield is back, though the score stays high");
        }

        [Test]
        public void FightOutlook_ReadsTheTargetShieldAsAPercent_DownWhenItHasNone()
        {
            var temper = NewTemper();
            float Shield(Situation fight) => FightOutlook.Evaluate(in fight, temper).targetShieldPct;

            Assert.AreEqual(50f, Shield(Fight(targetShield: 0.5f, targetShielded: true)), 0.001f);
            Assert.AreEqual(0f, Shield(Fight(targetShield: 1f, targetShielded: false)), "no shield to break");
        }

        [Test]
        public void EveryFactionRank_FreshWithAFullWave_DoesNotPressAFullHealthShieldedTarget()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Faction", new[] { "Assets/Settings/Factions" }))
            {
                var faction = AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(guid));
                Assert.IsTrue(faction, guid);
                var pack = 1;
                foreach (var recipe in faction.waves)
                    pack = Math.Max(pack, recipe.minions.Length + 1);
                var allies = pack - 1;
                foreach (var flight in new[] { faction.Rival.pilot, faction.Minion.pilot, faction.ElitePilot })
                {
                    var temper = flight.GetComponent<Pilot>().AuthoredTemper;
                    var fight = Fight(hull: 1f, shield: 1f, selfShield: true, targetHull: 1f, targetShield: 1f,
                        targetShielded: true, allies: allies, leader: LeaderState.Alive);
                    var outlook = FightOutlook.Evaluate(in fight, temper);
                    var next = StanceRules.Next(StanceMemory.Initial(temper.minimumHold), in outlook, temper, 0f);
                    Assert.That(next.stance, Is.Not.EqualTo(TacticalStance.Press),
                        $"{flight.name} presses a full-health shielded target");
                }
            }
        }

        [Test]
        public void JumpOutAndLastStand_Absorb_AndWithdrawCannotLoop()
        {
            var temper = NewTemper();
            temper.breakBehavior = BreakBehavior.WithdrawThenJumpOut;
            temper.minimumHold = 0f;
            temper.breakBelow = -0.2f;
            temper.routBelow = -0.65f;
            temper.reengageAbove = 0.4f;
            temper.withdrawMaxSeconds = 3f;
            temper.withdrawBudgetSeconds = 5f;
            temper.maxWithdraws = 1;

            var jumped = Step(new StanceMemory { stance = TacticalStance.JumpOut, stanceSeconds = 1f }, temper, 1f, 1f);
            Assert.AreEqual(TacticalStance.JumpOut, jumped.stance);
            Assert.That(jumped.stanceSeconds, Is.EqualTo(2f).Within(1e-4f));

            temper.breakBehavior = BreakBehavior.LastStand;
            var stood = Step(new StanceMemory { stance = TacticalStance.LastStand }, temper, 1f, 1f);
            Assert.AreEqual(TacticalStance.LastStand, stood.stance);
            var intoStand = Step(StanceMemory.Initial(0f), temper, -0.5f, 0f);
            Assert.AreEqual(TacticalStance.LastStand, intoStand.stance);
            Assert.AreEqual(TacticalStance.LastStand, Step(intoStand, temper, -1f, 2f).stance, "a last stand is never routed");

            temper.breakBehavior = BreakBehavior.None;
            Assert.AreEqual(TacticalStance.Engage, Step(StanceMemory.Initial(0f), temper, -1f, 1f).stance,
                "a ship that never breaks stays however bad it looks");

            temper.breakBehavior = BreakBehavior.WithdrawThenJumpOut;
            var byDwell = Step(new StanceMemory { stance = TacticalStance.Withdraw, stanceSeconds = 2.5f }, temper, -0.3f, 1f);
            Assert.AreEqual(TacticalStance.JumpOut, byDwell.stance, "one withdraw's own clock forces the jump");

            var byBudget = Step(new StanceMemory
            {
                stance = TacticalStance.Withdraw,
                cumulativeWithdrawSeconds = 4.5f,
            }, temper, -0.3f, 1f);
            Assert.AreEqual(TacticalStance.JumpOut, byBudget.stance, "the summed withdraw budget forces the jump");

            var capped = Step(new StanceMemory { stance = TacticalStance.Engage, withdrawsTaken = 1, stanceSeconds = 1f },
                temper, -0.5f, 0f);
            Assert.AreEqual(TacticalStance.JumpOut, capped.stance, "the withdraw cap skips straight to the jump");

            var routed = Step(StanceMemory.Initial(0f), temper, -0.9f, 0f);
            Assert.AreEqual(TacticalStance.JumpOut, routed.stance, "a rout skips the withdraw");
        }

        [Test]
        public void ShoalMinion_WithdrawsAfterOneColdLaser_AndStaysHealthyAfterTheLeaderDies()
        {
            var temper = Load(ShoalMinionTemperPath);
            var minion = AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/ValisMinion.prefab");
            var lasers = AssetDatabase.LoadAssetAtPath<Lasers>("Assets/Prefabs/Weapons/Lasers.prefab");
            Assert.IsTrue(minion, "Valis minion");
            Assert.IsTrue(lasers, "player lasers");
            var hull = (minion.maxHealth - lasers.Damage) / minion.maxHealth;
            var hit = Fight(hull: hull, shield: 0f, selfShield: false, targetHull: 1f, targetShield: 1f,
                targetShielded: true, allies: 2, leader: LeaderState.Alive);
            var wounded = FightOutlook.Evaluate(in hit, temper);
            var withdrew = StanceRules.Next(StanceMemory.Initial(temper.minimumHold), in wounded, temper, 0f);
            Assert.AreEqual(TacticalStance.Withdraw, withdrew.stance);

            var healthy = Fight(hull: 1f, shield: 0f, selfShield: false, targetHull: 1f, targetShield: 1f,
                targetShielded: true, allies: 2, leader: LeaderState.Lost, sinceLost: 0f);
            var calm = FightOutlook.Evaluate(in healthy, temper);
            var stayed = StanceRules.Next(StanceMemory.Initial(temper.minimumHold), in calm, temper, 0f);
            Assert.That(stayed.stance, Is.Not.EqualTo(TacticalStance.Withdraw));
            Assert.That(stayed.stance, Is.Not.EqualTo(TacticalStance.JumpOut));
        }

        [Test]
        public void VeilMinion_HoldsALowHullWhileTheLeaderLives_ThenFinishesOrRoutsAfterTheLoss()
        {
            var temper = Load(VeilMinionTemperPath);
            var low = Fight(hull: 0.2f, selfShield: false, targetHull: 1f, targetShield: 1f, targetShielded: true,
                allies: 0, leader: LeaderState.Alive);
            var holding = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                FightOutlook.Evaluate(in low, temper), temper, 0f);
            Assert.AreEqual(TacticalStance.Engage, holding.stance, "a low hull does not break a Veil while the leader lives");

            var patrol = Fight(hull: 1f, selfShield: false, targetHull: 1f, targetShield: 1f, targetShielded: true,
                allies: 0, leader: LeaderState.None);
            var patrolFights = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                FightOutlook.Evaluate(in patrol, temper), temper, 0f);
            Assert.AreEqual(TacticalStance.Engage, patrolFights.stance, "a lone Veil patrol with no leader fights instead of fleeing on sight");

            var weak = Fight(hull: 1f, selfShield: false, targetHull: 0.1f, targetShielded: false, allies: 0,
                leader: LeaderState.Lost, sinceLost: 0f);
            var finishes = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                FightOutlook.Evaluate(in weak, temper), temper, 0f);
            Assert.That(finishes.stance, Is.EqualTo(TacticalStance.Engage).Or.EqualTo(TacticalStance.Press));

            var healthyHero = Fight(hull: 1f, selfShield: false, targetHull: 1f, targetShield: 1f, targetShielded: true,
                allies: 0, leader: LeaderState.Lost, sinceLost: 0f);
            var routed = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                FightOutlook.Evaluate(in healthyHero, temper), temper, 0f);
            Assert.AreEqual(TacticalStance.JumpOut, routed.stance);
        }

        [Test]
        public void Bastion_LastStandsUnderPressure_AndNeverLeaves()
        {
            var bastion = AssetDatabase.LoadAssetAtPath<Faction>(BastionPath);
            Assert.IsTrue(bastion, BastionPath);
            foreach (var flight in new[] { bastion.Minion.pilot, bastion.Rival.pilot })
            {
                var temper = flight.GetComponent<Pilot>().AuthoredTemper;
                var pressed = Fight(hull: 0.1f, selfShield: false, targetHull: 1f, targetShield: 1f, targetShielded: true,
                    allies: 0, leader: LeaderState.Alive);
                var stood = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                    FightOutlook.Evaluate(in pressed, temper), temper, 0f);
                Assert.AreEqual(TacticalStance.LastStand, stood.stance, flight.name);
                var later = StanceRules.Next(stood, FightOutlook.Evaluate(in pressed, temper), temper, 5f);
                Assert.AreEqual(TacticalStance.LastStand, later.stance, flight.name);
            }
        }

        private Temper NewTemper()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            created.Add(temper);
            return temper;
        }

        private static Temper Load(string path)
        {
            var temper = AssetDatabase.LoadAssetAtPath<Temper>(path);
            Assert.IsTrue(temper, path);
            return temper;
        }

        private static Situation Fight(float hull = 1f, float shield = 1f, bool selfShield = false,
            float targetHull = 1f, float targetShield = 0f, bool targetShielded = false, int allies = 0,
            LeaderState leader = LeaderState.None, float sinceLost = float.PositiveInfinity) =>
            new(shield, hull, 0f, hasTarget: true, selfHasShield: selfShield, targetHullPct: targetHull,
                targetShieldPct: targetShield, targetHasShield: targetShielded, nearbyAllies: allies,
                leaderState: leader, secondsSinceLeaderLost: sinceLost);

        private static StanceMemory Step(StanceMemory memory, Temper temper, float score, float dt,
            float targetShieldPct = 100f)
        {
            var outlook = new FightOutlook(score, false, targetShieldPct);
            return StanceRules.Next(in memory, in outlook, temper, dt);
        }

        private sealed class StubStatus : IShipStatus
        {
            public Kinematics Kinematics { get; set; }
            public ShipId Id { get; set; }
            public Transform Transform => null;
            public Dynamics Dynamics => Movement.Dynamics.Default;
            public float HealthPct { get; set; } = 1f;
            public float ShieldPct { get; set; } = 1f;
            public bool BoostAvailable { get; set; } = true;
            public float BoostCooldownRemaining => 0f;
            public float BoostCooldownPct => 0f;
            public float MaxSpeed => 10f;
            public float MaxYawRate => 90f;
            public IReadOnlyList<ITrackingMissile> TrackingMissiles { get; set; } = Array.Empty<ITrackingMissile>();
        }
    }
}
#endif
