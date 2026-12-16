using System;
using System.IO;
using System.Linq;
using Combat.Weapons.Tells;
using UnityEditor;
using UnityEngine;
using Utils;
using static Combat.Projectiles.Visual.WeaponVfxBaking;

namespace Combat.Projectiles.Visual
{
    public static class ScattergunVfxBaker
    {
        private const string VfxRoot = "Assets/Visuals/Vfx/Scattergun";
        private const string FlakModelPath = "Assets/Visuals/Gameplay/ScatterFlak/ScatterFlak.fbx";
        private const string GunPrefabPath = "Assets/Prefabs/Weapons/Scattergun.prefab";
        private const string PelletPrefabPath = "Assets/Prefabs/Weapons/Projectiles/ScatterPellet.prefab";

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
            public Burst muzzle;
            public Streak streak;
            public Burst impact;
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

        [MenuItem("Tools/Art/Bake scattergun VFX")]
        public static void Bake() =>
            BakeFromDirectory(ExportArgument("-scattergunVfxExport") ?? RepoPath("art/vfx/scattergun/out"));

        public static void BakeFromDirectory(string exportDir)
        {
            var export = JsonUtility.FromJson<Export>(File.ReadAllText(Path.Combine(exportDir, "values.json")));
            if (export?.muzzle == null || export.streak == null || export.impact == null || export.chunkSizeWorld <= 0f)
                throw new InvalidOperationException($"Scattergun VFX export at {exportDir} is missing values.json sections.");

            var flakMat = BakePaintedModel(FlakModelPath, "art/weapons/scatter-shrapnel/material_params.json");
            var streak = export.streak;
            var muzzleMat = ShotBurstMaterial(MaterialPath("ScatterMuzzle"), Sheet(export.muzzle.texture), 0.2f);
            var impactMat = ShotBurstMaterial(MaterialPath("ScatterImpact"), Sheet(export.impact.texture), 0.25f);
            var streakMat = ShotFlipbookMaterial(MaterialPath("ScatterStreak"), Sheet(streak.texture), streak.frames,
                streak.fps, streak.alpha);

            var muzzle = SaveShotBurst($"{VfxRoot}/Prefabs/ScatterMuzzle.prefab", muzzleMat, export.muzzle);
            var impact = SaveShotBurst($"{VfxRoot}/Prefabs/ScatterImpact.prefab", impactMat, export.impact);

            PrefabEdit.Apply(GunPrefabPath, gun =>
            {
                WireMuzzle(gun, muzzle);
                using var tell = new SerializedObject(gun.GetComponent<StoppingPowerTell>());
                tell.FindProperty("spark").objectReferenceValue = impact;
                tell.ApplyModifiedPropertiesWithoutUndo();
            });
            PrefabEdit.Apply(PelletPrefabPath, pellet =>
            {
                BuildPellet(pellet, flakMat, streakMat, LoadChunks(), export);
                WireHit(pellet, impact);
            });
            AssetDatabase.SaveAssets();

            Texture2D Sheet(string file) => ImportSheet(Path.Combine(exportDir, file), $"{VfxRoot}/Textures/{file}");
            string MaterialPath(string name) => $"{VfxRoot}/Materials/{name}.mat";
        }

        private static Mesh[] LoadChunks()
        {
            var meshes = AssetDatabase.LoadAllAssetsAtPath(FlakModelPath).OfType<Mesh>().ToDictionary(mesh => mesh.name);
            return new[] { meshes["FlakChunkA"], meshes["FlakChunkB"], meshes["FlakChunkC"] };
        }

        private static void BuildPellet(GameObject root, Material flakMat, Material streakMat, Mesh[] chunks, Export export)
        {
            var visual = ResetVisual(root, ChunkWorldDepth);

            var chunk = new GameObject("ChunkPivot") { layer = root.layer };
            chunk.transform.SetParent(visual, false);
            chunk.transform.localScale = Vector3.one * (export.chunkSizeWorld / AuthoredChunkSize);
            var filter = chunk.AddComponent<MeshFilter>();
            filter.sharedMesh = chunks[0];
            DressMesh(chunk.AddComponent<MeshRenderer>(), flakMat);

            var streak = export.streak;
            var streakRenderer = AddQuad(visual, "Streak", streakMat, streak.worldSize, new Vector3(0f,
                export.streakOverlapWorld - (streak.pivotY - 0.5f) * streak.worldSize, StreakDepthBehindChunk));

            using var serialized = new SerializedObject(root.GetComponent<ScatterFlakVisual>());
            serialized.FindProperty("chunkPivot").objectReferenceValue = chunk.transform;
            serialized.FindProperty("chunkMeshFilter").objectReferenceValue = filter;
            var variants = serialized.FindProperty("chunkVariants");
            variants.arraySize = chunks.Length;
            for (var i = 0; i < chunks.Length; i++)
                variants.GetArrayElementAtIndex(i).objectReferenceValue = chunks[i];
            serialized.FindProperty("streakRenderer").objectReferenceValue = streakRenderer;
            serialized.FindProperty("streakPivotY").floatValue = streak.pivotY;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
