using System;
using System.Collections.Generic;
using Substrate;
using Substrate.Services.Locales;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Dev
{
    internal sealed class SoftSceneryTrial : MonoBehaviour
    {
        private const string SolidBowName = "Bastioned Bow · solid";
        private const string ContourShader = "Astronomical/Drawn/Contour";
        private static readonly Vector3 CopyOffset = new(-2f, 15f, 0f);
        private static readonly Color LitShadow = new(0.80f, 0.80f, 0.88f);
        private static readonly int ShadowColor = Shader.PropertyToID("_ShadowColor");
        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static readonly int ContourMaskWrite = Shader.PropertyToID("_ContourMaskWrite");
        private static readonly int RadiusWidthCap = Shader.PropertyToID("_RadiusWidthCap");
        private static readonly int ContourPixels = Shader.PropertyToID("_ContourPixels");
        private static readonly int ContourMinimum = Shader.PropertyToID("_ContourMinimum");

        private readonly Dictionary<GameObject, int> originalLayers = new();
        private readonly List<GameObject> destroyedObjects = new();
        private readonly HashSet<Camera> widenedCameras = new();
        private readonly Dictionary<Material, Color> originalShadows = new();
        private readonly Dictionary<Material, Vector3> originalContours = new();
        private readonly List<Material> copyMaterials = new();

        private Func<string> localeName;
        private GameObject copyHolder;
        private bool on = true;
        private bool fullOutline = true;
        private bool panelVisible = true;
        private float softness = 2.6f;
        private float rockLight = 0.5f;
        private float nextSweep;
        private int lastFlyOverCount = -1;

        internal static void Create(Transform parent, Func<string> localeName)
        {
            var root = new GameObject("Soft Scenery Trial");
            root.transform.SetParent(parent, false);
            root.AddComponent<SoftSceneryTrial>().localeName = localeName;
        }

        private void Update()
        {
            var keyboard = Keyboard.current;
            if (Application.isFocused && keyboard != null)
            {
                if (keyboard.f8Key.wasPressedThisFrame) panelVisible = !panelVisible;
                var nextSoftness = softness;
                var nextLight = rockLight;
                if (keyboard.leftBracketKey.wasPressedThisFrame) nextSoftness -= 0.4f;
                if (keyboard.rightBracketKey.wasPressedThisFrame) nextSoftness += 0.4f;
                if (keyboard.semicolonKey.wasPressedThisFrame) nextLight -= 0.1f;
                if (keyboard.quoteKey.wasPressedThisFrame) nextLight += 0.1f;
                SetLook(Mathf.Clamp(nextSoftness, 0f, 8f), Mathf.Clamp01(nextLight),
                    fullOutline ^ keyboard.oKey.wasPressedThisFrame, on ^ keyboard.backslashKey.wasPressedThisFrame);
            }

            if (Time.unscaledTime >= nextSweep) Sweep();
        }

        private void SetLook(float nextSoftness, float nextLight, bool nextOutline, bool nextOn)
        {
            if (nextSoftness == softness && nextLight == rockLight && nextOutline == fullOutline && nextOn == on) return;
            softness = nextSoftness;
            rockLight = nextLight;
            fullOutline = nextOutline;
            on = nextOn;
            Sweep();
        }

        private void Sweep()
        {
            nextSweep = Time.unscaledTime + 0.5f;
            if (!copyHolder)
            {
                DestroyCopyMaterials();
                TryMakeCopy();
            }

            SceneryBlur.Separate = on;
            SceneryBlur.Pixels = softness;
            if (!on) RestoreLayers();
            foreach (var entry in originalLayers)
                if (!entry.Key) destroyedObjects.Add(entry.Key);
            foreach (var target in destroyedObjects) originalLayers.Remove(target);
            destroyedObjects.Clear();

            widenedCameras.RemoveWhere(camera => !camera);
            var worldMask = LayerIds.Mask(0, LayerIds.Sky);
            var flyOverMask = 1 << LayerIds.FlyOver;
            foreach (var camera in FindObjectsByType<Camera>(FindObjectsSortMode.None))
            {
                if (!on || !camera.enabled || (camera.cullingMask & worldMask) != worldMask ||
                    (camera.cullingMask & flyOverMask) != 0) continue;
                widenedCameras.Add(camera);
                camera.cullingMask |= flyOverMask;
            }

            var flyOverCount = 0;
            foreach (var renderer in FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                var target = renderer.gameObject;
                if ((renderer is MeshRenderer || renderer is SpriteRenderer) && on &&
                    target.layer != LayerIds.Sky && renderer.bounds.min.z >= 4.5f &&
                    InWreckField(target.transform))
                {
                    originalLayers.TryAdd(target, target.layer);
                    target.layer = LayerIds.FlyOver;
                }

                if (target.layer == LayerIds.FlyOver && (renderer is MeshRenderer || renderer is SpriteRenderer))
                    flyOverCount++;

                if (!on) continue;
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material) continue;
                    if (renderer is MeshRenderer && target.layer == LayerIds.Asteroid && material.HasProperty(ShadowColor))
                        originalShadows.TryAdd(material, material.GetColor(ShadowColor));
                    if (IsContour(material) && material.GetFloat(RadiusWidthCap) > 0f)
                        originalContours.TryAdd(material, new Vector3(material.GetFloat(RadiusWidthCap),
                            material.GetFloat(ContourPixels), material.GetFloat(ContourMinimum)));
                }
            }

            ApplyMaterials();
            if (!on) RemoveCameraBits();
            if (flyOverCount == lastFlyOverCount) return;
            lastFlyOverCount = flyOverCount;
            Debug.Log($"[SoftSceneryTrial] fly-over renderers: {flyOverCount}");
        }

        private void TryMakeCopy()
        {
            Transform solid = null;
            foreach (var candidate in FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (candidate.name != SolidBowName) continue;
                if (!solid || candidate.GetSiblingIndex() < solid.GetSiblingIndex()) solid = candidate;
            }
            if (!solid) return;

            copyHolder = new GameObject("Bastioned Bow · fly-over holder");
            copyHolder.SetActive(false);
            copyHolder.transform.SetParent(solid.parent, false);
            var copy = Instantiate(solid.gameObject, copyHolder.transform, false);
            copy.name = "Bastioned Bow · fly-over";

            foreach (var behaviour in copy.GetComponentsInChildren<MonoBehaviour>(true))
                if (behaviour) DestroyImmediate(behaviour);
            foreach (var collider in copy.GetComponentsInChildren<Collider>(true))
                DestroyImmediate(collider);
            foreach (var body in copy.GetComponentsInChildren<Rigidbody>(true))
                DestroyImmediate(body);

            foreach (var renderer in copy.GetComponentsInChildren<Renderer>(true))
                if (renderer && Array.Exists(renderer.sharedMaterials, IsContour)) DestroyImmediate(renderer.gameObject);

            var renderers = copy.GetComponentsInChildren<Renderer>(true);
            foreach (var renderer in renderers)
            {
                var materials = renderer.sharedMaterials;
                for (var i = 0; i < materials.Length; i++)
                {
                    var shared = materials[i];
                    if (!shared) continue;
                    var material = new Material(shared);
                    copyMaterials.Add(material);
                    materials[i] = material;

                    if (originalShadows.TryGetValue(shared, out var shadow)) material.SetColor(ShadowColor, shadow);
                    if (material.HasProperty(BaseColor))
                    {
                        var color = material.GetColor(BaseColor);
                        material.SetColor(BaseColor, new Color(color.r * 0.62f, color.g * 0.62f, color.b * 0.62f, color.a));
                    }
                    if (material.HasProperty(ContourMaskWrite)) material.SetFloat(ContourMaskWrite, 0f);
                }
                renderer.sharedMaterials = materials;
            }

            copyHolder.SetActive(true);
            var hasBounds = false;
            var bounds = new Bounds();
            foreach (var renderer in copy.GetComponentsInChildren<Renderer>())
            {
                if (hasBounds) bounds.Encapsulate(renderer.bounds);
                else bounds = renderer.bounds;
                hasBounds = true;
            }

            if (!hasBounds) return;
            copy.transform.position += CopyOffset + (6.5f - bounds.min.z) * Vector3.forward;
        }

        // Stations spin through the scenery depth, so only the authored wreck field qualifies.
        private static bool InWreckField(Transform target)
        {
            for (; target; target = target.parent)
                if (target.name.Contains("Wreck Field")) return true;
            return false;
        }

        private static bool IsContour(Material material) => material && material.shader.name == ContourShader;

        private void ApplyMaterials()
        {
            foreach (var entry in originalShadows)
                if (entry.Key) entry.Key.SetColor(ShadowColor, on ? Color.Lerp(entry.Value, LitShadow, rockLight) : entry.Value);

            foreach (var entry in originalContours)
            {
                if (!entry.Key) continue;
                var values = on && fullOutline ? new Vector3(0f, 2.4f, 1f) : entry.Value;
                entry.Key.SetFloat(RadiusWidthCap, values.x);
                entry.Key.SetFloat(ContourPixels, values.y);
                entry.Key.SetFloat(ContourMinimum, values.z);
            }
        }

        private void RestoreLayers()
        {
            foreach (var entry in originalLayers)
                if (entry.Key) entry.Key.layer = entry.Value;
            originalLayers.Clear();
        }

        private void RemoveCameraBits()
        {
            var flyOverMask = 1 << LayerIds.FlyOver;
            foreach (var camera in widenedCameras)
                if (camera) camera.cullingMask &= ~flyOverMask;
            widenedCameras.Clear();
        }

        private void DestroyCopyMaterials()
        {
            foreach (var material in copyMaterials)
            {
                originalShadows.Remove(material);
                Destroy(material);
            }
            copyMaterials.Clear();
        }

        private void OnDestroy()
        {
            on = false;
            ApplyMaterials();
            RestoreLayers();
            RemoveCameraBits();
            if (copyHolder) Destroy(copyHolder);
            DestroyCopyMaterials();
            SceneryBlur.Separate = false;
            SceneryBlur.Pixels = 0f;
        }

        private void OnGUI()
        {
            if (!panelVisible) return;

            var previousMatrix = GUI.matrix;
            var scale = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.Scale(Vector3.one * scale);
            GUILayout.BeginArea(new Rect(Screen.width / scale - 432f, 12f, 420f, 240f), GUI.skin.box);
            GUILayout.Label("Soft scenery trial");
            var locale = localeName();
            if (!string.IsNullOrEmpty(locale)) GUILayout.Label(locale);
            GUILayout.Label($"Scenery softness  {softness:0.0}");
            var nextSoftness = GUILayout.HorizontalSlider(softness, 0f, 8f);
            GUILayout.Label($"Rock dark-side light  {rockLight:0.0}");
            var nextLight = GUILayout.HorizontalSlider(rockLight, 0f, 1f);
            var nextOutline = GUILayout.Toggle(fullOutline, "Full rock outline");
            var nextOn = GUILayout.Toggle(on, "Trial look on (off = today)");
            GUILayout.Label(@"[ ] Softness   ; ' Light   O Outline   \ Trial   F8 Panel");
            GUILayout.EndArea();
            GUI.matrix = previousMatrix;

            SetLook(nextSoftness, nextLight, nextOutline, nextOn);
        }
    }
}

