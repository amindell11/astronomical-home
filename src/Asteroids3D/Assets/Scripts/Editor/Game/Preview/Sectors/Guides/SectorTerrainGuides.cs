using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields.Core;
using Cameras;
using Game.Preview.Sectors.Guides;
using Ships;
using Substrate;
using Substrate.Sectors;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Game.Preview.Sectors
{
    internal static class SectorTerrainGuides
    {
        private const string Prefix = "SectorTerrainGuides.";
        private static readonly GUIContent SitesToggle = new("Objective sites",
            "Marks the player start, fixed objectives and authored station sites. Rings show terrain clearance in world units. A dashed ring marks a relay's interaction radius.");
        private static readonly GUIContent OverlapToggle = new("Terrain overlaps",
            "Warns where the flight-plane footprint of hand-placed terrain enters a protected clearance or intersects another placed solid. Moving rocks are checked at their starting poses.");
        private static readonly GUIContent ScaleToggle = new("Ship and camera scale",
            "Shows the Crimson hull collider and its stationary gameplay camera footprint around the cursor or selected object. The frame uses the Game view aspect ratio and widens in play with speed and combat.");
        private static readonly Color SiteColor = new(0.39f, 0.89f, 0.97f, 1f);
        private static readonly Color WarningColor = new(1f, 0.55f, 0.24f, 1f);
        private static readonly Color ScaleColor = new(0.78f, 0.91f, 0.52f, 1f);
        private static readonly List<Rect> LabelRects = new();
        private static bool showSites = SessionState.GetBool(Prefix + "Sites", true);
        private static bool showOverlaps = SessionState.GetBool(Prefix + "Overlaps", true);
        private static bool showScale = SessionState.GetBool(Prefix + "Scale", false);
        private static Sector cachedSector;
        private static IReadOnlyList<(string Label, ExclusionVolume Clearing, float InteractionRadius)> sites;
        private static IReadOnlyList<(string Message, Vector2 At)> warnings;
        private static GUIStyle labelStyle;
        private static Vector3[] hull;
        private static float cameraSize;

        static SectorTerrainGuides()
        {
            EditorApplication.hierarchyChanged += Invalidate;
            EditorApplication.projectChanged += ProjectChanged;
            Undo.undoRedoPerformed += Invalidate;
            ObjectChangeEvents.changesPublished += Changed;
        }

        internal static bool ShowScale => showScale;

        internal static void Invalidate()
        {
            cachedSector = null;
            SceneView.RepaintAll();
        }

        private static void ProjectChanged()
        {
            hull = null;
            Invalidate();
        }

        private static void Changed(ref ObjectChangeEventStream stream) => Invalidate();

        internal static void DrawControls(Sector sector)
        {
            if (!sector) return;
            Toggle(ref showSites, SitesToggle, "Sites");
            Toggle(ref showOverlaps, OverlapToggle, "Overlaps");
            Toggle(ref showScale, ScaleToggle, "Scale");
            if (!showOverlaps) return;

            Refresh(sector);
            if (warnings.Count > 0)
            {
                var messages = string.Join("\n", warnings.Take(4).Select(warning => warning.Message));
                var remaining = warnings.Count - 4;
                if (remaining > 0) messages += $"\n{remaining} more in the Scene view.";
                EditorGUILayout.HelpBox(messages, MessageType.Warning);
            }
        }

        private static void Toggle(ref bool value, GUIContent label, string key)
        {
            var next = EditorGUILayout.ToggleLeft(label, value);
            if (next == value) return;
            value = next;
            SessionState.SetBool(Prefix + key, next);
            Invalidate();
        }

        private static void Refresh(Sector sector)
        {
            if (cachedSector == sector) return;
            sites = SectorTerrainSites.Read(sector);
            warnings = showOverlaps ? SectorTerrainOverlaps.Find(sector, sites) : null;
            cachedSector = sector;
        }

        internal static IReadOnlyList<string> OverlapWarnings(Sector sector) =>
            SectorTerrainOverlaps.Find(sector, SectorTerrainSites.Read(sector)).Select(warning => warning.Message).ToArray();

        internal static void DrawScene(SceneView view, Sector sector)
        {
            if (!sector || Event.current.type != EventType.Repaint || (!showSites && !showOverlaps && !showScale)) return;
            Refresh(sector);
            labelStyle ??= new GUIStyle(EditorStyles.helpBox)
            {
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(5, 5, 2, 2),
            };
            LabelRects.Clear();
            var previousDepth = Handles.zTest;
            Handles.zTest = CompareFunction.Always;
            try
            {
                if (showSites)
                    foreach (var site in sites)
                        DrawSite(view, site.Label, site.Clearing, site.InteractionRadius);
                if (showOverlaps)
                    foreach (var warning in warnings)
                    {
                        var world = GamePlane.PlanePointToWorld(warning.At);
                        using var scope = new Handles.DrawingScope(WarningColor);
                        var size = HandleUtility.GetHandleSize(world) * 0.05f;
                        Handles.DrawLine(world - (GamePlane.Right + GamePlane.Forward) * size,
                            world + (GamePlane.Right + GamePlane.Forward) * size);
                        Handles.DrawLine(world - (GamePlane.Right - GamePlane.Forward) * size,
                            world + (GamePlane.Right - GamePlane.Forward) * size);
                        Label(view, world, warning.Message, WarningColor);
                    }
                if (showScale) DrawScale(view, sector);
            }
            finally
            {
                Handles.zTest = previousDepth;
            }
        }

        private static void DrawSite(SceneView view, string label, ExclusionVolume clearing, float interactionRadius)
        {
            var world = GamePlane.PlanePointToWorld(clearing.Center);
            using (new Handles.DrawingScope(new Color(SiteColor.r, SiteColor.g, SiteColor.b, 0.46f)))
            {
                if (clearing.Radius > 0f)
                    Handles.DrawWireDisc(world, GamePlane.Normal, clearing.Radius);
                if (interactionRadius > 0f)
                {
                    const int segments = 24;
                    const float arc = 360f / segments;
                    for (var i = 0; i < segments; i++)
                    {
                        var start = Quaternion.AngleAxis(i * arc, GamePlane.Normal) * GamePlane.Right;
                        Handles.DrawWireArc(world, GamePlane.Normal, start, arc * 0.55f, interactionRadius);
                    }
                }
            }
            using (new Handles.DrawingScope(SiteColor))
                Handles.DrawSolidDisc(world, GamePlane.Normal, HandleUtility.GetHandleSize(world) * 0.024f);
            Label(view, world, label, SiteColor);
        }

        private static void Label(SceneView view, Vector3 world, string label, Color color)
        {
            var viewport = view.camera.WorldToViewportPoint(world);
            if (viewport.z <= 0f || viewport.x < 0f || viewport.x > 1f || viewport.y < 0f || viewport.y > 1f) return;
            var point = HandleUtility.WorldToGUIPoint(world);
            var content = EditorGUIUtility.TrTextContent(label);
            var size = labelStyle.CalcSize(content);
            var rect = new Rect(point.x + 8f, point.y - size.y - 4f, size.x, size.y);
            if (rect.xMax > view.position.width) rect.x = point.x - size.x - 8f;
            if (rect.yMin < 0f) rect.y = point.y + 4f;
            foreach (var other in LabelRects)
                if (rect.Overlaps(other)) return;
            LabelRects.Add(rect);
            Handles.BeginGUI();
            labelStyle.normal.textColor = color;
            GUI.Label(rect, content, labelStyle);
            Handles.EndGUI();
        }

        private static void DrawScale(SceneView view, Sector sector)
        {
            if (hull == null) ReadScaleAssets();
            if (hull.Length == 0) return;

            Vector3 world;
            var selection = Selection.activeTransform;
            if (selection && selection != sector.transform && selection.IsChildOf(sector.transform))
                world = GamePlane.WorldPointOnPlane(selection.position);
            else
            {
                if (EditorWindow.mouseOverWindow != view) return;
                var plane = new Plane(GamePlane.Normal, GamePlane.Origin);
                var ray = HandleUtility.GUIPointToWorldRay(Event.current.mousePosition);
                if (!plane.Raycast(ray, out var distance)) return;
                world = ray.GetPoint(distance);
            }

            using (new Handles.DrawingScope(ScaleColor, Matrix4x4.Translate(world)))
            {
                Handles.DrawAAPolyLine(2f, hull);
                if (cameraSize > 0f)
                {
                    var gameView = Handles.GetMainGameViewSize();
                    var aspect = gameView.y > 0f ? gameView.x / gameView.y : 16f / 9f;
                    var horizontal = GamePlane.Right * (cameraSize * aspect);
                    var vertical = GamePlane.Forward * cameraSize;
                    Handles.DrawAAPolyLine(2f, -horizontal - vertical, horizontal - vertical, horizontal + vertical,
                        -horizontal + vertical, -horizontal - vertical);
                }
            }
            Label(view, world, "Crimson / Flight camera", ScaleColor);
        }

        private static void ReadScaleAssets()
        {
            hull = System.Array.Empty<Vector3>();
            cameraSize = 0f;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/Crimson.prefab");
            if (!prefab) return;
            var ship = prefab.GetComponentInChildren<Ship>(true);
            if (!ship) return;
            var mesh = ship.GetComponentsInChildren<MeshCollider>(true)
                .FirstOrDefault(collider => collider.enabled && !collider.isTrigger && collider.sharedMesh);
            if (!mesh || !mesh.sharedMesh) return;

            var toShip = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, ship.transform.lossyScale)
                * ship.transform.worldToLocalMatrix * mesh.transform.localToWorldMatrix;
            var outline = SectorTerrainOverlaps.MeshOutline(mesh.sharedMesh, toShip).Select(GamePlane.PlanePointToWorld).ToArray();
            hull = outline.Append(outline[0]).ToArray();

            var feel = AssetDatabase.LoadAssetAtPath<FlightCameraProfile>("Assets/Settings/Cameras/FlightCamera.asset");
            if (feel)
                cameraSize = Mathf.Max(0.01f, feel.zoom + feel.zoomPerHullSpeed * (ship.ResolveStats().maxSpeed - feel.referenceHullSpeed));
        }
    }
}
