using System;
using Cameras;
using Ships;
using Substrate;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using UnityEngine;

namespace Game.Travel
{
    /// <summary>
    /// Owns the persistent ship from an accepted jump until arrival or cancellation.
    /// The host loads locales and runs the recap while this component keeps travel moving.
    /// The physical departure stays visible before blending into the shared jump presentation.
    /// </summary>
    public sealed class SectorJumpFlight : MonoBehaviour
    {
        private Ship ship;
        private PlayerRig rig;
        private IUnitService units;
        private ObserverCam observer;
        private SectorJumpProfile profile;
        private SectorJumpPassage passage;
        private SectorJumpMotion motion;
        private SectorJumpPresentation presentation;
        private SectorJumpFeature feature;
        private bool flightEnabled;
        private bool movementEnabled;
        private bool observerEnabled;
        private bool[] colliderEnabled;
        private RigidbodyInterpolation interpolation;
        private float linearDamping;
        private float speedLimit;
        private Vector3 startPosition;
        private Vector3 startVelocity;
        private Vector3 startCamera;
        private Vector3 arrivalPosition;
        private float priorInvulnerability;
        private float committedAt;
        private float elapsed;
        private float held;
        private bool resumed;
        private bool transferred;
        private bool released;

        public SectorJumpState State { get; private set; }
        public bool Holding => !resumed && elapsed >= passage.HoldStartsAt;
        public bool Complete => resumed && elapsed >= passage.DurationWithHold(held);

        public static SectorJumpFlight Begin(Transform parent, PlayerRig rig, IUnitService units,
            ObserverCam observer, SectorJumpProfile feel, SectorJumpFeature jumpFeature, float heading)
        {
            if (!feel || !jumpFeature)
                throw new ArgumentException("Jump travel needs a feel profile and jump feature.");
            if (!(feel.departureDistance >= 0f) || !(feel.arrivalSpeedFraction >= 0f) ||
                !(feel.arrivalSpeedFraction <= 1f) || !(feel.worldBlendDuration > 0f))
                throw new ArgumentException("Jump flight handoff settings are outside their supported ranges.");
            var root = new GameObject("Sector jump flight");
            root.transform.SetParent(parent, false);
            var flight = root.AddComponent<SectorJumpFlight>();
            flight.Initialize(rig, units, observer, feel, jumpFeature, heading);
            return flight;
        }

        private void Initialize(PlayerRig playerRig, IUnitService unitService, ObserverCam camera,
            SectorJumpProfile feel, SectorJumpFeature jumpFeature, float heading)
        {
            rig = playerRig;
            ship = rig.Player;
            units = unitService;
            observer = camera;
            feature = jumpFeature;
            profile = Instantiate(feel);
            var startingHeading = Vector3.SignedAngle(GamePlane.Forward,
                Vector3.ProjectOnPlane(ship.transform.up, GamePlane.Normal), GamePlane.Normal);
            passage = new SectorJumpPassage(profile, startingHeading, heading);
            motion = new SectorJumpMotion(profile, ship.MaxSpeed);
            startPosition = ship.Body.position;
            startVelocity = ship.Body.linearVelocity;
            startCamera = observer.transform.position;
            flightEnabled = ship.Flight.enabled;
            movementEnabled = ship.Movement.enabled;
            observerEnabled = observer.enabled;
            interpolation = ship.Body.interpolation;
            linearDamping = ship.Body.linearDamping;
            speedLimit = ship.Body.maxLinearVelocity;
            priorInvulnerability = ship.Damage.IsInvulnerable ? ship.Damage.InvulTimeLeft : 0f;
            committedAt = Time.fixedTime;
            colliderEnabled = new bool[ship.Colliders.Length];
            for (var i = 0; i < colliderEnabled.Length; i++) colliderEnabled[i] = ship.Colliders[i].enabled;
            Protect();
            observer.enabled = false;
            units.OnShipRespawned += OnRespawned;
            State = passage.StateAt(0f, 0f);
        }

        private void Protect()
        {
            ship.Flight.enabled = false;
            ship.Movement.enabled = false;
            ship.Body.interpolation = RigidbodyInterpolation.None;
            ship.Body.linearDamping = 0f;
            ship.Body.maxLinearVelocity = Mathf.Max(speedLimit, motion.DepartureSpeedLimit);
            ship.Body.angularVelocity = Vector3.zero;
            foreach (var collider in ship.Colliders) collider.enabled = false;
            ship.Damage.SetInvulnerability(float.PositiveInfinity);
        }

