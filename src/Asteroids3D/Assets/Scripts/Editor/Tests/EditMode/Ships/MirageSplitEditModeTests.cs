using Combat.Projectiles;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Mods;
using Substrate;
using Substrate.Sectors.Elements.Elites;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Ships
{
    [TestFixture]
    [Category("Ships")]
    public class MirageSplitEditModeTests
    {
        private const string ModPath = "Assets/Settings/Ships/Keystones/Mods/MirageSplit.asset";
        private const string KitPath = "Assets/Prefabs/Keystones/Nightshade_Stealth.prefab";
        private const string OtherKitPath = "Assets/Prefabs/Keystones/Vanguard_Dash.prefab";
        private const string PoolPath = "Assets/Settings/Weapons/Mods/LullMods.asset";
        private const string ElitePath = "Assets/Settings/Ships/Elites/VeilElite.asset";
        private const string BlastPath = "Assets/Prefabs/Weapons/Projectiles/IonBlast.prefab";

        [Test]
        public void MirageSplit_LandsOnNightshade_StaysOutOfTheLullPool_AndTheVeilEliteCarriesIt()
        {
            var mod = AssetDatabase.LoadAssetAtPath<KeystoneMod>(ModPath);
            Assert.That(mod, Is.Not.Null, ModPath);

            var kit = AssetDatabase.LoadAssetAtPath<Stealth>(KitPath);
            var other = AssetDatabase.LoadAssetAtPath<Keystone>(OtherKitPath);
            Assert.That(kit, Is.Not.Null, KitPath);
            Assert.That(other, Is.Not.Null, OtherKitPath);
            Assert.That(mod.LandsOn(kit), Is.True, "Mirage split lands on Nightshade's stealth kit");
            Assert.That(mod.LandsOn(other), Is.False, "Mirage split does not land on another ship's kit");

            var pool = AssetDatabase.LoadAssetAtPath<LullModPool>(PoolPath);
            Assert.That(pool, Is.Not.Null, PoolPath);
            Assert.That(System.Array.IndexOf(pool.mods, mod), Is.LessThan(0), "Mirage split is not a lull offer");

            using var kitData = new SerializedObject(kit);
            Assert.That(kitData.FindProperty("mirageSplit").objectReferenceValue, Is.SameAs(mod),
                "Nightshade_Stealth.mirageSplit");
            var decoy = kitData.FindProperty("decoyPrefab").objectReferenceValue as CloakDecoy;
            var blast = kitData.FindProperty("decoyIonBlastPrefab").objectReferenceValue as IonBlast;
            Assert.That(decoy, Is.Not.Null, "Nightshade_Stealth.decoyPrefab");
            Assert.That(blast, Is.Not.Null, "Nightshade_Stealth.decoyIonBlastPrefab");
            Assert.That(AssetDatabase.GetAssetPath(decoy), Does.EndWith("CloakDecoy.prefab"));
            Assert.That(AssetDatabase.GetAssetPath(blast), Is.EqualTo(BlastPath));

            var body = decoy.GetComponent<Rigidbody>();
            var sphere = decoy.GetComponent<SphereCollider>();
            Assert.That(body, Is.Not.Null, "CloakDecoy.prefab needs a Rigidbody on the root");
            Assert.That(body.isKinematic, Is.True);
            Assert.That(body.useGravity, Is.False);
            Assert.That(sphere, Is.Not.Null, "CloakDecoy.prefab needs a SphereCollider on the root");
            Assert.That(sphere.isTrigger, Is.True);
            Assert.That(decoy.gameObject.layer, Is.EqualTo(LayerIds.Ship), "the decoy sits on the Ship layer");
            Assert.That(decoy.GetComponent<Ship>(), Is.Null, "the decoy is not a ship");

            var elite = AssetDatabase.LoadAssetAtPath<EliteProfile>(ElitePath);
            Assert.That(elite, Is.Not.Null, ElitePath);
            Assert.That(System.Array.IndexOf(elite.Mods, mod), Is.GreaterThanOrEqualTo(0),
                "VeilElite.mods lists Mirage split");
        }
    }
}
