using System.Linq;
using NUnit.Framework;
using Ships.Visuals.Shields;
using UnityEngine;

namespace Tests.EditMode.Ships.Visuals
{
    [Category("Ships")]
    public sealed class RimChipsEditModeTests
    {
        private ShieldCut cut;
        private RimChips chips;
        private ShieldHit fromTheRight;

        [SetUp]
        public void SetUp()
        {
            cut = new ShieldCut(SymmetricHull(), 0f, 0.1f);
            chips = new RimChips(cut);
            chips.Settle(1f);
            fromTheRight = new ShieldHit(cut.Nearest(new Vector2(cut.Size, 0f), _ => true), Vector2.right, 1f);
        }

        [Test]
        public void AHit_BreaksPiecesOffTheSideItStruck()
        {
            chips.Track(0.7f, RimChips.ClockStart, fromTheRight);

            var lost = Enumerable.Range(0, cut.Rim.Length).Where(Missing).ToArray();
            Assert.That(lost, Is.Not.Empty);
            Assert.That(lost.Select(cut.Middle).Select(middle => middle.x), Is.All.GreaterThan(0f));
        }

        [Test]
        public void HitsOnOneSide_LeaveNoHoleLongerThanThree_WhileHalfTheShieldStands()
        {
            for (var level = 0.95f; level > 0.5f; level -= 0.05f)
            {
                chips.Track(level, RimChips.ClockStart, fromTheRight);
                Assert.That(LongestHole(), Is.LessThanOrEqualTo(3), $"at {level:P0}");
            }
            Assert.That(Enumerable.Range(0, cut.Rim.Length).Count(Missing), Is.GreaterThan(3), "test premise: enough was lost to open a longer hole");
        }

        private static Vector3[] SymmetricHull()
        {
            var points = new Vector3[16];
            for (var i = 0; i < 8; i++)
            {
                var angle = i * Mathf.PI * 0.25f;
                var x = 18f * Mathf.Sin(angle);
                var y = 28f * Mathf.Cos(angle);
                points[i] = new Vector3(x, y, -3f);
                points[i + 8] = new Vector3(x, y, 3f);
            }
            return points;
        }

        private int LongestHole()
        {
            int longest = 0, run = 0;
            for (var i = 0; i < cut.Rim.Length * 2; i++)
            {
                run = Missing(i % cut.Rim.Length) ? run + 1 : 0;
                longest = Mathf.Max(longest, run);
            }
            return longest;
        }

        private bool Missing(int segment) => chips.Segments[segment] < 0f;
    }
}
