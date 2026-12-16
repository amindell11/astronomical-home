using System.Collections;
using AI;
using AI.Pilots;
using AI.Strategy;
using AI.Tactics;
using Combat.Projectiles;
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
    /// <summary>What a Shoal rival decides while a live missile tracks it. Its flight is off, so it holds still with its nose square to the missile's approach and its target behind it.</summary>
    [Category("AI")]
    public class MissileEvasionPlayModeTests : PlayModeWorldFixture
    {
        private const string ShoalPath = "Assets/Settings/Factions/Shoal.asset";
        private const float MissileRange = 20f;
        private const float TargetRange = 30f;
        private const float WatchSeconds = 1f;

        private GameObject unitsHost;
        private UnitService units;
        private Temper temper;
        private Missile missile;
        private GameObject rock;

        private Ship self;
        private Ship target;
        private AIFlight flight;
        private Pilot pilot;
        private Vector2 nose;
        private int reactionStep;
        private BrainDecision calm;
        private BrainDecision evading;

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("EvasionUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
            temper = ScriptableObject.CreateInstance<Temper>();
            temper.minimumHold = 0f;
            temper.outlookSelfWeight = 0f;
            temper.outlookTargetWeight = 0f;
            temper.outlookAllyWeight = 0f;
            temper.outlookLeaderWeight = 0f;
            temper.outlookNerveBias = -0.5f;
            temper.breakBelow = -0.2f;
            temper.routBelow = -0.95f;
            temper.withdrawMaxSeconds = 30f;
            temper.withdrawBudgetSeconds = 30f;
        }

        public override void TearDown()
        {
            DestroyTestObject(missile);
            DestroyTestObject(rock);
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            if (temper) Object.DestroyImmediate(temper);
            SimplePool<Missile>.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ATrackedShip_ReactsLate_ThenRunsAcrossTheMissilesPathAndFiresItsKeystone(
            [Values] bool withdrawing)
        {
            yield return SpawnFacingAcross(withdrawing);
            Launch();
            yield return UntilEvading();

            Assert.That(reactionStep * Time.fixedDeltaTime, Is.GreaterThanOrEqualTo(Pilot.ReactionDelay),
                "it reacts no faster than a pilot could");
            var escape = evading.nav.planarVelocity;
            Assert.That(Vector2.Dot(escape, nose), Is.GreaterThan(1f), "it runs the way its nose points");
            Assert.That(Vector2.Angle(escape, nose), Is.LessThan(30f), "square to the missile's path");
            Assert.AreEqual(KeystoneUse.Press, evading.keystone, "its nose is on the escape, so it fires its keystone clear");
            Assert.IsTrue(evading.nav.TryGetAnchorId(out _), "it keeps its target while it dodges");

            var sentence = evading.nav.sentence;
            Assert.AreEqual(!withdrawing, evading.engagePrimary, "a withdrawing ship dodges with its guns cold");
            Assert.AreEqual(withdrawing, sentence.pos.armed, "and still means to open the range");
            if (!withdrawing)
                Assert.That(sentence.aim.weight, Is.LessThan(calm.nav.sentence.aim.weight), "it gives up some aim to dodge");
        }

        [UnityTest]
        public IEnumerator AMissileThatLosesIt_EndsTheDodge()
        {
            yield return SpawnFacingAcross(withdrawing: false);
            Launch();
            yield return UntilEvading();

            rock = new GameObject("Rock") { layer = LayerIds.Asteroid };
            rock.transform.position = GamePlane.PlanePointToWorld((missile.Kinematics.pos + self.Kinematics.pos) * 0.5f);
            rock.AddComponent<SphereCollider>();
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.That(self.TrackingMissiles, Is.Empty, "Precondition: the rock broke the missile's track");

            var decision = Decide();
            for (var step = 0; decision.nav.hasPlanarVelocity; step++)
            {
                Assert.That(step * Time.fixedDeltaTime, Is.LessThan(WatchSeconds), "it kept dodging a missile that lost it");
                yield return new WaitForFixedUpdate();
                decision = Decide();
            }
            Assert.AreEqual(calm.nav.sentence.aim.weight, decision.nav.sentence.aim.weight, "its whole aim is back");
            Assert.AreNotEqual(KeystoneUse.Press, decision.keystone);
        }

        [UnityTest]
        public IEnumerator AShipDriftingOutAtTheBorder_TurnsBackIn_AndKeepsFighting()
        {
            yield return SpawnFacingAcross(withdrawing: false);
            const float borderRadius = 80f;
            var shape = new OpponentDraw { speedFraction = 0.85f, desiredRange = 10f };
            pilot.Configure(target, OpponentArchetype.Aggressor, in shape, jukeSeed: 0,
                arenaCenter: self.Kinematics.pos - (borderRadius - 5f) * nose, borderRadius);
            self.Body.linearVelocity = GamePlane.PlaneDirToWorld(nose) * 8f;
            yield return new WaitForFixedUpdate();

            var decision = Decide();

            Assert.IsTrue(decision.nav.hasPlanarVelocity, "the border takes over its travel");
            Assert.That(Vector2.Dot(decision.nav.planarVelocity, nose), Is.LessThan(0f), "back in, not out of the arena");
            Assert.IsTrue(decision.nav.TryGetAnchorId(out _));
            Assert.IsTrue(decision.engagePrimary, "it fights on as it turns");
        }

        private IEnumerator SpawnFacingAcross(bool withdrawing)
        {
            temper.breakBehavior = withdrawing ? BreakBehavior.WithdrawThenJumpOut : BreakBehavior.None;
            var rank = TestAssets.Load<Faction>(ShoalPath).Rival;
            self = units.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null, rank.Loadout);
            flight = (AIFlight)self.Flight;
            flight.enabled = false;
            pilot = (Pilot)flight.Brain;
            pilot.ReplaceTemper(temper);
            yield return new WaitForFixedUpdate();
            nose = self.Kinematics.Forward;
            target = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(self.Kinematics.pos - TargetRange * nose), GamePlane.Rotation, null);

            for (var step = 0; !flight.context.Senses.HasTarget; step++)
            {
                Assert.Less(step, 100, "Precondition: the rival takes its target");
                yield return new WaitForFixedUpdate();
                calm = Decide();
            }
            Assert.IsTrue(calm.nav.TryGetAnchorId(out _));
            Assert.IsFalse(calm.nav.hasPlanarVelocity, "with nothing tracking it, its fight alone decides its travel");
            Assert.AreNotEqual(KeystoneUse.Press, calm.keystone);
        }

        private void Launch()
        {
            var right = new Vector2(nose.y, -nose.x);
            var launchDir = GamePlane.PlaneDirToWorld(-right);
            var go = new GameObject("TestMissile");
            go.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(self.Kinematics.pos + MissileRange * right),
                Quaternion.LookRotation(GamePlane.Normal, launchDir));
            go.AddComponent<Rigidbody>().useGravity = false;
            go.AddComponent<CapsuleCollider>().isTrigger = true;
            missile = go.AddComponent<Missile>();
            missile.Configure(maxDistance: 200f, maxLifetime: 10f);
            missile.Initialize(target);
            missile.Launch(launchDir, go.transform.position + launchDir);
            missile.SetTarget(self, holdFor: 0f);
        }

        private BrainDecision Decide()
        {
            flight.context.Update(Time.fixedDeltaTime);
            var decision = pilot.Decide(flight.context);
            Assert.IsTrue(decision.HasValue, "the rival always has something to fly");
            return decision.Value;
        }

        private IEnumerator UntilEvading()
        {
            for (reactionStep = 0; reactionStep * Time.fixedDeltaTime < WatchSeconds; reactionStep++)
            {
                evading = Decide();
                if (evading.nav.hasPlanarVelocity) yield break;
                Assert.AreNotEqual(KeystoneUse.Press, evading.keystone, "it fired its keystone before it reacted");
                yield return new WaitForFixedUpdate();
            }
            Assert.Fail("The pilot never reacted to the tracking missile");
        }
    }
}
