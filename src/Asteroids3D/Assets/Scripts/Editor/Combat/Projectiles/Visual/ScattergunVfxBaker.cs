using System;
using System.Collections.Generic;
using System.IO;
using Combat.Weapons;
using Combat.Weapons.Tells;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Utils;

namespace Combat.Projectiles.Visual
{
    public static class ScattergunVfxBaker
    {
        private const string VfxRoot = "Assets/Visuals/Vfx/Scattergun";
        private const string FlakVisualRoot = "Assets/Visuals/Gameplay/ScatterFlak";
        private const string GunPrefabPath = "Assets/Prefabs/Weapons/Scattergun.prefab";
        private const string PelletPrefabPath = "Assets/Prefabs/Weapons/Projectiles/ScatterPellet.prefab";
        private const string DrawnPaintShaderPath = "Assets/Visuals/Shaders/DrawnPaint.shader";
        private const string PaintedBurstShaderPath = "Assets/Visuals/Vfx/WeaponExplosions/Materials/PaintedBurst.shader";
        private const string CrackleShaderPath = "Assets/Visuals/Vfx/LaserBolt/Shaders/CrackleFlipbook.shader";

        // Below every ship-ink queue, so a shot outline stays under the hull.
        private const int ShotRenderQueue = 2992;

        // World depth of the chunk off the shot plane. The pellet's root scale is cancelled by the visual child.
        private const float ChunkWorldDepth = 0.85f;

        // Wake sits behind the chunk, along +Z, away from the camera.
        private const float StreakDepthBehindChunk = 0.05f;

        // Baseline longest extent of the authored Blender chunk meshes; chunkSizeWorld scales relative to this.
        private const float AuthoredChunkSize = 0.45f;

        [Serializable] private sealed class Export
        {
            public float chunkSizeWorld;
            public float streakOverlapWorld;
            public Muzzle muzzle;
            public Streak streak;
            public Impact impact;
        }

        [Serializable] private sealed class Muzzle
        {
            public string texture;
            public int columns;
            public int rows;
            public float durationSeconds;
            public float alpha;
            public float worldSize;
            public float pivotY;
        }

        [Serializable] private sealed class Streak
        {
            public string texture;
            public int frames;
            public float fps;
            public float alpha;
            public float worldSize;
            public float pivotY;
        }

        [Serializable] private sealed class Impact
        {
            public string texture;
            public int columns;
            public int rows;
            public float durationSeconds;
            public float alpha;
            public float worldSize;
        }

        [Serializable] private sealed class MaterialParams
        {
            public Floats floats;
            public ColorsLinear colorsLinear;
        }

        [Serializable] private sealed class Floats
        {
            public float _PaintRegionCount;
            public float _LightDrivenPaint;
            public float _PaintShadowStrength;
            public float _PaintLightStrength;
            public float _PaintInkStrength;
            public float _PaintSaturation;
            public float _PaintEmissionBlend;
            public float _EmissionStrength;
            public float _ShadowThreshold;
            public float _ShadowSoftness;
            public float _AmbientStrength;
            public float _CastShadowStrength;
            public float _LineStrength;
            public float _SpecularStrength;
            public float _SootStrength;
        }

        [Serializable] private sealed class ColorsLinear
        {
            public float[] _PaperColor;
            public float[] _BaseColor;
            public float[] _PaintLightColor;
            public float[] _PaintInkColor;
            public float[] _ShadowColor;
            public float[] _EmissionColor;
        }

        [MenuItem("Tools/Art/Bake scattergun VFX")]
        public static void Bake()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-scattergunVfxExport");
            var dir = index >= 0 && index + 1 < args.Length
                ? args[index + 1]
                : Path.Combine(RepoRoot(), "art/vfx/scattergun/out");
            BakeFromDirectory(dir);
        }

