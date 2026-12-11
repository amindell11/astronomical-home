using Combat.Weapons.Arsenal;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using UI.Hangar.Displays.Range;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class ScattergunSceneEditModeTests : RangeSceneFixture
    {
        [SetUp]
        public void SetUpPicture() => UsePictureMinion();

        [Test]
        public void LandedPellets_AndTheTargetNose_MatchThePicture()
        {
            var gun = PictureGun<Scatterguns>(ScattergunPath);
            SetAuthored(gun.GetComponent<Rounds>(), "maxAmmo", 6);
            SetAuthored(gun.GetComponent<Rounds>(), "reloadTime", 2f);
            SetAuthored(gun.GetComponent<Cooldown>(), "fireRate", 0.5f);
            var scene = (ScattergunScene)RangeScenes.For(gun, shooter, look, new RangeLane(look, 786f));
            var landed = new[] { 8, 6, 4, 0, 0, 0 };
            var noses = new[] { 6.0f, 9.1f, 14.4f, 20.2f, 24.6f, 28.4f };

            Assert.AreEqual(landed.Length, scene.Pulls);
            for (var i = 0; i < landed.Length; i++)
            {
                Assert.AreEqual(landed[i], scene.Landed(i), $"pull {i}");
                Assert.That(scene.NoseAt(i), Is.EqualTo(noses[i]).Within(0.15f), $"pull {i}");
            }
        }
    }
}
