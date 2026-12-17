#if UNITY_EDITOR
using System;
using Game;
using Game.Dev;
using NUnit.Framework;
using Substrate.Sectors;
using UnityEditor;

namespace Tests.EditMode.Bootstrap
{
    [Category("Bootstrap")]
    public class EvidenceSetupEditModeTests
    {
        private GameHost host;

        [SetUp]
        public void SetUp()
        {
            host = AssetDatabase.LoadAssetAtPath<GameHost>("Assets/Prefabs/Game/GameHost.prefab");
        }

        [Test]
        public void Resolve_UsesTheRealFactionSectorAtPositionZeroWithItsFirstLocale()
        {
            var setup = Setup();
            var visit = setup.Resolve(host).Visit;
            Assert.That(visit.Faction.id, Is.EqualTo("bastion"));
            Assert.That(visit.Position, Is.Zero);
            Assert.That(visit.Locale, Is.SameAs(visit.Layout.Locales[0]));
            var bastion = AssetDatabase.LoadAssetAtPath<Sector>("Assets/Prefabs/Sectors/Run/BastionSector.prefab");
            Assert.That(visit.Layout, Is.SameAs(bastion));
        }

        [Test]
        public void Validate_UsesTheSelectedWeaponForModCompatibilityOnThePrefab()
        {
            var setup = Setup();
            setup.sector = "Veil";
            setup.secondary = "Harpoons";
            setup.offer = "AnchorPin";
            Assert.DoesNotThrow(() => setup.Validate(host));

            setup.secondary = "IonMines";
            var invalid = Assert.Throws<ArgumentException>(() => setup.Validate(host));
            Assert.That(invalid.ParamName, Is.EqualTo("offer"));
            Assert.That(invalid.Message, Does.Contain("AnchorPin").And.Contain("loadout"));
        }

        [Test]
        public void Validate_RejectsAnOfferWhereEveryStationOpensLater()
        {
            var setup = Setup();
            setup.secondary = "Harpoons";
            setup.offer = "AnchorPin";
            var invalid = Assert.Throws<ArgumentException>(() => setup.Validate(host));
            Assert.That(invalid.ParamName, Is.EqualTo("offer"));
            Assert.That(invalid.Message, Does.Contain("open on arrival"));
        }

        [Test]
        public void Validate_RejectsTheWrongWeaponSlotAndCompetingModSelections()
        {
            var setup = Setup();
            setup.primary = "Harpoons";
            var wrongSlot = Assert.Throws<InvalidOperationException>(() => setup.Validate(host));
            Assert.That(wrongSlot.Message, Does.Contain("Primary").And.Contain("Harpoons"));

            setup.primary = "Lasers";
            setup.mod = "Backstab";
            setup.offer = "Turret";
            var competing = Assert.Throws<ArgumentException>(() => setup.Validate(host));
            Assert.That(competing.Message, Does.Contain("either"));
        }

        private static EvidenceSetup Setup() => new()
        {
            id = "4fa28dc172b0",
            label = "mod-check",
            instruction = "Fly into the station and inspect the mod card.",
            sector = "Bastion",
        };
    }
}
#endif
