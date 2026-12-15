using System;
using Balance;
using Movement;
using UnityEngine;
using Ships.Command;
using Ships.Keystones;
using Ships.Loadout;
using Ships.Status;
using Ships.Weapons;
using Substrate;
namespace Ships.Movement
{
    [RequireComponent(typeof(Rigidbody))]
    [DefaultExecutionOrder(50)]
    public class MovementController : MonoBehaviour, IThrusters
    {
        [Tooltip("Multiplier on turn rate and turn torque while the ship is suppressed.")]
        [Stat, SerializeField, Range(0f, 1f)] private float suppressedTurnScale = 0.5f;

        private Rigidbody  rb;
        private Keystone keystone;
        private WeaponsController weapons;
        private StatusEffects status;
        internal ResolvedShipStats settings;
        private FlightInput currentCommand;
        private float speedCap;
        public Kinematics Kinematics => getKinematics();
        private Func<Kinematics> getKinematics;
        /// <summary>The piloting command applied on the most recent step (read by visuals/audio).</summary>
        public FlightInput CurrentCommand => currentCommand;

        public AppliedThrust Applied { get; private set; }

        /// <summary>IThrusters: the flight pushes the next step's piloting command here.</summary>
        public void Drive(in FlightInput cmd) => currentCommand = cmd;

        private void Awake()
        {
            rb = GetComponent<Rigidbody>();
            PlaneConstraints.ConstrainBodyToPlane(rb);
        }

        private void Start()
        {
            ResetMovement();
        }

        /// <param name="weapons">Null on an unarmed ship.</param>
        public void Initialize(ResolvedShipStats s, Func<Kinematics> getKinematics, Keystone keystone, WeaponsController weapons,
            StatusEffects status)
        {
            this.status = status ?? throw new ArgumentNullException(nameof(status));
            this.getKinematics = getKinematics;
            this.keystone = keystone;
            this.weapons = weapons;
            PopulateSettings(s);
        }

        public void PopulateSettings(ResolvedShipStats s)
        {
            if (s == null) return;
            ApplySettings(s);
            settings = s;
        }

        private void ApplySettings(ResolvedShipStats s)
        {
            if (!rb) return;
            rb.maxLinearVelocity = speedCap = s.maxSpeed;
            // Rigidbody.maxAngularVelocity is in radians/second, but Settings.maxYawRate is in degrees/second.
            rb.maxAngularVelocity = s.maxYawRate * Mathf.Deg2Rad;
            rb.linearDamping = s.linearDrag;
            rb.angularDamping = s.angularDrag;
            rb.mass = s.mass;
        }

        public void ResetMovement()
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.maxLinearVelocity = speedCap = settings.maxSpeed;
            rb.maxAngularVelocity = settings.maxYawRate * Mathf.Deg2Rad;
            currentCommand = default;
            Applied = default;
        }

        private void FixedUpdate()
        {
            if (weapons && weapons.EnginesCut)
                currentCommand = new FlightInput { yawTorque = currentCommand.yawTorque, abilityTarget = currentCommand.abilityTarget };
            if (!status.CanThrust || (weapons && weapons.ThrustersStalled))
            {
                currentCommand.thrust = 0f;
                currentCommand.strafe = 0f;
                currentCommand.spaceBrakeForceScale = 0f;
                currentCommand.bankInput = null;
            }
            if (!status.CanTurn) currentCommand.yawTorque = 0f;
            if (!status.CanKeystone) currentCommand.keystone = 0f;

            var kinematics = Kinematics;
            var braking = currentCommand.spaceBrakeForceScale > 0f && kinematics.Speed > 1e-6f;
            var effect = keystone.Step(in kinematics, currentCommand.keystone, Time.fixedDeltaTime, out var activated,
                settings.maxSpeed, currentCommand.abilityTarget, currentCommand.yawTorque,
                currentCommand.thrust != 0f || currentCommand.strafe != 0f || braking);
            rb.mass = settings.mass * keystone.MassScale;
            rb.excludeLayers = keystone.PassesRocks ? 1 << LayerIds.Asteroid : 0;
            currentCommand.keystone = activated ? 1f : 0f;
            if (effect.Displacement != Vector2.zero) Jump(effect.Displacement);
            ApplySpeedCap(Time.fixedDeltaTime);
            if (keystone.HoldsThrottle)
            {
                currentCommand.thrust = 0f;
                currentCommand.strafe = 0f;
                currentCommand.spaceBrakeForceScale = 0f;
                currentCommand.bankInput = null;
            }
            var outs = Forces.ComputeOutputs(kinematics, currentCommand, settings, keystone.SpeedScale);
            var thrustDrag = status.ThrustScale;
            var thrust = (currentCommand.thrust > 0f ? outs.thrust * keystone.ThrustScale : outs.thrust) * thrustDrag;
            var maneuverability = keystone.ManeuverabilityScale;
            var turn = maneuverability * (status.Slowed ? suppressedTurnScale : 1f);
            rb.maxAngularVelocity = settings.maxYawRate * turn * Mathf.Deg2Rad;
            var brakeForce = ComputeSpaceBrakeForce(kinematics.vel, currentCommand.spaceBrakeForceScale,
                settings.forwardForce * (maneuverability * thrustDrag), rb.mass, Time.fixedDeltaTime);
            ApplyForces(thrust, outs.strafe * (maneuverability * thrustDrag), effect.Impulse, outs.yawTorque * turn, outs.bank,
                effect.Acceleration, brakeForce);
            ConstrainRotation();
        }


