using System;
using System.Linq;
using NUnit.Framework;
using Substrate;
using Substrate.Services.Locales;
using UI.Hangar.Displays;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace Tests.EditMode.Rendering
{
    /// <summary>
    /// Every camera reaches its own renderer on every quality setting. A camera names a slot in the pipeline asset, and
    /// each quality setting has its own pipeline asset, so one can break while the others still look right.
    /// </summary>
    [Category("Camera")]
    public sealed class QualityTierWiringEditModeTests
    {
        private const string CameraFolder = "Assets/Prefabs/Cameras/";
        private const string RenderingFolder = "Assets/Settings/Rendering/";
        private const string SkyCompositeShader = "Assets/Visuals/Locales/Sky/SkySplitComposite.shader";

        private static string[] Tiers() => QualitySettings.names;

        [TestCaseSource(nameof(Tiers))]
        public void FlightAndHangarCameras_DrawTheSkyOnceThroughTheSplit(string tier)
        {
            foreach (var name in new[] { "Main Camera", "Hangar Camera" })
            {
                var renderer = (UniversalRendererData)RendererOf(LoadCamera(name), tier);
                var split = renderer.rendererFeatures.OfType<SkySplitFeature>().ToArray();
                Assert.That(split, Has.Length.EqualTo(1), $"{name}: no sky at all, or a doubled one");
                Assert.IsTrue(split[0].isActive, name);
                Assert.That(renderer.transparentLayerMask.value & (1 << LayerIds.Sky), Is.Zero,
                    $"{name}: the sky also draws in the ordinary transparent pass");
                Assert.That(AssetDatabase.GetDependencies(AssetDatabase.GetAssetPath(renderer), false),
                    Does.Contain(SkyCompositeShader));
            }
        }

        [TestCaseSource(nameof(Tiers))]
        public void MinimapCamera_DrawsThroughTheMinimapRenderer(string tier) =>
            Assert.That(RendererOf(LoadCamera("Minimap Cam"), tier), Is.SameAs(LoadRenderer("MinimapRenderer")));

        [TestCaseSource(nameof(Tiers))]
        public void HudAndHangarDisplayCameras_DrawWithoutWorldEffects(string tier)
        {
            var featureless = LoadRenderer("UiCaptureRenderer");
            Assert.That(featureless.rendererFeatures, Is.Empty);
            var displays = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/UI/HangarConsole.prefab")
                .GetComponentsInChildren<HangarDisplay>(true);
            Assert.That(displays, Is.Not.Empty);
            foreach (var camera in displays.Select(display => display.DisplayCamera).Append(LoadCamera("UI Cam")))
            {
                Assert.That(RendererOf(camera, tier), Is.SameAs(featureless), camera.name);
                var data = camera.GetComponent<UniversalAdditionalCameraData>();
                Assert.IsFalse(data.renderShadows, camera.name);
                Assert.IsFalse(data.renderPostProcessing, camera.name);
                Assert.That(data.requiresDepthOption, Is.EqualTo(CameraOverrideOption.Off), camera.name);
                Assert.That(data.requiresColorOption, Is.EqualTo(CameraOverrideOption.Off), camera.name);
            }
        }

        private static Camera LoadCamera(string name) =>
            AssetDatabase.LoadAssetAtPath<Camera>($"{CameraFolder}{name}.prefab");

        private static ScriptableRendererData LoadRenderer(string name) =>
            AssetDatabase.LoadAssetAtPath<ScriptableRendererData>($"{RenderingFolder}{name}.asset");

        private static ScriptableRendererData RendererOf(Camera camera, string tier)
        {
            var index = Array.IndexOf(QualitySettings.names, tier);
            var pipeline = (UniversalRenderPipelineAsset)QualitySettings.GetRenderPipelineAssetAt(index);
            // URP keeps a camera's renderer slot private.
            var slot = new SerializedObject(camera.GetComponent<UniversalAdditionalCameraData>())
                .FindProperty("m_RendererIndex").intValue;
            Assert.That(slot, Is.InRange(0, pipeline.rendererDataList.Length - 1), $"{camera.name}: no such slot in {pipeline.name}");
            return pipeline.rendererDataList[slot];
        }
    }
}
