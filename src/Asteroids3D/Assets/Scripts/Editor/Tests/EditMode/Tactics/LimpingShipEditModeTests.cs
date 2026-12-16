#if UNITY_EDITOR
using System.Collections.Generic;
using AI.Context;
using Combat.Targeting;
using Movement;
using NUnit.Framework;
using Ships.Command;
using Ships.Registry;
using UnityEngine;

namespace Tests.EditMode.Tactics
{
    [Category("AI")]
    public class LimpingShipEditModeTests
    {
        private sealed class Status : IShipStatus
        {
            public Dynamics Dynamics => Dynamics.Default;
            public float HealthPct { get; set; }
            public bool BoostAvailable => true;
            public ShipId Id => default;
            public Transform Transform => null;
            public Kinematics Kinematics => default;
            public float ShieldPct => 1f;
            public float BoostCooldownRemaining => 0f;
            public float BoostCooldownPct => 0f;
            public float MaxSpeed => Dynamics.maxSpeed;
            public float MaxYawRate => Dynamics.maxYawRate;
            public IReadOnlyList<ITrackingMissile> TrackingMissiles => System.Array.Empty<ITrackingMissile>();
        }

        [TestCase(0.25f, 40f, 0.6f, true)]
        [TestCase(0.25f, 40f, 1f, true)]
        [TestCase(0.5f, 50f, 0.6f, false)]
        [TestCase(0.5f, 40f, 0.6f, false)]
        [TestCase(0f, 0f, 0.6f, false)]
        public void BelowItsHullLevel_AShipLosesSpeedThrustBoostAndKeystone(float hull, float limpBelowHull,
            float speedScale, bool limps)
        {
            const float thrustScale = 0.6f;
            var inner = new Status { HealthPct = hull };
            var ship = new LimpingShip(inner, limpBelowHull, speedScale, thrustScale);

            Assert.AreEqual(limps, ship.Limping);
            Assert.AreEqual(inner.MaxSpeed * (limps ? speedScale : 1f), ship.MaxSpeed, 1e-5f);
            Assert.AreEqual(inner.Dynamics.maxSpeed * (limps ? speedScale : 1f), ship.Dynamics.maxSpeed, 1e-5f);
            Assert.AreEqual(inner.Dynamics.forwardAcc * (limps ? thrustScale : 1f), ship.Dynamics.forwardAcc, 1e-5f);
            Assert.AreEqual(!limps, ship.BoostAvailable);
            Assert.AreEqual(!limps, ship.CanKeystone);
        }
    }
}
#endif
