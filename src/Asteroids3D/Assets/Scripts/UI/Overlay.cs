using Combat.Targeting;
using UnityEngine;
using UI.Audio;
using UI.Comms;
using UI.Elites;
using UI.Markers;
using UI.PlayerState;
using UI.PlayerState.Alerts;
using UI.Weapons;
using Combat.Weapons.Conditions;
using Game.Player;
using Substrate.Sectors.Elements.Elites;
using Substrate.Services.Objectives;
using Ships;
using Ships.Command;
using Utils;
using System;
using System.Collections.Generic;
using UI.Objectives;
using UI.Projection;
using UI.Prompts;

namespace UI
{
    [RequireComponent(typeof(Canvas))]
    public class Overlay : MonoBehaviour
    {
        [Header("Minimap")]
        [SerializeField] private RectTransform minimapRect;
        [Tooltip("The minimap's enemy-ship material; edge pointers to enemies take its colour.")]
        [SerializeField] private Material enemyMarker;
        [SerializeField] private Material textMaterial;
        [SerializeField] private AimCrosshair crosshair;
        [SerializeField] private WeaponResourceHud weaponResources;
        [SerializeField] private LockOnIndicator lockReticle;

        [Header("Typography")]
        [SerializeField] private Font labelFont;
        [SerializeField] private Font readoutFont;
        [SerializeField] private Font headingFont;
        [SerializeField] private Font timerFont;
        [Tooltip("Material the comm line draws the speaker's portrait with: the ice tint that turns the painted portrait into cool HUD light.")]
        [SerializeField] private Material portraitMaterial;

        private Canvas[] canvases;
        private CanvasGroup visibility;
        private CanvasGroup controlHints;
        private UILockOnAudio lockOnAudio;
        private UIHealthAudio healthAudio;
        private UILaserAudio laserAudio;
        private UIBoostAudio boostAudio;
        private UIMissileWarningAudio missileWarningAudio;
        private UIHudFeedbackAudio hudFeedbackAudio;
        private BoostGaugeUI boostGauge;
        private WeaponReadoutBuilder readoutBuilder;
        private ChargeTargetMarkers chargeMarkers;
        private ModRockRings rockRings;
        private Camera gameplayCamera;
        private bool visible = true;
        private ShipStatusOverlay shipStatus;
        private ObjectiveMarkers objectiveMarkers;
        private CanopyProjection projection;
        private IFlightInput flightInput;
        private string keystoneName;
        private Sprite keystoneIcon;
        private IWeaponReadouts weapons;
        private EliteReadout eliteReadout;
        private ShipUnlockBanner shipUnlock;
        private HeldModsReadout heldMods;
        private HullShieldReadout hullShield;
        private HullCriticalAlert hullCritical;

        public CommLine CommLine { get; private set; }
        public bool HoldOpeningObjective { get; set; }
        public string KeystoneName => keystoneName;

        public ObjectiveStatusReadout ObjectiveStatus { get; private set; }
        public HeldModsReadout HeldMods => heldMods;
        public Camera WorldCamera => canvases[0].worldCamera;
        public bool IsVisible => visible && visibility.alpha > 0f;

        private void Awake()
        {
            canvases = GetComponentsInChildren<Canvas>(true);
            visibility = gameObject.AddComponent<CanvasGroup>();
            controlHints = new GameObject("Control hints", typeof(RectTransform)).AddComponent<CanvasGroup>();
            controlHints.gameObject.layer = gameObject.layer;
            var hintsRect = (RectTransform)controlHints.transform;
            hintsRect.SetParent(transform, false);
            hintsRect.anchorMin = Vector2.zero;
            hintsRect.anchorMax = Vector2.one;
            hintsRect.sizeDelta = Vector2.zero;
            lockOnAudio = GetComponentInChildren<UILockOnAudio>();
            healthAudio = GetComponentInChildren<UIHealthAudio>();
            laserAudio = GetComponentInChildren<UILaserAudio>();
            boostAudio = GetComponentInChildren<UIBoostAudio>();
            missileWarningAudio = GetComponentInChildren<UIMissileWarningAudio>();
            hudFeedbackAudio = GetComponentInChildren<UIHudFeedbackAudio>();
            boostGauge = GetComponentInChildren<BoostGaugeUI>(true);
            readoutBuilder = GetComponentInChildren<WeaponReadoutBuilder>(true);
            objectiveMarkers = GetComponentInChildren<ObjectiveMarkers>(true);
            chargeMarkers = GetComponentInChildren<ChargeTargetMarkers>(true);
            rockRings = GetComponentInChildren<ModRockRings>(true);
            CommLine = CommLine.CreateRadio(transform, labelFont, textMaterial, portraitMaterial);
            if (hudFeedbackAudio) hudFeedbackAudio.BindComm(CommLine);
        }