        private void OnRespawned(Ship respawned)
        {
            if (respawned != ship) return;
            Protect();
            arrivalPosition = ship.Body.position;
            transferred = true;
            observer.enabled = observerEnabled;
        }

        public void BindBackdrop(Transform ui, LocaleBackdropPair backdrop)
        {
            presentation = SectorJumpPresentation.Create(ui, ship, rig.Overlay,
                units.ActiveRegistry.ActiveShips, observer, backdrop, feature);
            presentation.SetWorldBlend(0f);
        }

        public void ResumeArrival()
        {
            if (!Holding) throw new InvalidOperationException("Arrival requires the hyperspace hold.");
            resumed = true;
            var direction = GamePlane.PlaneDirToWorld(State.JumpDirection);
            ship.Body.position = arrivalPosition - direction * motion.ArrivalDistance;
            ship.Body.linearVelocity = direction * motion.ArrivalSpeedAt(0f);
        }

        private void FixedUpdate()
        {
            var direction = GamePlane.PlaneDirToWorld(State.JumpDirection);
            ship.Body.linearVelocity = resumed
                ? direction * motion.ArrivalSpeedAt(elapsed - passage.ExitStartsAt(held))
                : transferred ? Vector3.zero : motion.DepartureVelocity(elapsed, startVelocity, direction);
        }

        private void LateUpdate()
        {
            elapsed += Time.unscaledDeltaTime;
            var departure = profile.turnDuration + profile.chargeDuration;
            if (!presentation) elapsed = Mathf.Min(elapsed, departure);
            if (!resumed) held = Mathf.Max(0f, elapsed - passage.HoldStartsAt);
            State = passage.StateAt(elapsed, held);
            var coastTime = resumed ? elapsed - passage.ExitStartsAt(held) : 0f;
            var arrival = arrivalPosition + GamePlane.PlaneDirToWorld(State.JumpDirection) * motion.ArrivalOffsetAt(coastTime);
            if (resumed) ship.Body.position = arrival;
            var position = ship.Body.position;
            var rotation = GamePlane.Rotation * Quaternion.AngleAxis(State.HeadingDegrees, Vector3.forward);
            ship.transform.SetPositionAndRotation(position, rotation);
            ship.Body.rotation = rotation;
            var cameraTarget = transferred ? arrival : position;
            var cameraPosition = new Vector3(cameraTarget.x, cameraTarget.y, startCamera.z);
            observer.transform.position = resumed ? cameraPosition :
                Vector3.Lerp(startCamera, cameraPosition, SectorJumpProfile.Ease(elapsed / profile.turnDuration));
            rig.Overlay.SetOpacity(State.HudAlpha);
            foreach (var active in units.ActiveRegistry.ActiveShips)
                if (active && active.VisualRig) active.VisualRig.SetHudOpacity(State.HudAlpha);
            if (!presentation) return;
            presentation.SetWorldBlend(passage.WorldBlendAt(elapsed, held));
            presentation.Apply(profile, State, SectorJumpPresentation.StreakSeed, false,
                Vector3.Lerp(startPosition, arrival, State.LocaleBlend));
        }

        public void Release(bool arrived)
        {
            if (released) return;
            released = true;
            enabled = false;
            units.OnShipRespawned -= OnRespawned;
            if (presentation) Destroy(presentation.gameObject);
            if (ship)
            {
                if (resumed) ship.Body.position = arrivalPosition;
                for (var i = 0; i < colliderEnabled.Length; i++)
                    ship.Colliders[i].enabled = colliderEnabled[i];
                ship.Body.interpolation = interpolation;
                ship.Body.linearDamping = linearDamping;
                ship.Body.maxLinearVelocity = speedLimit;
                ship.Body.linearVelocity = arrived
                    ? GamePlane.PlaneDirToWorld(State.JumpDirection) * motion.ArrivalSpeedAt(elapsed - passage.ExitStartsAt(held))
                    : Vector3.zero;
                ship.Body.angularVelocity = Vector3.zero;
                ship.Damage.SetInvulnerability(Mathf.Max(0f, priorInvulnerability - (Time.fixedTime - committedAt)));
                ship.Movement.enabled = movementEnabled;
                ship.Flight.enabled = flightEnabled;
            }
            if (observer)
            {
                observer.enabled = observerEnabled;
                observer.ResumeFollow();
            }
            if (rig.Overlay) rig.Overlay.SetOpacity(1f);
            foreach (var active in units.ActiveRegistry.ActiveShips)
                if (active && active.VisualRig) active.VisualRig.SetHudOpacity(1f);
            Destroy(profile);
        }

        private void OnDestroy() => Release(false);
    }
}
