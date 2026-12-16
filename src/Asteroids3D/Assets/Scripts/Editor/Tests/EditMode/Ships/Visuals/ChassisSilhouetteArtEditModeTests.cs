using System.Linq;
using NUnit.Framework;
using Ships.Loadout;
using Ships.Presentation;
using UnityEditor;

namespace Tests.EditMode.Ships.Visuals
{
    [Category("Ships")]
    public sealed class ChassisSilhouetteArtEditModeTests
    {
        [Test]
        public void EveryChassis_HasTheSilhouetteItsMinimapMarkerDraws()
        {
            var chassis = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath).Chassis;
            Assert.That(chassis, Is.Not.Empty);
            Assert.That(chassis.Where(ship => !ShipSilhouette.Load(ship.name)).Select(ship => ship.name), Is.Empty,
                "A ship with no baked silhouette throws as it spawns.");
        }
    }
}