        public void ConfigureCameras(Camera uiCamera, Camera gameplayCamera, CanopyProjection projection = null)
        {
            // GetComponentsInChildren returns self first; RequireComponent guarantees a root canvas.
            canvases[0].worldCamera = uiCamera;
            this.gameplayCamera = gameplayCamera;
            this.projection = projection;
        }

        /// <summary>
        /// Toggles every canvas under the overlay, and the world-space charge markers — nested
        /// canvases (minimap) keep rendering when only the root canvas is disabled, and disabling
        /// GameObjects would break the HUD audio binders, which unsubscribe in OnDisable and never
        /// resubscribe. The comm line keeps its own canvas, which this leaves alone.
        /// </summary>
        public void SetVisible(bool visible)
        {
            this.visible = visible;
            if (visible) SetOpacity(1f);
            else if (shipStatus) shipStatus.SetOpacity(0f);
            foreach (var c in canvases)
                c.enabled = visible;
            if (chargeMarkers)
                chargeMarkers.SetVisible(visible);
            if (rockRings)
                rockRings.gameObject.SetActive(visible && visibility.alpha > 0f);
            crosshair.gameObject.SetActive(visible && visibility.alpha > 0f);
            weaponResources.gameObject.SetActive(visible && visibility.alpha > 0f);
        }

        public void SetOpacity(float opacity, float? shipOpacity = null)
            => SetOpacity(opacity, shipOpacity ?? opacity, true);

        public void PowerOn(float progress) => SetOpacity(
            Mathf.SmoothStep(0f, 1f, (progress - .32f) / .42f),
            Mathf.SmoothStep(0f, 1f, progress / .32f), progress >= .76f);

        private void SetOpacity(float opacity, float shipOpacity, bool weaponsPowered)
        {
            visibility.alpha = opacity;
            if (chargeMarkers) chargeMarkers.SetVisible(opacity > 0f);
            if (rockRings) rockRings.gameObject.SetActive(visible && opacity > 0f);
            crosshair.gameObject.SetActive(visible && opacity > 0f);
            weaponResources.gameObject.SetActive(visible && opacity > 0f && weaponsPowered);
            if (shipStatus) shipStatus.SetOpacity(shipOpacity);
        }

        public void ShowHullGain(float amount, Vector3 worldPoint) =>
            shipStatus.ShowHullGain(amount, worldPoint);

        public void BindShips(SubscribedSet<Ship> ships, Camera worldCamera) =>
            shipStatus = ShipStatusOverlay.Create(canvases[0], ships, worldCamera, lockReticle, projection,
                labelFont, textMaterial);

        private void OnDestroy()
        {
            if (shipStatus) Destroy(shipStatus.gameObject);
        }

        public void Initialize(in HudBinding binding)
        {
            flightInput = binding.Input;
            Array.Clear(hintUsed, 0, hintUsed.Length);
            keystoneName = binding.KeystoneName;
            keystoneIcon = binding.KeystoneIcon;
            weapons = binding.Weapons;

            if (healthAudio)
                healthAudio.Initialize(binding.Damage, binding.Status.Transform);

            if (boostGauge)
                boostGauge.Initialize(binding.Status);

            if (boostAudio)
                boostAudio.Initialize(binding.Status);

            if (missileWarningAudio)
                missileWarningAudio.Initialize(binding.Status);

            if (hudFeedbackAudio)
                hudFeedbackAudio.BindWeapons(binding.Weapons);

            if (readoutBuilder)
                readoutBuilder.Build(binding.Weapons);
            crosshair.Initialize(binding.Status, gameplayCamera, binding.Weapons);
            weaponResources.Initialize(binding.Weapons, binding.KeystoneIcon);

            if (chargeMarkers)
                chargeMarkers.Initialize(binding.Weapons);

            if (rockRings)
                rockRings.Initialize(binding.Rocks, binding.Status.Transform);

            // Overheat and lock audio are single overlay-level channels; each follows the
            // first weapon (in slot order) that exposes the matching readout.
            if (laserAudio)
                laserAudio.Initialize(readoutBuilder ? readoutBuilder.FirstReadout<IHeatReadout>() : null);

            if (lockOnAudio)
                lockOnAudio.Initialize(readoutBuilder ? readoutBuilder.FirstReadout<ILockStateSource>() : null);

            if (!hullShield)
                hullShield = HullShieldReadout.Create(transform, labelFont, textMaterial, projection, () => IsVisible);
            hullShield.Initialize(binding.Damage);
            if (!hullCritical)
                hullCritical = HullCriticalAlert.Create(transform, labelFont, textMaterial, projection, () => IsVisible);
            hullCritical.Initialize(binding.Damage, binding.Status.Transform, gameplayCamera);
            if (!heldMods)
                heldMods = HeldModsReadout.Create(transform, labelFont, textMaterial, projection, () => IsVisible);
            heldMods.Initialize(binding.Mods);
        }

