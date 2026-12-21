using System.Collections.Generic;
using Ships.Presentation;
using UnityEngine;
using UnityEngine.Rendering;

namespace Substrate.Sectors.Elements.Hunt
{
    /// <summary>
    /// One patrol's sight: a single non-overlapping silhouette of the forward cone and close-sight disc in the
    /// game plane, parented to the ship with parent scale compensated so local units match world sight radii.
    /// Draws unoccluded on the minimap and, on a play-view child behind the ship plane, raycast-clipped against
    /// asteroids with a soft radial veil and a crisp perimeter rim so cover shadows read directly in space.
    /// <see cref="SetMode"/> tints both faint on the route, red while seeing, and amber while
    /// chasing or searching without sight. The wedge fades with its ship's HUD opacity.
    /// </summary>
    public sealed class PatrolSightWedge : MonoBehaviour
    {
        private static readonly Color Faint = new(1f, .45f, .4f, .18f);
        private static readonly Color Seeing = new(1f, .12f, .08f, .7f);
        private static readonly Color Seeking = new(1f, .62f, .1f, .55f);

        private static readonly Color WorldFaint = new(.95f, .93f, .9f, .32f);
        private static readonly Color WorldSeeing = new(1f, .14f, .1f, .72f);
        private static readonly Color WorldSeeking = new(1f, .62f, .12f, .52f);

        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private const float ConeAngleStepDegrees = 1.5f;
        private const float ArcAngleStepDegrees = 8f;
        private const float RimWidth = .38f;
        private const float WorldPlaneDepth = 1f;
        private const byte FillCenterAlpha = 64;
        private const byte FillFarAlpha = 22;

        private Mesh minimapMesh;
        private Material tint;
        private Mesh worldMesh;
        private Material worldTint;

        private ShipVisualRig rig;
        private Color minimapMode;
        private Color worldMode;
        private float appliedOpacity;

        private LayerMask occluderMask;
        private readonly List<Vector3> sampleDirs = new();
        private readonly List<float> sampleRadii = new();
        private float maxExtent;
        private bool closedLoop;

        private Vector3[] worldVertices;
        private Color32[] worldColors;

        private int OuterEdges => closedLoop ? sampleDirs.Count : sampleDirs.Count - 1;

        public void Build(HuntFeelProfile feel, Material source, ShipVisualRig rig, LayerMask occluderMask)
        {
            this.rig = rig;
            this.occluderMask = occluderMask;
            var shipScale = transform.parent.lossyScale;
            transform.localScale = new Vector3(1f / shipScale.x, 1f / shipScale.y, 1f / shipScale.z);
            BuildSamples(feel.coneDegrees, feel.sightRadius, feel.closeSightRadius);

            var count = sampleDirs.Count;
            var outline = new Vector3[count + 1];
            for (var i = 0; i < count; i++)
                outline[i + 1] = sampleDirs[i] * sampleRadii[i];
            var triangles = FanTriangles();
            gameObject.layer = LayerIds.MinimapEnemy;
            minimapMesh = Show(gameObject, source, out tint);
            minimapMesh.SetVertices(outline);
            minimapMesh.SetTriangles(triangles, 0);

            var world = new GameObject("Patrol sight (world)");
            world.transform.SetParent(transform, false);
            world.transform.localPosition = new Vector3(0f, 0f, WorldPlaneDepth);
            worldVertices = new Vector3[count + 1 + (closedLoop ? count : count + 1) * 4];
            worldColors = new Color32[worldVertices.Length];
            worldColors[0] = new Color32(255, 255, 255, FillCenterAlpha);
            for (var v = count + 1; v < worldVertices.Length; v += 4)
            {
                triangles.AddRange(new[] { v, v + 1, v + 2, v, v + 2, v + 3 });
                worldColors[v] = worldColors[v + 1] = new Color32(255, 255, 255, 255);
                worldColors[v + 2] = worldColors[v + 3] = new Color32(255, 255, 255, 0);
            }
            worldMesh = Show(world, source, out worldTint);
            worldMesh.MarkDynamic();
            worldMesh.SetVertices(worldVertices);
            worldMesh.SetTriangles(triangles, 0, false);
            SetMode(PatrolMode.Route, false);
            UpdateWorldMesh();
        }

        private static Mesh Show(GameObject target, Material source, out Material tint)
        {
            var mesh = new Mesh { name = target.name, hideFlags = HideFlags.HideAndDontSave };
            tint = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            target.AddComponent<MeshFilter>().sharedMesh = mesh;
            var meshRenderer = target.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = tint;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            return mesh;
        }

