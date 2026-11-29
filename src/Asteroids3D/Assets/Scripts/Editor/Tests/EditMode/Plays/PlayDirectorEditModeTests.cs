#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using AI;
using AI.Context;
using AI.Formations;
using AI.Plays;
using AI.Strategy;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Ships.Status;
using Substrate;
using Substrate.Sectors.Elements;
using Tests.Common;
using UnityEngine;

namespace Tests.EditMode.Plays
{
    /// <summary>The wave director advances each play on what its rival sees, whether or not the rival's pilot ever decides.</summary>
    [Category("AI")]
    public class PlayDirectorEditModeTests
    {
        private static readonly FieldInfo SeenEnemy =
            typeof(EnemyTracker).GetField("cachedEnemy", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<Object> created = new();
        private WaveDirector director;
        private ScriptedPlay play;
        private Ship rival;
        private AIContext rivalSenses;
        private AIContext minionSenses;
        private Ship target;
        private PlayCall call;

        [SetUp]
        public void SetUp()
        {
            director = Track(new GameObject("Director")).AddComponent<WaveDirector>();
            play = Track(ScriptableObject.CreateInstance<ScriptedPlay>());
            target = Track(new GameObject("Target")).AddComponent<Ship>();
            PinPose(target, new Vector2(40f, 0f));
            (rival, rivalSenses) = Pilot("Rival", Vector2.zero);
            Ship minion;
            (minion, minionSenses) = Pilot("Minion", new Vector2(0f, -8f));
            call = new PlayCall(rival, new WavePlay[] { play }, new System.Random(0));
            call.Join(minion);
            director.Adopt(call);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void TickPlays_AdvancesThePlay_OfARivalWithNoPilot()
        {
            SeenEnemy.SetValue(rivalSenses.Combat, target);
            play.read = PlayRead.A;

            director.TickPlays(0f);
            Assert.AreEqual(PlayStage.Imposing, call.Stage);
            director.TickPlays(1f);

            Assert.AreEqual(PlayStage.Committing, call.Stage, "the director read the play with no rival pilot");
            Assert.Greater(call.Frame.ToWorld(Vector2.zero, 1f).x, 0f, "the frame moved toward the target");
        }

        [Test]
        public void TickPlays_SearchesWhenTheRivalLosesSight_AndHandsItWhatAMemberSees()
        {
            director.TickPlays(0f);
            Assert.AreEqual(PlayStage.Searching, call.Stage);
            Assert.IsNull(rivalSenses.Combat.Enemy);

            SeenEnemy.SetValue(minionSenses.Combat, target);
            director.TickPlays(1f);

            Assert.AreSame(target, rivalSenses.Combat.Enemy, "the rival hunts what its minion sees");
            Assert.IsTrue(rivalSenses.Combat.SightLimited);
        }

        [Test]
        public void TickPlays_BreaksTheCall_OnceTheRivalIsGone()
        {
            SeenEnemy.SetValue(rivalSenses.Combat, target);
            director.TickPlays(0f);
            Assert.IsFalse(call.Broken);

            rival.gameObject.SetActive(false);
            director.TickPlays(1f);

            Assert.IsTrue(call.Broken);
            Assert.Throws<System.InvalidOperationException>(() =>
                call.JobFor(rival, default, target, true, 1f, 1f, 1f), "a broken play hands out no jobs");
        }

        private (Ship ship, AIContext senses) Pilot(string name, Vector2 pos)
        {
            var host = Track(new GameObject(name));
            var ship = host.AddComponent<Ship>();
            var commander = host.AddComponent<TestableCommander>();
            typeof(Ship).GetProperty(nameof(Ship.Commander)).SetValue(ship, commander);
            var status = new StubShipStatus
            {
                kinematics = new Kinematics(pos, Vector2.zero, 0f, 0f, 0f),
                dynamics = Dynamics.Default,
            };
            var senses = new AIContext(status, host.GetComponent<Scout>(), null);
            commander.context = senses;
            return (ship, senses);
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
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

        private sealed class ScriptedPlay : WavePlay
        {
            internal PlayRead read;

            internal override float AnswerSeconds => 1f;

            internal override PlayRead Read(in PlayView view, Formation frame, float now) => read;

            internal override Vector2 LocalSlot(in PlayView view, int rank) => Vector2.zero;

            internal override bool Engages(in PlayView view, int rank) => false;

            internal override BrainDecision? RivalJob(in PlayView view, ShipId target, float speed) => null;
        }
    }
}
#endif
