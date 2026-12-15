using System.Collections.Generic;
using NUnit.Framework;
using UI.Projection;
using UnityEngine;

namespace Tests.EditMode.Rendering.Projection
{
    [Category("UI")]
    public sealed class CanopyEventsEditModeTests
    {
        // Faster flashing can trigger photosensitive seizures.
        [Test]
        public void RapidVisibilityEdges_DipTheHud_ButNeverFlashItMoreThanThreeTimesASecond()
        {
            var lowest = 1f;
            var lowestWithFlickerOff = 1f;
            foreach (var period in new[] { .04f, .15f, .3f, .47f, .6f, .8f, 1.01f })
            {
                var envelope = new AppearanceEnvelope();
                var flickerOff = new AppearanceEnvelope();
                var dips = new Queue<float>();
                var dipping = false;
                for (var tick = 0; tick < 10000; tick++)
                {
                    var now = tick * .001f;
                    var visible = now % period < period * .8f;
                    var alpha = envelope.Sample(now, visible, 1f);
                    lowest = Mathf.Min(lowest, alpha);
                    lowestWithFlickerOff = Mathf.Min(lowestWithFlickerOff, flickerOff.Sample(now, visible, 0f));
                    var nextDipping = alpha < 1f;
                    if (nextDipping && !dipping) dips.Enqueue(now);
                    dipping = nextDipping;
                    while (dips.Count > 0 && now - dips.Peek() >= 1f) dips.Dequeue();
                    Assert.That(dips.Count, Is.LessThanOrEqualTo(3), $"Visibility period {period}, time {now}");
                }
            }
            Assert.That(lowest, Is.InRange(.5f, .99f), "The HUD dips as it appears and stays readable.");
            Assert.That(lowestWithFlickerOff, Is.EqualTo(1f));
        }
    }
}
