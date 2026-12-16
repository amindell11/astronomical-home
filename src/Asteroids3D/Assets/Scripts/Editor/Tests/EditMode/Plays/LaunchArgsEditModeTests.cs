#if UNITY_EDITOR
using Game.Dev;
using NUnit.Framework;

namespace Tests.EditMode.Plays
{
    [Category("Bootstrap")]
    public class LaunchArgsEditModeTests
    {
        [TestCase("shoal", "game", "-firstFaction", "shoal", "-batchmode")]
        [TestCase("shoal", "game", "-FIRSTFACTION", "shoal")]
        [TestCase(null, "game", "-batchmode")]
        [TestCase(null, "game", "-firstFaction")]
        public void FirstFaction_ReadsTheValueAfterTheFlag(string faction, params string[] args) =>
            Assert.AreEqual(faction, LaunchArgs.FirstFaction(args));

        [TestCase(true, "game", "-Unlock-All-Ships", "-batchmode")]
        [TestCase(false, "game", "-batchmode")]
        public void UnlockAllShips_IsOnOnlyWithItsFlag(bool unlocked, params string[] args) =>
            Assert.AreEqual(unlocked, LaunchArgs.UnlockAllShips(args));
    }
}
#endif
