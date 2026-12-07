using System.Collections.Generic;
using System.IO;
using System.Linq;
using Asteroids;
using Asteroids.Fields.Core;
using Newtonsoft.Json.Linq;
using Objectives;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEngine;

namespace Substrate.Sectors
{
    /// <summary>
    /// Builds Veil's authored field, scenery and gate from the Blender export manifest
    /// (<c>art/scenery/veil-sector/veil_sector_layout.json</c>), then mounts them on <c>VeilSector</c>.
    /// Solid formations become fixed cover; tethers stay visual only. Scenery tint, haze and
    /// locale tints are seeded from the manifest once, then tuned in the asset.
    /// </summary>
    public static class VeilSectorBuilder
    {
        private const string ArtRoot = "Assets/Visuals/Environment/Scenery/Veil";
        internal const string FieldPath = "Assets/Prefabs/World/Veil Sector Field.prefab";
        internal const string SceneryPath = "Assets/Settings/Factions/VeilScenery.asset";
        internal const string GatePath = "Assets/Prefabs/Objectives/Veil Jump Gate.prefab";
        internal const string SectorPath = "Assets/Prefabs/Sectors/Run/VeilSector.prefab";
        private const string ShoalGatePath = "Assets/Prefabs/Objectives/Shoal Jump Gate.prefab";
        private const string DistantSceneryPath = "Assets/Visuals/Environment/Scenery/Distant Scenery.mat";

        // Veil places two mod stations; the export authors one site, so the second is chosen here.
        private static readonly Vector2 SecondModSite = new(130f, 15f);

        // The Siphon cavern opens at the flight plane, so fixed cover cannot keep rocks off its machine.
        private static readonly ExclusionVolume SiphonCavern = new() { Center = new Vector2(215f, 62f), Radius = 20f };

        [MenuItem("Tools/Sectors/Rebuild Veil sector field")]
        public static void Rebuild()
        {
            var manifestPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../art/scenery/veil-sector/veil_sector_layout.json"));
            var manifest = JObject.Parse(File.ReadAllText(manifestPath));
            var field = BuildField(manifest);
            var scenery = BuildScenery(manifest);
            var gate = BuildGate(manifest);
            WireSector(manifest, field, scenery, gate);
            AssetDatabase.SaveAssets();
        }

        private static GameObject BuildField(JObject manifest)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(FieldPath));
            try
            {
                foreach (var formation in manifest["formations"])
                {
                    var visual = Model((string)formation["visual"]);
                    var cover = new GameObject(visual.name) { layer = LayerIds.Asteroid };
                    cover.transform.SetParent(root.transform, false);
                    cover.transform.localPosition = Vector3Of(formation["position"]);
                    var body = cover.AddComponent<Rigidbody>();
                    body.isKinematic = true;
                    body.useGravity = false;
                    cover.AddComponent<FixedCover>();
                    Clone(visual, cover.transform);
                    MakeSolid(Clone(Model((string)formation["collision"]), cover.transform));
                }
                foreach (var tether in manifest["tethers"])
                {
                    var visual = Model((string)tether["visual"]);
                    var holder = new GameObject(visual.name);
                    holder.transform.SetParent(root.transform, false);
                    holder.transform.localPosition = Vector3Of(tether["position"]);
                    Clone(visual, holder.transform);
                }
                return PrefabUtility.SaveAsPrefabAsset(root, FieldPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void MakeSolid(GameObject collision)
        {
            foreach (var part in collision.GetComponentsInChildren<Transform>(true))
                part.gameObject.layer = LayerIds.Asteroid;
            foreach (var filter in collision.GetComponentsInChildren<MeshFilter>(true))
            {
                var piece = filter.gameObject;
                var collider = piece.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = true;
                Object.DestroyImmediate(piece.GetComponent<MeshRenderer>());
                Object.DestroyImmediate(filter);
            }
        }

        private static SectorScenery BuildScenery(JObject manifest)
        {
            var scenery = AssetDatabase.LoadAssetAtPath<SectorScenery>(SceneryPath);
            if (!scenery)
            {
                scenery = ScriptableObject.CreateInstance<SectorScenery>();
                scenery.tint = ColorOf(manifest["parallax_tint"]);
                scenery.haze = ColorOf(manifest["parallax_haze"]);
                scenery.localeTints = AssetDatabase.LoadAssetAtPath<Sector>(SectorPath).Locales
                    .Select(locale => new LocaleTint { locale = locale, tint = scenery.tint, haze = scenery.haze })
                    .ToArray();
                AssetDatabase.CreateAsset(scenery, SceneryPath);
            }
            scenery.material = AssetDatabase.LoadAssetAtPath<Material>(DistantSceneryPath);
            scenery.rocks = AssetDatabase.FindAssets("t:Sprite", new[] { $"{ArtRoot}/Sprites" })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path)
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();
            scenery.clusters = manifest["parallax_layers"].SelectMany(layer => layer["clusters"])
                .Select(cluster => new RockCluster
                {
                    center = Vector2Of(cluster["center"]),
                    radius = (float)cluster["radius"],
                    count = (int)cluster["count"],
                    depth = (float)cluster["depth"],
                    size = Vector2Of(cluster["size"])
                }).ToArray();
            EditorUtility.SetDirty(scenery);
            return scenery;
        }

        private static FixedJumpGate BuildGate(JObject manifest)
        {
            var site = Vector2Of(manifest["jump_gate"]);
            var gate = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(ShoalGatePath));
            try
            {
                gate.name = Path.GetFileNameWithoutExtension(GatePath);
                gate.transform.localPosition = site;
                gate.transform.localRotation = Quaternion.FromToRotation(Vector3.up, site.normalized);
                return PrefabUtility.SaveAsPrefabAsset(gate, GatePath).GetComponent<FixedJumpGate>();
            }
            finally
            {
                Object.DestroyImmediate(gate);
            }
        }

