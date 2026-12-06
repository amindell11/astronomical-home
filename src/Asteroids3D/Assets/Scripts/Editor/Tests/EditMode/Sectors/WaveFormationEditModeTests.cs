using NUnit.Framework;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Waves;
using Substrate.Sectors.Factions;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    [TestFixture, Category("Sectors")]
    public class WaveFormationEditModeTests
    {
        [Test]
        public void ScreenMatchesOriginalSlots()
        {
            var go = new GameObject();
            try
            {
                var director = go.AddComponent<WaveDirector>();
                var center = new Vector2(3, 4);
                var slots = director.Slots(center, 1f, 5);
                var (points, places) = WaveFormation.Place(center, 1f, new ArrivalRole[5], 55f, 8f, 10f, 14f);
                CollectionAssert.AreEqual(new[] { slots[2], slots[0], slots[1], slots[3], slots[4] }, points);
                CollectionAssert.AreEqual(new[] { 0, -2, -1, 1, 2 }, places);
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void BacklineAndFlanksUseTheirOwnOffsets()
        {
            var roles = new[] { ArrivalRole.Backline, ArrivalRole.FrontScreen, ArrivalRole.FrontScreen,
                ArrivalRole.Flank, ArrivalRole.Flank };
            var (points, places) = WaveFormation.Place(Vector2.zero, 0f, roles, 50f, 8f, 10f, 14f);
            Assert.AreEqual(60f, points[0].magnitude, 0.001f);
            for (var i = 1; i < points.Length; i++) Assert.AreEqual(50f, points[i].magnitude, 0.001f);
            Assert.AreEqual(-18f / 50f, Mathf.Atan2(points[3].y, points[3].x), 0.001f);
            Assert.AreEqual(18f / 50f, Mathf.Atan2(points[4].y, points[4].x), 0.001f);
            CollectionAssert.AreEqual(new[] { 0, -1, 1, -2, 2 }, places);
        }
    }
}
