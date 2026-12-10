using Combat.Weapons.Arsenal;
using NUnit.Framework;
using UI.Hangar.Displays.Range;
using UnityEditor;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class BeamStrikeEditModeTests : RangeSceneFixture
    {
        [SetUp]
        public void SetUpPicture() => UsePictureMinion();

        [Test]
        public void MiddleRock_Breaks_NearMinionDies_AndTheFarMinionStopsTheBeam()
        {
            var hull = look.Minion;
            Assert.That(hull.Hull, Is.EqualTo(36f).Within(0.05f));
            Assert.That(hull.Shield, Is.EqualTo(0f).Within(0.05f));

            var beam = Rail().Beam;
            var rock = Hit(beam, look.RockAt);
            Assert.IsTrue(rock.Killed);
            Assert.That(rock.PassedOn, Is.EqualTo(51f).Within(0.05f));

            var near = Hit(beam, look.TargetNear);
            Assert.IsTrue(near.Killed);
            Assert.That(near.PassedOn, Is.EqualTo(15f).Within(0.05f));

            var far = Hit(beam, look.TargetFar);
            Assert.IsFalse(far.Killed);
            Assert.AreEqual(0f, far.PassedOn);
            Assert.AreEqual(look.TargetFar, beam.End);
        }

        [Test]
        public void RockOfThree_KillsBothMinions()
        {
            var data = new SerializedObject(look);
            data.FindProperty("rockHull").floatValue = 3f;
            data.ApplyModifiedPropertiesWithoutUndo();

            var beam = Rail().Beam;
            Assert.IsTrue(Hit(beam, look.TargetNear).Killed);
            Assert.IsTrue(Hit(beam, look.TargetFar).Killed);
        }

        private RailgunScene Rail()
        {
            var rail = PictureGun<Railguns>(RailgunPath);
            SetAuthored(rail, "damage", 75f);
            return (RailgunScene)RangeScenes.For(rail, shooter, look, new RangeLane(look, 786f));
        }

        private static BeamHit Hit(BeamResult beam, float distance)
        {
            for (var i = 0; i < beam.Hits.Count; i++)
                if (beam.Hits[i].Distance == distance) return beam.Hits[i];
            Assert.Fail($"No strike at {distance}.");
            return default;
        }
    }
}
