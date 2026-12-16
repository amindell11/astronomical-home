using System.Reflection;
using Tests.Common;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    [TestFixture]
    [Category("Weapons")]
    public class GunRoleEditModeTests
    {
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";

        [Test]
        public void CanFire_SteadyReadyConditions_AllocatesNothing()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Lasers>(LasersPath);
            Assert.IsNotNull(prefab, LasersPath);
            var lasers = Object.Instantiate(prefab);
            try
            {
                Wake(lasers);
                Assert.IsTrue(lasers.GetComponent<Cooldown>().CanFire());
                Assert.IsTrue(lasers.GetComponent<Heat>().CanFire());
                var ready = true;
                Assert.AreEqual(0, AllocationProbe.LowestBatchCount(() => ready &= lasers.CanFire()),
                    "repeated ready checks must not allocate");
                Assert.IsTrue(ready);
            }
            finally
            {
                Object.DestroyImmediate(lasers.gameObject);
            }
        }

        private static void Wake(Lasers lasers) =>
            typeof(Lasers).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(lasers, null);
    }
}
