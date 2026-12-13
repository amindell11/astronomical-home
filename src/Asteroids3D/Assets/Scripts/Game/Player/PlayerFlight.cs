using System;
using Combat.Weapons;
using Movement;
using Ships.Command;
using UnityEngine;
using Substrate;

namespace Game.Player
{
    /// <summary>
    /// Translates player input into piloting, firing and jump commands, pushed to the injected
    /// <see cref="IThrusters"/>/<see cref="IWeapons"/>/<see cref="IJumpDrive"/> actuators. Reads ship situation through
    /// <see cref="IShipStatus"/>. With flight assist on, a released movement axis brakes drift, and holding forward
    /// thrust with no manual strafe bends that forward momentum toward the nose.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    public class PlayerFlight : Flight
    {
        [Tooltip("Profile for the player's flight assist. It sets how a released movement axis brakes drift, and how hard holding forward thrust carves forward momentum toward the nose when no manual strafe is held.")]
        [SerializeField] private FlightAssistProfile assist;

        [Header("Aim Servo")]
        [Tooltip("Fraction of the engine's full yaw acceleration the servo spends planning how fast the nose swings onto the cursor. Unitless, from 0.05 to 1. The rest stays as torque headroom for the rate loop. Raising it commits more acceleration to the swing, so the nose comes around faster and has less spare torque to kill a spin; lowering it plans a gentler approach.")]
        [SerializeField, Range(0.05f, 1f)] private float aimServoAccelFraction = 0.21f;
        [Tooltip("Seconds the servo takes to close a yaw-rate error. Sensible range is about 0.02 to 0.25. Raising it slows the rate correction, so the nose eases onto the cursor and can lag a moving aim; lowering it corrects rate faster and can chatter at the heading.")]
        [SerializeField, Min(0.01f)] private float aimServoTau = 0.04f;
        [Tooltip("Proportional gain, in 1/s, that caps how fast the nose may close once the cursor is already near it, so the ship settles instead of hunting. Sensible range is about 1 to 30. Raising it permits a quicker final approach; lowering it crawls in and leaves the nose trailing a small error longer.")]
        [SerializeField, Min(0.1f)] private float aimServoKp = 18f;

        private IShipStatus context;
        private IThrusters thrusters;
        private IWeapons weapons;
        private IWeaponContext weaponContext;
        private IJumpDrive jump;
        internal PlayerInputReader playerInput;
        private bool hasScreenProjector;

        internal Vector3 directionToMouse;
        internal Vector3 projectedDirection;
        private float targetAngle;

        public bool HasScreenProjectorConfigured => hasScreenProjector;

        public override bool IsPlayer => true;

        private void Awake()
        {
            if (!assist) throw new InvalidOperationException($"{name} has no {nameof(FlightAssistProfile)} assigned.");
            playerInput = new PlayerInputReader(_ => throw new InvalidOperationException("Screen-to-game-plane projector has not been configured."));
            playerInput.JumpPressed += RequestJump;
        }

        public void SetScreenToGamePlane(Func<Vector3, Vector3> screenToGamePlane)
        {
            playerInput.SetScreenToGamePlane(screenToGamePlane);
            hasScreenProjector = true;
            hasPrevCursor = false;
            smoothedCursorVel = Vector2.zero;
        }

        public void SetAssist(bool on) => assistOn = on;

        public override void Initialize(in ShipControl control)
        {
            context = control.Ship;
            thrusters = control.Thrusters;
            weapons = control.WeaponActuator;
            weaponContext = control.Weapons;
            jump = control.Jump;
            hasPrevCursor = false;
            smoothedCursorVel = Vector2.zero;
        }

        private float thrustInput;
        private float strafeInput;
        private bool primaryHeld;
        private bool secondaryHeld;
        private bool prevPrimaryHeld;
        private bool prevSecondaryHeld;
        private bool primaryReload;
        private bool secondaryReload;
        private bool boostInput;
        private bool wantsRotate;
        private Vector3 cursorPoint;
        private Vector2 prevCursorPlane;
        private Vector2 smoothedCursorVel;
        private bool hasPrevCursor;
        private bool assistOn = true;
        private float thrustInputAt = float.NegativeInfinity;
        private float strafeInputAt = float.NegativeInfinity;
        private float boostPressedAt = float.NegativeInfinity;

        // Past any weapon's range: with no cursor the shot aims down the nose and the weapon clamps it.
        private const float NoseAimDistance = 1000f;
        private const float CursorVelSmoothTau = 0.04f;
        private const float FullCarveSpeed = 4f;
        private const float FullBankYawRate = 90f;

        private void Update()
        {
            if (context == null) return;

            thrustInput = playerInput.Thrust;
            strafeInput = playerInput.Strafe;
            boostInput |= playerInput.BoostDown;
            primaryHeld = playerInput.PrimaryFire;
            secondaryHeld = playerInput.SecondaryFire;
            primaryReload |= playerInput.PrimaryReload;
            secondaryReload |= playerInput.SecondaryReload;
            wantsRotate = playerInput.WantsToRotate;
            if (playerInput.AssistTogglePressed) assistOn = !assistOn;
            if (hasScreenProjector)
            {
                cursorPoint = playerInput.GetMouseWorldPosition();
                var cursorPlane = GamePlane.WorldPointToPlane(cursorPoint);
                if (!hasPrevCursor)
                {
                    prevCursorPlane = cursorPlane;
                    smoothedCursorVel = Vector2.zero;
                    hasPrevCursor = true;
                }
                else if (Time.deltaTime > 1e-4f)
                {
                    var rawVel = (cursorPlane - prevCursorPlane) / Time.deltaTime;
                    var clampedVel = Vector2.ClampMagnitude(rawVel, context.Kinematics.Speed * 1.25f);
                    var blend = 1f - Mathf.Exp(-Time.deltaTime / CursorVelSmoothTau);
                    smoothedCursorVel = Vector2.Lerp(smoothedCursorVel, clampedVel, blend);
                    prevCursorPlane = cursorPlane;
                }
            }

            if (wantsRotate && hasScreenProjector)
            {
                directionToMouse = (cursorPoint - context.Transform.position).normalized;
                targetAngle = CalculateYawAngle(directionToMouse);
            }
        }

        private void RequestJump()
        {
            if (context == null) return;
            jump.RequestJump();
        }

        private void OnEnable()
        {
            playerInput.Enable();
            hasPrevCursor = false;
            smoothedCursorVel = Vector2.zero;
        }

        private void OnDestroy() => playerInput.Dispose();

        // MovementController latches the last flight input and charge weapons fire on a
        // trigger-up step — release everything this flight drives when it goes silent.
        private void OnDisable()
        {
            playerInput.Disable();
            hasPrevCursor = false;
            smoothedCursorVel = Vector2.zero;
            if (context == null) return;

            thrustInput = 0f;
            strafeInput = 0f;
            boostInput = false;
            wantsRotate = false;
            primaryHeld = false;
            secondaryHeld = false;
            primaryReload = false;
            secondaryReload = false;

            thrusters.Drive(default);
            if (weapons != null)
            {
                FireSlot(WeaponSlot.Primary, false, ref prevPrimaryHeld, ref primaryReload);
                FireSlot(WeaponSlot.Secondary, false, ref prevSecondaryHeld, ref secondaryReload);
            }
        }

        private void FixedUpdate()
        {
            if (context == null) return;

            if (thrustInput != 0f) thrustInputAt = Time.time;
            if (strafeInput != 0f) strafeInputAt = Time.time;
            if (boostInput) boostPressedAt = Time.time;

            var kin = context.Kinematics;
            var forward = kin.Forward;
            var right = new Vector2(forward.y, -forward.x);
            var forwardSpeed = Vector2.Dot(kin.vel, forward);
            var abilityTarget = hasScreenProjector ? (Vector2?)GamePlane.WorldPointToPlane(cursorPoint) : null;
            var cursorSteering = wantsRotate && abilityTarget.HasValue;
            var assistStrafe = CanAssist(strafeInput, strafeInputAt);
            var strafe = assistStrafe ? BrakeDrift(Vector2.Dot(kin.vel, right)) : strafeInput;
            var carveAcceleration = Vector2.zero;
            if (assistStrafe && thrustInput > 0f)
            {
                carveAcceleration = ComputeCarveAcceleration(
                    kin.vel, forward, assist.carveGrip, assist.maxCarveAccel, Time.fixedDeltaTime);
            }

            var bank = -strafeInput;
            if (strafeInput == 0f && thrustInput > 0f && cursorSteering && kin.Speed > 1e-3f)
            {
                var forwardAlignment = Mathf.Clamp01(forwardSpeed / kin.Speed);
                var forwardWeight = Mathf.SmoothStep(0f, 1f, forwardSpeed / FullCarveSpeed);
                bank = Mathf.Clamp(kin.yawRate / FullBankYawRate, -1f, 1f) * forwardAlignment * forwardWeight;
            }

            var cmd = new FlightInput
            {
                thrust = CanAssist(thrustInput, thrustInputAt) ? BrakeDrift(forwardSpeed) : thrustInput,
                strafe = strafe,
                carveAcceleration = carveAcceleration,
                bankInput = bank,
                keystone = (boostInput && context.KeystoneTakesPress) ? 1f : 0f,
                yawTorque = cursorSteering ? GetMouseRotationTorque() : 0f,
                abilityTarget = abilityTarget,
            };
            boostInput = false;
            thrusters.Drive(cmd);

            if (weapons != null)
            {
                FireSlot(WeaponSlot.Primary, primaryHeld, ref prevPrimaryHeld, ref primaryReload);
                FireSlot(WeaponSlot.Secondary, secondaryHeld, ref prevSecondaryHeld, ref secondaryReload);
            }
        }

        private bool CanAssist(float input, float inputAt)
        {
            if (!assistOn || input != 0f) return false;
            if (weaponContext != null && weaponContext.AssistPaused) return false;
            return Time.time - Mathf.Max(inputAt, boostPressedAt) >= assist.delay;
        }

        private float BrakeDrift(float drift) => -Mathf.Clamp(drift / assist.fullBrakeSpeed, -1f, 1f) * assist.strength;

        internal static Vector2 ComputeCarveAcceleration(Vector2 velocity, Vector2 forward, float carveGrip, float maxCarveAccel, float dt)
        {
            if (carveGrip <= 0f || maxCarveAccel <= 0f || dt <= 0f) return Vector2.zero;
            var speed = velocity.magnitude;
            if (speed <= 1e-3f) return Vector2.zero;
            var velDir = velocity / speed;
            var forwardAlignment = Mathf.Clamp01(Vector2.Dot(velDir, forward));
            if (forwardAlignment <= 0f) return Vector2.zero;
            var slipAngleRad = Vector2.SignedAngle(velDir, forward) * Mathf.Deg2Rad;
            var absSlip = Mathf.Abs(slipAngleRad);
            if (absSlip <= 1e-5f) return Vector2.zero;
            var desiredStep = absSlip * carveGrip * forwardAlignment * dt;
            var maxStepFromAccel = maxCarveAccel * dt / speed;
            var stepRad = Mathf.Min(Mathf.Min(desiredStep, maxStepFromAccel), absSlip) * Mathf.Sign(slipAngleRad);
            var cos = Mathf.Cos(stepRad);
            var sin = Mathf.Sin(stepRad);
            var rotatedVel = new Vector2(velocity.x * cos - velocity.y * sin, velocity.x * sin + velocity.y * cos);
            return (rotatedVel - velocity) / dt;
        }

        // Raw input facts every step; the weapon interprets its own firing semantics in HandleTrigger.
        private void FireSlot(WeaponSlot slot, bool held, ref bool prevHeld, ref bool reload)
        {
            var cmd = new WeaponCommand { held = held, pressed = held && !prevHeld, reload = reload, targetPoint = TargetPoint() };
            prevHeld = held;
            reload = false;
            weapons.Fire(slot, cmd);
        }

        private Vector3 TargetPoint() => hasScreenProjector
            ? cursorPoint
            : context.Transform.position + GamePlane.PlaneDirToWorld(context.Kinematics.Forward) * NoseAimDistance;

        private float GetMouseRotationTorque()
        {
            var kin = context.Kinematics;
            var dynamics = context.Dynamics;
            var toCursor = GamePlane.WorldPointToPlane(cursorPoint) - kin.pos;
            var distSqr = toCursor.sqrMagnitude;
            var targetHeadingRad = distSqr > 1e-6f ? Mathf.Atan2(-toCursor.x, toCursor.y) : targetAngle * Mathf.Deg2Rad;
            var minDist = Mathf.Max(dynamics.shipRadius, 0.5f);
            var denom = Mathf.Max(distSqr, minDist * minDist);
            var relVel = smoothedCursorVel - kin.vel;
            var targetRateRad = (toCursor.x * relVel.y - toCursor.y * relVel.x) / denom;
            return YawServo.YawTorque(kin.yaw * Mathf.Deg2Rad, kin.yawRate * Mathf.Deg2Rad,
                targetHeadingRad, targetRateRad, in dynamics, aimServoAccelFraction, aimServoTau, aimServoKp);
        }

        private float CalculateYawAngle(Vector3 direction)
        {
            var planeNormal = GamePlane.Normal;
            projectedDirection = Vector3.ProjectOnPlane(direction, planeNormal).normalized;
            var angle = Vector3.SignedAngle(GamePlane.Forward, projectedDirection, planeNormal);

            if (angle < 0) angle += 360f;

            return angle;
        }
    }
}
