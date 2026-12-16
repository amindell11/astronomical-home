using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using Game.Audio;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Tests.EditMode.Audio
{
    /// <summary>
    /// The FMOD wiring rules the hosted suite enforces without the package: every event path the
    /// game references, every bus path and snapshot path a script names and every parameter name
    /// a constant carries exist in the committed GUIDs export (a Studio rename is otherwise caught
    /// only by the local evidence tests), every exported event feeds a bus the volume sliders move,
    /// every sound slot on a prefab names an event, and no prefab or scene carries a missing script
    /// (an FMOD component placed without FMOD's own script GUID shows up as one against the FMOD stub).
    /// </summary>
    [Category("Audio")]
    public sealed class FmodWiringEditModeTests
    {
        private static readonly string GuidsPath = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "..", "..", "audio", "fmod", "Build", "GUIDs.txt"));
        private static readonly string StudioPath = Path.GetFullPath(
            Path.Combine(Application.dataPath, "..", "..", "..", "audio", "fmod", "Metadata"));

        // Assembled from pieces so this file's own text never scans as a referenced event, bus, snapshot or parameter.
        private static readonly string EventPrefix = "event" + ":/";
        private static readonly Regex EventPath = new Regex(Regex.Escape(EventPrefix) + "[^\\s\"'`<>]+");
        private static readonly string ParameterPrefix = "parameter" + ":/";
        private static readonly Regex ParameterConstant = new Regex(@"const\s+string\s+\w+Param" + @"eter\s*=\s*""([^""]+)""");
        private static readonly string BusPrefix = "bus" + ":/";
        private static readonly Regex BusPath = new Regex("\"(" + Regex.Escape(BusPrefix) + "[^\"]*)\"");
        private static readonly string SnapshotPrefix = "snapshot" + ":/";
        private static readonly Regex SnapshotPath = new Regex("\"(" + Regex.Escape(SnapshotPrefix) + "[^\"]*)\"");

        // Their tooltips let these stay empty.
        private static readonly string[] OptionalSounds = { "holdEvent", "tellSound" };

        [Test]
        public void ReferencedEventPaths_ExistInGuidsExport()
        {
            var known = KnownPaths(EventPrefix);
            Assert.That(known, Is.Not.Empty, GuidsPath);
            var referenced = ReferencedEventPaths();
            Assert.That(referenced, Is.Not.Empty, "nothing references an event path: the scan is broken");
            Assert.That(MissingPaths(referenced, known), Is.Empty);
        }

        [Test]
        public void ParameterNameConstants_ExistInGuidsExport()
        {
            var known = KnownPaths(ParameterPrefix);
            Assert.That(known, Is.Not.Empty, GuidsPath);
            var referenced = ReferencedParameterNames();
            Assert.That(referenced, Is.Not.Empty, "no parameter constant found: the scan is broken");
            Assert.That(MissingPaths(referenced, known), Is.Empty);
        }

        [Test]
        public void BusPathConstants_ExistInGuidsExport()
        {
            var known = KnownPaths(BusPrefix);
            Assert.That(known, Is.Not.Empty, GuidsPath);
            var referenced = ReferencedQuotedPaths(BusPath);
            Assert.That(referenced, Is.Not.Empty, "nothing names a bus path: the scan is broken");
            Assert.That(MissingPaths(referenced, known), Is.Empty);
        }

        [Test]
        public void SnapshotPathConstants_ExistInGuidsExport()
        {
            var known = KnownPaths(SnapshotPrefix);
            Assert.That(known, Is.Not.Empty, GuidsPath);
            var referenced = ReferencedQuotedPaths(SnapshotPath);
            Assert.That(referenced, Is.Not.Empty, "nothing names a snapshot path: the scan is broken");
            Assert.That(MissingPaths(referenced, known), Is.Empty);
        }

        [Test]
        public void EveryExportedEvent_FeedsABusTheVolumeSlidersMove()
        {
            var groups = Directory.EnumerateFiles(Path.Combine(StudioPath, "Group"), "*.xml")
                .Select(file => StudioObject(file, "MixerGroup")).ToDictionary(group => (string)group.Attribute("id"));
            var stray = new List<string>();
            foreach (var line in File.ReadLines(GuidsPath).Where(line => line.Contains(EventPrefix)))
            {
                var id = line.Substring(0, line.IndexOf(' '));
                var path = line.Substring(id.Length + 1).Trim();
                var bus = "";
                var next = Output(StudioObject(Path.Combine(StudioPath, "Event", id + ".xml"), "MixerInput"));
                for (; groups.TryGetValue(next, out var group); next = Output(group))
                    bus = BusPrefix + group.Elements("property").Single(p => (string)p.Attribute("name") == "name").Value.Trim();

                // A menu muffles the World bus alone.
                var inWorld = Regex.IsMatch(path, ":/(Ships|Weapons|World)/");
                if (inWorld ? bus != MixBuses.World : bus is not (MixBuses.World or MixBuses.Music or MixBuses.Ui))
                    stray.Add($"{path} feeds '{bus}'");
            }
            Assert.That(stray, Is.Empty);
        }

        [Test]
        public void EverySoundSlotOnAPrefab_NamesAnEvent()
        {
            var empty = new List<string>();
            var filled = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs", "Assets/Visuals" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".prefab")) continue;
                var root = (GameObject)AssetDatabase.LoadMainAssetAtPath(path);
                foreach (var part in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    using var fields = new SerializedObject(part);
                    var slot = fields.GetIterator();
                    for (var enter = true; slot.NextVisible(enter); enter = false)
                    {
                        if (slot.type != "EventReference" || OptionalSounds.Contains(slot.name)) continue;
                        if (slot.FindPropertyRelative("Path").stringValue != "") filled++;
                        else empty.Add($"{path}: {part.GetType().Name}.{slot.name}");
                    }
                }
            }
            Assert.That(filled, Is.GreaterThan(0), "no prefab carries a sound slot: the scan is broken");
            Assert.That(empty, Is.Empty);
        }

        [Test]
        public void Prefabs_CarryNoMissingScripts()
        {
            var broken = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".prefab")) continue;
                var root = AssetDatabase.LoadMainAssetAtPath(path) as GameObject;
                Assert.That(root, Is.Not.Null, path);
                CollectMissingScripts(path, root, broken);
            }
            Assert.That(broken, Is.Empty, string.Join("\n", broken));
        }

        [Test]
        public void Scenes_CarryNoMissingScripts()
        {
            var broken = new List<string>();
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                try
                {
                    foreach (var root in scene.GetRootGameObjects())
                        CollectMissingScripts(path, root, broken);
                }
                finally
                {
                    EditorSceneManager.CloseScene(scene, true);
                }
            }
            Assert.That(broken, Is.Empty, string.Join("\n", broken));
        }

        private static void CollectMissingScripts(string asset, GameObject root, List<string> broken)
        {
            foreach (var node in root.GetComponentsInChildren<Transform>(true))
            {
                var count = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(node.gameObject);
                if (count > 0)
                    broken.Add($"{asset} at '{root.name}/{AnimationUtility.CalculateTransformPath(node, root.transform)}': {count} missing script(s)");
            }
        }

        private static XElement StudioObject(string file, string type) =>
            XDocument.Parse(File.ReadAllText(file)).Root.Elements("object").Single(o => (string)o.Attribute("class") == type);

        private static string Output(XElement mixer) =>
            mixer.Elements("relationship").Single(r => (string)r.Attribute("name") == "output").Value.Trim();

        private static HashSet<string> KnownPaths(string prefix) =>
            File.ReadLines(GuidsPath)
                .Select(line => line.Substring(line.IndexOf(' ') + 1).Trim())
                .Where(path => path.StartsWith(prefix))
                .ToHashSet();

        private static List<(string path, string file)> ReferencedEventPaths()
        {
            var prefabs = Directory.EnumerateFiles(Application.dataPath, "*.prefab", SearchOption.AllDirectories);
            var scenes = Directory.EnumerateFiles(Application.dataPath, "*.unity", SearchOption.AllDirectories);
            var found = new List<(string, string)>();
            foreach (var file in prefabs.Concat(scenes).Concat(ScriptFiles()))
                foreach (Match match in EventPath.Matches(File.ReadAllText(file)))
                    found.Add((match.Value, RelativePath(file)));
            return found;
        }

        private static List<(string path, string file)> ReferencedParameterNames()
        {
            var found = new List<(string, string)>();
            foreach (var file in ScriptFiles())
                foreach (Match match in ParameterConstant.Matches(File.ReadAllText(file)))
                    found.Add((ParameterPrefix + match.Groups[1].Value, RelativePath(file)));
            return found;
        }

        private static List<(string path, string file)> ReferencedQuotedPaths(Regex pattern)
        {
            var found = new List<(string, string)>();
            foreach (var file in ScriptFiles())
                foreach (Match match in pattern.Matches(File.ReadAllText(file)))
                    found.Add((match.Groups[1].Value, RelativePath(file)));
            return found;
        }

        private static IEnumerable<string> ScriptFiles() =>
            Directory.EnumerateFiles(Path.Combine(Application.dataPath, "Scripts"), "*.cs", SearchOption.AllDirectories);

        private static string RelativePath(string file) =>
            file.Substring(Application.dataPath.Length + 1).Replace('\\', '/');

        private static List<string> MissingPaths(IEnumerable<(string path, string file)> referenced, ICollection<string> known) =>
            referenced.Where(r => !known.Contains(r.path)).Select(r => $"{r.path} ({r.file})").ToList();
    }
}