        public void BindObjectives(IObjectiveService objectives, Camera worldCamera, Camera minimapCamera,
            SubscribedSet<Ship> ships, Func<bool> isCloseUp = null)
        {
            if (!objectiveMarkers || !minimapRect || !enemyMarker)
                throw new InvalidOperationException(
                    $"Overlay on '{name}' needs its objective markers, minimap and enemy marker material wired.");
            objectiveMarkers.Initialize(objectives, worldCamera, minimapCamera, minimapRect, canvases[0],
                projection, () => IsVisible, chargeMarkers ? chargeMarkers.RingMaterial : null);
            FindPointers.Create(minimapRect, projection, () => IsVisible, () => HoldOpeningObjective)
                .Initialize(objectives, minimapCamera, worldCamera, canvases[0], ships, enemyMarker.color);
            ObjectiveStatus = ObjectiveStatusReadout.Create(transform, labelFont, headingFont, readoutFont,
                textMaterial, projection, () => IsVisible, isCloseUp, () => HoldOpeningObjective,
                siteIcon: objectiveMarkers.LullIcon, exitIcon: objectiveMarkers.ExitIcon,
                exitColour: objectiveMarkers.ExitColour);
            ObjectiveStatus.DockPromptVisibilityChanged += show => controlHints.alpha = show ? 0f : 1f;
            ObjectiveStatus.Initialize(objectives);
            if (hudFeedbackAudio) hudFeedbackAudio.BindObjectives(ObjectiveStatus);
            BoostReadout.Create(transform, labelFont, textMaterial, projection, () => IsVisible).Initialize(objectives);
        }

        public void BindElite(IEliteStatus elite)
        {
            if (!eliteReadout)
                eliteReadout = EliteReadout.Create(transform, labelFont, headingFont, textMaterial, projection, () => IsVisible);
            eliteReadout.Bind(elite);
        }

        public void ShowShipUnlocked(string ship)
        {
            if (!shipUnlock)
                shipUnlock = ShipUnlockBanner.Create(transform, labelFont, headingFont, textMaterial, projection, () => IsVisible);
            shipUnlock.Show(ship);
            if (hudFeedbackAudio) hudFeedbackAudio.PlayShipUnlocked();
        }

        public bool PromptsWaiting => CommLine.Speaking;

        private readonly Func<bool>[] hintUsed = new Func<bool>[Enum.GetValues(typeof(KeyHint)).Length];
        private FirstRunPrompt hint;

        public bool HintShowing => hint;

        public FirstRunPrompt ShowHint(KeyHint hint, Func<bool> dismissed) =>
            this.hint = FirstRunPrompt.Show(controlHints.transform, readoutFont, labelFont, textMaterial, hint, keystoneName, weapons,
                flightInput, dismissed, () => hint == KeyHint.Reload && PromptsWaiting, keystoneIcon);

        public bool Offers(KeyHint hint) => hint switch
        {
            KeyHint.Primary => HasSlot(WeaponSlot.Primary),
            KeyHint.Secondary => HasSlot(WeaponSlot.Secondary),
            KeyHint.Reload => MagazineLow(),
            _ => true,
        };

        public bool Used(KeyHint hint)
        {
            if (flightInput == null)
                throw new InvalidOperationException($"Overlay on '{name}' has no flight input to read.");
            var index = (int)hint;
            return (hintUsed[index] ??= FirstRunPrompt.UsedProbe(hint, flightInput))();
        }

        private bool HasSlot(WeaponSlot slot)
        {
            if (weapons == null) return false;
            for (var i = 0; i < weapons.Slots.Count; i++)
                if (weapons.Slots[i] == slot) return true;
            return false;
        }

        // Under half a magazine left.
        private bool MagazineLow()
        {
            if (!HasSlot(WeaponSlot.Primary)) return false;
            var readouts = weapons.Readouts(WeaponSlot.Primary);
            for (var i = 0; i < readouts.Count; i++)
                if (readouts[i] is IAmmoReadout ammo && ammo.Refill == Rounds.RefillMode.Magazine
                    && !ammo.IsReloading && ammo.AmmoCount * 2 < ammo.MaxAmmo)
                    return true;
            return false;
        }
    }
}
