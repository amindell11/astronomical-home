using System;
using System.Collections;
using System.Collections.Generic;
using Ships;
using Ships.Command;
using Ships.Loadout;
using UI.Comms;
using UI.Hangar.Audio;
using UI.Hangar.Displays;
using UI.Hangar.Displays.Range;
using UI.Hangar.Hologram;
using UI.Hangar.Selection;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Serialization;
using UnityEngine.UI;

namespace UI.Hangar.Hardware
{
    /// <summary>
    /// The hangar: its console world, the composite image, and the choices on its screens.
    /// The left screen shows the ship; the right screen shows and animates the selected weapon.
    /// The hologram projector is its part at the lens. An accepted Launch locks the keys and the pointer, presses the button
    /// and powers the screens down before the caller is handed the pending loadout, once. Each frame
    /// the console applies
    /// its light profile and hands its painted parts the light of its screens, hologram, Launch and
    /// overheads, which their shader sums per pixel. The six status lamps beside the screens carry
    /// no meaning; each blinks on Perlin noise in its own colour. The windshield checklist names
    /// the keys; no screen does. With tutorial prompts on, the caller is handed the bay's comm line
    /// once, shortly after the bay comes up.
    /// </summary>
    public sealed class HangarConsole : MonoBehaviour
    {
        public const float ReferenceAspect = 16f / 9f;
        public const int CompositeSortingOrder = 50;
        private const float TallerViewVerticalBias = .36f;
        private const float TallerViewOverscan = 1.01f;
        private static readonly int ConstantEmissionId = Shader.PropertyToID("_ConstantEmission");
        private static readonly int StarlightId = Shader.PropertyToID("_Starlight");
        private static readonly int EmissionStrengthId = Shader.PropertyToID("_EmissionStrength");
        private static readonly int LightResponseId = Shader.PropertyToID("_LightResponse");
        private static readonly int EmissionTintId = Shader.PropertyToID("_EmissionTint");
        private static readonly int GlowColorId = Shader.PropertyToID("_GlowColor");
        private static readonly int HangarLightPositionsId = Shader.PropertyToID("_HangarLightPositions");
        private static readonly int HangarLightColorsId = Shader.PropertyToID("_HangarLightColors");
        private static readonly int HangarLightCountId = Shader.PropertyToID("_HangarLightCount");
        private const int LightSlots = 8;
        private const float HologramLightRange = 12f;
        private const float LaunchLightRange = 6f;
        private const float OverheadLightRange = 14f;
        private const float LaunchDim = .1f;
        private const float LaunchBlinkPerSecond = 6f;
        // Neighbouring lamps sample nearby noise rows, so they sometimes blink together.
        private const float StatusLampNoiseRowSpacing = .37f;
        private const float StatusLampNoiseRowOrigin = .5f;
        private const float GreetDelaySeconds = 1.5f;

