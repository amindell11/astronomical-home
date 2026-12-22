using System.Collections;
using AI;
using Combat.Projectiles;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode.Tactics
{
    [Category("AI"), LockedPacing]
    public sealed class MissileDodgeSweep : PlayModeWorldFixture
    {
        private const int Seeds = 8;
        private GameObject unitsHost;
        private UnitService units;
        private Missile prefab;
        private Missile missile;
        private int hits;

        public override void SetUp()
        {
            base.SetUp();
            unitsHost = new GameObject("MissileDodgeSweepUnits");
            units = unitsHost.AddComponent<UnitService>();
            ShipServices.Compose(units, unitsHost.transform, presentationEnabled: false);
            prefab = TestAssets.Load<Missile>("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab");
        }

        public override void TearDown()
        {
            DestroyTestObject(missile);
            if (units) units.Clear();
            DestroyTestObject(unitsHost);
            SimplePool<Missile>.Clear();
            base.TearDown();
        }

        [UnityTest, Explicit, Timeout(600000)]
        public IEnumerator StandingAndChargingShots()
        {
            foreach (var faction in new[] { "Shoal", "Bastion", "Veil" })
            {
                var rank = TestAssets.Load<Faction>($"Assets/Settings/Factions/{faction}.asset").Minion;
                foreach (var range in new[] { 8f, 10f, 14f, 20f, 30f })
                foreach (var shooterSpeed in new[] { 0f, 10f, 20f })
                {
                    units.Clear();
                    hits = 0;
                    for (var seed = 0; seed < Seeds; seed++)
                        yield return Shoot(rank, range, shooterSpeed);
                    Debug.Log($"MissileDodgeSweep {faction} range={range:F0} speed={shooterSpeed:F0} hits={hits}/{Seeds}");
                }
            }
        }

        private IEnumerator Shoot(FactionRank rank, float range, float shooterSpeed)
        {
            var along = Vector2.up;
            var heading = GamePlane.PlaneDirToWorld(along);
            var rotation = Quaternion.LookRotation(GamePlane.Normal, heading);
            var shooter = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0,
                GamePlane.PlanePointToWorld(-along * range), rotation, null);
            var minion = units.SpawnShip(rank.ship, rank.pilot, 1, Vector3.zero, GamePlane.Rotation, Field, rank.Loadout);
            minion.Damage.AlwaysInvulnerable = true;
            shooter.Damage.AlwaysInvulnerable = true;
            var flight = (AIFlight)minion.Flight;

            for (var tick = 0; flight.context.Senses.Target != shooter; tick++)
            {
                Assert.That(tick, Is.LessThan(150), "the minion takes the shooter as its target");
                yield return new WaitForFixedUpdate();
            }

            minion.Body.linearVelocity = Vector3.zero;
            minion.Body.angularVelocity = Vector3.zero;
            minion.KinematicsPoller.Poll();
            var at = minion.Kinematics.pos;
            var origin = GamePlane.PlanePointToWorld(at - along * range);
            shooter.transform.position = origin;
            shooter.Body.linearVelocity = heading * shooterSpeed;
            shooter.KinematicsPoller.Poll();
            Physics.SyncTransforms();

            missile = Object.Instantiate(prefab, origin, rotation);
            missile.Initialize(shooter);
            missile.Launch(heading, GamePlane.PlanePointToWorld(at));
            missile.SetTarget(minion, holdFor: 0f);
            missile.Hit += (_, target) =>
            {
                if (target == minion.Damage) hits++;
            };

            for (var t = 0f; missile && missile.gameObject.activeSelf && t < 4f; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();

            DestroyTestObject(missile);
            units.DespawnShip(minion);
            units.DespawnShip(shooter);
            yield return null;
        }
    }
}
