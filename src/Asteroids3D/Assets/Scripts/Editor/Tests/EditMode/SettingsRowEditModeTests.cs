using System;
using NUnit.Framework;
using UI.Screens;

namespace Tests.EditMode
{
    [Category("UI")]
    public class SettingsRowEditModeTests
    {
        [Test]
        public void Factories_RejectANullCallback()
        {
            Assert.Throws<ArgumentException>(() => SettingsRow.Slider("MASTER", 1f, null));
            Assert.Throws<ArgumentException>(() => SettingsRow.Toggle("FULLSCREEN", true, null));
            Assert.Throws<ArgumentException>(() => SettingsRow.Choice("RESOLUTION", new[] { "A" }, 0, null));
        }

        [Test]
        public void Choice_RejectsEmptyOptions()
        {
            Assert.Throws<ArgumentException>(() => SettingsRow.Choice("RESOLUTION", null, 0, _ => { }));
            Assert.Throws<ArgumentException>(() =>
                SettingsRow.Choice("RESOLUTION", Array.Empty<string>(), 0, _ => { }));
        }

        [Test]
        public void Choice_RejectsAnIndexOutOfRange()
        {
            var options = new[] { "A", "B" };
            Assert.Throws<ArgumentOutOfRangeException>(() => SettingsRow.Choice("RESOLUTION", options, -1, _ => { }));
            Assert.Throws<ArgumentOutOfRangeException>(() => SettingsRow.Choice("RESOLUTION", options, 2, _ => { }));
        }

        [Test]
        public void Section_RejectsABlankLabel()
        {
            Assert.Throws<ArgumentException>(() => SettingsRow.Section(null));
            Assert.Throws<ArgumentException>(() => SettingsRow.Section(""));
            Assert.Throws<ArgumentException>(() => SettingsRow.Section("   "));
        }

        [Test]
        public void Button_RejectsANullCallback_AndBlankActionOrDoneText()
        {
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", "UNLOCKED", false, null));
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", null, "UNLOCKED", false, () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", "", "UNLOCKED", false, () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", "   ", "UNLOCKED", false, () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", null, false, () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", "", false, () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", "   ", false, () => { }));
        }
    }
}
