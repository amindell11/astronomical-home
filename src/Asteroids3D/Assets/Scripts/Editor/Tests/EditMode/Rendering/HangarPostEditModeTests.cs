#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Tests.EditMode.Rendering
{
    [Category("Camera")]
    public sealed class HangarPostEditModeTests
    {
        private const string HangarCamPath = "Assets/Prefabs/Cameras/Hangar Camera.prefab";
        private const string MainCamPath = "Assets/Prefabs/Cameras/Main Camera.prefab";

        [Test]
        public void HangarCamera_DropsTheFlightBlurAndLensBend_WithoutChangingTheFlightCamera()
        {
            Assert.That(Applied<MotionBlur>(HangarCamPath, blur => blur.intensity), Is.Zero);
            Assert.That(Applied<PaniniProjection>(HangarCamPath, panini => panini.distance), Is.Zero);
            Assert.That(VolumesSeenBy(MainCamPath).Intersect(VolumesIn(HangarCamPath)), Is.Empty);
        }

        private static float Applied<T>(string cameraPath, Func<T, VolumeParameter<float>> setting) where T : VolumeComponent
        {
            foreach (var volume in VolumesSeenBy(cameraPath).OrderByDescending(volume => volume.priority))
                if (volume.sharedProfile.TryGet(out T effect) && effect.active && setting(effect).overrideState)
                    return setting(effect).value;
            throw new AssertionException($"No volume {cameraPath} sees sets {typeof(T).Name}.");
        }

        private static IEnumerable<Volume> VolumesSeenBy(string cameraPath)
        {
            var mask = Load(cameraPath).GetComponent<UniversalAdditionalCameraData>().volumeLayerMask.value;
            return VolumesIn(MainCamPath).Concat(VolumesIn(HangarCamPath))
                .Where(volume => (mask & 1 << volume.gameObject.layer) != 0);
        }

        private static Volume[] VolumesIn(string path) => Load(path).GetComponentsInChildren<Volume>(true);

        private static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);
    }
}
#endif
