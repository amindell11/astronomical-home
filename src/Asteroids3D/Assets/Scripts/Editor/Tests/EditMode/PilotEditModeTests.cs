#if UNITY_EDITOR
using Ships.Status;
using System;
using System.Reflection;
using AI;
using AI.Context;
using AI.Jobs.Search;
using AI.Tactics;
using Movement;
using Substrate;
using NUnit.Framework;
using Ships;
using Ships.Command;
using UnityEditor;
using UnityEngine;
using Ships.Registry;
using AI.Pilots;
using AI.Strategy;
using System.Collections.Generic;
using Combat.Targeting;
using Tests.Common;

namespace Tests.EditMode
{
    /// <summary>What a pilot decides off the squad ring: the harness archetypes, the roam once its target is gone, the authored tactics and wounded responses, and which missile it evades and to which side.</summary>
    [Category("AI")]
    public class PilotEditModeTests
    {
        private const int JukeSeed = 7;
        private const float BorderRadius = 500f;

        private static OpponentDraw Shape() => new()
        {
            speedFraction = 0.8f,
            jukePeriod = 1f,
            orbitDirection = 1,
            desiredRange = 12f,
        };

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
            public IReadOnlyList<ITrackingMissile> TrackingMissiles { get; set; } = System.Array.Empty<ITrackingMissile>();
        }

        private sealed class StubMissile : ITrackingMissile
        {
            public StubMissile(Vector2 pos, Vector2 vel) => Kinematics = new Kinematics(pos, vel, 0f, 0f, 0f);

            public Kinematics Kinematics { get; }
        }

        private GameObject brainHost;
        private GameObject targetHost;
        private readonly List<Temper> createdTempers = new();
        private readonly List<SearchSettings> createdSearches = new();

        [SetUp]
        public void SetUp()
        {
            brainHost = new GameObject("ArchetypeHost");
            targetHost = new GameObject("ArchetypeTarget");
        }

        [TearDown]
        public void TearDown()
        {
            if (brainHost) UnityEngine.Object.DestroyImmediate(brainHost);
            if (targetHost) UnityEngine.Object.DestroyImmediate(targetHost);
            foreach (var temper in createdTempers)
                if (temper) UnityEngine.Object.DestroyImmediate(temper);
            foreach (var search in createdSearches)
                if (search) UnityEngine.Object.DestroyImmediate(search);
        }

        private Pilot NewBrain(OpponentArchetype archetype, Ship target, bool liveTargeting = false,
            GameObject host = null)
        {
            var brain = (host ? host : brainHost).AddComponent<Pilot>();
            if (liveTargeting)
            {
                var temper = ScriptableObject.CreateInstance<Temper>();
                createdTempers.Add(temper);
                var search = ScriptableObject.CreateInstance<SearchSettings>();
                createdSearches.Add(search);
                var serialized = new SerializedObject(brain);
                serialized.FindProperty("tactics").objectReferenceValue = temper;
                serialized.FindProperty("searchSettings").objectReferenceValue = search;
                serialized.FindProperty("liveTargeting").boolValue = true;
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }
            var shape = Shape();
            brain.Configure(target, archetype, in shape, JukeSeed, Vector2.zero, BorderRadius);
            return brain;
        }

        private Pilot BrainWithMargin(Ship target, float attackRunMargin)
        {
            var brain = NewBrain(OpponentArchetype.Aggressor, target);
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.attackRunMargin = attackRunMargin;
            createdTempers.Add(temper);
            var serialized = new SerializedObject(brain);
            serialized.FindProperty("tactics").objectReferenceValue = temper;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return brain;
        }

        private static Temper TemperOf(Pilot brain) =>
            (Temper)new SerializedObject(brain).FindProperty("tactics").objectReferenceValue;

        private AIContext Ctx(Kinematics self, float? holdRange = null) =>
            new(new StubStatus { Kinematics = self }, brainHost.AddComponent<AI.Scout>(), holdRange);

