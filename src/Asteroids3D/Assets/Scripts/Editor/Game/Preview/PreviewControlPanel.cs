using System;
using System.Collections.Generic;
using System.Linq;
using Game.Preview.Targets;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Game.Preview
{
    /// <summary>
    /// Opens on a tuning target, offers that target's Replay and Playtest entries, and draws only its
    /// knobs. Replay drives a subject's timeline; Playtest runs the real game and can restart it. Both
    /// edit the feel assets the game ships, in place under the preview's snapshot. Everything either
    /// shows renders in the Game View.
    /// </summary>
    internal sealed class PreviewControlPanel : EditorWindow
    {
        private readonly Dictionary<ScriptableObject, SerializedObject> knobs = new();
        // Finding a target's profiles searches the project, too slow for every GUI event.
        private readonly Dictionary<TuningTarget, ScriptableObject[]> profiles = new();
        private PreviewHost host;
        [SerializeField] private int targetIndex;
        [SerializeField] private PreviewEntry selectedEntry;
        [SerializeField] private int combatSector = PreviewHost.WholeRun;
        [SerializeField] private LocaleSky combatLocale;
        [SerializeField] private bool playerInvulnerable;
        private LocaleSky[] locales;
        private Vector2 scroll;
        private bool drewReadyPlaytest;
        private int drawnEditCount;

        private static readonly GUIContent PlayerInvulnerableLabel = new("Player invulnerable",
            "Blocks every hit on the player. Takes effect when a Playtest starts or restarts.");

        private TuningTarget Target => TuningTarget.All[targetIndex];

        [MenuItem("Window/Preview Host")]
        public static void Open() => GetWindow<PreviewControlPanel>("Preview Host");

        internal static bool CanFlyCombat()
        {
            if (!EditorApplication.isPlaying) return !EditorApplication.isPlayingOrWillChangePlaymode;
            var live = UnityEngine.Object.FindFirstObjectByType<PreviewHost>();
            return live && live.Fault == null && live.IsReady;
        }

        internal static void FlyCombat(int sectorIndex, int? asteroidLayoutSeed = null)
        {
            var open = Resources.FindObjectsOfTypeAll<PreviewControlPanel>();
            var panel = open.Length > 0 ? open[0] : GetWindow<PreviewControlPanel>("Preview Host", false);
            panel.Fly(sectorIndex, asteroidLayoutSeed);
        }

        private void Fly(int sectorIndex, int? asteroidLayoutSeed)
        {
            if (!CanFlyCombat()) return;
            combatSector = sectorIndex;
            combatLocale = null;
            selectedEntry = PreviewEntry.Combat;
            if (!EditorApplication.isPlaying)
            {
                PreviewHostBootstrap.EnterPlayMode(PreviewEntry.Combat, combatSector, combatLocale, playerInvulnerable, asteroidLayoutSeed);
                return;
            }
            var live = UnityEngine.Object.FindFirstObjectByType<PreviewHost>();
            live.combatSector = combatSector;
            live.combatLocale = combatLocale;
            live.CombatAsteroidLayoutSeed = asteroidLayoutSeed;
            live.playerInvulnerable = playerInvulnerable;
            if (live.Entry == PreviewEntry.Combat) live.RestartPlaytest();
            else live.Select(PreviewEntry.Combat);
            Repaint();
        }

        private void OnEnable() => wantsMouseMove = true;

        // One redraw costs several game frames; a ready Playtest redraws on input or edits.
        private void Update()
        {
            if (!EditorApplication.isPlaying) return;
            if (drewReadyPlaytest && host && host.IsReady && EditCount() == drawnEditCount) return;
            Repaint();
        }

        private int EditCount() => ProfilesOf(Target).Sum(profile => EditorUtility.GetDirtyCount(profile));

        private void OnProjectChange() => locales = null;

        private void OnGUI()
        {
            if (!EditorApplication.isPlaying)
            {
                DrawEntry();
                return;
            }
            // Some targets draw live values, which no profile edit announces.
            if (Event.current.type == EventType.MouseMove) Repaint();
            if (!host)
            {
                host = FindFirstObjectByType<PreviewHost>();
                profiles.Clear();
            }
            if (!host)
            {
                EditorGUILayout.HelpBox("Play mode without a preview host. Stop, then enter the preview from here.",
                    MessageType.Info);
                return;
            }
            if (host.Fault != null)
            {
                EditorGUILayout.HelpBox($"The preview faulted: {host.Fault.Message}\nThe console has the stack. " +
                                        "Exit play mode to recover.", MessageType.Error);
                return;
            }
            if (!Target.Offers(host.Entry))
                targetIndex = Array.FindIndex(TuningTarget.All, target => target.Offers(host.Entry));
            selectedEntry = host.Entry;
            combatSector = host.combatSector;
            combatLocale = host.combatLocale;
            playerInvulnerable = host.playerInvulnerable;
            // Not ready, not just replacing: a Replay-to-Replay switch refuses while a compose is in flight.
            using (new EditorGUI.DisabledScope(!host.IsReady))
            {
                // The popup lists these names only on the press that opens it.
                var opening = Event.current.type is EventType.MouseDown or EventType.KeyDown;
                var names = TuningTarget.All.Select((target, index) => target.Name +
                    ((opening || index == targetIndex) && ProfilesOf(target).Any(FeelSnapshot.instance.HasUnsavedEdits)
                        ? " · unsaved" : "")).ToArray();
                var picked = EditorGUILayout.Popup("Target", targetIndex, names);
                if (picked != targetIndex)
                {
                    targetIndex = picked;
                    var next = Target.EntryAfterSwitch(host.Entry);
                    if (next != host.Entry) host.Select(next);
                    return;
                }
                var chosen = DrawSections(host.Entry, host.gameHostPrefab.sessionProfile.run);
                if (host.combatSector != combatSector) host.CombatAsteroidLayoutSeed = null;
                host.combatSector = combatSector;
                host.combatLocale = combatLocale;
                host.playerInvulnerable = playerInvulnerable;
                if (chosen != host.Entry)
                {
                    host.Select(chosen);
                    return;
                }
            }
            if (Event.current.type == EventType.Repaint)
            {
                drewReadyPlaytest = host.IsReady && PreviewHost.IsPlaytest(host.Entry);
                drawnEditCount = EditCount();
            }
            if (!host.IsReady)
            {
                EditorGUILayout.LabelField(host.IsReplacing ? "Replacing the preview…" : "Loading the preview…");
                return;
            }
            if (PreviewHost.IsPlaytest(host.Entry))
            {
                if (GUILayout.Button("Restart Playtest"))
                {
                    host.RestartPlaytest();
                    return;
                }
                if (host.Entry == PreviewEntry.CrowdedJumpGate)
                    EditorGUILayout.HelpBox("Press F inside the jump gate. Continue completes arrival. " +
                        "Feel changes apply to the next jump; Restart Playtest tries again.", MessageType.None);
            }
            else
                DrawTransport(host);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            Target.DrawControls(host);
            foreach (var profile in ProfilesOf(Target)) DrawKnobs(profile);
            EditorGUILayout.EndScrollView();
        }

        private ScriptableObject[] ProfilesOf(TuningTarget target)
        {
            if (!profiles.TryGetValue(target, out var found))
                profiles.Add(target, found = target.Profiles(host.gameHostPrefab).ToArray());
            return found;
        }

        private void DrawEntry()
        {
            EditorGUILayout.HelpBox("Pick what you're tuning, then how to preview it. Replay shows a moment with " +
                                    "timeline controls; Playtest starts the real game with separate preview run records.",
                MessageType.None);
            targetIndex = EditorGUILayout.Popup("Target", targetIndex, TuningTarget.All.Select(target => target.Name).ToArray());
            var run = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath).sessionProfile.run;
            selectedEntry = DrawSections(Target.EntryAfterSwitch(selectedEntry), run);
            if (GUILayout.Button("Enter preview"))
                PreviewHostBootstrap.EnterPlayMode(selectedEntry, combatSector, combatLocale, playerInvulnerable);
        }

        private PreviewEntry DrawSections(PreviewEntry current, SectorRun run)
        {
            var chosen = current;
            foreach (var playtest in new[] { false, true })
            {
                var entries = Target.Entries.Where(entry => PreviewHost.IsPlaytest(entry) == playtest).ToArray();
                if (entries.Length == 0) continue;
                EditorGUILayout.LabelField(playtest ? "Playtest" : "Replay", EditorStyles.boldLabel);
                foreach (var entry in entries)
                {
                    if (GUILayout.Toggle(entry == current, ObjectNames.NicifyVariableName(entry.ToString()),
                            EditorStyles.radioButton) && entry != current)
                        chosen = entry;
                    if (entry == PreviewEntry.Combat) DrawCombatPicks(run);
                }
                if (playtest) playerInvulnerable = EditorGUILayout.Toggle(PlayerInvulnerableLabel, playerInvulnerable);
            }
            return chosen;
        }

        private void DrawCombatPicks(SectorRun run)
        {
            locales ??= PreviewHostBootstrap.Locales();
            using var indent = new EditorGUI.IndentLevelScope();
            var sectors = run.Sectors.Select((sector, index) => $"{index + 1} · {sector.name}");
            combatSector = EditorGUILayout.Popup("Sector", combatSector + 1, sectors.Prepend("Whole run").ToArray()) - 1;
            var locale = EditorGUILayout.Popup("Locale", Array.IndexOf(locales, combatLocale) + 1,
                locales.Select(sky => sky.name).Prepend("As the run says").ToArray());
            combatLocale = locale == 0 ? null : locales[locale - 1];
        }

        private static void DrawTransport(PreviewHost host)
        {
            var subject = host.Subject;
            var transport = host.Transport;
            EditorGUILayout.LabelField("Subject", subject.Name);
            if (subject.Fixtures.Count > 1)
            {
                var fixture = EditorGUILayout.Popup("Fixture", subject.Fixture, subject.Fixtures.ToArray());
                if (fixture != subject.Fixture)
                {
                    subject.SelectFixture(fixture);
                    host.RestartReplay();
                }
            }

            if (subject.Scrubs)
            {
                var names = new string[subject.SpanCount];
                for (var i = 0; i < names.Length; i++) names[i] = subject.Span(i).Name;
                var span = EditorGUILayout.Popup("Phase", Mathf.Min(transport.Span, names.Length - 1), names);
                if (span != transport.Span) transport.Scrub(span, 0f);

                var length = transport.Length(subject.Span(span));
                var seconds = EditorGUILayout.Slider("Time", transport.Seconds, 0f, Mathf.Max(length, .001f));
                if (!Mathf.Approximately(seconds, transport.Seconds)) transport.Scrub(span, seconds);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button(transport.Playing ? "Pause" : "Play")) transport.Playing = !transport.Playing;
                if (GUILayout.Button("Restart")) host.RestartReplay();
                transport.Loop = GUILayout.Toggle(transport.Loop, "Loop");
            }
            // A negative time scale throws.
            transport.Speed = Mathf.Max(0f, EditorGUILayout.FloatField("Speed", transport.Speed));
            if (subject.Scrubs) transport.HoldSeconds = EditorGUILayout.FloatField("Hold seconds", transport.HoldSeconds);
        }

        private void DrawKnobs(ScriptableObject profile)
        {
            if (!knobs.TryGetValue(profile, out var serialized)) knobs.Add(profile, serialized = new SerializedObject(profile));
            var snapshot = FeelSnapshot.instance;
            var unsaved = snapshot.HasUnsavedEdits(profile);
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Feel · " + profile.name + (unsaved ? " · unsaved edits" : ""), EditorStyles.boldLabel);
            serialized.Update();
            Target.DrawFields(serialized);
            serialized.ApplyModifiedProperties();
            using (new EditorGUI.DisabledScope(!unsaved))
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Save feel profile")) snapshot.Save(profile);
                if (GUILayout.Button("Discard")) snapshot.Discard(profile);
            }
        }
    }
}
