using Asteroids;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using UI.Hangar.Displays.Range;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    public abstract class RangeSceneFixture
    {
        protected const string RailgunPath = "Assets/Prefabs/Weapons/Railgun.prefab";
        protected const string ScattergunPath = "Assets/Prefabs/Weapons/Scattergun.prefab";

        protected RangeLook look;

        [SetUp]
        public void SetUp()
        {
            look = ScriptableObject.CreateInstance<RangeLook>();
            var data = new SerializedObject(look);
            data.FindProperty("stagingFaction").objectReferenceValue =
                LoadAsset<Object>(HangarConsoleBuilder.RangeFactionPath);
            data.FindProperty("rockDamage").objectReferenceValue = Rock();
            data.FindProperty("rockSpawn").objectReferenceValue =
                LoadAsset<Object>(HangarConsoleBuilder.RangeSpawnPath);
            data.FindProperty("rockFrag").objectReferenceValue =
                LoadAsset<Object>(HangarConsoleBuilder.RangeFragPath);
            data.FindProperty("chaseEngine").objectReferenceValue =
                LoadAsset<Object>(HangarConsoleBuilder.RangeChasePath);
            data.FindProperty("pursuerGun").objectReferenceValue = Pursuer();
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        [TearDown]
        public void TearDown()
        {
            if (look) Object.DestroyImmediate(look);
        }

        protected static WeaponComponent Load(string path)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>(path);
            Assert.IsTrue(weapon, path);
            return weapon;
        }

        private static Lasers Pursuer()
        {
            var prefab = LoadAsset<GameObject>(HangarConsoleBuilder.RangePursuerPath);
            var gun = prefab.GetComponent<Lasers>();
            Assert.IsTrue(gun, HangarConsoleBuilder.RangePursuerPath);
            return gun;
        }

        private static AsteroidDamage Rock()
        {
            var prefab = LoadAsset<GameObject>(HangarConsoleBuilder.RangeRockPath);
            var damage = prefab.GetComponent<AsteroidDamage>();
            Assert.IsTrue(damage, HangarConsoleBuilder.RangeRockPath);
            return damage;
        }

        private static T LoadAsset<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsTrue(asset, path);
            return asset;
        }
    }
}
