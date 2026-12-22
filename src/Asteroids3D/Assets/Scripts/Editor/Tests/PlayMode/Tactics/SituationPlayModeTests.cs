#if UNITY_EDITOR
using System;
using System.Collections;
using AI;
using AI.Tactics;
using NUnit.Framework;
using Ships;
using Substrate;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Tactics
{
    /// <summary>The situation read off real ships. PlayMode because a ship's kinematics exist only after its Awake.</summary>
    [Category("AI")]
    public class SituationPlayModeTests : AIIntegrationFixture
    {
        private const int AcquireSteps = 200;

        private Ship target;
        private Vector2 nose;
        private Vector2 beam;

        private IEnumerator SpawnTarget()
        {
            (target, _) = CreateAIShip(Vector3.zero, team: 0);
            yield return new WaitForFixedUpdate();
            nose = target.Kinematics.Forward;
            beam = new Vector2(nose.y, -nose.x);
        }

        private (Ship ship, AIFlight pilot) Enemy(float ahead, float aside) =>
            CreateAIShip(GamePlane.PlanePointToWorld(target.Kinematics.pos + nose * ahead + beam * aside), team: 1);

        private IEnumerator UntilTargeted(params AIFlight[] enemies)
        {
            for (var step = 0; Array.Exists(enemies, enemy => enemy.context?.Senses.Target != target); step++)
            {
                Assert.Less(step, AcquireSteps, "every enemy acquires the target");
                yield return new WaitForFixedUpdate();
            }
        }

        private static Situation Read(AIFlight enemy) => Situation.Read(enemy.context);

        [UnityTest]
        public IEnumerator Myself_ReadsMyShieldAndHull()
        {
            yield return SpawnTarget();
            var (ship, me) = Enemy(14f, 0f);
            yield return UntilTargeted(me);

            DealDamage(ship, 5f);
            yield return new WaitForFixedUpdate();
            var hit = Read(me);
            Assert.Less(hit.shieldPct, 1f, "test premise: the hit took shield");
            Assert.AreEqual(ship.ShieldPct, hit.shieldPct);
            Assert.AreEqual(ship.HealthPct, hit.hullPct);
        }

        [UnityTest]
        public IEnumerator NearbyAllies_CountsOnlyAlliesInsideSightRange_EvenWhenTheScanReachesFarther()
        {
            yield return SpawnTarget();
            var (_, me) = Enemy(14f, 0f);
            Enemy(14f, 8f);
            Enemy(14f, -24f);
            yield return UntilTargeted(me);

            me.Scout.sightRange = 40f;
            Assert.AreEqual(2, Read(me).nearbyAllies, "test premise: the scan reaches both allies");
            me.Scout.sightRange = 16f;
            Assert.AreEqual(1, Read(me).nearbyAllies, "the ally 24 units off is scanned but out of sight range");
        }
    }
}
#endif
