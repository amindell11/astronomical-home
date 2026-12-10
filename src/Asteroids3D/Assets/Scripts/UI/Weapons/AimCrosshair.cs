using System;
using Combat.Weapons.Arsenal;
using Game.Player;
using Ships.Command;
using UI.Placement;
using UnityEngine;
using UnityEngine.UI;

namespace UI.Weapons
{
    public sealed class AimCrosshair : MonoBehaviour
    {
        [Tooltip("Heading dart. Rides the ship's nose line at the cursor's distance and points along the nose.")]
        [SerializeField] private RectTransform pointer;
        [Tooltip("Cursor chevron. Stays on the mouse aim point and rotates to point away from the ship.")]
        [SerializeField] private RectTransform circle;
        [Tooltip("Crosshair colour while one of the ship's wired missiles flies.")]
        [SerializeField] private Color wiredTint = new(0.35f, 0.6f, 1f, 1f);
        [Header("On-Target Lock Pulse")]
        [Tooltip("Maximum angle, in degrees, between the ship's nose and the ship-to-cursor bearing that triggers the on-target lock pulse. Sensible range is 0.5 to 5. Raising it locks earlier while the nose is still settling; lowering it demands tighter alignment before pulsing.")]
        [SerializeField, Range(0.25f, 10f)] private float lockEngageAngle = 2f;
        [Tooltip("Angle, in degrees, past which a locked crosshair releases so the next alignment can pulse again. Sensible range is 1 to 6. Raising it suppresses re-triggering during small aim jitter; lowering it re-arms sooner on quick flicks.")]
        [SerializeField, Range(0.5f, 15f)] private float lockReleaseAngle = 3f;
        [Tooltip("Peak fractional scale bump added to both crosshair glyphs when the nose locks onto the cursor. Unitless, from 0 to 0.5 (0.14 means 1.14x peak). Raising it makes the lock pop more pronounced; setting 0 disables the pulse.")]
        [SerializeField, Range(0f, 0.5f)] private float lockPulseScale = 0.14f;
        [Tooltip("Seconds the on-target scale pulse takes to settle back to 1x. Sensible range is 0.1 to 0.3. Raising it slows the settle; lowering it makes the snap crisper.")]
        [SerializeField, Range(0.05f, 0.5f)] private float lockPulseDuration = 0.18f;

        private PlayerControls controls;
        private Canvas rootCanvas;
        private RectTransform rect;
        private Graphic[] artwork;
        private Color[] artworkColors;
        private IWireReadout wire;
        private bool wiredShown;
        private IShipStatus ship;
        private Camera gameplayCamera;
        private bool focused;
        private bool locked;
        private float lockPulseAge = float.PositiveInfinity;

        private void Awake()
        {
            if (!pointer || !circle) throw new InvalidOperationException("AimCrosshair requires its pointer and circle.");
            rootCanvas = GetComponentInParent<Canvas>().rootCanvas;
            rect = (RectTransform)transform;
            artwork = GetComponentsInChildren<Graphic>(true);
            artworkColors = new Color[artwork.Length];
            for (var i = 0; i < artwork.Length; i++)
                artworkColors[i] = artwork[i].color;
            controls = new PlayerControls();
        }

        public void Initialize(IShipStatus status, Camera camera, IWeaponReadouts weapons)
        {
            ship = status ?? throw new ArgumentNullException(nameof(status));
            if (!camera) throw new ArgumentNullException(nameof(camera));
            gameplayCamera = camera;
            locked = false;
            lockPulseAge = float.PositiveInfinity;
            wire = null;
            if (weapons == null) return;
            foreach (var slot in weapons.Slots)
            foreach (var readout in weapons.Readouts(slot))
                if (readout is IWireReadout wired) wire = wired;
        }

        private void OnEnable()
        {
            controls.Flight.AimPoint.Enable();
            focused = Application.isFocused;
            locked = false;
            lockPulseAge = float.PositiveInfinity;
        }

        private void OnDisable()
        {
            controls.Flight.AimPoint.Disable();
            Cursor.visible = true;
            locked = false;
            lockPulseAge = float.PositiveInfinity;
            circle.localScale = Vector3.one;
            pointer.localScale = Vector3.one;
        }

        private void OnApplicationFocus(bool hasFocus) => focused = hasFocus;

        private void OnDestroy() => controls?.Dispose();

        private void LateUpdate()
        {
            var aim = controls.Flight.AimPoint.ReadValue<Vector2>();
            // A focused editor Game view keeps the cursor hidden over the other panels too.
            var overGame = focused && new Rect(0f, 0f, Screen.width, Screen.height).Contains(aim);
            Cursor.visible = !overGame;
            foreach (var graphic in artwork)
                graphic.enabled = overGame;
            ShowWired(wire != null && wire.WireLive);
            ScreenPin.Place(rect, rootCanvas, aim);
            var shipPosition = ship.Transform.position;
            var shipPoint = (Vector2)gameplayCamera.WorldToScreenPoint(shipPosition);
            var direction = aim - shipPoint;
            var nose = (Vector2)gameplayCamera.WorldToScreenPoint(shipPosition + ship.Transform.up) - shipPoint;
            circle.anchoredPosition = Vector2.zero;
            if (direction.sqrMagnitude > .0001f)
                circle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f);
            if (nose.sqrMagnitude > .0001f)
            {
                pointer.anchoredPosition = (shipPoint + nose.normalized * direction.magnitude - aim) / rootCanvas.scaleFactor;
                pointer.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(nose.y, nose.x) * Mathf.Rad2Deg - 90f);
            }

            if (lockPulseAge < lockPulseDuration)
                lockPulseAge += Time.unscaledDeltaTime;
            if (direction.sqrMagnitude > .0001f && nose.sqrMagnitude > .0001f)
            {
                var angle = Vector2.Angle(direction, nose);
                if (!locked && angle <= lockEngageAngle)
                {
                    locked = true;
                    lockPulseAge = 0f;
                }
                else if (locked && angle > Mathf.Max(lockReleaseAngle, lockEngageAngle))
                    locked = false;
            }

            var scaleFactor = 1f;
            if (lockPulseScale > 0f && lockPulseDuration > 0f && lockPulseAge < lockPulseDuration)
            {
                var remaining = 1f - lockPulseAge / lockPulseDuration;
                scaleFactor = 1f + lockPulseScale * remaining * remaining;
            }

            var scale = Vector3.one * scaleFactor;
            circle.localScale = scale;
            pointer.localScale = scale;
        }

        private void ShowWired(bool wired)
        {
            if (wired == wiredShown) return;
            wiredShown = wired;
            for (var i = 0; i < artwork.Length; i++)
                artwork[i].color = wired
                    ? new Color(wiredTint.r, wiredTint.g, wiredTint.b, artworkColors[i].a)
                    : artworkColors[i];
        }
    }
}