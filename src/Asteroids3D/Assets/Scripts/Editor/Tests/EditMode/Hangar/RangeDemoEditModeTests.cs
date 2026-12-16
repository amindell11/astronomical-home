using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using Ships.Loadout;
using UI.Hangar.Displays.Range;
using UI.Hangar.Displays.Range.Ordnance;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    /// <summary>What a hangar demo teaches about its weapon, whatever the weapon's numbers are today.</summary>
    [Category("UI")]
    public sealed class RangeDemoEditModeTests
    {
        private RangeLook look;
        private ItemSubset offer;

        [SetUp]
        public void SetUp()
        {
            look = Object.Instantiate(AssetDatabase.LoadAssetAtPath<RangeLook>("Assets/Settings/UI/HangarRangeLook.asset"));
            offer = AssetDatabase.LoadAssetAtPath<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(look);

        [Test]
        public void RailgunBeam_SpendsItselfOnWhatItBreaks_UntilSomethingSurvives()
        {
            var rock = new BeamTarget(10f, hull: 30f, shield: 0f, rock: true);
            var shielded = new BeamTarget(20f, hull: 20f, shield: 15f, rock: false);
            var sturdy = new BeamTarget(30f, hull: 80f, shield: 0f, rock: false);
            var behind = new BeamTarget(40f, hull: 1f, shield: 0f, rock: false);
            var targets = new[] { behind, sturdy, rock, shielded };

            var beam = BeamStrike.Fire(100f, 60f, targets);
            CollectionAssert.AreEqual(new[] { 10f, 20f, 30f }, beam.Hits.Select(hit => hit.Distance));
            CollectionAssert.AreEqual(new[] { true, true, false }, beam.Hits.Select(hit => hit.Killed));
            CollectionAssert.AreEqual(new[] { 70f, 35f, 0f }, beam.Hits.Select(hit => hit.PassedOn));
            Assert.AreEqual(sturdy.Distance, beam.End, "the survivor stops the beam");

            var stronger = BeamStrike.Fire(1000f, 60f, targets);
            Assert.AreEqual(targets.Length, stronger.Hits.Count(hit => hit.Killed));
            Assert.AreEqual(60f, stronger.End, "nothing stops it");
        }

        [Test]
        public void Scattergun_LandsFewerPellets_TheFartherTheTarget()
        {
            var gun = Offered<Scatterguns>();
            var near = gun.Range * .1f;
            // Wide enough that the whole fan lands at the near distance.
            Stage("targetRadius", near * Mathf.Tan(gun.SpreadDegrees * .5f * Mathf.Deg2Rad) * 1.01f);

            var landed = new[] { .1f, .5f, .9f }.Select(share =>
            {
                Stage("targetStart", gun.Range * share);
                return ((ScattergunScene)SceneOf(gun)).Landed(0);
            }).ToArray();

            Assert.AreEqual(gun.Pellets, landed[0], "point blank lands every pellet");
            Assert.That(landed[1], Is.LessThan(landed[0]));
            Assert.That(landed[2], Is.LessThanOrEqualTo(landed[1]));
        }

        [Test]
        public void IonMines_SilenceThePursuersGuns_ForAsLongAsTheRealStall()
        {
            var mines = Offered<IonMines>();
            var scene = (IonMineScene)SceneOf(mines);

            Assert.That(scene.StallLength, Is.GreaterThan(0f), "the blast reaches the pursuer");
            Assert.That(scene.StallLength, Is.EqualTo(mines.StallSeconds).Within(1e-3f));
            Assert.IsFalse(scene.FiresDuringStall);
        }

        private T Offered<T>() where T : WeaponComponent => offer.weapons.OfType<T>().First();

        private RangeScene SceneOf(WeaponComponent weapon) =>
            RangeScenes.For(weapon, offer.starter, look, new RangeLane(look, 786f));

        private void Stage(string field, float value)
        {
            using var data = new SerializedObject(look);
            data.FindProperty(field).floatValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
