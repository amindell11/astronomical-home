using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    /// <summary>
    /// What the preview control panel tunes: the host entries that preview it and the feel profiles it
    /// edits. The host never sees a target. Replay entries rank above Playtest ones.
    /// </summary>
    internal abstract class TuningTarget
    {
        internal static readonly TuningTarget[] All =
        {
            new SectorJumpTarget(), new RunRecapTarget(), new HudTarget(), new ShipDeathTarget(), new FlightCameraTarget(),
            new AsteroidsTarget(), new FlightAssistTarget(), new HuntTarget(),
            new EliteTarget("Sector 1 elite", PreviewEntry.Sector1Elite, "EliteSector1"),
            new EliteTarget("Sector 2 elite", PreviewEntry.Sector2Elite, "EliteSector2"),
            new EliteTarget("Boss", PreviewEntry.Boss, "BossSector"),
            new CompanionTarget(), new TacticsTarget(), new WavePlaysTarget(), new HangarHologramTarget(),
            new HangarDisplayTarget(), new HangarLightTarget(), new StationsTarget(), new DashEffectTarget(),
            new RcsJetsTarget(), new BulwarkRamTarget()
        };

        public abstract string Name { get; }
        public abstract IReadOnlyList<PreviewEntry> Entries { get; }
        public abstract IEnumerable<ScriptableObject> Profiles(GameHost game);
        public virtual void DrawControls(PreviewHost host) { }

        public virtual void DrawFields(SerializedObject profile)
        {
            var property = profile.GetIterator();
            for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = false)
                if (property.name != "m_Script") EditorGUILayout.PropertyField(property, true);
        }

        public PreviewEntry First => Entries.OrderBy(PreviewHost.IsPlaytest).First();
        public bool Offers(PreviewEntry entry) => Entries.Contains(entry);
        public PreviewEntry EntryAfterSwitch(PreviewEntry running) => Offers(running) ? running : First;

        internal static ScriptableObject[] ProfilesOfAll(GameHost game) =>
            All.SelectMany(target => target.Profiles(game)).Distinct().ToArray();
    }
}
