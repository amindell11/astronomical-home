#if UNITY_EDITOR
using AI.Formations;
using AI.Pilots;
using AI.Plays;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using UnityEngine;

namespace Tests.EditMode.Plays
{
    [Category("AI")]
    public class ShieldWallEditModeTests
    {
        private static readonly ShipId TargetId = new(7);

        private ShieldWall wall;

        [SetUp]
        public void SetUp() => wall = ScriptableObject.CreateInstance<ShieldWall>();

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(wall);

        [Test]
        public void FlatWall_PlacesRankTwo_AlongTheMirroredPerpendicular()
        {
            var rivalPos = new Vector2(4f, -2f);
            var targetPos = rivalPos + new Vector2(30f, 0f);
            var rival = Pose(rivalPos);
            var view = new PlayView(rival, Pose(targetPos), PlayStage.Imposing, 0f, 0f, -1, 4, PlayRead.None, 0f);

            var slot = wall.LocalSlot(view, 2);

            Assert.AreEqual(new Vector2(view.mirror * 2f * wall.spacing, 0f), slot);
        }

        [Test]
        public void Read_IsNoneOutOfRange_AAtTheFreeEnd_BAtTheHinge()
        {
            wall.spacing = 16f;
            wall.swingRate = 90f;
            wall.maxSwing = 90f;
            wall.readRange = 14f;
            var rival = Pose(Vector2.zero);
            var frame = Placed(Vector2.zero, 0f);

            var unseen = View(rival, Pose(new Vector2(200f, 200f)), PlayStage.Imposing, 0f, minions: 2);
            Assert.AreEqual(PlayRead.None, wall.Read(unseen, frame, 0f));

            var swung = View(rival, Pose(Vector2.zero), PlayStage.Imposing, imposed: 1f, minions: 1);
            var freeEnd = frame.ToWorld(wall.LocalSlot(swung, swung.minions), 0f);
            var free = View(rival, Pose(freeEnd), PlayStage.Imposing, imposed: 1f, minions: 1);
            Assert.AreEqual(PlayRead.A, wall.Read(free, frame, 0f));

            var hinge = View(rival, Pose(new Vector2(3f, 0f)), PlayStage.Imposing, 0f, minions: 2);
            Assert.AreEqual(PlayRead.B, wall.Read(hinge, frame, 0f));

            var empty = View(rival, Pose(Vector2.zero), PlayStage.Imposing, 0f, minions: 0);
            Assert.AreEqual(PlayRead.None, wall.Read(empty, frame, 0f));
        }

        [Test]
        public void Read_ReachesTheFreeEnd_OfAThreeShipWall_WhenTheTargetFliesToIt()
        {
            var rival = Pose(Vector2.zero);
            var frame = Placed(Vector2.zero, 0f);
            var basis = View(rival, Pose(Vector2.zero), PlayStage.Imposing, 0f, minions: 3);
            var freeEnd = frame.ToWorld(wall.LocalSlot(basis, basis.minions), 0f);
            var atFreeEnd = View(rival, Pose(freeEnd + Vector2.right * 5f), PlayStage.Imposing, 0f, minions: 3);

            Assert.AreEqual(PlayRead.A, wall.Read(atFreeEnd, frame, 0f));
        }

        [Test]
        public void Swing_OuterStationSpeedStaysBounded()
        {
            var rival = Pose(Vector2.zero);
            var start = View(rival, Pose(Vector2.right), PlayStage.Imposing, 0f, 4);
            var next = View(rival, Pose(Vector2.right), PlayStage.Imposing, 1f, 4);
            Assert.LessOrEqual(Vector2.Distance(wall.LocalSlot(start, 4), wall.LocalSlot(next, 4)), 4.01f);
        }

        [Test]
        public void AnswerB_OrdersTheRivalTowardTheTarget_AndEngages()
        {
            var rival = Pose(Vector2.zero);
            var target = Pose(new Vector2(12f, 0f));
            const float speed = 8f;
            var answer = new PlayView(rival, target, PlayStage.AnswerB, 1f, 0f, 1, 2, PlayRead.B, 0f);

            var job = wall.RivalJob(answer, TargetId, speed);

            Assert.IsTrue(job.HasValue);
            Assert.AreEqual(RangerBrain.HoldRangeVelocity(rival, target, 0f, speed), job.Value.nav.planarVelocity);
            Assert.Greater(Vector2.Dot(job.Value.nav.planarVelocity, Vector2.right), 0f);
            Assert.IsTrue(job.Value.engagePrimary);
            Assert.IsTrue(job.Value.nav.TryGetAnchorId(out var anchor) && anchor == TargetId, "the rival charges the target");
            var imposing = new PlayView(rival, target, PlayStage.Imposing, 0f, 0f, 1, 2, PlayRead.None, 0f);
            Assert.IsFalse(wall.RivalJob(imposing, TargetId, speed).HasValue);
        }

        [Test]
        public void Ripple_LetsOneRankEngageAtATime_WhileImposing()
        {
            wall.rippleSlot = 1f;
            Assert.AreEqual(1, EngagingRank(0f, 3));
            Assert.AreEqual(2, EngagingRank(1f, 3));
            Assert.AreEqual(3, EngagingRank(2f, 3));
        }

        private int EngagingRank(float imposed, int minions)
        {
            var view = new PlayView(Pose(Vector2.zero), Pose(Vector2.right), PlayStage.Imposing, 0f, imposed, 1,
                minions, PlayRead.None, 0f);
            var engaging = 0;
            var rankEngaged = 0;
            for (var rank = 1; rank <= minions; rank++)
            {
                if (!wall.Engages(view, rank)) continue;
                engaging++;
                rankEngaged = rank;
            }

            Assert.AreEqual(1, engaging);
            return rankEngaged;
        }

        private static Kinematics Pose(Vector2 pos) => new(pos, Vector2.zero, 0f, 0f, 0f);

        private static Formation Placed(Vector2 pos, float headingDeg)
        {
            var frame = new Formation();
            frame.Place(pos, headingDeg, 0f);
            return frame;
        }

        private static PlayView View(Kinematics rival, Kinematics target, PlayStage stage, float imposed, int minions) =>
            new(rival, target, stage, 0f, imposed, 1, minions, PlayRead.None, 0f);
    }
}
#endif
