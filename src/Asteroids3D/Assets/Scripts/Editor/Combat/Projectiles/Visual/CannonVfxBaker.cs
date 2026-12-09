using System;
using System.Collections.Generic;
using System.IO;
using Combat.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using Utils;

namespace Combat.Projectiles.Visual
{
    public static class CannonVfxBaker
    {
        private const string VfxRoot = "Assets/Visuals/Vfx/Cannon";
        private const string SlugVisualRoot = "Assets/Visuals/Gameplay/CannonSlug";
        private const string CannonPrefabPath = "Assets/Prefabs/Weapons/Cannon.prefab";
        private const string SlugPrefabPath = "Assets/Prefabs/Weapons/Projectiles/CannonSlug.prefab";
        private const string DrawnPaintShaderPath = "Assets/Visuals/Shaders/DrawnPaint.shader";
        private const string PaintedBurstShaderPath = "Assets/Visuals/Vfx/WeaponExplosions/Materials/PaintedBurst.shader";
        private const string CrackleShaderPath = "Assets/Visuals/Vfx/LaserBolt/Shaders/CrackleFlipbook.shader";

        // Below every ship-ink queue, so a shot outline stays under the hull.
        private const int ShotRenderQueue = 2992;

        // Radius 0.321 of the slug: depth 1 stays past the shot plane at every roll.
        private const float SlugWorldDepth = 1.0f;

