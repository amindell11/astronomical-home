#if UNITY_EDITOR
using AI.Jobs;
using AI.Pilots;
using Movement;
using NUnit.Framework;
using Ships.Registry;
using UnityEngine;

namespace Tests.EditMode.Jobs
{
    [Category("AI")]
    public class JobEditModeTests
    {
        private const float Speed = 12f;
        private const float GunRange = 10f;
        private const float Margin = 4f;
        private static readonly ShipId Target = new(3);

        private Kinematics self;
        private Kinematics them;

        [SetUp]
        public void SetUp()
        {
            self = new Kinematics(new Vector2(3f, -4f), new Vector2(1f, 2f), 0f, 0f, 0f);
            them = new Kinematics(new Vector2(40f, 0f), Vector2.zero, 0f, 0f, 0f);
        }

        [Test]
        public void AttackRun_FliesTheHoldRangePastItsGunRange_AndEngages()
        {
            var job = AttackRun.Fly(Target, self, them, GunRange, Margin, Speed);

            Assert.AreEqual(RangerBrain.HoldRangeVelocity(self, them, GunRange + Margin, Speed),
                job.nav.planarVelocity);
            Assert.IsTrue(job.engagePrimary);
            Assert.IsTrue(job.nav.sentence.aim.armed, "an engaged job holds its nose on the target");
        }

        [Test]
        public void StandOff_DoesNotEngage_InTheTargetsCone()
        {
            var job = StandOff.Fly(Target, self, them, 20f, Margin, Speed, inTargetsCone: true, laneClear: true);

            Assert.IsFalse(job.engagePrimary);
            Assert.IsFalse(job.nav.sentence.aim.armed);
        }

        [Test]
        public void BreakOff_FleesOnItsJuke_AndDoesNotEngage()
        {
            var job = BreakOff.Fly(Target, self, them, jukeSign: -1, Speed, leaves: false, jumpsBeyond: 0f);

            Assert.AreEqual(ArchetypeLaws.FleeVelocity(self.pos, them.pos, -1, Speed), job.nav.planarVelocity);
            Assert.IsFalse(job.engagePrimary);
            Assert.IsFalse(job.jump, "a ship that does not leave never jumps");
        }
    }
}
#endif
