using NUnit.Framework;
using Substrate.Sectors.Elements.Waves;
using Substrate.Sectors.Factions;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    [TestFixture, Category("Sectors")]
    public class WaveFormationEditModeTests
    {
        [Test]
        public void BacklineAndFlanksUseTheirOwnOffsets()
        {
            var roles = new[] { ArrivalRole.Backline, ArrivalRole.FrontScreen, ArrivalRole.FrontScreen,
                ArrivalRole.Flank, ArrivalRole.Flank };
            var (points, places) = WaveFormation.Place(Vector2.zero, 0f, roles, 50f, 8f, 10f, 14f);
            Assert.AreEqual(60f, points[0].x, 0.001f, "The leader arrives on the bearing.");
            for (var i = 1; i < points.Length; i++) Assert.AreEqual(50f, points[i].magnitude, 0.001f);
            Assert.AreEqual(8f, Vector2.Angle(points[1], points[2]) * Mathf.Deg2Rad * 50f, 0.01f, "Screens sit a spread apart.");
            Assert.AreEqual(-18f / 50f, Mathf.Atan2(points[3].y, points[3].x), 0.001f);
            Assert.AreEqual(18f / 50f, Mathf.Atan2(points[4].y, points[4].x), 0.001f);
            CollectionAssert.AreEqual(new[] { 0, -1, 1, -2, 2 }, places);
        }
    }
}
