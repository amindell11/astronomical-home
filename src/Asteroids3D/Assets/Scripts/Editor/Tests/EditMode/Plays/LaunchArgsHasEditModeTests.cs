#if UNITY_EDITOR
using Game.Dev;
using NUnit.Framework;

namespace Tests.EditMode.Plays
{
    [Category("Bootstrap")]
    public class LaunchArgsHasEditModeTests
    {
        [Test]
        public void Has_IsTrueWhenTheFlagIsPresent()
        {
            Assert.IsTrue(LaunchArgs.Has(new[] { "game", "-playLab", "-batchmode" }, "-playLab"));
        }

        [Test]
        public void Has_IsFalseWhenTheFlagIsAbsent()
        {
            Assert.IsFalse(LaunchArgs.Has(new[] { "game", "-batchmode" }, "-playLab"));
        }

        [Test]
        public void Has_MatchesRegardlessOfCase()
        {
            Assert.IsTrue(LaunchArgs.Has(new[] { "game", "-PLAYLAB" }, "-playLab"));
        }
    }
}
#endif
