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
        public void Choice_ExposesItsTooltip()
        {
            const string tooltip = "ALWAYS deals it first when it fits; NEVER keeps it out. Resets on restart.";
            var row = SettingsRow.Choice("OVERCHARGE", new[] { "NORMAL", "ALWAYS", "NEVER" }, 0, _ => { }, tooltip);
            Assert.AreEqual(tooltip, row.Tooltip);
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

        [Test]
        public void Link_RejectsANullCallback_AndBlankActionText()
        {
            Assert.Throws<ArgumentException>(() => SettingsRow.Link("MOD OFFERS", "EDIT", null));
            Assert.Throws<ArgumentException>(() => SettingsRow.Link("MOD OFFERS", null, () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Link("MOD OFFERS", "", () => { }));
            Assert.Throws<ArgumentException>(() => SettingsRow.Link("MOD OFFERS", "   ", () => { }));
        }

        [Test]
        public void Link_InvokesOnEveryClick_AndKeepsTheActionText()
        {
            var calls = 0;
            var row = SettingsRow.Link("MOD OFFERS", "EDIT", () => calls++);

            Assert.AreEqual("EDIT", row.ValueText);
            row.Click();
            row.Click();
            Assert.AreEqual(2, calls);
            Assert.AreEqual("EDIT", row.ValueText);
        }
    }
}
