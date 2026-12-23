using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Movement;
using Ships.Presentation;
using Ships.Visuals;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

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

        [UnityTest]
        public IEnumerator EveryPosture_DrawsItsOwnPlume_AndPressingShowsWithNoForwardThrust()
        {
            var applied = new AppliedThrust(Vector2.up, 0f, 0f);
            var posture = Posture.Steady;
            rig = Object.Instantiate(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Bulwark.prefab").VisualRig.gameObject);
            rig.GetComponentInChildren<ThrusterVisuals>().Bind(new ShipView(rig.transform, null, null, null, false,
                thrust: () => applied, posture: () => posture));
            var sheet = rig.GetComponentInChildren<EngineFlame>().GetComponentInChildren<MeshRenderer>();
            var block = new MaterialPropertyBlock();

            (float Length, Color Colour) Drawn()
            {
                sheet.GetPropertyBlock(block);
                return (sheet.transform.localScale.y, block.GetColor("_BaseColor"));
            }

            yield return new WaitForSeconds(1f);
            var steady = Drawn();
            var colours = new List<Color> { steady.Colour };
            foreach (Posture shown in Enum.GetValues(typeof(Posture)))
            {
                if (shown == Posture.Steady) continue;
                posture = shown;
                yield return new WaitForSeconds(1f);
                Assert.That(Drawn().Length, Is.Not.EqualTo(steady.Length).Within(0.01f), $"{shown} changes the plume's length");
                var colour = Drawn().Colour;
                Assert.That(colours, Has.No.Member(colour), $"{shown} has its own colour");
                colours.Add(colour);
            }

            posture = Posture.Steady;
            yield return new WaitForSeconds(1f);
            Assert.That(Drawn().Length, Is.EqualTo(steady.Length).Within(1e-4f));
            Assert.That(Drawn().Colour, Is.EqualTo(steady.Colour), "steady again, nothing sticks");

            applied = default;
            yield return new WaitForSeconds(1f);
            var idle = Drawn();
            posture = Posture.Pressing;
            yield return new WaitForSeconds(1f);
            Assert.That(Drawn().Length, Is.GreaterThan(idle.Length * 1.5f), "a strafing ship still shows that it presses");
        }
    }
}
