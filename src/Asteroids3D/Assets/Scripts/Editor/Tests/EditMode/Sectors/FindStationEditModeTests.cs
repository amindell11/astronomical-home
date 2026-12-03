using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class FindStationEditModeTests
    {
        private const string ModStationPath = "Assets/Prefabs/Objectives/Mod Station.prefab";

        [TestCase("Assets/Prefabs/Objectives/Repair Station.prefab")]
        [TestCase(ModStationPath)]
        [TestCase("Assets/Prefabs/Objectives/Armory.prefab")]
        public void ACopiedBody_PointsAtItsOwnParts(string path)
        {
            var module = AssetDatabase.LoadAssetAtPath<GameObject>(path).GetComponent<FindStation>();
            using var serialized = new SerializedObject(module);
            var body = (FindStationBody)serialized.FindProperty("body").objectReferenceValue;
            var copy = Object.Instantiate(body);
            try
            {
                Assert.IsTrue(copy.Zone.transform.IsChildOf(copy.transform), "The copy's zone is its own.");
                Assert.IsTrue(copy.Lit.transform.IsChildOf(copy.transform), "The copy's lit part is its own.");
                Assert.IsTrue(copy.Marker.transform.IsChildOf(copy.Lit.transform), "The copy's marker is under its lit part.");
                Assert.AreNotSame(body.Zone, copy.Zone);
                Assert.AreNotSame(body.Lit, copy.Lit);
                Assert.AreNotSame(body.Marker, copy.Marker);
                Assert.IsTrue(copy.Model.transform.IsChildOf(copy.transform), "The copy's model is under the copy.");
                Assert.AreNotSame(body.Model, copy.Model, "The copy's model is not the authored body's.");
            }
            finally
            {
                Object.DestroyImmediate(copy.gameObject);
            }
        }

        [TestCase(0, false)]
        [TestCase(1, true)]
        [TestCase(2, false)]
        public void PlacingTwoModStations_FailsTheDealCheck_OnlyWhenANonemptyListHasFewerSites(int sites, bool fails)
        {
            var trash = new List<Object>();
            try
            {
                var module = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ModStation>(ModStationPath));
                trash.Add(module.gameObject);
                using (var serialized = new SerializedObject(module))
                {
                    var offsets = serialized.FindProperty("authoredOffsets");
                    offsets.arraySize = sites;
                    for (var i = 0; i < sites; i++)
                        offsets.GetArrayElementAtIndex(i).vector2Value = new Vector2(50f * (i + 1), 0f);
                    serialized.FindProperty("modStations").intValue = 2;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var layout = ScratchDeals.BareLayout(trash);
                layout.SetManifest(Array.Empty<AdoptedShip>(), Array.Empty<SectorSpawner>(), new SectorModule[] { module });

                void Deal() => ScratchDeals.Shipped(0).Restaged(layout);
                if (!fails)
                {
                    Assert.DoesNotThrow(Deal, "An empty list keeps the ring; a full list covers the count.");
                    return;
                }
                var ex = Assert.Throws<InvalidOperationException>(Deal);
                StringAssert.Contains("2 stations of kind Mod", ex.Message);
                StringAssert.Contains("authored site count is 1", ex.Message);
            }
            finally
            {
                foreach (var item in trash)
                    if (item) Object.DestroyImmediate(item);
            }
        }

        [Test]
        public void Shoal_RefusesAThirdModStation_ForItsTwoSites()
        {
            var dealt = ScratchDeals.ShippedRun().InOrder().Single(sector => sector.Faction.id == "shoal");
            var shoal = Object.Instantiate(dealt.Layout);
            try
            {
                using (var serialized = new SerializedObject(shoal.GetComponentInChildren<ModStation>(true)))
                {
                    serialized.FindProperty("modStations").intValue = 3;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var ex = Assert.Throws<InvalidOperationException>(
                    () => SectorRun.Stage(shoal, dealt.Position, dealt.Locale));
                StringAssert.Contains("3 stations of kind Mod", ex.Message);
                StringAssert.Contains("authored site count is 2", ex.Message);
            }
            finally
            {
                Object.DestroyImmediate(shoal.gameObject);
            }
        }
    }
}
