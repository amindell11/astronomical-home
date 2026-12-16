using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Combat.Weapons;
using Newtonsoft.Json.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Utils;
using Object = UnityEngine.Object;

namespace Combat.Projectiles.Visual
{
    /// <summary>
    /// The steps the weapon VFX bakers share. An art export is a folder of sprite sheets plus a JSON file of
    /// sizes and timings; a baker turns it into textures, materials and burst prefabs, then points the weapon
    /// prefabs at them.
    /// </summary>
    internal static class WeaponVfxBaking
    {
        public const string PaintedBurstShader = "Assets/Visuals/Vfx/WeaponExplosions/Materials/PaintedBurst.shader";
        public const string FlipbookShader = "Assets/Visuals/Vfx/LaserBolt/Shaders/CrackleFlipbook.shader";
        private const string DrawnPaintShader = "Assets/Visuals/Shaders/DrawnPaint.shader";

        // Below every ship-ink queue, so a shot outline stays under the hull.
        private const int ShotRenderQueue = 2992;

        private static readonly List<ParticleSystemVertexStream> VertexStreams = new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend
        };

        /// <summary>A muzzle or impact section of a shot export's values.json.</summary>
        [Serializable] public sealed class Burst
        {
            public string texture;
            public int columns;
            public int rows;
            public float durationSeconds;
            public float alpha;
            public float worldSize;
            public float pivotY;
        }

