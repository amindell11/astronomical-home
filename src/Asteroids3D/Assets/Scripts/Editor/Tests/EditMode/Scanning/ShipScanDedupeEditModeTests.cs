#if UNITY_EDITOR
using System.Collections.Generic;
using System.Reflection;
using AI;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Movement;
using Ships.Registry;
using Substrate;
using UnityEngine;

namespace Tests.EditMode.Scanning
{
    /// <summary>Pins one friendly ship to one scan id, one merged obstacle row, and one squadmate plan, however many Ship-layer colliders it carries.</summary>
    [Category("AI")]
    public class ShipScanDedupeEditModeTests
    {
        private const int HullColliders = 4;
        private const float ScanRadius = 30f;
        private const float AllyRange = 8f;

        private readonly List<GameObject> created = new();
        private ShipRegistry registry;

        [TearDown]
        public void TearDown()
        {
            registry?.Dispose();
            registry = null;
            for (var i = created.Count - 1; i >= 0; i--)
                if (created[i]) Object.DestroyImmediate(created[i]);
            created.Clear();
        }

        [Test]
        public void FourHullColliders_ScanAsOneShip_OneObstacleRow_AndOneSquadMate()
        {
            var self = CreateShip("Self", Vector2.zero, team: 0, hulls: false);
            var ally = CreateShip("Ally", new Vector2(AllyRange, 0f), team: 0, hulls: true);
            var selfId = new ShipId(self.GetInstanceID());
            var allyId = new ShipId(ally.GetInstanceID());
            Assert.IsTrue(selfId.IsValid);
            Assert.AreNotEqual(selfId, allyId);

            registry = new ShipRegistry();
            registry.ActiveShips.Add(self);
            registry.ActiveShips.Add(ally);
            Assert.IsTrue(registry.IsFriendly(selfId, allyId));
            Assert.AreEqual(HullColliders, ally.Colliders.Length);
            for (var i = 0; i < ally.Colliders.Length; i++)
            {
                Assert.IsTrue(registry.TryGetShipId(ally.Colliders[i], out var id));
                Assert.AreEqual(allyId, id);
            }

            var scout = self.gameObject.AddComponent<Scout>();
            scout.nearbyShipRadius = ScanRadius;
            scout.Initialize(self.transform, selfId, Dynamics.Default, registry, null, null);
            Physics.SyncTransforms();
            Assert.AreEqual(HullColliders, HullHits(self.transform.position, allyId),
                "the friendly ship has four Ship-layer colliders inside the scan radius");

            Tick(scout);

            var scan = scout.ShipScan;
            Assert.IsTrue(scan.HasValue);
            Assert.AreEqual(1, scan.Value.count, "a friendly ship with four hull colliders scans as one id");
            Assert.AreEqual(allyId, scan.Value.shipIds[0]);

            var obstacles = scout.ObstacleScan;
            var shipRows = 0;
            for (var i = 0; i < obstacles.count; i++)
                if (obstacles.buffer[i].shipId == allyId) shipRows++;
            Assert.AreEqual(1, obstacles.count, "the merged scan carries one obstacle row for that ship");
            Assert.AreEqual(1, shipRows);
            Assert.IsTrue(obstacles.buffer[0].isFriendly);

            Assert.AreEqual(1, scout.SquadPlanScan.mateCount, "that ship contributes one squadmate plan");
        }

        private int HullHits(Vector3 origin, ShipId allyId)
        {
            var overlap = new Collider[8];
            var hitCount = Physics.OverlapSphereNonAlloc(
                origin, ScanRadius, overlap, LayerIds.Mask(LayerIds.Ship), QueryTriggerInteraction.Ignore);
            var hullHits = 0;
            for (var i = 0; i < hitCount; i++)
                if (registry.TryGetShipId(overlap[i], out var id) && id == allyId) hullHits++;
            return hullHits;
        }

        private Ship CreateShip(string name, Vector2 planePos, int team, bool hulls)
        {
            var go = new GameObject(name);
            created.Add(go);
            if (hulls) AddHullColliders(go);
            var ship = go.AddComponent<Ship>();
            Prepare(ship, planePos, team);
            return ship;
        }

        private static void AddHullColliders(GameObject ship)
        {
            ship.layer = LayerIds.Ship;
            for (var i = 0; i < HullColliders; i++)
            {
                var sphere = ship.AddComponent<SphereCollider>();
                sphere.isTrigger = false;
                sphere.radius = 0.4f;
                sphere.center = new Vector3(0.2f * i, 0f, 0f);
            }
        }

        // EditMode never wakes the ship, so colliders and kinematics are set by hand.
        private static void Prepare(Ship ship, Vector2 planePos, int team)
        {
            ship.teamNumber = team;
            ship.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(planePos), GamePlane.Rotation);
            typeof(Ship).GetProperty(nameof(Ship.Colliders)).SetValue(ship, ship.GetComponentsInChildren<Collider>());
            var movement = ship.GetComponent<MovementController>();
            Assert.IsNotNull(movement);
            typeof(Ship).GetProperty(nameof(Ship.Movement)).SetValue(ship, movement);
            var pose = new Kinematics(planePos, Vector2.zero, 0f, 0f, 0f);
            movement.Initialize(null, () => pose, null, null, ship.Status);
        }

        private static void Tick(Scout scout)
        {
            var update = typeof(Scout).GetMethod("Update",
                BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
            Assert.IsNotNull(update);
            update.Invoke(scout, null);
        }
    }
}
#endif
