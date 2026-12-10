using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// Builds Bastion's authored field, scenery and gate from the Blender export manifest
    /// (<c>art/scenery/bastion-sector/bastion_sector_layout.json</c>), then mounts them on <c>BastionSector</c>.
    /// Every formation is fly-over background. Depths already at or behind the fly-over floor stay authored;
    /// a nearer field is shifted back as a whole so its closest face meets that floor.
    /// Scenery tint, haze and locale tints are seeded from the manifest once, then tuned in the asset.
    /// </summary>
    public static class BastionSectorBuilder
    {
        private const string ArtRoot = "Assets/Visuals/Environment/Scenery/Bastion";
        internal const string FieldPath = "Assets/Prefabs/World/Bastion Sector Field.prefab";
        internal const string SceneryPath = "Assets/Settings/Factions/BastionScenery.asset";
        internal const string GatePath = "Assets/Prefabs/Objectives/Bastion Jump Gate.prefab";
        internal const string SectorPath = "Assets/Prefabs/Sectors/Run/BastionSector.prefab";
        private const string ShoalGatePath = "Assets/Prefabs/Objectives/Shoal Jump Gate.prefab";
        private const string DistantSceneryPath = "Assets/Visuals/Environment/Scenery/Distant Scenery.mat";
        private const float FlyOverFloor = 6f;
        private const string SpriteFolder = ArtRoot + "/Sprites";

        [MenuItem("Tools/Sectors/Rebuild Bastion sector field")]
        public static void Rebuild()
        {
            ConfigureParallaxSprites();
            var manifestPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../art/scenery/bastion-sector/bastion_sector_layout.json"));
            var manifest = JObject.Parse(File.ReadAllText(manifestPath));
            var field = BuildField(manifest);
            var scenery = BuildScenery(manifest);
            var gate = BuildGate(manifest);
            WireSector(manifest, field, scenery, gate);
            AssetDatabase.SaveAssets();
        }

        private static void ConfigureParallaxSprites()
        {
            var absolute = Path.Combine(Application.dataPath, "Visuals/Environment/Scenery/Bastion/Sprites");
            if (!Directory.Exists(absolute))
                throw new FileNotFoundException($"Bastion parallax sprites are missing at {SpriteFolder}.");
            foreach (var file in Directory.GetFiles(absolute, "*.png"))
            {
                var path = $"{SpriteFolder}/{Path.GetFileName(file)}";
                var importer = AssetImporter.GetAtPath(path) as TextureImporter;
                if (!importer)
                {
                    AssetDatabase.ImportAsset(path);
                    importer = AssetImporter.GetAtPath(path) as TextureImporter;
                }
                if (!importer)
                    throw new FileNotFoundException($"Bastion parallax sprite did not import: {path}");
                if (SpriteImportMatches(importer))
                    continue;
                ApplySpriteImport(importer);
                importer.SaveAndReimport();
            }
        }

        private static bool SpriteImportMatches(TextureImporter importer)
        {
            var standalone = importer.GetPlatformTextureSettings("Standalone");
            return importer.textureType == TextureImporterType.Sprite
                && importer.spriteImportMode == SpriteImportMode.Single
                && Mathf.Approximately(importer.spritePixelsPerUnit, 100f)
                && importer.alphaIsTransparency
                && !importer.mipmapEnabled
                && importer.filterMode == FilterMode.Trilinear
                && importer.textureCompression == TextureImporterCompression.Uncompressed
                && importer.maxTextureSize == 8192
                && standalone.overridden
                && standalone.format == TextureImporterFormat.BC7
                && standalone.textureCompression == TextureImporterCompression.CompressedHQ
                && standalone.compressionQuality == 100
                && standalone.maxTextureSize == 8192;
        }

        private static void ApplySpriteImport(TextureImporter importer)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.alphaIsTransparency = true;
            importer.mipmapEnabled = false;
            importer.filterMode = FilterMode.Trilinear;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.maxTextureSize = 8192;
            var standalone = importer.GetPlatformTextureSettings("Standalone");
            standalone.overridden = true;
            standalone.format = TextureImporterFormat.BC7;
            standalone.textureCompression = TextureImporterCompression.CompressedHQ;
            standalone.compressionQuality = 100;
            standalone.maxTextureSize = 8192;
            importer.SetPlatformTextureSettings(standalone);
        }

        private static GameObject BuildField(JObject manifest)
        {
            var root = new GameObject(Path.GetFileNameWithoutExtension(FieldPath));
            try
            {
                var inactive = new List<GameObject>();
                foreach (var piece in manifest["formations"])
                {
                    var visual = Model((string)piece["visual"]);
                    var holder = new GameObject((string)piece["id"]);
                    holder.transform.SetParent(root.transform, false);
                    holder.transform.localPosition = Vector3Of(piece["position"]);
                    holder.transform.localRotation = Quaternion.Euler(0f, 0f, (float?)piece["rotation_z"] ?? 0f);
                    holder.transform.localScale = Vector3.one * ((float?)piece["scale"] ?? 1f);
                    Clone(visual, holder.transform);
                    if ((bool?)piece["inactive"] == true)
                        inactive.Add(holder);
                }
                DropBelowPlane(root.transform);
                foreach (var holder in inactive)
                    holder.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, FieldPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void DropBelowPlane(Transform field)
        {
            var renderers = field.GetComponentsInChildren<Renderer>();
            if (renderers.Length == 0)
                throw new System.InvalidOperationException("Bastion sector field has no renderers.");
            var minZ = renderers.Min(piece => piece.bounds.min.z);
            if (minZ >= FlyOverFloor)
                return;
            var lift = FlyOverFloor - minZ;
            foreach (Transform piece in field)
                piece.localPosition += GamePlane.Normal * lift;
        }

        private static SectorScenery BuildScenery(JObject manifest)
        {
            var scenery = AssetDatabase.LoadAssetAtPath<SectorScenery>(SceneryPath);
            if (!scenery)
            {
                var sector = AssetDatabase.LoadAssetAtPath<Sector>(SectorPath);
                if (!sector)
                    throw new FileNotFoundException($"Bastion sector is missing at {SectorPath}.");
                scenery = ScriptableObject.CreateInstance<SectorScenery>();
                scenery.tint = ColorOf(manifest["parallax_tint"]);
                scenery.haze = ColorOf(manifest["parallax_haze"]);
                scenery.localeTints = sector.Locales.Select(locale =>
                {
                    var colours = manifest["locale_tints"][locale.name];
                    if (colours is null)
                        throw new System.InvalidOperationException($"Bastion locale tint is missing {locale.name}.");
                    return new LocaleTint
                    {
                        locale = locale,
                        tint = ColorOf(colours["tint"]),
                        haze = ColorOf(colours["haze"])
                    };
                }).ToArray();
                AssetDatabase.CreateAsset(scenery, SceneryPath);
            }
            var material = AssetDatabase.LoadAssetAtPath<Material>(DistantSceneryPath);
            if (!material)
                throw new FileNotFoundException($"Bastion scenery material is missing at {DistantSceneryPath}.");
            scenery.material = material;
            scenery.rocks = AssetDatabase.FindAssets("t:Sprite", new[] { SpriteFolder })
                .Select(AssetDatabase.GUIDToAssetPath).OrderBy(path => path)
                .Select(AssetDatabase.LoadAssetAtPath<Sprite>).ToArray();
            if (scenery.rocks.Length == 0 || scenery.rocks.Any(rock => !rock))
                throw new System.InvalidOperationException($"Bastion scenery has no sprites under {SpriteFolder}.");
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
            var gate = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(ShoalGatePath));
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
                Assign(root.GetComponentInChildren<AsteroidFieldSpawner>(true), "scenery", scenery);
                Assign(root.GetComponentInChildren<PhaseSpineModule>(true), "jumpGate", gate);
                Sites(root.GetComponentInChildren<RepairStation>(true), manifest["repair_stations"].Select(Vector2Of));
                Sites(root.GetComponentInChildren<ModStation>(true),
                    new[] { Vector2Of(manifest["mod_station"]), Vector2Of(manifest["second_mod_station"]) });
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

        private static GameObject Model(string relativePath)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>($"{ArtRoot}/{relativePath}");
            if (!model) throw new FileNotFoundException($"Bastion export is missing {relativePath}.");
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
