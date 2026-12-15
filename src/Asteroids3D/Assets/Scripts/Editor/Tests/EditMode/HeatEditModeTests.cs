using NUnit.Framework;
using UnityEngine;
using Combat.Weapons.Conditions;

namespace Tests.EditMode
{
    [Category("Weapons")]
    public class HeatEditModeTests
    {
        [Test]
        public void WouldOverheatOnNextShot_WhenNextShotReachesExactlyMax_ReturnsTrue()
        {
            var go = new GameObject("HeatTest");
            try
            {
                var heat = go.AddComponent<Heat>();

                for (var i = 0; i < 3; i++)
                {
                    heat.ProcessFire();
                }

                // Default setup is 100 max / 25 per shot. At 75, the next shot reaches exactly
                // 100 — the same boundary ProcessFire overheats on, so the gate must block it.
                Assert.IsTrue(heat.WouldOverheatOnNextShot());
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>Creates a Heat configured for fast, deterministic overheat/cooldown cycles.</summary>
        private static Heat NewConfiguredHeat()
        {
            var heat = new GameObject("HeatTest").AddComponent<Heat>();
            heat.Configure(maxHeat: 10f, heatPerShot: 5f, coolingRate: 20f,
                           coolDownDelay: 0.01f, overheatPenaltyTime: 0.01f);
            return heat;
        }

        /// <summary>Advances Heat's internal clock in fixed steps until it recovers or times out.</summary>
        private static void TickUntilNotOverheated(Heat heat, float maxSimSeconds = 2f, float dt = 0.02f)
        {
            var t = 0f;
            while (heat.Overheated && t < maxSimSeconds)
            {
                heat.Tick(dt);
                t += dt;
            }
        }

        [Test]
        public void Overheated_PersistsUntilHeatReachesZero()
        {
            var heat = NewConfiguredHeat();
            try
            {
                for (var cycle = 1; cycle <= 2; cycle++)
                {
                    heat.ProcessFire();
                    heat.ProcessFire();
                    Assert.IsTrue(heat.Overheated, $"Cycle {cycle}: full heat locks the gun");
                    Assert.AreEqual(1f, heat.HeatPct, 0.0001f, $"Cycle {cycle}");

                    var cooldownStarted = false;
                    void Recovered() => cooldownStarted = true;
                    heat.OnCooldownStart += Recovered;

                    // Below max - perShot, the point a hysteresis exit would release the lockout.
                    var guard = 0f;
                    while (heat.CurrentHeat > 4f && guard < 2f)
                    {
                        heat.Tick(0.02f);
                        guard += 0.02f;
                    }

                    Assert.Less(heat.CurrentHeat, heat.MaxHeat - heat.HeatPerShot,
                        "Setup failed to cool below the hysteresis-exit point");
                    Assert.Greater(heat.CurrentHeat, 0f);
                    Assert.IsTrue(heat.Overheated, $"Cycle {cycle}: lockout must persist while any heat remains");
                    Assert.IsFalse(heat.CanFire());
                    Assert.IsFalse(cooldownStarted);

                    TickUntilNotOverheated(heat);

                    Assert.AreEqual(0f, heat.CurrentHeat, "Lockout exits only at zero heat");
                    Assert.IsFalse(heat.Overheated, $"Cycle {cycle}: the lockout ends");
                    Assert.IsTrue(heat.CanFire());
                    Assert.IsTrue(cooldownStarted, "OnCooldownStart marks the zero-heat exit");
                    heat.OnCooldownStart -= Recovered;
                }
            }
            finally
            {
                if (heat) Object.DestroyImmediate(heat.gameObject);
            }
        }

        [TestCase(25f, 50f, 0.5f, 0.2f, TestName = "ShotsToOverheat_NoCoolingBetweenShots_MatchesSimulation")]
        [TestCase(10f, 30f, 0.2f, 0.3f, TestName = "ShotsToOverheat_CoolingBetweenShots_MatchesSimulation")]
        [TestCase(10f, 200f, 0.1f, 0.3f, TestName = "ShotsToOverheat_CoolingKeepsPace_NeverOverheats")]
        public void ShotsToOverheat_MatchesContinuousFire(float heatPerShot, float coolingRate, float coolDownDelay,
            float secondsBetweenShots)
        {
            const float dt = 0.02f;
            const int maxShots = 200;
            var heat = new GameObject("HeatTest").AddComponent<Heat>();
            try
            {
                heat.Configure(maxHeat: 100f, heatPerShot, coolingRate, coolDownDelay, overheatPenaltyTime: 0f);

                int? simulated = null;
                for (var shot = 1; shot <= maxShots && simulated == null; shot++)
                {
                    heat.ProcessFire();
                    if (heat.Overheated) simulated = shot;
                    for (var step = 0; step < Mathf.RoundToInt(secondsBetweenShots / dt); step++)
                        heat.Tick(dt);
                }

                Assert.AreEqual(simulated, heat.ShotsToOverheat(secondsBetweenShots));
            }
            finally
            {
                if (heat) Object.DestroyImmediate(heat.gameObject);
            }
        }

        [Test]
        public void Cooldown_DoesNotStartUntilDelayElapses()
        {
            var heat = new GameObject("HeatTest").AddComponent<Heat>();
            try
            {
                // Slow cooling, long delay, so we can observe the delay gate precisely.
                heat.Configure(maxHeat: 100f, heatPerShot: 20f, coolingRate: 50f,
                               coolDownDelay: 0.5f, overheatPenaltyTime: 0.5f);
                heat.ProcessFire(); // heat = 20
                var afterShot = heat.CurrentHeat;

                // Tick within the cooldown delay: no cooling yet.
                heat.Tick(0.2f);
                Assert.AreEqual(afterShot, heat.CurrentHeat, 0.0001f,
                    "Heat must not cool before coolDownDelay elapses");

                // Cross the delay: cooling begins.
                heat.Tick(0.4f); // clock now 0.6 > 0.5 delay
                Assert.Less(heat.CurrentHeat, afterShot, "Heat must cool once the delay has elapsed");
            }
            finally
            {
                if (heat) Object.DestroyImmediate(heat.gameObject);
            }
        }
    }
}
