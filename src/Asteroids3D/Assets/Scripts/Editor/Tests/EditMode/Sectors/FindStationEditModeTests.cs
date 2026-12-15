using System;
using System.Collections.Generic;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Stations;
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
    }
}
