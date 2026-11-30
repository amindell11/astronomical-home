using System;
using System.Collections;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using Asteroids.Visual;
using Substrate.Presentation;
using Substrate.Sessions;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Substrate.Sectors.Elements.Terrain
{
    /// <summary>
    /// One giant, indestructible, dead-still rock, placed when the run row asks for it: a field rock shape scaled
    /// up, centred on the play plane, set a little off the hunt's route from the start toward the sector centre on
    /// a bearing rolled per run. It collides through that shape's own convex rock collider mesh, statically; the
    /// collider's slice at the plane is covered by many circles the sector's asteroid field
    /// reports beside its own rocks, the field carves its moat, and a ship striking it takes that field's rock
    /// contact damage. It sits on the asteroid layer, so physics sight checks see it as they see any rock.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1864
    /// </summary>
    public sealed class GiantRock : SectorSpawner, ISectorRowReader
    {
        [Tooltip("The drawn appearance on the asteroid field's rock prefab. The giant takes one of its shapes per run, " +
                 "with that shape's paint, crease drawing and contour, so it wears the field's own rock look.")]
        [SerializeField] private DrawnAsteroidAppearance look;
        [Tooltip("The asteroid field's spawn settings. The giant collides through the same pre-cooked convex collider " +
                 "mesh a field rock of its rolled shape uses, scaled up, and the AI's circles are cut from that mesh. " +
                 "Its mesh list must line up with the look's shapes, index for index.")]
        [SerializeField] private AsteroidSpawnSettings rockSet;
        [Tooltip("The sector's asteroid field. Its rock contact law prices a ship striking the giant: the same grace, " +
                 "damage per delta-v, lethality and player hit cap as any rock.")]
        [SerializeField] private UpdatingAsteroidField field;
        [Tooltip("Shape indices the giant never rolls. Exclude a shape whose drawn mesh has a hole clean through it: " +
                 "at giant scale the hole shows open sky, while the convex collider fills it solid, so the player sees " +
                 "a gap they cannot fly through. Each index must name one of the look's shapes, and at least one " +
                 "shape must stay rollable.")]
        [SerializeField] private int[] excludedShapes = Array.Empty<int>();

        [Header("Size")]
        [Tooltip("Plane radius, in units, of the giant's widest reach in its slice at the play plane. About 18 fills " +
                 "most of the flight camera's view; raise it for a bigger island, lower it for a boulder.")]
        [SerializeField, Min(1f)] private float targetRadius = 18f;
        [Tooltip("Width, in units, of the ring around the giant the asteroid field leaves empty, so the player can " +
                 "skim its edge. About two ship lengths (6 u); 0 lets field rocks crowd its surface.")]
        [SerializeField, Min(0f)] private float moatWidth = 6f;
        [Tooltip("Rim circles the AI's obstacle sense covers the giant's edge with, plus one core circle. More hug its " +
                 "outline closer (each bulges past the edge by about 0.42 x radius x sin(180°/N), N this count) at the cost of " +
                 "more obstacle rows per scanning ship. 32 keeps the bulge under 1 u at radius 18.")]
        [SerializeField, Range(8, 64)] private int rimCircles = 32;
        [Tooltip("Most the giant may rise off the play plane toward the camera, in units; taller shapes are flattened " +
                 "along the plane's normal to fit. The flight camera sits 10 u above the plane, and anything past its " +
                 "near clip is cut away, leaving a hole in the rock. The slice at the plane is unchanged.")]
        [SerializeField, Min(0.1f)] private float maxRise = 8f;

        [Header("Placement")]
        [Tooltip("How far along the line from the start to the sector centre the giant sits, as a fraction of that " +
                 "line (0 at the start, 1 at the centre), rolled per run between these two. No effect when the start " +
                 "is the sector centre or authored placement is enabled.")]
        [SerializeField] private Vector2 alongRoute = new(0.3f, 0.7f);
        [Tooltip("Plane distance, in units, from that line to the giant's centre, rolled per run between these two on " +
                 "a side rolled per run. When the start is the sector centre this is the distance from the start, on a " +
                 "rolled bearing. Raised to the route margin past the moat when smaller. Unused when authored placement is enabled.")]
        [SerializeField] private Vector2 lateralOffset = new(38f, 48f);
        [Tooltip("Least plane gap, in units, between the moat's outer edge and the line from the start to the sector " +
                 "centre, so the hero's start and the hunt's opening route stay clear of the rock. Unused when authored placement is enabled.")]
        [SerializeField, Min(0f)] private float routeMargin = 6f;

        [Header("Authored placement")]
        [Tooltip("Spawn the giant rock even when the run row leaves giantRock off. Enable on authored sector layouts " +
                 "whose props are built around this rock, so it appears in every sector slot.")]
        [SerializeField] private bool alwaysSpawn;
        [Tooltip("Place the rock at this transform's exact plane position with a fixed shape and yaw instead of rolling " +
                 "per run. Enable when hand-placed props sit against the rock's silhouette.")]
        [SerializeField] private bool useAuthoredPlacement;
        [Tooltip("Shape index in the drawn look used when authored placement is enabled (0 to shape count minus 1, " +
                 "must not be listed in excluded shapes).")]
        [SerializeField, Min(0)] private int authoredShape;
        [Tooltip("Rotation around the play-plane normal, in degrees, used when authored placement is enabled (0 to 360).")]
        [SerializeField] private float authoredYaw;

        private readonly List<DetectedObstacle> obstacles = new();
        private GameObject rock;

        /// <summary>The giant's covering circles, live from production to teardown; empty while it has none.</summary>
        public IReadOnlyList<DetectedObstacle> Obstacles => obstacles;

        /// <summary>The cleared ring around the giant in absolute plane space; null while it has none.</summary>
        public ExclusionVolume? Moat { get; private set; }

        public void CheckRow(SectorEntry row)
        {
            if (!alwaysSpawn && !row.giantRock) return;
            if (!look || !field || !rockSet)
                throw new InvalidOperationException(
                    $"GiantRock on '{name}' places the row's giant rock, and it lacks its look, asteroid field or rock set.");
            if (rockSet.meshInfos == null || rockSet.meshInfos.Length != look.ShapeCount)
                throw new InvalidOperationException(
                    $"GiantRock on '{name}': rock set '{rockSet.name}' has {rockSet.meshInfos?.Length ?? 0} meshes, and its look has {look.ShapeCount} shapes; they must match index for index.");
            foreach (var index in excludedShapes)
                if (index < 0 || index >= look.ShapeCount)
                    throw new InvalidOperationException(
                        $"GiantRock on '{name}' excludes shape {index}, and its look has shapes 0 to {look.ShapeCount - 1}.");
            if (RollableShapes(look.ShapeCount, excludedShapes).Count == 0)
                throw new InvalidOperationException($"GiantRock on '{name}' excludes every shape of its look.");
            if (useAuthoredPlacement)
            {
                if (authoredShape < 0 || authoredShape >= look.ShapeCount)
                    throw new InvalidOperationException(
                        $"GiantRock on '{name}' authors shape {authoredShape}, and its look has shapes 0 to {look.ShapeCount - 1}.");
                if (Array.IndexOf(excludedShapes, authoredShape) >= 0)
                    throw new InvalidOperationException(
                        $"GiantRock on '{name}' authors shape {authoredShape}, which is excluded.");
            }
            foreach (var info in rockSet.meshInfos)
                if (!info.colliderMesh)
                    throw new InvalidOperationException(
                        $"GiantRock on '{name}': rock set '{rockSet.name}' has a mesh with no collider mesh.");
        }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            Clear();
            if (!alwaysSpawn && !ctx.Row.giantRock) yield break;
            if (!ctx.Sector)
                throw new InvalidOperationException($"GiantRock on '{name}' needs its sector to place the rock.");

            var yaw = useAuthoredPlacement ? authoredYaw : Random.Range(0f, 360f);
            var pose = Quaternion.AngleAxis(yaw, GamePlane.Normal);
            var shape = useAuthoredPlacement ? authoredShape : RollShape(look.ShapeCount, excludedShapes);
            var surface = look.BuildBareCopy(shape, transform);
            rock = surface.gameObject;
            rock.name = "Giant rock";
            rock.layer = LayerIds.Asteroid;

            var mesh = rockSet.meshInfos[shape].colliderMesh;
            var circles = SliceCover.Cover(SliceCover.Slice(mesh.vertices, mesh.triangles, pose), rimCircles);
            var unitReach = 0f;
            foreach (var circle in circles)
                unitReach = Mathf.Max(unitReach, circle.center.magnitude + circle.radius);
            var scale = targetRadius / unitReach;

            var centre = useAuthoredPlacement
                ? GamePlane.WorldPointToPlane(transform.position)
                : Place(ctx.Sector.StartPoint, GamePlane.WorldPointToPlane(ctx.Sector.transform.position),
                    targetRadius + moatWidth, alongRoute, lateralOffset, routeMargin);
            rock.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(centre), pose);
            // The pose turns only about the normal, so local -z is the rise toward the camera.
            var rise = -surface.sharedMesh.bounds.min.z;
            rock.transform.localScale = new Vector3(scale, scale, Mathf.Min(scale, maxRise / rise));
            var hull = rock.AddComponent<MeshCollider>();
            hull.convex = true;
            hull.sharedMesh = mesh;
            rock.AddComponent<GiantRockContact>().Initialize(field);
            PresentationApplier.Apply(rock, ctx.PresentationEnabled);

            foreach (var circle in circles)
                obstacles.Add(new DetectedObstacle(GamePlane.PlanePointToWorld(centre + circle.center * scale),
                    circle.radius * scale, hull));
            Moat = new ExclusionVolume { Center = centre, Radius = targetRadius + moatWidth };
        }

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            Clear();
            yield break;
        }

        /// <summary>
        /// The giant's plane centre: <paramref name="alongRoute"/> of the way from the start to the centre, then
        /// <paramref name="lateralOffset"/> to a rolled side, never closer to that line than the moat plus
        /// <paramref name="routeMargin"/>. A start on the centre leaves only the offset, on a rolled bearing.
        /// </summary>
        internal static Vector2 Place(Vector2 start, Vector2 centre, float moatReach, Vector2 alongRoute,
            Vector2 lateralOffset, float routeMargin)
        {
            var route = centre - start;
            var length = route.magnitude;
            var bearing = Random.Range(0f, 2f * Mathf.PI);
            var forward = length > 1e-3f ? route / length : new Vector2(Mathf.Cos(bearing), Mathf.Sin(bearing));
            var side = Random.value < 0.5f ? -1f : 1f;
            var beside = new Vector2(-forward.y, forward.x) * side;
            var along = Random.Range(alongRoute.x, alongRoute.y) * length;
            var lateral = Mathf.Max(Random.Range(lateralOffset.x, lateralOffset.y), moatReach + routeMargin);
            return start + forward * along + beside * lateral;
        }

        internal static int RollShape(int shapeCount, int[] excluded)
        {
            var rollable = RollableShapes(shapeCount, excluded);
            return rollable[Random.Range(0, rollable.Count)];
        }

        private static List<int> RollableShapes(int shapeCount, int[] excluded)
        {
            var rollable = new List<int>(shapeCount);
            for (var i = 0; i < shapeCount; i++)
                if (Array.IndexOf(excluded, i) < 0) rollable.Add(i);
            return rollable;
        }

        private void Clear()
        {
            obstacles.Clear();
            Moat = null;
            if (!rock) return;
            Destroy(rock);
            rock = null;
        }
    }
}
