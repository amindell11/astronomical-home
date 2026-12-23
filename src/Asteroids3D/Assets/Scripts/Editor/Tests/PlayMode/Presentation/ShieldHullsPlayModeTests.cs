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
            string error = null;
            void OnLog(string message, string stack, LogType type)
            {
                if (type is not (LogType.Log or LogType.Warning)) error ??= message;
            }

            Ship ship = null;
            // Unity logs what a shield throws, so a bad hull is noted and the next still runs.
            LogAssert.ignoreFailingMessages = true;
            Application.logMessageReceived += OnLog;
            try
            {
                foreach (var chassis in hulls)
                {
                    error = null;
                    ship = Factory.CreateShip(chassis, null, 0, 0, Projectiles, Vector3.zero, Quaternion.identity);
                    ship.Damage.enabled = false;
                    ship.Damage.Shield.Configure(100f, 20f, 1f);
                    yield return null;
                    ship.Damage.TakeDamage(new DamageInfo(
                        20f, DamageKind.Laser, ShipId.Invalid, 1f, Vector3.left, Vector3.right));
                    yield return null;
                    yield return null;
                    var shown = ship.GetComponentInChildren<ShieldVisual>().GetComponent<MeshRenderer>().enabled;
                    if (error != null || !shown) failed.Add($"{chassis.name}: {error ?? "its shield stayed hidden"}");

                    ShipTestFactory.DestroyShip(ship);
                    yield return null;
                }
            }
            finally
            {
                Application.logMessageReceived -= OnLog;
                ShipTestFactory.DestroyShip(ship);
            }

            Assert.That(failed, Is.Empty);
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
