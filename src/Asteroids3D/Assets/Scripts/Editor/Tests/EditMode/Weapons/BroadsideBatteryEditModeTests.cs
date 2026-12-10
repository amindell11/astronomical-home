using Combat.Weapons;
using NUnit.Framework;
using Ships;
using UnityEditor;

namespace Tests.EditMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public sealed class BroadsideBatteryEditModeTests
    {
        private const string ElitePath = "Assets/Prefabs/Ships/BulwarkElite.prefab";

        [Test]
        public void BulwarkElite_CarriesAFourGunBroadsideWiredToTheBastionSlug()
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(ElitePath);
            Assert.IsNotNull(ship, ElitePath);

            var battery = ship.GetComponent<BroadsideBattery>();
            Assert.IsNotNull(battery, $"{ElitePath} carries BroadsideBattery");
            Assert.IsNotNull(ship.GetComponent<BroadsideTelegraphVisual>(),
                $"{ElitePath} carries BroadsideTelegraphVisual");

            using var serialized = new SerializedObject(battery);
            AssertSide(serialized.FindProperty("portMuzzles"), "port");
            AssertSide(serialized.FindProperty("starboardMuzzles"), "starboard");

            var slug = serialized.FindProperty("projectilePrefab").objectReferenceValue;
            Assert.IsNotNull(slug, $"{ElitePath} slug prefab");
            Assert.That(AssetDatabase.GetAssetPath(slug), Does.EndWith("BastionBroadsideSlug.prefab"));
        }

        [TestCase("Assets/Prefabs/Ships/Bulwark.prefab")]
        [TestCase("Assets/Prefabs/Ships/ValisElite.prefab")]
        [TestCase("Assets/Prefabs/Ships/NightshadeElite.prefab")]
        public void Hull_HasNoBroadsideBattery(string path)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(path);
            Assert.IsNotNull(ship, path);
            Assert.IsNull(ship.GetComponent<BroadsideBattery>(), path);
        }

        private static void AssertSide(SerializedProperty muzzles, string side)
        {
            Assert.IsNotNull(muzzles, side);
            Assert.AreEqual(4, muzzles.arraySize, side);
            for (var i = 0; i < muzzles.arraySize; i++)
                Assert.IsNotNull(muzzles.GetArrayElementAtIndex(i).objectReferenceValue, $"{side} muzzle {i}");
        }
    }
}
