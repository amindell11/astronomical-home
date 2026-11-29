#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using AI.Formations;
using AI.Plays;
using AI.Strategy;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Tests.Common;
using UnityEngine;

namespace Tests.EditMode.Plays
{
    [Category("AI")]
    public class FormationEditModeTests
    {
        private readonly List<UnityEngine.Object> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) UnityEngine.Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void Advance_RespectsSpeedAndTurnCaps()
        {
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, 0f);
            const float maxSpeed = 10f;
            const float maxTurn = 40f;

            frame.Advance(0.5f, new Vector2(0f, 1000f), 180f, maxSpeed, maxTurn);

            Assert.AreEqual(maxSpeed, frame.vel.magnitude, 1e-4f);
            Assert.AreEqual(maxTurn, Mathf.Abs(frame.turnRateDeg), 1e-4f);
            Assert.AreEqual(maxSpeed * 0.5f, frame.pos.magnitude, 1e-4f);
            Assert.AreEqual(maxTurn * 0.5f, Mathf.Abs(Mathf.DeltaAngle(0f, frame.headingDeg)), 1e-4f);
        }

        [Test]
        public void ToWorld_PlacesLocalAxesOnHeadingAndRight()
        {
            var origin = new Vector2(3f, -4f);
            var frame = new Formation();
            frame.Place(origin, 0f, 0f);
            Assert.AreEqual(origin + new Vector2(0f, 5f), frame.ToWorld(new Vector2(0f, 5f), 0f));
            Assert.AreEqual(origin + new Vector2(5f, 0f), frame.ToWorld(new Vector2(5f, 0f), 0f));

            frame.Place(origin, 90f, 1f);
            var along = frame.ToWorld(new Vector2(0f, 5f), 1f);
            var right = frame.ToWorld(new Vector2(5f, 0f), 1f);
            Assert.AreEqual(origin.x - 5f, along.x, 1e-4f);
            Assert.AreEqual(origin.y, along.y, 1e-4f);
            Assert.AreEqual(origin.x, right.x, 1e-4f);
            Assert.AreEqual(origin.y + 5f, right.y, 1e-4f);
        }

        [Test]
        public void Snapshot_ExtrapolatesTheAdvanceVelocity()
        {
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, 0f);
            frame.Advance(1f, new Vector2(0f, 40f), 0f, 12f, 0f);
            var station = new FormationStation(frame, Vector2.zero);

            var at = station.Snapshot(1f);
            var later = station.Snapshot(2f);

            Assert.IsTrue(later.valid);
            Assert.AreEqual(at.pos.x + frame.vel.x, later.pos.x, 1e-4f);
            Assert.AreEqual(at.pos.y + frame.vel.y, later.pos.y, 1e-4f);
        }

        [Test]
        public void Station_ArmsPosAndVelOnReferentOne_AndPushesRocksToSeatTwo()
        {
            var frame = new Formation();
            frame.Place(Vector2.zero, 0f, 0f);
            var station = new FormationStation(frame, Vector2.zero);
            var rock = TestRocks.Spawn(new Vector2(5f, 0f));
            Track(rock.gameObject);

            var held = (NavObjective)NavObjective.Anchored(new ShipId(1))
                .Station(station, 2f, 0.5f)
                .Facing(0f, 0.3f)
                .Position(AsteroidRef.Of(rock), 0f, 0f, 0f, 1f);

            Assert.IsFalse(held.IsIdle);
            Assert.IsFalse(held.hasPlanarVelocity);
            Assert.AreSame(station, held.station);
            Assert.IsTrue(held.sentence.vel.armed);
            Assert.AreEqual(1, held.sentence.vel.referent);
            Assert.AreEqual(0.5f, held.sentence.vel.weight);
            Assert.AreEqual(0f, held.sentence.vel.radialSpeed);
            Assert.AreEqual(0f, held.sentence.vel.tangentialSpeed);
            Assert.AreEqual(2, held.sentence.pos.referent, "the rock's POS overwrote the station's and took seat 2");
            Assert.IsFalse(held.rockSeat1.IsBound);
            Assert.IsTrue(held.rockSeat2.Equals(AsteroidRef.Of(rock)));
            Assert.AreEqual(0.3f, held.sentence.aim.weight);

            var bare = (NavObjective)NavObjective.Anchored(new ShipId(1)).Station(station, 2f, 0.5f);
            Assert.IsTrue(bare.sentence.pos.armed);
            Assert.AreEqual(1, bare.sentence.pos.referent);
            Assert.AreEqual(2f, bare.sentence.pos.weight);
            Assert.AreEqual(0f, bare.sentence.pos.offsetR);
            Assert.AreEqual(0f, bare.sentence.pos.setpoint);
        }

        [Test]
        public void LocalSlot_LinesUpRankTwo_AndWedgesItBehind()
        {
            var drill = Track(ScriptableObject.CreateInstance<FormationDrill>());
            drill.spacing = 8f;
            drill.shapeSeconds = 10f;
            var line = new PlayView(default, default, PlayStage.Imposing, 0f, 0f, -1, 4, PlayRead.None, 0f);
            var wedge = new PlayView(default, default, PlayStage.Imposing, 0f, drill.shapeSeconds, -1, 4, PlayRead.None, 0f);

            Assert.AreEqual(new Vector2(line.mirror * 2f * drill.spacing, 0f), drill.LocalSlot(line, 2));
            Assert.Less(drill.LocalSlot(wedge, 2).y, 0f);
        }

        [Test]
        public void Command_WithNoFlyingMembers_IsIdleAndDoesNotRead()
        {
            var play = Track(ScriptableObject.CreateInstance<CountingPlay>());
            var rival = Track(new GameObject("rival")).AddComponent<Ship>();
            var minion = Track(new GameObject("minion")).AddComponent<Ship>();
            var call = new PlayCall(rival, new WavePlay[] { play }, new System.Random(0));
            call.Join(minion);
            var origin = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            var ahead = new Kinematics(new Vector2(30f, 0f), Vector2.zero, 0f, 0f, 0f);

            call.Command(origin, ahead, 0f, 10f);
            Assert.AreEqual(0, play.reads);
            Assert.IsFalse(call.Idle);

            minion.gameObject.SetActive(false);
            call.Command(origin, ahead, 1f, 10f);
            Assert.IsTrue(call.Idle);
            Assert.AreEqual(0, play.reads);
        }

        private T Track<T>(T item) where T : UnityEngine.Object
        {
            created.Add(item);
            return item;
        }

        private sealed class CountingPlay : WavePlay
        {
            internal int reads;

            internal override float AnswerSeconds => 1f;

            internal override PlayRead Read(in PlayView view, Formation frame, float now)
            {
                reads++;
                return PlayRead.A;
            }

            internal override Vector2 LocalSlot(in PlayView view, int rank) => Vector2.zero;

            internal override bool Engages(in PlayView view, int rank) => false;

            internal override BrainDecision? RivalJob(in PlayView view, ShipId target, float speed) => null;
        }
    }
}
#endif