        [SerializeField] private Camera hardwareCamera;
        [SerializeField] private float referenceVerticalFov = 34.11393f;
        [SerializeField] private MeshRenderer mainScreenGlass;
        [SerializeField, Tooltip("The single right-hand glass that displays weapon details, the demo and equipped slots.")]
        private MeshRenderer weaponScreenGlass;
        [SerializeField, Tooltip("Physical PRIMARY key; selects the primary weapon slot without changing its equipped weapon.")]
        private HangarControl primaryButton;
        [SerializeField, Tooltip("Physical ORDNANCE key. Selects the ordnance slot without changing its equipped weapon.")]
        private HangarControl secondaryButton;
        [SerializeField] private HangarControl previousButton;
        [SerializeField] private HangarControl nextButton;
        [SerializeField, Tooltip("Physical left arrow by the weapon glass; cycles back through the viewed slot.")]
        private HangarControl weaponPreviousButton;
        [SerializeField, Tooltip("Physical right arrow by the weapon glass; cycles forward through the viewed slot.")]
        private HangarControl weaponNextButton;
        [SerializeField] private HangarControl launchButton;
        [SerializeField] private MeshRenderer launchLegend;
        [SerializeField] private MeshRenderer projectorLens;
        [SerializeField] private RawImage compositeImage;
        [SerializeField] private CanvasGroup checklist;
        [SerializeField] private Font commFont;
        [SerializeField] private Material commMaterial;
        [SerializeField] private HangarHologramProjector projector;
        [SerializeField] private HangarDisplay mainDisplay;
        [SerializeField, Tooltip("Render-to-texture rig for the right weapon glass, shared by its details and animation.")]
        private HangarDisplay weaponDisplay;
        [SerializeField] private HangarMainDisplayView mainView;
        [SerializeField]
        [Tooltip("Weapon details and equipped-slot tabs on the right glass. The selection follows the physical slot keys or the on-screen tabs.")]
        private HangarWeaponDisplayView weaponView;
        [SerializeField]
        [Tooltip("Animated demonstration on the right glass. Plays the shown weapon down a 60-unit range lane and clears when the slot is empty.")]
        private HangarRangeView rangeView;
        [SerializeField] private HangarDisplayProfile displayProfile;
        [SerializeField] private HangarLightProfile lightProfile;
        [SerializeField] private MeshRenderer[] paintedParts;
        [SerializeField] private MeshRenderer launchSurface;
        [SerializeField] private Vector3 hologramLightOffset;
        [SerializeField] private Vector3 launchLightOffset;
        [SerializeField] private HangarGlow[] lampGlows;
        [SerializeField] private MeshRenderer[] launchLamps;
        [SerializeField] private HangarGlow[] launchLampGlows;
        [SerializeField] private MeshRenderer[] statusLamps;
        [SerializeField] private HangarGlow[] statusLampGlows;
        [SerializeField, FormerlySerializedAs("downlightGlows")] private HangarGlow[] overheadGlows;
        [SerializeField] private HangarGlow lensGlow;

        private RenderTexture texture;
        private CommLine commLine;
        private readonly Vector3[] corners = new Vector3[4];
        private readonly List<InputAction> actions = new();
        private MaterialPropertyBlock legendBlock;
        private MaterialPropertyBlock lightBlock;
        private readonly Vector4[] hangarLightPositions = new Vector4[LightSlots];
        private readonly Vector4[] hangarLightColors = new Vector4[LightSlots];
        private Color legendLit;
        private Color launchArmed;
        private HangarConsoleRaycaster raycaster;
        private HangarAudio hangarAudio;
        private HangarSelection selection;
        private WeaponSlot lastSlot;
        private int lastStepSoundFrame = -1;
        private Action onLaunch;
        private bool launching;
        private float launchPressedAt;

        public Camera HardwareCamera => hardwareCamera;
        public MeshRenderer MainScreenGlass => mainScreenGlass;
        public MeshRenderer WeaponScreenGlass => weaponScreenGlass;
        public Transform PrimaryButton => primaryButton.transform;
        public Transform SecondaryButton => secondaryButton.transform;
        public Transform PreviousButton => previousButton.transform;
        public Transform NextButton => nextButton.transform;
        public Transform WeaponPreviousButton => weaponPreviousButton.transform;
        public Transform WeaponNextButton => weaponNextButton.transform;
        public Transform LaunchButton => launchButton.transform;
        public MeshRenderer ProjectorLens => projectorLens;
        public HangarHologramProjector Projector => projector;
        public Texture Texture => texture;
        internal RawImage CompositeImage => compositeImage;
        internal HangarDisplay MainDisplay => mainDisplay;
        internal HangarDisplay WeaponDisplay => weaponDisplay;
        internal HangarSelection Selection => selection;
        internal bool InputLocked => launching;
        internal bool LaunchLegendLit => legendBlock.GetColor(ConstantEmissionId) == legendLit;
        internal bool ChecklistShown => checklist.gameObject.activeSelf;
        internal CommLine CommLine => commLine;

