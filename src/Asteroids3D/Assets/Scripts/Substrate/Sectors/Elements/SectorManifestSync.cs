using System;
using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields;
using Ships;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>Edit-time bake: scoped crawl of a sector's child hierarchy + manifest reconcile; the runtime never crawls. Pure C# (no UnityEditor) so it is unit-testable in EditMode.</summary>
    public static class SectorManifestSync
    {
        public struct ReconcileResult
        {
            public AdoptedShip[] Adopted;
            public SectorSpawner[] Spawners;
            public SectorModule[] Modules;
            /// <summary>The single authored asteroid field, or null; a second one is an authoring error and throws at bake.</summary>
            public UpdatingAsteroidField ObstacleField;
            /// <summary>The single authored start point marker, or null (the sector begins at its root); a second one throws at bake.</summary>
            public StartPointMarker StartPointMarker;
            public int AppendedAdopt;
            public int AppendedSpawner;
            public int AppendedModule;
            public int OrphanedAdopt;
            public int OrphanedSpawner;
            public int OrphanedModule;
        }

        public readonly struct DriftReport
        {
            public readonly int UnsyncedChildren;
            public readonly int OrphanedEntries;
            public bool HasDrift => UnsyncedChildren > 0 || OrphanedEntries > 0;

            public DriftReport(int unsyncedChildren, int orphanedEntries)
            {
                UnsyncedChildren = unsyncedChildren;
                OrphanedEntries = orphanedEntries;
            }
        }

        /// <summary>The content component on a node that owns its subtree, preferring a spawner; null on a plain container.</summary>
        private static Component Recognized(Transform t)
        {
            if (t.TryGetComponent<SectorSpawner>(out var spawner)) return spawner;
            if (t.TryGetComponent<UpdatingAsteroidField>(out var field)) return field;
            return t.TryGetComponent<Ship>(out var ship) ? ship : null;
        }

        /// <summary>Collect recognised content components in hierarchy order, descending only through plain containers and stopping at each recognised node (it owns its subtree).</summary>
        private static void Collect(Transform root, List<Component> result)
        {
            for (var i = 0; i < root.childCount; i++)
            {
                var child = root.GetChild(i);
                var recognized = Recognized(child);
                if (recognized) result.Add(recognized);
                else Collect(child, result);
            }
        }

        /// <summary>Reconcile the manifest against the live hierarchy: preserve existing entries (annotations + order), drop orphans, append new recognised children at the end.</summary>
        public static ReconcileResult Reconcile(
            Transform root, IReadOnlyList<AdoptedShip> existingAdopted, IReadOnlyList<SectorSpawner> existingSpawners,
            IReadOnlyList<SectorModule> existingModules = null)
        {
            var collected = new List<Component>();
            Collect(root, collected);

            var ships = Merge(existingAdopted, collected.OfType<Ship>(), entry => entry.target,
                ship => new AdoptedShip { target = ship, team = ship.teamNumber, startActive = true });
            var spawners = Merge(existingSpawners, collected.OfType<SectorSpawner>(), spawner => spawner, spawner => spawner);
            var modules = Merge(existingModules, CollectModules(root), module => module, module => module);

            return new ReconcileResult
            {
                Adopted = ships.entries,
                Spawners = spawners.entries,
                Modules = modules.entries,
                ObstacleField = SingleObstacleField(collected),
                StartPointMarker = SingleStartPointMarker(root),
                AppendedAdopt = ships.appended,
                AppendedSpawner = spawners.appended,
                AppendedModule = modules.appended,
                OrphanedAdopt = ships.orphaned,
                OrphanedSpawner = spawners.orphaned,
                OrphanedModule = modules.orphaned
            };
        }

        /// <summary>The listed entries whose node is still live, in their order, then one entry per unlisted live node.</summary>
        private static (T[] entries, int appended, int orphaned) Merge<T, TNode>(IReadOnlyList<T> listed,
            IEnumerable<TNode> live, Func<T, TNode> nodeOf, Func<TNode, T> entryFor)
        {
            listed ??= Array.Empty<T>();
            var nodes = live.ToList();
            var kept = listed.Where(entry => nodes.Contains(nodeOf(entry))).ToList();
            var keptNodes = kept.Select(nodeOf).ToList();
            var added = nodes.Where(node => !keptNodes.Contains(node)).Select(entryFor).ToList();
            return (kept.Concat(added).ToArray(), added.Count, listed.Count - kept.Count);
        }

        /// <summary>The field ON a recognised node: it usually rides a spawner node, which wins recognition; a bare field node yields the field itself.</summary>
        private static UpdatingAsteroidField SingleObstacleField(List<Component> collected)
        {
            UpdatingAsteroidField found = null;
            foreach (var c in collected)
            {
                if (!c.TryGetComponent<UpdatingAsteroidField>(out var field)) continue;
                if (found)
                    throw new InvalidOperationException(
                        $"Sector authors two asteroid fields ('{found.name}', '{field.name}'); a world has one obstacle field.");
                found = field;
            }
            return found;
        }

        private static StartPointMarker SingleStartPointMarker(Transform root)
        {
            var markers = root.GetComponentsInChildren<StartPointMarker>(true);
            if (markers.Length > 1)
                throw new InvalidOperationException(
                    $"Sector authors two start point markers ('{markers[0].name}', '{markers[1].name}'); a sector begins at one point.");
            return markers.Length == 1 ? markers[0] : null;
        }

        /// <summary>Root modules first, then a scoped child crawl: modules ON a recognised content node (e.g. ActivateOnToken on an adopted ship) are collected, its subtree is not.</summary>
        private static List<SectorModule> CollectModules(Transform root)
        {
            var list = new List<SectorModule>();
            root.GetComponents(list);
            CollectChildModules(root, list);
            return list;
        }

        private static void CollectChildModules(Transform parent, List<SectorModule> acc)
        {
            var scratch = new List<SectorModule>();
            for (var i = 0; i < parent.childCount; i++)
            {
                var child = parent.GetChild(i);
                child.GetComponents(scratch);
                acc.AddRange(scratch);
                if (!Recognized(child)) CollectChildModules(child, acc);
            }
        }

        /// <summary>Read-only drift check: recognised children not yet in the manifest, manifest entries pointing at deleted/unrecognised targets, and an obstacle-field or start-point slot that disagrees with what is authored.</summary>
        public static DriftReport ComputeDrift(
            Transform root, IReadOnlyList<AdoptedShip> adopted, IReadOnlyList<SectorSpawner> spawners,
            IReadOnlyList<SectorModule> modules = null, UpdatingAsteroidField obstacleField = null,
            StartPointMarker startPointMarker = null)
        {
            var live = Reconcile(root, adopted, spawners, modules);
            var unsynced = live.AppendedAdopt + live.AppendedSpawner + live.AppendedModule;
            var orphaned = live.OrphanedAdopt + live.OrphanedSpawner + live.OrphanedModule;
            if (live.ObstacleField != obstacleField)
            {
                if (live.ObstacleField) unsynced++;
                if (obstacleField) orphaned++;
            }
            if (live.StartPointMarker != startPointMarker)
            {
                if (live.StartPointMarker) unsynced++;
                if (startPointMarker) orphaned++;
            }
            return new DriftReport(unsynced, orphaned);
        }
    }
}
