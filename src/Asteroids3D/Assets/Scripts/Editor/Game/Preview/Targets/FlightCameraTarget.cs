using System;
using System.Collections.Generic;
using System.Linq;
using Cameras;
using Cameras.Shake;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Targets
{
    internal sealed class FlightCameraTarget : TuningTarget
    {
        public override string Name => "Flight camera";
        public override IReadOnlyList<PreviewEntry> Entries { get; } = new[] { PreviewEntry.Combat };

        public override IEnumerable<ScriptableObject> Profiles(GameHost game) =>
            AssetDatabase.FindAssets("t:CameraShakeProfile").Select(AssetDatabase.GUIDToAssetPath)
                .OrderBy(path => path, StringComparer.Ordinal)
                .Select(path => (ScriptableObject)AssetDatabase.LoadAssetAtPath<CameraShakeProfile>(path))
                .Prepend(Linked<FlightCameraProfile>(game.observerCamPrefab, "feel"));
    }
}
