using NUnit.Framework;
using UI.Projection;
using UnityEngine;

namespace Tests.EditMode.Rendering.Projection
{
    [Category("UI")]
    public sealed class CanopyEffectsSettingEditModeTests
    {
        private const string Key = "canopy.effects";
        private int? saved;

        [SetUp]
        public void SetUp()
        {
            saved = PlayerPrefs.HasKey(Key) ? PlayerPrefs.GetInt(Key) : null;
            PlayerPrefs.DeleteKey(Key);
            CanopyEffectsSetting.ClearCache();
        }

        [TearDown]
        public void TearDown()
        {
            if (saved.HasValue) PlayerPrefs.SetInt(Key, saved.Value);
            else PlayerPrefs.DeleteKey(Key);
            PlayerPrefs.Save();
            CanopyEffectsSetting.ClearCache();
        }

        [Test]
        public void FreshSave_DefaultsOff_AndPersistsAcrossReload()
        {
            Assert.IsFalse(CanopyEffectsSetting.Enabled, "a fresh save leaves canopy effects off");
            CanopyEffectsSetting.Enabled = true;
            CanopyEffectsSetting.ClearCache();
            Assert.IsTrue(CanopyEffectsSetting.Enabled);
            CanopyEffectsSetting.Enabled = false;
            CanopyEffectsSetting.ClearCache();
            Assert.IsFalse(CanopyEffectsSetting.Enabled);
        }
    }
}