        public static void BakeFromDirectory(string exportDir)
        {
            var export = JsonUtility.FromJson<Export>(File.ReadAllText(Path.Combine(exportDir, "values.json")));
            if (export?.muzzle == null || export.streak == null || export.impact == null || export.chunkSizeWorld <= 0f)
                throw new InvalidOperationException($"Scattergun VFX export at {exportDir} is missing values.json sections.");
            var parameters = JsonUtility.FromJson<MaterialParams>(File.ReadAllText(
                Path.Combine(RepoRoot(), "art/weapons/scatter-shrapnel/material_params.json")));
            if (parameters?.floats == null || parameters.colorsLinear == null)
                throw new InvalidOperationException("Scatter flak material params are missing floats or colours.");

            ConfigureFlakSource();
            var flakMat = BakeFlakMaterial(parameters);
            var chunks = LoadChunks();
            var muzzleTex = ImportVfx(exportDir, export.muzzle.texture);
            var streakTex = ImportVfx(exportDir, export.streak.texture);
            var impactTex = ImportVfx(exportDir, export.impact.texture);

            var muzzleMat = BurstMaterial("ScatterMuzzle", muzzleTex, 0.2f);
            var impactMat = BurstMaterial("ScatterImpact", impactTex, 0.25f);
            var streakMat = StreakMaterial(streakTex, export);

            var muzzlePrefab = SaveBurst("ScatterMuzzle", muzzleMat, export.muzzle.durationSeconds, export.muzzle.worldSize,
                export.muzzle.alpha, export.muzzle.columns, export.muzzle.rows,
                new Vector3(0f, 0.5f - export.muzzle.pivotY, 0f));
            var impactPrefab = SaveBurst("ScatterImpact", impactMat, export.impact.durationSeconds, export.impact.worldSize,
                export.impact.alpha, export.impact.columns, export.impact.rows, Vector3.zero);

            WireGun(muzzlePrefab.GetComponent<PooledVFX>(), impactPrefab);
            WirePellet(impactPrefab, flakMat, streakMat, chunks, export);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureFlakSource()
        {
            var modelPath = $"{FlakVisualRoot}/ScatterFlak.fbx";
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            var model = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (!model) throw new InvalidOperationException($"Missing scatter flak model at {modelPath}.");
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importCameras = false;
            model.importLights = false;
            model.importAnimation = false;
            model.SaveAndReimport();

            ImportFlakTexture("Finish.png", true);
            ImportFlakTexture("Ink.png", false);
            ImportFlakTexture("Light.png", false);
            ImportFlakTexture("Shadow.png", false);
            ImportFlakTexture("Emission.png", false);
        }

        private static void ImportFlakTexture(string file, bool srgb)
        {
            var path = $"{FlakVisualRoot}/{file}";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException($"Missing scatter flak texture at {path}.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Material BakeFlakMaterial(MaterialParams parameters)
        {
            var material = MaterialAt($"{FlakVisualRoot}/ScatterFlak.mat", DrawnPaintShaderPath);
            material.SetTexture("_BaseMap", LoadTexture($"{FlakVisualRoot}/Finish.png"));
            material.SetTexture("_PaintInkMap", LoadTexture($"{FlakVisualRoot}/Ink.png"));
            material.SetTexture("_PaintLightMap", LoadTexture($"{FlakVisualRoot}/Light.png"));
            material.SetTexture("_PaintShadowMap", LoadTexture($"{FlakVisualRoot}/Shadow.png"));
            material.SetTexture("_EmissionMap", LoadTexture($"{FlakVisualRoot}/Emission.png"));

            var floats = parameters.floats;
            material.SetFloat("_PaintRegionCount", floats._PaintRegionCount);
            material.SetFloat("_LightDrivenPaint", floats._LightDrivenPaint);
            material.SetFloat("_PaintShadowStrength", floats._PaintShadowStrength);
            material.SetFloat("_PaintLightStrength", floats._PaintLightStrength);
            material.SetFloat("_PaintInkStrength", floats._PaintInkStrength);
            material.SetFloat("_PaintSaturation", floats._PaintSaturation);
            material.SetFloat("_PaintEmissionBlend", floats._PaintEmissionBlend);
            material.SetFloat("_EmissionStrength", floats._EmissionStrength);
            material.SetFloat("_ShadowThreshold", floats._ShadowThreshold);
            material.SetFloat("_ShadowSoftness", floats._ShadowSoftness);
            material.SetFloat("_AmbientStrength", floats._AmbientStrength);
            material.SetFloat("_CastShadowStrength", floats._CastShadowStrength);
            material.SetFloat("_LineStrength", floats._LineStrength);
            material.SetFloat("_SpecularStrength", floats._SpecularStrength);
            material.SetFloat("_SootStrength", floats._SootStrength);

            var colors = parameters.colorsLinear;
            material.SetColor("_PaperColor", ToSrgb(colors._PaperColor));
            material.SetColor("_BaseColor", ToSrgb(colors._BaseColor));
            material.SetColor("_PaintLightColor", ToSrgb(colors._PaintLightColor));
            material.SetColor("_PaintInkColor", ToSrgb(colors._PaintInkColor));
            material.SetColor("_ShadowColor", ToSrgb(colors._ShadowColor));
            material.SetColor("_EmissionColor", LinearColor(colors._EmissionColor));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Mesh[] LoadChunks()
        {
            var wanted = new[] { "FlakChunkA", "FlakChunkB", "FlakChunkC" };
            var found = new Mesh[wanted.Length];
            foreach (var asset in AssetDatabase.LoadAllAssetsAtPath($"{FlakVisualRoot}/ScatterFlak.fbx"))
            {
                var mesh = asset as Mesh;
                if (!mesh) continue;
                var index = Array.IndexOf(wanted, mesh.name);
                if (index >= 0) found[index] = mesh;
            }

            for (var i = 0; i < wanted.Length; i++)
                if (!found[i])
                    throw new InvalidOperationException($"Scatter flak model is missing mesh {wanted[i]}.");
            return found;
        }

        private static Material BurstMaterial(string name, Texture2D texture, float coreGlow)
        {
            var material = MaterialAt($"{VfxRoot}/Materials/{name}.mat", PaintedBurstShaderPath);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_CoreGlow", coreGlow);
            material.renderQueue = ShotRenderQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material StreakMaterial(Texture2D texture, Export export)
        {
            var material = MaterialAt($"{VfxRoot}/Materials/ScatterStreak.mat", CrackleShaderPath);
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_GlowMap", Texture2D.blackTexture);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, export.streak.alpha));
            material.SetFloat("_Frames", export.streak.frames);
            material.SetFloat("_Fps", export.streak.fps);
            material.SetFloat("_Crossfade", 0f);
            material.SetFloat("_Ease", 0f);
            material.renderQueue = ShotRenderQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D ImportVfx(string exportDir, string file)
        {
            EnsureFolder($"{VfxRoot}/Textures");
            var path = $"{VfxRoot}/Textures/{file}";
            File.Copy(Path.Combine(exportDir, file), path, true);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException($"Failed to import {path}.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = true;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = true;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.maxTextureSize = 2048;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.SaveAndReimport();
            return LoadTexture(path);
        }

        private static GameObject SaveBurst(string name, Material material, float lifetime, float size, float alpha,
            int columns, int rows, Vector3 pivot)
        {
            var layer = LayerMask.NameToLayer("Projectile");
            if (layer < 0) throw new InvalidOperationException("Missing Projectile layer.");
            EnsureFolder($"{VfxRoot}/Prefabs");
            var root = new GameObject(name);
            try
            {
                root.layer = layer;
                var particles = root.AddComponent<ParticleSystem>();
                particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = particles.main;
                main.duration = 0.01f;
                main.loop = false;
                main.playOnAwake = false;
                main.startLifetime = lifetime;
                main.startSpeed = 0f;
                main.startSize = size;
                main.startColor = new Color(1f, 1f, 1f, alpha);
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
                var renderer = particles.GetComponent<ParticleSystemRenderer>();
                renderer.sharedMaterial = material;
                renderer.alignment = ParticleSystemRenderSpace.Local;
                renderer.pivot = pivot;
                renderer.maxParticleSize = 1f;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.SetActiveVertexStreams(VertexStreams());
                root.AddComponent<PooledVFX>();
                return PrefabUtility.SaveAsPrefabAsset(root, $"{VfxRoot}/Prefabs/{name}.prefab");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        private static void WireGun(PooledVFX muzzle, GameObject impactPrefab)
        {
            if (!muzzle) throw new InvalidOperationException("Scattergun muzzle prefab is missing its pooled effect.");
            if (!impactPrefab) throw new InvalidOperationException("Scattergun impact prefab is missing.");
            var root = PrefabUtility.LoadPrefabContents(GunPrefabPath);
            try
            {
                var vfx = root.GetComponent<WeaponMuzzleVfx>();
                if (!vfx) vfx = root.AddComponent<WeaponMuzzleVfx>();
                var serialized = new SerializedObject(vfx);
                serialized.FindProperty("muzzleEffect").objectReferenceValue = muzzle;
                serialized.FindProperty("scale").floatValue = 1f;
                serialized.FindProperty("depth").floatValue = ShotDepth.BelowPlane;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var tell = root.GetComponent<StoppingPowerTell>();
                if (!tell) throw new InvalidOperationException("Scattergun is missing StoppingPowerTell.");
                var tellSerialized = new SerializedObject(tell);
                tellSerialized.FindProperty("spark").objectReferenceValue = impactPrefab;
                tellSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, GunPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void WirePellet(GameObject impactPrefab, Material flakMat, Material streakMat, Mesh[] chunks, Export export)
        {
            var root = PrefabUtility.LoadPrefabContents(PelletPrefabPath);
            try
            {
                var laserVisual = root.GetComponent<LaserVisual>();
                if (laserVisual) UnityEngine.Object.DestroyImmediate(laserVisual);
                var oldSlug = root.transform.Find("Slug");
                if (oldSlug) UnityEngine.Object.DestroyImmediate(oldSlug.gameObject);
                var oldVisual = root.transform.Find("Visual");
                if (oldVisual) UnityEngine.Object.DestroyImmediate(oldVisual.gameObject);

                var visualGo = new GameObject("Visual");
                visualGo.layer = root.layer;
                var visual = visualGo.transform;
                visual.SetParent(root.transform, false);
                var rootScale = root.transform.localScale;
                if (rootScale.x == 0f || rootScale.y == 0f || rootScale.z == 0f)
                    throw new InvalidOperationException("ScatterPellet root scale has a zero axis; the flak visual cannot cancel it.");
                visual.localPosition = new Vector3(0f, 0f, ChunkWorldDepth / rootScale.z);
                visual.localScale = new Vector3(1f / rootScale.x, 1f / rootScale.y, 1f / rootScale.z);

                var chunk = new GameObject("ChunkPivot");
                chunk.layer = root.layer;
                chunk.transform.SetParent(visual, false);
                chunk.transform.localPosition = Vector3.zero;
                chunk.transform.localRotation = Quaternion.identity;
                chunk.transform.localScale = Vector3.one * (export.chunkSizeWorld / AuthoredChunkSize);
                var filter = chunk.AddComponent<MeshFilter>();
                filter.sharedMesh = chunks[0];
                var chunkRenderer = chunk.AddComponent<MeshRenderer>();
                chunkRenderer.sharedMaterial = flakMat;
                chunkRenderer.shadowCastingMode = ShadowCastingMode.Off;
                chunkRenderer.receiveShadows = false;

                var streak = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(streak.GetComponent<Collider>());
                streak.name = "Streak";
                streak.layer = root.layer;
                streak.transform.SetParent(visual, false);
                streak.transform.localScale = new Vector3(export.streak.worldSize, export.streak.worldSize, 1f);
                streak.transform.localPosition = new Vector3(0f,
                    export.streakOverlapWorld - (export.streak.pivotY - 0.5f) * export.streak.worldSize,
                    StreakDepthBehindChunk);
                var streakRenderer = streak.GetComponent<MeshRenderer>();
                streakRenderer.sharedMaterial = streakMat;
                streakRenderer.shadowCastingMode = ShadowCastingMode.Off;
                streakRenderer.receiveShadows = false;

                var flak = root.GetComponent<ScatterFlakVisual>();
                if (!flak) flak = root.AddComponent<ScatterFlakVisual>();
                var serialized = new SerializedObject(flak);
                serialized.FindProperty("chunkPivot").objectReferenceValue = chunk.transform;
                serialized.FindProperty("chunkMeshFilter").objectReferenceValue = filter;
                var variants = serialized.FindProperty("chunkVariants");
                variants.arraySize = chunks.Length;
                for (var i = 0; i < chunks.Length; i++)
                    variants.GetArrayElementAtIndex(i).objectReferenceValue = chunks[i];
                serialized.FindProperty("streakRenderer").objectReferenceValue = streakRenderer;
                serialized.FindProperty("streakPivotY").floatValue = export.streak.pivotY;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var hit = root.GetComponent<ProjectileHitVfx>();
                if (!hit) throw new InvalidOperationException("ScatterPellet is missing ProjectileHitVfx.");
                var hitSerialized = new SerializedObject(hit);
                hitSerialized.FindProperty("hitEffect").objectReferenceValue = impactPrefab;
                hitSerialized.FindProperty("alignWithProjectile").boolValue = true;
                hitSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PelletPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static List<ParticleSystemVertexStream> VertexStreams() => new()
        {
            ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Color,
            ParticleSystemVertexStream.UV, ParticleSystemVertexStream.UV2, ParticleSystemVertexStream.AnimBlend
        };

        private static Material MaterialAt(string path, string shaderPath)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(shaderPath);
            if (!shader) throw new InvalidOperationException($"Missing shader {shaderPath}.");
            EnsureFolder(Path.GetDirectoryName(path)?.Replace('\\', '/'));
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!material)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
                material.shader = shader;
            return material;
        }

        private static Texture2D LoadTexture(string path)
        {
            var texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (!texture) throw new InvalidOperationException($"Missing texture {path}.");
            return texture;
        }

        private static void EnsureFolder(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath) || AssetDatabase.IsValidFolder(assetPath)) return;
            var parent = Path.GetDirectoryName(assetPath)?.Replace('\\', '/');
            if (string.IsNullOrEmpty(parent))
                throw new InvalidOperationException($"Cannot create asset folder {assetPath}.");
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(assetPath));
        }

        private static Color ToSrgb(float[] rgba) => LinearColor(rgba).gamma;

        private static Color LinearColor(float[] rgba)
        {
            if (rgba == null || rgba.Length < 4)
                throw new InvalidOperationException("A scatter flak colour needs four linear channels.");
            return new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
        }

        private static string RepoRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
    }
}