        private void Awake()
        {
            if (!hardwareCamera || !mainScreenGlass || !weaponScreenGlass ||
                !primaryButton || !secondaryButton || !previousButton || !nextButton || !weaponPreviousButton ||
                !weaponNextButton || !launchButton ||
                !launchLegend || !projectorLens || !compositeImage || !checklist || !commFont || !projector ||
                !mainDisplay || !weaponDisplay || !mainView || !weaponView || !rangeView ||
                !displayProfile || !lightProfile || paintedParts == null || paintedParts.Length == 0 ||
                !launchSurface || lampGlows == null || !Wired(launchLamps, launchLampGlows) ||
                !Wired(statusLamps, statusLampGlows) || overheadGlows == null || !lensGlow.card)
                throw new InvalidOperationException(
                    "HangarConsole needs its camera, two screen glasses, controls, launch legend, displays, weapon panel, range view, display profile, light profile, projector lens, composite image, checklist, comm font, projector, painted parts, launch surface, lamp glows, launch lamps, launch lamp glows, status lamps, status lamp glows, overhead glows and lens glow.");
            var commCanvas = new GameObject("HangarCommCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
            commCanvas.transform.SetParent(transform, false);
            var canvas = commCanvas.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = CompositeSortingOrder + 2;
            var scaler = commCanvas.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(800f, 600f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0f;
            commLine = CommLine.CreateInPerson(commCanvas.transform, commFont, commMaterial);
            raycaster = GetComponent<HangarConsoleRaycaster>();
            if (!raycaster)
                throw new InvalidOperationException("HangarConsole needs its raycaster on the same object.");
            hangarAudio = GetComponent<HangarAudio>();
            if (!hangarAudio)
                throw new InvalidOperationException("HangarConsole needs its HangarAudio on the same object.");
            legendBlock = new MaterialPropertyBlock();
            lightBlock = new MaterialPropertyBlock();
            legendLit = launchLegend.sharedMaterial.GetColor(ConstantEmissionId);
            launchArmed = launchLamps[0].sharedMaterial.GetColor(ConstantEmissionId);
            LightLegend(true);
            mainDisplay.Initialize(hardwareCamera, mainScreenGlass, () => displayProfile.MainDisplay,
                () => lightProfile.MainScreenSpill, () => lightProfile.DisplayBacking);
            weaponDisplay.Initialize(hardwareCamera, weaponScreenGlass, () => displayProfile.WeaponDisplay,
                () => lightProfile.WeaponScreenSpill, () => lightProfile.DisplayBacking);
        }

        public void Show(ItemSubset offer, ShipLoadout loadout, Func<Ship, bool> earned, bool tutorial,
            Action<CommLine> greet, Action launch)
        {
            if (selection != null)
                throw new InvalidOperationException("HangarConsole.Show was called twice.");
            onLaunch = launch;
            checklist.gameObject.SetActive(tutorial);
            selection = new HangarSelection(offer, loadout, earned);
            lastSlot = selection.ShownWeaponSlot;
            commLine.Shown += hangarAudio.PlayCommMessage;
            projector.Open(offer ? offer.ships : Array.Empty<Ship>(), loadout.Ship);
            selection.ShipChanged += projector.Select;
            selection.ShipChanged += OnShipChanged;
            mainView.Bind(selection);
            weaponView.Bind(selection);
            rangeView.Bind(selection);
            previousButton.Pressed += () => selection.StepShip(-1);
            nextButton.Pressed += () => selection.StepShip(1);
            weaponPreviousButton.Pressed += () => selection.StepWeapon(-1);
            weaponNextButton.Pressed += () => selection.StepWeapon(1);
            primaryButton.Pressed += () => selection.SelectWeapon(WeaponSlot.Primary);
            secondaryButton.Pressed += () => selection.SelectWeapon(WeaponSlot.Secondary);
            launchButton.Pressed += Launch;
            selection.Changed += OnSelectionChanged;
            selection.Changed += ApplyLaunch;
            selection.OptionChanged += mainDisplay.Glitch;
            selection.OptionChanged += weaponDisplay.Glitch;
            selection.WeaponChanged += PlayStepSound;
            EnableKeys();
            ApplyLaunch();
            hangarAudio.Open();
            if (tutorial && greet != null) StartCoroutine(Greet(greet));
        }

        public void Launch()
        {
            if (selection == null)
                throw new InvalidOperationException("HangarConsole.Launch was called before Show.");
            if (launching) return;
            if (!selection.CanLaunch)
            {
                hangarAudio.PlayLaunchDenied();
                return;
            }
            launching = true;
            commLine.Clear();
            launchPressedAt = Time.unscaledTime;
            SetInputEnabled(false);
            launchButton.Move();
            hangarAudio.Launch();
            mainDisplay.PowerDown();
            weaponDisplay.PowerDown();
            StartCoroutine(HandOff());
        }

        public void SetPaused(bool paused, bool tutorial)
        {
            SetInputEnabled(!paused);
            checklist.gameObject.SetActive(tutorial);
            checklist.alpha = paused ? 0f : 1f;
            commLine.SetPaused(paused);
            // Pause can unlock the browsed ship without a selection step.
            if (!paused) selection.Refresh();
        }

        private void SetInputEnabled(bool enabled)
        {
            enabled &= !launching;
            foreach (var action in actions)
            {
                if (enabled) action.Enable();
                else action.Disable();
            }
            raycaster.enabled = enabled;
        }

        private IEnumerator Greet(Action<CommLine> greet)
        {
            var started = Time.unscaledTime;
            while (Time.unscaledTime - started < GreetDelaySeconds) yield return null;
            if (!launching) greet(commLine);
        }

        private IEnumerator HandOff()
        {
            var started = Time.unscaledTime;
            while (Time.unscaledTime - started < HangarDisplay.PowerDownSeconds)
            {
                checklist.alpha = 1f - (Time.unscaledTime - started) / HangarDisplay.PowerDownSeconds;
                yield return null;
            }
            checklist.alpha = 0f;
            onLaunch?.Invoke();
        }

        private void LateUpdate()
        {
            ApplyLight();
            compositeImage.rectTransform.GetWorldCorners(corners);
            Resize(Vector2Int.CeilToInt(corners[2] - corners[0]));
            compositeImage.texture = texture;
        }

        public void Resize(Vector2Int pixels)
        {
            var aspect = (float)pixels.x / pixels.y;
            var halfHeight = Mathf.Tan(referenceVerticalFov * Mathf.Deg2Rad * .5f);
            hardwareCamera.fieldOfView = 2f * Mathf.Atan(halfHeight *
                Mathf.Max(1f, ReferenceAspect / aspect)) * Mathf.Rad2Deg;
            var projection = Matrix4x4.Perspective(hardwareCamera.fieldOfView, aspect,
                hardwareCamera.nearClipPlane, hardwareCamera.farClipPlane);
            if (aspect < ReferenceAspect)
            {
                // Keep both finite silhouette edges beyond the frame in taller views.
                projection.m12 = -(1f - aspect / ReferenceAspect) * TallerViewVerticalBias;
                projection.m00 *= TallerViewOverscan;
                projection.m11 *= TallerViewOverscan;
            }
            hardwareCamera.projectionMatrix = projection;
            projector.Fit(hardwareCamera);
            if (texture && texture.width == pixels.x && texture.height == pixels.y) return;

            ReleaseTexture();
            texture = new RenderTexture(pixels.x, pixels.y, 24, RenderTextureFormat.ARGB32)
            {
                name = "HangarConsoleRT",
                antiAliasing = 2
            };
            hardwareCamera.targetTexture = texture;
        }

        private void ApplyLight()
        {
            var count = 0;
            count = AddLight(count, mainDisplay.Light);
            count = AddLight(count, weaponDisplay.Light);
            count = AddLight(count, new HangarLight(
                projectorLens.transform.position + hologramLightOffset,
                lightProfile.HologramSpillColor.linear * (lightProfile.HologramSpill * projector.Level),
                HologramLightRange));
            var launchScale = LaunchLegendLit ? 1f : LaunchDim;
            count = AddLight(count, new HangarLight(
                launchButton.RestPosition + launchLightOffset,
                lightProfile.LaunchSpillColor.linear * (lightProfile.LaunchSpill * launchScale),
                LaunchLightRange));
            for (var i = 0; i < overheadGlows.Length; i++)
            {
                var glow = overheadGlows[i];
                count = AddLight(count, new HangarLight(glow.card.transform.position,
                    glow.color.linear * lightProfile.OverheadLight, OverheadLightRange));
            }
            for (var i = count; i < LightSlots; i++)
            {
                hangarLightPositions[i] = Vector4.zero;
                hangarLightColors[i] = Vector4.zero;
            }

            var emission = lightProfile.EmissionStrength;
            for (var i = 0; i < paintedParts.Length; i++)
            {
                paintedParts[i].GetPropertyBlock(lightBlock);
                lightBlock.SetColor(StarlightId, lightProfile.Ambient);
                lightBlock.SetFloat(EmissionStrengthId, emission);
                lightBlock.SetFloat(LightResponseId, lightProfile.LightResponse);
                lightBlock.SetVectorArray(HangarLightPositionsId, hangarLightPositions);
                lightBlock.SetVectorArray(HangarLightColorsId, hangarLightColors);
                lightBlock.SetFloat(HangarLightCountId, count);
                paintedParts[i].SetPropertyBlock(lightBlock);
            }

            projectorLens.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(EmissionTintId, lightProfile.LensTint);
            projectorLens.SetPropertyBlock(lightBlock);
            launchSurface.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(StarlightId, lightProfile.LaunchGlow);
            lightBlock.SetFloat(EmissionStrengthId, emission);
            launchSurface.SetPropertyBlock(lightBlock);

            for (var i = 0; i < lampGlows.Length; i++)
            {
                var glow = lampGlows[i];
                var span = glow.size + Vector2.one * lightProfile.LampGlowSize;
                ApplyGlow(glow, glow.color * lightProfile.LampGlow, new Vector3(span.x, span.y, 1f));
            }
            var launchLampColor = launchArmed;
            if (launching)
            {
                var cycle = (Time.unscaledTime - launchPressedAt) * LaunchBlinkPerSecond;
                launchLampColor = cycle - Mathf.Floor(cycle) < .5f ? lightProfile.LaunchPressedColor : Color.black;
            }
            for (var i = 0; i < launchLamps.Length; i++)
                ApplyLamp(launchLamps[i], launchLampGlows[i], launchLampColor, lightProfile.LampGlow);
            var litThreshold = 1f - lightProfile.StatusLampLitShare;
            var halfStep = lightProfile.StatusLampStepWidth * .5f;
            for (var i = 0; i < statusLamps.Length; i++)
            {
                var noise = Mathf.PerlinNoise(Time.unscaledTime * lightProfile.StatusLampBlinkSpeed,
                    StatusLampNoiseRowOrigin + i * StatusLampNoiseRowSpacing);
                var lit = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(litThreshold - halfStep, litThreshold + halfStep, noise));
                var glow = statusLampGlows[i];
                ApplyLamp(statusLamps[i], glow, glow.color * (lightProfile.StatusLampBrightness * lit),
                    lightProfile.StatusLampGlow);
            }
            for (var i = 0; i < overheadGlows.Length; i++)
            {
                var glow = overheadGlows[i];
                var span = glow.size + Vector2.one * lightProfile.OverheadGlowSize;
                ApplyGlow(glow, glow.color * lightProfile.OverheadGlow, new Vector3(span.x, span.y, 1f));
            }
            ApplyGlow(lensGlow, projector.BeamColor * lightProfile.LensGlow * projector.Level,
                new Vector3(lightProfile.LensGlowSize, lightProfile.LensGlowSize * .45f, 1f));
        }

        private int AddLight(int index, HangarLight light)
        {
            hangarLightPositions[index] = new Vector4(
                light.Position.x, light.Position.y, light.Position.z, light.Range);
            hangarLightColors[index] = new Vector4(light.Color.r, light.Color.g, light.Color.b, 0f);
            return index + 1;
        }

        private void ApplyLamp(MeshRenderer lamp, HangarGlow glow, Color color, float glowBrightness)
        {
            lamp.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(ConstantEmissionId, color);
            lamp.SetPropertyBlock(lightBlock);
            var span = glow.size + Vector2.one * lightProfile.LampGlowSize;
            ApplyGlow(glow, color * glowBrightness, new Vector3(span.x, span.y, 1f));
        }

        private static bool Wired(MeshRenderer[] lamps, HangarGlow[] glows)
        {
            if (lamps == null || glows == null || lamps.Length == 0 || lamps.Length != glows.Length) return false;
            for (var i = 0; i < lamps.Length; i++)
                if (!lamps[i] || !glows[i].card) return false;
            return true;
        }

        private void ApplyGlow(HangarGlow glow, Color color, Vector3 scale)
        {
            glow.card.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(GlowColorId, color);
            glow.card.SetPropertyBlock(lightBlock);
            glow.card.transform.localScale = scale;
        }

        private void OnShipChanged(Ship _, int __) => hangarAudio.PlayHoloSwap();

        private void OnSelectionChanged()
        {
            if (selection.ShownWeaponSlot == lastSlot) return;
            lastSlot = selection.ShownWeaponSlot;
            PlayStepSound();
        }

        private void PlayStepSound()
        {
            if (lastStepSoundFrame == Time.frameCount) return;
            lastStepSoundFrame = Time.frameCount;
            hangarAudio.PlayStepButton();
        }

        private void ApplyLaunch() => LightLegend(selection.CanLaunch);

        private void LightLegend(bool lit)
        {
            legendBlock.SetColor(ConstantEmissionId, lit ? legendLit : legendLit * LaunchDim);
            launchLegend.SetPropertyBlock(legendBlock);
        }

        private void EnableKeys()
        {
            Key("PreviousShip", "<Keyboard>/leftArrow", previousButton.Press, "<Keyboard>/a");
            Key("NextShip", "<Keyboard>/rightArrow", nextButton.Press, "<Keyboard>/d");
            Key("PreviousWeapon", "<Keyboard>/q", weaponPreviousButton.Press);
            Key("NextWeapon", "<Keyboard>/e", weaponNextButton.Press);
            Key("ShowPrimary", "<Keyboard>/z", primaryButton.Press);
            Key("ShowOrdnance", "<Keyboard>/c", secondaryButton.Press);
            var launch = new InputAction("Launch", InputActionType.Button, "<Keyboard>/enter");
            launch.AddBinding("<Keyboard>/numpadEnter");
            launch.AddBinding("<Keyboard>/space");
            launch.performed += _ => launchButton.Press();
            launch.Enable();
            actions.Add(launch);
        }

        private void Key(string name, string binding, Action act, string extra = null)
        {
            var action = new InputAction(name, InputActionType.Button, binding);
            if (extra != null) action.AddBinding(extra);
            action.performed += _ => act();
            action.Enable();
            actions.Add(action);
        }

        private void OnDestroy()
        {
            if (commLine && hangarAudio) commLine.Shown -= hangarAudio.PlayCommMessage;
            for (var i = 0; i < actions.Count; i++) actions[i].Dispose();
            actions.Clear();
            ReleaseTexture();
        }

        private void ReleaseTexture()
        {
            hardwareCamera.targetTexture = null;
            if (!texture) return;
            texture.Release();
            if (Application.isPlaying) Destroy(texture);
            else DestroyImmediate(texture);
            texture = null;
        }
    }
}
