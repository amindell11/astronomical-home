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
    public class PlayRunEditModeTests
    {
        private readonly List<UnityEngine.Object> created = new();
        private Ship rival;
        private ScriptedPlay play;
        private PlayRun run;

        [SetUp]
        public void SetUp()
        {
            rival = Track(new GameObject("rival")).AddComponent<Ship>();
            play = Track(ScriptableObject.CreateInstance<ScriptedPlay>());
            play.readDelay = 1f;
            play.reformSeconds = 2f;
            play.answerSeconds = 3f;
            run = new PlayRun(rival, new WavePlay[] { play }, new System.Random(1));
            run.Join(Track(new GameObject("minion")).AddComponent<Ship>());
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
            Assert.AreEqual(PlayStage.Imposing, run.Stage);

            Command(5f);
            Assert.AreEqual(PlayStage.Imposing, run.Stage);

            Command(5f);
            Assert.AreEqual(PlayStage.Committing, run.Stage);

            Command(5f + play.readDelay - 0.5f);
            Assert.AreEqual(PlayStage.Committing, run.Stage);

            Command(5f + play.readDelay);
            Assert.AreEqual(PlayStage.AnswerA, run.Stage);
        }

        [Test]
        public void AnswerB_Reforms_ThenImposesAgain()
        {
            play.read = PlayRead.B;
            Command(0f);
            Command(0f);
            var answerAt = play.readDelay;
            Command(answerAt);
            Assert.AreEqual(PlayStage.AnswerB, run.Stage);

            var reformAt = answerAt + play.answerSeconds;
            Command(reformAt - 0.5f);
            Assert.AreEqual(PlayStage.AnswerB, run.Stage);
            Command(reformAt);
            Assert.AreEqual(PlayStage.Reforming, run.Stage);

            var imposeAt = reformAt + play.reformSeconds;
            Command(imposeAt - 0.5f);
            Assert.AreEqual(PlayStage.Reforming, run.Stage);
            Command(imposeAt);
            Assert.AreEqual(PlayStage.Imposing, run.Stage);
        }

        [Test]
        public void LoseTarget_Searches_AndTheNextCommandImposesWithFreshClocks()
        {
            play.read = PlayRead.A;
            Command(0f);
            Command(0f);
            Assert.AreEqual(PlayStage.Committing, run.Stage);

            run.LoseTarget();
            Assert.AreEqual(PlayStage.Searching, run.Stage);
            run.LoseTarget();
            Assert.AreEqual(PlayStage.Searching, run.Stage);

            const float restart = 40f;
            Command(restart);
            Assert.AreEqual(PlayStage.Imposing, run.Stage);
            var view = run.View(Pose(), Pose(), restart);
            Assert.AreEqual(0f, view.stageSeconds, 1e-4f);
            Assert.AreEqual(0f, view.imposedSeconds, 1e-4f);

            Command(restart);
            Assert.AreEqual(PlayStage.Committing, run.Stage);
            Command(restart + play.readDelay - 0.5f);
            Assert.AreEqual(PlayStage.Committing, run.Stage);
            Command(restart + play.readDelay);
            Assert.AreEqual(PlayStage.AnswerA, run.Stage);
        }

        [Test]
        public void UnassembledPlay_KeepsImposeClockStopped()
        {
            play.slot = new Vector2(20f, 0f);
            play.read = PlayRead.A;
            Command(0f);
            Command(10f);
            Assert.AreEqual(PlayStage.Imposing, run.Stage);
            Assert.AreEqual(0f, run.View(Pose(), Target(), 10f).imposedSeconds);
        }

        [Test]
        public void EmptyBook_Throws()
        {
            Assert.Throws<ArgumentException>(() =>
                new PlayRun(rival, Array.Empty<WavePlay>(), new System.Random(0)));
        }

        private T Track<T>(T item) where T : UnityEngine.Object
        {
            created.Add(item);
            return item;
        }

        private void Command(float now) => run.Advance(Pose(), Target(), now, 10f);

        private static Kinematics Pose() => new(Vector2.zero, Vector2.zero, 0f, 0f, 0f);

        private static Kinematics Target() => new(new Vector2(40f, 0f), Vector2.zero, 0f, 0f, 0f);

        private sealed class ScriptedPlay : WavePlay
        {
            internal PlayRead read;
            internal Vector2 slot;
            internal float answerSeconds = 3f;

            internal override float AnswerSeconds => answerSeconds;

            internal override PlayRead Read(in PlayView view, Formation frame, float now) => read;

            internal override Vector2 LocalSlot(in PlayView view, int rank) => rank == 0 ? Vector2.zero : slot;

            internal override bool Engages(in PlayView view, int rank) => false;

            internal override BrainDecision? RivalJob(in PlayView view, ShipId target, float speed) => null;
        }
    }
}
#endif