        public void SetMode(PatrolMode mode, bool seeing)
        {
            var route = mode == PatrolMode.Route;
            minimapMode = seeing ? Seeing : route ? Faint : Seeking;
            worldMode = seeing ? WorldSeeing : route ? WorldFaint : WorldSeeking;
            ApplyTint(HudOpacity);
        }

        private void LateUpdate()
        {
            UpdateWorldMesh();
            var opacity = HudOpacity;
            if (opacity != appliedOpacity) ApplyTint(opacity);
        }

        private float HudOpacity => rig ? rig.HudOpacity : 1f;

        private void ApplyTint(float opacity)
        {
            var minimap = minimapMode;
            minimap.a *= opacity;
            tint.SetColor(ColorId, minimap);
            var world = worldMode;
            world.a *= opacity;
            worldTint.SetColor(ColorId, world);
            appliedOpacity = opacity;
        }

        private void OnDestroy()
        {
            DestroyImmediate(minimapMesh);
            DestroyImmediate(worldMesh);
            DestroyImmediate(tint);
            DestroyImmediate(worldTint);
        }

        private void BuildSamples(float coneDegrees, float sightRadius, float closeRadius)
        {
            maxExtent = Mathf.Max(coneDegrees > 0f ? sightRadius : 0f, closeRadius);
            closedLoop = true;
            if (coneDegrees <= 0f || coneDegrees >= 360f || closeRadius >= sightRadius)
            {
                AddArc(0f, Mathf.PI * 2f, 36, maxExtent);
                return;
            }

            var half = coneDegrees * .5f * Mathf.Deg2Rad;
            AddArc(-half, half, Mathf.Max(8, Mathf.CeilToInt(coneDegrees / ConeAngleStepDegrees)), sightRadius);
            closedLoop = closeRadius > 0f;
            if (closedLoop)
                AddArc(half, Mathf.PI * 2f - half,
                    Mathf.Max(8, Mathf.CeilToInt((360f - coneDegrees) / ArcAngleStepDegrees)), closeRadius);
        }

        // Angles run clockwise from local +Y, the ship nose.
        private void AddArc(float from, float to, int steps, float radius)
        {
            for (var i = 0; i <= steps; i++)
            {
                var angle = Mathf.Lerp(from, to, i / (float)steps);
                sampleDirs.Add(new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f));
                sampleRadii.Add(radius);
            }
        }

        private List<int> FanTriangles()
        {
            var triangles = new List<int>();
            for (var i = 0; i < OuterEdges; i++)
            {
                var next = (i + 1) % sampleDirs.Count;
                if (sampleDirs[i] == sampleDirs[next]) continue;
                triangles.Add(0);
                triangles.Add(1 + i);
                triangles.Add(1 + next);
            }
            return triangles;
        }

        private void UpdateWorldMesh()
        {
            var count = sampleDirs.Count;
            var origin = transform.position;
            var invMax = maxExtent > 1e-4f ? 1f / maxExtent : 0f;

            for (var i = 0; i < count; i++)
            {
                var radius = sampleRadii[i];
                var worldDir = transform.TransformDirection(sampleDirs[i]).normalized;
                if (Physics.Raycast(origin, worldDir, out var hit, radius, occluderMask, QueryTriggerInteraction.Ignore))
                    radius = hit.distance;
                worldVertices[1 + i] = sampleDirs[i] * radius;
                var alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(FillCenterAlpha, FillFarAlpha, radius * invMax));
                worldColors[1 + i] = new Color32(255, 255, 255, alpha);
            }

            var rim = count + 1;
            for (var i = 0; i < OuterEdges; i++)
                WriteRimQuad(ref rim, worldVertices[1 + i], worldVertices[1 + (i + 1) % count]);
            if (!closedLoop)
            {
                WriteRimQuad(ref rim, Vector3.zero, worldVertices[1]);
                WriteRimQuad(ref rim, worldVertices[count], Vector3.zero);
            }

            worldMesh.SetVertices(worldVertices);
            worldMesh.SetColors(worldColors);
            worldMesh.RecalculateBounds();
        }

        private void WriteRimQuad(ref int v, Vector3 a, Vector3 b)
        {
            var edge = b - a;
            // Too short to have a steady direction, so it gets no rim.
            var tangent = edge.magnitude > 1e-3f ? edge.normalized : Vector3.zero;
            var inward = new Vector3(tangent.y, -tangent.x, 0f) * RimWidth;
            worldVertices[v++] = a;
            worldVertices[v++] = b;
            worldVertices[v++] = b + inward;
            worldVertices[v++] = a + inward;
        }
    }
}
