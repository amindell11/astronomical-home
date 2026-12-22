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
using UI.Hangar.Hardware.Optics;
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
    /// Z and C select the primary and secondary slots, as the on-screen tabs do. The launch key
    /// breathes green inside a lit rim while launch is available, and the control under the
    /// pointer brightens and takes an outline.
    /// The weapon label reads CHANGE PRIMARY or CHANGE SECONDARY for the shown slot.
    /// An accepted Launch locks input, presses the button and powers the screens down, then hands
    /// the caller the pending loadout once. Each frame the painted parts take the light of the
    /// screens, hologram, Launch and overheads. The six status lamps blink on Perlin noise.
    /// With tutorial prompts on, the bay's comm line is handed over once, shortly after the bay comes up.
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
        private static readonly int OutlineColorId = Shader.PropertyToID("_OutlineColor");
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
        [SerializeField, Tooltip("Physical left arrow by the ship glass. Cycles back through ships and highlights on hover.")]
        private HangarControl previousButton;
        [SerializeField, Tooltip("Physical right arrow by the ship glass. Cycles forward through ships and highlights on hover.")]
        private HangarControl nextButton;
        [SerializeField, Tooltip("Physical left arrow by the weapon glass; cycles back through the viewed slot.")]
        private HangarControl weaponPreviousButton;
        [SerializeField, Tooltip("Physical right arrow by the weapon glass; cycles forward through the viewed slot.")]
        private HangarControl weaponNextButton;
        [SerializeField, Tooltip("Physical launch button. Launches the selected loadout if available and highlights on hover.")]
        private HangarControl launchButton;
        [SerializeField, Tooltip("Painted cap of the ship-previous arrow. Faintly backlit; brightens while the pointer is over the key.")]
        private MeshRenderer previousSurface;
        [SerializeField, Tooltip("Painted cap of the ship-next arrow. Faintly backlit; brightens while the pointer is over the key.")]
        private MeshRenderer nextSurface;
        [SerializeField, Tooltip("Painted cap of the weapon-previous arrow. Faintly backlit; brightens while the pointer is over the key.")]
        private MeshRenderer weaponPreviousSurface;
        [SerializeField, Tooltip("Painted cap of the weapon-next arrow. Faintly backlit; brightens while the pointer is over the key.")]
        private MeshRenderer weaponNextSurface;
        [SerializeField, Tooltip("Backlit glyph on the ship-previous arrow. Brightens while the pointer is over the key.")]
        private MeshRenderer previousLegend;
        [SerializeField, Tooltip("Backlit glyph on the ship-next arrow. Brightens while the pointer is over the key.")]
        private MeshRenderer nextLegend;
        [SerializeField, Tooltip("Backlit glyph on the weapon-previous arrow. Brightens while the pointer is over the key.")]
        private MeshRenderer weaponPreviousLegend;
        [SerializeField, Tooltip("Backlit glyph on the weapon-next arrow. Brightens while the pointer is over the key.")]
        private MeshRenderer weaponNextLegend;
        [SerializeField, Tooltip("Inverted-hull outline around the ship-previous arrow. Shown only while the pointer is over that key and the console is live.")]
        private MeshRenderer previousOutline;
        [SerializeField, Tooltip("Inverted-hull outline around the ship-next arrow. Shown only while the pointer is over that key and the console is live.")]
        private MeshRenderer nextOutline;
        [SerializeField, Tooltip("Inverted-hull outline around the weapon-previous arrow. Shown only while the pointer is over that key and the console is live.")]
        private MeshRenderer weaponPreviousOutline;
        [SerializeField, Tooltip("Inverted-hull outline around the weapon-next arrow. Shown only while the pointer is over that key and the console is live.")]
        private MeshRenderer weaponNextOutline;
        [SerializeField, Tooltip("Rim around the launch key. Lit and breathing while launch is available, brighter under the pointer, hidden while launch is unavailable.")]
        private MeshRenderer launchRim;
        [SerializeField, Tooltip("Backlit launch glyph. Holds steady while launch is available, brightens under the pointer, and dims to 10% when launch is unavailable.")]
        private MeshRenderer launchLegend;
        [SerializeField, Tooltip("Four backlit chevrons flanking the launch glyph, two pointing inward on each side. They hold steady while launch is available, brighten under the pointer, and dim to 10% with the launch legend.")]
        private MeshRenderer[] launchChevrons;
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
        [Tooltip("Weapon details and equipped-slot tabs on the right glass. The selection follows Z and C, or the on-screen tabs.")]
        private HangarWeaponDisplayView weaponView;
        [SerializeField]
        [Tooltip("Animated demonstration on the right glass. Plays the shown weapon down a 60-unit range lane and clears when the slot is empty.")]
        private HangarRangeView rangeView;
        [SerializeField] private HangarDisplayProfile displayProfile;
        [SerializeField] private HangarLightProfile lightProfile;
        [SerializeField] private MeshRenderer[] paintedParts;
        [SerializeField, Tooltip("Painted cap of the launch button. Glows green and breathes while launch is available; dims to 10% of its rest glow otherwise.")]
        private MeshRenderer launchSurface;
        [SerializeField, Tooltip("Projected words between the weapon arrows. Reads CHANGE PRIMARY or CHANGE SECONDARY for the slot on the glass.")]
        private Text weaponProjectedLabel;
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
        private bool paused;
        private bool tutorials;
        private bool skipRequested;
        private bool projectorSoundStarted;
        private Action<CommLine> greeting;
        private InputAction skipPowerUp;
        private HangarPowerUp powerUp;
        private Text shipProjectedLabel;
        private float launchPressedAt;
        private bool launchLegendLit = true;

        public Camera HardwareCamera => hardwareCamera;
        public MeshRenderer MainScreenGlass => mainScreenGlass;
        public MeshRenderer WeaponScreenGlass => weaponScreenGlass;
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
        internal bool PoweringUp => powerUp != null;
        internal bool LaunchLegendLit => launchLegendLit;
        internal Text WeaponProjectedLabel => weaponProjectedLabel;
        internal bool ChecklistShown => checklist.gameObject.activeSelf;
        internal CommLine CommLine => commLine;

        private void Awake()
        {
            if (!hardwareCamera || !mainScreenGlass || !weaponScreenGlass ||
                !previousButton || !nextButton || !weaponPreviousButton || !weaponNextButton || !launchButton ||
                !previousSurface || !nextSurface || !weaponPreviousSurface || !weaponNextSurface ||
                !previousLegend || !nextLegend || !weaponPreviousLegend || !weaponNextLegend ||
                !previousOutline || !nextOutline || !weaponPreviousOutline || !weaponNextOutline || !launchRim ||
                !launchLegend || !Wired(launchChevrons, 4) || !projectorLens || !compositeImage || !checklist || !commFont || !projector ||
                !mainDisplay || !weaponDisplay || !mainView || !weaponView || !rangeView ||
                !displayProfile || !lightProfile || paintedParts == null || paintedParts.Length == 0 ||
                !launchSurface || !weaponProjectedLabel ||
                lampGlows == null || !Wired(launchLamps, launchLampGlows) ||
                !Wired(statusLamps, statusLampGlows) || overheadGlows == null || !lensGlow.card)
                throw new InvalidOperationException(
                    "HangarConsole needs its camera, two screen glasses, controls, arrow caps, legends and outlines, launch legend, launch chevrons, displays, weapon panel, range view, weapon label, display profile, light profile, projector lens, composite image, checklist, comm font, projector, painted parts, launch surface, lamp glows, launch lamps, launch lamp glows, status lamps, status lamp glows, overhead glows and lens glow.");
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
            mainDisplay.Initialize(hardwareCamera, mainScreenGlass, () => displayProfile.MainDisplay,
                () => lightProfile.MainScreenSpill, () => lightProfile.DisplayBacking);
            weaponDisplay.Initialize(hardwareCamera, weaponScreenGlass, () => displayProfile.WeaponDisplay,
                () => lightProfile.WeaponScreenSpill, () => lightProfile.DisplayBacking);
            foreach (var label in GetComponentsInChildren<ProjectedLabelGlow>(true))
            {
                var text = label.GetComponent<Text>();
                if (text && text != weaponProjectedLabel) shipProjectedLabel = text;
            }
        }

        public void Show(ItemSubset offer, ShipLoadout loadout, Func<Ship, bool> earned, bool tutorial,
            Action<CommLine> greet, Action launch, bool playPowerUp = false)
        {
            if (selection != null)
                throw new InvalidOperationException("HangarConsole.Show was called twice.");
            onLaunch = launch;
            tutorials = tutorial;
            greeting = greet;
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
            launchButton.Pressed += Launch;
            selection.Changed += OnSelectionChanged;
            selection.Changed += ApplyLaunch;
            selection.OptionChanged += mainDisplay.Glitch;
            selection.OptionChanged += weaponDisplay.Glitch;
            selection.WeaponChanged += PlayStepSound;
            BuildKeys();
            ApplyLaunch();
            RefreshWeaponLabel();
            hangarAudio.Open(igniteProjector: !playPowerUp);
            if (playPowerUp) BeginPowerUp();
            else OpenControls();
        }

        private void BeginPowerUp()
        {
            powerUp = new HangarPowerUp(hardwareCamera.transform, compositeImage);
            skipPowerUp = new InputAction("Skip Hangar Power-up", InputActionType.Button, "<Mouse>/leftButton");
            skipPowerUp.AddBinding("<Touchscreen>/primaryTouch/press");
            skipPowerUp.AddBinding("<Pen>/tip");
            skipPowerUp.AddBinding("<Keyboard>/enter");
            skipPowerUp.AddBinding("<Keyboard>/numpadEnter");
            skipPowerUp.AddBinding("<Keyboard>/space");
            skipPowerUp.AddBinding("<Gamepad>/buttonSouth");
            skipPowerUp.AddBinding("<Gamepad>/start");
            skipPowerUp.performed += _ => skipRequested = true;
            skipPowerUp.Enable();
            SetInputEnabled(false);
            checklist.gameObject.SetActive(false);
        }

        private void OpenControls()
        {
            SetInputEnabled(true);
            checklist.gameObject.SetActive(tutorials);
            if (tutorials && greeting != null) StartCoroutine(Greet(greeting));
            greeting = null;
        }

        public void Launch()
        {
            if (selection == null)
                throw new InvalidOperationException("HangarConsole.Launch was called before Show.");
            if (launching || PoweringUp) return;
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
            this.paused = paused;
            tutorials = tutorial;
            if (PoweringUp)
            {
                if (paused)
                {
                    skipRequested = false;
                    skipPowerUp.Disable();
                }
                else skipPowerUp.Enable();
            }
            SetInputEnabled(!paused);
            checklist.gameObject.SetActive(tutorial && !PoweringUp);
            checklist.alpha = paused ? 0f : 1f;
            // Pause can unlock the browsed ship without a selection step.
            if (!paused) selection.Refresh();
            commLine.SetPaused(paused);
        }

        private void SetInputEnabled(bool enabled)
        {
            enabled &= !launching && !PoweringUp;
            foreach (var action in actions)
            {
                if (enabled) action.Enable();
                else action.Disable();
            }
            raycaster.enabled = enabled;
            if (enabled) return;
            previousButton.ClearHover();
            nextButton.ClearHover();
            weaponPreviousButton.ClearHover();
            weaponNextButton.ClearHover();
            launchButton.ClearHover();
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
            if (PoweringUp)
            {
                if (!paused) powerUp.Advance(Time.unscaledDeltaTime);
                if (skipRequested || powerUp.Complete) FinishPowerUp();
                else ApplyPowerUp();
            }
            ApplyLight();
            compositeImage.rectTransform.GetWorldCorners(corners);
            Resize(Vector2Int.CeilToInt(corners[2] - corners[0]));
            compositeImage.texture = texture;
        }

        private void ApplyPowerUp()
        {
            mainDisplay.SetPowerUpAge(powerUp.LeftAge);
            weaponDisplay.SetPowerUpAge(powerUp.RightAge);
            if (shipProjectedLabel) shipProjectedLabel.canvasRenderer.SetAlpha(mainDisplay.PowerUpLight);
            weaponProjectedLabel.canvasRenderer.SetAlpha(weaponDisplay.PowerUpLight);
            projector.SetPowerUp(powerUp.Beam, powerUp.BeamLength, powerUp.Scan, powerUp.ScanStrength);
            if (powerUp.ProjectorIgnited && !projectorSoundStarted) StartProjectorSound();
        }

        private void StartProjectorSound()
        {
            projectorSoundStarted = true;
            hangarAudio.IgniteProjector();
        }

        private void FinishPowerUp()
        {
            powerUp.Dispose();
            powerUp = null;
            skipPowerUp.Dispose();
            skipPowerUp = null;
            mainDisplay.SetPowerUpAge(float.PositiveInfinity);
            weaponDisplay.SetPowerUpAge(float.PositiveInfinity);
            if (shipProjectedLabel) shipProjectedLabel.canvasRenderer.SetAlpha(1f);
            weaponProjectedLabel.canvasRenderer.SetAlpha(1f);
            projector.SetPowerUp(1f, 1f, 1f, 0f);
            if (!projectorSoundStarted) StartProjectorSound();
            OpenControls();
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
            powerUp?.RestorePose();
            projector.Fit(hardwareCamera);
            if (!texture || texture.width != pixels.x || texture.height != pixels.y)
            {
                ReleaseTexture();
                texture = new RenderTexture(pixels.x, pixels.y, 24, RenderTextureFormat.ARGB32)
                {
                    name = "HangarConsoleRT",
                    antiAliasing = 2
                };
                hardwareCamera.targetTexture = texture;
            }
            if (PoweringUp)
            {
                powerUp.ApplyPose();
                powerUp.ApplyComposite(hardwareCamera, projectorLens.bounds.center, overheadGlows);
            }
        }

        private void ApplyLight()
        {
            var count = 0;
            count = AddLight(count, mainDisplay.Light);
            count = AddLight(count, weaponDisplay.Light);
            var lens = powerUp?.Lens ?? projector.Level;
            count = AddLight(count, new HangarLight(
                projectorLens.transform.position + hologramLightOffset,
                lightProfile.HologramSpillColor.linear * (lightProfile.HologramSpill * lens),
                HologramLightRange));
            var launchPower = powerUp?.Launch ?? 1f;
            var launchScale = (LaunchLegendLit ? 1f : LaunchDim) * launchPower;
            count = AddLight(count, new HangarLight(
                launchButton.RestPosition + launchLightOffset,
                lightProfile.LaunchSpillColor.linear * (lightProfile.LaunchSpill * launchScale),
                LaunchLightRange));
            for (var i = 0; i < overheadGlows.Length; i++)
            {
                var glow = overheadGlows[i];
                count = AddLight(count, new HangarLight(glow.card.transform.position,
                    glow.color.linear * (lightProfile.OverheadLight * (powerUp?.Overhead(i) ?? 1f)),
                    OverheadLightRange));
            }
            for (var i = count; i < LightSlots; i++)
            {
                hangarLightPositions[i] = Vector4.zero;
                hangarLightColors[i] = Vector4.zero;
            }

            var emission = lightProfile.EmissionStrength;
            var ambient = lightProfile.Ambient * (powerUp?.Ambient ?? 1f);
            var instrument = powerUp?.Instrument ?? 1f;
            for (var i = 0; i < paintedParts.Length; i++)
            {
                paintedParts[i].GetPropertyBlock(lightBlock);
                lightBlock.SetColor(StarlightId, ambient);
                lightBlock.SetFloat(EmissionStrengthId, emission * instrument);
                lightBlock.SetFloat(LightResponseId, lightProfile.LightResponse);
                lightBlock.SetVectorArray(HangarLightPositionsId, hangarLightPositions);
                lightBlock.SetVectorArray(HangarLightColorsId, hangarLightColors);
                lightBlock.SetFloat(HangarLightCountId, count);
                paintedParts[i].SetPropertyBlock(lightBlock);
            }

            projectorLens.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(EmissionTintId, lightProfile.LensTint);
            if (PoweringUp) lightBlock.SetFloat(EmissionStrengthId, emission * lens);
            projectorLens.SetPropertyBlock(lightBlock);

            var leftArrow = powerUp?.Arrow(0) ?? 1f;
            var rightArrow = powerUp?.Arrow(1) ?? 1f;
            ApplyArrow(previousSurface, previousLegend, previousOutline, previousButton, leftArrow);
            ApplyArrow(nextSurface, nextLegend, nextOutline, nextButton, leftArrow);
            ApplyArrow(weaponPreviousSurface, weaponPreviousLegend, weaponPreviousOutline, weaponPreviousButton, rightArrow);
            ApplyArrow(weaponNextSurface, weaponNextLegend, weaponNextOutline, weaponNextButton, rightArrow);
            ApplyLaunchGlow(emission, launchPower);

            for (var i = 0; i < lampGlows.Length; i++)
            {
                var glow = lampGlows[i];
                var span = glow.size + Vector2.one * lightProfile.LampGlowSize;
                ApplyGlow(glow, glow.color * (lightProfile.LampGlow * instrument), new Vector3(span.x, span.y, 1f));
            }
            var launchLampColor = launchArmed * launchPower;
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
                lit = powerUp?.Status(i, lit) ?? lit;
                var glow = statusLampGlows[i];
                ApplyLamp(statusLamps[i], glow, glow.color * (lightProfile.StatusLampBrightness * lit),
                    lightProfile.StatusLampGlow);
            }
            for (var i = 0; i < overheadGlows.Length; i++)
            {
                var glow = overheadGlows[i];
                var span = glow.size + Vector2.one * lightProfile.OverheadGlowSize;
                ApplyGlow(glow, glow.color * (lightProfile.OverheadGlow * (powerUp?.Overhead(i) ?? 1f)),
                    new Vector3(span.x, span.y, 1f));
            }
            ApplyGlow(lensGlow, projector.BeamColor * lightProfile.LensGlow * lens,
                new Vector3(lightProfile.LensGlowSize, lightProfile.LensGlowSize * .45f, 1f));
        }

        private void ApplyArrow(MeshRenderer cap, MeshRenderer legend, MeshRenderer outline, HangarControl control, float power)
        {
            var hovered = control.Hovered;
            cap.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(ConstantEmissionId,
                lightProfile.ButtonTint * (power * (lightProfile.ButtonGlow + (hovered ? lightProfile.ButtonHoverGlow : 0f))));
            cap.SetPropertyBlock(lightBlock);

            legend.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(ConstantEmissionId, legendLit * (power * (hovered ? 1.35f : 1f)));
            legend.SetPropertyBlock(lightBlock);

            var show = hovered && !launching;
            outline.gameObject.SetActive(show);
            if (!show) return;
            outline.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(OutlineColorId, lightProfile.ButtonHoverOutlineColor);
            outline.SetPropertyBlock(lightBlock);
        }

        private void ApplyLaunchGlow(float emission, float power)
        {
            var hovered = launchButton.Hovered;
            var breath = 1f + lightProfile.LaunchPulseDepth *
                (Mathf.Sin(Time.unscaledTime * lightProfile.LaunchPulseSpeed) * .5f);
            float bodyScale;
            float legendScale;
            bool rimLit;
            Color rimColor;
            if (!launchLegendLit)
            {
                bodyScale = LaunchDim;
                legendScale = LaunchDim;
                rimLit = false;
                rimColor = lightProfile.LaunchRimColor;
            }
            else if (launching)
            {
                bodyScale = 1f;
                legendScale = 1f;
                rimLit = true;
                rimColor = lightProfile.LaunchRimColor;
            }
            else
            {
                bodyScale = breath + (hovered ? lightProfile.LaunchHoverBoost : 0f);
                legendScale = hovered ? 1.25f : 1f;
                rimLit = true;
                rimColor = hovered ? lightProfile.LaunchHoverRimColor : lightProfile.LaunchRimColor * breath;
            }

            launchSurface.GetPropertyBlock(lightBlock);
            lightBlock.SetFloat(EmissionStrengthId, emission * power);
            lightBlock.SetColor(StarlightId, lightProfile.LaunchGlow * (bodyScale * power));
            launchSurface.SetPropertyBlock(lightBlock);
            legendBlock.SetColor(ConstantEmissionId, legendLit * (legendScale * power));
            launchLegend.SetPropertyBlock(legendBlock);
            for (var i = 0; i < launchChevrons.Length; i++)
                launchChevrons[i].SetPropertyBlock(legendBlock);
            launchRim.gameObject.SetActive(rimLit && power > 0f);
            if (!rimLit || power <= 0f) return;
            launchRim.GetPropertyBlock(lightBlock);
            lightBlock.SetColor(OutlineColorId, rimColor * power);
            launchRim.SetPropertyBlock(lightBlock);
        }

        internal GameObject LaunchRim => launchRim.gameObject;

        internal GameObject HoverOutlineFor(Transform control)
        {
            if (control == previousButton.transform) return previousOutline.gameObject;
            if (control == nextButton.transform) return nextOutline.gameObject;
            if (control == weaponPreviousButton.transform) return weaponPreviousOutline.gameObject;
            if (control == weaponNextButton.transform) return weaponNextOutline.gameObject;
            throw new ArgumentOutOfRangeException(nameof(control), "No hover outline for this control.");
        }

        private void RefreshWeaponLabel()
        {
            weaponProjectedLabel.text = selection.ShownWeaponSlot == WeaponSlot.Secondary
                ? "CHANGE SECONDARY"
                : "CHANGE PRIMARY";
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

        private static bool Wired(MeshRenderer[] renderers, int count)
        {
            if (renderers == null || renderers.Length != count) return false;
            for (var i = 0; i < renderers.Length; i++)
                if (!renderers[i]) return false;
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
            RefreshWeaponLabel();
            PlayStepSound();
        }

        private void PlayStepSound()
        {
            if (lastStepSoundFrame == Time.frameCount) return;
            lastStepSoundFrame = Time.frameCount;
            hangarAudio.PlayStepButton();
        }

        private void ApplyLaunch() => launchLegendLit = selection.CanLaunch;

        private void BuildKeys()
        {
            Key("PreviousShip", "<Keyboard>/leftArrow", previousButton.Press, "<Keyboard>/a");
            Key("NextShip", "<Keyboard>/rightArrow", nextButton.Press, "<Keyboard>/d");
            Key("PreviousWeapon", "<Keyboard>/q", weaponPreviousButton.Press);
            Key("NextWeapon", "<Keyboard>/e", weaponNextButton.Press);
            Key("ShowPrimary", "<Keyboard>/z", () => selection.SelectWeapon(WeaponSlot.Primary));
            Key("ShowOrdnance", "<Keyboard>/c", () => selection.SelectWeapon(WeaponSlot.Secondary));
            var launch = new InputAction("Launch", InputActionType.Button, "<Keyboard>/enter");
            launch.AddBinding("<Keyboard>/numpadEnter");
            launch.AddBinding("<Keyboard>/space");
            launch.performed += _ => launchButton.Press();
            actions.Add(launch);
        }

        private void Key(string name, string binding, Action act, string extra = null)
        {
            var action = new InputAction(name, InputActionType.Button, binding);
            if (extra != null) action.AddBinding(extra);
            action.performed += _ => act();
            actions.Add(action);
        }

        private void OnDestroy()
        {
            skipPowerUp?.Dispose();
            powerUp?.Dispose();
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