        public static string ExportArgument(string flag)
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, flag);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }

        public static string RequiredExportArgument(string flag) => ExportArgument(flag)
            ?? throw new ArgumentException($"Pass {flag} with the directory returned by bake.cjs.");

        public static string RepoPath(string relative) =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../../..", relative));

        public static Texture2D ImportSheet(string source, string path,
            TextureImporterNPOTScale npotScale = TextureImporterNPOTScale.None)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.Copy(source, path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = npotScale;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        public static Material MaterialAt(string path, string shaderPath)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (!shader) throw new InvalidOperationException($"Missing shader {shaderPath}.");
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
                material.shader = shader;
            return material;
        }

        public static Material ShotBurstMaterial(string path, Texture2D texture, float coreGlow)
        {
            var material = MaterialAt(path, PaintedBurstShader);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_CoreGlow", coreGlow);
            material.renderQueue = ShotRenderQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        public static Material ShotFlipbookMaterial(string path, Texture2D texture, int frames, float fps, float alpha)
        {
            var material = MaterialAt(path, FlipbookShader);
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_GlowMap", Texture2D.blackTexture);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, alpha));
            material.SetFloat("_Frames", frames);
            material.SetFloat("_Fps", fps);
            material.SetFloat("_Crossfade", 0f);
            material.SetFloat("_Ease", 0f);
            material.renderQueue = ShotRenderQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        /// <summary>Imports a painted shot model and its maps, and bakes the material its art export describes.</summary>
        public static Material BakePaintedModel(string modelPath, string parametersPath)
        {
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            var model = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importCameras = false;
            model.importLights = false;
            model.importAnimation = false;
            model.SaveAndReimport();

            var parameters = JObject.Parse(File.ReadAllText(RepoPath(parametersPath)));
            var folder = modelPath.Substring(0, modelPath.LastIndexOf('/') + 1);
            var maps = ((JObject)parameters["textures"]).Properties().ToDictionary(map => map.Name,
                map => ImportPaint(folder + (string)map.Value["file"], (bool)map.Value["sRGB"]));
            var material = MaterialAt(Path.ChangeExtension(modelPath, ".mat"), DrawnPaintShader);
            foreach (var (property, texture) in maps) material.SetTexture(property, texture);
            foreach (var (property, value) in (JObject)parameters["floats"]) material.SetFloat(property, (float)value);
            foreach (var (property, rgba) in (JObject)parameters["colorsLinear"])
            {
                var linear = new Color((float)rgba[0], (float)rgba[1], (float)rgba[2], (float)rgba[3]);
                // Emission is an HDR property, which takes linear values; the rest are authored in sRGB.
                material.SetColor(property, property == "_EmissionColor" ? linear : linear.gamma);
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportPaint(string path, bool srgb)
        {
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Saves a pooled one-particle prefab that plays a sheet once. <paramref name="dress"/> sets what differs.</summary>
        public static GameObject SaveBurst(string path, Material material, float seconds, float size, int columns, int rows,
            Action<ParticleSystem, ParticleSystemRenderer> dress)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var root = new GameObject(Path.GetFileNameWithoutExtension(path));
            try
            {
                var particles = root.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main;
                main.duration = 0.01f;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = seconds;
                main.startSpeed = 0f;
                main.startSize = size;
                main.maxParticles = 1;
                main.simulationSpace = ParticleSystemSimulationSpace.Local;
                main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
                var emission = particles.emission;
                emission.rateOverTime = 0f;
                emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 1) });
                var shape = particles.shape;
                shape.enabled = false;
                var sheet = particles.textureSheetAnimation;
                sheet.enabled = true;
                sheet.numTilesX = columns;
                sheet.numTilesY = rows;
                sheet.animation = ParticleSystemAnimationType.WholeSheet;
                sheet.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
                dress(particles, DressParticles(particles, material));
                root.AddComponent<PooledVFX>();
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally { Object.DestroyImmediate(root); }
        }

        public static GameObject SaveShotBurst(string path, Material material, Burst burst) =>
            SaveBurst(path, material, burst.durationSeconds, burst.worldSize, burst.columns, burst.rows,
                (particles, renderer) =>
                {
                    particles.gameObject.layer = LayerMask.NameToLayer("Projectile");
                    var main = particles.main;
                    main.startColor = new Color(1f, 1f, 1f, burst.alpha);
                    renderer.pivot = new Vector3(0f, 0.5f - burst.pivotY, 0f);
                });

        public static ParticleSystemRenderer DressParticles(ParticleSystem particles, Material material)
        {
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.maxParticleSize = 1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.SetActiveVertexStreams(VertexStreams);
            return renderer;
        }

        public static void DressMesh(Renderer renderer, Material material)
        {
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        /// <summary>Starts a shot's Visual child again, its scale cancelling the root's so children are sized in world units.</summary>
        public static Transform ResetVisual(GameObject shot, float worldDepth)
        {
            Object.DestroyImmediate(shot.transform.Find("Visual").gameObject);
            var visual = new GameObject("Visual") { layer = shot.layer }.transform;
            visual.SetParent(shot.transform, false);
            var scale = shot.transform.localScale;
            visual.localPosition = new Vector3(0f, 0f, worldDepth / scale.z);
            visual.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
            return visual;
        }

        public static MeshRenderer AddQuad(Transform visual, string name, Material material, float size, Vector3 position)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(quad.GetComponent<Collider>());
            quad.name = name;
            quad.layer = visual.gameObject.layer;
            quad.transform.SetParent(visual, false);
            quad.transform.localScale = new Vector3(size, size, 1f);
            quad.transform.localPosition = position;
            var renderer = quad.GetComponent<MeshRenderer>();
            DressMesh(renderer, material);
            return renderer;
        }

        public static void WireMuzzle(GameObject weapon, GameObject muzzle)
        {
            using var vfx = new SerializedObject(weapon.GetComponent<WeaponMuzzleVfx>());
            vfx.FindProperty("muzzleEffect").objectReferenceValue = muzzle.GetComponent<PooledVFX>();
            vfx.FindProperty("scale").floatValue = 1f;
            vfx.FindProperty("depth").floatValue = ShotDepth.BelowPlane;
            vfx.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void WireHit(GameObject shot, GameObject effect)
        {
            using var hit = new SerializedObject(shot.GetComponent<ProjectileHitVfx>());
            hit.FindProperty("hitEffect").objectReferenceValue = effect;
            hit.FindProperty("alignWithProjectile").boolValue = true;
            hit.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
