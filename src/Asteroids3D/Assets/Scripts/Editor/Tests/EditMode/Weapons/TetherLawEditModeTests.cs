using Combat.Tethers;
using NUnit.Framework;
using Substrate;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public class TetherLawEditModeTests
    {
        [Test]
        public void Tension_IsZeroWhenSlack_AndNonNegative_AndClamped()
        {
            Assert.AreEqual(0f, TetherLaw.Tension(4f, 6f, 10f, 100f, 5f, 50f), 1e-4f);
            Assert.AreEqual(0f, TetherLaw.Tension(6f, 6f, 10f, 100f, 5f, 50f), 1e-4f);

            Assert.AreEqual(100f * 2f + 5f * 3f, TetherLaw.Tension(8f, 6f, 3f, 100f, 5f, 0f), 1e-4f);
            Assert.AreEqual(0f, TetherLaw.Tension(8f, 6f, -100f, 100f, 5f, 50f), 1e-4f);

            Assert.AreEqual(40f, TetherLaw.Tension(8f, 6f, 3f, 100f, 5f, 40f), 1e-4f);
        }

        [Test]
        public void Overloaded_TripsOnlyPastAPositiveLimit()
        {
            Assert.IsFalse(TetherLaw.Overloaded(9f, 6f, 4f));
            Assert.IsFalse(TetherLaw.Overloaded(10f, 6f, 4f));
            Assert.IsTrue(TetherLaw.Overloaded(10.01f, 6f, 4f));
            Assert.IsFalse(TetherLaw.Overloaded(100f, 6f, 0f));
        }

        [Test]
        public void Reel_ShrinksTowardMinLength_AndNeverLengthens()
        {
            Assert.AreEqual(7f, TetherLaw.Reel(9f, 4f, 1f, 0.5f), 1e-4f);
            Assert.AreEqual(2f, TetherLaw.Reel(3f, 4f, 2f, 1f), 1e-4f);
            Assert.AreEqual(2f, TetherLaw.Reel(2f, 4f, 2f, 1f), 1e-4f);
            Assert.AreEqual(1.5f, TetherLaw.Reel(1.5f, 4f, 2f, 1f), 1e-4f);
            Assert.AreEqual(9f, TetherLaw.Reel(9f, 0f, 1f, 1f), 1e-4f);
            Assert.AreEqual(9f, TetherLaw.Reel(9f, -3f, 1f, 1f), 1e-4f);
        }

        [Test]
        public void TangentialReleaseKick_ScalesOnlyTheSidewaysSpeed()
        {
            var radial = GamePlane.Forward;
            var sideways = GamePlane.Right * 8f;

            var kick = TetherLaw.TangentialReleaseKick(sideways, Vector3.zero, radial, 0.25f);
            Assert.That(Vector3.Distance(kick, sideways * 0.25f), Is.LessThan(1e-3f));

            var radialOnly = TetherLaw.TangentialReleaseKick(radial * 12f, Vector3.zero, radial, 0.25f);
            Assert.That(radialOnly.sqrMagnitude, Is.LessThan(1e-6f));

            var mixed = radial * 5f + sideways;
            var mixedKick = TetherLaw.TangentialReleaseKick(mixed, Vector3.zero, radial, 2f);
            Assert.That(Vector3.Distance(mixedKick, sideways * 2f), Is.LessThan(1e-3f));

            var shared = TetherLaw.TangentialReleaseKick(sideways, GamePlane.Right * 3f, radial, 1f);
            Assert.That(Vector3.Distance(shared, GamePlane.Right * 5f), Is.LessThan(1e-3f));

            Assert.AreEqual(Vector3.zero, TetherLaw.TangentialReleaseKick(sideways, Vector3.zero, radial, 0f));
            Assert.AreEqual(Vector3.zero, TetherLaw.TangentialReleaseKick(sideways, Vector3.zero, radial, -1f));
            Assert.AreEqual(Vector3.zero, TetherLaw.TangentialReleaseKick(sideways, Vector3.zero, Vector3.zero, 1f));
        }
    }
}
