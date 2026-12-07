#if UNITY_EDITOR
using Ships.Mods;
using Ships.Status;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Ships.Command;
using Ships.Weapons;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons.FireOrigins
{
    [Category("Weapons")]
    public class WeaponFireOriginPlayModeTests : PlayModeWorldFixture
    {
        private const string WeaponsPath = "Assets/Prefabs/Weapons/";
        private const int ShotTimeoutSteps = 100;

        private static readonly Vector3 Ahead = GamePlane.PlanePointToWorld(new Vector2(0f, 20f));

        private readonly List<GameObject> spawned = new();

        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [TestCase("Lasers", FirePattern.Single)]
        [TestCase("TurboLasers", FirePattern.Volley)]
        [TestCase("Rippers", FirePattern.Alternating)]
        [TestCase("Railgun", FirePattern.Single)]
        [TestCase("Missiles", FirePattern.Single)]
        [TestCase("Grenades", FirePattern.Single)]
        public void Prefab_AuthorsItsFirePattern(string weapon, FirePattern pattern)
        {
            Assert.That(Prefab(weapon).FirePattern, Is.EqualTo(pattern));
        }

        [Test]
        public void Rippers_AuthorIntervalCapacityAndReload()
        {
            var rippers = (Rippers)Prefab("Rippers");
            Assert.That(rippers.ShotsPerSecond.Value, Is.EqualTo(1f / 0.068f).Within(1e-4f));
            Assert.That(rippers.Rounds.MaxAmmo, Is.EqualTo(40));
            Assert.That(rippers.Rounds.ReloadTime, Is.EqualTo(1.5f));
        }

        [Test]
        public void TurboLasers_StartAtTheirColdFireInterval()
        {
            var lasers = (Lasers)Prefab("TurboLasers");
            Assert.That(lasers.ShotsPerSecond.Value, Is.EqualTo(1f / 0.18f).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator Lasers_FireEveryShotFromTheCentre() =>
            ShotsLeaveFrom("Lasers", "Centre", "Centre", "Centre");

        [UnityTest]
        public IEnumerator Rippers_AlternateLeftAndRight_OneSlugOneRoundOneEvent()
        {
            var controller = NewRig(Prefab("Rippers"));
            controller.gameObject.SetActive(true);
            var rippers = (Rippers)controller.Primary;
            var fireEvents = new List<Vector3>();
            rippers.OnFire += () => fireEvents.Add(rippers.firePoint.position);
            var sides = new[] { "Left", "Right", "Left" };

            for (var shot = 0; shot < sides.Length; shot++)
            {
                yield return UntilFirable(rippers);
                var rounds = rippers.Rounds.AmmoCount;
                var socket = SocketPosition(controller, sides[shot]);
                var before = Live();
                Assert.That(rippers.Fire(Ahead, Projectiles), Is.Not.Null, $"Rippers refused shot {shot}.");
                var slugs = Live().Except(before).ToList();

                Assert.That(slugs, Has.Count.EqualTo(1), "one slug per event");
                Assert.That(Vector3.Distance(slugs[0].transform.position, socket), Is.LessThan(1e-4f),
                    $"shot {shot} leaves from {sides[shot]}");
                Assert.That(rippers.Rounds.AmmoCount, Is.EqualTo(rounds - 1), "one round per event");
                Assert.That(fireEvents.Count, Is.EqualTo(shot + 1), "one fire event per shot");
                Assert.That(Vector3.Distance(fireEvents[shot], socket), Is.LessThan(1e-4f),
                    $"shot {shot} sounds at {sides[shot]}");
            }
        }

        [UnityTest]
        public IEnumerator TurboLasers_FireBothSidesEveryShot_OnOneHeatChargeAndOneFireEvent()
        {
            var controller = NewRig(Prefab("TurboLasers"));
            controller.gameObject.SetActive(true);
            controller.Initialize(() => default, new StatusEffects(), new Turret());
            var lasers = (Lasers)controller.Primary;
            var fireEvents = new List<Vector3>();
            lasers.OnFire += () => fireEvents.Add(lasers.firePoint.position);
            var centre = SocketPosition(controller, "Centre");

            Assert.That(Vector3.Distance(controller.Context.Sight(WeaponSlot.Primary).FirePoint, centre), Is.LessThan(1e-4f),
                "the gunsight sights a volley from the centre");

            for (var shot = 0; shot < 2; shot++)
            {
                yield return UntilFirable(lasers);
                var heat = lasers.Heat.CurrentHeat;
                var spin = lasers.GetComponent<Cooldown>().Spin;
                var before = Live();
                Assert.That(lasers.Fire(Ahead, Projectiles), Is.Not.Null, $"TurboLasers refused shot {shot}.");
                var bolts = Live().Except(before).Cast<ProjectileBase>().ToList();

                Assert.That(bolts.Select(bolt => SideAt(controller, bolt.transform.position)),
                    Is.EquivalentTo(new[] { "Left", "Right" }), $"shot {shot} leaves from both sides");
                foreach (var bolt in bolts)
                    Assert.That(bolt.Damage * bolt.DamageScale, Is.EqualTo(lasers.Damage), "each bolt does full damage");
                var expectedHeat = lasers.Heat.HeatPerShot * Mathf.Lerp(0.25f, 1f, spin);
                Assert.That(lasers.Heat.CurrentHeat - heat, Is.EqualTo(expectedHeat).Within(1e-4f),
                    "a volley spends one heat charge");
                Assert.That(fireEvents.Count, Is.EqualTo(shot + 1), "one fire event per volley");
                Assert.That(Vector3.Distance(fireEvents[shot], centre), Is.LessThan(1e-4f), "a volley sounds at the centre");
            }
        }

        [Test]
        public void Rippers_SpreadStaysInCone_AndResetRepeatsTheSequence()
        {
            var controller = NewRig(Prefab("Rippers"));
            controller.gameObject.SetActive(true);
            var gun = (Rippers)controller.Primary;
            var cooldown = gun.GetComponent<Cooldown>();
            Assert.AreEqual(5f, gun.SpreadDegrees);

            var first = FireSequence();
            gun.Reset();
            var second = FireSequence();
            Assert.That(first, Has.Some.GreaterThan(0.1f));
            Assert.That(first, Has.Some.LessThan(-0.1f));
            for (var i = 0; i < first.Count; i++)
                Assert.That(second[i], Is.EqualTo(first[i]).Within(0.01f));

            List<float> FireSequence()
            {
                var angles = new List<float>();
                for (var i = 0; i < 8; i++)
                {
                    var forward = gun.FireDirection;
                    var bolt = gun.Fire(Ahead, Projectiles);
                    Assert.IsNotNull(bolt);
                    var angle = Vector3.SignedAngle(forward, bolt.rb.linearVelocity, GamePlane.Normal);
                    Assert.That(Mathf.Abs(angle), Is.LessThanOrEqualTo(2.51f));
                    angles.Add(angle);
                    cooldown.Tick(cooldown.SecondsBetweenShots + Time.fixedDeltaTime);
                }
                return angles;
            }
        }

        [TestCase("Enemies/Shoal/ShoalRippers")]
        [TestCase("Enemies/Shoal/ShoalAceRippers")]
        [TestCase("Enemies/Veil/VeilNeedleRippers")]
        [TestCase("VeilRippers")]
        public void EnemyRippers_HaveNoBaseSpread(string path) =>
            Assert.AreEqual(0f, ((Rippers)Prefab(path)).SpreadDegrees);

        [Test]
        public void TurboLasers_ShotHeatScalesWithSpin_AndPredictionUsesTheSameCost()
        {
            var controller = NewRig(Prefab("TurboLasers"));
            controller.gameObject.SetActive(true);
            var gun = (Lasers)controller.Primary;
            var cooldown = gun.GetComponent<Cooldown>();
            var heat = gun.Heat;
            heat.Configure(100f, 50f, 0f, 1f, 1f);
            for (var i = 0; i < 5; i++) heat.ProcessFire();
            Assert.That(heat.CurrentHeat, Is.EqualTo(62.5f).Within(1e-4f));
            Assert.IsFalse(heat.WouldOverheatOnNextShot());
            heat.ProcessFire();
            heat.ProcessFire();
            Assert.IsTrue(heat.WouldOverheatOnNextShot());

            heat.Configure(1000f, 20f, 0f, 1f, 1f);
            var sawPartial = false;
            var sawFull = false;
            for (var i = 0; i < 200 && !sawFull; i++)
            {
                if (gun.CanFire())
                {
                    var spin = cooldown.Spin;
                    var before = heat.CurrentHeat;
                    Assert.IsNotNull(gun.Fire(Ahead, Projectiles));
                    Assert.That(heat.CurrentHeat - before,
                        Is.EqualTo(20f * Mathf.Lerp(0.25f, 1f, spin)).Within(1e-3f));
                    sawPartial |= spin > 0f && spin < 1f;
                    sawFull |= spin == 1f;
                }
                cooldown.Tick(Time.fixedDeltaTime);
            }
            Assert.IsTrue(sawPartial && sawFull);
        }

        [Test]
        public void Lasers_HotShotUsesHeatBeforeTheShot()
        {
            var controller = NewRig(Prefab("Lasers"));
            controller.gameObject.SetActive(true);
            var gun = (Lasers)controller.Primary;
            var cooldown = gun.GetComponent<Cooldown>();
            gun.Heat.Configure(100f, 50f, 0f, 1f, 1f);

            var cold = gun.Fire(Ahead, Projectiles);
            Assert.IsNotNull(cold);
            Assert.That(cold.DamageScale, Is.EqualTo(1f).Within(1e-4f));
            cooldown.Tick(cooldown.SecondsBetweenShots + Time.fixedDeltaTime);
            var hot = gun.Fire(Ahead, Projectiles);
            Assert.IsNotNull(hot);
            Assert.That(hot.DamageScale, Is.EqualTo(1.125f).Within(1e-4f));
        }

        [TestCase("TurboLasers", 0.25f)]
        [TestCase("Enemies/Shoal/ShoalLasers", 1f)]
        [TestCase("Enemies/Bastion/BastionLasers", 1f)]
        [TestCase("Enemies/Bastion/BastionTurboLasers", 1f)]
        public void OtherLasers_HaveNoHotShot_AndOnlyPlayerTurboHasFreeRamp(string path, float coldScale)
        {
            var gun = (Lasers)Prefab(path);
            using var weapon = new SerializedObject(gun);
            using var heat = new SerializedObject(gun.Heat);
            Assert.AreEqual(0f, weapon.FindProperty("hotDamageBonus").floatValue);
            Assert.AreEqual(coldScale, heat.FindProperty("coldHeatScale").floatValue);
        }

        [TestCase("Centre")]
        [TestCase("Left")]
        [TestCase("Right")]
        public void MissingSocket_ThrowsAtSetup_AndNamesIt(string side)
        {
            var controller = NewRig(Prefab("Lasers"));
            switch (side)
            {
                case "Centre": controller.centreSocket = null; break;
                case "Left": controller.leftSocket = null; break;
                case "Right": controller.rightSocket = null; break;
            }

            LogAssert.Expect(LogType.Exception, new Regex($"{side} socket"));
            controller.gameObject.SetActive(true);

            Assert.That(controller.Primary, Is.Null, "Nothing mounts without all three sockets.");
        }

        // The fire event sees the muzzle that fired, as the fire sound does.
        private IEnumerator ShotsLeaveFrom(string weaponName, params string[] sides)
        {
            var controller = NewRig(Prefab(weaponName));
            controller.gameObject.SetActive(true);
            var weapon = controller.Primary;
            var fireEvents = new List<Vector3>();
            weapon.OnFire += () => fireEvents.Add(weapon.firePoint.position);

            for (var shot = 0; shot < sides.Length; shot++)
            {
                yield return UntilFirable(weapon);
                var socket = SocketPosition(controller, sides[shot]);
                var before = Live();
                var projectile = weapon.Fire(Ahead, Projectiles);

                Assert.That(projectile, Is.Not.Null, $"{weaponName} refused shot {shot}.");
                Assert.That(Live().Except(before).Count(), Is.EqualTo(1), "one projectile per shot");
                Assert.That(fireEvents.Count, Is.EqualTo(shot + 1), "one fire event per shot");
                Assert.That(Vector3.Distance(projectile.transform.position, socket), Is.LessThan(1e-4f),
                    $"{weaponName} shot {shot} leaves from {sides[shot]}.");
                Assert.That(Vector3.Distance(fireEvents[shot], socket), Is.LessThan(1e-4f),
                    $"{weaponName} shot {shot} sounds at {sides[shot]}.");
            }
        }

        private static IEnumerator UntilFirable(WeaponComponent weapon)
        {
            for (var step = 0; !weapon.CanFire() && step < ShotTimeoutSteps; step++)
                yield return new WaitForFixedUpdate();
        }

        private List<MonoBehaviour> Live()
        {
            var live = new List<MonoBehaviour>();
            Projectiles.ForEachLive(live.Add);
            return live;
        }

        private static Vector3 SocketPosition(WeaponsController rig, string side) => rig.transform.Find(side).position;

        private static string SideAt(WeaponsController rig, Vector3 position) =>
            new[] { "Centre", "Left", "Right" }.FirstOrDefault(side =>
                Vector3.Distance(SocketPosition(rig, side), position) < 1e-4f);

        private WeaponsController NewRig(WeaponComponent primary)
        {
            var go = new GameObject("Weapon rig");
            spawned.Add(go);
            go.SetActive(false);
            go.transform.rotation = GamePlane.Rotation;

            var controller = go.AddComponent<WeaponsController>();
            controller.centreSocket = Socket(go.transform, "Centre", new Vector3(0f, 1f, 0f));
            controller.leftSocket = Socket(go.transform, "Left", new Vector3(-0.5f, 0f, 0f));
            controller.rightSocket = Socket(go.transform, "Right", new Vector3(0.5f, 0f, 0f));
            controller.primaryMount = primary;
            return controller;
        }

        private static Transform Socket(Transform rig, string name, Vector3 localPosition)
        {
            var socket = new GameObject(name).transform;
            socket.SetParent(rig, false);
            socket.localPosition = localPosition;
            return socket;
        }

        private static WeaponComponent Prefab(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<WeaponComponent>(WeaponsPath + name + ".prefab");
            Assert.That(prefab, Is.Not.Null, name);
            return prefab;
        }
    }
}
#endif
