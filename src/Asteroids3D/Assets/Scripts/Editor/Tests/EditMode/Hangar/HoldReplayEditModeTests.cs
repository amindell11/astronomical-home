using Combat.Weapons;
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

        [SetUp]
        public void SetUp() => look = ScriptableObject.CreateInstance<RangeLook>();

        [TearDown]
        public void TearDown()
        {
            if (look) Object.DestroyImmediate(look);
        }

        [Test]
        public void Lasers_OverheatOnTheEleventhShot()
        {
            var schedule = HoldReplay.Run(Load(LasersPath), look);

            Assert.AreEqual(11, schedule.Shots.Count, "eleven shots empty the heat");
            Assert.That(schedule.LockT, Is.EqualTo(4f).Within(.05f));
            Assert.That(schedule.Shots[10].Time, Is.EqualTo(schedule.LockT).Within(1e-4f),
                "the eleventh shot is the one that locks the gun");
        }

        [Test]
        public void Rippers_EmptyTheRackOnTheLastShot()
        {
            var schedule = HoldReplay.Run(Load(RippersPath), look);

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

        private static WeaponComponent Load(string path)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>(path);
            Assert.IsTrue(weapon, path);
            return weapon;
        }
    }
}
