using System;
using System.Collections.Generic;
using Ships.Audio;
using Ships.Keystones.Kits;
using UnityEditor;
using UnityEngine;
using static UI.Audio.UIAudioWirer;

namespace Ships.Editor.Audio
{
    public static class ShipAudioWirer
    {
        private const string ShipBaseRigPrefabPath = "Assets/Visuals/Ships/_Shared/ShipBaseRig.prefab";
        private const string BulwarkDashPrefabPath = "Assets/Prefabs/Keystones/Bulwark_Dash.prefab";

        [MenuItem("Tools/Audio/Wire ship collision and ram audio")]
        public static void WireAll()
        {
            var guids = LoadFmodGuids();
            WireShipBaseRig(guids);
            WireBulwarkDash(guids);
            AssetDatabase.SaveAssets();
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
    }
}
