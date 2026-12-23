using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Ships.Registry;
using Ships.Visuals.Shields;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation
{
    [Category("Ships")]
    public sealed class ShieldHullsPlayModeTests : PlayModeWorldFixture
    {
        [UnityTest]
        public IEnumerator EveryShieldedHull_ShowsItsShieldAfterAPartialHit()
        {
            var hulls = ShieldedHulls().ToArray();
            Assert.That(hulls, Is.Not.Empty, "test premise: some ships carry a shield");
            var failed = new List<string>();
            foreach (var chassis in hulls)
            {
                var threw = false;
                void OnLog(string message, string stack, LogType type) => threw |= type is LogType.Exception or LogType.Error;

                // One bad hull must not hide the next, so its errors are collected instead of ending the test.
                Application.logMessageReceived += OnLog;
                LogAssert.ignoreFailingMessages = true;
                Ship ship = null;
                try
                {
                    ship = Factory.CreateShip(chassis, null, 0, 0, Projectiles, Vector3.zero, Quaternion.identity);
                    ship.Damage.enabled = false;
                    ship.Damage.Shield.Configure(100f, 20f, 1f);
                    yield return null;
                    ship.Damage.TakeDamage(new DamageInfo(
                        20f, DamageKind.Laser, ShipId.Invalid, 1f, Vector3.left, Vector3.right));
                    yield return null;
                    yield return null;
                    var shown = ship.GetComponentInChildren<ShieldVisual>().GetComponent<MeshRenderer>().enabled;
                    if (threw || !shown) failed.Add(chassis.name);
                }
                finally
                {
                    Application.logMessageReceived -= OnLog;
                    LogAssert.ignoreFailingMessages = false;
                    if (ship) ShipTestFactory.DestroyShip(ship);
                }

                yield return null;
            }

            Assert.That(failed, Is.Empty, "A hull whose model is not readable, or whose outline is too intricate, has no shield.");
        }

        private static IEnumerable<Ship> ShieldedHulls()
        {
            var seen = new HashSet<Ship>();
            var catalog = AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath);
            foreach (var chassis in catalog.Chassis)
                if (chassis && seen.Add(chassis) && HasShield(chassis)) yield return chassis;

            foreach (var faction in TestAssets.TrialRun().Sectors.Select(sector => sector.Faction).Distinct())
            foreach (var chassis in new[] { faction.signature.ship, faction.minion.ship, faction.elite.ship })
                if (chassis && seen.Add(chassis) && HasShield(chassis)) yield return chassis;
        }

        private static bool HasShield(Ship chassis) =>
            chassis.VisualRig && chassis.VisualRig.GetComponentInChildren<ShieldVisual>(true);
    }
}
