using System.Collections;
using System.Linq;
using NUnit.Framework;
using Ships;
using Ships.Movement;
using Ships.Presentation;
using Ships.Visuals;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation
{
    [Category("Ships")]
    public sealed class EngineFlamePlayModeTests
    {
        private GameObject rig;

        [TearDown]
        public void TearDown()
        {
            if (rig) Object.Destroy(rig);
        }

        [UnityTest]
        public IEnumerator EveryNozzle_GrowsItsFlameUnderThrust_ThenFallsBackToItsIdleLength()
        {
            var applied = default(AppliedThrust);
            rig = Object.Instantiate(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Bulwark.prefab").VisualRig.gameObject);
            rig.GetComponentInChildren<ThrusterVisuals>().Bind(new ShipView(rig.transform, null, null, null, false, thrust: () => applied));
            var flames = rig.GetComponentsInChildren<EngineFlame>()
                .Select(flame => flame.GetComponentInChildren<MeshRenderer>().transform).ToArray();
            Assert.That(flames, Is.Not.Empty);

            yield return new WaitForSeconds(0.1f);
            var idle = flames.Select(flame => flame.localScale.y).ToArray();
            Assert.That(idle, Is.All.Positive, "an idling engine still shows its pilot flame");

            applied = new AppliedThrust(Vector2.up, 0f, 0f);
            yield return new WaitForSeconds(1f);
            for (var i = 0; i < flames.Length; i++)
                Assert.That(flames[i].localScale.y, Is.GreaterThan(idle[i] * 1.5f), "thrust grows the flame");

            applied = default;
            yield return new WaitForSeconds(1f);
            for (var i = 0; i < flames.Length; i++)
                Assert.That(flames[i].localScale.y, Is.EqualTo(idle[i]).Within(1e-4f), "coasting drops it back to idle");
        }
    }
}
