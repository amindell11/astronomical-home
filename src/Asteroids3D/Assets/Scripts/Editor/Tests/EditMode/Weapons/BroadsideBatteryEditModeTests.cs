using Combat.Weapons.Broadside;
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

            var battery = ship.BroadsidePrefab;
            Assert.IsNotNull(battery, $"{ElitePath} wires a BroadsideBattery kit prefab");
            Assert.IsNotNull(battery.GetComponent<BroadsideTelegraphVisual>(),
                $"{ElitePath} broadside kit carries BroadsideTelegraphVisual");

            using var serialized = new SerializedObject(battery);
            AssertSide(serialized.FindProperty("portMuzzles"), "port");
            AssertSide(serialized.FindProperty("starboardMuzzles"), "starboard");

            var slug = serialized.FindProperty("projectilePrefab").objectReferenceValue;
            Assert.IsNotNull(slug, $"{ElitePath} slug prefab");
            Assert.That(AssetDatabase.GetAssetPath(slug), Does.EndWith("BastionBroadsideSlug.prefab"));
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
