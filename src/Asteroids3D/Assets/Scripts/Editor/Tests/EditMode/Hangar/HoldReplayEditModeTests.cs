using Combat.Weapons;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using UI.Hangar.Displays.Range;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class HoldReplayEditModeTests
    {
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string TurboPath = "Assets/Prefabs/Weapons/TurboLasers.prefab";
        private const string RippersPath = "Assets/Prefabs/Weapons/Rippers.prefab";

        private RangeLook look;
        private GameObject pictureGun;

        [SetUp]
        public void SetUp() => look = ScriptableObject.CreateInstance<RangeLook>();

        [TearDown]
        public void TearDown()
        {
            if (look) Object.DestroyImmediate(look);
            if (pictureGun) Object.DestroyImmediate(pictureGun);
        }

        [Test]
        public void Lasers_OverheatOnTheEleventhShot()
        {
            var lasers = Picture(LasersPath);
            RangeSceneFixture.SetAuthored(lasers.GetComponent<Heat>(), "coolingRate", 30f);
            var schedule = HoldReplay.Run(lasers, look);

            Assert.AreEqual(11, schedule.Shots.Count, "eleven shots empty the heat");
            Assert.That(schedule.LockT, Is.EqualTo(4f).Within(.05f));
            Assert.That(schedule.Shots[10].Time, Is.EqualTo(schedule.LockT).Within(1e-4f),
                "the eleventh shot is the one that locks the gun");
        }

        [Test]
        public void Rippers_EmptyTheRackOnTheLastShot()
        {
            var rippers = Picture(RippersPath);
            RangeSceneFixture.SetAuthored(rippers.GetComponent<Rounds>(), "maxAmmo", 48);
            RangeSceneFixture.SetAuthored(rippers.GetComponent<Cooldown>(), "fireRate", 0.05f);
            var schedule = HoldReplay.Run(rippers, look);

            Assert.AreEqual(48, schedule.Shots.Count);
            Assert.That(schedule.Shots[47].Time, Is.EqualTo(2.34f).Within(.05f));
            Assert.That(schedule.LockT, Is.EqualTo(schedule.Shots[47].Time).Within(1e-4f));
        }

        [Test]
        public void TurboLasers_ReachFullSpinBeforeTheyOverheat()
        {
            var schedule = HoldReplay.Run(Load(TurboPath), look);

            var reached = false;
            for (var i = 0; i < schedule.Spin.Count; i++)
            {
                if (i * HoldReplay.Step >= schedule.LockT) break;
                if (schedule.Spin[i] >= 1f - 1e-4f) reached = true;
            }

            Assert.IsTrue(reached, "spin is full on a sample from before the lockout");
            Assert.That(schedule.LockT, Is.GreaterThan(0f));
        }

        [Test]
        public void TurboLasers_HeatIncreasesWithSpin()
        {
            var gun = Load(TurboPath);
            var gauge = gun.GetComponent<Heat>();
            using var authored = new SerializedObject(gauge);
            var coldScale = authored.FindProperty("coldHeatScale").floatValue;
            var schedule = HoldReplay.Run(gun, look);
            Assert.That(schedule.Heat[0], Is.EqualTo(gauge.HeatPerShot * coldScale).Within(1e-4f));

            for (var i = 1; i < schedule.Shots.Count - 1; i++)
            {
                var step = Mathf.RoundToInt(schedule.Shots[i].Time / HoldReplay.Step);
                if (schedule.Spin[step] < 1f - 1e-4f) continue;
                Assert.That(schedule.Heat[step] - schedule.Heat[step - 1],
                    Is.EqualTo(gauge.HeatPerShot).Within(1e-4f));
                return;
            }

            Assert.Fail("Expected a full-spin shot before overheat.");
        }

        private WeaponComponent Picture(string path)
        {
            var gun = Object.Instantiate(Load(path));
            pictureGun = gun.gameObject;
            return gun;
        }

        private static WeaponComponent Load(string path)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>(path);
            Assert.IsTrue(weapon, path);
            return weapon;
        }
    }
}
