using Combat.Projectiles.Visual;
using Combat.Weapons;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Tests.EditMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public sealed class CannonVisualWiringEditModeTests
    {
        private const string CannonPath = "Assets/Prefabs/Weapons/Cannon.prefab";
        private const string BastionCannonPath = "Assets/Prefabs/Weapons/Enemies/Bastion/BastionHeavyCannon.prefab";
        private const string SlugPath = "Assets/Prefabs/Weapons/Projectiles/CannonSlug.prefab";
        private const string BastionSlugPath = "Assets/Prefabs/Weapons/Projectiles/Enemies/BastionCannonSlug.prefab";
        private const string BastionBossSlugPath = "Assets/Prefabs/Weapons/Projectiles/Enemies/BastionBossCannonSlug.prefab";
        private const string SlugMaterialPath = "Assets/Visuals/Gameplay/CannonSlug/CannonSlug.mat";

        [Test]
        public void Cannons_WireMuzzleFlashToCannonMuzzle()
        {
            AssertMuzzle(CannonPath);
            AssertMuzzle(BastionCannonPath);
        }

        [Test]
        public void Slugs_WireCannonSlugVisual_AndCannonImpact()
        {
            AssertSlug(SlugPath);
            AssertSlug(BastionSlugPath);
            AssertSlug(BastionBossSlugPath);
        }

        [Test]
        [Category("RequiresLfsPng")]
        public void CannonSlugMaterial_UsesDrawnPaintMaps()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SlugMaterialPath);
            Assert.IsNotNull(material, SlugMaterialPath);
            Assert.AreEqual("Astronomical/Drawn/Paint", material.shader.name);
            foreach (var property in new[] { "_BaseMap", "_PaintInkMap", "_PaintLightMap", "_PaintShadowMap", "_EmissionMap" })
                Assert.IsNotNull(material.GetTexture(property), $"{SlugMaterialPath} {property}");
        }

        private static void AssertMuzzle(string path)
        {
            var gun = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(gun, path);
            var muzzle = gun.GetComponent<WeaponMuzzleVfx>();
            Assert.IsNotNull(muzzle, $"{path} carries WeaponMuzzleVfx");
            var effect = new SerializedObject(muzzle).FindProperty("muzzleEffect").objectReferenceValue as PooledVFX;
            Assert.IsNotNull(effect, $"{path} muzzle flash");
            Assert.AreEqual("CannonMuzzle", effect.name);
        }

        private static void AssertSlug(string path)
        {
            var slug = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            Assert.IsNotNull(slug, path);
            Assert.IsNull(slug.GetComponent<LaserVisual>(), $"{path} still carries LaserVisual");
            var visual = slug.GetComponent<CannonSlugVisual>();
            Assert.IsNotNull(visual, $"{path} carries CannonSlugVisual");
            var serialized = new SerializedObject(visual);
            Assert.IsNotNull(serialized.FindProperty("slugPivot").objectReferenceValue, $"{path} slug pivot");
            Assert.IsNotNull(serialized.FindProperty("bowShockRenderer").objectReferenceValue, $"{path} bow shock");
            Assert.IsNotNull(serialized.FindProperty("pressureHoops").objectReferenceValue, $"{path} pressure hoops");

            var hit = slug.GetComponent<ProjectileHitVfx>();
            Assert.IsNotNull(hit, $"{path} carries ProjectileHitVfx");
            var hitSerialized = new SerializedObject(hit);
            var effect = hitSerialized.FindProperty("hitEffect").objectReferenceValue as GameObject;
            Assert.IsNotNull(effect, $"{path} impact");
            Assert.AreEqual("CannonImpact", effect.name);
            Assert.IsTrue(hitSerialized.FindProperty("alignWithProjectile").boolValue, $"{path} impact aligns with the slug");
        }
    }
}
