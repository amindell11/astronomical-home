using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Asteroids;
using Asteroids.Fragnetics;
using Asteroids.Spawning;
using Combat.Weapons.Arsenal;
using Ships.Loadout;
using UnityEditor;
using UnityEngine;
using UI.Audio;
using UI.Hangar.Audio;
using UI.Hangar.Displays;
using UI.Hangar.Displays.Range;
using UI.Hangar.Hologram;
using UI.Hangar.Hardware.Optics;
using UI.Projection;
using UI.Screens;
using Substrate.Sectors.Factions;
using UnityEngine.Rendering;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace UI.Hangar.Hardware
{
    public static class HangarConsoleBuilder
    {
        public const string VisualsPath = "Assets/Visuals/Hangar/Console";
        public const string PrefabPath = "Assets/Prefabs/UI/HangarConsole.prefab";
        private const string ProjectorPath = "Assets/Prefabs/UI/HangarProjector.prefab";
        private const float PixelsPerUnit = 200f;
        internal const string RangeFactionPath = "Assets/Settings/Factions/Shoal.asset";
        internal const string RangeRockPath =
            "Assets/Visuals/Vfx/LayeredExplosion/Prefabs/FragmentingDrawnAsteroid.prefab";
        internal const string RangeSpawnPath = "Assets/Settings/Asteroids/SpawnSettings.asset";
        internal const string RangeFragPath = "Assets/Settings/Asteroids/FragSettings.asset";
        internal const string RangeChasePath = "Assets/Settings/Ships/Engines/Default_Engine.asset";
        internal const string RangePursuerPath = "Assets/Prefabs/Weapons/Lasers.prefab";
        private const string LabelFontPath = "Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf";
        private const string TitleFontPath = "Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf";
        private const string CanopyTextMaterialGuid = "9b40b60b37593de4bb769186332c3e17";

        [MenuItem("Tools/Hangar/Rebuild console hardware")]
        public static void Rebuild()
        {
            ShipSilhouettes.BakeHangar();
            var manifestPath = Path.GetFullPath(Path.Combine(Application.dataPath,
                "../../../art/environments/hangar-console/console-export.json"));
            var manifest = JsonUtility.FromJson<ExportManifest>(File.ReadAllText(manifestPath));
            var authored = manifest.camera;
            foreach (var filename in new[] { "ConsolePaint", "ConsoleEmission", "WindowEtching" })
            {
                var path = $"{VisualsPath}/{filename}.png";
                AssetDatabase.ImportAsset(path);
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = filename != "WindowEtching";
                importer.alphaSource = TextureImporterAlphaSource.None;
                importer.mipmapEnabled = true;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.anisoLevel = 4;
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.maxTextureSize = filename == "ConsolePaint" ? 8192 : 4096;
                importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
            }
            var modelPath = VisualsPath + "/Console.fbx";
            AssetDatabase.ImportAsset(modelPath);
            var modelImporter = (ModelImporter)AssetImporter.GetAtPath(modelPath);
            modelImporter.materialImportMode = ModelImporterMaterialImportMode.None;
            modelImporter.importCameras = false;
            modelImporter.importLights = false;
            modelImporter.importAnimation = false;
            modelImporter.isReadable = true;
            modelImporter.SaveAndReimport();

            var root = new GameObject("HangarConsole");
            root.SetActive(false);
            try
            {
                var console = root.AddComponent<HangarConsole>();
                var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(modelPath));
                PrefabUtility.UnpackPrefabInstance(model, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                model.transform.SetParent(root.transform, false);
                model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var glassPath = VisualsPath + "/ViewportGlass.fbx";
                AssetDatabase.ImportAsset(glassPath);
                var glass = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(glassPath));
                glass.transform.SetParent(root.transform, false);
                glass.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var windowMaterial = ShaderMaterial("WindowEtching", "Hangar/WindowEtching");
                windowMaterial.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(VisualsPath + "/WindowEtching.png"));
                glass.GetComponentInChildren<MeshRenderer>().sharedMaterial = windowMaterial;
                var paint = Material("ConsolePaint", "ConsolePaint", "ConsoleEmission");
                paint.SetColor("_Starlight", new Color(.18f, .20f, .24f).gamma);
                var main = Glass("MainScreenGlass");
                var weapon = Glass("WeaponScreenGlass");
                var parts = model.GetComponentsInChildren<MeshRenderer>().ToDictionary(renderer => renderer.name);
                var glassMaterials = new Dictionary<string, Material>
                {
                    { "MainScreenGlass", main },
                    { "WeaponScreenGlass", weapon },
                };
                foreach (var renderer in parts.Values)
                {
                    renderer.sharedMaterial = glassMaterials.TryGetValue(renderer.name, out var glassMaterial)
                        ? glassMaterial : paint;
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = false;
                }
                var launchMaterial = ShaderMaterial("LaunchButton", "Hangar/ConsolePaint");
                launchMaterial.SetTexture("_BaseMap", paint.GetTexture("_BaseMap"));
                launchMaterial.SetTexture("_EmissionMap", paint.GetTexture("_EmissionMap"));
                launchMaterial.SetFloat("_LightResponse", 0f);
                launchMaterial.SetFloat("_RecolorStrength", 1f);
                launchMaterial.SetColor("_RecolorTint", new Color(.05f, .45f, .22f));
                EditorUtility.SetDirty(launchMaterial);
                parts["LaunchButton"].sharedMaterial = launchMaterial;
                var legend = SelfLit("LaunchLegend", new Color(.82f, .90f, 1f));
                foreach (var control in new[] { "Launch", "Previous", "Next", "WeaponPrevious", "WeaponNext" })
                {
                    parts[control + "Legend"].sharedMaterial = legend;
                    parts[control + "Legend"].transform.SetParent(parts[control + "Button"].transform, true);
                }
                // Legend mesh local +X points screen left, so +X next-chevrons point inward.
                var launchLegend = parts["LaunchLegend"].transform;
                var nextMesh = parts["NextLegend"].GetComponent<MeshFilter>().sharedMesh;
                var previousMesh = parts["PreviousLegend"].GetComponent<MeshFilter>().sharedMesh;
                var launchChevrons = new[]
                {
                    Chevron(launchLegend, "LaunchChevronNextInner", nextMesh, legend, .68f),
                    Chevron(launchLegend, "LaunchChevronNextOuter", nextMesh, legend, .80f),
                    Chevron(launchLegend, "LaunchChevronPreviousInner", previousMesh, legend, -.68f),
                    Chevron(launchLegend, "LaunchChevronPreviousOuter", previousMesh, legend, -.80f)
                };
                parts["PrimaryLegend"].gameObject.SetActive(false);
                parts["SecondaryLegend"].gameObject.SetActive(false);
                var launchLamps = LampParts(parts, new[] { "LaunchLampLeft", "LaunchLampRight" },
                    SelfLit("LaunchLamp", new Color(.10f, 1f, .30f)));
                var statusLamps = LampParts(parts, Enumerable.Range(1, 6).Select(i => "StatusLamp" + i).ToArray(),
                    SelfLit("StatusLamp", Color.black));

                var cameraObject = new GameObject("HardwareCamera");
                cameraObject.transform.SetParent(root.transform, false);
                cameraObject.transform.localPosition = ToUnity(authored.position);
                cameraObject.transform.localRotation = Quaternion.LookRotation(ToUnity(authored.forward), ToUnity(authored.up));
                var camera = cameraObject.AddComponent<Camera>();
                camera.clearFlags = CameraClearFlags.SolidColor;
                camera.backgroundColor = Color.clear;
                camera.cullingMask = 1 << 5;
                camera.nearClipPlane = .1f;
                camera.farClipPlane = 60f;
                camera.fieldOfView = authored.verticalFieldOfView;
                camera.allowHDR = false;
                camera.allowMSAA = true;
                camera.useOcclusionCulling = false;
                camera.enabled = true;
                var emitter = SelfLit("LabelEmitter", new Color(.40f, .73f, 1f));
                parts["ShipLabelEmitter"].sharedMaterial = emitter;
                parts["WeaponLabelEmitter"].sharedMaterial = emitter;
                var weaponLabel = ProjectedLabels(root.transform, parts, camera);
                var composite = new GameObject("Composite", typeof(RectTransform), typeof(Canvas));
                composite.transform.SetParent(root.transform, false);
                var canvas = composite.GetComponent<Canvas>();
                canvas.renderMode = RenderMode.ScreenSpaceOverlay;
                canvas.sortingOrder = HangarConsole.CompositeSortingOrder;
                var imageObject = new GameObject("CompositeImage", typeof(RectTransform), typeof(RawImage));
                imageObject.transform.SetParent(composite.transform, false);
                var image = imageObject.GetComponent<RawImage>();
                var rect = image.rectTransform;
                rect.anchorMin = Vector2.zero;
                rect.anchorMax = Vector2.one;
                rect.offsetMin = rect.offsetMax = Vector2.zero;
                image.raycastTarget = false;
                image.material = ShaderMaterial("ConsoleComposite", "Hangar/ConsoleComposite");
                var checklist = Checklist(root.transform);

                var lens = parts["ProjectorLens"].transform;
                var projectorObject = (GameObject)PrefabUtility.InstantiatePrefab(
                    AssetDatabase.LoadAssetAtPath<GameObject>(ProjectorPath));
                projectorObject.transform.SetParent(root.transform, false);
                projectorObject.transform.position = lens.position;
                projectorObject.transform.rotation = camera.transform.rotation;

                var feature = CanopyFeature();
                var mainView = HangarDisplayBuilder.BuildMain(root.transform, new Vector3(0f, -300f, 0f),
                    Resolution(manifest, "MainScreenGlass"), new Rect(0f, 0f, 1f, 1f), feature);
                var weaponView = HangarDisplayBuilder.BuildWeapon(root.transform,
                    new Vector3(400f, -300f, 0f), Resolution(manifest, "WeaponScreenGlass"),
                    new Rect(0f, 0f, 1f, 1f), feature, RangeLook());
                var rangeView = weaponView.GetComponent<HangarRangeView>();
                var weaponDisplay = weaponView.GetComponent<HangarDisplay>();
                PlaceLight(mainView.GetComponent<HangarDisplay>(), 1.4f, 8f);
                PlaceLight(weaponDisplay, .5f, 4f);
                var previous = Control(parts["PreviousButton"], AuthoredUp(parts["PreviousButton"]), .28f, camera);
                var next = Control(parts["NextButton"], AuthoredUp(parts["NextButton"]), .28f, camera);
                var launch = Control(parts["LaunchButton"], AuthoredUp(parts["LaunchButton"]), .35f, camera);
                var weaponPrevious = Control(parts["WeaponPreviousButton"],
                    AuthoredUp(parts["WeaponPreviousButton"]), .28f, camera);
                var weaponNext = Control(parts["WeaponNextButton"],
                    AuthoredUp(parts["WeaponNextButton"]), .28f, camera);
                var outlineMaterial = ShaderMaterial("ButtonOutline", "Hangar/ButtonOutline");
                var previousOutline = HoverOutline(parts["PreviousButton"], outlineMaterial);
                var nextOutline = HoverOutline(parts["NextButton"], outlineMaterial);
                var weaponPreviousOutline = HoverOutline(parts["WeaponPreviousButton"], outlineMaterial);
                var weaponNextOutline = HoverOutline(parts["WeaponNextButton"], outlineMaterial);
                var rimMesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{VisualsPath}/LaunchRim.asset");
                if (!rimMesh) throw new InvalidOperationException("Launch needs its open LaunchRim mesh.");
                var launchRim = Outline(parts["LaunchButton"], outlineMaterial, rimMesh);
                root.AddComponent<HangarConsoleRaycaster>();
                ConfigureAudio(root);

                var glows = new GameObject("Glows");
                glows.transform.SetParent(root.transform, false);
                var glowMaterial = ShaderMaterial("ConsoleGlow", "Hangar/ConsoleGlow");
                var quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var bodyLamps = new List<ExportLamp>(manifest.lamps);
                var launchEntries = TakeLamps(bodyLamps, "Left Launch armed red lens", "Right Launch armed red lens");
                for (var i = 0; i < launchEntries.Length; i++)
                    launchEntries[i].color = new[] { .10f, 1f, .30f };
                var statusEntries = TakeLamps(bodyLamps,
                    "Left status 1 green lens", "Left status 2 green lens", "Left status 3 amber lens",
                    "Right status 1 green lens", "Right status 2 green lens", "Right status 3 amber lens");
                var lampGlows = GlowCards(glows.transform, bodyLamps.ToArray(), quad, glowMaterial, camera);
                var launchLampGlows = GlowCards(glows.transform, launchEntries, quad, glowMaterial, camera);
                var statusLampGlows = GlowCards(glows.transform, statusEntries, quad, glowMaterial, camera);
                if (manifest.downlights == null || manifest.downlights.Length > 2)
                    throw new InvalidOperationException(
                        "console-export.json lists " +
                        (manifest.downlights == null ? "no downlights" : manifest.downlights.Length + " downlights") +
                        "; the console lights two overheads.");
                var overheadGlows = GlowCards(glows.transform, manifest.downlights, quad, glowMaterial, camera);
                var lensGlow = GlowCard(glows.transform, "ProjectorLens glow", lens.position,
                    new Color(.45f, .9f, 1f), Vector2.zero, quad, glowMaterial, camera, 1.6f);

                foreach (var child in root.GetComponentsInChildren<Transform>(true))
                    child.gameObject.layer = 5;

                var data = new SerializedObject(console);
                data.FindProperty("hardwareCamera").objectReferenceValue = camera;
                data.FindProperty("referenceVerticalFov").floatValue = authored.verticalFieldOfView;
                foreach (var name in new[]
                         {
                             "MainScreenGlass", "WeaponScreenGlass",
                             "ProjectorLens"
                         })
                    data.FindProperty(char.ToLowerInvariant(name[0]) + name.Substring(1)).objectReferenceValue = parts[name];
                data.FindProperty("previousButton").objectReferenceValue = previous;
                data.FindProperty("nextButton").objectReferenceValue = next;
                data.FindProperty("weaponPreviousButton").objectReferenceValue = weaponPrevious;
                data.FindProperty("weaponNextButton").objectReferenceValue = weaponNext;
                data.FindProperty("launchButton").objectReferenceValue = launch;
                data.FindProperty("previousSurface").objectReferenceValue = parts["PreviousButton"];
                data.FindProperty("nextSurface").objectReferenceValue = parts["NextButton"];
                data.FindProperty("weaponPreviousSurface").objectReferenceValue = parts["WeaponPreviousButton"];
                data.FindProperty("weaponNextSurface").objectReferenceValue = parts["WeaponNextButton"];
                data.FindProperty("previousLegend").objectReferenceValue = parts["PreviousLegend"];
                data.FindProperty("nextLegend").objectReferenceValue = parts["NextLegend"];
                data.FindProperty("weaponPreviousLegend").objectReferenceValue = parts["WeaponPreviousLegend"];
                data.FindProperty("weaponNextLegend").objectReferenceValue = parts["WeaponNextLegend"];
                data.FindProperty("previousOutline").objectReferenceValue = previousOutline;
                data.FindProperty("nextOutline").objectReferenceValue = nextOutline;
                data.FindProperty("weaponPreviousOutline").objectReferenceValue = weaponPreviousOutline;
                data.FindProperty("weaponNextOutline").objectReferenceValue = weaponNextOutline;
                data.FindProperty("launchRim").objectReferenceValue = launchRim;
                data.FindProperty("launchLegend").objectReferenceValue = parts["LaunchLegend"];
                AssignRenderers(data.FindProperty("launchChevrons"), launchChevrons);
                data.FindProperty("weaponProjectedLabel").objectReferenceValue = weaponLabel;
                data.FindProperty("compositeImage").objectReferenceValue = image;
                data.FindProperty("checklist").objectReferenceValue = checklist;
                data.FindProperty("commFont").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Font>(LabelFontPath);
                data.FindProperty("commMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>(
                    AssetDatabase.GUIDToAssetPath(CanopyTextMaterialGuid));
                data.FindProperty("projector").objectReferenceValue = projectorObject.GetComponent<HangarHologramProjector>();
                data.FindProperty("mainDisplay").objectReferenceValue = mainView.GetComponent<HangarDisplay>();
                data.FindProperty("weaponDisplay").objectReferenceValue = weaponDisplay;
                data.FindProperty("mainView").objectReferenceValue = mainView;
                data.FindProperty("weaponView").objectReferenceValue = weaponView;
                data.FindProperty("rangeView").objectReferenceValue = rangeView;
                data.FindProperty("displayProfile").objectReferenceValue = DisplayProfile();
                data.FindProperty("lightProfile").objectReferenceValue = LightProfile();
                var painted = parts.Values.Where(renderer => renderer.sharedMaterial == paint && renderer.gameObject.activeSelf).ToArray();
                var paintedProperty = data.FindProperty("paintedParts");
                paintedProperty.arraySize = painted.Length;
                for (var i = 0; i < painted.Length; i++)
                    paintedProperty.GetArrayElementAtIndex(i).objectReferenceValue = painted[i];
                data.FindProperty("launchSurface").objectReferenceValue = parts["LaunchButton"];
                data.FindProperty("hologramLightOffset").vector3Value = new Vector3(.05f, 2.774f, -.21f);
                data.FindProperty("launchLightOffset").vector3Value = new Vector3(.026f, 2.971f, -.081f);
                AssignGlows(data.FindProperty("lampGlows"), lampGlows);
                AssignRenderers(data.FindProperty("launchLamps"), launchLamps);
                AssignGlows(data.FindProperty("launchLampGlows"), launchLampGlows);
                AssignRenderers(data.FindProperty("statusLamps"), statusLamps);
                AssignGlows(data.FindProperty("statusLampGlows"), statusLampGlows);
                AssignGlows(data.FindProperty("overheadGlows"), overheadGlows);
                AssignGlow(data.FindProperty("lensGlow"), lensGlow);
                data.ApplyModifiedPropertiesWithoutUndo();
                root.SetActive(true);
                foreach (var display in root.GetComponentsInChildren<HangarDisplay>(true))
                    display.DisplayCamera.targetTexture = null;
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                Object.DestroyImmediate(root);
            }

            AssetDatabase.SaveAssets();
        }

        [MenuItem("Tools/Hangar/Wire console audio")]
        public static void WireAudio()
        {
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                ConfigureAudio(root);
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(root);
            }
            AssetDatabase.SaveAssets();
        }

        private static Text ProjectedLabels(
            Transform parent, Dictionary<string, MeshRenderer> parts, Camera camera)
        {
            var letters = ShaderMaterial("ProjectedLabel", "Hangar/ProjectedLabel");
            var fan = ShaderMaterial("ProjectedLabelFan", "Hangar/ProjectedLabel");
            fan.SetFloat("_Fan", 1f);
            EditorUtility.SetDirty(fan);
            var halo = ShaderMaterial("ProjectedLabelEmitterHalo", "Hangar/ProjectedLabel");
            halo.SetFloat("_Fan", 2f);
            EditorUtility.SetDirty(halo);
            var font = Require<Font>(TitleFontPath);
            const int fontSize = 80;
            font.RequestCharactersInTexture("CHANGE SHIPRMYCOND", fontSize);
            if (!font.GetCharacterInfo('H', out var cap, fontSize))
                throw new InvalidOperationException("The projected label font has no capital H.");

            Text weaponLabel = null;
            foreach (var (name, value, measure, previous, next) in new (string, string, string, string, string)[]
                     {
                         ("Ship", "CHANGE SHIP", "CHANGE SHIP", "PreviousButton", "NextButton"),
                         ("Weapon", "CHANGE PRIMARY", "CHANGE SECONDARY", "WeaponPreviousButton", "WeaponNextButton")
                     })
            {
                var source = parts[name + "LabelEmitter"];
                var slit = source.transform.position;
                var across = Vector3.ProjectOnPlane(parts[next].transform.position - parts[previous].transform.position,
                    camera.transform.forward).normalized;
                if (Vector3.Dot(across, camera.transform.right) < 0f) across = -across;
                var up = Vector3.Cross(camera.transform.forward, across);
                var point = camera.WorldToViewportPoint(slit);
                var location = camera.ViewportToWorldPoint(new Vector3(point.x, point.y + 22f / 1080f, point.z - .26f));

                var width = 0f;
                foreach (var character in measure)
                {
                    if (!font.GetCharacterInfo(character, out var glyph, fontSize))
                        throw new InvalidOperationException($"The projected label font has no glyph '{character}'.");
                    width += glyph.advance;
                }
                var scale = Mathf.Min(.11f / (cap.maxY - cap.minY), 1.3f / width);
                var canvas = new GameObject(name + "ProjectedLabel", typeof(RectTransform), typeof(Canvas));
                var frame = (RectTransform)canvas.transform;
                frame.SetParent(parent, false);
                frame.position = location;
                frame.rotation = Quaternion.LookRotation(camera.transform.forward, up);
                frame.sizeDelta = new Vector2(width + 32f, fontSize * 2f);
                frame.localScale = Vector3.one * scale;
                var surface = canvas.GetComponent<Canvas>();
                surface.renderMode = RenderMode.WorldSpace;
                surface.worldCamera = camera;

                var text = new GameObject("Glyphs", typeof(RectTransform), typeof(Text)).GetComponent<Text>();
                text.rectTransform.SetParent(frame, false);
                text.rectTransform.anchorMin = Vector2.zero;
                text.rectTransform.anchorMax = Vector2.one;
                text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
                text.font = font;
                text.fontSize = fontSize;
                text.alignment = TextAnchor.MiddleCenter;
                text.alignByGeometry = true;
                text.horizontalOverflow = HorizontalWrapMode.Overflow;
                text.verticalOverflow = VerticalWrapMode.Overflow;
                text.color = new Color(.78f, .92f, 1f, 1f);
                text.material = letters;
                text.raycastTarget = false;
                text.text = value;
                text.gameObject.AddComponent<ProjectedLabelGlow>();

                var foot = slit + (camera.transform.position - slit).normalized * .014f;
                var head = location - up * .055f;
                var direction = head - foot;
                var planeRight = Vector3.ProjectOnPlane(across, direction).normalized;
                var beam = new GameObject(name + "LabelFan");
                beam.transform.SetParent(parent, false);
                beam.transform.position = (foot + head) * .5f;
                beam.transform.rotation = Quaternion.LookRotation(Vector3.Cross(planeRight, direction), direction);
                beam.transform.localScale = new Vector3(width * scale, direction.magnitude, 1f);
                beam.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var renderer = beam.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = fan;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;

                var glow = new GameObject(name + "LabelEmitterHalo");
                glow.transform.SetParent(parent, false);
                glow.transform.position = foot + (camera.transform.position - foot).normalized * .015f;
                glow.transform.rotation = frame.rotation;
                glow.transform.localScale = new Vector3(.48f, .16f, 1f);
                glow.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var glowRenderer = glow.AddComponent<MeshRenderer>();
                glowRenderer.sharedMaterial = halo;
                glowRenderer.shadowCastingMode = ShadowCastingMode.Off;
                glowRenderer.receiveShadows = false;
                if (name != "Weapon") continue;
                weaponLabel = text;
            }

            return weaponLabel;
        }

        private static MeshRenderer Chevron(Transform parent, string name, Mesh mesh, Material material, float x)
        {
            var chevron = new GameObject(name);
            chevron.layer = parent.gameObject.layer;
            chevron.transform.SetParent(parent, false);
            chevron.transform.localRotation = Quaternion.identity;
            chevron.transform.localScale = Vector3.one;
            chevron.transform.localPosition = new Vector3(x, .005f, 0f);
            chevron.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = chevron.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return renderer;
        }

        private static MeshRenderer HoverOutline(MeshRenderer button, Material material)
        {
            const float pad = .028f;
            var mesh = button.GetComponent<MeshFilter>().sharedMesh;
            var bounds = mesh.bounds;
            var size = bounds.size;
            var scaleY = Mathf.Min(1.06f, (size.y + 2f * pad) / size.y);
            var scale = new Vector3(
                (size.x + 2f * pad) / size.x,
                scaleY,
                (size.z + 2f * pad) / size.z);
            var renderer = Outline(button, material, mesh);
            renderer.transform.localScale = scale;
            renderer.transform.localPosition = Vector3.Scale(bounds.center, Vector3.one - scale);
            return renderer;
        }

        private static MeshRenderer Outline(MeshRenderer button, Material material, Mesh mesh)
        {
            var outline = new GameObject("HoverOutline");
            outline.layer = 5;
            outline.transform.SetParent(button.transform, false);
            outline.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = outline.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            outline.SetActive(false);
            return renderer;
        }

        private static void ConfigureAudio(GameObject root)
        {
            var audio = root.GetComponent<HangarAudio>();
            if (!audio) audio = root.AddComponent<HangarAudio>();
            var guids = UIAudioWirer.LoadFmodGuids();
            var data = new SerializedObject(audio);
            UIAudioWirer.AssignEvent(data.FindProperty("ambienceEvent"), "event:/Hangar/Ambience", guids);
            UIAudioWirer.AssignEvent(data.FindProperty("holoAmbienceEvent"), "event:/Hangar/HoloAmbience", guids);
            UIAudioWirer.AssignEvent(data.FindProperty("holoSwapEvent"), "event:/Hangar/HoloSwap", guids);
            UIAudioWirer.AssignEvent(data.FindProperty("launchButtonEvent"), "event:/Hangar/LaunchButton", guids);
            UIAudioWirer.AssignEvent(data.FindProperty("launchDeniedEvent"), "event:/Hangar/LaunchDenied", guids);
            UIAudioWirer.AssignEvent(data.FindProperty("stepButtonEvent"), "event:/Hangar/StepButton", guids);
            UIAudioWirer.AssignEvent(data.FindProperty("commMessageEvent"), "event:/HUD/CommMessage", guids);
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // Scaled like the flight HUD's canvas so the bay's comm line keeps the HUD comm line's look.
        private static CanvasGroup Checklist(Transform root)
        {
            var go = new GameObject("Checklist", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(root, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = HangarConsole.CompositeSortingOrder + 1;
            var scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(800f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            var group = go.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            var titles = AssetDatabase.LoadAssetAtPath<Font>(TitleFontPath);
            var labels = AssetDatabase.LoadAssetAtPath<Font>(LabelFontPath);
            ChecklistLine(go.transform, "Heading", "PRE-LAUNCH CHECK", titles, 11, Color.white, 40f, 16f);
            var rule = (RectTransform)new GameObject("Rule", typeof(RectTransform), typeof(Image)).transform;
            rule.SetParent(go.transform, false);
            rule.anchorMin = rule.anchorMax = rule.pivot = new Vector2(.5f, 1f);
            rule.anchoredPosition = new Vector2(0f, -58f);
            rule.sizeDelta = new Vector2(150f, .75f);
            var ruleImage = rule.GetComponent<Image>();
            ruleImage.color = new Color(1f, 1f, 1f, .42f);
            ruleImage.raycastTarget = false;
            ChecklistLine(go.transform, "Steps", "SELECT HULL AND WEAPONS LOADOUT", labels, 9, Color.white, 61f, 14f);
            ChecklistLine(go.transform, "Keys", "A / D or \u2039 \u203a: ship    Q / E: weapon    Z / C: slot", labels, 8,
                new Color(1f, 1f, 1f, .58f), 74f, 12f);
            go.SetActive(false);
            return group;
        }

        private static void ChecklistLine(Transform parent, string name, string value, Font font, int size, Color color,
            float top, float height)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform), typeof(Text)).transform;
            rect.SetParent(parent, false);
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(0f, -top);
            rect.sizeDelta = new Vector2(500f, height);
            var text = rect.GetComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.text = value;
        }

        private static Vector2Int Resolution(ExportManifest manifest, string glassName)
        {
            var glass = ExportedGlass(manifest, glassName);
            return new Vector2Int(Mathf.RoundToInt(glass.width * PixelsPerUnit),
                Mathf.RoundToInt(glass.height * PixelsPerUnit));
        }

        private static ExportScreenGlass ExportedGlass(ExportManifest manifest, string glassName)
        {
            if (manifest.screenGlasses != null)
                for (var i = 0; i < manifest.screenGlasses.Length; i++)
                {
                    var entry = manifest.screenGlasses[i];
                    if (entry.name == glassName) return entry;
                }
            throw new InvalidOperationException($"The hangar console export names no screen glass '{glassName}'.");
        }

        private static MeshRenderer[] LampParts(Dictionary<string, MeshRenderer> parts, string[] names, Material material)
        {
            var lamps = new MeshRenderer[names.Length];
            for (var i = 0; i < names.Length; i++)
            {
                if (!parts.TryGetValue(names[i], out lamps[i]))
                    throw new InvalidOperationException($"The hangar console model names no part '{names[i]}'.");
                lamps[i].sharedMaterial = material;
            }
            return lamps;
        }

        // Removes the named lamps from the pool, in the order given.
        private static ExportLamp[] TakeLamps(List<ExportLamp> pool, params string[] names)
        {
            var taken = new ExportLamp[names.Length];
            for (var i = 0; i < names.Length; i++)
            {
                var index = pool.FindIndex(lamp => lamp.name == names[i]);
                if (index < 0)
                    throw new InvalidOperationException($"console-export.json names no lamp '{names[i]}'.");
                taken[i] = pool[index];
                pool.RemoveAt(index);
            }
            return taken;
        }

        private static void AssignRenderers(SerializedProperty property, MeshRenderer[] renderers)
        {
            property.arraySize = renderers.Length;
            for (var i = 0; i < renderers.Length; i++)
                property.GetArrayElementAtIndex(i).objectReferenceValue = renderers[i];
        }

        private static Material SelfLit(string name, Color lit)
        {
            var material = ShaderMaterial(name, "Hangar/ConsolePaint");
            material.SetTexture("_EmissionMap", null);
            material.SetColor("_Starlight", Color.black);
            material.SetFloat("_LightResponse", 0f);
            material.SetColor("_ConstantEmission", lit);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material Glass(string name)
        {
            var material = ShaderMaterial(name, "Hangar/ConsolePaint");
            material.SetTexture("_BaseMap", null);
            material.SetTexture("_EmissionMap", null);
            material.SetColor("_Starlight", Color.black);
            material.SetFloat("_LightResponse", 0f);
            material.SetColor("_EmissionTint", new Color(.90f, .95f, 1f));
            material.SetFloat("_EmissionStrength", 1f);
            material.SetFloat("_UseEmissionAlpha", 0f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static RangeLook RangeLook()
        {
            const string path = "Assets/Settings/UI/HangarRangeLook.asset";
            var look = AssetDatabase.LoadAssetAtPath<RangeLook>(path);
            if (!look)
            {
                look = ScriptableObject.CreateInstance<RangeLook>();
                AssetDatabase.CreateAsset(look, path);
            }

            AssignStaging(look);
            return look;
        }

        private static void AssignStaging(RangeLook look)
        {
            var data = new SerializedObject(look);
            data.FindProperty("stagingFaction").objectReferenceValue = Require<Faction>(RangeFactionPath);
            data.FindProperty("rockDamage").objectReferenceValue = RequireRock();
            data.FindProperty("rockSpawn").objectReferenceValue = Require<AsteroidSpawnSettings>(RangeSpawnPath);
            data.FindProperty("rockFrag").objectReferenceValue = Require<AsteroidFragSettings>(RangeFragPath);
            data.FindProperty("chaseEngine").objectReferenceValue = Require<EngineModule>(RangeChasePath);
            data.FindProperty("pursuerGun").objectReferenceValue = RequirePursuer();
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Lasers RequirePursuer()
        {
            var prefab = Require<GameObject>(RangePursuerPath);
            var gun = prefab.GetComponent<Lasers>();
            if (!gun)
                throw new InvalidOperationException($"{RangePursuerPath} has no {nameof(Lasers)}.");
            return gun;
        }

        private static AsteroidDamage RequireRock()
        {
            var prefab = Require<GameObject>(RangeRockPath);
            var damage = prefab.GetComponent<AsteroidDamage>();
            if (!damage)
                throw new InvalidOperationException($"{RangeRockPath} has no {nameof(AsteroidDamage)}.");
            return damage;
        }

        private static T Require<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (!asset)
                throw new InvalidOperationException($"Hangar range look needs {path}.");
            return asset;
        }

        private static HangarDisplayProfile DisplayProfile()
        {
            const string path = "Assets/Settings/UI/HangarDisplayProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<HangarDisplayProfile>(path);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<HangarDisplayProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static HangarLightProfile LightProfile()
        {
            const string path = "Assets/Settings/UI/HangarLightProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<HangarLightProfile>(path);
            if (profile) return profile;
            profile = ScriptableObject.CreateInstance<HangarLightProfile>();
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }

        private static Object CanopyFeature()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ProjectorPath);
            var image = prefab.GetComponentInChildren<CanopyImage>(true);
            var feature = new SerializedObject(image).FindProperty("feature").objectReferenceValue;
            if (!feature)
                throw new InvalidOperationException("The hangar projector's canopy image has no feature.");
            return feature;
        }

        private static HangarControl Control(MeshRenderer part, Vector3 axis, float travelShare, Camera camera)
        {
            var control = part.gameObject.AddComponent<HangarControl>();
            var inward = Vector3.Dot(part.transform.TransformDirection(axis), camera.transform.forward) >= 0f ? axis : -axis;
            var extent = Vector3.Dot(Vector3.Scale(part.GetComponent<MeshFilter>().sharedMesh.bounds.size, inward), inward);
            var data = new SerializedObject(control);
            data.FindProperty("pressAxis").vector3Value = inward;
            data.FindProperty("travel").floatValue = Mathf.Abs(extent) * travelShare;
            data.ApplyModifiedPropertiesWithoutUndo();
            return control;
        }

        // The keycap faces prove that the export preserved the control's local up axis.
        private static Vector3 AuthoredUp(MeshRenderer part)
        {
            var mesh = part.GetComponent<MeshFilter>().sharedMesh;
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var capArea = new float[3];
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var cross = Vector3.Cross(vertices[triangles[i + 1]] - vertices[triangles[i]],
                    vertices[triangles[i + 2]] - vertices[triangles[i]]);
                var area = cross.magnitude;
                if (area <= 0f) continue;
                var normal = cross / area;
                for (var axis = 0; axis < 3; axis++)
                    if (Mathf.Abs(normal[axis]) > .99f) capArea[axis] += area;
            }
            if (capArea[1] <= capArea[0] || capArea[1] <= capArea[2])
                throw new InvalidOperationException($"{part.name}'s caps do not face its up axis; the export's pivot frame changed.");
            return Vector3.up;
        }

        private static void PlaceLight(HangarDisplay display, float distance, float range)
        {
            var data = new SerializedObject(display);
            data.FindProperty("lightDistance").floatValue = distance;
            data.FindProperty("lightRange").floatValue = range;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Material Material(string name, string paint, string emission)
        {
            var material = ShaderMaterial(name, "Hangar/ConsolePaint");
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{VisualsPath}/{paint}.png"));
            material.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{VisualsPath}/{emission}.png"));
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material ShaderMaterial(string name, string shader)
        {
            var path = $"{VisualsPath}/{name}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material) return material;
            material = new Material(Shader.Find(shader)) { name = name };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static HangarGlow[] GlowCards(Transform parent, ExportLamp[] entries, Mesh mesh,
            Material material, Camera camera)
        {
            var cards = new HangarGlow[entries.Length];
            for (var i = 0; i < entries.Length; i++)
            {
                var entry = entries[i];
                var rgb = entry.color;
                cards[i] = GlowCard(parent, entry.name + " glow", ToUnity(entry.position),
                    new Color(rgb[0], rgb[1], rgb[2]), FaceSize(entry), mesh, material, camera, .04f);
            }
            return cards;
        }

        private static HangarGlow GlowCard(Transform parent, string name, Vector3 position, Color color, Vector2 size,
            Mesh mesh, Material material, Camera camera, float push)
        {
            var card = new GameObject(name);
            card.transform.SetParent(parent, false);
            card.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = card.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            card.transform.localPosition = position + (camera.transform.localPosition - position).normalized * push;
            card.transform.rotation = camera.transform.rotation;
            return new HangarGlow { card = renderer, color = color, size = size };
        }

        private static Vector2 FaceSize(ExportLamp entry)
        {
            var size = entry.size;
            if (size == null || size.Length != 3)
                throw new InvalidOperationException($"console-export.json names no size for '{entry.name}'.");
            var span = new[] { size[0], size[1], size[2] };
            Array.Sort(span);
            return new Vector2(span[2], span[1]);
        }

        private static void AssignGlows(SerializedProperty property, HangarGlow[] cards)
        {
            property.arraySize = cards.Length;
            for (var i = 0; i < cards.Length; i++)
                AssignGlow(property.GetArrayElementAtIndex(i), cards[i]);
        }

        private static void AssignGlow(SerializedProperty element, HangarGlow glow)
        {
            element.FindPropertyRelative("card").objectReferenceValue = glow.card;
            element.FindPropertyRelative("color").colorValue = glow.color;
            element.FindPropertyRelative("size").vector2Value = glow.size;
        }

        private static Vector3 ToUnity(float[] value) => new(value[0], value[2], value[1]);

        [Serializable]
        private sealed class ExportManifest
        {
            public ExportCamera camera;
            public ExportScreenGlass[] screenGlasses;
            public ExportLamp[] lamps;
            public ExportLamp[] downlights;
        }

        [Serializable]
        private sealed class ExportLamp
        {
            public string name;
            public float[] position;
            public float[] color;
            public float[] size;
        }

        [Serializable]
        private sealed class ExportScreenGlass
        {
            public string name;
            public float width;
            public float height;
            public ExportContent content;
        }

        [Serializable]
        private sealed class ExportContent
        {
            public float left, right, bottom, top;
        }

        [Serializable]
        private sealed class ExportCamera
        {
            public float[] position;
            public float[] forward;
            public float[] up;
            public float verticalFieldOfView;
        }
    }
}
