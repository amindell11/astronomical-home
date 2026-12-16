using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships.Movement;
using Ships.Presentation;
using Ships.Visuals;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation
{
    [Category("Ships")]
    public sealed class ThrusterJetsPlayModeTests
    {
        private const string BulwarkPath = "Assets/Prefabs/Ships/Bulwark.prefab";

        private GameObject rig;
        private AppliedThrust applied;

        [SetUp]
        public void SetUp()
        {
            applied = default;
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(BulwarkPath);
            rig = Object.Instantiate(prefab.GetComponentInChildren<ShipVisualRig>(true).gameObject);
            var thrusters = rig.GetComponentInChildren<ThrusterVisuals>(true);
            thrusters.Bind(new ShipView(rig.transform, null, null, null, false, thrust: () => applied));
        }

        [TearDown]
        public void TearDown()
        {
            if (rig) Object.Destroy(rig);
        }

        [UnityTest]
        public IEnumerator LitJets_PushTheShipTheWayItAccelerates_AndGoOutAtRest()
        {
            var demands = new[]
            {
                new AppliedThrust(Vector2.right, 0f, 0f),
                new AppliedThrust(Vector2.down, 0f, 0f),
                new AppliedThrust(Vector2.zero, 1f, 0f),
                new AppliedThrust(Vector2.zero, 0f, 1f)
            };
            foreach (var demand in demands)
            {
                applied = demand;
                yield return null;
                yield return null;
                var asked = $"force {demand.Force}, yaw {demand.Yaw}, roll {demand.Roll}";
                var lit = Jets().Where(jet => jet.enabled).Select(jet => jet.transform.parent).ToArray();
                Assert.That(lit.Length, Is.GreaterThanOrEqualTo(2), $"{asked} lights a pair");
                foreach (var socket in lit)
                    Assert.That(Help(socket, demand), Is.GreaterThan(0f), $"{socket.name} pushes against {asked}");

                applied = default;
                yield return new WaitForSeconds(1f);
                Assert.That(Jets().Any(jet => jet.enabled), Is.False, $"no jet burns at rest after {asked}");
            }
        }

        [UnityTest]
        public IEnumerator WeakerThrust_ShowsASmallerJet()
        {
            Transform bowLeft = null;
            foreach (var jet in Jets())
                if (jet.transform.parent.name == "BowLeft")
                    bowLeft = jet.transform;
            Assert.That(bowLeft != null, Is.True, "BowLeft has no RcsJet");

            applied = new AppliedThrust(new Vector2(0.3f, 0f), 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            var weak = bowLeft.localScale.magnitude;
            applied = new AppliedThrust(new Vector2(1f, 0f), 0f, 0f);
            yield return new WaitForSeconds(0.5f);
            Assert.That(bowLeft.localScale.magnitude, Is.GreaterThan(weak));
        }

        private float Help(Transform socket, AppliedThrust demand)
        {
            var at = rig.transform.InverseTransformPoint(socket.position);
            var push = rig.transform.InverseTransformDirection(socket.up);
            return Vector3.Dot(push, demand.Force) + Vector3.Dot(Vector3.Cross(at, push), new Vector3(0f, demand.Roll, demand.Yaw));
        }

        private IEnumerable<MeshRenderer> Jets()
        {
            foreach (var renderer in rig.GetComponentsInChildren<MeshRenderer>(true))
                if (renderer.name == "RcsJet")
                    yield return renderer;
        }
    }
}
