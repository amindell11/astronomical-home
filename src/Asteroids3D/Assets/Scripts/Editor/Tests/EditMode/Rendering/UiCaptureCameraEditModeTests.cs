using System.Linq;
using NUnit.Framework;
using UI.Hangar.Displays;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Tests.EditMode.Rendering
{
    [Category("Camera")]
    public sealed class UiCaptureCameraEditModeTests
    {
        private const string RendererPath = "Assets/Settings/Rendering/UiCaptureRenderer.asset";

        [Test]
        public void EveryQualityTier_UsesTheFeaturelessRendererForInkAndDisplayCameras()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            Assert.That(renderer, Is.Not.Null);
            Assert.That(renderer.rendererFeatures, Is.Empty);
            var ink = AssetDatabase.LoadAssetAtPath<Camera>("Assets/Prefabs/Cameras/UI Cam.prefab");
            var console = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HangarConsole.prefab");
            var displays = console.GetComponentsInChildren<HangarDisplay>(true);
            Assert.That(displays, Has.Length.EqualTo(2));
            foreach (var camera in displays.Select(display => display.DisplayCamera).Append(ink))
            {
                var data = camera.GetComponent<UniversalAdditionalCameraData>();
                Assert.That(data, Is.Not.Null, camera.name);
                Assert.That(data.renderShadows, Is.False, camera.name);
                Assert.That(data.requiresDepthOption, Is.EqualTo(CameraOverrideOption.Off), camera.name);
                Assert.That(data.requiresColorOption, Is.EqualTo(CameraOverrideOption.Off), camera.name);
                Assert.That(data.renderPostProcessing, Is.False, camera.name);
                var index = new SerializedObject(data).FindProperty("m_RendererIndex").intValue;
                for (var tier = 0; tier < QualitySettings.names.Length; tier++)
                {
                    var pipeline = QualitySettings.GetRenderPipelineAssetAt(tier);
                    var renderers = new SerializedObject(pipeline).FindProperty("m_RendererDataList");
                    Assert.That(index, Is.InRange(0, renderers.arraySize - 1));
                    Assert.That(renderers.GetArrayElementAtIndex(index).objectReferenceValue, Is.EqualTo(renderer),
                        $"{QualitySettings.names[tier]}: {camera.name}");
                }
            }
        }
    }
}
