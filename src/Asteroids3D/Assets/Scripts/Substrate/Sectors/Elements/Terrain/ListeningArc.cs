using System;
using System.Collections;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using Substrate.Presentation;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Terrain
{
    /// <summary>
    /// An authored set piece placed in every sector its faction is dealt to: two cliff shoulders with a flyable gap,
    /// a receiver bank and a tilted relay, set on the line from the start to the sector centre with the piece's
    /// local +Y along it. Each solid collider collides, stops shots and blocks sight as any rock does; its slice at
    /// the play plane is covered by circles the sector's asteroid field reports to the AI, the field leaves a moat
    /// around it and keeps the gap's lane clear, and a ship striking it takes that field's rock contact damage.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1831
    /// </summary>
    public sealed class ListeningArc : SectorSpawner, ISectorRowReader
    {
        [Tooltip("The faction whose sectors carry the arc. A run deals factions to sectors in a fresh order, so the " +
                 "arc follows this faction to whichever sector it lands in.")]
        [SerializeField] private Faction faction;
        [Tooltip("The authored arc: flown along its local +Y, gap centred on its pivot, laid out on its local z = 0 " +
                 "plane. Every solid collider in it must be a mesh or sphere collider.")]
        [SerializeField] private GameObject piece;
        [Tooltip("The sector's asteroid field. Its rock contact law prices a ship striking the arc: the same grace, " +
                 "damage per delta-v, lethality and player hit cap as any rock.")]
        [SerializeField] private UpdatingAsteroidField field;

        [Tooltip("How far along the line from the start to the sector centre the gap sits, as a fraction of that line " +
                 "(0 at the start, 1 at the centre).")]
        [SerializeField, Range(0f, 1f)] private float alongRoute = 0.35f;
        [Tooltip("Plane distance, in units, from the start to the gap when the start is the sector centre; the arc " +
                 "then faces plane up.")]
        [SerializeField, Min(0f)] private float fallbackDistance = 45f;
        [Tooltip("Rim circles the AI's obstacle sense covers each solid's edge with, plus one core circle. More hug " +
                 "the outline closer at the cost of more obstacle rows per scanning ship.")]
        [SerializeField, Range(8, 64)] private int rimCircles = 16;
        [Tooltip("Width, in units, of the ring around each solid the asteroid field leaves empty. 0 lets field rocks " +
                 "crowd its surface.")]
        [SerializeField, Min(0f)] private float moatWidth = 6f;
        [Tooltip("Radius, in units, of the clearing centred on the gap that the asteroid field leaves empty, so the " +
                 "flight lane through the gap and just past it stays open.")]
        [SerializeField, Min(0f)] private float gapClearing = 14f;

        private readonly List<DetectedObstacle> obstacles = new();
        private readonly List<ExclusionVolume> clearings = new();
        private GameObject arc;

        /// <summary>The arc's covering circles, live from production to teardown; empty while it has none.</summary>
        public IReadOnlyList<DetectedObstacle> Obstacles => obstacles;

        /// <summary>The gap's clearing and one ring per solid, in absolute plane space; empty while the arc has none.</summary>
        public IReadOnlyList<ExclusionVolume> Clearings => clearings;

        public void CheckRow(SectorEntry row)
        {
            if (!faction || !piece || !field)
                throw new InvalidOperationException(
                    $"ListeningArc on '{name}' places the arc in its faction's sectors, and it lacks its faction, piece or asteroid field.");
        }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            Clear();
            if (!Places(ctx.Row)) yield break;
            if (!ctx.Sector)
                throw new InvalidOperationException($"ListeningArc on '{name}' needs its sector to place the arc.");

            var (gap, heading) = Place(ctx.Sector.StartPoint, GamePlane.WorldPointToPlane(ctx.Sector.transform.position),
                alongRoute, fallbackDistance);
            arc = Instantiate(piece, GamePlane.PlanePointToWorld(gap), Turn(heading), transform);
            arc.name = piece.name;
            clearings.Add(new ExclusionVolume { Center = gap, Radius = gapClearing });

            foreach (var solid in arc.GetComponentsInChildren<Collider>())
            {
                if (solid.isTrigger) continue;
                if (!solid.TryGetComponent<GiantRockContact>(out var contact))
                    contact = solid.gameObject.AddComponent<GiantRockContact>();
                contact.Initialize(field);
                var reach = Cover(solid, rimCircles, obstacles);
                if (reach > 0f)
                    clearings.Add(new ExclusionVolume
                        { Center = GamePlane.WorldPointToPlane(solid.bounds.center), Radius = reach + moatWidth });
            }
            PresentationApplier.Apply(arc, ctx.PresentationEnabled);
        }

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            Clear();
            yield break;
        }

        internal bool Places(SectorEntry row) => row.faction && row.faction == faction;

        /// <summary>The gap's plane point and the route heading the arc's +Y turns to.</summary>
        internal static (Vector2 gap, Vector2 heading) Place(Vector2 start, Vector2 centre, float alongRoute,
            float fallbackDistance)
        {
            var route = centre - start;
            if (route.magnitude <= 1e-3f) return (start + Vector2.up * fallbackDistance, Vector2.up);
            return (start + route * alongRoute, route.normalized);
        }

        /// <summary>Turns the piece's local +Y onto the plane <paramref name="heading"/>, keeping its local z on the plane's.</summary>
        internal static Quaternion Turn(Vector2 heading) =>
            Quaternion.LookRotation(Vector3.Cross(GamePlane.Right, GamePlane.Forward),
                GamePlane.PlaneDirToWorld(heading));

        /// <summary>
        /// Adds circles covering <paramref name="solid"/>'s slice at the play plane to <paramref name="into"/>, and
        /// returns their farthest reach from the plane point under the collider's bounds centre; 0 when the solid
        /// misses the plane.
        /// </summary>
        internal static float Cover(Collider solid, int rimCircles, List<DetectedObstacle> into)
        {
            var anchor = GamePlane.WorldPointToPlane(solid.bounds.center);
            DetectedObstacle.PlaneCircle[] circles;
            switch (solid)
            {
                case MeshCollider hull:
                {
                    var mesh = hull.sharedMesh;
                    var vertices = mesh.vertices;
                    var origin = GamePlane.PlanePointToWorld(anchor);
                    for (var i = 0; i < vertices.Length; i++)
                        vertices[i] = hull.transform.TransformPoint(vertices[i]) - origin;
                    var slice = SliceCover.Slice(vertices, mesh.triangles, Quaternion.identity);
                    circles = slice.Count == 0
                        ? Array.Empty<DetectedObstacle.PlaneCircle>()
                        : SliceCover.Cover(slice, rimCircles);
                    break;
                }
                case SphereCollider sphere:
                {
                    var scale = sphere.transform.lossyScale;
                    var radius = sphere.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
                    var centre = sphere.transform.TransformPoint(sphere.center);
                    var height = Vector3.Dot(centre - GamePlane.Origin, GamePlane.Normal);
                    circles = Mathf.Abs(height) >= radius
                        ? Array.Empty<DetectedObstacle.PlaneCircle>()
                        : new[]
                        {
                            new DetectedObstacle.PlaneCircle(GamePlane.WorldPointToPlane(centre) - anchor,
                                Mathf.Sqrt(radius * radius - height * height))
                        };
                    break;
                }
                default:
                    throw new InvalidOperationException(
                        $"ListeningArc covers only mesh and sphere colliders, and '{solid.name}' has a {solid.GetType().Name}.");
            }

            var reach = 0f;
            foreach (var circle in circles)
            {
                into.Add(new DetectedObstacle(GamePlane.PlanePointToWorld(anchor + circle.center), circle.radius, solid));
                reach = Mathf.Max(reach, circle.center.magnitude + circle.radius);
            }
            return reach;
        }

        private void Clear()
        {
            obstacles.Clear();
            clearings.Clear();
            if (!arc) return;
            Destroy(arc);
            arc = null;
        }
    }
}
