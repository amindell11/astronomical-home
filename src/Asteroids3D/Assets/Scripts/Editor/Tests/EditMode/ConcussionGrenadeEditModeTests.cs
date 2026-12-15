using Combat.Projectiles;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Weapons")]
    public class ConcussionGrenadeEditModeTests
    {
        [Test]
        public void Falloff_IsFullAtCenter_ZeroAtMaxRadius_LinearBetween()
        {
            Assert.AreEqual(1f, ConcussionWave.Falloff(0f, 12f, 1f), 0.0001f);
            Assert.AreEqual(0.5f, ConcussionWave.Falloff(6f, 12f, 1f), 0.0001f);
            Assert.AreEqual(0f, ConcussionWave.Falloff(12f, 12f, 1f), 0.0001f);
            Assert.AreEqual(0f, ConcussionWave.Falloff(20f, 12f, 1f), 0.0001f, "Past the rim the blast does nothing.");
            Assert.AreEqual(0f, ConcussionWave.Falloff(1f, 0f, 1f), 0.0001f, "A wave with no reach does nothing.");
            Assert.Greater(ConcussionWave.Falloff(6f, 12f, 0.5f), 0.5f, "Below 1 holds the curve up toward the rim.");
            Assert.Less(ConcussionWave.Falloff(6f, 12f, 2f), 0.5f, "Above 1 concentrates it at the center.");
        }

        [Test]
        public void ChargePrefab_ProximityFuseReachesPastTheHitbox_WithoutBeingACollider()
        {
            var charge = AssetDatabase.LoadAssetAtPath<Grenade>("Assets/Prefabs/Weapons/Projectiles/GrenadeCharge.prefab");
            Assert.IsNotNull(charge, "The charge prefab loads.");

            var colliders = charge.GetComponentsInChildren<Collider>(true);
            Assert.AreEqual(1, colliders.Length,
                "The shootable hitbox is the charge's only collider: a proximity collider would be something shots hit.");
            var hitbox = (SphereCollider)colliders[0];
            Assert.Greater(charge.proximityRadius, hitbox.radius * charge.transform.lossyScale.x,
                "The proximity fuse reaches past the hitbox.");
            Assert.Greater(charge.armingTime, 0f, "The charge arms after launch, not on it.");
        }
    }
}
