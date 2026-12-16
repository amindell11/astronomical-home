using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Utils;
using static Combat.Projectiles.Visual.WeaponVfxBaking;

namespace Combat.Projectiles.Visual
{
    public static class WeaponExplosionBaker
    {
        private const string Root = "Assets/Visuals/Vfx/WeaponExplosions";

        [Serializable]
        private sealed class Settings
        {
            public float missileTailSeconds;
            public float mineIgnitionSeconds;
            public float missileAtlasScale;
            public float mineIgnitionAtlasScale;
        }

        [MenuItem("Tools/Art/Bake weapon explosions")]
        private static void BakeFromFolder()
        {
            var source = EditorUtility.OpenFolderPanel("Select weapon explosion export", "", "");
            if (source.Length > 0) BakeFromDirectory(source);
        }

        public static void Bake() => BakeFromDirectory(RequiredExportArgument("-weaponExplosionExport"));

        private static void BakeFromDirectory(string source)
        {
            var settings = JsonUtility.FromJson<Settings>(File.ReadAllText(Path.Combine(source, "settings.json")));
            var missileMaterial = BakeMaterial(source, "Missile", PaintedBurstShader);
            var ignitionMaterial = BakeMaterial(source, "MineIgnition", PaintedBurstShader);
            var discMaterial = BakeMaterial(source, "MineDisc", $"{Root}/Materials/SeismicDisc.shader");
            var missileBurst = SaveExplosion("MissileExplosion", missileMaterial, settings.missileTailSeconds,
                6f * settings.missileAtlasScale, 8);
            var mineBurst = SaveExplosion("MineIgnition", ignitionMaterial, settings.mineIgnitionSeconds,
                5f * settings.mineIgnitionAtlasScale, 4);

            PrefabEdit.Apply("Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab", root =>
            {
                using var visual = new SerializedObject(root.GetComponent<MissileVisual>());
                visual.FindProperty("explosionPrefab").objectReferenceValue = missileBurst;
                visual.ApplyModifiedPropertiesWithoutUndo();
            });
            PrefabEdit.Apply("Assets/Prefabs/Weapons/Projectiles/ConcussionWave.prefab", root =>
            {
                var disc = root.transform.Find("SeismicDisc");
                disc.localScale = Vector3.one * (2f / 0.9f);
                var renderer = disc.GetComponent<MeshRenderer>();
                DressMesh(renderer, discMaterial);
                using var visual = new SerializedObject(root.GetComponent<ConcussionWaveVisual>());
                visual.FindProperty("burstPrefab").objectReferenceValue = mineBurst;
                visual.FindProperty("disc").objectReferenceValue = renderer;
                visual.ApplyModifiedPropertiesWithoutUndo();
                root.GetComponent<LineRenderer>().widthMultiplier = 0.06f;
            });
            AssetDatabase.SaveAssets();
            Debug.Log("Weapon explosion assets baked.");
        }

        private static Material BakeMaterial(string source, string name, string shaderPath)
        {
            var texture = ImportSheet(Path.Combine(source, $"{name}.png"), $"{Root}/Textures/{name}.png",
                TextureImporterNPOTScale.ToNearest);
            var material = MaterialAt($"{Root}/Materials/{name}.mat", shaderPath);
            material.SetTexture("_BaseMap", texture);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static PooledVFX SaveExplosion(string name, Material material, float seconds, float size, int rows) =>
            SaveBurst($"{Root}/Prefabs/{name}.prefab", material, seconds, size, 4, rows, (particles, renderer) =>
            {
                var main = particles.main;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                renderer.alignment = ParticleSystemRenderSpace.View;
            }).GetComponent<PooledVFX>();
    }
}
