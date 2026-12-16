using System.Collections;
using System.Collections.Generic;
using Asteroids.Fields;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>The edit-time bake: which children a sector lists, in what order, and when the list is out of date.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SectorManifestSyncEditModeTests
    {
        private class StubSpawner : SectorSpawner
        {
            protected override IEnumerator Produce(SectorBuildContext ctx) { yield break; }
        }

        private class StubModule : SectorModule { }

        private static readonly AdoptedShip[] NoShips = { };
        private static readonly SectorSpawner[] NoSpawners = { };

        private readonly List<GameObject> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _created)
                if (go != null) Object.DestroyImmediate(go);
            _created.Clear();
        }

        private GameObject NewGO(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent) go.transform.SetParent(parent);
            else _created.Add(go);
            return go;
        }

        private StubSpawner AddSpawner(string name, Transform parent)
        {
            var go = NewGO(name, parent);
            return go.AddComponent<StubSpawner>();
        }

        [Test]
        public void Reconcile_PreservesExistingOrder_AppendsNewAtEnd_AndDropsOrphans()
        {
            var root = NewGO("Root");
            var a = AddSpawner("A", root.transform);
            var b = AddSpawner("B", root.transform);
            var c = AddSpawner("C", root.transform);
            var detached = NewGO("Detached").AddComponent<StubSpawner>();
            var listed = new SectorSpawner[] { c, detached, a };

            var drift = SectorManifestSync.ComputeDrift(root.transform, NoShips, listed);
            Assert.AreEqual((1, 1), (drift.UnsyncedChildren, drift.OrphanedEntries));

            var result = SectorManifestSync.Reconcile(root.transform, NoShips, listed);

            CollectionAssert.AreEqual(new[] { c, a, b }, result.Spawners);
            Assert.AreEqual((1, 1), (result.AppendedSpawner, result.OrphanedSpawner));
            Assert.IsFalse(SectorManifestSync.ComputeDrift(root.transform, NoShips, result.Spawners).HasDrift);
        }

        [Test]
        public void Reconcile_CollectsModulesAndSpawners_ThroughContainers_StoppingAtContentNodes()
        {
            var root = NewGO("Root");
            var first = root.AddComponent<StubModule>();
            var second = root.AddComponent<StubModule>();
            var holder = NewGO("Holder", root.transform);
            var held = holder.AddComponent<StubModule>();
            var inHolder = AddSpawner("InHolder", holder.transform);
            var spawner = AddSpawner("Spawner", root.transform);
            var onNode = spawner.gameObject.AddComponent<StubModule>();
            AddSpawner("OwnedSpawner", spawner.transform).gameObject.AddComponent<StubModule>();
            var detached = NewGO("Detached").AddComponent<StubModule>();
            var listed = new SectorModule[] { second, detached };

            var drift = SectorManifestSync.ComputeDrift(root.transform, NoShips, new SectorSpawner[] { inHolder, spawner }, listed);
            Assert.AreEqual((3, 1), (drift.UnsyncedChildren, drift.OrphanedEntries));

            var result = SectorManifestSync.Reconcile(root.transform, NoShips, NoSpawners, listed);

            CollectionAssert.AreEqual(new[] { inHolder, spawner }, result.Spawners, "A content node owns what is under it.");
            CollectionAssert.AreEqual(new[] { second, first, held, onNode }, result.Modules,
                "Listed modules keep their order, then the root's, its children's and those on content nodes.");
            Assert.AreEqual((3, 1), (result.AppendedModule, result.OrphanedModule));
            Assert.IsFalse(SectorManifestSync.ComputeDrift(root.transform, NoShips, result.Spawners, result.Modules).HasDrift);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void TheRockField_ReachesItsOwnSlot_AndDriftTracksIt(bool onASpawner)
        {
            var root = NewGO("Root");
            var node = onASpawner ? AddSpawner("Field", root.transform).gameObject : NewGO("Field", root.transform);
            var field = node.AddComponent<UpdatingAsteroidField>();
            var stale = NewGO("Stale").AddComponent<UpdatingAsteroidField>();

            var result = SectorManifestSync.Reconcile(root.transform, NoShips, NoSpawners);

            Assert.AreSame(field, result.ObstacleField);
            Assert.IsEmpty(result.Adopted, "Only ships are adopted.");
            Assert.AreEqual(1, SectorManifestSync.ComputeDrift(root.transform, NoShips, result.Spawners).UnsyncedChildren,
                "An authored field with an empty slot is unsynced.");
            var driftStale = SectorManifestSync.ComputeDrift(root.transform, NoShips, result.Spawners, null, stale);
            Assert.AreEqual(1, driftStale.UnsyncedChildren);
            Assert.AreEqual(1, driftStale.OrphanedEntries, "A slot pointing at a field not in the hierarchy is orphaned.");
            Assert.IsFalse(SectorManifestSync.ComputeDrift(root.transform, NoShips, result.Spawners, null, field).HasDrift,
                "A slot bound to the authored field is in sync.");
        }

        [Test]
        public void TheStartPoint_IsTheBakedMarker_OrTheSectorsRoot_AndDriftTracksIt()
        {
            var root = NewGO("Root");
            root.transform.position = new Vector3(3f, 0f, 4f);
            var sector = root.AddComponent<Sector>();
            var marker = NewGO("Start", NewGO("PlainContainer", root.transform).transform).AddComponent<StartPointMarker>();
            marker.transform.position = new Vector3(-20f, 0f, 15f);

            Assert.AreEqual(GamePlane.WorldPointToPlane(root.transform.position), sector.StartPoint,
                "An unbaked sector begins at its root.");
            Assert.AreEqual(1, sector.ComputeDrift().UnsyncedChildren, "An authored marker with an empty slot is unsynced.");

            sector.SyncManifest();

            Assert.AreEqual(GamePlane.WorldPointToPlane(marker.transform.position), sector.StartPoint);
            Assert.IsFalse(sector.ComputeDrift().HasDrift);

            NewGO("SecondStart", root.transform).AddComponent<StartPointMarker>();
            Assert.Throws<System.InvalidOperationException>(() => sector.SyncManifest(), "A sector begins at one point.");
        }
    }
}
