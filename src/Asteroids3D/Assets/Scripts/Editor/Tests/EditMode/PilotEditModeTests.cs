#if UNITY_EDITOR
using Ships.Status;
using Ships.Command;
using System;
using AI;
using AI.Context;
using AI.Jobs.Search;
using AI.Tactics;
using Movement;
using Substrate;
using NUnit.Framework;
using Ships;
using UnityEditor;
using UnityEngine;
using Ships.Registry;
using AI.Pilots;
using System.Collections.Generic;
using Combat.Targeting;
using Tests.Common;

namespace Tests.EditMode
{
    /// <summary>What a pilot decides: the harness archetypes, the roam once its target is gone, and which missile it evades and to which side.</summary>
    [Category("AI")]
    public class PilotEditModeTests
    {
        private const int JukeSeed = 7;
        private const float BorderRadius = 500f;

        private static OpponentDraw Shape() => new()
        {
            speedFraction = 0.8f,
            jukePeriod = 1f,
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
            var target = targetHost.AddComponent<Ship>();
            var brain = NewBrain(OpponentArchetype.Aggressor, target, liveTargeting: true);
            TemperOf(brain).circlesWreck = circlesWreck;
            var self = new StubStatus();
            var ctx = new AIContext(self, brainHost.AddComponent<Scout>(), null);
            ctx.Senses.LimitToSight(target);
            if (dead) targetHost.SetActive(false);
            target.Lock.Conceal();
            ctx.Update(0.1f);
            target.Lock.Reveal();
            var recalls = 0;
            void FlyTo(Vector2 pos)
            {
                self.Kinematics = new Kinematics(pos, Vector2.zero, 0f, 0f, 0f);
                var decision = brain.Decide(ctx);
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
    }
}
#endif
