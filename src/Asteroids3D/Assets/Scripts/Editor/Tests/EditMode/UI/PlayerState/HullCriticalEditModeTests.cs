using System.Linq;
using NUnit.Framework;
using UI.PlayerState.Alerts;

namespace Tests.EditMode.UI.PlayerState
{
    [Category("UI")]
    public sealed class HullCriticalEditModeTests
    {
        private const float Hull = HullCritical.HullThreshold;
        private const float Shield = HullCritical.ShieldThreshold;

        [TestCase(Hull, Shield, true)]
        [TestCase(.01f, 0f, true)]
        [TestCase(Hull + .001f, 0f, false)]
        [TestCase(.01f, Shield + .001f, false)]
        [TestCase(0f, 0f, false)]
        public void Holds_OnlyWhileALivingHullAndItsShieldAreBothCritical(float hull, float shield, bool holds) =>
            Assert.AreEqual(holds, HullCritical.Holds(hull, shield));

        [Test]
        public void AlertLevel_HoldsSteadyWithoutScreenShake_AndPulsesWithIt()
        {
            var ages = Enumerable.Range(0, 10).Select(tenth => 10f + tenth * .1f).ToArray();
            var still = ages.Select(age => HullCriticalAlert.Level(age, 1f, 0f)).ToArray();
            var shaken = ages.Select(age => HullCriticalAlert.Level(age, 1f, 1f)).ToArray();

            Assert.Greater(still[0], 0f);
            Assert.AreEqual(1, still.Distinct().Count(), "a player who turned shake off gets no pulsing flash");
            Assert.Greater(shaken.Distinct().Count(), 1);
            Assert.AreEqual(0f, HullCriticalAlert.Level(0f, 1f, 1f), "the alert fades in");
        }
    }
}
