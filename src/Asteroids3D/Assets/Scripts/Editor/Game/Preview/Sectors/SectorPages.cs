using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Fixtures;
using Objectives;
using Ships.Command;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Preview.Sectors
{
    /// <summary>
    /// The Sectors window's pages, checks, shared values, encounter fields and rank lines, over a
    /// sector run, its preview fixtures and the sector layouts. It writes nothing. Staging a listed
    /// sector at its written position supplies a page's failure messages, a shared value's users are
    /// the listed sectors, fixtures and other layouts that reference the asset, and each encounter
    /// field names the prefab in its variant chain that authors its value.
    /// </summary>
    internal sealed class SectorPages
    {
        private const int NamesShown = 3;

        // Each part's encounter fields, by serialized name.
        private static readonly (Type part, string[] fields)[] EncounterParts =
        {
            (typeof(WaveDirector), new[] { "phases", "rivalCap", "minionCap", "eliteProfile" }),
            (typeof(SectorHunt), new[] { "patrols", "searchSeconds", "holdsForModPick" }),
            (typeof(RepairStation), new[] { "repairStations" }),
            (typeof(ModStation), new[] { "modStations", "leadsAhead" }),
            (typeof(Armory), new[] { "armories" }),
            (typeof(AsteroidFieldSpawner), new[] { "preset" }),
        };

        private readonly SectorRun run;
        private readonly IReadOnlyList<PreviewFixture> fixtures;
        private readonly IReadOnlyList<Sector> layouts;
        private readonly List<Page> pages = new();
        private readonly Dictionary<int, HashSet<int>> componentRefs = new();
        private readonly Dictionary<int, ScriptableObject[]> feelAssets = new();
        private readonly Dictionary<string, HashSet<string>> dependencyPaths = new();

        public SectorPages(SectorRun run, IReadOnlyList<PreviewFixture> fixtures, IReadOnlyList<Sector> layouts)
        {
            if (!run) throw new ArgumentNullException(nameof(run));
            this.run = run;
            this.fixtures = fixtures;
            this.layouts = layouts;
            for (var i = 0; i < run.Sectors.Count; i++)
                pages.Add(new Page(ObjectName(run.Sectors[i]), PageKind.RunSector, i, run.Sectors[i]));
            for (var i = 0; i < this.fixtures.Count; i++)
                pages.Add(new Page(FixtureName(this.fixtures[i]), PageKind.Fixture, i, this.fixtures[i]?.layout));
        }

        public IReadOnlyList<Page> List => pages;

        public Sector RunSectorOf(Page page) => page.Layout;

        internal bool Matches(IReadOnlyList<Sector> sectors, IReadOnlyList<PreviewFixture> entries)
        {
            if (pages.Count != sectors.Count + entries.Count) return false;
            for (var i = 0; i < sectors.Count; i++)
                if (pages[i].Kind != PageKind.RunSector || pages[i].Layout != sectors[i]) return false;
            for (var i = 0; i < entries.Count; i++)
                if (pages[sectors.Count + i].Kind != PageKind.Fixture ||
                    pages[sectors.Count + i].Layout != entries[i]?.layout) return false;
            return true;
        }

        public static SectorPages Load()
        {
            var host = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath);
            if (!host || host.sessionProfile == null || !host.sessionProfile.run) return null;
            var asset = AssetDatabase.LoadAssetAtPath<PreviewFixtures>(PreviewHostBootstrap.FixturesPath);
            var entries = asset ? asset.Entries : Array.Empty<PreviewFixture>();
            return new SectorPages(host.sessionProfile.run, entries, ProjectLayouts());
        }

        public IReadOnlyList<string> Checks(Page page)
        {
            if (page.Kind == PageKind.Fixture)
                return TryResolveFixture(page, out var failure) ? Array.Empty<string>() : new[] { failure };
            try
            {
                run.CheckListing();
            }
            catch (InvalidOperationException ex)
            {
                return new[] { ex.Message };
            }
            var sector = RunSectorOf(page);
            try
            {
                _ = SectorRun.Stage(sector, page.Index, sector.Locales[0]);
                return Array.Empty<string>();
            }
            catch (InvalidOperationException ex)
            {
                return new[] { $"At position {page.Index + 1}: {ex.Message}" };
            }
        }

        public IReadOnlyList<SharedValue> Uses(Page page)
        {
            var list = new List<SharedValue>();
            var seen = new HashSet<int>();
            var layout = page.Layout;
            if (!layout) return list;
            AddAsset(list, seen, layout.Faction, Section.Overview);
            foreach (var field in Encounter(layout).Concat(Scenery(layout)))
            {
                using var serialized = new SerializedObject(field.Target);
                var property = serialized.FindProperty(field.Field);
                if (property.propertyType == SerializedPropertyType.ObjectReference)
                    AddAsset(list, seen, property.objectReferenceValue, field.Section);
            }
            foreach (var feel in Feels(layout))
                AddAsset(list, seen, feel, Section.Encounters);
            AddNumbers(list, layout);
            return list;
        }

        /// <summary>Each encounter field <paramref name="layout"/>'s parts carry, with the prefab that authors its value.</summary>
        public static IReadOnlyList<EncounterField> Encounter(Sector layout)
        {
            var found = new List<EncounterField>();
            if (!layout) return found;
            foreach (var (type, names) in EncounterParts)
            {
                var part = layout.Spawners.Cast<Component>().Concat(layout.Modules)
                    .FirstOrDefault(candidate => candidate && type.IsInstanceOfType(candidate));
                if (!part) continue;
                foreach (var name in names)
                    found.Add(new EncounterField(part, name, OwnerOf(part, name),
                        type == typeof(AsteroidFieldSpawner) ? Section.Geography : Section.Encounters));
            }
            return found;
        }

        internal static IEnumerable<EncounterField> Scenery(Sector layout)
        {
            var spawner = layout.Spawners.OfType<AsteroidFieldSpawner>().FirstOrDefault(candidate => candidate);
            if (!spawner) yield break;
            foreach (var name in new[] { "rocks", "scenery" })
                yield return new EncounterField(spawner, name, OwnerOf(spawner, name), Section.Scenery);
        }

        internal static GameObject OwnerOf(Component part, string field)
        {
            Object current = part;
            while (true)
            {
                var root = AssetDatabase.LoadMainAssetAtPath(AssetDatabase.GetAssetPath(current)) as GameObject;
                if (!root) return part.transform.root.gameObject;
                if (PrefabUtility.GetPrefabAssetType(root) != PrefabAssetType.Variant) return root;
                using (var serialized = new SerializedObject(current))
                {
                    var property = serialized.FindProperty(field);
                    if (property == null || property.prefabOverride) return root;
                }
                var source = PrefabUtility.GetCorrespondingObjectFromSource(current);
                if (!source) return root;
                current = source;
            }
        }

        internal static string RankPilots(Faction faction)
        {
            var rival = faction.Rival;
            var minion = faction.Minion;
            return $"Rival ({PilotName(rival.pilot)}) \u00b7 Minion ({PilotName(minion.pilot)})";
        }

        private static string PilotName(Ships.Command.Flight pilot)
        {
            var name = pilot.name;
            const string suffix = "Pilot";
            return name.EndsWith(suffix, StringComparison.Ordinal) && name.Length > suffix.Length
                ? name.Substring(0, name.Length - suffix.Length)
                : name;
        }

        private void AddAsset(List<SharedValue> list, HashSet<int> seen, Object asset, Section section)
        {
            if (!asset || !seen.Add(asset.GetInstanceID())) return;
            var value = new SharedValue(ObjectName(asset), Label(asset), section);
            value.AddWhole(asset);
            list.Add(value);
        }

        private void AddNumbers(List<SharedValue> list, Sector layout)
        {
            var usedBy = Label(layout);
            var director = layout.GetComponentInChildren<WaveDirector>(true);
            var spine = layout.GetComponentInChildren<PhaseSpineModule>(true);
            var lulls = new SharedValue("Lulls", usedBy);
            AddFields(lulls, director, "lullSeconds", "minimumRecoverySeconds", "maximumRecoverySeconds", "openingLullSeconds");
            AddFields(lulls, spine, "beaconDistance");
            AddZone(lulls, SpineZone(spine, "beaconZone"));
            if (lulls.Parts.Count > 0) list.Add(lulls);

            AddGroup(list, "Beacon grace", usedBy, spine, "beaconGraceSeconds");

            var extraction = new SharedValue("Extraction", usedBy);
            AddFields(extraction, spine, "zoneDistance", "zoneClearance");
            AddZone(extraction, SpineZone(spine, "extractionZone"));
            if (extraction.Parts.Count > 0) list.Add(extraction);

            AddGroup(list, "Spawn rings", usedBy, director, "spawnRadius", "groupSpread");
        }

        private static ExtractionZone SpineZone(PhaseSpineModule spine, string field)
        {
            if (!spine) return null;
            using var serialized = new SerializedObject(spine);
            return serialized.FindProperty(field)?.objectReferenceValue as ExtractionZone;
        }

        private static void AddZone(SharedValue value, ExtractionZone zone)
        {
            if (!zone) return;
            AddFields(value, zone, "blockDistance", "departureHeading");
            AddFields(value, zone.GetComponent<SphereCollider>(), "m_Radius");
        }

        private static void AddGroup(List<SharedValue> list, string title, string usedBy, Object target,
            params string[] names)
        {
            var value = new SharedValue(title, usedBy);
            AddFields(value, target, names);
            if (value.Parts.Count > 0) list.Add(value);
        }

        private static void AddFields(SharedValue value, Object target, params string[] names)
        {
            var present = Present(target, names);
            if (present.Length > 0) value.Add(target, present);
        }

        private static string[] Present(Object target, string[] names)
        {
            if (!target) return Array.Empty<string>();
            using var so = new SerializedObject(target);
            var found = new List<string>(names.Length);
            foreach (var name in names)
                if (so.FindProperty(name) != null) found.Add(name);
            return found.ToArray();
        }

        private bool TryResolveFixture(Page page, out string failure)
        {
            failure = null;
            var fixture = fixtures[page.Index];
            if (fixture == null) return true;
            try
            {
                _ = fixture.Resolve(0);
                return true;
            }
            catch (InvalidOperationException ex)
            {
                failure = ex.Message;
                return false;
            }
        }

        private string Label(Object asset)
        {
            var names = new List<string>();
            foreach (var sector in run.Sectors)
                if (LayoutUses(sector, asset)) names.Add(ObjectName(sector));
            if (run.Sectors.Count > 0 && names.Count == run.Sectors.Count) return "all sectors";
            foreach (var fixture in fixtures)
                if (FixtureUses(fixture, asset)) AddName(names, FixtureName(fixture));
            foreach (var layout in layouts)
                if (LayoutUses(layout, asset)) AddName(names, ObjectName(layout));
            if (names.Count == 0) return "";
            if (names.Count <= NamesShown) return string.Join(", ", names);
            return string.Join(", ", names.GetRange(0, NamesShown)) + ", …";
        }

        private bool FixtureUses(PreviewFixture fixture, Object asset) =>
            fixture != null && LayoutUses(fixture.layout, asset);

        private bool LayoutUses(Sector layout, Object asset)
        {
            if (!layout || !asset) return false;
            if (layout == asset) return true;
            return ComponentReferences(layout, asset) || DependsOn(layout, asset);
        }

        private bool ComponentReferences(Sector layout, Object asset)
        {
            Ensure(layout);
            return componentRefs[layout.GetInstanceID()].Contains(asset.GetInstanceID());
        }

        private ScriptableObject[] Feels(Sector layout)
        {
            Ensure(layout);
            return feelAssets[layout.GetInstanceID()];
        }

        private void Ensure(Sector layout)
        {
            var id = layout.GetInstanceID();
            if (componentRefs.ContainsKey(id)) return;
            var refs = new HashSet<int>();
            var feels = new List<ScriptableObject>();
            var seen = new HashSet<int>();
            foreach (var behaviour in layout.GetComponentsInChildren<MonoBehaviour>(true))
            {
                if (!behaviour) continue;
                using var serialized = new SerializedObject(behaviour);
                var property = serialized.GetIterator();
                if (!property.Next(true)) continue;
                do
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference) continue;
                    var reference = property.objectReferenceValue;
                    if (!reference) continue;
                    refs.Add(reference.GetInstanceID());
                    var asset = reference as ScriptableObject;
                    if (!asset || !IsFeel(property.name, asset) || !seen.Add(asset.GetInstanceID())) continue;
                    feels.Add(asset);
                }
                while (property.Next(true));
            }
            componentRefs[id] = refs;
            feelAssets[id] = feels.ToArray();
        }

        private static bool IsFeel(string propertyName, ScriptableObject asset) =>
            propertyName == "feel" || asset.GetType().Name.Contains("Feel");

        private bool DependsOn(Sector layout, Object asset)
        {
            var layoutPath = AssetDatabase.GetAssetPath(layout);
            var assetPath = AssetDatabase.GetAssetPath(asset);
            if (string.IsNullOrEmpty(layoutPath) || string.IsNullOrEmpty(assetPath)) return false;
            if (!dependencyPaths.TryGetValue(layoutPath, out var paths))
            {
                paths = new HashSet<string>(AssetDatabase.GetDependencies(layoutPath, true));
                dependencyPaths[layoutPath] = paths;
            }
            return paths.Contains(assetPath);
        }

        private static void AddName(List<string> names, string name)
        {
            if (!names.Contains(name)) names.Add(name);
        }

        private static string FixtureName(PreviewFixture fixture)
        {
            if (fixture == null || !fixture.layout || string.IsNullOrEmpty(fixture.layout.name)) return "unnamed";
            return fixture.layout.name;
        }

        private static string ObjectName(Object asset) =>
            asset && !string.IsNullOrEmpty(asset.name) ? asset.name : "unnamed";

        private static Sector[] ProjectLayouts() =>
            AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" })
                .Select(AssetDatabase.GUIDToAssetPath)
                .Select(path => AssetDatabase.LoadAssetAtPath<Sector>(path))
                .Where(sector => sector)
                .OrderBy(sector => sector.name, StringComparer.Ordinal)
                .ToArray();

        internal enum Section { Overview, Geography, Encounters, Scenery, Playtest }

        internal enum PageKind { RunSector, Fixture }

        internal readonly struct Page
        {
            public Page(string name, PageKind kind, int index, Sector layout)
            {
                Name = name;
                Kind = kind;
                Index = index;
                Layout = layout;
            }

            public string Name { get; }
            public PageKind Kind { get; }
            public int Index { get; }
            public Sector Layout { get; }
        }

        internal readonly struct EncounterField
        {
            public EncounterField(Component target, string field, GameObject authoredPrefab, Section section)
            {
                Target = target;
                Field = field;
                AuthoredPrefab = authoredPrefab;
                Section = section;
            }

            public Component Target { get; }
            public string Field { get; }
            public GameObject AuthoredPrefab { get; }
            public string AuthoredIn => ObjectName(AuthoredPrefab);
            public Section Section { get; }
        }

        internal sealed class SharedValue
        {
            private readonly List<Part> parts = new();

            public SharedValue(string title, string usedBy, Section section = Section.Encounters)
            {
                Title = title;
                UsedBy = usedBy;
                Section = section;
            }

            public string Title { get; }
            public string UsedBy { get; }
            public Section Section { get; }
            public Object Target => parts.Count == 0 ? null : parts[0].Target;
            public IReadOnlyList<Part> Parts => parts;

            public void AddWhole(Object target) => parts.Add(new Part(target, null));

            public void Add(Object target, string[] properties) => parts.Add(new Part(target, properties));
        }

        internal readonly struct Part
        {
            public Part(Object target, string[] properties)
            {
                Target = target;
                Properties = properties;
            }

            public Object Target { get; }
            public string[] Properties { get; }
        }
    }
}
