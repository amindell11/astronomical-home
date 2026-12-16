#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat;
using Combat.Projectiles;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Damage;
using NUnit.Framework;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons
{
    /// <summary>With Bank shot held, a laser bolt turns off the first asteroid it meets, unharmed, and dies on the next.</summary>
    [Category("Weapons")]
    public class LaserBankShotPlayModeTests : PlayModeWorldFixture
    {
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string BankShotPath = "Assets/Settings/Weapons/Mods/Behaviours/BankShot.asset";
        private const float SlabThickness = 2f;

        private readonly List<GameObject> spawned = new();

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public Ships.Registry.ShipId Id => Ships.Registry.ShipId.Invalid;
            public float ShotDamageScale { get; set; } = 1f;
        }

        private sealed class DamageRecorder : MonoBehaviour, IDamageable
        {
            public float Total { get; private set; }

            public float TakeDamage(in DamageInfo hit)
            {
                Total += hit.Amount;
                return 0f;
            }

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        private Lasers MountLasers(bool bankShot)
        {
            var ship = new GameObject("Shooter") { layer = LayerIds.Ship };
            spawned.Add(ship);
            ship.transform.SetPositionAndRotation(Vector3.zero, GamePlane.Rotation);
            ship.AddComponent<StubShooter>();
            var lasers = Object.Instantiate(TestAssets.Load<Lasers>(LasersPath), ship.transform);
            if (bankShot)
                lasers.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(BankShotPath) });
            return lasers;
        }

        private DamageRecorder CreateRock(Vector3 position)
        {
            var go = new GameObject("Rock") { layer = LayerIds.Asteroid };
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<SphereCollider>().radius = 1f;
            var rock = go.AddComponent<DamageRecorder>();
            DamageableColliderRegistration.Register(rock);
            return rock;
        }

        private void CreateSlab(Vector3 centre, Vector3 face)
        {
            var go = new GameObject("Slab") { layer = LayerIds.Asteroid };
            spawned.Add(go);
            go.transform.SetPositionAndRotation(centre, Quaternion.LookRotation(GamePlane.Normal, face));
            go.AddComponent<BoxCollider>().size = new Vector3(10f, SlabThickness, 4f);
            DamageableColliderRegistration.Register(go.AddComponent<DamageRecorder>());
        }

        private static IEnumerator Fly(Component bolt, int steps)
        {
            for (var step = 0; step < steps && bolt.gameObject.activeSelf; step++)
                yield return new WaitForFixedUpdate();
        }

        [UnityTest]
        public IEnumerator BankShot_TurnsTheBoltOffTheFirstRock_AndTheNextOneStopsIt()
        {
            var lasers = MountLasers(bankShot: true);
            var first = CreateRock(lasers.FireOrigin + lasers.FireDirection * 6f);
            Physics.SyncTransforms();

            var aim = lasers.FireDirection;
            var bolt = lasers.Fire(first.transform.position, Projectiles);
            var body = bolt.GetComponent<Rigidbody>();
            for (var step = 0; step < 60 && Vector3.Dot(body.linearVelocity, aim) > 0f; step++)
                yield return new WaitForFixedUpdate();

            Assert.IsTrue(bolt.gameObject.activeSelf, "the bolt survives the bank");
            Assert.Less(Vector3.Dot(body.linearVelocity, aim), 0f, "a head-on bank sends it back the way it came");
            Assert.Less(Vector3.Dot(bolt.transform.up, aim), 0f, "the bolt faces its new heading");
            Assert.AreEqual(0f, first.Total, "the bank does not hurt the rock");
            Assert.IsTrue(((Laser)bolt).HasBanked, "the bolt shows it has banked");

            var second = CreateRock(lasers.FireOrigin - lasers.FireDirection * 6f);
            Physics.SyncTransforms();
            yield return Fly(bolt, 60);

            Assert.IsFalse(bolt.gameObject.activeSelf, "it banks only once");
            Assert.Greater(second.Total, 0f);
        }

        // The second reach starts the bolt just inside the slab.
        [UnityTest]
        public IEnumerator BankShot_OffTheFarEndOfALongRock_LeavesTheSideItHit([Values(6f, -0.3f)] float reach)
        {
            var lasers = MountLasers(bankShot: true);
            var aim = lasers.FireDirection;
            var along = Quaternion.AngleAxis(45f, GamePlane.Normal) * aim;
            var face = Quaternion.AngleAxis(135f, GamePlane.Normal) * aim;
            var struck = lasers.FireOrigin + aim * reach;
            CreateSlab(struck - along * 3f - face * (SlabThickness * 0.5f), face);
            Physics.SyncTransforms();

            var bolt = (Laser)lasers.Fire(struck, Projectiles);
            var deepest = 0f;
            var banked = false;
            for (var step = 0; step < 20 && bolt.gameObject.activeSelf; step++)
            {
                yield return new WaitForFixedUpdate();
                deepest = Mathf.Min(deepest, Vector3.Dot(bolt.transform.position - struck, face));
                banked |= bolt.HasBanked;
            }

            Assert.Greater(deepest, -SlabThickness, "the bolt never comes out of the far side");
            Assert.IsTrue(banked, "the slab turns the bolt");
            Assert.Greater(Vector3.Dot(bolt.transform.position - struck, face), 1f, "it flies off on the side it came from");
        }

        [UnityTest]
        public IEnumerator BankShot_ABankedHitHurtsMoreThanAStraightOne_ByTheSameAmountWhateverTheShotBonus()
        {
            var dealt = new List<float>();
            foreach (var shotBonus in new[] { 1f, 2f })
            foreach (var bankShot in new[] { false, true })
            {
                var lasers = MountLasers(bankShot);
                lasers.GetComponentInParent<StubShooter>().ShotDamageScale = shotBonus;
                var ahead = CreateRock(lasers.FireOrigin + lasers.FireDirection * 6f);
                var behind = CreateRock(lasers.FireOrigin - lasers.FireDirection * 6f);
                Physics.SyncTransforms();
                yield return Fly(lasers.Fire(ahead.transform.position, Projectiles), 120);
                dealt.Add(bankShot ? behind.Total : ahead.Total);
                Object.DestroyImmediate(ahead.gameObject);
                Object.DestroyImmediate(behind.gameObject);
            }

            var gain = dealt[1] - dealt[0];
            Assert.Greater(dealt[0], 0f, "the straight bolt lands");
            Assert.Greater(gain, 0f, "a banked bolt hits harder");
            Assert.Greater(dealt[2], dealt[0], "the shot bonus counts");
            Assert.AreEqual(gain, dealt[3] - dealt[2], 1e-3f, "banking does not scale the shot bonus up");
        }
    }
}
#endif
