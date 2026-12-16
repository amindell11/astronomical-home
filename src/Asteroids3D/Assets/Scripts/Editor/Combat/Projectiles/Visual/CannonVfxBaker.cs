using System;
using System.IO;
using UnityEditor;
using UnityEngine;
using Utils;
using static Combat.Projectiles.Visual.WeaponVfxBaking;

namespace Combat.Projectiles.Visual
{
    public static class CannonVfxBaker
    {
        private const string VfxRoot = "Assets/Visuals/Vfx/Cannon";
        private const string SlugModelPath = "Assets/Visuals/Gameplay/CannonSlug/CannonSlug.fbx";
        private const string CannonPrefabPath = "Assets/Prefabs/Weapons/Cannon.prefab";
        private const string SlugPrefabPath = "Assets/Prefabs/Weapons/Projectiles/CannonSlug.prefab";

        // Radius 0.321 of the slug: depth 1 stays past the shot plane at every roll.
        private const float SlugWorldDepth = 1.0f;

        [Serializable] private sealed class Export
        {
            public float slugLengthWorld;
            public Burst muzzle;
            public BowShock bowShock;
            public PressureHoop pressureHoop;
            public Burst impact;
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

        [MenuItem("Tools/Art/Bake cannon VFX")]
        public static void Bake() =>
            BakeFromDirectory(ExportArgument("-cannonVfxExport") ?? RepoPath("art/vfx/cannon/out"));

        public static void BakeFromDirectory(string exportDir)
        {
            var export = JsonUtility.FromJson<Export>(File.ReadAllText(Path.Combine(exportDir, "values.json")));
            if (export?.muzzle == null || export.bowShock == null || export.pressureHoop == null || export.impact == null)
                throw new InvalidOperationException($"Cannon VFX export at {exportDir} is missing values.json sections.");

            var slugMat = BakePaintedModel(SlugModelPath, "art/weapons/cannon-slug/material_params.json");
            var bow = export.bowShock;
            var muzzleMat = ShotBurstMaterial(MaterialPath("CannonMuzzle"), Sheet(export.muzzle.texture), 0.2f);
            var impactMat = ShotBurstMaterial(MaterialPath("CannonImpact"), Sheet(export.impact.texture), 0.25f);
            var bowMat = ShotFlipbookMaterial(MaterialPath("CannonBowShock"), Sheet(bow.texture), bow.frames, bow.fps, bow.alpha);
            var hoopMat = ShotBurstMaterial(MaterialPath("CannonPressureHoop"), Sheet(export.pressureHoop.texture), 0.15f);

            var muzzle = SaveShotBurst($"{VfxRoot}/Prefabs/CannonMuzzle.prefab", muzzleMat, export.muzzle);
            var impact = SaveShotBurst($"{VfxRoot}/Prefabs/CannonImpact.prefab", impactMat, export.impact);

            PrefabEdit.Apply(CannonPrefabPath, cannon => WireMuzzle(cannon, muzzle));
            PrefabEdit.Apply(SlugPrefabPath, slug =>
            {
                BuildSlug(slug, slugMat, bowMat, hoopMat, export);
                WireHit(slug, impact);
            });
            AssetDatabase.SaveAssets();

            Texture2D Sheet(string file) => ImportSheet(Path.Combine(exportDir, file), $"{VfxRoot}/Textures/{file}");
            string MaterialPath(string name) => $"{VfxRoot}/Materials/{name}.mat";
        }

        private static void BuildSlug(GameObject root, Material slugMat, Material bowShockMat, Material hoopMat, Export export)
        {
            var visual = ResetVisual(root, SlugWorldDepth);

            var slugMesh = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(SlugModelPath));
            slugMesh.name = "SlugMesh";
            slugMesh.transform.SetParent(visual, false);
            slugMesh.transform.localPosition = Vector3.zero;
            slugMesh.transform.localRotation = Quaternion.identity;
            slugMesh.transform.localScale = Vector3.one;
            foreach (var part in slugMesh.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = root.layer;
            foreach (var renderer in slugMesh.GetComponentsInChildren<MeshRenderer>(true))
                DressMesh(renderer, slugMat);
            RecordInstance(slugMesh);

            var bow = export.bowShock;
            var bowRenderer = AddQuad(visual, "BowShock", bowShockMat, bow.worldSize, new Vector3(0f,
                0.5f * export.slugLengthWorld + bow.noseGapWorld - (bow.pivotY - 0.5f) * bow.worldSize, 0f));

            var hoopsGo = new GameObject("PressureHoops") { layer = root.layer };
            hoopsGo.transform.SetParent(visual, false);
            hoopsGo.transform.localPosition = new Vector3(0f, -0.55f, 0f);
            var hoops = hoopsGo.AddComponent<ParticleSystem>();
            ConfigureHoops(hoops, hoopMat, export.pressureHoop);

            using var serialized = new SerializedObject(root.GetComponent<CannonSlugVisual>());
            serialized.FindProperty("slugPivot").objectReferenceValue = slugMesh.transform;
            serialized.FindProperty("bowShockRenderer").objectReferenceValue = bowRenderer;
            serialized.FindProperty("pressureHoops").objectReferenceValue = hoops;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureHoops(ParticleSystem hoops, Material material, PressureHoop hoop)
        {
            hoops.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = hoops.main;
            main.duration = 1f;
            main.loop = true;
            main.playOnAwake = false;
            main.startLifetime = hoop.lifetimeSeconds;
            main.startSpeed = 0f;
            main.startSize = hoop.startWorldSize;
            main.startColor = new Color(1f, 1f, 1f, hoop.alpha);
            main.maxParticles = 8;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.cullingMode = ParticleSystemCullingMode.AlwaysSimulate;
            var emission = hoops.emission;
            emission.rateOverTime = 1f / hoop.intervalSeconds;
            var shape = hoops.shape;
            shape.enabled = false;
            var size = hoops.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(
                0f, 1f, 1f, hoop.endWorldSize / hoop.startWorldSize));
            var color = hoops.colorOverLifetime;
            color.enabled = true;
            color.color = new ParticleSystem.MinMaxGradient(new Gradient
            {
                colorKeys = new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                alphaKeys = new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) }
            });
            DressParticles(hoops, material);
        }

        private static void RecordInstance(GameObject instance)
        {
            foreach (var transform in instance.GetComponentsInChildren<Transform>(true))
            {
                PrefabUtility.RecordPrefabInstancePropertyModifications(transform.gameObject);
                foreach (var component in transform.GetComponents<Component>())
                    PrefabUtility.RecordPrefabInstancePropertyModifications(component);
            }
        }
    }
}
