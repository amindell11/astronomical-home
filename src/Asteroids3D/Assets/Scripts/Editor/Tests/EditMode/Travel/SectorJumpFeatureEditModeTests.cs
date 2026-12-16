using System.Linq;
using NUnit.Framework;
using UnityEditor;

namespace Tests.EditMode.Travel
{
    [Category("Sectors")]
    public sealed class SectorJumpFeatureEditModeTests
    {
        [TestCase("Assets/Settings/Rendering/URP-Balanced-Renderer.asset")]
        [TestCase("Assets/Settings/Rendering/URP-HighFidelity-Renderer.asset")]
        [TestCase("Assets/Settings/Rendering/URP-Performant-Renderer.asset")]
        public void QualityRenderer_ListsTheJumpFeatureBeforeTheCanopyFeature(string path)
        {
            var list = new SerializedObject(AssetDatabase.LoadMainAssetAtPath(path)).FindProperty("m_RendererFeatures");
            var features = Enumerable.Range(0, list.arraySize)
                .Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue)
                .Select(feature => feature ? feature.GetType().Name : "missing")
                .ToList();
            var listed = $"{path}: {string.Join(", ", features)}";
            var jump = features.IndexOf("SectorJumpFeature");
            Assert.That(jump, Is.Not.Negative, listed);
            Assert.That(features.IndexOf("CanopyProjectionFeature"), Is.GreaterThan(jump), listed);
        }
    }
}
