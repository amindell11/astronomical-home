using System;
using AI.Navigation.MPC;
using AI.Scanning;
using AI.Scanning.Sensors;
using Movement;
using Ships;
using Ships.Command;
using Substrate;
using Unity.Mathematics;
using UnityEngine;
using Ships.Registry;

namespace AI
{
    /// <summary>Orchestrates all scanning subsystems: scans each frame and provides cached results to consumers.</summary>
    [DefaultExecutionOrder(-80)]
    public class Scout : MonoBehaviour
    {
        [Header("Ship Scanning")]
        public float nearbyShipRadius = 30f;

        [Tooltip("Units within which a ship limited to sight sees its enemy, when no rock blocks the line.")]
        public float sightRange = 70f;

        [Tooltip("Seconds out of sight after which a ship limited to sight loses its enemy.")]
        public float loseSightAfter = 3f;

        public float asteroidCoverRadius = 15f;

        [Header("Obstacle Detection")]
        public LayerMask asteroidMask;
        [Tooltip("Lookahead time used to size the obstacle query box. Sizes a FIXED worst-case " +
                 "AABB (from max speed, not current speed), so the box no longer grows as the ship accelerates.")]
        public float obstacleLookaheadTime = 2f;

        private ShipScanner shipScanner;
        private SphereSensor coverSensor;
        internal ObstacleScanner obstacleScanner;
        private Transform origin;
        private ShipId shipId;
        public ShipId ShipId => shipId;
        internal Vector3 Origin => origin.position;

        /// <summary>Scans still feed avoidance, but no contacts are reported, so the pilot acquires no enemy.</summary>
        public bool Unaware { get; set; }
        public IShipRegistry Registry { get; private set; }
        private Dynamics shipDynamics;
        private IWeaponContext weapons;

        public const int MaxSquadMates = 6;
        public const int MaxSquadHorizon = 32;

        // Merged buffer: own keep-outs + static obstacles + 360° ship detections, so the MPC sees ships at any bearing.
        private DetectedObstacle[] mergedObstacles = new DetectedObstacle[128];
        private readonly ShipId[] mergedShipIds = new ShipId[128];
        private readonly DetectedObstacle[] exemptScan = new DetectedObstacle[128];
        private readonly DetectedObstacle.PlaneCircle[] keepOuts = new DetectedObstacle.PlaneCircle[8];
        private readonly float2[] squadPlanPositions = new float2[MaxSquadMates * MaxSquadHorizon];
        private int mergedObstacleCount;
        private int squadMateCount;
        private int squadPlanHorizon;

        public void Initialize(Transform origin, ShipId shipId, Dynamics shipDynamics,
            IShipRegistry registry, IObstacleField field, IWeaponContext weapons)
        {
            this.shipId = shipId;
            this.shipDynamics = shipDynamics;
            this.origin = origin;
            Registry = registry;
            this.weapons = weapons;
            shipScanner = new ShipScanner(origin, nearbyShipRadius, shipId, registry);
            coverSensor = new SphereSensor(origin, asteroidCoverRadius, asteroidMask, bufferSize: 8);
            var maxAccel = Mathf.Sqrt(shipDynamics.forwardAcc * shipDynamics.forwardAcc + shipDynamics.maxStrafeAcc * shipDynamics.maxStrafeAcc) / shipDynamics.mass;
            obstacleScanner = new ObstacleScanner(origin, shipDynamics.maxSpeed, maxAccel, obstacleLookaheadTime, field);
        }

        /// <summary>Clears cached scan outputs to their pre-first-scan state; the next Update rebuilds them from the live world.</summary>
        public void ResetState()
        {
            Contacts = ContactSummary.Empty;
            HasNearbyCover = false;
            mergedObstacleCount = 0;
            squadMateCount = 0;
            squadPlanHorizon = 0;
            obstacleScanner?.Clear();
        }

        private void Update()
        {
            if (!shipId.IsValid) return;

            shipScanner?.Scan();
            Contacts = shipScanner != null && !Unaware
                ? ContactSummary.Build(shipScanner.LastResult, shipId, origin.position, Registry)
                : ContactSummary.Empty;
            HasNearbyCover = coverSensor != null && coverSensor.Detect() > 0;
            obstacleScanner?.Scan();
            BuildMergedObstacles();
        }