        private static void WireSector(JObject manifest, GameObject field, SectorScenery scenery, FixedJumpGate gate)
        {
            var root = PrefabUtility.LoadPrefabContents(SectorPath);
            try
            {
                var mounted = root.transform.Find(field.name);
                if (mounted) Object.DestroyImmediate(mounted.gameObject);
                PrefabUtility.InstantiatePrefab(field, root.transform);
                var spawner = root.GetComponentInChildren<AsteroidFieldSpawner>(true);
                Assign(spawner, "scenery", scenery);
                Clearings(spawner, SiphonCavern);
                Assign(root.GetComponentInChildren<PhaseSpineModule>(true), "jumpGate", gate);
                Sites(root.GetComponentInChildren<RepairStation>(true), manifest["repair_stations"].Select(Vector2Of));
                Sites(root.GetComponentInChildren<ModStation>(true), new[] { Vector2Of(manifest["mod_station"]), SecondModSite });
                Sites(root.GetComponentInChildren<Armory>(true), new[] { Vector2Of(manifest["armory"]) });
                PrefabUtility.SaveAsPrefabAsset(root, SectorPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
        }

        private static void Assign(Object target, string property, Object value)
        {
            using var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Sites(FindStation station, IEnumerable<Vector2> offsets)
        {
            using var serialized = new SerializedObject(station);
            var list = serialized.FindProperty("authoredOffsets");
            var sites = offsets.ToArray();
            list.arraySize = sites.Length;
            for (var i = 0; i < sites.Length; i++)
                list.GetArrayElementAtIndex(i).vector2Value = sites[i];
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Clearings(AsteroidFieldSpawner spawner, params ExclusionVolume[] clearings)
        {
            using var serialized = new SerializedObject(spawner);
            var list = serialized.FindProperty("clearings");
            list.arraySize = clearings.Length;
            for (var i = 0; i < clearings.Length; i++)
            {
                var element = list.GetArrayElementAtIndex(i);
                element.FindPropertyRelative(nameof(ExclusionVolume.Center)).vector2Value = clearings[i].Center;
                element.FindPropertyRelative(nameof(ExclusionVolume.Radius)).floatValue = clearings[i].Radius;
            }
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject Model(string relativePath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtRoot}/{relativePath}");
            if (!model) throw new FileNotFoundException($"Veil export is missing {relativePath}.");
            return model;
        }

        private static GameObject Clone(GameObject model, Transform parent)
        {
            var clone = Object.Instantiate(model, parent, false);
            clone.name = model.name;
            return clone;
        }

        private static Vector3 Vector3Of(JToken xyz) => new((float)xyz[0], (float)xyz[1], (float)xyz[2]);

        private static Vector2 Vector2Of(JToken xy) => new((float)xy[0], (float)xy[1]);

        private static Color ColorOf(JToken rgba) => new((float)rgba[0], (float)rgba[1], (float)rgba[2], (float)rgba[3]);
    }
}
