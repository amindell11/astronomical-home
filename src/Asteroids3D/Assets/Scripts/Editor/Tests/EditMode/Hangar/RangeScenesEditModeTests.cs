using Combat.Weapons;
using NUnit.Framework;
using UI.Hangar.Displays.Range;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class RangeScenesEditModeTests
    {
        private const string LasersPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string TurboPath = "Assets/Prefabs/Weapons/TurboLasers.prefab";
        private const string RippersPath = "Assets/Prefabs/Weapons/Rippers.prefab";
        private const string RailgunPath = "Assets/Prefabs/Weapons/Railgun.prefab";

        private RangeLook look;

        [SetUp]
        public void SetUp() => look = ScriptableObject.CreateInstance<RangeLook>();

        [TearDown]
        public void TearDown()
        {
            if (look) Object.DestroyImmediate(look);
        }

        [Test]
        public void BoltWeapons_UseTheBoltScene_AndARailgunStaysPlain()
        {
            var lane = new RangeLane(look, 786f);

            Assert.IsInstanceOf<BoltScene>(RangeScenes.For(Load(LasersPath), look, lane));
            Assert.IsInstanceOf<BoltScene>(RangeScenes.For(Load(TurboPath), look, lane));
            Assert.IsInstanceOf<BoltScene>(RangeScenes.For(Load(RippersPath), look, lane));
            Assert.IsInstanceOf<PlainScene>(RangeScenes.For(Load(RailgunPath), look, lane));
        }

        [Test]
        public void Lanes_FollowTheFirePattern()
        {
            var lane = new RangeLane(look, 786f);
            var lasers = (BoltScene)RangeScenes.For(Load(LasersPath), look, lane);
            var turbo = (BoltScene)RangeScenes.For(Load(TurboPath), look, lane);
            var rippers = (BoltScene)RangeScenes.For(Load(RippersPath), look, lane);

            Assert.AreEqual(1, lasers.LaneCount);
            Assert.That(lasers.Lane(0, 0), Is.EqualTo(0f).Within(1e-4f));

            Assert.AreEqual(2, turbo.LaneCount);
            Assert.Less(turbo.Lane(0, 0), 0f);
            Assert.That(turbo.Lane(0, 0), Is.EqualTo(-turbo.Lane(0, 1)).Within(1e-4f));

            Assert.AreEqual(1, rippers.LaneCount);
            Assert.That(rippers.Lane(0, 0), Is.EqualTo(-rippers.Lane(1, 0)).Within(1e-4f));
            Assert.Less(rippers.Lane(0, 0), 0f);
        }

        [Test]
        public void Lane_AtTheDesignWidth_IsElevenAndAHalfPixelsPerUnit()
        {
            Assert.That(new RangeLane(look, 786f).Ppu, Is.EqualTo(11.5f).Within(1e-4f));
        }

        private static WeaponComponent Load(string path)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>(path);
            Assert.IsTrue(weapon, path);
            return weapon;
        }
    }
}
