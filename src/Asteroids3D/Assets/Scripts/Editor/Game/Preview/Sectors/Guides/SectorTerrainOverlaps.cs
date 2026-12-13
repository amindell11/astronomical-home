using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Asteroids.Fields.Core;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Unity.Collections;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Sectors.Guides
{
    internal static class SectorTerrainOverlaps
    {
        internal static IReadOnlyList<(string Message, Vector2 At)> Find(Sector sector,
            IReadOnlyList<(string Label, ExclusionVolume Clearing, float InteractionRadius)> sites)
        {
            var bodies = new List<(Component Owner, ExclusionFootprint Footprint)>();
            foreach (var cover in sector.GetComponentsInChildren<FixedCover>())
                foreach (var footprint in cover.PreviewFootprints())
                    bodies.Add((cover, footprint));

            var spawner = sector.Spawners.OfType<AsteroidFieldSpawner>().FirstOrDefault();
            var settings = spawner ? spawner.PreviewRocks(sector) : null;
            if (settings && settings.meshInfos != null)
            {
                foreach (var rock in sector.GetComponentsInChildren<PlacedRock>())
                {
                    if (rock.GetComponent<FixedCover>()) continue;
                    if (rock.meshIndex < 0 || rock.meshIndex >= settings.meshInfos.Length) continue;
                    var mesh = settings.meshInfos[rock.meshIndex].colliderMesh;
                    if (!mesh) continue;
                    var points = MeshOutline(mesh, rock.transform.localToWorldMatrix);
                    bodies.Add((rock, new ExclusionFootprint(new[] { points })));
                }
            }

            var warnings = new List<(string Message, Vector2 At)>();
            var reportedSites = new HashSet<(Component, string, Vector2)>();
            var pairs = new HashSet<(Component, Component)>();
            for (var i = 0; i < bodies.Count; i++)
            {
                var body = bodies[i];
                foreach (var site in sites)
                {
                    if (body.Footprint.Within(site.Clearing.Center, site.Clearing.Radius) &&
                        reportedSites.Add((body.Owner, site.Label, site.Clearing.Center)))
                        warnings.Add(($"{body.Owner.name} overlaps {site.Label} clearance", body.Footprint.Bounds.center));
                }

                for (var j = 0; j < i; j++)
                {
                    var other = bodies[j];
                    if (body.Owner == other.Owner || pairs.Contains((other.Owner, body.Owner)) ||
                        pairs.Contains((body.Owner, other.Owner)) || !Intersects(body.Footprint, other.Footprint)) continue;
                    pairs.Add((body.Owner, other.Owner));
                    var a = body.Footprint.Bounds;
                    var b = other.Footprint.Bounds;
                    var center = new Vector2((Mathf.Max(a.xMin, b.xMin) + Mathf.Min(a.xMax, b.xMax)) * 0.5f,
                        (Mathf.Max(a.yMin, b.yMin) + Mathf.Min(a.yMax, b.yMax)) * 0.5f);
                    warnings.Add(($"{body.Owner.name} overlaps {other.Owner.name}", center));
                }
            }

            return warnings;
        }

        internal static Vector2[] MeshOutline(Mesh mesh, Matrix4x4 pose)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
            using var vertices = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(vertices);
            var points = new List<Vector2>(vertices.Length);
            foreach (var vertex in vertices)
                points.Add(GamePlane.WorldPointToPlane(pose.MultiplyPoint3x4(vertex)));
            return ExclusionFootprint.ConvexHull(points);
        }

        internal static bool Intersects(ExclusionFootprint a, ExclusionFootprint b)
        {
            if (!a.Bounds.Overlaps(b.Bounds)) return false;
            foreach (var polygon in a.Polygons)
                foreach (var other in b.Polygons)
                    if (!SeparatedByEdge(polygon, other) && !SeparatedByEdge(other, polygon)) return true;
            return false;
        }

        private static bool SeparatedByEdge(Vector2[] polygon, Vector2[] other)
        {
            for (int i = 0, j = polygon.Length - 1; i < polygon.Length; j = i++)
            {
                var edge = polygon[i] - polygon[j];
                var axis = new Vector2(-edge.y, edge.x);
                Range(polygon, axis, out var min, out var max);
                Range(other, axis, out var otherMin, out var otherMax);
                if (max <= otherMin || otherMax <= min) return true;
            }
            return false;
        }

        private static void Range(Vector2[] polygon, Vector2 axis, out float min, out float max)
        {
            min = max = Vector2.Dot(polygon[0], axis);
            for (var i = 1; i < polygon.Length; i++)
            {
                var projection = Vector2.Dot(polygon[i], axis);
                min = Mathf.Min(min, projection);
                max = Mathf.Max(max, projection);
            }
        }
    }
}
