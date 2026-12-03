using System.Collections.Generic;
using System.Linq;
using Asteroids.Fields;
using Game.Preview.Fixtures;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Game.Preview.Sectors
{
    internal sealed class SectorsWindow : EditorWindow
    {
        private enum Tab { Sectors, Fixtures }

        private const float LabelWidth = 72f;
        private const float PartLabelWidth = 170f;
        private const float ObjectFieldWidth = 260f;
        private const float NumberFieldWidth = 60f;
        private const float PageWidth = 720f;
        private const float ColumnWidth = LabelWidth + ObjectFieldWidth + 18f;
        private const float Gap = 4f;
        private const float FixtureTabWidth = 180f;
        private const float FixtureWidth = PartLabelWidth + ObjectFieldWidth + 24f;
        private const float TabButtonWidth = 88f;
        private const int PreviewLimit = 32;

        private readonly Dictionary<int, SerializedObject> editors = new();
        [SerializeField] private int sectorIndex;
        [SerializeField] private int fixtureIndex;
        [SerializeField] private Tab tab;
        private string openUse;
        private GUIStyle lineButton;
        private SectorPages pages;
        private bool stale;
        private SerializedObject runObject;
        private SerializedObject fixturesObject;
        private Vector2 stripScroll;
        private Vector2 pageScroll;

        [MenuItem("Window/Sectors")]
        public static void Open() => GetWindow<SectorsWindow>("Sectors");

        private GUIStyle LineButton => lineButton ??= new GUIStyle(EditorStyles.label)
        {
            alignment = TextAnchor.MiddleLeft,
            wordWrap = false,
            clipping = TextClipping.Clip,
            richText = false,
            stretchWidth = true,
        };

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndo;
            Bind();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndo;
            Release();
        }

        private void OnProjectChange()
        {
            Release();
            Bind();
        }

        private void OnUndo()
        {
            stale = true;
            Repaint();
        }

        private void OnGUI()
        {
            if (runObject == null)
            {
                EditorGUILayout.HelpBox("The game host has no sector run.", MessageType.Info);
                return;
            }
            Refresh();
            var sectorCount = runObject.FindProperty(SectorRun.SectorsField).arraySize;
            var fixtureCount = fixturesObject?.FindProperty(PreviewFixtures.FixturesField).arraySize ?? 0;
            if (pages == null || pages.List.Count == 0)
            {
                EditorGUILayout.HelpBox("The run has no sectors.", MessageType.Info);
                return;
            }
            ClampSelection(sectorCount, fixtureCount);
            DrawStrip(sectorCount);
            GUILayout.Space(6);
            pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
            using (new EditorGUILayout.VerticalScope(GUILayout.MaxWidth(PageWidth)))
            {
                switch (tab)
                {
                    case Tab.Fixtures:
                        DrawPicker(SectorPages.PageKind.Fixture, ref fixtureIndex, "No fixtures.");
                        if (fixtureCount > 0) DrawPage(PageAt(SectorPages.PageKind.Fixture, fixtureIndex));
                        break;
                    default:
                        DrawPage(PageAt(SectorPages.PageKind.RunSector, sectorIndex));
                        break;
                }
            }
            EditorGUILayout.EndScrollView();
            runObject.ApplyModifiedProperties();
            if (fixturesObject != null) Apply(fixturesObject);
        }

        // Pages rebuild only here, at the start of a pass: one dropped mid-draw breaks the rest of that pass.
        internal void Refresh()
        {
            runObject.Update();
            fixturesObject?.Update();
            // The run inspector can add or remove run sectors under an open window.
            var sectorCount = runObject.FindProperty(SectorRun.SectorsField).arraySize;
            var fixtureCount = fixturesObject?.FindProperty(PreviewFixtures.FixturesField).arraySize ?? 0;
            if (pages != null && (Count(SectorPages.PageKind.RunSector) != sectorCount ||
                                  Count(SectorPages.PageKind.Fixture) != fixtureCount))
            {
                stale = true;
                openUse = null;
            }
            if (stale) pages = null;
            stale = false;
            pages ??= SectorPages.Load();
        }

        internal SectorPages Pages => pages;

        internal void Apply(SerializedObject serialized)
        {
            if (serialized.ApplyModifiedProperties()) stale = true;
        }

        private int Count(SectorPages.PageKind kind) => pages.List.Count(page => page.Kind == kind);

        internal SectorPages.Page PageAt(SectorPages.PageKind kind, int index) =>
            pages.List.Where(page => page.Kind == kind).ElementAt(index);

        private void ClampSelection(int sectorCount, int fixtureCount)
        {
            if (sectorCount <= 0) tab = Tab.Fixtures;
            sectorIndex = Mathf.Clamp(sectorIndex, 0, Mathf.Max(0, sectorCount - 1));
            fixtureIndex = Mathf.Clamp(fixtureIndex, 0, Mathf.Max(0, fixtureCount - 1));
        }

        private void DrawStrip(int sectorCount)
        {
            var line = EditorGUIUtility.singleLineHeight + EditorGUIUtility.standardVerticalSpacing;
            stripScroll = EditorGUILayout.BeginScrollView(stripScroll, GUILayout.Height(line * 2f + 24f));
            using (new EditorGUILayout.HorizontalScope())
            {
                for (var i = 0; i < sectorCount; i++)
                {
                    if (i > 0) GUILayout.Space(Gap);
                    DrawStripColumn(PageAt(SectorPages.PageKind.RunSector, i), i);
                }
                GUILayout.Space(Gap);
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(TabButtonWidth)))
                {
                    DrawTabButton(Tab.Fixtures, "Fixtures");
                }
            }
            EditorGUILayout.EndScrollView();
        }

        private void DrawStripColumn(SectorPages.Page page, int index)
        {
            var picked = tab == Tab.Sectors && sectorIndex == index;
            var sector = pages.RunSectorOf(page);
            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox,
                       GUILayout.Width(ColumnWidth), GUILayout.ExpandWidth(false)))
            {
                EditorGUILayout.LabelField(page.Name, EditorStyles.boldLabel);
                if (sector)
                {
                    var root = EditorFor(sector);
                    root.Update();
                    var labelWidth = EditorGUIUtility.labelWidth;
                    EditorGUIUtility.labelWidth = LabelWidth;
                    try
                    {
                        DrawStripField(root, Sector.FactionField, "Faction");
                    }
                    finally
                    {
                        EditorGUIUtility.labelWidth = labelWidth;
                    }
                    Apply(root);
                }
            }
            var rect = GUILayoutUtility.GetLastRect();
            if (picked && Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(rect, new Color(0.3f, 0.55f, 0.9f, 0.12f));
                EditorGUI.DrawRect(new Rect(rect.x, rect.y, 3f, rect.height), new Color(0.35f, 0.62f, 1f, 1f));
            }
            var click = Event.current;
            // A field uses the click, so a mouse-down left over is the column.
            if (click.type != EventType.MouseDown || click.button != 0 || !rect.Contains(click.mousePosition))
                return;
            sectorIndex = index;
            tab = Tab.Sectors;
            GUIUtility.keyboardControl = 0;
            click.Use();
        }

        private static void DrawStripField(SerializedObject serialized, string name, string label)
        {
            var property = serialized.FindProperty(name);
            EditorGUILayout.PropertyField(property, new GUIContent(label, property.tooltip),
                GUILayout.Width(LabelWidth + ObjectFieldWidth), GUILayout.ExpandWidth(false));
        }

        private void DrawTabButton(Tab shown, string label)
        {
            var tint = GUI.backgroundColor;
            if (tab == shown) GUI.backgroundColor = new Color(0.55f, 0.78f, 1f);
            try
            {
                var height = EditorGUIUtility.singleLineHeight + 6f;
                if (GUILayout.Button(label, EditorStyles.toolbarButton,
                        GUILayout.Width(TabButtonWidth), GUILayout.Height(height), GUILayout.ExpandWidth(false)))
                    tab = shown;
            }
            finally
            {
                GUI.backgroundColor = tint;
            }
        }

        private void DrawPicker(SectorPages.PageKind kind, ref int index, string empty)
        {
            var names = pages.List.Where(page => page.Kind == kind).Select(page => page.Name).ToArray();
            if (names.Length == 0)
            {
                EditorGUILayout.HelpBox(empty, MessageType.Info);
                return;
            }
            var columns = Mathf.Clamp(Mathf.FloorToInt(PageWidth / FixtureTabWidth), 1, names.Length);
            index = GUILayout.SelectionGrid(index, names, columns, EditorStyles.toolbarButton,
                GUILayout.MaxWidth(PageWidth));
            GUILayout.Space(6);
        }

        private void DrawPage(SectorPages.Page page)
        {
            DrawFailures(page);
            switch (page.Kind)
            {
                case SectorPages.PageKind.Fixture:
                    DrawFixture(page);
                    break;
                default:
                    DrawRunSector(page);
                    break;
            }
            DrawUses(page);
        }

        private void DrawFailures(SectorPages.Page page)
        {
            foreach (var message in pages.Checks(page))
                EditorGUILayout.HelpBox(message, MessageType.Error);
        }

        private void DrawRunSector(SectorPages.Page page)
        {
            var sector = pages.RunSectorOf(page);
            if (!sector) return;
            var root = EditorFor(sector);
            root.Update();
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = LabelWidth;
            try
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Open prefab", GUILayout.Width(124), GUILayout.ExpandWidth(false)))
                        PrefabStageUtility.OpenPrefab(AssetDatabase.GetAssetPath(sector));
                    using (new EditorGUI.DisabledScope(!PreviewControlPanel.CanFlyCombat()))
                        if (GUILayout.Button("Fly this sector", GUILayout.Width(124), GUILayout.ExpandWidth(false)))
                            PreviewControlPanel.FlyCombat(page.Index);
                }
                if (sector.Faction)
                    EditorGUILayout.LabelField(SectorPages.RankPilots(sector.Faction), EditorStyles.miniLabel);
                DrawFixed(root.FindProperty(Sector.LocalesField));
                DrawFixed(root.FindProperty(Sector.StationDressField));
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
            Apply(root);
            DrawEncounter(sector);
        }

        // Read-only: each value is edited on the prefab named beside it.
        private void DrawEncounter(Sector sector)
        {
            var fields = SectorPages.Encounter(sector);
            if (fields.Count == 0) return;
            Heading("Encounter");
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = PartLabelWidth;
            try
            {
                foreach (var field in fields)
                {
                    var serialized = EditorFor(field.Target);
                    serialized.Update();
                    var property = serialized.FindProperty(field.Field);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        using (new EditorGUI.DisabledScope(true))
                            DrawFixed(property);
                        EditorGUILayout.LabelField(new GUIContent($"in {field.AuthoredIn}",
                                $"{field.AuthoredIn} authors this value; open that prefab to change it."),
                            EditorStyles.miniLabel);
                    }
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
        }

        private void DrawUses(SectorPages.Page page)
        {
            var uses = pages.Uses(page);
            if (uses.Count == 0) return;
            Heading("Uses");
            for (var i = 0; i < uses.Count; i++)
            {
                var value = uses[i];
                var key = $"{page.Kind}{page.Index}:{i}:{value.Title}";
                var open = openUse == key;
                if (GUILayout.Button(UseLine(value, open), LineButton, GUILayout.Height(EditorGUIUtility.singleLineHeight)))
                    openUse = open ? null : key;
                if (openUse != key) continue;
                using (new EditorGUI.IndentLevelScope())
                    foreach (var part in value.Parts)
                        DrawPart(part);
                GUILayout.Space(6);
            }
        }

        private string UseLine(SectorPages.SharedValue value, bool open)
        {
            var marker = open ? "\u25be" : "\u203a";
            var detail = value.Parts[0].Properties == null ? Kind(value.Target) : ValuePreview(value);
            var head = string.IsNullOrEmpty(detail) ? value.Title : $"{value.Title} ({detail})";
            var used = string.IsNullOrEmpty(value.UsedBy) ? "" : $" \u00b7 used by {value.UsedBy}";
            return $"{head}{used} {marker}";
        }

        private static string Kind(Object target)
        {
            if (target as Faction) return "faction";
            if (target as EliteProfile) return "elite";
            if (target as AsteroidFieldSettings) return "field";
            if (target.GetType().Name.Contains("Feel")) return "feel";
            return ObjectNames.NicifyVariableName(target.GetType().Name).ToLowerInvariant();
        }

        private string ValuePreview(SectorPages.SharedValue value)
        {
            var bits = new List<string>();
            foreach (var part in value.Parts)
            {
                var serialized = EditorFor(part.Target);
                serialized.Update();
                foreach (var name in part.Properties)
                {
                    var property = serialized.FindProperty(name);
                    switch (property.propertyType)
                    {
                        case SerializedPropertyType.Integer:
                            bits.Add(property.intValue.ToString());
                            break;
                        case SerializedPropertyType.Float:
                            bits.Add(property.floatValue.ToString("0.##"));
                            break;
                        default:
                            return null;
                    }
                }
            }
            var text = string.Join(" / ", bits);
            return text.Length <= PreviewLimit ? text : null;
        }

        private void DrawFixture(SectorPages.Page page)
        {
            if (fixturesObject == null) return;
            var fixtures = fixturesObject.FindProperty(PreviewFixtures.FixturesField);
            if (fixtures == null || page.Index >= fixtures.arraySize) return;
            EditorGUILayout.PropertyField(fixtures.GetArrayElementAtIndex(page.Index), GUIContent.none, true,
                GUILayout.Width(FixtureWidth));
        }

        private void DrawPart(SectorPages.Part part)
        {
            if (!part.Target) return;
            var serialized = EditorFor(part.Target);
            serialized.Update();
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = PartLabelWidth;
            try
            {
                if (part.Properties == null)
                {
                    var property = serialized.GetIterator();
                    for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
                        if (property.name != "m_Script")
                            DrawFixed(property);
                }
                else
                {
                    foreach (var name in part.Properties)
                        DrawFixed(serialized.FindProperty(name));
                }
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
            serialized.ApplyModifiedProperties();
        }

        private static void DrawFixed(SerializedProperty property)
        {
            var field = IsNumber(property) ? NumberFieldWidth : ObjectFieldWidth;
            EditorGUILayout.PropertyField(property, true, GUILayout.Width(PartLabelWidth + field));
        }

        private static bool IsNumber(SerializedProperty property) =>
            property.propertyType is SerializedPropertyType.Integer or SerializedPropertyType.Float;

        internal SerializedObject EditorFor(Object target)
        {
            var id = target.GetInstanceID();
            if (!editors.TryGetValue(id, out var serialized) || serialized.targetObject != target)
            {
                serialized?.Dispose();
                editors[id] = serialized = new SerializedObject(target);
            }
            return serialized;
        }

        private static void Heading(string text)
        {
            GUILayout.Space(10);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        private void Bind()
        {
            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            if (host && host.sessionProfile != null && host.sessionProfile.run)
                runObject = new SerializedObject(host.sessionProfile.run);
            var fixtures = AssetDatabase.LoadAssetAtPath<PreviewFixtures>(PreviewHostBootstrap.FixturesPath);
            if (fixtures) fixturesObject = new SerializedObject(fixtures);
        }

        private void Release()
        {
            runObject?.Dispose();
            runObject = null;
            fixturesObject?.Dispose();
            fixturesObject = null;
            foreach (var serialized in editors.Values) serialized.Dispose();
            editors.Clear();
            pages = null;
            openUse = null;
            lineButton = null;
        }
    }
}
