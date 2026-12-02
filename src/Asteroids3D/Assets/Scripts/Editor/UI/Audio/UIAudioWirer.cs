using System;
using System.Collections.Generic;
using System.IO;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;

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

        private static void WireGameHost(Dictionary<string, Guid> guids)
        {
            var root = PrefabUtility.LoadPrefabContents(GameHostPrefabPath);
            try
            {
                var audio = root.GetComponent<UIScreenAudio>();
                if (!audio) audio = root.AddComponent<UIScreenAudio>();
                var data = new SerializedObject(audio);
                AssignEvent(data.FindProperty("confirmEvent"), "event:/UI/Confirm", guids);
                AssignEvent(data.FindProperty("backEvent"), "event:/UI/Back", guids);
                AssignEvent(data.FindProperty("pauseOpenEvent"), "event:/UI/PauseOpen", guids);
                AssignEvent(data.FindProperty("pauseCloseEvent"), "event:/UI/PauseClose", guids);
                AssignEvent(data.FindProperty("toggleEvent"), "event:/UI/Toggle", guids);
                AssignEvent(data.FindProperty("crtWindowOpenEvent"), "event:/HUD/CRT/WindowOpen", guids);
                AssignEvent(data.FindProperty("crtWindowCloseEvent"), "event:/HUD/CRT/WindowClose", guids);
                AssignEvent(data.FindProperty("crtConfirmEvent"), "event:/HUD/CRT/Confirm", guids);
                AssignEvent(data.FindProperty("crtBackEvent"), "event:/HUD/CRT/Back", guids);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, GameHostPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireOverlay(Dictionary<string, Guid> guids)
        {
            var root = PrefabUtility.LoadPrefabContents(OverlayPrefabPath);
            try
            {
                var holder = root.transform.Find("UIAudio");
                if (!holder)
                    throw new InvalidOperationException($"{OverlayPrefabPath} has no UIAudio child.");
                var audio = holder.GetComponent<UIHudFeedbackAudio>();
                if (!audio) audio = holder.gameObject.AddComponent<UIHudFeedbackAudio>();
                var data = new SerializedObject(audio);
                AssignEvent(data.FindProperty("weaponReadyEvent"), "event:/HUD/WeaponReady", guids);
                AssignEvent(data.FindProperty("commMessageEvent"), "event:/HUD/CommMessage", guids);
                AssignEvent(data.FindProperty("shipUnlockedEvent"), "event:/HUD/ShipUnlocked", guids);
                AssignEvent(data.FindProperty("objectiveBannerEvent"), "event:/HUD/ObjectiveBanner", guids);
                AssignEvent(data.FindProperty("huntAlarmEvent"), "event:/HUD/HuntAlarm", guids);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, OverlayPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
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
