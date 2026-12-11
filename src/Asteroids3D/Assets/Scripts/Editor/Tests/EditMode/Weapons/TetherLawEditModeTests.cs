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

        [Test]
        public void Slingshot_DeflectsPastTheRockEdgeOnTheVelocitySide()
        {
            var center = GamePlane.Forward * 10f;
            const float radius = 2f;
            const float clearance = 2.5f;
            const float dist = 10f;
            var sinTheta = (radius + clearance) / dist;
            var cosTheta = Mathf.Sqrt(1f - sinTheta * sinTheta);

            var rightward = TetherLaw.SlingshotDirection(Vector3.zero, GamePlane.Right * 4f, center, center, radius, clearance);
            Assert.That(rightward.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Vector3.Dot(rightward, GamePlane.Right), Is.EqualTo(sinTheta).Within(1e-4f));
            Assert.That(Vector3.Dot(rightward, GamePlane.Forward), Is.EqualTo(cosTheta).Within(1e-4f));
            Assert.That(Vector3.Dot(rightward, GamePlane.Normal), Is.EqualTo(0f).Within(1e-4f));

            var leftward = TetherLaw.SlingshotDirection(Vector3.zero, -GamePlane.Right * 4f, center,
                center + GamePlane.Right * 3f, radius, clearance);
            Assert.That(Vector3.Dot(leftward, GamePlane.Right), Is.EqualTo(-sinTheta).Within(1e-4f));
            Assert.That(Vector3.Dot(leftward, GamePlane.Forward), Is.EqualTo(cosTheta).Within(1e-4f));
        }

        [Test]
        public void Slingshot_UsesTheHookSideWhenTheShooterIsStationary()
        {
            var center = GamePlane.Forward * 10f;
            const float radius = 2f;
            const float clearance = 1f;
            var sinTheta = (radius + clearance) / 10f;
            var cosTheta = Mathf.Sqrt(1f - sinTheta * sinTheta);
            var hookedLeft = center - GamePlane.Right * 1.2f;
            var hookedRight = center + GamePlane.Right * 0.4f;

            var stopped = TetherLaw.SlingshotDirection(Vector3.zero, Vector3.zero, center, hookedLeft, radius, clearance);
            Assert.That(Vector3.Dot(stopped, GamePlane.Right), Is.EqualTo(-sinTheta).Within(1e-4f));
            Assert.That(Vector3.Dot(stopped, GamePlane.Forward), Is.EqualTo(cosTheta).Within(1e-4f));

            var slowWithTheHook = TetherLaw.SlingshotDirection(Vector3.zero, GamePlane.Right * 0.25f, center, hookedRight,
                radius, clearance);
            Assert.That(Vector3.Dot(slowWithTheHook, GamePlane.Right), Is.EqualTo(sinTheta).Within(1e-4f));

            var slowAgainstTheHook = TetherLaw.SlingshotDirection(Vector3.zero, GamePlane.Right * 0.25f, center, hookedLeft,
                radius, clearance);
            Assert.That(Vector3.Dot(slowAgainstTheHook, GamePlane.Right), Is.EqualTo(-sinTheta).Within(1e-4f));
        }

        [Test]
        public void Slingshot_StaysUnitAndForwardWhenCloserThanTheSafeRadius()
        {
            var center = GamePlane.Forward * 3f;
            var dir = TetherLaw.SlingshotDirection(Vector3.zero, GamePlane.Right * 5f, center, center, 4f, 2f);

            Assert.IsFalse(float.IsNaN(dir.x) || float.IsNaN(dir.y) || float.IsNaN(dir.z));
            Assert.That(dir.magnitude, Is.EqualTo(1f).Within(1e-4f));
            const float sinTheta = 0.96f;
            var cosTheta = Mathf.Sqrt(1f - sinTheta * sinTheta);
            Assert.That(Vector3.Dot(dir, GamePlane.Right), Is.EqualTo(sinTheta).Within(1e-4f));
            Assert.That(Vector3.Dot(dir, GamePlane.Forward), Is.EqualTo(cosTheta).Within(1e-4f));
            Assert.Greater(Vector3.Dot(dir, GamePlane.Forward), 0f);
        }

        [Test]
        public void Slingshot_ReturnsZeroWhenTheShooterAndTargetCoincide()
        {
            var point = new Vector3(3f, -2f, 4f);
            Assert.AreEqual(Vector3.zero,
                TetherLaw.SlingshotDirection(point, GamePlane.Right, point, point + GamePlane.Right, 2f, 1f));

            var sameOnPlane = TetherLaw.SlingshotDirection(new Vector3(1f, 2f, 8f), Vector3.up, new Vector3(1f, 2f, -5f),
                Vector3.zero, 3f, 1f);
            Assert.AreEqual(Vector3.zero, sameOnPlane);
        }

        [Test]
        public void WebThrow_RedirectsTowardCursor_CapsByImpulse_AndFallsBackAwayFromShooter()
        {
            var targetPos = GamePlane.Forward * 10f;
            var cursor = targetPos + GamePlane.Right * 8f;
            var sideways = GamePlane.Forward * 12f;

            var delta = TetherLaw.WebThrowVelocityChange(targetPos, sideways, Vector3.zero, cursor, 30f, 500f, 0f);
            Assert.That(Vector3.Distance(sideways + delta, GamePlane.Right * 30f), Is.LessThan(1e-3f));

            var capped = TetherLaw.WebThrowVelocityChange(targetPos, Vector3.zero, Vector3.zero, cursor, 30f, 2000f, 24000f);
            Assert.That(capped.magnitude, Is.EqualTo(12f).Within(1e-3f));
            Assert.That(Vector3.Dot(capped.normalized, GamePlane.Right), Is.EqualTo(1f).Within(1e-3f));

            var fallback = TetherLaw.WebThrowVelocityChange(targetPos, Vector3.zero, Vector3.zero, targetPos, 20f, 500f, 0f);
            Assert.That(Vector3.Distance(fallback, GamePlane.Forward * 20f), Is.LessThan(1e-3f));

            Assert.AreEqual(Vector3.zero,
                TetherLaw.WebThrowVelocityChange(targetPos, Vector3.zero, Vector3.zero, cursor, 0f, 500f, 24000f));
            Assert.AreEqual(Vector3.zero,
                TetherLaw.WebThrowVelocityChange(targetPos, Vector3.zero, Vector3.zero, cursor, 30f, 0f, 24000f));
        }

        [Test]
        public void WebThrowDirection_AimsAtCursor_AndFallsBackAwayFromShooter()
        {
            var body = GamePlane.Forward * 10f;
            var anchor = Vector3.zero;
            var cursor = body + GamePlane.Right * 8f;

            var toward = TetherLaw.WebThrowDirection(body, anchor, cursor);
            Assert.That(toward.magnitude, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(Vector3.Dot(toward, GamePlane.Right), Is.EqualTo(1f).Within(1e-3f));
            Assert.That(Vector3.Dot(toward, GamePlane.Normal), Is.EqualTo(0f).Within(1e-4f));

            var onBody = TetherLaw.WebThrowDirection(body, anchor, body);
            Assert.That(Vector3.Distance(onBody, GamePlane.Forward), Is.LessThan(1e-3f));

            var onlyOffPlane = TetherLaw.WebThrowDirection(body, anchor, body + GamePlane.Normal * 6f);
            Assert.That(Vector3.Distance(onlyOffPlane, GamePlane.Forward), Is.LessThan(1e-3f));

            Assert.AreEqual(Vector3.zero, TetherLaw.WebThrowDirection(body, body, body));
        }
    }
}
