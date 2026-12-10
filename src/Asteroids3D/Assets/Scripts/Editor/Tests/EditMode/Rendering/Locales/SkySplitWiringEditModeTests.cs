using System.Linq;
using NUnit.Framework;
using Substrate;
using Substrate.Services.Locales;
using UnityEditor;
using UnityEngine.Rendering.Universal;

namespace Tests.EditMode.Rendering.Locales
{
    [Category("Sectors")]
    public sealed class SkySplitWiringEditModeTests
    {
        [TestCase("HighFidelity")]
        [TestCase("Balanced")]
        [TestCase("Performant")]
        public void QualityRenderer_DrawsSkyOnlyThroughTheSplit(string tier)
        {
            var path = $"Assets/Settings/Rendering/URP-{tier}-Renderer.asset";
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(path);
            var features = renderer.rendererFeatures.OfType<SkySplitFeature>().ToArray();
            Assert.That(features, Has.Length.EqualTo(1));
            Assert.That(features[0].isActive, Is.True);
            Assert.That(new SerializedObject(features[0]).FindProperty("compositeShader").objectReferenceValue,
                Is.EqualTo(AssetDatabase.LoadMainAssetAtPath("Assets/Visuals/Locales/Sky/SkySplitComposite.shader")));
            Assert.That(renderer.transparentLayerMask.value, Is.EqualTo(~(1 << LayerIds.Sky)));
        }
    }
}