        [Serializable] private sealed class Export
        {
            public float slugLengthWorld;
            public Muzzle muzzle;
            public BowShock bowShock;
            public PressureHoop pressureHoop;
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

        [Serializable] private sealed class BowShock
        {
            public string texture;
            public int frames;
            public float fps;
            public float alpha;
            public float worldSize;
            public float pivotY;
            public float noseGapWorld;
        }

        [Serializable] private sealed class PressureHoop
        {
            public string texture;
            public float lifetimeSeconds;
            public float intervalSeconds;
            public float alpha;
            public float startWorldSize;
            public float endWorldSize;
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

        [MenuItem("Tools/Art/Bake cannon VFX")]
        public static void Bake()
        {
            var args = Environment.GetCommandLineArgs();
            var index = Array.IndexOf(args, "-cannonVfxExport");
            var dir = index >= 0 && index + 1 < args.Length
                ? args[index + 1]
                : Path.Combine(RepoRoot(), "art/vfx/cannon/out");
            BakeFromDirectory(dir);
        }

        public static void BakeFromDirectory(string exportDir)
        {
            var export = JsonUtility.FromJson<Export>(File.ReadAllText(Path.Combine(exportDir, "values.json")));
            if (export?.muzzle == null || export.bowShock == null || export.pressureHoop == null || export.impact == null)
                throw new InvalidOperationException($"Cannon VFX export at {exportDir} is missing values.json sections.");
            var parameters = JsonUtility.FromJson<MaterialParams>(File.ReadAllText(
                Path.Combine(RepoRoot(), "art/weapons/cannon-slug/material_params.json")));
            if (parameters?.floats == null || parameters.colorsLinear == null)
                throw new InvalidOperationException("Cannon slug material params are missing floats or colours.");

            ConfigureSlugSource();
            var slugMat = BakeSlugMaterial(parameters);
            var muzzleTex = ImportVfx(exportDir, export.muzzle.texture);
            var bowTex = ImportVfx(exportDir, export.bowShock.texture);
            var hoopTex = ImportVfx(exportDir, export.pressureHoop.texture);
            var impactTex = ImportVfx(exportDir, export.impact.texture);

            var muzzleMat = BurstMaterial("CannonMuzzle", muzzleTex, 0.2f);
            var impactMat = BurstMaterial("CannonImpact", impactTex, 0.25f);
            var bowMat = BowShockMaterial(bowTex, export);
            var hoopMat = BurstMaterial("CannonPressureHoop", hoopTex, 0.15f);

            var muzzlePrefab = SaveBurst("CannonMuzzle", muzzleMat, export.muzzle.durationSeconds, export.muzzle.worldSize,
                export.muzzle.alpha, export.muzzle.columns, export.muzzle.rows,
                new Vector3(0f, 0.5f - export.muzzle.pivotY, 0f));
            var impactPrefab = SaveBurst("CannonImpact", impactMat, export.impact.durationSeconds, export.impact.worldSize,
                export.impact.alpha, export.impact.columns, export.impact.rows, Vector3.zero);

            WireCannon(muzzlePrefab.GetComponent<PooledVFX>());
            WireSlug(impactPrefab, slugMat, bowMat, hoopMat, export);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureSlugSource()
        {
            var modelPath = $"{SlugVisualRoot}/CannonSlug.fbx";
            AssetDatabase.ImportAsset(modelPath, ImportAssetOptions.ForceSynchronousImport);
            var model = AssetImporter.GetAtPath(modelPath) as ModelImporter;
            if (!model) throw new InvalidOperationException($"Missing cannon slug model at {modelPath}.");
            model.materialImportMode = ModelImporterMaterialImportMode.None;
            model.importCameras = false;
            model.importLights = false;
            model.importAnimation = false;
            model.SaveAndReimport();

            ImportSlugTexture("Finish.png", true);
            ImportSlugTexture("Ink.png", false);
            ImportSlugTexture("Light.png", false);
            ImportSlugTexture("Shadow.png", false);
            ImportSlugTexture("Emission.png", false);
        }

        private static void ImportSlugTexture(string file, bool srgb)
        {
            var path = $"{SlugVisualRoot}/{file}";
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (!importer) throw new InvalidOperationException($"Missing cannon slug texture at {path}.");
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.maxTextureSize = 1024;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
        }

        private static Material BakeSlugMaterial(MaterialParams parameters)
        {
            var material = MaterialAt($"{SlugVisualRoot}/CannonSlug.mat", DrawnPaintShaderPath);
            material.SetTexture("_BaseMap", LoadTexture($"{SlugVisualRoot}/Finish.png"));
            material.SetTexture("_PaintInkMap", LoadTexture($"{SlugVisualRoot}/Ink.png"));
            material.SetTexture("_PaintLightMap", LoadTexture($"{SlugVisualRoot}/Light.png"));
            material.SetTexture("_PaintShadowMap", LoadTexture($"{SlugVisualRoot}/Shadow.png"));
            material.SetTexture("_EmissionMap", LoadTexture($"{SlugVisualRoot}/Emission.png"));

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

        private static Material BurstMaterial(string name, Texture2D texture, float coreGlow)
        {
            var material = MaterialAt($"{VfxRoot}/Materials/{name}.mat", PaintedBurstShaderPath);
            material.SetTexture("_BaseMap", texture);
            material.SetFloat("_CoreGlow", coreGlow);
            material.renderQueue = ShotRenderQueue;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material BowShockMaterial(Texture2D texture, Export export)
        {
            var material = MaterialAt($"{VfxRoot}/Materials/CannonBowShock.mat", CrackleShaderPath);
            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_GlowMap", Texture2D.blackTexture);
            material.SetColor("_BaseColor", new Color(1f, 1f, 1f, export.bowShock.alpha));
            material.SetFloat("_Frames", export.bowShock.frames);
            material.SetFloat("_Fps", export.bowShock.fps);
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

        private static void WireCannon(PooledVFX muzzle)
        {
            if (!muzzle) throw new InvalidOperationException("Cannon muzzle prefab is missing its pooled effect.");
            var root = PrefabUtility.LoadPrefabContents(CannonPrefabPath);
            try
            {
                var vfx = root.GetComponent<WeaponMuzzleVfx>();
                if (!vfx) vfx = root.AddComponent<WeaponMuzzleVfx>();
                var serialized = new SerializedObject(vfx);
                serialized.FindProperty("muzzleEffect").objectReferenceValue = muzzle;
                serialized.FindProperty("scale").floatValue = 1f;
                serialized.FindProperty("depth").floatValue = ShotDepth.BelowPlane;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, CannonPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void WireSlug(GameObject impactPrefab, Material slugMat, Material bowShockMat, Material hoopMat, Export export)
        {
            var root = PrefabUtility.LoadPrefabContents(SlugPrefabPath);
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
                visual.localPosition = new Vector3(0f, 0f, SlugWorldDepth / rootScale.z);
                visual.localScale = new Vector3(1f / rootScale.x, 1f / rootScale.y, 1f / rootScale.z);

                var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{SlugVisualRoot}/CannonSlug.fbx");
                if (!model) throw new InvalidOperationException($"Missing cannon slug model at {SlugVisualRoot}/CannonSlug.fbx.");
                var slugMesh = (GameObject)PrefabUtility.InstantiatePrefab(model);
                slugMesh.name = "SlugMesh";
                slugMesh.transform.SetParent(visual, false);
                slugMesh.transform.localPosition = Vector3.zero;
                slugMesh.transform.localRotation = Quaternion.identity;
                slugMesh.transform.localScale = Vector3.one;
                SetLayer(slugMesh, root.layer);
                foreach (var renderer in slugMesh.GetComponentsInChildren<MeshRenderer>(true))
                {
                    renderer.sharedMaterial = slugMat;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                RecordInstance(slugMesh);

                var bow = GameObject.CreatePrimitive(PrimitiveType.Quad);
                UnityEngine.Object.DestroyImmediate(bow.GetComponent<Collider>());
                bow.name = "BowShock";
                bow.layer = root.layer;
                bow.transform.SetParent(visual, false);
                bow.transform.localScale = new Vector3(export.bowShock.worldSize, export.bowShock.worldSize, 1f);
                bow.transform.localPosition = new Vector3(0f,
                    0.5f * export.slugLengthWorld + export.bowShock.noseGapWorld
                        - (export.bowShock.pivotY - 0.5f) * export.bowShock.worldSize,
                    0f);
                var bowRenderer = bow.GetComponent<MeshRenderer>();
                bowRenderer.sharedMaterial = bowShockMat;
                bowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                bowRenderer.receiveShadows = false;

                var hoopsGo = new GameObject("PressureHoops");
                hoopsGo.layer = root.layer;
                hoopsGo.transform.SetParent(visual, false);
                hoopsGo.transform.localPosition = new Vector3(0f, -0.55f, 0f);
                var hoops = hoopsGo.AddComponent<ParticleSystem>();
                ConfigureHoops(hoops, hoopMat, export);

                var slugVisual = root.GetComponent<CannonSlugVisual>();
                if (!slugVisual) slugVisual = root.AddComponent<CannonSlugVisual>();
                var serialized = new SerializedObject(slugVisual);
                serialized.FindProperty("slugPivot").objectReferenceValue = slugMesh.transform;
                serialized.FindProperty("bowShockRenderer").objectReferenceValue = bowRenderer;
                serialized.FindProperty("pressureHoops").objectReferenceValue = hoops;
                serialized.ApplyModifiedPropertiesWithoutUndo();

                var hit = root.GetComponent<ProjectileHitVfx>();
                if (!hit) throw new InvalidOperationException("CannonSlug is missing ProjectileHitVfx.");
                var hitSerialized = new SerializedObject(hit);
                hitSerialized.FindProperty("hitEffect").objectReferenceValue = impactPrefab;
                hitSerialized.FindProperty("alignWithProjectile").boolValue = true;
                hitSerialized.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, SlugPrefabPath);
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
        }

        private static void ConfigureHoops(ParticleSystem hoops, Material material, Export export)
        {
            hoops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = hoops.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = export.pressureHoop.lifetimeSeconds;
            main.startSpeed = 0f;
            main.startSize = export.pressureHoop.startWorldSize;
            main.startColor = new Color(1f, 1f, 1f, export.pressureHoop.alpha);
            main.maxParticles = 8;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = hoops.emission;
            emission.rateOverTime = 1f / export.pressureHoop.intervalSeconds;
            var shape = hoops.shape;
            shape.enabled = false;
            var size = hoops.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(
                0f, 1f, 1f, export.pressureHoop.endWorldSize / export.pressureHoop.startWorldSize));
            var color = hoops.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            });
            var renderer = hoops.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = material;
            renderer.alignment = ParticleSystemRenderSpace.Local;
            renderer.maxParticleSize = 1f;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.SetActiveVertexStreams(VertexStreams());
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

        private static void SetLayer(GameObject go, int layer)
        {
            foreach (var transform in go.GetComponentsInChildren<Transform>(true))
                transform.gameObject.layer = layer;
        }

        private static void RecordInstance(GameObject instance)
        {
            foreach (var transform in instance.GetComponentsInChildren<Transform>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(transform.gameObject);
                foreach (var component in transform.GetComponents<Component>())
                    if (component) PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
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
                throw new InvalidOperationException("A cannon slug colour needs four linear channels.");
            return new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
        }

        private static string RepoRoot() => Path.GetFullPath(Path.Combine(Application.dataPath, "../../.."));
    }
}
