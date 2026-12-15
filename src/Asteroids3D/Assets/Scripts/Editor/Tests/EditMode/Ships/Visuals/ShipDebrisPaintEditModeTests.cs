using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Ships.Visuals.Breakup;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Ships.Visuals
{
    /// <summary>
    /// A locale repaints a faction ship by swapping its hull materials, and its wreck follows only where a
    /// piece wears one of those same materials; any other piece dies in the prefab's colours.
    /// </summary>
    [Category("Ships")]
    public sealed class ShipDebrisPaintEditModeTests
    {
        public static IEnumerable<TestCaseData> FactionShips() =>
            AssetDatabase.FindAssets($"t:{nameof(Faction)}", new[] { "Assets/Settings" })
                .Select(guid => AssetDatabase.LoadAssetAtPath<Faction>(AssetDatabase.GUIDToAssetPath(guid)))
                .SelectMany(faction => new[] { faction.signature.ship, faction.minion.ship, faction.elite.ship })
                .Distinct().Select(ship => new TestCaseData(AssetDatabase.GetAssetPath(ship)).SetName($"{{m}}({ship.name})"));

        [TestCaseSource(nameof(FactionShips))]
        public void AFactionShipsDebris_WearsOnlyThatShipsPaint(string path)
        {
            var ship = AssetDatabase.LoadAssetAtPath<Ship>(path);
            using var breakup = new SerializedObject(ship.GetComponentInChildren<ShipBreakupVisual>(true));
            var debris = (ShipBreakupDebris)breakup.FindProperty("debrisPrefab").objectReferenceValue;
            var hull = ship.VisualRig.Silhouette.SelectMany(surface => surface.sharedMaterials).ToArray();

            // Every ship shares the contour ink, and no locale repaints it.
            var strays = debris.GetComponentsInChildren<MeshRenderer>(true)
                .SelectMany(piece => piece.sharedMaterials)
                .Where(paint => !hull.Contains(paint) &&
                    !AssetDatabase.GetAssetPath(paint).StartsWith("Assets/Visuals/Contours/"))
                .Select(paint => paint ? paint.name : "(none)").Distinct();

            Assert.That(strays, Is.Empty, $"{ship.name}: debris paint its hull does not wear");
        }
    }
}
