using System.Linq;
using NUnit.Framework;
using Substrate.Sectors.Elements.Phases;
using UnityEditor;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class BeaconCacheEditModeTests
    {
        [TestCase(3, 1f, .1f, 0)]
        [TestCase(3, 1f, .3f, 1)]
        [TestCase(3, 1f, .6f, 2)]
        [TestCase(3, 1f, .8f, -1)]
        [TestCase(3, 1f, 1f, -1)]
        [TestCase(0, 1f, .2f, -1, Description = "A ship no bonus fits still gets the patch.")]
        [TestCase(2, 0f, 1f, 1, Description = "At zero weight the patch never comes up.")]
        public void TheRoll_WeighsEachFittingBonusAndTheHullPatchAlike(int bonuses, float hullWeight, float roll, int picked) =>
            Assert.AreEqual(picked, BeaconCache.Pick(bonuses, hullWeight, roll), "-1 is the patch.");

        [Test]
        public void EveryBonusACacheCanRoll_HasACompanionLineKey()
        {
            var bonuses = AssetDatabase.FindAssets($"t:{nameof(BeaconCacheFeelProfile)}")
                .Select(AssetDatabase.GUIDToAssetPath)
                .SelectMany(path => AssetDatabase.LoadAssetAtPath<BeaconCacheFeelProfile>(path).bonuses)
                .ToArray();
            Assert.IsNotEmpty(bonuses);
            foreach (var bonus in bonuses)
                Assert.DoesNotThrow(() => BeaconCache.KeyOf(bonus), bonus.name);
        }
    }
}