        [TestCase(18f, -1)]
        [TestCase(null, 1)]
        public void Decide_Aggressor_HoldsTheWeaponsDeclaredRange_ElseItsOwn(float? weaponRange, int closes)
        {
            var target = targetHost.AddComponent<Ship>();
            var brain = NewBrain(OpponentArchetype.Aggressor, target);
            var self = new Kinematics(new Vector2(15f, 0f), Vector2.zero, 0f, 0f, 0f);

            var decision = brain.Decide(Ctx(self, weaponRange));

            Assert.IsTrue(decision.HasValue);
            var toward = target.Kinematics.pos - self.pos;
            Assert.Greater(closes * Vector2.Dot(decision.Value.nav.planarVelocity, toward), 0f,
                "15 units out it backs off to an 18 unit weapon's range, and closes to its own 12");
            Assert.IsTrue(decision.Value.engagePrimary);
            Assert.IsTrue(decision.Value.nav.sentence.aim.armed, "it fights with its nose on the target");
        }

        [Test]
        public void Decide_Dummy_HoldsZeroVelocityWithoutATarget()
        {
            var brain = NewBrain(OpponentArchetype.Dummy, target: null);

            var decision = brain.Decide(Ctx(default));

            Assert.IsTrue(decision.HasValue, "the Dummy needs no target");
            Assert.IsTrue(decision.Value.nav.hasPlanarVelocity);
            Assert.AreEqual(Vector2.zero, decision.Value.nav.planarVelocity);
            Assert.IsFalse(decision.Value.nav.TryGetAnchorId(out _), "the Dummy never packs against a target");
            Assert.IsFalse(decision.Value.engagePrimary);
        }

        // The test context never acquires an enemy, so Decide drops the Configured target.
        [Test]
        public void Decide_LiveTargeting_TargetGone_RoamVelocityIgnoresTheNose()
        {
            var brain = NewBrain(OpponentArchetype.Aggressor, targetHost.AddComponent<Ship>(), liveTargeting: true);
            targetHost.SetActive(false);
            var pos = new Vector2(3f, -4f);

            var noseUp = brain.Decide(Ctx(new Kinematics(pos, Vector2.zero, 0f, 0f, 0f)));
            var noseTurned = brain.Decide(Ctx(new Kinematics(pos, Vector2.zero, 135f, 0f, 0f)));

            Assert.IsTrue(noseUp.HasValue && noseTurned.HasValue, "a pilot whose target is gone keeps flying");
            Assert.AreEqual(noseUp.Value.nav.planarVelocity, noseTurned.Value.nav.planarVelocity,
                "a roam velocity that follows the nose turns with it and spirals");
            Assert.AreEqual(Shape().speedFraction * Dynamics.Default.maxSpeed,
                noseTurned.Value.nav.planarVelocity.magnitude, 1e-4f, "inside the border it roams at patrol speed");
            Assert.IsFalse(noseTurned.Value.nav.TryGetAnchorId(out _));
            Assert.IsFalse(noseTurned.Value.engagePrimary);
            Assert.IsFalse(noseTurned.Value.engageSecondary);
        }

        [TestCase(false, false)]
        [TestCase(true, true)]
        [TestCase(true, false)]
        public void Roam_CirclesALostTargetOrAWreck_ThenWanders_AndRecallsOnlyTheLivingOnce(bool dead, bool circlesWreck)
        {
            var brain = NewBrain(OpponentArchetype.Aggressor, targetHost.AddComponent<Ship>(), liveTargeting: true);
            TemperOf(brain).circlesWreck = circlesWreck;
            if (dead) targetHost.SetActive(false);
            var recalls = 0;
            void FlyTo(Vector2 pos)
            {
                var decision = brain.Decide(Ctx(new Kinematics(pos, Vector2.zero, 0f, 0f, 0f)));
                Assert.IsTrue(decision.HasValue, "a pilot whose target is gone keeps flying");
                if (decision.Value.recall) recalls++;
            }

            FlyTo(new Vector2(3f, -4f));
            Assert.AreEqual(!dead || circlesWreck, brain.RoamCircling,
                "a lost target is always circled, a wreck only when the temper says so");

            var circled = 0f;
            var legs = 0;
            while (brain.RoamCircling)
            {
                Assert.Less(++legs, 50, "it circles for ever");
                var from = brain.RoamWaypoint;
                FlyTo(from);
                if (brain.RoamCircling)
                    circled += Vector2.Angle(from - brain.RoamCenter, brain.RoamWaypoint - brain.RoamCenter);
            }
            if (!dead || circlesWreck)
                Assert.That(circled, Is.GreaterThan(360f), "it looks all the way round before it gives up");
            Assert.AreEqual(dead ? 0 : 1, recalls);

            for (var i = 0; i < 10; i++)
            {
                Assert.That(brain.RoamWaypoint.magnitude, Is.LessThan(BorderRadius), "it wanders inside its border");
                FlyTo(brain.RoamWaypoint);
                Assert.IsFalse(brain.RoamCircling, "once wandering it never circles again");
            }
            Assert.AreEqual(dead ? 0 : 1, recalls, "it asks for a lost target back once, and never for a dead one");
        }

