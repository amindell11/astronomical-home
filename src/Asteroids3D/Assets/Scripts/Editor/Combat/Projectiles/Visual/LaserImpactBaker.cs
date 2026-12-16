using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Utils;
using static Combat.Projectiles.Visual.WeaponVfxBaking;

namespace Combat.Projectiles.Visual
{
    public static class LaserImpactBaker
    {
        private const string Root = "Assets/Visuals/Vfx/LaserImpact";

        [Serializable]
        private sealed class Settings
        {
            public string texture;
            public int columns;
            public int rows;
            public float durationSeconds;
            public float solidWidthFraction;
        }

        [MenuItem("Tools/Art/Bake laser impact")]
        private static void BakeFromFolder()
        {
            var source = EditorUtility.OpenFolderPanel("Select laser impact export", "", "");
            if (source.Length > 0) BakeFromDirectory(source);
        }

        public static void Bake() => BakeFromDirectory(RequiredExportArgument("-laserImpactExport"));

        public static void BakeFromDirectory(string source)
        {
            var settings = JsonUtility.FromJson<Settings>(File.ReadAllText(Path.Combine(source, "bake.json")));
            var texture = ImportSheet(Path.Combine(source, settings.texture), $"{Root}/Textures/LaserImpact.png",
                TextureImporterNPOTScale.ToNearest);
            var material = MaterialAt($"{Root}/Materials/LaserImpact.mat", PaintedBurstShader);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_CoreGlow", 0f);
            EditorUtility.SetDirty(material);

            var impact = SaveBurst($"{Root}/Prefabs/LaserImpact.prefab", material, settings.durationSeconds,
                1.2f / settings.solidWidthFraction, settings.columns, settings.rows, (particles, _) =>
                {
                    var color = particles.colorOverLifetime;
                    color.enabled = true;
                    color.color = new ParticleSystem.MinMaxGradient(new Gradient
                    {
                        colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                        alphaKeys = new[]
                        {
                            new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.06f / settings.durationSeconds),
                            new GradientAlphaKey(0f, 0.28f / settings.durationSeconds), new GradientAlphaKey(0f, 1f)
                        }
                    });
                });
            PrefabEdit.Apply("Assets/Prefabs/Weapons/Projectiles/Laser.prefab", laser => WireHit(laser, impact));
            AssetDatabase.SaveAssets();
        }
    }
}
