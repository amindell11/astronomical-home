#if UNITY_EDITOR
using Game.Audio;
using NUnit.Framework;
using UnityEngine;

namespace Tests.PlayMode.Audio
{
    public class VolumeSettingsPlayModeTests
    {
        private Pref master;
        private Pref music;
        private Pref effects;

        [SetUp]
        public void SetUp()
        {
            master = Read(VolumeSettings.Channel.Master);
            music = Read(VolumeSettings.Channel.Music);
            effects = Read(VolumeSettings.Channel.Effects);
        }

        [TearDown]
        public void TearDown()
        {
            Write(VolumeSettings.Channel.Master, master);
            Write(VolumeSettings.Channel.Music, music);
            Write(VolumeSettings.Channel.Effects, effects);
            PlayerPrefs.Save();
            VolumeSettings.Apply();
        }

        [TestCase(VolumeSettings.Channel.Master, .5f)]
        [TestCase(VolumeSettings.Channel.Music, 1f)]
        [TestCase(VolumeSettings.Channel.Effects, 1f)]
        public void Get_UsesDefaultOnlyWhenPreferenceIsAbsent(VolumeSettings.Channel channel, float expected)
        {
            var key = VolumeSettings.Key(channel);
            PlayerPrefs.DeleteKey(key);
            Assert.AreEqual(expected, VolumeSettings.Get(channel));
            Assert.IsFalse(PlayerPrefs.HasKey(key));

            foreach (var saved in new[] { 0f, .3f, 1f })
            {
                PlayerPrefs.SetFloat(key, saved);
                Assert.AreEqual(saved, VolumeSettings.Get(channel));
            }
        }

        [Test]
        public void Set_PersistsAndClamps()
        {
            VolumeSettings.Set(VolumeSettings.Channel.Music, .3f);
            PlayerPrefs.Save();

            Assert.AreEqual(.3f, PlayerPrefs.GetFloat(VolumeSettings.Key(VolumeSettings.Channel.Music)));
            Assert.AreEqual(.3f, VolumeSettings.Get(VolumeSettings.Channel.Music));

            VolumeSettings.Set(VolumeSettings.Channel.Master, 1.5f);
            Assert.AreEqual(1f, VolumeSettings.Get(VolumeSettings.Channel.Master));
            VolumeSettings.Set(VolumeSettings.Channel.Master, -.2f);
            Assert.AreEqual(0f, VolumeSettings.Get(VolumeSettings.Channel.Master));
        }

        private static Pref Read(VolumeSettings.Channel channel)
        {
            var key = VolumeSettings.Key(channel);
            return PlayerPrefs.HasKey(key)
                ? new Pref { had = true, value = PlayerPrefs.GetFloat(key) }
                : new Pref();
        }

        private static void Write(VolumeSettings.Channel channel, Pref pref)
        {
            var key = VolumeSettings.Key(channel);
            if (pref.had) PlayerPrefs.SetFloat(key, pref.value);
            else PlayerPrefs.DeleteKey(key);
        }

        private struct Pref
        {
            public bool had;
            public float value;
        }
    }
}
#endif
