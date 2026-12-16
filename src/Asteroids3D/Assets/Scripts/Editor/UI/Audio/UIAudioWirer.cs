using System;
using System.Collections.Generic;
using System.IO;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;
using Utils;

namespace UI.Audio
{
    public static class UIAudioWirer
    {
        private const string GameHostPrefabPath = "Assets/Prefabs/Game/GameHost.prefab";
        private const string OverlayPrefabPath = "Assets/Prefabs/UI/UIOverlay.prefab";

        [MenuItem("Tools/Audio/Wire UI audio prefabs")]
        public static void WireAll()
        {
            var guids = LoadFmodGuids();
            HangarConsoleBuilder.WireAudio();
            WireGameHost(guids);
            WireOverlay(guids);
            AssetDatabase.SaveAssets();
        }

        private static void WireGameHost(Dictionary<string, Guid> guids) => PrefabEdit.Apply(GameHostPrefabPath, root =>
            Wire(root.GetComponent<UIScreenAudio>(), guids,
                ("confirmEvent", "event:/UI/Confirm"),
                ("backEvent", "event:/UI/Back"),
                ("pauseOpenEvent", "event:/UI/PauseOpen"),
                ("pauseCloseEvent", "event:/UI/PauseClose"),
                ("toggleEvent", "event:/UI/Toggle"),
                ("crtWindowOpenEvent", "event:/HUD/CRT/WindowOpen"),
                ("crtWindowCloseEvent", "event:/HUD/CRT/WindowClose"),
                ("crtConfirmEvent", "event:/HUD/CRT/Confirm"),
                ("crtBackEvent", "event:/HUD/CRT/Back")));

        private static void WireOverlay(Dictionary<string, Guid> guids) => PrefabEdit.Apply(OverlayPrefabPath, root =>
            Wire(root.transform.Find("UIAudio").GetComponent<UIHudFeedbackAudio>(), guids,
                ("weaponReadyEvent", "event:/HUD/WeaponReady"),
                ("commMessageEvent", "event:/HUD/CommMessage"),
                ("shipUnlockedEvent", "event:/HUD/ShipUnlocked"),
                ("objectiveBannerEvent", "event:/HUD/ObjectiveBanner"),
                ("huntAlarmEvent", "event:/HUD/HuntAlarm")));

        private static void Wire(Component audio, Dictionary<string, Guid> guids, params (string property, string path)[] events)
        {
            using var data = new SerializedObject(audio);
            foreach (var (property, path) in events) AssignEvent(data.FindProperty(property), path, guids);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        internal static Dictionary<string, Guid> LoadFmodGuids()
        {
            var path = Path.GetFullPath(Path.Combine(Application.dataPath, "../../../audio/fmod/Build/GUIDs.txt"));
            var map = new Dictionary<string, Guid>(StringComparer.Ordinal);
            foreach (var raw in File.ReadLines(path))
            {
                var line = raw.Trim();
                var split = line.IndexOf(' ');
                if (split <= 0) continue;
                var guidText = line.Substring(0, split).Trim('{', '}');
                var eventPath = line.Substring(split + 1).Trim();
                if (Guid.TryParse(guidText, out var guid)) map[eventPath] = guid;
            }
            return map;
        }

        internal static void AssignEvent(SerializedProperty property, string eventPath, Dictionary<string, Guid> guids)
        {
            if (property == null)
                throw new InvalidOperationException($"Missing serialized property for '{eventPath}'.");
            if (!guids.TryGetValue(eventPath, out var guid))
                throw new InvalidOperationException($"GUIDs.txt has no entry for '{eventPath}'.");
            var bytes = guid.ToByteArray();
            var guidProp = property.FindPropertyRelative("Guid");
            guidProp.FindPropertyRelative("Data1").intValue = BitConverter.ToInt32(bytes, 0);
            guidProp.FindPropertyRelative("Data2").intValue = BitConverter.ToInt32(bytes, 4);
            guidProp.FindPropertyRelative("Data3").intValue = BitConverter.ToInt32(bytes, 8);
            guidProp.FindPropertyRelative("Data4").intValue = BitConverter.ToInt32(bytes, 12);
            property.FindPropertyRelative("Path").stringValue = eventPath;
        }
    }
}
