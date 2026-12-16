using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields.Core;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Preview.Sectors
{
    [InitializeOnLoad]
    internal static class SectorDesign
    {
        private const string Key = "SectorDesign.";
        private static string path = SessionState.GetString(Key + "Path", "");
        private static int selected = SessionState.GetInt(Key + "Selection", -1);
        private static bool showGuides = SessionState.GetBool(Key + "Guides", true);
        private static bool showRocks = SessionState.GetBool(Key + "Rocks", true);
        private static bool showScenery = SessionState.GetBool(Key + "Scenery", true);
        private static readonly List<GameObject> hidden = new();
        private static readonly Dictionary<SceneView, bool> previousSceneLighting = new();
        private static readonly SectorDesignRockPreview rocks = new();
        private static readonly SectorTerrainBrush terrain = new();
        private static Sector sector;
        private static AsteroidFieldSpawner spawner;
        private static FieldShapeKind? placeShape;
        private static bool placeVertex;
        private static int pointIndex = -1;
        private static int dragGroup = -1;

        static SectorDesign()
        {
            SceneView.duringSceneGui += DrawScene;
            PrefabStage.prefabStageClosing += StageClosing;
            EditorApplication.playModeStateChanged += PlayModeChanged;
            Undo.undoRedoPerformed += Changed;
            Undo.postprocessModifications += PropertyChanged;
            EditorApplication.projectChanged += Changed;
            AssemblyReloadEvents.beforeAssemblyReload += RestoreScenery;
            AssemblyReloadEvents.beforeAssemblyReload += RestoreSceneLighting;
        }

        internal static bool IsActive
        {
            get
            {
                var stage = PrefabStageUtility.GetCurrentPrefabStage();
                return !EditorApplication.isPlaying && stage && stage.assetPath == path;
            }
        }

        internal static void Open(Sector asset)
        {
            var assetPath = AssetDatabase.GetAssetPath(asset);
            var stage = PrefabStageUtility.GetCurrentPrefabStage();
            if (stage == null || stage.assetPath != assetPath) stage = PrefabStageUtility.OpenPrefab(assetPath);
            if (stage == null || stage.assetPath != assetPath) return;
            if (path != assetPath) Select(-1);
            path = assetPath;
            SessionState.SetString(Key + "Path", path);
            Bind(stage);
            var view = EditorWindow.GetWindow<SceneView>();
            view.Show();
            view.Focus();
            UseDesignLighting(view);
            Frame(view);
        }

        private static void Frame(SceneView view)
        {
            if (!sector) return;
            var start = GamePlane.PlanePointToWorld(sector.StartPoint);
            var bounds = new Bounds(start, new Vector3(60f, 60f, 0f));
            foreach (var renderer in sector.GetComponentsInChildren<Renderer>())
            {
                bounds.Encapsulate(GamePlane.WorldPointOnPlane(renderer.bounds.min));
                bounds.Encapsulate(GamePlane.WorldPointOnPlane(renderer.bounds.max));
            }
            if (spawner)
            {
                using var serialized = new SerializedObject(spawner);
                var shapes = serialized.FindProperty(AsteroidFieldSpawner.GeographyField);
                for (var i = 0; i < shapes.arraySize; i++)
                {
                    var shape = shapes.GetArrayElementAtIndex(i);
                    var points = SectorDesignShapes.Points(shape);
                    var kind = SectorDesignShapes.Kind(shape);
                    var feather = shape.FindPropertyRelative(nameof(FieldShape.feather)).floatValue;
                    var margin = feather + (kind == FieldShapeKind.Region ? 0f : SectorDesignShapes.Radius(shape).floatValue);
                    for (var j = 0; j < points.arraySize; j++)
                    {
                        var point = points.GetArrayElementAtIndex(j).vector2Value;
                        bounds.Encapsulate(GamePlane.WorldPointOnPlane(World(point - new Vector2(margin, margin))));
                        bounds.Encapsulate(GamePlane.WorldPointOnPlane(World(point + new Vector2(margin, margin))));
                    }
                }
            }
            var aspect = view.position.width / Mathf.Max(1f, view.position.height);
            var extent = Mathf.Max(bounds.extents.y, bounds.extents.x / Mathf.Max(0.1f, aspect));
            view.LookAt(bounds.center, GamePlane.Rotation, 1.13f * extent * Mathf.Sqrt(1f + aspect * aspect), true, true);
        }

        internal static void RememberBeforePlay()
        {
            if (!IsActive || !SceneView.lastActiveSceneView) return;
            var view = SceneView.lastActiveSceneView;
            SessionState.SetString(Key + "Resume", path);
            SessionState.SetVector3(Key + "Pivot", view.pivot);
            SessionState.SetVector3(Key + "Rotation", view.rotation.eulerAngles);
            SessionState.SetFloat(Key + "Size", view.size);
            SessionState.SetBool(Key + "Ortho", view.orthographic);
        }

        private static void PlayModeChanged(PlayModeStateChange state)
        {
            if (state == PlayModeStateChange.ExitingEditMode)
            {
                CancelTerrainTool();
                RememberBeforePlay();
                RestoreSceneLighting();
            }
            if (state != PlayModeStateChange.EnteredEditMode) return;
            EditorApplication.update += RestoreAfterPlay;
        }

        private static void RestoreAfterPlay()
        {
            EditorApplication.update -= RestoreAfterPlay;
            var resume = SessionState.GetString(Key + "Resume", "");
            if (string.IsNullOrEmpty(resume)) return;
            SessionState.EraseString(Key + "Resume");
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(resume);
            if (!root || !root.TryGetComponent<Sector>(out var asset)) return;
            Open(asset);
            var view = SceneView.lastActiveSceneView;
            if (!view) return;
            view.LookAt(SessionState.GetVector3(Key + "Pivot", view.pivot),
                Quaternion.Euler(SessionState.GetVector3(Key + "Rotation", view.rotation.eulerAngles)),
                SessionState.GetFloat(Key + "Size", view.size), SessionState.GetBool(Key + "Ortho", true), true);
        }

        private static void StageClosing(PrefabStage stage)
        {
            if (stage.assetPath != path) return;
            EditorApplication.hierarchyChanged -= Changed;
            RestoreSceneLighting();
            RestoreScenery();
            terrain.Reset();
            sector = null;
            spawner = null;
            placeShape = null;
            placeVertex = false;
            Changed();
        }

        private static void Bind(PrefabStage stage)
        {
            if (sector && sector.gameObject == stage.prefabContentsRoot) return;
            terrain.Reset();
            stage.prefabContentsRoot.TryGetComponent(out sector);
            spawner = FindField(sector);
            EditorApplication.hierarchyChanged += Changed;
            SetScenery();
            Changed();
        }

        private static AsteroidFieldSpawner FindField(Sector target) =>
            target ? target.Spawners.OfType<AsteroidFieldSpawner>().FirstOrDefault(field => field) : null;

        private static void SetScenery()
        {
            RestoreScenery();
            if (!sector) return;
            var visibility = SceneVisibilityManager.instance;
            var terrainRoot = sector.transform.Find(TerrainAuthoring.RootName);
            foreach (var renderer in sector.GetComponentsInChildren<Renderer>(true))
            {
                var item = renderer.gameObject;
                if (visibility.IsHidden(item) || (terrainRoot && renderer.transform.IsChildOf(terrainRoot))) continue;
                // Station and extraction templates move to their actual sites during setup.
                if (showScenery && !renderer.GetComponentInParent<FindStation>(true) &&
                    !renderer.GetComponentInParent<Objectives.ExtractionZone>(true)) continue;
                hidden.Add(item);
            }
            if (hidden.Count > 0) visibility.Hide(hidden.ToArray(), false);
        }

        private static void UseDesignLighting(SceneView view)
        {
            if (previousSceneLighting.ContainsKey(view)) return;
            previousSceneLighting.Add(view, view.sceneLighting);
            view.sceneLighting = false;
        }

        private static void RestoreSceneLighting()
        {
            foreach (var (view, sceneLighting) in previousSceneLighting)
                if (view) view.sceneLighting = sceneLighting;
            previousSceneLighting.Clear();
        }

        private static void RestoreScenery()
        {
            if (hidden.Count == 0) return;
            SceneVisibilityManager.instance.Show(hidden.Where(item => item).ToArray(), false);
            hidden.Clear();
        }

        private static UndoPropertyModification[] PropertyChanged(UndoPropertyModification[] modifications)
        {
            if (IsActive) Changed();
            return modifications;
        }

        private static void Changed()
        {
            rocks.Invalidate();
            SceneView.RepaintAll();
        }

        private static void Select(int index)
        {
            selected = index;
            pointIndex = -1;
            placeVertex = false;
            SessionState.SetInt(Key + "Selection", index);
            SceneView.RepaintAll();
        }

        internal static void DrawPanel(Sector asset)
        {
            if (!FindField(asset))
            {
                EditorGUILayout.HelpBox("This sector has no asteroid field.", MessageType.Info);
                return;
            }

            if (!IsActive || AssetDatabase.GetAssetPath(asset) != path)
            {
                EditorGUILayout.LabelField("Open Design Sector to place terrain and edit field shapes on the flight plane.",
                    EditorStyles.wordWrappedLabel);
                return;
            }
            Bind(PrefabStageUtility.GetCurrentPrefabStage());
            if (!spawner) return;
            terrain.DrawControls(sector);
            if (terrain.Active && (placeShape.HasValue || placeVertex)) CancelPlacement();
            SectorTerrainGuides.DrawControls(sector);

            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Procedural field", EditorStyles.boldLabel);
            DrawControls();
            EditorGUILayout.LabelField("Generated rocks preview the baseline field. Station clearings are applied during play.",
                EditorStyles.wordWrappedMiniLabel);
        }

        internal static void CancelTerrainTool()
        {
            if (terrain.Active) terrain.Cancel();
        }

        internal static void DrawOverlay()
        {
            if (!IsActive) return;
            Bind(PrefabStageUtility.GetCurrentPrefabStage());
            if (terrain.Active) EditorGUILayout.LabelField(terrain.Hint, EditorStyles.miniLabel);
            else if (placeShape.HasValue || placeVertex)
                EditorGUILayout.LabelField("Click the flight plane · Esc to cancel", EditorStyles.miniLabel);
            if (GUILayout.Button(new GUIContent("Frame Sector", "Fit sector terrain and geography in a top-down view."),
                    EditorStyles.miniButton) && SceneView.lastActiveSceneView)
                Frame(SceneView.lastActiveSceneView);
        }

        private static void DrawControls()
        {
            if (!IsActive) return;
            Bind(PrefabStageUtility.GetCurrentPrefabStage());
            if (!spawner) return;
            using var serialized = new SerializedObject(spawner);
            var shapes = serialized.FindProperty(AsteroidFieldSpawner.GeographyField);
            using (new EditorGUILayout.HorizontalScope())
            {
                PlaceButton("Region", FieldShapeKind.Region);
                PlaceButton("Path", FieldShapeKind.Path);
                PlaceButton("Clearing", FieldShapeKind.Clearing);
            }

            if (placeShape.HasValue || placeVertex)
            {
                var hint = placeVertex ? "Click the flight plane to add a point." : $"Click the flight plane to place a {placeShape}.";
                if (GUILayout.Button(new GUIContent("Cancel placement", hint))) CancelPlacement();
                EditorGUILayout.LabelField(hint, EditorStyles.wordWrappedMiniLabel);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                var scenery = Toggle("Scenery", "Show authored scenery outside the Terrain hierarchy in this prefab stage.", showScenery);
                if (scenery != showScenery)
                {
                    showScenery = scenery;
                    SessionState.SetBool(Key + "Scenery", scenery);
                    SetScenery();
                }
                showGuides = SaveToggle("Guides", "Show authored geography outlines, widths, and feather distances.", showGuides);
                showRocks = SaveToggle("Rocks", "Show baseline generated rock positions and hull radii for the design seed.", showRocks);
                if (GUILayout.Button(new GUIContent("Frame", "Fit the authored sector and its geography in a top-down view."),
                        EditorStyles.miniButton) && SceneView.lastActiveSceneView)
                    Frame(SceneView.lastActiveSceneView);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                var seed = SectorDesignSeed.Get(sector);
                if (GUILayout.Button(new GUIContent("Previous", "Preview the preceding asteroid seed."), EditorStyles.miniButton))
                    SectorDesignSeed.Set(sector, unchecked(seed - 1));
                GUILayout.Label($"Seed {seed}", EditorStyles.centeredGreyMiniLabel);
                if (GUILayout.Button(new GUIContent("Next", "Preview the next asteroid seed. Playtest uses the displayed seed."), EditorStyles.miniButton))
                    SectorDesignSeed.Set(sector, unchecked(seed + 1));
            }

            if (showRocks && rocks.Limited)
                EditorGUILayout.LabelField("Zoom in to preview more detail.", EditorStyles.wordWrappedMiniLabel);
            if (showRocks && !string.IsNullOrEmpty(rocks.Error))
                EditorGUILayout.HelpBox(rocks.Error, MessageType.Error);

            var names = new GUIContent[shapes.arraySize + 1];
            names[0] = new GUIContent("Select a shape");
            for (var i = 0; i < shapes.arraySize; i++)
            {
                var shape = shapes.GetArrayElementAtIndex(i);
                var name = SectorDesignShapes.Name(shape).stringValue;
                names[i + 1] = new GUIContent($"{name} ({SectorDesignShapes.Kind(shape)})");
            }
            var choice = EditorGUILayout.Popup(Mathf.Clamp(selected + 1, 0, shapes.arraySize), names) - 1;
            if (choice != selected) Select(choice);
            if (selected < 0) return;
            DrawShapeFields(shapes);
            if (serialized.ApplyModifiedProperties()) Changed();
        }

        private static void DrawShapeFields(SerializedProperty shapes)
        {
            var shape = shapes.GetArrayElementAtIndex(selected);
            var kind = SectorDesignShapes.Kind(shape);
            var points = SectorDesignShapes.Points(shape);
            var minPoints = kind == FieldShapeKind.Region ? 3 : 2;
            EditorGUILayout.PropertyField(SectorDesignShapes.Name(shape),
                new GUIContent("Name", "Identifies this shape in the editor. Names do not affect generation."));
            if (kind != FieldShapeKind.Region)
                DrawDistance(SectorDesignShapes.Radius(shape), "Radius", kind == FieldShapeKind.Path
                    ? "Half the path width in sector units. Increase it to widen the corridor."
                    : "Circle radius in sector units. Increase it to clear a wider area.");
            DrawDistance(shape.FindPropertyRelative(nameof(FieldShape.feather)), "Feather",
                "Transition width outside the shape in sector units. Zero gives an abrupt edge.");
            if (kind != FieldShapeKind.Clearing)
            {
                var density = shape.FindPropertyRelative(nameof(FieldShape.density));
                EditorGUI.BeginChangeCheck();
                var value = EditorGUILayout.Slider(new GUIContent("Density",
                    "Rock density multiplier inside the shape. Zero keeps asteroid hulls out. One preserves base density."),
                    density.floatValue, 0f, 1f);
                if (EditorGUI.EndChangeCheck()) density.floatValue = value;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (kind != FieldShapeKind.Clearing && GUILayout.Button(new GUIContent("Add point",
                        "Click the Scene view to extend a path or insert a region vertex.")))
                {
                    terrain.Cancel();
                    placeShape = null;
                    placeVertex = !placeVertex;
                }
                using (new EditorGUI.DisabledScope(pointIndex < 0 || pointIndex >= points.arraySize || points.arraySize <= minPoints))
                {
                    if (kind != FieldShapeKind.Clearing && GUILayout.Button(new GUIContent("Remove point",
                            "Remove the last vertex selected in the Scene view.")))
                    {
                        points.DeleteArrayElementAtIndex(pointIndex);
                        pointIndex = -1;
                    }
                }
                if (GUILayout.Button(new GUIContent("Duplicate", "Create a copy of this shape offset by four sector units.")))
                {
                    Undo.SetCurrentGroupName("Duplicate Field Shape");
                    Select(SectorDesignShapes.Duplicate(shapes, selected));
                }
                if (GUILayout.Button(new GUIContent("Delete", "Remove this shape from the sector.")))
                {
                    Undo.SetCurrentGroupName("Delete Field Shape");
                    shapes.DeleteArrayElementAtIndex(selected);
                    Select(-1);
                }
            }
        }

        private static void DrawDistance(SerializedProperty property, string label, string tip)
        {
            EditorGUI.BeginChangeCheck();
            var value = EditorGUILayout.DelayedFloatField(new GUIContent(label, tip), property.floatValue);
            if (EditorGUI.EndChangeCheck()) property.floatValue = Mathf.Max(0f, value);
        }

        private static bool Toggle(string label, string tip, bool value) =>
            GUILayout.Toggle(value, new GUIContent(label, tip), EditorStyles.miniButton);

        private static bool SaveToggle(string label, string tip, bool value)
        {
            var changed = Toggle(label, tip, value);
            if (changed != value)
            {
                SessionState.SetBool(Key + label, changed);
                SceneView.RepaintAll();
            }
            return changed;
        }

        private static void PlaceButton(string label, FieldShapeKind kind)
        {
            var placing = placeShape == kind;
            if (Toggle(label, $"Click the flight plane to place a {label.ToLowerInvariant()}.", placing) == placing) return;
            terrain.Cancel();
            placeShape = placing ? null : kind;
            placeVertex = false;
            SceneView.RepaintAll();
        }

        private static void CancelPlacement()
        {
            placeShape = null;
            placeVertex = false;
            SceneView.RepaintAll();
        }

        private static void DrawScene(SceneView view)
        {
            if (!IsActive || EditorApplication.isPlayingOrWillChangePlaymode) return;
            UseDesignLighting(view);
            Bind(PrefabStageUtility.GetCurrentPrefabStage());
            if (!spawner) return;
            SectorTerrainGuides.DrawScene(view, sector);
            if (SectorTerrainGuides.ShowScale && Event.current.type == EventType.MouseMove) view.Repaint();
            if (showRocks && view == SceneView.lastActiveSceneView && Event.current.type == EventType.Repaint)
                rocks.Draw(view, sector, spawner, SectorDesignSeed.Get(sector));

            using var serialized = new SerializedObject(spawner);
            var shapes = serialized.FindProperty(AsteroidFieldSpawner.GeographyField);
            var e = Event.current;
            if (placeShape.HasValue || placeVertex)
            {
                HandlePlacement(serialized, shapes);
                return;
            }

            for (var i = 0; i < shapes.arraySize; i++)
            {
                var shape = shapes.GetArrayElementAtIndex(i);
                var points = SectorDesignShapes.Points(shape);
                if (points.arraySize == 0) continue;
                var active = i == selected;
                using (new Handles.DrawingScope(ShapeColor(SectorDesignShapes.Kind(shape), active)))
                {
                    if (showGuides && e.type == EventType.Repaint) DrawGuides(shape, points);
                    if (!terrain.Active) DrawHandles(shape, points, i, active);
                }
            }

            terrain.DrawScene(view, sector);
            if (serialized.ApplyModifiedProperties()) Changed();
            if (dragGroup >= 0 && GUIUtility.hotControl == 0)
            {
                Undo.CollapseUndoOperations(dragGroup);
                dragGroup = -1;
            }
        }

        private static void HandlePlacement(SerializedObject serialized, SerializedProperty shapes)
        {
            var id = GUIUtility.GetControlID(FocusType.Passive);
            var e = Event.current;
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                CancelPlacement();
                e.Use();
                return;
            }

            if (e.type != EventType.MouseDown || e.button != 0 || e.alt || HandleUtility.nearestControl != id) return;
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            var plane = new Plane(sector.transform.forward, sector.transform.position);
            if (!plane.Raycast(ray, out var distance)) return;

            var local = (Vector2)sector.transform.InverseTransformPoint(ray.GetPoint(distance));
            if (placeShape is { } kind)
            {
                Undo.SetCurrentGroupName("Add Field Shape");
                Select(SectorDesignShapes.Add(shapes, kind, local));
            }
            else if (selected >= 0 && selected < shapes.arraySize)
            {
                Undo.SetCurrentGroupName("Add Field Shape Point");
                SectorDesignShapes.AddVertex(shapes.GetArrayElementAtIndex(selected), local);
                pointIndex = -1;
            }
            CancelPlacement();
            if (serialized.ApplyModifiedProperties()) Changed();
            e.Use();
        }

        private static Vector3 World(Vector2 point) => sector.transform.TransformPoint((Vector3)point);

        private static Color ShapeColor(FieldShapeKind kind, bool active)
        {
            var color = kind switch
            {
                FieldShapeKind.Region => new Color(0.21f, 0.85f, 1f),
                FieldShapeKind.Path => new Color(1f, 0.72f, 0.24f),
                _ => new Color(1f, 0.4f, 0.48f)
            };
            color.a = active ? 1f : 0.68f;
            return color;
        }

        private static void DrawGuides(SerializedProperty shape, SerializedProperty points)
        {
            var kind = SectorDesignShapes.Kind(shape);
            var feather = shape.FindPropertyRelative(nameof(FieldShape.feather)).floatValue;
            var radius = SectorDesignShapes.Radius(shape).floatValue;
            var color = Handles.color;
            using (new Handles.DrawingScope(color, sector.transform.localToWorldMatrix))
            {
                if (kind == FieldShapeKind.Clearing)
                {
                    var center = points.GetArrayElementAtIndex(0).vector2Value;
                    Handles.DrawWireDisc(center, Vector3.forward, radius);
                    if (feather > 0f) Handles.DrawWireDisc(center, Vector3.forward, radius + feather);
                    return;
                }

                var closed = kind == FieldShapeKind.Region;
                var count = points.arraySize;
                for (var i = 0; i < count; i++)
                {
                    var a = points.GetArrayElementAtIndex(i).vector2Value;
                    if (kind == FieldShapeKind.Path)
                    {
                        Handles.DrawWireDisc(a, Vector3.forward, radius);
                        if (feather > 0f) Handles.DrawWireDisc(a, Vector3.forward, radius + feather);
                    }
                    if (i == count - 1 && !closed) continue;
                    var b = points.GetArrayElementAtIndex((i + 1) % count).vector2Value;
                    Handles.DrawLine(a, b, 2f);
                    var normal = Vector2.Perpendicular((b - a).normalized);
                    if (kind == FieldShapeKind.Path) DrawParallel(a, b, normal * radius);
                    if (feather > 0f) DrawParallel(a, b, normal * (closed ? feather : radius + feather));
                }
            }
        }

        private static void DrawParallel(Vector2 a, Vector2 b, Vector2 offset)
        {
            Handles.DrawLine(a + offset, b + offset);
            Handles.DrawLine(a - offset, b - offset);
        }

        private static void DrawHandles(SerializedProperty shape, SerializedProperty points, int index, bool active)
        {
            var center = SectorDesignShapes.Center(points);
            var world = World(center);
            var kind = SectorDesignShapes.Kind(shape);
            if (showGuides && Event.current.type == EventType.Repaint)
                Handles.Label(world + sector.transform.up * HandleUtility.GetHandleSize(world) * 0.12f,
                    SectorDesignShapes.Name(shape).stringValue, EditorStyles.whiteLabel);

            if (!active)
            {
                if (showGuides && Handles.Button(world, sector.transform.rotation, HandleUtility.GetHandleSize(world) * 0.07f,
                        HandleUtility.GetHandleSize(world) * 0.10f, Handles.RectangleHandleCap))
                    Select(index);
                return;
            }

            var moved = MovePoint(center, Handles.RectangleHandleCap);
            if (moved != center) SectorDesignShapes.Translate(points, moved - center);
            if (kind != FieldShapeKind.Clearing)
            {
                for (var i = 0; i < points.arraySize; i++)
                {
                    var point = points.GetArrayElementAtIndex(i);
                    var value = MovePoint(point.vector2Value, Handles.DotHandleCap, i);
                    if (value == point.vector2Value) continue;
                    pointIndex = i;
                    point.vector2Value = value;
                }
            }

            if (kind == FieldShapeKind.Region) return;
            var radius = SectorDesignShapes.Radius(shape);
            var origin = points.GetArrayElementAtIndex(0).vector2Value;
            var handle = origin + Vector2.up * radius.floatValue;
            var end = MovePoint(handle, Handles.CircleHandleCap);
            if (end != handle) radius.floatValue = Vector2.Distance(end, origin);
        }

        private static Vector2 MovePoint(Vector2 point, Handles.CapFunction cap, int vertex = -1)
        {
            var world = World(point);
            var t = sector.transform;
            var input = Event.current.type;
            var priorControl = GUIUtility.hotControl;
            EditorGUI.BeginChangeCheck();
            var moved = Handles.Slider2D(world, t.forward, t.right, t.up,
                HandleUtility.GetHandleSize(world) * 0.08f, cap, Vector2.zero);
            if (input == EventType.MouseDown && priorControl == 0 && GUIUtility.hotControl != 0)
            {
                pointIndex = vertex;
                Undo.IncrementCurrentGroup();
                dragGroup = Undo.GetCurrentGroup();
                Undo.SetCurrentGroupName("Move Field Shape Handle");
            }
            return EditorGUI.EndChangeCheck() ? (Vector2)t.InverseTransformPoint(moved) : point;
        }
    }
}
