using System.Collections.Generic;
using System.Linq;
using Asteroids;
using Substrate.Sectors;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Sectors
{
    internal sealed class SectorTerrainBrush
    {
        private enum ToolMode { Select, Place, Paint, Erase }

        private static readonly GUIContent[] Modes =
        {
            new("Select", "Use Unity's native selection, move, rotate, and duplicate tools."),
            new("Place", "Click the flight plane to place one rock."),
            new("Paint", "Drag on the flight plane to place rocks at the selected spacing. One drag is one Undo."),
            new("Erase", "Drag to erase placed rocks whose centres pass within the erase radius. One drag is one Undo.")
        };

        private ToolMode mode;
        private string formation = "Formation";
        private string newFormation = "Formation";
        private bool creatingFormation = true;
        private int meshIndex;
        private bool randomVariant;
        private float scale = 1f;
        private float sizeJitter = 0.15f;
        private float angle;
        private bool randomAngle = true;
        private float spacing = 8f;
        private float eraseRadius = 6f;
        private RockMotion motion = RockMotion.Stationary;
        private int stroke = -1;
        private int control;
        private SceneView strokeView;
        private Vector2 lastPoint;
        private float nextStamp;
        private readonly List<PlacedRock> erasedCandidates = new();
        private static readonly System.Random Random = new();

        internal bool Active => mode != ToolMode.Select;
        internal string Hint => $"{Modes[(int)mode].text} rocks · Esc to select";

        internal void Reset()
        {
            Cancel();
            formation = "Formation";
            newFormation = "Formation";
            creatingFormation = true;
            meshIndex = 0;
        }

        internal void Cancel()
        {
            FinishStroke();
            mode = ToolMode.Select;
            SceneView.RepaintAll();
        }

        internal void DrawControls(Sector sector)
        {
            EditorGUILayout.Space(8f);
            EditorGUILayout.LabelField("Terrain", EditorStyles.boldLabel);
            var settings = TerrainAuthoring.Rocks(sector);
            var meshes = settings && settings.meshInfos != null
                ? Enumerable.Range(0, settings.meshInfos.Length).Where(i => settings.meshInfos[i].mesh).ToArray()
                : System.Array.Empty<int>();
            if (meshes.Length == 0)
            {
                EditorGUILayout.HelpBox("This sector has no rock meshes to place.", MessageType.Info);
                return;
            }

            if (!meshes.Contains(meshIndex)) meshIndex = meshes[0];
            var nextMode = (ToolMode)GUILayout.Toolbar((int)mode, Modes);
            if (nextMode != mode)
            {
                FinishStroke();
                mode = nextMode;
                SceneView.RepaintAll();
            }

            if (mode == ToolMode.Erase)
            {
                eraseRadius = Distance("Radius", "Erase distance from the cursor to each rock centre, in sector units. Increase to erase a wider strip.", eraseRadius);
                return;
            }

            DrawFormations(sector);
            DrawPalette(meshes, settings);
            motion = (RockMotion)EditorGUILayout.EnumPopup(new GUIContent("Motion",
                "Stationary starts at rest and can be moved or broken. Loose starts drifting and spinning. Fixed is solid, immovable cover."), motion);
            scale = Distance("Scale", "Multiplier applied to the mesh. One uses the source mesh size.", scale);
            sizeJitter = EditorGUILayout.Slider(new GUIContent("Size variation",
                "Random variation above and below the scale. 0 keeps every rock the same size. 0.5 varies size by up to 50%."), sizeJitter, 0f, 0.95f);
            randomAngle = EditorGUILayout.Toggle(new GUIContent("Random yaw", "Rotate each rock by a random angle around the flight plane normal."), randomAngle);
            if (!randomAngle)
                angle = EditorGUILayout.Slider(new GUIContent("Yaw", "Rotation in degrees around the flight plane normal."), angle, 0f, 360f);
            if (mode == ToolMode.Paint)
                spacing = Distance("Spacing", "Distance between rock centres along the brush stroke, in sector units. Increase for a thinner formation.", spacing);
        }

        private static float Distance(string label, string tooltip, float value) =>
            Mathf.Max(0.1f, EditorGUILayout.DelayedFloatField(new GUIContent(label, tooltip), value));

        private void DrawFormations(Sector sector)
        {
            var root = sector.transform.Find(TerrainAuthoring.RootName);
            var formations = root ? root.Cast<Transform>().ToArray() : System.Array.Empty<Transform>();
            var options = new[] { new GUIContent("New formation") }
                .Concat(formations.Select(item => new GUIContent(item.name))).ToArray();
            var current = creatingFormation ? 0 : System.Array.FindIndex(formations, item => item.name == formation) + 1;
            var choice = EditorGUILayout.Popup(new GUIContent("Formation",
                "Choose the parent for new rocks. Move or rotate the formation. Keep its scale positive and uniform."), current, options);
            creatingFormation = choice == 0;
            if (!creatingFormation) formation = formations[choice - 1].name;
            if (choice == 0)
            {
                newFormation = EditorGUILayout.TextField(new GUIContent("New name", "Name of the formation created on the next placement."),
                    newFormation);
                formation = newFormation.Trim();
            }

            if (choice > 0)
            {
                var target = formations[choice - 1];
                EditorGUI.BeginChangeCheck();
                var name = EditorGUILayout.DelayedTextField(new GUIContent("Name", "Rename the current formation in the prefab hierarchy."), target.name).Trim();
                if (EditorGUI.EndChangeCheck() && ValidName(name) && !root.Find(name))
                {
                    Undo.RecordObject(target.gameObject, "Rename Terrain Formation");
                    target.name = formation = name;
                }
            }

            var selected = Selection.gameObjects.Where(item => item.transform.IsChildOf(sector.transform) &&
                item.TryGetComponent<PlacedRock>(out _)).ToArray();
            using (new EditorGUI.DisabledScope(selected.Length == 0 || !ValidName(formation)))
            {
                if (!GUILayout.Button(new GUIContent("Group selected rocks", "Reparent selected rocks to this formation, keeping their world transforms."))) return;
                Undo.IncrementCurrentGroup();
                var group = Undo.GetCurrentGroup();
                var parent = TerrainAuthoring.Formation(sector, formation);
                foreach (var rock in selected)
                    if (rock.transform.parent != parent) Undo.SetTransformParent(rock.transform, parent, "Group Terrain Rocks");
                Undo.SetCurrentGroupName("Group Terrain Rocks");
                Undo.CollapseUndoOperations(group);
            }
        }

        private void DrawPalette(int[] meshes, Asteroids.Spawning.AsteroidSpawnSettings settings)
        {
            randomVariant = EditorGUILayout.Toggle(new GUIContent("Random variant",
                "Pick a different mesh for each stamp from this sector's palette."), randomVariant);
            using var disabled = new EditorGUI.DisabledScope(randomVariant);
            const int thumbnailSize = 58;
            var paletteWidth = Mathf.Min(EditorGUIUtility.currentViewWidth, EditorGUIUtility.labelWidth / 0.42f) - 28f;
            var columns = Mathf.Max(1, Mathf.FloorToInt(paletteWidth / thumbnailSize));
            for (var first = 0; first < meshes.Length; first += columns)
            {
                using var row = new EditorGUILayout.HorizontalScope();
                for (var i = first; i < Mathf.Min(meshes.Length, first + columns); i++)
                {
                    var index = meshes[i];
                    var mesh = settings.meshInfos[index].mesh;
                    var preview = AssetPreview.GetAssetPreview(mesh);
                    if (!preview && AssetPreview.IsLoadingAssetPreview(mesh.GetInstanceID()) && EditorWindow.focusedWindow)
                        EditorWindow.focusedWindow.Repaint();
                    if (!preview) preview = AssetPreview.GetMiniThumbnail(mesh);
                    var content = new GUIContent(preview, mesh.name);
                    if (GUILayout.Toggle(meshIndex == index, content, GUI.skin.button,
                            GUILayout.Width(thumbnailSize - 4f), GUILayout.Height(thumbnailSize - 4f)))
                        meshIndex = index;
                }
            }
        }

        internal void DrawScene(SceneView view, Sector sector)
        {
            if (!Active || view != SceneView.lastActiveSceneView) return;
            var e = Event.current;
            var id = GUIUtility.GetControlID(nameof(SectorTerrainBrush).GetHashCode(), FocusType.Passive);
            if (e.type == EventType.KeyDown && e.keyCode == KeyCode.Escape)
            {
                Cancel();
                e.Use();
                return;
            }

            if (stroke >= 0 && strokeView == view && GUIUtility.hotControl != control) FinishStroke();
            var holdsControl = stroke >= 0 && strokeView == view;
            if (holdsControl && e.type == EventType.MouseUp && e.button == 0)
            {
                FinishStroke();
                e.Use();
                return;
            }

            if (e.alt || (mode != ToolMode.Erase && !ValidName(formation))) return;
            if (e.type == EventType.Layout) HandleUtility.AddDefaultControl(id);
            var transform = sector.transform;
            var ray = HandleUtility.GUIPointToWorldRay(e.mousePosition);
            if (!new Plane(transform.forward, transform.position).Raycast(ray, out var distance)) return;
            Vector2 point = transform.InverseTransformPoint(ray.GetPoint(distance));

            if (e.type == EventType.Repaint)
            {
                using var drawing = new Handles.DrawingScope(mode == ToolMode.Erase ? new Color(1f, 0.45f, 0.4f) : Color.cyan,
                    transform.localToWorldMatrix);
                var radius = mode == ToolMode.Erase ? eraseRadius : mode == ToolMode.Paint ? spacing * 0.5f : 1f;
                Handles.DrawWireDisc(point, Vector3.forward, radius);
            }

            if (e.type == EventType.MouseMove) view.Repaint();
            if (e.type == EventType.MouseDown && e.button == 0 && GUIUtility.hotControl == 0 &&
                HandleUtility.nearestControl == id)
            {
                Undo.IncrementCurrentGroup();
                stroke = Undo.GetCurrentGroup();
                strokeView = view;
                control = GUIUtility.hotControl = id;
                lastPoint = point;
                nextStamp = spacing;
                if (mode == ToolMode.Erase)
                {
                    erasedCandidates.Clear();
                    sector.GetComponentsInChildren(true, erasedCandidates);
                    Erase(transform, point, point);
                }
                else Stamp(sector, point);
                if (mode == ToolMode.Place) FinishStroke();
                SectorTerrainGuides.Invalidate();
                view.Repaint();
                e.Use();
                return;
            }

            if (!holdsControl || e.type != EventType.MouseDrag || e.button != 0) return;
            if (mode == ToolMode.Erase) Erase(transform, lastPoint, point);
            else Paint(sector, point);
            lastPoint = point;
            SectorTerrainGuides.Invalidate();
            view.Repaint();
            e.Use();
        }

        private void Paint(Sector sector, Vector2 point)
        {
            var segment = point - lastPoint;
            var distance = segment.magnitude;
            while (nextStamp <= distance)
            {
                Stamp(sector, lastPoint + segment * (nextStamp / distance));
                nextStamp += spacing;
            }
            nextStamp -= distance;
        }

        private void Stamp(Sector sector, Vector2 point)
        {
            var index = meshIndex;
            if (randomVariant)
            {
                var settings = TerrainAuthoring.Rocks(sector);
                var variants = Enumerable.Range(0, settings.meshInfos.Length).Where(i => settings.meshInfos[i].mesh).ToArray();
                index = variants[Random.Next(variants.Length)];
            }
            var stampScale = scale * (1f + sizeJitter * (2f * (float)Random.NextDouble() - 1f));
            var stampAngle = randomAngle ? 360f * (float)Random.NextDouble() : angle;
            TerrainAuthoring.Place(sector, formation, index, point, stampScale, stampAngle, motion);
        }

        private void Erase(Transform sector, Vector2 start, Vector2 end)
        {
            var segment = end - start;
            var lengthSquared = segment.sqrMagnitude;
            foreach (var rock in erasedCandidates)
            {
                if (!rock) continue;
                Vector2 point = sector.InverseTransformPoint(rock.transform.position);
                var t = lengthSquared > 0f ? Mathf.Clamp01(Vector2.Dot(point - start, segment) / lengthSquared) : 0f;
                if ((point - start - segment * t).sqrMagnitude <= eraseRadius * eraseRadius)
                    Undo.DestroyObjectImmediate(rock.gameObject);
            }
        }

        private void FinishStroke()
        {
            if (stroke < 0) return;
            Undo.SetCurrentGroupName($"{Modes[(int)mode].text} Terrain Rocks");
            Undo.CollapseUndoOperations(stroke);
            if (GUIUtility.hotControl == control) GUIUtility.hotControl = 0;
            stroke = -1;
            strokeView = null;
            erasedCandidates.Clear();
        }

        private static bool ValidName(string name) => !string.IsNullOrEmpty(name) && !name.Contains('/');
    }
}
