using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Utils;
using static Combat.Projectiles.Visual.WeaponVfxBaking;

namespace Combat.Projectiles.Visual
{
    public static class TurboRipperBaker
    {
        private const string Vfx = "Assets/Visuals/Vfx";
        private const string Projectiles = "Assets/Prefabs/Weapons/Projectiles";

        [Serializable] private sealed class Export { public Impact turbo; public Impact ripper; public Slug slug; }
        [Serializable] private sealed class Impact
        {
            public string texture;
            public int columns;
            public int rows;
            public float durationSeconds;
            public float solidWidthFraction;
            public float worldLength;
            public bool fadeInTexture;
        }
        [Serializable] private sealed class Slug
        {
            public string texture;
            public int frames;
            public float solidLengthFraction;
            public float worldLength;
        }

        public static void Bake() => BakeFromDirectory(RequiredExportArgument("-turboRipperExport"));

        public static void BakeFromDirectory(string source)
        {
            var export = JsonUtility.FromJson<Export>(File.ReadAllText(Path.Combine(source, "bake.json")));
            var turboImpact = BakeImpact(source, "TurboLaserImpact", export.turbo);
            PrefabEdit.Apply($"{Projectiles}/TurboLaser.prefab", shot => WireHit(shot, turboImpact));
            var ripperImpact = BakeImpact(source, "RipperImpact", export.ripper);
            PrefabEdit.Apply($"{Projectiles}/RipperSlug.prefab", shot => WireHit(shot, ripperImpact));
            BakeSlug(source, export.slug);
            AssetDatabase.SaveAssets();
        }

        private static GameObject BakeImpact(string source, string name, Impact settings)
        {
            var material = MaterialAt($"{Vfx}/{name}/Materials/{name}.mat", PaintedBurstShader);
            material.SetTexture("_BaseMap", Import(source, name, settings.texture));
            material.SetFloat("_CoreGlow", 0f);
            EditorUtility.SetDirty(material);
            Directory.CreateDirectory($"{Vfx}/{name}/Prefabs");
            var template = AssetDatabase.LoadAssetAtPath<GameObject>($"{Vfx}/LaserImpact/Prefabs/LaserImpact.prefab");
            var root = (GameObject)PrefabUtility.InstantiatePrefab(template);
            try
            {
                root.name = name;
                var particles = root.GetComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main;
                main.startLifetime = settings.durationSeconds;
                main.startSize = settings.worldLength / settings.solidWidthFraction;
                var color = particles.colorOverLifetime;
                color.enabled = !settings.fadeInTexture;
                var sheet = particles.textureSheetAnimation;
                sheet.numTilesX = settings.columns;
                sheet.numTilesY = settings.rows;
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                PrefabUtility.RecordPrefabInstancePropertyModifications(particles);
                PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                return PrefabUtility.SaveAsPrefabAsset(root, $"{Vfx}/{name}/Prefabs/{name}.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void BakeSlug(string source, Slug settings)
        {
            var texture = Import(source, "RipperSlug", settings.texture);
            var material = MaterialAt($"{Vfx}/RipperSlug/Materials/RipperSlug.mat", FlipbookShader);
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_GlowMap", Texture2D.blackTexture);
            material.SetColor("_BaseColor", new Color(1.5f, 1.15f, 0.45f, 1f));
            material.SetFloat("_Frames", settings.frames);
            material.SetFloat("_Fps", 0f);
            material.SetFloat("_Crossfade", 0f);
            EditorUtility.SetDirty(material);
            PrefabEdit.Apply($"{Projectiles}/RipperSlug.prefab", root =>
            {
                var slug = root.transform.Find("Slug");
                var rootScale = root.transform.localScale;
                var height = settings.worldLength / settings.solidLengthFraction;
                slug.localScale = new Vector3(height * texture.width / settings.frames / texture.height / rootScale.x,
                    height / rootScale.y, 1f / rootScale.z);
                DressMesh(slug.GetComponent<MeshRenderer>(), material);
            });
        }

        private static Texture2D Import(string source, string name, string file) =>
            ImportSheet(Path.Combine(source, file), $"{Vfx}/{name}/Textures/{file}");
    }
}
