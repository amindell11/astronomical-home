using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Rendering
{
    /// <summary>
    /// What every material under Visuals must satisfy, read from the saved file: loading them all would load every
    /// texture, and the hosted lane has no textures to load.
    /// </summary>
    [Category("Presentation")]
    public sealed class ShippedMaterialEditModeTests
    {
        [Test]
        public void EveryMaterial_ResolvesItsShaderAndTextures()
        {
            var broken = Directory.GetFiles("Assets/Visuals", "*.mat", SearchOption.AllDirectories)
                .SelectMany(path => References(path).Where(guid => !Resolves(guid)).Select(guid => $"{path}: {guid}"));
            Assert.That(broken, Is.Empty);
        }

        [Test]
        public void EveryMaterialShader_Compiles()
        {
            var shaders = Directory.GetFiles("Assets/Visuals", "*.mat", SearchOption.AllDirectories)
                .SelectMany(References).Distinct().Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => path.StartsWith("Assets/") && path.EndsWith(".shader")).ToArray();
            Assert.That(shaders, Is.Not.Empty);
            foreach (var path in shaders)
            {
                var material = new Material(AssetDatabase.LoadAssetAtPath<Shader>(path));
                try
                {
                    ShaderUtil.CompilePass(material, 0, true);
                    Assert.That(ShaderUtil.ShaderHasError(material.shader), Is.False, $"{path} draws magenta.");
                }
                finally
                {
                    Object.DestroyImmediate(material);
                }
            }
        }

        // Guids that start with sixteen zeros name Unity's built-in resources.
        private static IEnumerable<string> References(string materialPath) =>
            Regex.Matches(File.ReadAllText(materialPath), "guid: (?!0{16})([0-9a-f]{32})").Cast<Match>()
                .Select(match => match.Groups[1].Value).Distinct();

        private static bool Resolves(string guid)
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            return !string.IsNullOrEmpty(path) && (!path.StartsWith("Assets/") || File.Exists(path));
        }
    }
}
