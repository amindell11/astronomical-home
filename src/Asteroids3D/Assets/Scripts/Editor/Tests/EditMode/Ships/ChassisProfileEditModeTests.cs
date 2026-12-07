using System.Linq;
using NUnit.Framework;
using Ships.Loadout;
using UnityEditor;

namespace Tests.EditMode.Ships
{
    [TestFixture]
    [Category("Ships")]
    public sealed class ChassisProfileEditModeTests
    {
        [TestCase("Vanguard", "Vanguard_Engine", "Default_Shield", 800f, 100f)]
        [TestCase("Bulwark", "Bulwark_Engine", "Bulwark_Shield", 1200f, 135f)]
        [TestCase("Valis", "Valis_Engine", "Valis_Shield", 650f, 80f)]
        [TestCase("Crimson", "Crimson_Engine", "Light_Shield", 560f, 75f)]
        [TestCase("Nightshade", "Nightshade_Engine", "Nightshade_Shield", 700f, 60f)]
        public void Chassis_ResolvesItsOwnEngineShieldMassAndHull(string chassis, string engine, string shield, float mass, float hull)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath);
            var ship = catalog.Chassis.Single(c => c.name == chassis);
            Assert.That(ship.Engine, Is.Not.Null, $"{chassis}: no engine wired");
            Assert.That(ship.Engine.name, Is.EqualTo(engine), $"{chassis}: engine");
            Assert.That(ship.Shield, Is.Not.Null, $"{chassis}: no shield wired");
            Assert.That(ship.Shield.name, Is.EqualTo(shield), $"{chassis}: shield");
            Assert.That(ship.mass, Is.EqualTo(mass), $"{chassis}: mass");
            Assert.That(ship.maxHealth, Is.EqualTo(hull), $"{chassis}: hull");
        }

        [Test]
        public void Valis_DedicatedShieldIsReachedByCatalogAndPlayerOffer()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath);
            var offer = AssetDatabase.LoadAssetAtPath<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
            var shield = AssetDatabase.LoadAssetAtPath<ShieldModule>("Assets/Settings/Ships/Shields/Valis_Shield.asset");
            Assert.That(shield, Is.Not.Null);
            Assert.That(catalog.Chassis.Single(c => c.name == "Valis").Shield, Is.SameAs(shield));
            Assert.That(offer.ships.Single(c => c.name == "Valis").Shield, Is.SameAs(shield));
            Assert.That(shield.maxShield, Is.EqualTo(50f));
            Assert.That(shield.shieldRegenDelay, Is.EqualTo(3f));
            Assert.That(shield.shieldRegenRate, Is.EqualTo(14f));
        }
    }
}
