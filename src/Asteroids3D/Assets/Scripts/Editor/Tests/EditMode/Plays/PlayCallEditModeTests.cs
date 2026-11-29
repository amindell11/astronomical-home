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
using UnityEngine;

namespace Tests.EditMode.Plays
{
    [Category("AI")]
    public class PlayCallEditModeTests
    {
        private readonly List<UnityEngine.Object> created = new();
        private Ship rival;
        private ScriptedPlay play;
        private PlayCall call;

        [SetUp]
        public void SetUp()
        {
            rival = Track(new GameObject("rival")).AddComponent<Ship>();
            play = Track(ScriptableObject.CreateInstance<ScriptedPlay>());
            play.readDelay = 1f;
            play.reformSeconds = 2f;
            play.answerSeconds = 3f;
            call = new PlayCall(rival, new WavePlay[] { play }, new System.Random(1));
            call.Join(Track(new GameObject("minion")).AddComponent<Ship>());
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) UnityEngine.Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void ReadA_Commits_ThenAnswersAfterTheDelay()
        {
            play.read = PlayRead.A;
            Assert.AreEqual(PlayStage.Imposing, call.Stage);

            Command(5f);
            Assert.AreEqual(PlayStage.Imposing, call.Stage);

            Command(5f);
            Assert.AreEqual(PlayStage.Committing, call.Stage);

            Command(5f + play.readDelay - 0.5f);
            Assert.AreEqual(PlayStage.Committing, call.Stage);

            Command(5f + play.readDelay);
            Assert.AreEqual(PlayStage.AnswerA, call.Stage);
        }

        [Test]
        public void AnswerB_Reforms_ThenImposesAgain()
        {
            play.read = PlayRead.B;
            Command(0f);
            Command(0f);
            var answerAt = play.readDelay;
            Command(answerAt);
            Assert.AreEqual(PlayStage.AnswerB, call.Stage);

            var reformAt = answerAt + play.answerSeconds;
            Command(reformAt - 0.5f);
            Assert.AreEqual(PlayStage.AnswerB, call.Stage);
            Command(reformAt);
            Assert.AreEqual(PlayStage.Reforming, call.Stage);

            var imposeAt = reformAt + play.reformSeconds;
            Command(imposeAt - 0.5f);
            Assert.AreEqual(PlayStage.Reforming, call.Stage);
            Command(imposeAt);
            Assert.AreEqual(PlayStage.Imposing, call.Stage);
        }

        [Test]
        public void LoseTarget_Searches_AndTheNextCommandImposesWithFreshClocks()
        {
            play.read = PlayRead.A;
            Command(0f);
            Command(0f);
            Assert.AreEqual(PlayStage.Committing, call.Stage);

            call.LoseTarget();
            Assert.AreEqual(PlayStage.Searching, call.Stage);
            call.LoseTarget();
            Assert.AreEqual(PlayStage.Searching, call.Stage);

            const float restart = 40f;
            Command(restart);
            Assert.AreEqual(PlayStage.Imposing, call.Stage);
            var view = call.View(Pose(), Pose(), restart);
            Assert.AreEqual(0f, view.stageSeconds, 1e-4f);
            Assert.AreEqual(0f, view.imposedSeconds, 1e-4f);

            Command(restart);
            Assert.AreEqual(PlayStage.Committing, call.Stage);
            Command(restart + play.readDelay - 0.5f);
            Assert.AreEqual(PlayStage.Committing, call.Stage);
            Command(restart + play.readDelay);
            Assert.AreEqual(PlayStage.AnswerA, call.Stage);
        }

        [Test]
        public void EmptyBook_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new PlayCall(rival, Array.Empty<WavePlay>(), new System.Random(0)));
        }

        private T Track<T>(T item) where T : UnityEngine.Object
        {
            created.Add(item);
            return item;
        }

        private void Command(float now) => call.Command(Pose(), Target(), now, 10f);

        private static Kinematics Pose() => new(Vector2.zero, Vector2.zero, 0f, 0f, 0f);

        private static Kinematics Target() => new(new Vector2(40f, 0f), Vector2.zero, 0f, 0f, 0f);

        private sealed class ScriptedPlay : WavePlay
        {
            internal PlayRead read;
            internal float answerSeconds = 3f;

            internal override float AnswerSeconds => answerSeconds;

            internal override PlayRead Read(in PlayView view, Formation frame, float now) => read;

            internal override Vector2 LocalSlot(in PlayView view, int rank) => Vector2.zero;

            internal override bool Engages(in PlayView view, int rank) => false;

            internal override BrainDecision? RivalJob(in PlayView view, ShipId target, float speed) => null;
        }
    }
}
#endif
