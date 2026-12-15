#if UNITY_EDITOR
using System.Collections;
using AI.Strategy;
using NUnit.Framework;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    /// <summary>The aim servo through the real flight path and physics: a full-authority AIM brings the nose onto a still target and holds it there, and one held decision follows a target that moves.</summary>
    [TestFixture]
    [Category("AI")]
    public class AimServoPlayModeTests : AIIntegrationFixture
    {
        private const int SettleSteps = 50;
        private const int HoldSteps = 25;
        private const float HoldToleranceDeg = 3f;

        [UnityTest]
        public IEnumerator FullAuthorityAim_HoldsTheNoseOnAStillTarget_WithinASecond()
        {
            // The servo is under test, so the Gunner sees the true target.
            var (shooter, cmdr) = CreateAIShip(Vector3.zero, team: 0, aimSettings: TestAimSettings.Perfect);
            var (target, _) = CreateAIShip(new Vector3(12f, 4f, 0f), team: 1);

            cmdr.InstallBrain<ScriptedBrain>().decision = new BrainDecision(
                NavObjective.Anchored(target.Id).Planar(Vector2.zero).Facing(0f, 1f));

            for (var i = 0; i < SettleSteps; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(cmdr.Gunner.HasTarget, "the shooter's Gunner must hold the target for an aim reference");

            var worstDeg = 0f;
            for (var i = 0; i < HoldSteps; i++)
            {
                yield return new WaitForFixedUpdate();
                var self = shooter.Kinematics;
                var bearing = target.Kinematics.pos - self.pos;
                worstDeg = Mathf.Max(worstDeg, Vector2.Angle(self.Forward, bearing));
            }

            Assert.Less(worstDeg, HoldToleranceDeg,
                $"after {SettleSteps} steps the nose must stay within {HoldToleranceDeg}° of the target");
        }

        [UnityTest]
        public IEnumerator AHeldDecision_KeepsAimingAndSteeringAtTheTargetAsItMoves()
        {
            var (_, cmdr) = CreateAIShip(Vector3.zero, team: 0, aimSettings: TestAimSettings.Perfect);
            var (target, targetCmdr) = CreateAIShip(new Vector3(12f, 4f, 0f), team: 1);
            targetCmdr.InstallBrain<ScriptedBrain>().decision =
                new BrainDecision(NavObjective.Planar(new Vector2(0f, 10f)));
            cmdr.InstallBrain<ScriptedBrain>().decision = new BrainDecision(
                NavObjective.Anchored(target.Id).Planar(Vector2.zero).Facing(0f, 1f));

            var start = target.Kinematics.pos;
            for (var i = 0; i < 200 && target.Kinematics.pos.y < start.y + 6f; i++)
                yield return new WaitForFixedUpdate();

            var now = target.Kinematics.pos;
            Assert.That(now.y, Is.GreaterThanOrEqualTo(start.y + 6f), "the target has flown on since the decision was made");
            var steeredAt = cmdr.Navigator.enemyPos;
            Assert.That(Vector2.Distance(new Vector2(steeredAt.x, steeredAt.y), now), Is.LessThan(0.5f),
                "the navigator steers by where the target is this tick");
            Assert.That(GamePlane.WorldPointToPlane(cmdr.Gunner.Target).y, Is.GreaterThan(now.y - 0.5f),
                "the gunner aims at the target or ahead of it, not at where it was when the pilot decided");
        }
    }
}
#endif