        [Test]
        public void Roam_TwoPilots_PickDifferentWaypoints()
        {
            var otherHost = new GameObject("ArchetypeOtherHost");
            try
            {
                var target = targetHost.AddComponent<Ship>();
                var first = NewBrain(OpponentArchetype.Aggressor, target, liveTargeting: true);
                var second = NewBrain(OpponentArchetype.Aggressor, target, liveTargeting: true, otherHost);
                targetHost.SetActive(false);
                var self = new Kinematics(new Vector2(3f, -4f), Vector2.zero, 0f, 0f, 0f);

                first.Decide(Ctx(self));
                second.Decide(Ctx(self));

                Assert.AreNotEqual(first.RoamWaypoint, second.RoamWaypoint,
                    "pilots sharing an authored seed must not bunch onto the same points");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(otherHost);
            }
        }

        [Test]
        public void Decide_LiveTargeting_TargetConcealed_ReturnsNoDecision()
        {
            var target = targetHost.AddComponent<Ship>();
            var brain = NewBrain(OpponentArchetype.Aggressor, target, liveTargeting: true);
            target.Lock.Conceal();

            Assert.IsNull(brain.Decide(Ctx(default)),
                "a concealed target the flight never bound leaves the pilot no decision");
        }

        [Test]
        public void Decide_TacticsOff_PicksNoTactic()
        {
            var brain = NewBrain(OpponentArchetype.Aggressor, targetHost.AddComponent<Ship>());

            Assert.IsTrue(brain.Decide(Ctx(default)).HasValue);
            Assert.IsNull(brain.CurrentTactic, "without tactics settings the brain flies its archetype alone");
        }

