using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Fixtures;
using Objectives;
using Ships.Command;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Game.Preview.Sectors
{
    /// <summary>
    /// The Sectors window's pages, checks, shared values and rank lines,
    /// over a sector run, the pacing assets its run sectors fly, its preview fixtures
    /// and the sector layouts. It writes nothing. Dealing a run sector to a position
    /// supplies a page's failure messages, and a shared value's users are the run
    /// sectors, fixtures and other layouts that reference the asset.
    /// </summary>
    internal sealed class SectorPages
    {
        private const int NamesShown = 3;

        private readonly SectorRun run;
        private readonly List<SectorPacing> pacings = new();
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
                pages.Add(new Page(ObjectName(run.Sectors[i]), PageKind.RunSector, i));
            foreach (var (sector, position) in Dealable())
            {
                var pacing = sector.PacingAt(position);
                if (!pacing || pacings.Contains(pacing)) continue;
                pages.Add(new Page(ObjectName(pacing), PageKind.Pacing, pacings.Count));
                pacings.Add(pacing);
            }
            for (var i = 0; i < this.fixtures.Count; i++)
                pages.Add(new Page(FixtureName(this.fixtures[i]), PageKind.Fixture, i));
        }

        public IReadOnlyList<Page> List => pages;

        // A malformed run may list more run sectors than a run sector has positions.
        private int Positions => Math.Min(run.Sectors.Count, SectorRun.MostSectors);

        public RunSector RunSectorOf(Page page) => run.Sectors[page.Index];

        public SectorPacing PacingOf(Page page) => pacings[page.Index];

        /// <summary>Which run sectors fly the page's pacing asset, and at which positions.</summary>
        public string PacingUsers(Page page)
        {
            var pacing = PacingOf(page);
            var byPosition = new List<string>();
            for (var position = 0; position < Positions; position++)
            {
                var users = run.Sectors.Where(sector => sector && sector.PacingAt(position) == pacing)
                    .Select(ObjectName).ToArray();
                if (users.Length > 0) byPosition.Add($"{string.Join(", ", users)} at position {position + 1}");
            }
            return byPosition.Count == 0 ? "Used by no run sector." : $"Used by {string.Join("; ", byPosition)}.";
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
            if (page.Kind != PageKind.Fixture)
            {
                try
                {
                    run.CheckListing();
                }
                catch (InvalidOperationException ex)
                {
                    return new[] { ex.Message };
                }
            }
            switch (page.Kind)
            {
                case PageKind.RunSector:
                {
                    var sector = RunSectorOf(page);
                    if (!sector) return new[] { $"Run sector {page.Index + 1} is empty." };
                    try
                    {
                        sector.Check();
                    }
                    catch (InvalidOperationException ex)
                    {
                        return new[] { ex.Message };
                    }
                    return Enumerable.Range(0, run.Sectors.Count).Select(position => DealFailure(sector, position))
                        .Where(message => message != null).ToArray();
                }
                case PageKind.Pacing:
                {
                    var pacing = PacingOf(page);
                    return Dealable().Where(pair => pair.sector.PacingAt(pair.position) == pacing)
                        .Select(pair => DealFailure(pair.sector, pair.position))
                        .Where(message => message != null).ToArray();
                }
                default:
                    return TryResolveFixture(page, out _, out var failure) ? Array.Empty<string>() : new[] { failure };
            }
        }

        public IReadOnlyList<SharedValue> Uses(Page page)
        {
            var list = new List<SharedValue>();
            var seen = new HashSet<int>();
            Sector layout = null;
            switch (page.Kind)
            {
                case PageKind.RunSector:
                    var sector = RunSectorOf(page);
                    if (!sector) break;
                    layout = sector.Layout;
                    AddAsset(list, seen, layout.Faction);
                    for (var position = 0; position < Positions; position++)
                        AddAsset(list, seen, sector.PacingAt(position));
                    break;
                case PageKind.Pacing:
                    var block = PacingOf(page).block;
                    if (block == null) break;
                    AddAsset(list, seen, block.elite);
                    AddAsset(list, seen, block.field);
                    break;
                default:
                    if (!TryResolveFixture(page, out var dealt, out _))
                    {
                        layout = fixtures[page.Index]?.layout;
                        break;
                    }
                    if (dealt == null) break;
                    layout = dealt.Layout;
                    AddAsset(list, seen, dealt.Faction);
                    AddAsset(list, seen, dealt.Pacing.Elite);
                    AddAsset(list, seen, dealt.Pacing.Field);
                    break;
            }
            if (layout)
            {
                foreach (var feel in Feels(layout))
                    AddAsset(list, seen, feel);
                AddNumbers(list, layout);
            }
            return list;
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

        private void AddAsset(List<SharedValue> list, HashSet<int> seen, Object asset)
        {
            if (!asset || !seen.Add(asset.GetInstanceID())) return;
            var value = new SharedValue(ObjectName(asset), Label(asset));
            value.AddWhole(asset);
            list.Add(value);
        }

        private void AddNumbers(List<SharedValue> list, Sector layout)
        {
            var usedBy = Label(layout);
            var director = layout.GetComponentInChildren<WaveDirector>(true);
            var spine = layout.GetComponentInChildren<PhaseSpineModule>(true);
            var lulls = new SharedValue("Lulls", usedBy);
            AddFields(lulls, director, "lullSeconds", "openingLullSeconds");
            AddFields(lulls, spine, "beaconDistance");
            AddZone(lulls, SpineZone(spine, "beaconZone"));
            if (lulls.Parts.Count > 0) list.Add(lulls);

            AddGroup(list, "Beacon lead and grace", usedBy, spine, "beaconLeadSeconds", "beaconGraceSeconds");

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

        // Every (run sector, position) pair a deal of this run can make.
        private IEnumerable<(RunSector sector, int position)> Dealable()
        {
            for (var position = 0; position < Positions; position++)
                foreach (var sector in run.Sectors)
                    if (sector)
                        yield return (sector, position);
        }

        private string DealFailure(RunSector sector, int position)
        {
            try
            {
                sector.Check();
                _ = SectorRun.Visit(sector, position, sector.Locales[0]);
                return null;
            }
            catch (InvalidOperationException ex)
            {
                return $"At position {position + 1}: {ex.Message}";
            }
        }

        private bool TryResolveFixture(Page page, out DealtSector dealt, out string failure)
        {
            failure = null;
            dealt = null;
            var fixture = fixtures[page.Index];
            if (fixture == null) return true;
            try
            {
                dealt = fixture.Resolve(0);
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
                if (SectorUses(sector, asset)) names.Add(ObjectName(sector));
            if (run.Sectors.Count > 0 && names.Count == run.Sectors.Count) return "all sectors";
            foreach (var fixture in fixtures)
                if (FixtureUses(fixture, asset)) AddName(names, FixtureName(fixture));
            foreach (var layout in layouts)
                if (LayoutUses(layout, asset)) AddName(names, ObjectName(layout));
            if (names.Count == 0) return "";
            if (names.Count <= NamesShown) return string.Join(", ", names);
            return string.Join(", ", names.GetRange(0, NamesShown)) + ", …";
        }

        private bool SectorUses(RunSector sector, Object asset)
        {
            if (!sector || !asset) return false;
            if (sector == asset || sector.Layout.Faction == asset) return true;
            for (var position = 0; position < Positions; position++)
            {
                var pacing = sector.PacingAt(position);
                if (pacing && (pacing == asset || PacingUses(pacing.block, asset))) return true;
            }
            return LayoutUses(sector.Layout, asset);
        }

        private static bool PacingUses(PacingBlock block, Object asset) =>
            block != null && (block.elite == asset || block.field == asset);

        private bool FixtureUses(PreviewFixture fixture, Object asset)
        {
            if (fixture == null || !asset) return false;
            if (fixture.layout == asset) return true;
            DealtSector dealt;
            try
            {
                dealt = fixture.Resolve(0);
            }
            catch (InvalidOperationException)
            {
                dealt = null;
            }
            if (dealt != null && (dealt.Faction == asset || dealt.Pacing.Elite == asset || dealt.Pacing.Field == asset))
                return true;
            return LayoutUses(fixture.layout, asset);
        }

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

        internal enum PageKind { RunSector, Pacing, Fixture }

        internal readonly struct Page
        {
            public Page(string name, PageKind kind, int index)
            {
                Name = name;
                Kind = kind;
                Index = index;
            }

            public string Name { get; }
            public PageKind Kind { get; }
            public int Index { get; }
        }

        internal sealed class SharedValue
        {
            private readonly List<Part> parts = new();

            public SharedValue(string title, string usedBy)
            {
                Title = title;
                UsedBy = usedBy;
            }

            public string Title { get; }
            public string UsedBy { get; }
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
