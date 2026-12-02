using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Tutorial
{
    [Category("UI")]
    public class TutorialSettingEditModeTests
    {
        private static readonly string[] Keys = { "tutorial.prompts", "tutorial.retired", TutorialSetting.LearnedKey };
        private readonly int?[] saved = new int?[Keys.Length];

        [SetUp]
        public void SetUp()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                saved[i] = PlayerPrefs.HasKey(Keys[i]) ? PlayerPrefs.GetInt(Keys[i]) : null;
                PlayerPrefs.DeleteKey(Keys[i]);
            }
        }

        [TearDown]
        public void TearDown()
        {
            for (var i = 0; i < Keys.Length; i++)
            {
                if (saved[i].HasValue) PlayerPrefs.SetInt(Keys[i], saved[i].Value);
                else PlayerPrefs.DeleteKey(Keys[i]);
            }
            PlayerPrefs.Save();
        }

        [Test]
        public void FreshSave_TeachesUntilTheFirstSectorOneClear()
        {
            Assert.IsTrue(TutorialSetting.On, "a fresh save teaches");
            Assert.AreEqual(TutorialLessons.None, TutorialSetting.Learned);
            TutorialSetting.NoteFirstSectorCleared();
            Assert.IsFalse(TutorialSetting.On, "the first sector 1 clear turns the prompts off");
        }

        [Test]
        public void TurnedBackOn_StaysOnThroughLaterClears()
        {
            TutorialSetting.NoteFirstSectorCleared();
            TutorialSetting.Set(true);
            TutorialSetting.NoteFirstSectorCleared();
            Assert.IsTrue(TutorialSetting.On, "only the first clear turns the prompts off");
        }

        [Test]
        public void TurnedOffBeforeTheFirstClear_StaysOff()
        {
            TutorialSetting.Set(false);
            TutorialSetting.NoteFirstSectorCleared();
            Assert.IsFalse(TutorialSetting.On);
            TutorialSetting.Set(true);
            Assert.IsTrue(TutorialSetting.On, "the player can turn the prompts back on");
        }

        [Test]
        public void LessonBits_ArePinned_AndLearnOrsThemUnderTheVersionedKey()
        {
            Assert.AreEqual("tutorial.learned.v1", TutorialSetting.LearnedKey);
            Assert.AreEqual(1, (int)TutorialLessons.ThrustHint);
            Assert.AreEqual(2, (int)TutorialLessons.AimHint);
            Assert.AreEqual(4, (int)TutorialLessons.StrafeHint);
            Assert.AreEqual(8, (int)TutorialLessons.KeystoneHint);
            Assert.AreEqual(16, (int)TutorialLessons.PrimaryHint);
            Assert.AreEqual(32, (int)TutorialLessons.SecondaryHint);
            Assert.AreEqual(64, (int)TutorialLessons.DestinationLine);
            Assert.AreEqual(128, (int)TutorialLessons.ConeLine);
            Assert.AreEqual(256, (int)TutorialLessons.ClockLine);
            Assert.AreEqual(512, (int)TutorialLessons.WrongWayLine);
            Assert.AreEqual(1024, (int)TutorialLessons.EarlyFightLine);
            Assert.AreEqual(2048, (int)TutorialLessons.AlarmLine);
            Assert.AreEqual(4096, (int)TutorialLessons.Choreography);

            TutorialSetting.Learn(TutorialLessons.ThrustHint);
            TutorialSetting.Learn(TutorialLessons.ConeLine);
            Assert.AreEqual(TutorialLessons.ThrustHint | TutorialLessons.ConeLine, TutorialSetting.Learned);
            Assert.AreEqual((int)(TutorialLessons.ThrustHint | TutorialLessons.ConeLine),
                PlayerPrefs.GetInt(TutorialSetting.LearnedKey));
        }

        [Test]
        public void TurningPromptsOnFromOff_ForgetsLessons_AndAClearLeavesThem()
        {
            TutorialSetting.Learn(TutorialLessons.ThrustHint | TutorialLessons.Choreography);
            TutorialSetting.Set(true);
            Assert.AreEqual(TutorialLessons.ThrustHint | TutorialLessons.Choreography, TutorialSetting.Learned,
                "turning prompts on while they are already on keeps the lessons");

            TutorialSetting.Set(false);
            Assert.AreEqual(TutorialLessons.ThrustHint | TutorialLessons.Choreography, TutorialSetting.Learned,
                "turning prompts off keeps the lessons");
            TutorialSetting.Set(true);
            Assert.AreEqual(TutorialLessons.None, TutorialSetting.Learned,
                "turning prompts on from off replays the opening");
            Assert.IsFalse(PlayerPrefs.HasKey(TutorialSetting.LearnedKey));

            TutorialSetting.Learn(TutorialLessons.AlarmLine);
            TutorialSetting.NoteFirstSectorCleared();
            Assert.IsFalse(TutorialSetting.On);
            Assert.AreEqual(TutorialLessons.AlarmLine, TutorialSetting.Learned,
                "the first sector 1 clear leaves the lessons");
        }
    }
}