        private void BuildMergedObstacles()
        {
            mergedObstacleCount = 0;
            squadMateCount = 0;
            squadPlanHorizon = 0;
            AddKeepOuts();

            if (obstacleScanner != null)
            {
                var src = obstacleScanner.DetectedBuffer;
                var srcCount = obstacleScanner.DetectedCount;
                for (var i = 0; i < srcCount && mergedObstacleCount < mergedObstacles.Length; i++)
                {
                    mergedShipIds[mergedObstacleCount] = ShipId.Invalid;
                    mergedObstacles[mergedObstacleCount++] = src[i];
                }
            }

            if (shipScanner == null || Registry == null) return;
            {
                var scan = shipScanner.LastResult;
                for (var i = 0; i < scan.count && mergedObstacleCount < mergedObstacles.Length; i++)
                {
                    var id = scan.shipIds[i];
                    if (!Registry.TryGetShip(id, out var ship) || ship == null) continue;
                    var col = (ship.Colliders != null && ship.Colliders.Length > 0) ? ship.Colliders[0] : null;
                    if (!col) continue;
                    var isFriendly = Registry.IsFriendly(shipId, id);
                    var radius = ship.Stats != null ? ship.ShipRadius : col.bounds.extents.magnitude * 0.5f;
                    mergedShipIds[mergedObstacleCount] = id;
                    mergedObstacles[mergedObstacleCount++] =
                        new DetectedObstacle(ship.transform.position, radius, col, ship.Kinematics.vel,
                            isFriendly: isFriendly);

                    if (isFriendly && squadMateCount < MaxSquadMates)
                        RecordSquadMatePlan(ship);
                }
            }
        }

        internal void RecordSquadMatePlan(Ship ally)
        {
            var slot = squadMateCount;
            var flight = ally.Flight as AIFlight;
            var states = flight && flight.Navigator && flight.Navigator.mpc is { HasPredictedStates: true }
                ? flight.Navigator.mpc.PredictedStates
                : null;
            var stride = squadPlanHorizon > 0
                ? squadPlanHorizon
                : states is { Length: > 0 } ? Mathf.Min(states.Length, MaxSquadHorizon) : 17;
            squadPlanHorizon = stride;

            var rowOffset = slot * stride;
            if (states is { Length: > 0 })
            {
                var lastIdx = states.Length - 1;
                for (var j = 0; j < stride; j++)
                    squadPlanPositions[rowOffset + j] = states[j <= lastIdx ? j : lastIdx].pos;
            }
            else
            {
                var kin = ally.Kinematics;
                var p0 = new float2(kin.pos.x, kin.pos.y);
                var v0 = new float2(kin.vel.x, kin.vel.y);
                for (var j = 0; j < stride; j++)
                    squadPlanPositions[rowOffset + j] = p0 + v0 * (j * 0.12f);
            }
            squadMateCount++;
        }

        public SquadPlanScan SquadPlanScan => new(squadPlanPositions, squadMateCount, squadPlanHorizon);

        // Written first: the solver truncates at its row cap, so rocks and ships drop before keep-outs.
        private void AddKeepOuts()
        {
            if (weapons == null) return;
            var slots = weapons.Slots;
            for (var s = 0; s < slots.Count; s++)
            {
                var count = weapons.KeepOutCircles(slots[s], keepOuts);
                for (var i = 0; i < count; i++)
                {
                    mergedShipIds[mergedObstacleCount] = ShipId.Invalid;
                    mergedObstacles[mergedObstacleCount++] =
                        new DetectedObstacle(GamePlane.PlanePointToWorld(keepOuts[i].center), keepOuts[i].radius, null);
                }
            }
        }

        public ObstacleScan ObstacleScan => new(mergedObstacles, mergedObstacleCount);

        /// <summary>The merged scan without one ship, for a keystone that must reach it.</summary>
        public ObstacleScan ObstacleScanWithout(ShipId ship)
        {
            var count = 0;
            for (var i = 0; i < mergedObstacleCount; i++)
                if (mergedShipIds[i] != ship) exemptScan[count++] = mergedObstacles[i];
            return new ObstacleScan(exemptScan, count);
        }
        /// <summary>Raw asteroid-only scanner view (no ship detections) — the RL obstacle-token source.</summary>
        public ObstacleScan AsteroidScan => new(obstacleScanner.DetectedBuffer, obstacleScanner.DetectedCount);
        public ShipScanResult? ShipScan => shipScanner?.LastResult;
        /// <summary>Cached per-tick contact summary (nearest enemy + force balance).</summary>
        public ContactSummary Contacts { get; private set; } = ContactSummary.Empty;
        public bool HasNearbyCover { get; private set; }
    }
}
