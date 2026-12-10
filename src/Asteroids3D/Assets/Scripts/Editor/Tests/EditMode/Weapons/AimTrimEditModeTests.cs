using Combat.Weapons;
using NUnit.Framework;
using Substrate;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    [Category("Weapons")]
    public sealed class AimTrimEditModeTests
    {
        [Test]
        public void TrimLimitDegrees_IsZeroAtTheHull_HalfAtTwoRadii_AndFullAtThree()
        {
            const float radius = 4f;
            Assert.AreEqual(0f, AimTrim.TrimLimitDegrees(0f, radius), 1e-4f);
            Assert.AreEqual(0f, AimTrim.TrimLimitDegrees(radius, radius), 1e-4f);
            Assert.AreEqual(AimTrim.MaxDegrees * 0.5f, AimTrim.TrimLimitDegrees(radius * 2f, radius), 1e-4f);
            Assert.AreEqual(AimTrim.MaxDegrees, AimTrim.TrimLimitDegrees(radius * 3f, radius), 1e-4f);
            Assert.AreEqual(AimTrim.MaxDegrees, AimTrim.TrimLimitDegrees(radius * 5f, radius), 1e-4f);
        }

        [Test]
        public void TrimYawDegrees_MatchesInsideTheCone_AndClampsContinuouslyOutside()
        {
            var origin = Vector3.zero;
            var nose = GamePlane.Forward;
            Assert.AreEqual(1f, Yaw(1f), 1e-3f);
            Assert.AreEqual(-1f, Yaw(-1f), 1e-3f);
            Assert.AreEqual(AimTrim.MaxDegrees, Yaw(AimTrim.MaxDegrees), 1e-3f);
            Assert.AreEqual(-AimTrim.MaxDegrees, Yaw(-AimTrim.MaxDegrees), 1e-3f);
            Assert.AreEqual(AimTrim.MaxDegrees, Yaw(2f), 1e-3f);
            Assert.AreEqual(AimTrim.MaxDegrees, Yaw(10f), 1e-3f);
            Assert.AreEqual(-AimTrim.MaxDegrees, Yaw(-2f), 1e-3f);
            Assert.AreEqual(-AimTrim.MaxDegrees, Yaw(-10f), 1e-3f);

            float Yaw(float degrees) => AimTrim.TrimYawDegrees(nose, origin,
                origin + Quaternion.AngleAxis(degrees, GamePlane.Normal) * nose * 40f, shipRadius: 1f);
        }
    }
}
