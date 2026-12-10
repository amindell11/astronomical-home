using Asteroids;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate.Sectors.Factions;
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
        protected const string ShooterPath = "Assets/Prefabs/Ships/Vanguard.prefab";

        protected RangeLook look;
        protected Ship shooter;

        private Faction pictureFaction;
        private Ship pictureMinion;
        private EngineModule pictureEngine;
        private GameObject pictureGun;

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
            shooter = LoadAsset<Ship>(ShooterPath);
        }

        [TearDown]
        public void TearDown()
        {
            if (look) Object.DestroyImmediate(look);
            if (pictureFaction) Object.DestroyImmediate(pictureFaction);
            if (pictureMinion) Object.DestroyImmediate(pictureMinion.gameObject);
            if (pictureEngine) Object.DestroyImmediate(pictureEngine);
            if (pictureGun) Object.DestroyImmediate(pictureGun);
        }

        protected void UsePictureMinion()
        {
            pictureFaction = Object.Instantiate(LoadAsset<Faction>(HangarConsoleBuilder.RangeFactionPath));
            pictureMinion = Object.Instantiate(pictureFaction.minion.ship);
            pictureEngine = ScriptableObject.CreateInstance<EngineModule>();
            pictureEngine.linearDrag = 0.3f;
            pictureMinion.engine = pictureEngine;
            pictureMinion.maxHealth = 36f;
            pictureMinion.mass = 650f;
            pictureMinion.shield = null;
            pictureFaction.minion.ship = pictureMinion;

            var data = new SerializedObject(look);
            data.FindProperty("stagingFaction").objectReferenceValue = pictureFaction;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        protected T PictureGun<T>(string path) where T : WeaponComponent
        {
            var gun = (T)Object.Instantiate(Load(path));
            pictureGun = gun.gameObject;
            return gun;
        }

        protected internal static void SetAuthored(Object target, string property, float value)
        {
            using var data = new SerializedObject(target);
            data.FindProperty(property).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        protected internal static void SetAuthored(Object target, string property, int value)
        {
            using var data = new SerializedObject(target);
            data.FindProperty(property).intValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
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
