using System.Collections.Generic;
using NUnit.Framework;
using Ships;
using Ships.Visuals;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Ships
{
    [Category("Ships")]
    public sealed class RcsStartPointsEditModeTests
    {
        [Test]
        public void EveryShip_RollJetStartPoints_MatchTheirHull()
        {
            var stale = new List<string>();
            var rollJets = 0;
            foreach (var path in RcsStartPoints.PrefabPaths())
            {
                var root = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                foreach (var thrusters in root.GetComponentsInChildren<ThrusterVisuals>(true))
                foreach (var (socket, baked, hull) in RcsStartPoints.Compare(thrusters))
                {
                    if (hull > 0f) rollJets++;
                    if (!(Mathf.Abs(baked - hull) <= RcsStartPoints.Tolerance))
                        stale.Add($"{root.name} {socket}: baked {baked:F3} m, hull gives {hull:F3} m");
                }
            }
            Assert.That(rollJets, Is.GreaterThan(0), "No roll jet starts inside a hull; the bake measured nothing.");
            Assert.That(stale, Is.Empty, $"Stale RCS start points; run {RcsStartPoints.MenuPath}.");
        }
    }
}