        // The respawn teleport, keeping velocity: sync the transform for same-step queries, then write the body with interpolation off so it doesn't smear the jump.
        private void Jump(Vector2 displacement)
        {
            var to = rb.position + GamePlane.PlaneDirToWorld(displacement);
            transform.position = to;
            Physics.SyncTransforms();
            var interpolation = rb.interpolation;
            rb.interpolation = RigidbodyInterpolation.None;
            rb.position = to;
            rb.interpolation = interpolation;
        }

        // A raised cap takes effect at once; a lowered one bleeds down at the rate drag alone sheds the base cap.
        private void ApplySpeedCap(float dt)
        {
            var target = settings.maxSpeed * keystone.SpeedScale + (weapons ? weapons.SpeedCapBoost : 0f);
            speedCap = target >= speedCap ? target : Mathf.Max(target, speedCap - settings.maxSpeed * settings.linearDrag * dt);
            rb.maxLinearVelocity = speedCap;
        }

        internal static Vector2 ComputeSpaceBrakeForce(Vector2 velocity, float brakeScale, float baseForce, float mass, float dt)
        {
            if (brakeScale <= 0f || baseForce <= 0f || mass <= 0f || dt <= 0f)
                return Vector2.zero;
            var speed = velocity.magnitude;
            if (speed <= 1e-6f)
                return Vector2.zero;
            var maxForce = baseForce * brakeScale;
            var stopForce = mass * speed / dt;
            return -(velocity / speed) * Mathf.Min(maxForce, stopForce);
        }

        private void ApplyForces(Vector2 thrust, Vector2 strafe, Vector2 boost, float yawTorque, float targetBank, Vector2 acceleration, Vector2 brakeForce)
        {
            rb.AddForce(GamePlane.PlaneDirToWorld(thrust), ForceMode.Force);
            rb.AddForce(GamePlane.PlaneDirToWorld(strafe), ForceMode.Force);
            rb.AddForce(GamePlane.PlaneDirToWorld(brakeForce), ForceMode.Force);
            rb.AddForce(GamePlane.PlaneDirToWorld(boost), ForceMode.Impulse);
            rb.AddForce(GamePlane.PlaneDirToWorld(acceleration), ForceMode.Acceleration);
            rb.AddTorque(GamePlane.Normal * yawTorque, ForceMode.Force);

            var bankError = (targetBank - Kinematics.bank) * Mathf.Deg2Rad;
            var bankRate = Vector3.Dot(rb.angularVelocity, transform.up);
            var bankTorqueApplied = bankError * settings.bankTorque - bankRate * settings.bankDamping;
            rb.AddTorque(transform.up * bankTorqueApplied, ForceMode.Force);

            var world = GamePlane.PlaneDirToWorld(thrust + strafe + brakeForce + boost / Time.fixedDeltaTime + acceleration * rb.mass);
            var local = transform.InverseTransformDirection(world);
            Applied = new AppliedThrust(
                new Vector2(local.x / settings.maxStrafeForce, local.y / (local.y >= 0f ? settings.forwardForce : settings.reverseForce)),
                yawTorque / settings.yawTorque,
                bankTorqueApplied / (settings.bankTorque * settings.maxBankAngle * Mathf.Deg2Rad));

#if UNITY_EDITOR
            DebugForces(thrust, strafe, boost, yawTorque, brakeForce);
#endif
        }
        private void ConstrainRotation()
        {
            var projectedUp = Vector3.ProjectOnPlane(transform.up, GamePlane.Normal);
            if (projectedUp.sqrMagnitude < 1e-6f)
            {
                // Degenerate case: transform.up is parallel to Normal. Force a reset.
                rb.rotation = GamePlane.Rotation;
                rb.angularVelocity = Vector3.zero;
                return;
            }

            // Rotate transform.up back onto the plane, preserving yaw and bank.
            projectedUp.Normalize();
            rb.rotation = Quaternion.FromToRotation(transform.up, projectedUp) * rb.rotation;

            // Strip pitch angular velocity so it can't accumulate.
            var pitchAxis = Vector3.Cross(projectedUp, GamePlane.Normal);
            if (pitchAxis.sqrMagnitude > 1e-6f)
            {
                pitchAxis.Normalize();
                rb.angularVelocity -= Vector3.Dot(rb.angularVelocity, pitchAxis) * pitchAxis;
            }
        }

#if UNITY_EDITOR
        internal Vector2 dbgThrust, dbgStrafe, dbgBoost, dbgBrake;
        internal float dbgYaw;

        private void DebugForces(Vector2 thrust, Vector2 strafe, Vector2 boost, float yaw, Vector2 brake)
        {
            dbgThrust = thrust;
            dbgStrafe = strafe;
            dbgBoost = boost;
            dbgBrake = brake;
            dbgYaw = yaw;
        }
#endif
    }
}
