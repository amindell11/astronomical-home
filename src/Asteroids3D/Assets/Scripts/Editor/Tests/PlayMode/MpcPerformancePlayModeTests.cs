using System.Collections;
using AI;
using AI.Navigation.MPC;
using NUnit.Framework;
using Ships;
using Substrate.Sectors.Factions;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using AIFlight = AI.AIFlight;

namespace Tests.PlayMode
{

[Category("MPC")]
[Category("Slow")]
public class MpcPerformancePlayModeTests : PlayModeWorldFixture
{
    private const int ShipCount = 8;
    private const int WarmupFrames = 30;
    private const int SampleFrames = 120;
    private const float SpawnRadius = 18f;

    private readonly Ship[] ships = new Ship[ShipCount];
    private readonly Navigator[] navigators = new Navigator[ShipCount];
    private readonly Vector3[] startPositions = new Vector3[ShipCount];

    [SetUp]
    public override void SetUp()
    {
        base.SetUp();

#if UNITY_EDITOR
        var flown = TestAssets.Load<Faction>("Assets/Settings/Factions/Shoal.asset").Minion.pilot
            .GetComponent<Navigator>().mpcSettings;
        for (var i = 0; i < ShipCount; i++)
        {
            var angle = (Mathf.PI * 2f * i) / ShipCount;
            var spawnPos = new Vector3(Mathf.Cos(angle) * SpawnRadius, Mathf.Sin(angle) * SpawnRadius, 0f);
            // Command each ship across the ring so all solvers stay actively navigating.
            var commandedVelocity = new Vector2(-spawnPos.x, -spawnPos.y).normalized * 8f;

            var ship = ShipTestFactory.CreateDefaultShipAt(spawnPos, Quaternion.identity, Projectiles, team: i);
            Assert.That(ship, Is.Not.Null, $"Failed to create MPC test ship {i}");

            var cmdr = ship.Flight as AIFlight;
            Assert.That(cmdr, Is.Not.Null, $"Ship {i} flight should be an AIFlight");

            cmdr.Navigator.mpcSettings = flown;
            cmdr.Navigator.ResetState();
            cmdr.SetSensing(new StubShipRegistry(), Field);

            var navigator = cmdr.Navigator as Navigator;
            Assert.That(navigator, Is.Not.Null, $"Ship {i} navigator should be a Navigator");

            navigator.SetVelocityReference(commandedVelocity);

            ships[i] = ship;
            navigators[i] = navigator;
            startPositions[i] = ship.transform.position;
        }
#else
        Assert.Ignore("MpcPerformancePlayModeTests requires the Unity Editor (uses AssetDatabase).");
#endif
    }

    [TearDown]
    public override void TearDown()
    {
        for (var i = 0; i < ships.Length; i++)
        {
            ShipTestFactory.DestroyShip(ships[i]);
        }

        base.TearDown();
    }

    [UnityTest]
    public IEnumerator MpcEightShip_PerfProbe_LogsSolveCost()
    {
        for (var i = 0; i < WarmupFrames; i++)
        {
            yield return new WaitForFixedUpdate();
        }

        var totalSolveMs = 0f;
        var maxShipSolveMs = 0f;
        var maxFrameSolveMs = 0f;

        for (var frame = 0; frame < SampleFrames; frame++)
        {
            yield return new WaitForFixedUpdate();

            var frameSolveMs = 0f;
            for (var i = 0; i < navigators.Length; i++)
            {
                var solveMs = navigators[i].lastSolveTimeMs;
                totalSolveMs += solveMs;
                frameSolveMs += solveMs;
                maxShipSolveMs = Mathf.Max(maxShipSolveMs, solveMs);
            }

            maxFrameSolveMs = Mathf.Max(maxFrameSolveMs, frameSolveMs);
        }

        var avgShipSolveMs = totalSolveMs / (SampleFrames * ShipCount);
        var avgFrameSolveMs = totalSolveMs / SampleFrames;

        var movedShips = 0;
        for (var i = 0; i < ships.Length; i++)
        {
            if (Vector3.Distance(startPositions[i], ships[i].transform.position) > 0.5f)
            {
                movedShips++;
            }
        }

        Debug.Log(
            $"MPC perf probe | ships={ShipCount} warmupFrames={WarmupFrames} sampleFrames={SampleFrames} " +
            $"avgShipSolveMs={avgShipSolveMs:F3} avgFrameSolveMs={avgFrameSolveMs:F3} " +
            $"maxShipSolveMs={maxShipSolveMs:F3} maxFrameSolveMs={maxFrameSolveMs:F3} movedShips={movedShips}/{ShipCount}");

        // Generous budget: a catastrophic-regression guard (Burst off, O(n^2) solver blow-up), kept loose so slower CI hardware never flakes.
        const float budgetAvgShipMs = 10f;
        const float budgetMaxFrameMs = 100f;

        Assert.That(avgShipSolveMs, Is.GreaterThan(0f), "Perf probe should observe non-zero MPC solve time.");
        Assert.That(avgShipSolveMs, Is.LessThan(budgetAvgShipMs),
            $"MPC avg per-ship solve {avgShipSolveMs:F3}ms exceeded generous budget {budgetAvgShipMs}ms (catastrophic regression?).");
        Assert.That(maxFrameSolveMs, Is.LessThan(budgetMaxFrameMs),
            $"MPC worst-frame solve {maxFrameSolveMs:F3}ms for {ShipCount} ships exceeded generous budget {budgetMaxFrameMs}ms.");
        Assert.That(movedShips, Is.GreaterThanOrEqualTo(ShipCount / 2), "Perf probe should keep most ships actively navigating.");
    }
}

}