        [Test]
        public void Decide_TacticsOn_FliesTheAttackRunInsteadOfTheArchetypesLaw()
        {
            var target = targetHost.AddComponent<Ship>();
            var brain = NewBrain(OpponentArchetype.Aggressor, target);
            var tactics = ScriptableObject.CreateInstance<Temper>();
            try
            {
                var serialized = new SerializedObject(brain);
                serialized.FindProperty("tactics").objectReferenceValue = tactics;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                var self = new Kinematics(new Vector2(3f, -4f), new Vector2(1f, 2f), 0f, 0f, 0f);
                var shape = Shape();

                var decision = brain.Decide(Ctx(self));

                Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic, "a full shield with nothing in the way presses");
                Assert.IsTrue(decision.HasValue);
                Assert.AreEqual(ArchetypeLaws.HoldRangeVelocity(in self, target.Kinematics, shape.desiredRange,
                    shape.speedFraction * Dynamics.Default.maxSpeed), decision.Value.nav.planarVelocity,
                    "the attack run flies the Aggressor's hold-range law");
                Assert.IsTrue(decision.Value.engagePrimary, "the attack run fires");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(tactics);
            }
        }

        [Test]
        public void AttackRun_Margin_BacksOffBetweenTheHoldRangeAndTheMargin()
        {
            const float holdRange = 10f;
            const float margin = 8f;
            var target = targetHost.AddComponent<Ship>();
            var atHold = BrainWithMargin(target, 0f);
            var further = BrainWithMargin(target, margin);
            var between = holdRange + margin * 0.5f;
            var self = new Kinematics(new Vector2(between, 0f), Vector2.zero, 0f, 0f, 0f);

            var closing = atHold.Decide(Ctx(self, holdRange));
            var backing = further.Decide(Ctx(self, holdRange));

            Assert.IsTrue(closing.HasValue && backing.HasValue);
            var toward = (target.Kinematics.pos - self.pos).normalized;
            Assert.Greater(Vector2.Dot(closing.Value.nav.planarVelocity, toward), 0f,
                "no margin, outside the hold range, closes");
            Assert.Less(Vector2.Dot(backing.Value.nav.planarVelocity, toward), 0f,
                "between the hold range and the margin, backs off");
            var speed = Shape().speedFraction * Dynamics.Default.maxSpeed;
            Assert.AreEqual(ArchetypeLaws.HoldRangeVelocity(in self, target.Kinematics, holdRange, speed),
                closing.Value.nav.planarVelocity);
            Assert.AreEqual(ArchetypeLaws.HoldRangeVelocity(in self, target.Kinematics, holdRange + margin, speed),
                backing.Value.nav.planarVelocity);
        }

        private (Pilot brain, StubStatus status, AIContext ctx) WoundedPilot(Temper temper)
        {
            temper.minimumHold = 0f;
            temper.woundedBelow = 25f;
            temper.shieldBack = 80f;
            temper.woundedEnds = WoundedEnds.WhenShieldIsBack;
            temper.hitWithin = 2f;
            createdTempers.Add(temper);
            var brain = NewBrain(OpponentArchetype.Aggressor, targetHost.AddComponent<Ship>());
            var serialized = new SerializedObject(brain);
            serialized.FindProperty("tactics").objectReferenceValue = temper;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var status = new StubStatus();
            var ctx = new AIContext(status, brainHost.AddComponent<Scout>(), null);
            return (brain, status, ctx);
        }

        private static void Fly(Pilot brain, AIContext ctx)
        {
            for (var i = 0; i < 10; i++) brain.Decide(ctx);
        }

        private static void Hurt(StubStatus status, AIContext ctx)
        {
            status.ShieldPct = 0.1f;
            ctx.Update(0.02f);
        }

        private static void Heal(StubStatus status, AIContext ctx)
        {
            status.ShieldPct = 1f;
            ctx.Update(0.02f);
        }

        [Test]
        public void OneWoundedStretch_CountsOneRetreat()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = WoundedResponse.BreakOff;
            temper.commits = true;
            temper.retreats = 2;
            var (brain, status, ctx) = WoundedPilot(temper);

            Hurt(status, ctx);
            for (var i = 0; i < 4; i++) Fly(brain, ctx);
            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic, "still the one stretch");

            Heal(status, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic, "the shield is back");

            Hurt(status, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic,
                "a second stretch is still allowed, so the first counted once");
        }

        [Test]
        public void RetreatsSpent_Commits_StaysOnItsHomeAtALowShieldJustHit()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = WoundedResponse.BreakOff;
            temper.home = Tactic.StandOff;
            temper.commits = true;
            temper.retreats = 1;
            var (brain, status, ctx) = WoundedPilot(temper);

            Hurt(status, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic);

            Heal(status, ctx);
            Fly(brain, ctx);
            Hurt(status, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.StandOff, brain.CurrentTactic, "the retreat is spent and the temper commits");
        }

        [Test]
        public void ResetState_ClearsTheRetreatCount()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = WoundedResponse.BreakOff;
            temper.commits = true;
            temper.retreats = 1;
            var (brain, status, ctx) = WoundedPilot(temper);

            Hurt(status, ctx);
            Fly(brain, ctx);
            Heal(status, ctx);
            Fly(brain, ctx);
            Hurt(status, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic, "spent");

            brain.ResetState();
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic, "a reset spends none of the new life");
        }

        [Test]
        public void Retreat_IsSpentWhenTheFallBackFlies()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = WoundedResponse.FallBack;
            temper.woundedSeconds = 0.4f;
            temper.commits = true;
            temper.retreats = 1;
            var (brain, status, ctx) = WoundedPilot(temper);
            temper.minimumHold = 1f;
            temper.woundedEnds = WoundedEnds.AfterSeconds;

            Fly(brain, ctx);
            Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic);

            Hurt(status, ctx);
            Fly(brain, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic, "the hold still has the attack run");

            const int ticksPerFly = 10;
            var heldTicks = 2 * ticksPerFly;
            var flies = 0;
            while (heldTicks * Time.fixedDeltaTime < temper.minimumHold)
            {
                Fly(brain, ctx);
                heldTicks += ticksPerFly;
                Assert.Less(++flies, 30, "the hold never released the attack run");
            }

            Assert.AreEqual(Tactic.FallBack, brain.CurrentTactic, "the fall back flies once the hold ends");

            var flownTicks = 0;
            flies = 0;
            while (flownTicks * Time.fixedDeltaTime < temper.minimumHold
                || flownTicks * Time.fixedDeltaTime < temper.woundedSeconds)
            {
                Fly(brain, ctx);
                flownTicks += ticksPerFly;
                Assert.Less(++flies, 30, "the fall back never ended");
            }

            Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic,
                "its own hold and its wounded seconds have run out");

            Heal(status, ctx);
            Hurt(status, ctx);
            Fly(brain, ctx);
            Assert.AreEqual(Tactic.AttackRun, brain.CurrentTactic, "the one retreat is spent");
        }

        [Test]
        public void JumpOut_SetsJumpBeyondJumpsBeyond_AndABreakOffShipNeverDoes()
        {
            Assert.IsFalse(FlyWounded(WoundedResponse.JumpOut, 69f).jump);
            Assert.IsTrue(FlyWounded(WoundedResponse.JumpOut, 71f).jump);
            Assert.IsFalse(FlyWounded(WoundedResponse.BreakOff, 200f).jump);
        }

        private BrainDecision FlyWounded(WoundedResponse response, float distance)
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = response;
            temper.jumpsBeyond = 70f;
            var (brain, status, ctx) = WoundedPilot(temper);
            status.Kinematics = new Kinematics(new Vector2(distance, 0f), Vector2.zero, 0f, 0f, 0f);
            Hurt(status, ctx);
            var decision = brain.Decide(ctx);
            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic);
            Assert.IsTrue(decision.HasValue);
            return decision.Value;
        }

        [TestCase(0f, 3f, 180f, 1f, TestName = "EscapeSide_Moving_BreaksToTheVelocitySideOverTheNose")]
        [TestCase(0f, 0f, 0f, 1f, TestName = "EscapeSide_AtRest_BreaksToTheNoseSide")]
        [TestCase(0f, 0f, 180f, -1f, TestName = "EscapeSide_AtRestNoseReversed_BreaksToTheOtherSide")]
        public void EscapeHeading_IsSquareToTheApproachOnTheChosenSide(float velX, float velY, float yaw,
            float expectedY)
        {
            var self = new Kinematics(Vector2.zero, new Vector2(velX, velY), yaw, 0f, 0f);
            var missilePos = new Vector2(10f, 0f);

            var side = ArchetypeLaws.EscapeSide(in self, missilePos);
            var heading = ArchetypeLaws.EscapeHeading(self.pos, missilePos, side);

            Assert.AreEqual(0f, heading.x, 1e-5f, "square to the missile's approach");
            Assert.AreEqual(expectedY, heading.y, 1e-5f);
        }

        [Test]
        public void MostUrgentTracker_PopulatedList_AllocatesNothingAfterWarmup()
        {
            var self = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            var fastFar = new StubMissile(new Vector2(0f, -20f), new Vector2(0f, 40f));
            var slowNear = new StubMissile(new Vector2(6f, 0f), Vector2.zero);
            var cruising = new StubMissile(new Vector2(-30f, 0f), new Vector2(15f, 0f));
            IReadOnlyList<ITrackingMissile> trackers = new List<ITrackingMissile> { fastFar, slowNear, cruising };

            ITrackingMissile picked = null;
            var timeToImpact = 0f;
            Action measure = () =>
            {
                picked = ArchetypeLaws.MostUrgentTracker(in self, trackers, 15f, out timeToImpact);
            };
            measure();
            Assert.AreSame(slowNear, picked);
            Assert.AreEqual(0.4f, timeToImpact, 1e-5f);

            Assert.AreEqual(0, AllocationProbe.LowestBatchCount(measure));
            Assert.AreSame(slowNear, picked, "a parked missile 6 u away closes at the speed floor: 0.4 s beats 0.5 s and 2 s");
            Assert.AreEqual(0.4f, timeToImpact, 1e-5f);
        }

        [Test]
        public void LeaderLost_FliesTheWoundedResponse_AtFullHull()
        {
            FlyLostLeader(WoundedResponse.LastStand, Tactic.Charge, engages: true);
            FlyLostLeader(WoundedResponse.JumpOut, Tactic.BreakOff, engages: false);
            FlyLostLeader(WoundedResponse.Never, Tactic.AttackRun, engages: true);
        }

        [TestCase(10f, false)]
        [TestCase(80f, true)]
        public void LeaderLost_ARegroupingTemperFleesColdAndJumpsOnlyPastItsDistance(float range, bool jumps)
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = WoundedResponse.Never;
            temper.regroupsWithoutLeader = true;
            temper.jumpsBeyond = 70f;
            var (brain, status, ctx) = WoundedPilot(temper);
            var ships = targetHost.GetComponents<Ship>();
            PinPose(ships[ships.Length - 1], Vector2.zero);
            status.Kinematics = new Kinematics(new Vector2(range, 0f), Vector2.zero, 0f, 0f, 0f);
            var leader = new GameObject("Leader").AddComponent<Ship>();
            leader.transform.SetParent(brainHost.transform);
            ctx.FollowLeader(leader, 1);
            leader.gameObject.SetActive(false);

            var decision = brain.Decide(ctx);

            Assert.AreEqual(Tactic.BreakOff, brain.CurrentTactic);
            Assert.IsTrue(decision.HasValue);
            Assert.IsFalse(decision.Value.engagePrimary, "a regrouping minion holds its fire");
            Assert.AreEqual(jumps, decision.Value.jump);
        }

        [Test]
        public void Ambush_BoostsWhileTheKitIsReady_AndHoldsFireWhileConcealed()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.ambushes = true;
            temper.ambushAhead = 15f;
            temper.minimumHold = 0f;
            createdTempers.Add(temper);
            var target = targetHost.AddComponent<Ship>();
            PinPose(target, new Vector2(20f, 0f));

            var ready = DecideFight(temper, target, concealed: false, kitReady: true);
            Assert.AreEqual(Tactic.Ambush, ready.brain.CurrentTactic);
            Assert.AreEqual(KeystoneUse.Press, ready.decision.keystone, "a ready kit is fired to start the ambush");
            Assert.IsFalse(ready.decision.engagePrimary, "guns stay cold while the ship is not yet shown");
            Assert.IsFalse(ready.decision.engageSecondary);
            var them = target.Kinematics;
            var ahead = them.pos + them.Forward * temper.ambushAhead;
            var speed = Shape().speedFraction * Dynamics.Default.maxSpeed;
            Assert.AreEqual(ArchetypeRoam.SeekVelocity(Vector2.zero, ahead, speed), ready.decision.nav.planarVelocity);

            var hidden = DecideFight(temper, target, concealed: true, kitReady: false);
            Assert.AreEqual(Tactic.Ambush, hidden.brain.CurrentTactic);
            Assert.AreNotEqual(KeystoneUse.Press, hidden.decision.keystone);
            Assert.IsFalse(hidden.decision.engagePrimary, "a concealed ship holds its fire");
            Assert.IsFalse(hidden.decision.engageSecondary);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void AttackRun_OutOfGunRange_ChasesFlatOutOnlyWhenTheTemperSaysSo(bool chasesFlatOut)
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.chasesFlatOut = chasesFlatOut;
            temper.minimumHold = 0f;
            createdTempers.Add(temper);
            var target = targetHost.AddComponent<Ship>();
            PinPose(target, new Vector2(40f, 0f));

            var flown = DecideFight(temper, target, concealed: false, kitReady: false);

            Assert.AreEqual(Tactic.AttackRun, flown.brain.CurrentTactic);
            var speed = chasesFlatOut ? Dynamics.Default.maxSpeed : Shape().speedFraction * Dynamics.Default.maxSpeed;
            Assert.AreEqual(ArchetypeLaws.HoldRangeVelocity(new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f), target.Kinematics, Shape().desiredRange, speed),
                flown.decision.nav.planarVelocity);
        }

        [Test]
        public void Ambush_StrikesForItsHold_CountedFromTheMomentTheShipShows()
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.ambushes = true;
            temper.ambushHold = 4f;
            temper.minimumHold = 0f;
            createdTempers.Add(temper);
            var target = targetHost.AddComponent<Ship>();
            PinPose(target, new Vector2(20f, 0f));
            var self = new GameObject("Self").AddComponent<Ship>();
            self.transform.SetParent(brainHost.transform);
            self.Lock.Conceal();
            var status = new StubStatus
            {
                Kinematics = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f),
                BoostAvailable = false,
            };
            var ctx = Fighting(status, self, target);
            var brain = NewBrain(OpponentArchetype.Aggressor, target);
            var serialized = new SerializedObject(brain);
            serialized.FindProperty("tactics").objectReferenceValue = temper;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            var hiddenTicks = Mathf.CeilToInt(5f / Time.fixedDeltaTime / 10f) * 10;
            for (var i = 0; i < hiddenTicks; i++) brain.Decide(ctx);
            Assert.AreEqual(Tactic.Ambush, brain.CurrentTactic, "hidden longer than the hold");

            self.Lock.Reveal();
            var shown = brain.Decide(ctx);

            Assert.AreEqual(Tactic.Ambush, brain.CurrentTactic, "a long hidden run still leaves the whole strike");
            Assert.IsTrue(shown.HasValue);
            Assert.IsTrue(shown.Value.engagePrimary, "shown, the ship fires");
        }

        private void FlyLostLeader(WoundedResponse response, Tactic tactic, bool engages)
        {
            var temper = ScriptableObject.CreateInstance<Temper>();
            temper.wounded = response;
            temper.minimumHold = 0f;
            var (brain, status, ctx) = WoundedPilot(temper);
            var ships = targetHost.GetComponents<Ship>();
            PinPose(ships[ships.Length - 1], Vector2.zero);
            var leader = new GameObject("Leader").AddComponent<Ship>();
            leader.transform.SetParent(brainHost.transform);
            ctx.FollowLeader(leader, 1);
            leader.gameObject.SetActive(false);

            Assert.AreEqual(1f, status.HealthPct, "the hull is full");
            var decision = brain.Decide(ctx);

            Assert.AreEqual(tactic, brain.CurrentTactic);
            Assert.IsTrue(decision.HasValue);
            Assert.AreEqual(engages, decision.Value.engagePrimary);
        }

        private (Pilot brain, BrainDecision decision) DecideFight(Temper temper, Ship target,
            bool concealed, bool kitReady, Ship leader = null, int place = 0)
        {
            var self = new GameObject("Self").AddComponent<Ship>();
            self.transform.SetParent(brainHost.transform);
            if (concealed) self.Lock.Conceal();
            var status = new StubStatus
            {
                Kinematics = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f),
                BoostAvailable = kitReady,
            };
            var ctx = Fighting(status, self, target);
            if (leader) ctx.FollowLeader(leader, place);
            var brain = NewBrain(OpponentArchetype.Aggressor, target);
            var serialized = new SerializedObject(brain);
            serialized.FindProperty("tactics").objectReferenceValue = temper;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var decision = brain.Decide(ctx);
            Assert.IsTrue(decision.HasValue);
            return (brain, decision.Value);
        }

        private AIContext Fighting(StubStatus status, Ship self, Ship enemy)
        {
            var registry = new ShipRegistry();
            // EditMode never wakes the ship, so set the colliders and id the registry keys on.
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
            // EditMode never wakes the ship, so its movement link and pose are set by hand.
            var movement = ship.GetComponent<global::Ships.Movement.MovementController>();
            typeof(Ship).GetProperty(nameof(Ship.Movement)).SetValue(ship, movement);
            var pose = new Kinematics(pos, Vector2.zero, 0f, 0f, 0f);
            movement.Initialize(null, () => pose, null, null, new StatusEffects());
        }
    }
}
#endif
