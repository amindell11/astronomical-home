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

        private MeshFilter meshFilter;
        private MeshRenderer meshRenderer;
        private Mesh minimapMesh;
        private Material tint;

        private MeshFilter worldFilter;
        private MeshRenderer worldRenderer;
        private Mesh worldMesh;
        private Material worldTint;

        private ShipVisualRig rig;
        private Color minimapMode;
        private Color worldMode;
        private float appliedOpacity;
        private bool modeChanged;

        private LayerMask occluderMask;
        private Vector3[] sampleDirs;
        private float[] sampleAngles;
        private float[] sampleMaxRadii;
        private float maxExtent;
        private bool closedLoop;

        private Vector3[] worldVertices;
        private Color32[] worldColors;
        private int[] worldTriangles;
        private Vector3[] clippedPoints;

        public void Build(HuntFeelProfile feel, Material source, ShipVisualRig rig, LayerMask occluderMask = default)
        {
            this.rig = rig;
            this.occluderMask = occluderMask;
            CompensateParentScale();
            BuildSamples(feel.coneDegrees, feel.sightRadius, feel.closeSightRadius);

            meshFilter = gameObject.AddComponent<MeshFilter>();
            meshRenderer = gameObject.AddComponent<MeshRenderer>();
            minimapMesh = BuildMinimapMesh();
            minimapMesh.hideFlags = HideFlags.HideAndDontSave;
            meshFilter.sharedMesh = minimapMesh;
            tint = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            meshRenderer.sharedMaterial = tint;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            gameObject.layer = LayerIds.MinimapEnemy;

            var world = new GameObject("Patrol sight (world)");
            world.transform.SetParent(transform, false);
            world.transform.localPosition = new Vector3(0f, 0f, WorldPlaneDepth);
            worldFilter = world.AddComponent<MeshFilter>();
            worldMesh = new Mesh { name = "Patrol sight (world)", hideFlags = HideFlags.HideAndDontSave };
            worldMesh.MarkDynamic();
            AllocateWorldBuffers();
            worldFilter.sharedMesh = worldMesh;
            worldRenderer = world.AddComponent<MeshRenderer>();
            worldTint = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            worldRenderer.sharedMaterial = worldTint;
            worldRenderer.shadowCastingMode = ShadowCastingMode.Off;
            worldRenderer.receiveShadows = false;
            SetMode(PatrolMode.Route, false);
            UpdateWorldMesh();
        }

        public void SetMode(PatrolMode mode, bool seeing)
        {
            var route = mode == PatrolMode.Route;
            minimapMode = seeing ? Seeing : route ? Faint : Seeking;
            worldMode = seeing ? WorldSeeing : route ? WorldFaint : WorldSeeking;
            modeChanged = true;
            ApplyHudFade();
        }

        private void LateUpdate()
        {
            if (sampleDirs != null && sampleDirs.Length > 0 && occluderMask != 0)
                UpdateWorldMesh();
            ApplyHudFade();
        }

        private void ApplyHudFade()
        {
            var opacity = rig ? rig.HudOpacity : 1f;
            if (!modeChanged && opacity == appliedOpacity) return;
            var minimap = minimapMode;
            minimap.a *= opacity;
            tint.SetColor(ColorId, minimap);
            var world = worldMode;
            world.a *= opacity;
            worldTint.SetColor(ColorId, world);
            appliedOpacity = opacity;
            modeChanged = false;
        }

        private void OnDestroy()
        {
            if (meshFilter) meshFilter.sharedMesh = null;
            if (meshRenderer) meshRenderer.sharedMaterial = null;
            if (worldFilter) worldFilter.sharedMesh = null;
            if (worldRenderer) worldRenderer.sharedMaterial = null;
            if (minimapMesh) DestroyImmediate(minimapMesh);
            if (worldMesh) DestroyImmediate(worldMesh);
            if (tint) DestroyImmediate(tint);
            if (worldTint) DestroyImmediate(worldTint);
            minimapMesh = null;
            worldMesh = null;
            tint = null;
            worldTint = null;
        }

        private void CompensateParentScale()
        {
            if (!transform.parent) return;
            var parentScale = transform.parent.lossyScale;
            transform.localScale = new Vector3(
                SafeInverse(parentScale.x),
                SafeInverse(parentScale.y),
                SafeInverse(parentScale.z));
        }

        private static float SafeInverse(float s) => Mathf.Abs(s) > 1e-4f ? 1f / s : 1f;

        private void BuildSamples(float coneDegrees, float sightRadius, float closeRadius)
        {
            var dirs = new List<Vector3>();
            var angles = new List<float>();
            var radii = new List<float>();
            var hasCone = sightRadius > 0f && coneDegrees > 0f;
            var hasClose = closeRadius > 0f;
            maxExtent = Mathf.Max(hasCone ? sightRadius : 0f, hasClose ? closeRadius : 0f);

            if (!hasCone && !hasClose)
            {
                sampleDirs = System.Array.Empty<Vector3>();
                sampleAngles = System.Array.Empty<float>();
                sampleMaxRadii = System.Array.Empty<float>();
                closedLoop = false;
                return;
            }

            if ((hasCone && coneDegrees >= 360f) || (hasClose && (!hasCone || closeRadius >= sightRadius)))
            {
                const int segments = 36;
                for (var i = 0; i < segments; i++)
                {
                    var a = i * Mathf.PI * 2f / segments;
                    AddSample(dirs, angles, radii, a, maxExtent);
                }
                closedLoop = true;
            }
            else if (hasCone && hasClose)
            {
                var half = coneDegrees * .5f * Mathf.Deg2Rad;
                var coneSteps = Mathf.Max(8, Mathf.CeilToInt(coneDegrees / ConeAngleStepDegrees));
                for (var i = 0; i <= coneSteps; i++)
                {
                    var a = Mathf.Lerp(-half, half, i / (float)coneSteps);
                    AddSample(dirs, angles, radii, a, sightRadius);
                }
                var backDegrees = 360f - coneDegrees;
                var arcSteps = Mathf.Max(8, Mathf.CeilToInt(backDegrees / ArcAngleStepDegrees));
                var startBack = half;
                var endBack = Mathf.PI * 2f - half;
                for (var i = 0; i <= arcSteps; i++)
                {
                    var a = Mathf.Lerp(startBack, endBack, i / (float)arcSteps);
                    AddSample(dirs, angles, radii, a, closeRadius);
                }
                closedLoop = true;
            }
            else
            {
                var half = coneDegrees * .5f * Mathf.Deg2Rad;
                var coneSteps = Mathf.Max(8, Mathf.CeilToInt(coneDegrees / ConeAngleStepDegrees));
                for (var i = 0; i <= coneSteps; i++)
                {
                    var a = Mathf.Lerp(-half, half, i / (float)coneSteps);
                    AddSample(dirs, angles, radii, a, sightRadius);
                }
                closedLoop = false;
            }

            sampleDirs = dirs.ToArray();
            sampleAngles = angles.ToArray();
            sampleMaxRadii = radii.ToArray();
        }

        // Bisector along local +Y, the ship nose; clockwise as angle increases.
        private static void AddSample(List<Vector3> dirs, List<float> angles, List<float> radii, float angle, float radius)
        {
            dirs.Add(new Vector3(Mathf.Sin(angle), Mathf.Cos(angle), 0f));
            angles.Add(angle);
            radii.Add(radius);
        }

        private Mesh BuildMinimapMesh()
        {
            var mesh = new Mesh { name = "Patrol sight" };
            var count = sampleDirs.Length;
            if (count < 2) return mesh;

            var verts = new Vector3[count + 1];
            verts[0] = Vector3.zero;
            for (var i = 0; i < count; i++)
                verts[i + 1] = sampleDirs[i] * sampleMaxRadii[i];

            var tris = new List<int>(count * 3);
            var pairCount = closedLoop ? count : count - 1;
            for (var i = 0; i < pairCount; i++)
            {
                var next = (i + 1) % count;
                if (SameAngle(sampleAngles[i], sampleAngles[next])) continue;
                tris.Add(0);
                tris.Add(1 + i);
                tris.Add(1 + next);
            }

            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void AllocateWorldBuffers()
        {
            var count = sampleDirs.Length;
            if (count < 2)
            {
                clippedPoints = System.Array.Empty<Vector3>();
                worldVertices = System.Array.Empty<Vector3>();
                worldColors = System.Array.Empty<Color32>();
                worldTriangles = System.Array.Empty<int>();
                return;
            }

            clippedPoints = new Vector3[count];
            var rimSegments = closedLoop ? count : count + 1;
            var fillVerts = count + 1;
            worldVertices = new Vector3[fillVerts + rimSegments * 4];
            worldColors = new Color32[worldVertices.Length];

            var tris = new List<int>(count * 3 + rimSegments * 6);
            var pairCount = closedLoop ? count : count - 1;
            for (var i = 0; i < pairCount; i++)
            {
                var next = (i + 1) % count;
                if (SameAngle(sampleAngles[i], sampleAngles[next])) continue;
                tris.Add(0);
                tris.Add(1 + i);
                tris.Add(1 + next);
            }

            var rimBase = fillVerts;
            for (var s = 0; s < rimSegments; s++)
            {
                var v = rimBase + s * 4;
                tris.Add(v);
                tris.Add(v + 1);
                tris.Add(v + 2);
                tris.Add(v);
                tris.Add(v + 2);
                tris.Add(v + 3);
            }

            worldTriangles = tris.ToArray();
            worldColors[0] = new Color32(255, 255, 255, FillCenterAlpha);
            for (var s = 0; s < rimSegments; s++)
            {
                var v = rimBase + s * 4;
                worldColors[v] = new Color32(255, 255, 255, 255);
                worldColors[v + 1] = new Color32(255, 255, 255, 255);
                worldColors[v + 2] = new Color32(255, 255, 255, 0);
                worldColors[v + 3] = new Color32(255, 255, 255, 0);
            }
        }

        internal void UpdateWorldMesh()
        {
            var count = sampleDirs.Length;
            if (count < 2) return;

            var origin = transform.position;
            worldVertices[0] = Vector3.zero;
            var invMax = maxExtent > 1e-4f ? 1f / maxExtent : 0f;

            for (var i = 0; i < count; i++)
            {
                var radius = sampleMaxRadii[i];
                if (occluderMask != 0 && radius > 0f)
                {
                    var worldDir = transform.TransformDirection(sampleDirs[i]).normalized;
                    if (Physics.Raycast(origin, worldDir, out var hit, radius, occluderMask,
                        QueryTriggerInteraction.Ignore))
                    {
                        radius = hit.distance;
                    }
                }
                var point = sampleDirs[i] * radius;
                clippedPoints[i] = point;
                worldVertices[1 + i] = point;
                var alpha = (byte)Mathf.RoundToInt(Mathf.Lerp(FillCenterAlpha, FillFarAlpha, radius * invMax));
                worldColors[1 + i] = new Color32(255, 255, 255, alpha);
            }

            var rimIndex = count + 1;
            var pairCount = closedLoop ? count : count - 1;
            for (var i = 0; i < pairCount; i++)
            {
                var next = (i + 1) % count;
                WriteRimQuad(ref rimIndex, clippedPoints[i], clippedPoints[next]);
            }
            if (!closedLoop)
            {
                WriteRimQuad(ref rimIndex, Vector3.zero, clippedPoints[0]);
                WriteRimQuad(ref rimIndex, clippedPoints[count - 1], Vector3.zero);
            }

            worldMesh.SetVertices(worldVertices);
            worldMesh.SetColors(worldColors);
            if (worldMesh.GetIndexCount(0) != worldTriangles.Length)
                worldMesh.SetTriangles(worldTriangles, 0, false);
            worldMesh.RecalculateBounds();
        }

        private void WriteRimQuad(ref int v, Vector3 a, Vector3 b)
        {
            var delta = b - a;
            var length = delta.magnitude;
            if (length <= 1e-3f)
            {
                worldVertices[v] = worldVertices[v + 1] = worldVertices[v + 2] = worldVertices[v + 3] = a;
                v += 4;
                return;
            }
            var tangent = delta / length;
            var inward = new Vector3(tangent.y, -tangent.x, 0f) * RimWidth;
            worldVertices[v] = a;
            worldVertices[v + 1] = b;
            worldVertices[v + 2] = b + inward;
            worldVertices[v + 3] = a + inward;
            v += 4;
        }

        private static bool SameAngle(float a, float b)
        {
            var diff = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, b * Mathf.Rad2Deg));
            return diff < .01f;
        }
    }
}
