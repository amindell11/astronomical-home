using Game.Player;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Core")]
    public class AssistSettingEditModeTests
    {
        private const string SavedKey = "flight.assist";

        private int? saved;

        [SetUp]
        public void SetUp() => saved = PlayerPrefs.HasKey(SavedKey) ? PlayerPrefs.GetInt(SavedKey) : null;

        [TearDown]
        public void TearDown()
        {
            if (saved.HasValue) PlayerPrefs.SetInt(SavedKey, saved.Value);
            else PlayerPrefs.DeleteKey(SavedKey);
            PlayerPrefs.Save();
        }

        [Test]
        public void StartsOn_AndRemembersTheChoiceUnderItsSavedKey()
        {
            PlayerPrefs.DeleteKey(SavedKey);
            Assert.IsTrue(AssistSetting.On, "a new player flies with the assist");

            AssistSetting.Set(false);
            Assert.IsFalse(AssistSetting.On);
            Assert.AreEqual(0, PlayerPrefs.GetInt(SavedKey, -1), "a renamed key would drop every player's choice");

            AssistSetting.Set(true);
            Assert.IsTrue(AssistSetting.On);
        }
    }
}
