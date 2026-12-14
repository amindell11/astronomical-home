using Combat.Projectiles.Visual;
using Combat.Weapons;
using Combat.Weapons.Tells;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public sealed class ScattergunVisualWiringEditModeTests
    {
        private const string GunPath = "Assets/Prefabs/Weapons/Scattergun.prefab";
        private const string ShoalGunPath = "Assets/Prefabs/Weapons/Enemies/Shoal/ShoalScattergun.prefab";
        private const string PelletPath = "Assets/Prefabs/Weapons/Projectiles/ScatterPellet.prefab";
        private const string ShoalPelletPath = "Assets/Prefabs/Weapons/Projectiles/Enemies/ShoalScatterPellet.prefab";
        private const string FlakMaterialPath = "Assets/Visuals/Gameplay/ScatterFlak/ScatterFlak.mat";

        [Test]
        public void Scatterguns_WireMuzzleFlashAndStoppingSpark()
        {
            AssertGun(GunPath);
            AssertGun(ShoalGunPath);
        }

        [Test]
        public void Pellets_WireScatterFlakVisual_AndScatterImpact()
        {
            AssertPellet(PelletPath);
            AssertPellet(ShoalPelletPath);
        }

        [Test]
        [Category("RequiresLfsPng")]
        public void ScatterFlakMaterial_UsesDrawnPaintMaps()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(FlakMaterialPath);
            Assert.IsNotNull(material, FlakMaterialPath);
            Assert.AreEqual("Astronomical/Drawn/Paint", material.shader.name);
            foreach (var property in new[] { "_BaseMap", "_PaintInkMap", "_PaintLightMap", "_PaintShadowMap", "_EmissionMap" })
                Assert.IsNotNull(material.GetTexture(property), $"{FlakMaterialPath} {property}");
        }

        private static void AssertGun(string path)
        {
            var gun = AssetDatabase.LoadMainAssetAtPath(path) as GameObject;
            Assert.IsNotNull(gun, path);
            var muzzle = gun.GetComponent<WeaponMuzzleVfx>();
            Assert.IsNotNull(muzzle, $"{path} carries WeaponMuzzleVfx");
            var effect = new SerializedObject(muzzle).FindProperty("muzzleEffect").objectReferenceValue as PooledVFX;
            Assert.IsNotNull(effect, $"{path} muzzle flash");
            Assert.AreEqual("ScatterMuzzle", effect.name);

            var tell = gun.GetComponent<StoppingPowerTell>();
            Assert.IsNotNull(tell, $"{path} carries StoppingPowerTell");
            var spark = new SerializedObject(tell).FindProperty("spark").objectReferenceValue as GameObject;
            Assert.IsNotNull(spark, $"{path} stopping spark");
            Assert.AreEqual("ScatterImpact", spark.name);
        }

        private static void AssertPellet(string path)
        {
            var pellet = AssetDatabase.LoadMainAssetAtPath(path) as GameObject;
            Assert.IsNotNull(pellet, path);
            Assert.IsNull(pellet.GetComponent<LaserVisual>(), $"{path} still carries LaserVisual");
            var visual = pellet.GetComponent<ScatterFlakVisual>();
            Assert.IsNotNull(visual, $"{path} carries ScatterFlakVisual");
            var serialized = new SerializedObject(visual);
            Assert.IsNotNull(serialized.FindProperty("chunkPivot").objectReferenceValue, $"{path} chunk pivot");
            Assert.IsNotNull(serialized.FindProperty("chunkMeshFilter").objectReferenceValue, $"{path} chunk mesh");
            Assert.IsNotNull(serialized.FindProperty("streakRenderer").objectReferenceValue, $"{path} streak");

            var variants = serialized.FindProperty("chunkVariants");
            Assert.AreEqual(3, variants.arraySize, $"{path} chunk variant count");
            var expected = new[] { "FlakChunkA", "FlakChunkB", "FlakChunkC" };
            for (var i = 0; i < expected.Length; i++)
            {
                var mesh = variants.GetArrayElementAtIndex(i).objectReferenceValue as Mesh;
                Assert.IsNotNull(mesh, $"{path} chunk variant {i}");
                Assert.AreEqual(expected[i], mesh.name, $"{path} chunk variant {i}");
            }

            var hit = pellet.GetComponent<ProjectileHitVfx>();
            Assert.IsNotNull(hit, $"{path} carries ProjectileHitVfx");
            var hitSerialized = new SerializedObject(hit);
            var effect = hitSerialized.FindProperty("hitEffect").objectReferenceValue as GameObject;
            Assert.IsNotNull(effect, $"{path} impact");
            Assert.AreEqual("ScatterImpact", effect.name);
            Assert.IsTrue(hitSerialized.FindProperty("alignWithProjectile").boolValue, $"{path} impact aligns with the pellet");
        }
    }
}
