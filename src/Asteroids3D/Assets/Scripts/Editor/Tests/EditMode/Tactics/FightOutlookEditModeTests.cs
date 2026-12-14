#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Reflection;
using AI;
using AI.Context;
using AI.Navigation.MPC;
using AI.Pilots;
using Combat.Weapons.Arsenal;
using AI.Strategy;
using AI.Tactics;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Registry;
using Ships.Status;
using Substrate;
using Unity.Collections;
using Unity.Mathematics;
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
        private const string BastionMinionTemperPath = "Assets/Settings/AI/Tactics/Factions/BastionMinionTemper.asset";
        private const string BastionBulwarkTemperPath = "Assets/Settings/AI/Tactics/Factions/BastionBulwarkTemper.asset";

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
        public void Evaluate_ReadsShieldedVitals_Allies_LeaderShock_AndCriticalHull()
        {
            var temper = NewTemper();
            temper.outlookSelfWeight = 1f;
            temper.outlookTargetWeight = 1f;
            temper.outlookAllyWeight = 1f;
            temper.outlookLeaderWeight = 1f;
            temper.outlookNerveBias = 0f;
            temper.leaderShockDecaySeconds = 10f;
            temper.criticalHullPct = 25f;

            var shielded = FightOutlook.Evaluate(Fight(hull: 0f, shield: 1f, selfShield: true), temper);
            var bare = FightOutlook.Evaluate(Fight(hull: 0f, shield: 1f, selfShield: false), temper);
            Assert.That(shielded.selfTerm, Is.EqualTo(0f).Within(1e-4f), "a full shield and an empty hull average to even");
            Assert.That(bare.selfTerm, Is.EqualTo(-1f).Within(1e-4f), "an unshielded ship ignores the shield gauge");

            var alone = FightOutlook.Evaluate(Fight(allies: 0), temper);
            var pair = FightOutlook.Evaluate(Fight(allies: 2), temper);
            Assert.That(alone.allyTerm, Is.EqualTo(-0.35f).Within(1e-4f));
            Assert.That(pair.allyTerm, Is.EqualTo(0.6f).Within(1e-4f));

            var alive = FightOutlook.Evaluate(Fight(leader: LeaderState.Alive), temper);
            var lost = FightOutlook.Evaluate(Fight(leader: LeaderState.Lost, sinceLost: 0f), temper);
            var faded = FightOutlook.Evaluate(Fight(leader: LeaderState.Lost, sinceLost: 10f), temper);
            Assert.That(alive.leaderTerm, Is.EqualTo(0.25f).Within(1e-4f));
            Assert.That(lost.leaderTerm, Is.EqualTo(-1f).Within(1e-4f));
            Assert.That(faded.leaderTerm, Is.EqualTo(-0.4f).Within(1e-4f));

            var critical = FightOutlook.Evaluate(Fight(hull: 0.2f, targetHull: 1f), temper);
            var finishing = FightOutlook.Evaluate(Fight(hull: 0.2f, targetHull: 0.1f), temper);
            Assert.IsTrue(critical.criticalHull, "a low hull against a live target is critical");
            Assert.IsFalse(finishing.criticalHull, "a near-dead target is not a critical-hull break");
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
            var pressing = Step(new StanceMemory { stance = TacticalStance.Engage, stanceSeconds = 2f }, temper, 0.8f, 0f);
            Assert.AreEqual(TacticalStance.Press, pressing.stance);
            var still = Step(new StanceMemory { stance = TacticalStance.Press, stanceSeconds = 2f }, temper, 0.45f, 0f);
            Assert.AreEqual(TacticalStance.Press, still.stance, "between press thresholds the press holds");
            var dropped = Step(new StanceMemory { stance = TacticalStance.Press, stanceSeconds = 2f }, temper, 0.2f, 0f);
            Assert.AreEqual(TacticalStance.Engage, dropped.stance);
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
        public void WithdrawOnly_WithNoRetreatsLeft_StillExitsPress()
        {
            var temper = NewTemper();
            temper.breakBehavior = BreakBehavior.WithdrawOnly;
            temper.commits = true;
            temper.retreats = 1;
            temper.minimumHold = 0f;
            var pressing = new StanceMemory { stance = TacticalStance.Press, withdrawsTaken = 1 };
            var stayed = Step(pressing, temper, -1f, 1f);
            Assert.AreEqual(TacticalStance.Engage, stayed.stance);
        }

        [Test]
        public void NoneAndLastStand_NeverWithdrawOrJumpOut()
        {
            var temper = NewTemper();
            temper.breakBehavior = BreakBehavior.None;
            temper.minimumHold = 0f;
            var stayed = Step(StanceMemory.Initial(0f), temper, -1f, 1f);
            Assert.AreEqual(TacticalStance.Engage, stayed.stance);

            temper.breakBehavior = BreakBehavior.LastStand;
            var stood = Step(StanceMemory.Initial(0f), temper, -1f, 0f);
            Assert.AreEqual(TacticalStance.LastStand, stood.stance);
            var still = Step(stood, temper, -1f, 2f);
            Assert.AreEqual(TacticalStance.LastStand, still.stance);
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
            foreach (var path in new[] { BastionMinionTemperPath, BastionBulwarkTemperPath })
            {
                var temper = Load(path);
                var pressed = Fight(hull: 0.1f, selfShield: false, targetHull: 1f, targetShield: 1f, targetShielded: true,
                    allies: 0, leader: LeaderState.Alive);
                var stood = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                    FightOutlook.Evaluate(in pressed, temper), temper, 0f);
                Assert.AreEqual(TacticalStance.LastStand, stood.stance, path);
                var later = StanceRules.Next(stood, FightOutlook.Evaluate(in pressed, temper), temper, 5f);
                Assert.AreEqual(TacticalStance.LastStand, later.stance, path);
            }
        }

        [Test]
        public void Elites_NeverWithdrawOrJumpOut()
        {
            foreach (var path in new[]
                     {
                         "Assets/Prefabs/Pilots/Factions/ShoalElitePilot.prefab",
                         "Assets/Prefabs/Pilots/Factions/BastionElitePilot.prefab",
                         "Assets/Prefabs/Pilots/Factions/VeilElitePilot.prefab",
                     })
            {
                var temper = TemperOf(path);
                Assert.AreEqual(BreakBehavior.None, temper.breakBehavior, path);
                var lost = Fight(hull: 0f, selfShield: false, targetHull: 1f, targetShield: 1f, targetShielded: true,
                    allies: 0, leader: LeaderState.Lost, sinceLost: 0f);
                var stayed = StanceRules.Next(StanceMemory.Initial(temper.minimumHold),
                    FightOutlook.Evaluate(in lost, temper), temper, 1f);
                Assert.That(stayed.stance, Is.Not.EqualTo(TacticalStance.Withdraw), path);
                Assert.That(stayed.stance, Is.Not.EqualTo(TacticalStance.JumpOut), path);
            }
        }

        [Test]
        public void SquadPilot_WithdrawJumpOutAndLastStand_ModulateTheSentenceThroughReflexes()
        {
            var settings = Track(ScriptableObject.CreateInstance<MpcSettings>());
            settings.wSquadRing = 1f;
            var nav = brainHost.AddComponent<Navigator>();
            nav.mpcSettings = settings;
            var brain = brainHost.AddComponent<Pilot>();
            typeof(Pilot).GetField("navigator", BindingFlags.Instance | BindingFlags.NonPublic).SetValue(brain, nav);
            var temper = NewTemper();
            temper.breakBehavior = BreakBehavior.WithdrawThenJumpOut;
            temper.minimumHold = 0f;
            temper.outlookSelfWeight = 0f;
            temper.outlookTargetWeight = 0f;
            temper.outlookAllyWeight = 0f;
            temper.outlookLeaderWeight = 0f;
            temper.outlookNerveBias = -0.4f;
            temper.breakBelow = -0.2f;
            temper.routBelow = -0.9f;
            temper.reengageAbove = 0.4f;
            temper.escapeAuthority = 5f;
            temper.jumpsBeyond = 70f;
            temper.withdrawMaxSeconds = 30f;
            temper.withdrawBudgetSeconds = 30f;
            using var serialized = new SerializedObject(brain);
            serialized.FindProperty("tactics").objectReferenceValue = temper;
            serialized.FindProperty("evadeMissiles").boolValue = true;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var target = targetHost.AddComponent<Ship>();
            PinPose(target, new Vector2(10f, 0f));
            var self = new GameObject("Self").AddComponent<Ship>();
            self.transform.SetParent(brainHost.transform);
            var status = new StubStatus { Kinematics = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f) };
            var ctx = Fighting(status, self, target);
            var shape = new OpponentDraw { speedFraction = 0.8f, desiredRange = 12f };
            brain.Configure(target, OpponentArchetype.Aggressor, in shape, 1, Vector2.zero, 500f);

            TacticalStance from = default, to = default;
            var changed = 0;
            brain.StanceChanged += (prev, next) =>
            {
                from = prev;
                to = next;
                changed++;
            };

            var withdraw = brain.Decide(ctx);
            Assert.IsTrue(withdraw.HasValue);
            Assert.AreEqual(1, changed);
            Assert.AreEqual(TacticalStance.Engage, from);
            Assert.AreEqual(TacticalStance.Withdraw, to);
            Assert.AreEqual(TacticalStance.Withdraw, brain.CurrentStance);
            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic);
            AssertSentence(withdraw.Value, SquadMod.Withdraw, gunsHot: false, planar: false, position: true);
            Assert.That(withdraw.Value.nav.sentence.pos.weight, Is.EqualTo(-5f).Within(1e-4f));
            Assert.IsFalse(withdraw.Value.jump);

            status.TrackingMissiles = new ITrackingMissile[] { new StubMissile(new Vector2(0f, -3f), new Vector2(0f, 30f)) };
            BrainDecision evading = default;
            var evaded = false;
            for (var i = 0; i < 40; i++)
            {
                var step = brain.Decide(ctx);
                if (!step.HasValue || !step.Value.nav.hasPlanarVelocity) continue;
                evading = step.Value;
                evaded = true;
                break;
            }
            Assert.IsTrue(evaded, "a closing missile bends the withdraw into a planar escape");
            AssertSentence(evading, SquadMod.Withdraw, gunsHot: false, planar: true, position: true);

            status.TrackingMissiles = Array.Empty<ITrackingMissile>();
            temper.outlookNerveBias = -1f;
            temper.routBelow = -0.5f;
            PinPose(target, new Vector2(10f, 0f));
            BrainDecision near = default;
            for (var i = 0; i < 12; i++) near = brain.Decide(ctx).Value;
            Assert.AreEqual(TacticalStance.JumpOut, brain.CurrentStance);
            AssertSentence(near, SquadMod.JumpOut, gunsHot: false, planar: false, position: true);
            Assert.IsFalse(near.jump, "inside jumps beyond the jump stays off");

            PinPose(target, new Vector2(100f, 0f));
            BrainDecision far = default;
            for (var i = 0; i < 12; i++) far = brain.Decide(ctx).Value;
            Assert.IsTrue(far.jump, "past jumps beyond the jump is requested");
            AssertSentence(far, SquadMod.JumpOut, gunsHot: false, planar: false, position: true);

            var beforeReset = changed;
            brain.ResetState();
            Assert.AreEqual(beforeReset + 1, changed, "reset emits only the transition to engage");
            temper.breakBehavior = BreakBehavior.LastStand;
            temper.outlookNerveBias = -0.5f;
            temper.routBelow = -0.9f;
            var stand = brain.Decide(ctx);
            Assert.IsTrue(stand.HasValue);
            Assert.AreEqual(TacticalStance.LastStand, brain.CurrentStance);
            Assert.AreEqual(Tactic.Charge, brain.CurrentTactic);
            AssertSentence(stand.Value, SquadMod.LastStand, gunsHot: true, planar: false, position: false);
        }

        [Test]
        public void SquadMod_InactiveKeepsAuthoredCurlFloor_WhileLastStandCanTightenIt()
        {
            var cfg = new Config { squadRingRadius = 7f, squadForwardCurl = 3f };
            var pack = default(ActuatorPack);
            var originalRing = Cost.EffectiveSquadRingRadius(in cfg, in pack);
            Assert.AreEqual(8f, Cost.CurledSquadRingRadius(in cfg, in pack, originalRing, 1f), 1e-4f);
            var lastStandRing = Cost.EffectiveSquadRingRadius(in cfg, in pack, ringScale: SquadMod.LastStand.ringScale);
            Assert.AreEqual(lastStandRing,
                Cost.CurledSquadRingRadius(in cfg, in pack, lastStandRing, 1f, SquadMod.LastStand.ringScale), 1e-4f);
        }

        [Test]
        public void SquadMod_ZerosFormation_KeepsWithdrawCover_AndDropsJumpOutCover()
        {
            var state = new State { pos = new float2(0f, 40f), vel = new float2(12f, 0f) };
            var cfg = new Config
            {
                dt = 0.1f,
                horizon = 4,
                wSquadRing = 2f,
                squadRingRadius = 20f,
                wSquadSpread = 1f,
                wSquadRibbon = 1f,
                wSquadHerd = 2f,
                squadCommitWeight = 2f,
                wSquadOrbit = 1f,
                squadOrbitSpeed = 8f,
                wSquadAlign = 1f,
            };
            var input = new CostInput
            {
                enemyPos = float2.zero,
                enemyVel = new float2(0f, 8f),
                enemyYaw = 0f,
                initialBearingRad = 0f,
            };
            var open = CostOf(state, input, cfg);
            input.sentence.squadMod = new SquadMod { active = 1, formationScale = 0f, ringScale = 1f, exposeScale = 1f };
            var muted = CostOf(state, input, cfg);
            Assert.That(open, Is.GreaterThan(0.5f));
            Assert.That(muted, Is.EqualTo(0f).Within(1e-4f));

            var pack = new ActuatorPack { primary = new ActuatorSpec { active = 1, maxRange = 80f } };
            var fullRing = Cost.EffectiveSquadRingRadius(new Config { squadRingRadius = 20f }, in pack);
            var tightRing = Cost.EffectiveSquadRingRadius(new Config { squadRingRadius = 20f }, in pack, ringScale: 0.42f);
            Assert.That(tightRing, Is.LessThan(fullRing));
            Assert.That(tightRing, Is.GreaterThanOrEqualTo(6f));

            var ahead = new State { pos = new float2(0f, 20f), vel = float2.zero };
            var exposeCfg = new Config { dt = 0.1f, wSquadExpose = 2f, squadExposeWidthRad = 0.6f };
            var exposeInput = new CostInput { enemyPos = float2.zero, enemyYaw = 0f };
            var plainExpose = CostOf(ahead, exposeInput, exposeCfg);
            exposeInput.sentence.squadMod = SquadMod.Withdraw;
            var withdrawExpose = CostOf(ahead, exposeInput, exposeCfg);
            Assert.That(plainExpose, Is.GreaterThan(0.5f));
            Assert.That(withdrawExpose, Is.GreaterThan(plainExpose));

            var rocks = new NativeArray<ObstacleData>(1, Allocator.Persistent);
            try
            {
                rocks[0] = new ObstacleData { position = new float2(0f, 30f), radius = 2f, isAsteroid = 1 };
                var coverCfg = new Config { dt = 0.1f, wSquadCover = 1f, squadCoverRim = 5.5f };
                var coverInput = new CostInput
                {
                    enemyPos = float2.zero,
                    enemyYaw = 0f,
                    coverAsteroids = rocks,
                    coverAsteroidCount = 1,
                };
                var onRock = new State { pos = new float2(0f, 12f) };
                var plainCover = CostOf(onRock, coverInput, coverCfg);
                coverInput.sentence.squadMod = SquadMod.Withdraw;
                var withdrawCover = CostOf(onRock, coverInput, coverCfg);
                coverInput.sentence.squadMod = SquadMod.JumpOut;
                var jumpCover = CostOf(onRock, coverInput, coverCfg);
                Assert.That(plainCover, Is.GreaterThan(0.5f));
                Assert.That(withdrawCover, Is.GreaterThan(plainCover), "the withdraw cover bonus stays on");
                Assert.That(jumpCover, Is.EqualTo(0f).Within(1e-4f), "a jump-out zeros cover");
            }
            finally
            {
                if (rocks.IsCreated) rocks.Dispose();
            }
        }

        private static void AssertSentence(in BrainDecision decision, SquadMod mod, bool gunsHot, bool planar,
            bool position)
        {
            var sentence = decision.nav.sentence;
            Assert.AreEqual(gunsHot, decision.engagePrimary);
            Assert.AreEqual(gunsHot, decision.engageSecondary);
            Assert.AreEqual(planar, decision.nav.hasPlanarVelocity);
            Assert.AreEqual(position, sentence.pos.armed);
            Assert.IsTrue(sentence.aim.armed);
            Assert.AreEqual(mod.active, sentence.squadMod.active);
            Assert.That(sentence.squadMod.formationScale, Is.EqualTo(mod.formationScale).Within(1e-4f));
            Assert.That(sentence.squadMod.exposeScale, Is.EqualTo(mod.exposeScale).Within(1e-4f));
            Assert.That(sentence.squadMod.coverScale, Is.EqualTo(mod.coverScale).Within(1e-4f));
            Assert.That(sentence.squadMod.coverBonus, Is.EqualTo(mod.coverBonus).Within(1e-4f));
            Assert.That(sentence.squadMod.ringScale, Is.EqualTo(mod.ringScale).Within(1e-4f));
            if (!gunsHot)
                Assert.That(sentence.aim.weight, Is.EqualTo(0f).Within(1e-4f));
            if (!gunsHot && !planar)
                Assert.AreEqual(KeystoneUse.Hold, decision.keystone);
        }

        private static float CostOf(State state, CostInput input, Config cfg)
        {
            var ctx = Cost.EvalContext.Create(state, input, cfg, 0);
            return Cost.Squad(state, in ctx, in input, in cfg, 0);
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

        private static Temper TemperOf(string pilotPath)
        {
            var pilot = AssetDatabase.LoadAssetAtPath<GameObject>(pilotPath);
            Assert.IsTrue(pilot, pilotPath);
            var brain = pilot.GetComponent<Pilot>();
            Assert.IsTrue(brain, pilotPath);
            using var serialized = new SerializedObject(brain);
            var temper = serialized.FindProperty("tactics").objectReferenceValue as Temper;
            Assert.IsTrue(temper, pilotPath);
            return temper;
        }

        private static Situation Fight(float hull = 1f, float shield = 1f, bool selfShield = false,
            float targetHull = 1f, float targetShield = 0f, bool targetShielded = false, int allies = 0,
            LeaderState leader = LeaderState.None, float sinceLost = float.PositiveInfinity) =>
            new(shield, hull, 0f, hasTarget: true, selfHasShield: selfShield, targetHullPct: targetHull,
                targetShieldPct: targetShield, targetHasShield: targetShielded, nearbyAllies: allies,
                leaderState: leader, secondsSinceLeaderLost: sinceLost);

        private static StanceMemory Step(StanceMemory memory, Temper temper, float score, float dt)
        {
            var outlook = new FightOutlook(score, 0f, 0f, 0f, 0f, false);
            return StanceRules.Next(in memory, in outlook, temper, dt);
        }

        private AIContext Fighting(StubStatus status, Ship self, Ship enemy)
        {
            var registry = new ShipRegistry();
            typeof(Ship).GetProperty(nameof(Ship.Colliders)).SetValue(self, self.GetComponentsInChildren<Collider>());
            registry.ActiveShips.Add(self);
            var id = new ShipId(self.GetInstanceID());
            status.Id = id;
            var scout = brainHost.AddComponent<Scout>();
            scout.Initialize(self.transform, id, Dynamics.Default, registry, null, null);
            var ctx = new AIContext(status, scout, null);
            var seen = typeof(Senses).GetField("cachedTarget", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(seen);
            seen.SetValue(ctx.Senses, enemy);
            return ctx;
        }

        private static void PinPose(Ship ship, Vector2 pos)
        {
            ship.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(pos), GamePlane.Rotation);
            var movement = ship.GetComponent<global::Ships.Movement.MovementController>();
            typeof(Ship).GetProperty(nameof(Ship.Movement)).SetValue(ship, movement);
            var pose = new Kinematics(pos, Vector2.zero, 0f, 0f, 0f);
            movement.Initialize(null, () => pose, null, null, new StatusEffects());
        }

        private T Track<T>(T item) where T : UnityEngine.Object
        {
            created.Add(item);
            return item;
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

        private sealed class StubMissile : ITrackingMissile
        {
            public StubMissile(Vector2 pos, Vector2 vel) => Kinematics = new Kinematics(pos, vel, 0f, 0f, 0f);
            public Kinematics Kinematics { get; }
        }
    }
}
#endif
