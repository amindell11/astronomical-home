using System;
using System.Collections.Generic;
using System.IO;
using Combat.Projectiles.Audio;
using Ships.Audio;
using Ships.Keystones.Kits;
using UnityEditor;
using UnityEngine;

namespace Ships.Editor.Audio
{
    public static class ShipAudioWirer
    {
        private const string IonMinePrefabPath = "Assets/Prefabs/Weapons/Projectiles/IonMine.prefab";
        private const string ShipBaseRigPrefabPath = "Assets/Visuals/Ships/_Shared/ShipBaseRig.prefab";
        private const string BulwarkDashPrefabPath = "Assets/Prefabs/Keystones/Bulwark_Dash.prefab";

        [MenuItem("Tools/Audio/Wire SFX Suite ship & ion mine prefabs")]
        public static void WireAll()
        {
            var guids = LoadFmodGuids();
            WireIonMine(guids);
            WireShipBaseRig(guids);
            WireBulwarkDash(guids);
            AssetDatabase.SaveAssets();
        }

        private static void WireIonMine(Dictionary<string, Guid> guids)
        {
            var root = PrefabUtility.LoadPrefabContents(IonMinePrefabPath);
            try
            {
                var audio = root.GetComponent<GrenadeDetonationAudio>();
                if (!audio) audio = root.AddComponent<GrenadeDetonationAudio>();
                var data = new SerializedObject(audio);
                AssignEvent(data.FindProperty("detonateEvent"), "event:/Weapons/IonMine/Detonate", guids);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, IonMinePrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireShipBaseRig(Dictionary<string, Guid> guids)
        {
            var root = PrefabUtility.LoadPrefabContents(ShipBaseRigPrefabPath);
            try
            {
                var collision = root.GetComponent<ShipCollisionAudio>();
                if (!collision) collision = root.AddComponent<ShipCollisionAudio>();
                var colData = new SerializedObject(collision);
                AssignEvent(colData.FindProperty("collisionEvent"), "event:/Ships/Collision", guids);
                colData.ApplyModifiedPropertiesWithoutUndo();

                var thrusterNode = root.transform.Find("Thruster");
                if (!thrusterNode)
                    throw new InvalidOperationException($"{ShipBaseRigPrefabPath} has no Thruster child.");
                var thrusterAudio = thrusterNode.GetComponent<ThrusterAudio>();
                if (!thrusterAudio) thrusterAudio = thrusterNode.gameObject.AddComponent<ThrusterAudio>();
                var thrData = new SerializedObject(thrusterAudio);
                AssignEvent(thrData.FindProperty("thrusterEvent"), "event:/Ships/Thruster", guids);
                thrData.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(root, ShipBaseRigPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void WireBulwarkDash(Dictionary<string, Guid> guids)
        {
            var root = PrefabUtility.LoadPrefabContents(BulwarkDashPrefabPath);
            try
            {
                var ram = root.GetComponent<RamDash>();
                if (!ram)
                    throw new InvalidOperationException($"{BulwarkDashPrefabPath} has no RamDash component.");
                var impactAudio = root.GetComponent<RamImpactAudio>();
                if (!impactAudio) impactAudio = root.AddComponent<RamImpactAudio>();
                var data = new SerializedObject(impactAudio);
                data.FindProperty("ram").objectReferenceValue = ram;
                AssignEvent(data.FindProperty("ramHitEvent"), "event:/Ships/RamHit", guids);
                data.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, BulwarkDashPrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static Dictionary<string, Guid> LoadFmodGuids()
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

        private static void AssignEvent(SerializedProperty property, string eventPath, Dictionary<string, Guid> guids)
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
            var pathProp = property.FindPropertyRelative("Path");
            if (pathProp != null) pathProp.stringValue = eventPath;
        }
    }
}
