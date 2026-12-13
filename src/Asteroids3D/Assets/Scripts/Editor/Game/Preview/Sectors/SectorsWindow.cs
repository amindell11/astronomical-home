using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Fixtures;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sessions;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Preview.Sectors
{
    internal sealed class SectorsWindow : EditorWindow
    {
        private const string StateKey = "SectorsWindow.";
        private const float DockBreakpoint = 610f;
        private const float SidebarWidth = 193f;
        private const float MaxPageWidth = 760f;
        private const float Gutter = 10f;

        private static readonly string[] Sections = Enum.GetNames(typeof(SectorPages.Section));
        private static readonly GUIContent SeedLabel = new("Asteroid layout seed",
            "Integer seed for asteroid positions in the Scene view and the next sector playtest. " +
            "The same seed repeats the same layout; any integer is valid.");

        private readonly Dictionary<int, SerializedObject> editors = new();
        [SerializeField] private Sector selectedLayout;
        [SerializeField] private int selectedIndex;
        [SerializeField] private SectorPages.PageKind selectedKind;
        [SerializeField] private SectorPages.Section section;
        [SerializeField] private Vector2 pageScroll;
        private string openUse;
        private SectorPages pages;
        private bool stale;
        private SectorRun run;
        private PreviewFixtures fixtures;
        private SerializedObject fixturesObject;
        private Vector2 sidebarScroll;

        [MenuItem("Window/Sectors")]
        public static void Open() => GetWindow<SectorsWindow>("Sectors");

        private void OnEnable()
        {
            Undo.undoRedoPerformed += Invalidate;
            selectedKind = (SectorPages.PageKind)SessionState.GetInt(StateKey + "PageKind", (int)selectedKind);
            selectedIndex = SessionState.GetInt(StateKey + "PageIndex", selectedIndex);
            section = (SectorPages.Section)SessionState.GetInt(StateKey + "Section", (int)section);
            var guid = SessionState.GetString(StateKey + "Layout", string.Empty);
            if (!string.IsNullOrEmpty(guid))
                selectedLayout = AssetDatabase.LoadAssetAtPath<Sector>(AssetDatabase.GUIDToAssetPath(guid));
            Bind();
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= Invalidate;
            SectorDesign.CancelTerrainTool();
            Release();
        }

        private void OnProjectChange()
        {
            Release();
            Bind();
            Repaint();
        }

        private void OnInspectorUpdate() => Repaint();

        private void Invalidate()
        {
            stale = true;
            Repaint();
        }

        private void OnGUI()
        {
            if (!run)
            {
                EditorGUILayout.HelpBox("The game host has no sector run.", MessageType.Info);
                return;
            }

            Refresh();
            if (pages == null || pages.List.Count == 0)
            {
                EditorGUILayout.HelpBox("The run has no sectors or sector fixtures.", MessageType.Info);
                return;
            }

            var picked = SelectedPage();
            selectedKind = picked.Kind;
            selectedIndex = picked.Index;
            selectedLayout = picked.Layout;
            if (position.width < DockBreakpoint)
            {
                var labels = pages.List.Select(page => page.Kind == SectorPages.PageKind.RunSector
                    ? SectorLabel(page)
                    : $"Sector fixture  /  {page.Name}").ToArray();
                var index = EditorGUILayout.Popup(Array.IndexOf(pages.List.ToArray(), picked), labels, EditorStyles.toolbarPopup);
                Select(pages.List[index]);
                DrawWorkspace(pages.List[index], position.width);
                return;
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                DrawSidebar(picked);
                DrawWorkspace(SelectedPage(), position.width - SidebarWidth);
            }
        }

        internal void Refresh()
        {
            fixturesObject?.Update();
            var entries = fixtures ? fixtures.Entries : Array.Empty<PreviewFixture>();
            if (!stale && pages != null && pages.Matches(run.Sectors, entries)) return;
            pages = SectorPages.Load();
            stale = false;
        }

        internal SectorPages Pages => pages;

        internal void Apply(SerializedObject serialized)
        {
            if (serialized.ApplyModifiedProperties()) Invalidate();
        }

        internal SectorPages.Page PageAt(SectorPages.PageKind kind, int index) =>
            pages.List.Where(page => page.Kind == kind).ElementAt(index);

        private SectorPages.Page SelectedPage()
        {
            var candidates = pages.List.Where(page => page.Kind == selectedKind).ToArray();
            if (candidates.Length == 0) return pages.List[0];

            var index = Mathf.Clamp(selectedIndex, 0, candidates.Length - 1);
            if (selectedLayout && candidates[index].Layout != selectedLayout)
            {
                var moved = Array.FindIndex(candidates, page => page.Layout == selectedLayout);
                if (moved >= 0) index = moved;
            }
            return candidates[index];
        }

        private void Select(SectorPages.Page page)
        {
            if (selectedKind == page.Kind && selectedIndex == page.Index && selectedLayout == page.Layout) return;
            SectorDesign.CancelTerrainTool();
            selectedLayout = page.Layout;
            selectedKind = page.Kind;
            selectedIndex = page.Index;
            SessionState.SetInt(StateKey + "PageKind", (int)selectedKind);
            SessionState.SetInt(StateKey + "PageIndex", selectedIndex);
            var guid = selectedLayout ? AssetDatabase.AssetPathToGUID(AssetDatabase.GetAssetPath(selectedLayout)) : string.Empty;
            SessionState.SetString(StateKey + "Layout", guid);
            openUse = null;
            pageScroll = Vector2.zero;
            GUI.FocusControl(null);
        }

        private void DrawSidebar(SectorPages.Page picked)
        {
            using var sidebar = new EditorGUILayout.VerticalScope(EditorStyles.helpBox, GUILayout.Width(SidebarWidth));
            sidebarScroll = EditorGUILayout.BeginScrollView(sidebarScroll);
            DrawGroup("Run sectors", SectorPages.PageKind.RunSector, picked);
            DrawGroup("Sector fixtures", SectorPages.PageKind.Fixture, picked);
            EditorGUILayout.EndScrollView();
        }

        private void DrawGroup(string label, SectorPages.PageKind kind, SectorPages.Page picked)
        {
            if (!pages.List.Any(page => page.Kind == kind)) return;
            GUILayout.Space(6f);
            GUILayout.Label(label, EditorStyles.boldLabel);
            foreach (var page in pages.List)
            {
                if (page.Kind != kind) continue;
                var active = picked.Kind == page.Kind && picked.Index == page.Index;
                var name = kind == SectorPages.PageKind.RunSector ? SectorLabel(page) : DisplayName(page);
                if (GUILayout.Toggle(active, new GUIContent(name, page.Name), EditorStyles.miniButton,
                        GUILayout.MaxWidth(SidebarWidth - 16f), GUILayout.Height(23f)) && !active)
                    Select(page);
            }
            GUILayout.Space(5f);
        }

        private static string DisplayName(SectorPages.Page page) =>
            ObjectNames.NicifyVariableName(page.Name.Length > 6 && page.Name.EndsWith("Sector", StringComparison.Ordinal)
                ? page.Name[..^6] : page.Name);

        private static string SectorLabel(SectorPages.Page page) => $"{page.Index + 1}  {DisplayName(page)}";

        private void DrawWorkspace(SectorPages.Page page, float width)
        {
            var labelWidth = EditorGUIUtility.labelWidth;
            EditorGUIUtility.labelWidth = Mathf.Clamp((width - Gutter * 2f) * .42f, 72f, 190f);
            try
            {
                using var pane = new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(true));
                if (page.Kind == SectorPages.PageKind.RunSector) DrawNavigation(width);
                pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
                using (new EditorGUILayout.HorizontalScope())
                {
                    GUILayout.Space(Gutter);
                    using (new EditorGUILayout.VerticalScope(GUILayout.MaxWidth(MaxPageWidth)))
                        DrawPage(page);
                    GUILayout.Space(Gutter);
                }
                EditorGUILayout.EndScrollView();
            }
            finally
            {
                EditorGUIUtility.labelWidth = labelWidth;
            }
        }

        private void DrawNavigation(float width)
        {
            var next = width < 425f
                ? EditorGUILayout.Popup((int)section, Sections, EditorStyles.toolbarPopup)
                : GUILayout.Toolbar((int)section, Sections, EditorStyles.toolbarButton);
            OpenSection((SectorPages.Section)next);
        }

        private void OpenSection(SectorPages.Section next)
        {
            if (next == section) return;
            SectorDesign.CancelTerrainTool();
            section = next;
            SessionState.SetInt(StateKey + "Section", (int)next);
            pageScroll = Vector2.zero;
            openUse = null;
            GUI.FocusControl(null);
        }

        private void DrawPage(SectorPages.Page page)
        {
            var isSector = page.Kind == SectorPages.PageKind.RunSector;
            GUILayout.Space(8f);
            EditorGUILayout.LabelField(ObjectNames.NicifyVariableName(page.Name), EditorStyles.largeLabel);

            var failures = pages.Checks(page);
            foreach (var message in failures)
                EditorGUILayout.HelpBox(message, MessageType.Error);

            if (!isSector)
            {
                DrawFixture(page);
                DrawUses(page);
                return;
            }

            var sector = page.Layout;
            if (!sector) return;
            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
                if (GUILayout.Button(new GUIContent("Design Sector", "Open Geography and this sector prefab for spatial editing in Scene view."),
                        GUILayout.Height(29f)))
                {
                    OpenSection(SectorPages.Section.Geography);
                    SectorDesign.Open(sector);
                }

            switch (section)
            {
                case SectorPages.Section.Overview:
                    DrawOverview(sector, failures.Count == 0);
                    break;
                case SectorPages.Section.Geography:
                    SectorDesign.DrawPanel(sector);
                    DrawOwnedFields(SectorPages.Encounter(sector).Where(field => field.Section == section));
                    break;
                case SectorPages.Section.Encounters:
                    DrawOwnedFields(SectorPages.Encounter(sector).Where(field => field.Section == section));
                    break;
                case SectorPages.Section.Scenery:
                    DrawRootFields(sector, Sector.StationDressField);
                    DrawOwnedFields(SectorPages.Scenery(sector));
                    break;
                case SectorPages.Section.Playtest:
                    DrawPlaytest(page, failures.Count == 0);
                    break;
            }
            if (section != SectorPages.Section.Playtest) DrawUses(page);
        }

        private void DrawOverview(Sector sector, bool valid)
        {
            Heading("Identity and locales");
            if (valid && sector.Faction)
                EditorGUILayout.LabelField(SectorPages.RankPilots(sector.Faction), EditorStyles.wordWrappedMiniLabel);
            DrawRootFields(sector, Sector.FactionField, Sector.LocalesField);
        }

        private void DrawPlaytest(SectorPages.Page page, bool valid)
        {
            var layout = page.Layout;
            int? seed = null;
            if (layout.Spawners.OfType<AsteroidFieldSpawner>().Any(spawner => spawner))
            {
                Heading("Asteroid layout");
                var saved = SectorDesignSeed.Get(layout);
                var picked = EditorGUILayout.DelayedIntField(SeedLabel, saved);
                if (picked != saved) SectorDesignSeed.Set(layout, picked);
                if (GUILayout.Button(new GUIContent("Use Authored Seed",
                        "Clear the preview override and use the seed on this sector's prefab."), EditorStyles.linkLabel))
                    SectorDesignSeed.Reset(layout);
                seed = SectorDesignSeed.Get(layout);
            }

            EditorGUILayout.HelpBox("Fly this sector as a standalone run with separate preview records.", MessageType.None);
            if (valid)
                try
                {
                    run.Check();
                }
                catch (InvalidOperationException error)
                {
                    EditorGUILayout.HelpBox(error.Message, MessageType.Error);
                    valid = false;
                }

            using (new EditorGUI.DisabledScope(!valid || !PreviewControlPanel.CanFlyCombat()))
                if (GUILayout.Button("Fly This Sector", GUILayout.Height(27f)))
                    PreviewControlPanel.FlyCombat(page.Index, seed);
        }

        private void DrawRootFields(Sector sector, params string[] fields)
        {
            var root = EditorFor(sector);
            root.Update();
            foreach (var field in fields)
                DrawProperty(root.FindProperty(field));
            Apply(root);
        }

        private void DrawOwnedFields(IEnumerable<SectorPages.EncounterField> fields)
        {
            foreach (var group in fields.GroupBy(field => field.AuthoredPrefab))
            {
                Heading("Authored on prefab");
                if (GUILayout.Button(new GUIContent(group.First().AuthoredIn, "Open the prefab that authors the fields below."),
                        EditorStyles.linkLabel))
                    OpenOwner(group.Key);
                foreach (var field in group)
                {
                    var serialized = EditorFor(field.Target);
                    serialized.Update();
                    using (new EditorGUI.DisabledScope(true))
                        DrawProperty(serialized.FindProperty(field.Field));
                }
            }
        }

        private void DrawUses(SectorPages.Page page)
        {
            var uses = pages.Uses(page).Where(value => page.Kind == SectorPages.PageKind.Fixture || value.Section == section).ToArray();
            if (uses.Length == 0) return;
            Heading("Referenced settings");
            foreach (var value in uses)
            {
                var key = $"{value.Target.GetInstanceID()}:{value.Title}";
                var open = openUse == key;
                var picked = EditorGUILayout.Foldout(open, value.Title, true);
                if (picked != open) openUse = picked ? key : null;

                if (!string.IsNullOrEmpty(value.UsedBy))
                    EditorGUILayout.LabelField($"Used by {value.UsedBy}", EditorStyles.wordWrappedMiniLabel);

                if (!picked) continue;
                using (new EditorGUI.IndentLevelScope())
                    DrawValue(value);
            }
        }

        private void DrawValue(SectorPages.SharedValue value)
        {
            foreach (var part in value.Parts)
            {
                if (!part.Target) continue;
                var serialized = EditorFor(part.Target);
                serialized.Update();
                if (part.Properties == null)
                {
                    if (GUILayout.Button(new GUIContent("Select asset", AssetDatabase.GetAssetPath(part.Target)),
                            EditorStyles.linkLabel))
                    {
                        Selection.activeObject = part.Target;
                        EditorGUIUtility.PingObject(part.Target);
                    }

                    var property = serialized.GetIterator();
                    for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
                        if (property.name != "m_Script")
                            DrawProperty(property);
                }
                else
                {
                    foreach (var name in part.Properties)
                    {
                        var property = serialized.FindProperty(name);
                        var owner = SectorPages.OwnerOf((Component)part.Target, name);
                        if (GUILayout.Button(new GUIContent($"Authored on {owner.name}",
                                "Open the authoring prefab. Editing the field below applies it on the selected layout."),
                                EditorStyles.linkLabel))
                            OpenOwner(owner);
                        DrawProperty(property);
                    }
                }
                Apply(serialized);
            }
        }

        private void DrawFixture(SectorPages.Page page)
        {
            var entries = fixturesObject.FindProperty(PreviewFixtures.FixturesField);
            var entry = entries.GetArrayElementAtIndex(page.Index);
            EditorGUILayout.PropertyField(entry, new GUIContent("Sector fixture"), true);
            Apply(fixturesObject);
        }

        private static void OpenOwner(GameObject owner)
        {
            var path = AssetDatabase.GetAssetPath(owner);
            if (!string.IsNullOrEmpty(path) && !EditorApplication.isPlayingOrWillChangePlaymode)
                PrefabStageUtility.OpenPrefab(path);
            else
                EditorGUIUtility.PingObject(owner);
        }

        private static void DrawProperty(SerializedProperty property) => EditorGUILayout.PropertyField(property, true);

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
            GUILayout.Space(8f);
            EditorGUILayout.LabelField(text, EditorStyles.boldLabel);
        }

        private void Bind()
        {
            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            if (host && host.sessionProfile != null) run = host.sessionProfile.run;
            fixtures = AssetDatabase.LoadAssetAtPath<PreviewFixtures>(PreviewHostBootstrap.FixturesPath);
            if (fixtures) fixturesObject = new SerializedObject(fixtures);
        }

        private void Release()
        {
            run = null;
            fixtures = null;
            fixturesObject?.Dispose();
            fixturesObject = null;
            foreach (var serialized in editors.Values) serialized.Dispose();
            editors.Clear();
            pages = null;
            openUse = null;
        }
    }
}
