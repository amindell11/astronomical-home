using System.Collections.Generic;
using System.IO;
using System.Linq;
using Asteroids;
using Newtonsoft.Json.Linq;
using Objectives;
using Substrate;
using Substrate.Sectors.Activation;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Scenery;
using Substrate.Sectors.Elements.Stations;
using UnityEditor;
using UnityEngine;
using Utils;

namespace Substrate.Sectors
{
    /// <summary>
    /// Builds Bastion's authored field, scenery and gate from the Blender export manifest
    /// (<c>art/scenery/bastion-sector/bastion_sector_layout.json</c>), then mounts them on <c>BastionSector</c>.
    /// Formations without a solid flag are fly-over background. Depths already at or behind the fly-over floor
    /// stay authored; a nearer fly-over field is shifted back as a whole so its closest face meets that floor.
    /// Solid formations stay on the flight plane as fixed cover. A closed shield ring stands around the
    /// stronghold in two halves; each half drops when its outer pylon falls.
    /// Scenery tint, haze and locale tints are seeded from the manifest once, then tuned in the asset.
    /// </summary>
    public static class BastionSectorBuilder
    {
        private const string ArtRoot = "Assets/Visuals/Environment/Scenery/Bastion";
        internal const string FieldPath = "Assets/Prefabs/World/Bastion Sector Field.prefab";
        internal const string RingPath = "Assets/Prefabs/World/Bastion Shield Ring.prefab";
        internal const string SceneryPath = "Assets/Settings/Factions/BastionScenery.asset";
        internal const string GatePath = "Assets/Prefabs/Objectives/Bastion Jump Gate.prefab";
        internal const string SectorPath = "Assets/Prefabs/Sectors/Run/BastionSector.prefab";
        private const string ShoalGatePath = "Assets/Prefabs/Objectives/Shoal Jump Gate.prefab";
        private const string DistantSceneryPath = "Assets/Visuals/Environment/Scenery/Distant Scenery.mat";
        private const string ContourPath = "Assets/Visuals/Contours/Terrain Contour.mat";
        private const string RingMaterialPath = ArtRoot + "/Shield Ring.mat";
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
            var ring = BuildShieldRing(manifest);
            WireSector(manifest, field, scenery, gate, ring);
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
                var solids = new List<Transform>();
                var contour = ContourMaterial();
                foreach (var piece in manifest["formations"])
                {
                    var solid = (bool?)piece["solid"] == true;
                    if (solid) MakeReadable((string)piece["visual"]);
                    var visual = Model((string)piece["visual"]);
                    var holder = new GameObject((string)piece["id"]);
                    holder.transform.SetParent(root.transform, false);
                    holder.transform.localPosition = Vector3Of(piece["position"]);
                    holder.transform.localRotation = Quaternion.Euler(0f, 0f, (float?)piece["rotation_z"] ?? 0f);
                    holder.transform.localScale = Vector3.one * ((float?)piece["scale"] ?? 1f);
                    Clone(visual, holder.transform);
                    if (solid)
                    {
                        MakeSolid(holder, contour);
                        solids.Add(holder.transform);
                    }
                    if ((bool?)piece["inactive"] == true)
                        inactive.Add(holder);
                }
                DropBelowPlane(root.transform, solids);
                foreach (var holder in inactive)
                    holder.SetActive(false);
                return PrefabUtility.SaveAsPrefabAsset(root, FieldPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static void DropBelowPlane(Transform field, List<Transform> solids)
        {
            var renderers = field.GetComponentsInChildren<Renderer>()
                .Where(piece => !solids.Any(solid => piece.transform.IsChildOf(solid))).ToArray();
            if (renderers.Length == 0)
                throw new System.InvalidOperationException("Bastion sector field has no renderers.");
            var minZ = renderers.Min(piece => piece.bounds.min.z);
            if (minZ >= FlyOverFloor)
                return;
            var lift = FlyOverFloor - minZ;
            foreach (Transform piece in field)
            {
                if (solids.Contains(piece)) continue;
                piece.localPosition += GamePlane.Normal * lift;
            }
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

        private static GameObject BuildShieldRing(JObject manifest)
        {
            var stronghold = Vector2Of(manifest["stronghold"]);
            var strongpoints = manifest["strongpoints"].Select(Vector2Of).ToArray();
            var spec = manifest["shield_ring"];
            var radius = (float)spec["radius"];
            var segments = (int)spec["segments"];
            var thickness = (float)spec["thickness"];
            var height = (float)spec["height"];
            var material = RingMaterial();
            var contour = ContourMaterial();
            var root = new GameObject(Path.GetFileNameWithoutExtension(RingPath));
            try
            {
                var halves = new Transform[PhaseSpineModule.GuardedSiteCount];
                for (var i = 0; i < halves.Length; i++)
                {
                    var half = new GameObject($"Shield half {i}");
                    half.transform.SetParent(root.transform, false);
                    CoverBody(half);
                    half.AddComponent<ActivateOnToken>()
                        .Configure(PhaseSpineModule.StrongpointBroken[i], activates: false);
                    halves[i] = half.transform;
                }

                var length = 2f * radius * Mathf.Tan(Mathf.PI / segments) + thickness;
                for (var i = 0; i < segments; i++)
                {
                    var angle = i * 2f * Mathf.PI / segments;
                    var radial = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                    var center = stronghold + radius * radial;
                    var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    bar.name = $"Shield bar {i}";
                    bar.layer = LayerIds.Asteroid;
                    bar.transform.SetParent(halves[HalfFor(center, stronghold, strongpoints)], false);
                    bar.transform.localPosition = new Vector3(center.x, center.y, 0f);
                    bar.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
                    bar.transform.localScale = new Vector3(length, thickness, height);
                    bar.GetComponent<MeshRenderer>().sharedMaterial = material;
                    AddContour(bar.GetComponent<MeshFilter>(), contour);
                }

                return PrefabUtility.SaveAsPrefabAsset(root, RingPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }
        }

        private static int HalfFor(Vector2 bar, Vector2 stronghold, Vector2[] strongpoints)
        {
            var toBar = bar - stronghold;
            var first = Vector2.Angle(toBar, strongpoints[0] - stronghold);
            var second = Vector2.Angle(toBar, strongpoints[1] - stronghold);
            return first <= second ? 0 : 1;
        }

        private static void WireSector(JObject manifest, GameObject field, SectorScenery scenery, FixedJumpGate gate,
            GameObject ring) =>
            PrefabEdit.Apply(SectorPath, root =>
            {
                Mount(root.transform, field);
                Mount(root.transform, ring);
                var spine = root.GetComponentInChildren<PhaseSpineModule>(true);
                Assign(root.GetComponentInChildren<AsteroidFieldSpawner>(true), "scenery", scenery);
                Assign(spine, "jumpGate", gate);
                Sites(spine, manifest["strongpoints"].Select(Vector2Of), "strongpointOffsets");
                Assign(spine, "strongholdOffset", Vector2Of(manifest["stronghold"]));
                var sector = root.GetComponent<Sector>();
                sector.SyncManifest();
                PrefabUtility.RecordPrefabInstancePropertyModifications(sector);
                Sites(root.GetComponentInChildren<RepairStation>(true), manifest["repair_stations"].Select(Vector2Of));
                Sites(root.GetComponentInChildren<ModStation>(true),
                    new[] { Vector2Of(manifest["mod_station"]), Vector2Of(manifest["second_mod_station"]) });
                Sites(root.GetComponentInChildren<Armory>(true), new[] { Vector2Of(manifest["armory"]) });
            });

        private static void Mount(Transform root, GameObject prefab)
        {
            var mounted = root.Find(prefab.name);
            if (mounted) Object.DestroyImmediate(mounted.gameObject);
            PrefabUtility.InstantiatePrefab(prefab, root);
        }

        // FixedCover reads its mesh's vertices in the player.
        private static void MakeReadable(string relativePath)
        {
            var importer = (ModelImporter)AssetImporter.GetAtPath($"{ArtRoot}/{relativePath}");
            if (importer.isReadable) return;
            importer.isReadable = true;
            importer.SaveAndReimport();
        }

        private static void MakeSolid(GameObject holder, Material contour)
        {
            CoverBody(holder);
            foreach (var filter in holder.GetComponentsInChildren<MeshFilter>())
            {
                filter.gameObject.layer = LayerIds.Asteroid;
                var collider = filter.gameObject.AddComponent<MeshCollider>();
                collider.sharedMesh = filter.sharedMesh;
                collider.convex = true;
                var renderer = filter.GetComponent<MeshRenderer>();
                renderer.sharedMaterial = SolidPaint(renderer.sharedMaterial);
                AddContour(filter, contour);
            }
        }

        private static void CoverBody(GameObject host)
        {
            var body = host.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            host.AddComponent<FixedCover>();
        }

        private static void AddContour(MeshFilter source, Material contour)
        {
            var child = new GameObject("Outer contour");
            child.transform.SetParent(source.transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = source.sharedMesh;
            child.AddComponent<MeshRenderer>().sharedMaterial = contour;
        }

        private static Material ContourMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(ContourPath);
            if (!material) throw new FileNotFoundException($"Bastion contour material is missing at {ContourPath}.");
            return material;
        }

        private static Material SolidPaint(Material flyOver)
        {
            var path = Path.ChangeExtension(AssetDatabase.GetAssetPath(flyOver), null) + " Solid.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(flyOver);
            material.SetFloat("_ContourMaskWrite", 1f);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static Material RingMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(RingMaterialPath);
            if (material) return material;
            material = new Material(Shader.Find("Universal Render Pipeline/Unlit"));
            material.SetColor("_BaseColor", new Color(0.72f, 0.90f, 1.0f, 1f));
            AssetDatabase.CreateAsset(material, RingMaterialPath);
            return material;
        }

        private static void Assign(Object target, string property, Object value)
        {
            using var serialized = new SerializedObject(target);
            serialized.FindProperty(property).objectReferenceValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Assign(Object target, string property, Vector2 value)
        {
            using var serialized = new SerializedObject(target);
            serialized.FindProperty(property).vector2Value = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void Sites(Object target, IEnumerable<Vector2> offsets, string property = "authoredOffsets")
        {
            using var serialized = new SerializedObject(target);
            var list = serialized.FindProperty(property);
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
