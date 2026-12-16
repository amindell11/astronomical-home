using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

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
            new AsteroidsTarget(), new HuntTarget(),
            new EliteTarget("Sector 1 elite", PreviewEntry.Sector1Elite, "EliteSector1"),
            new EliteTarget("Sector 2 elite", PreviewEntry.Sector2Elite, "EliteSector2"),
            new EliteTarget("Boss", PreviewEntry.Boss, "BossSector"),
            new CompanionTarget(), new TacticsTarget(), new EnemyAiTarget(), new HangarHologramTarget(),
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

        // Read through serialization, so no game type grows a member for the preview.
        protected static T Linked<T>(Object owner, string field) where T : Object
        {
            using var serialized = new SerializedObject(owner);
            return (T)serialized.FindProperty(field).objectReferenceValue;
        }

        protected static T SharedByShips<TOwner, T>(GameHost game, string field) where TOwner : Component where T : Object
        {
            var linked = game.hangarOffer.ships.Select(ship => Linked<T>(ship.GetComponentInChildren<TOwner>(true), field))
                .Distinct().ToArray();
            if (linked.Length != 1 || !linked[0])
                throw new InvalidOperationException($"Every hangar ship's {typeof(TOwner).Name} must reference one {typeof(T).Name}.");
            return linked[0];
        }

        protected static T AiSettings<T>(string name) where T : Object
        {
            var path = $"Assets/Settings/AI/{name}.asset";
            var settings = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!settings) throw new InvalidOperationException($"The AI settings '{path}' are missing.");
            return settings;
        }
    }
}
