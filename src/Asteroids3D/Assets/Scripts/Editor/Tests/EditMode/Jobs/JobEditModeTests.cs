#if UNITY_EDITOR
using AI.Jobs;
using AI.Pilots;
using AI.Strategy;
using AI.Tactics;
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

        private Temper temper;
        private Kinematics self;
        private Kinematics them;

        [SetUp]
        public void SetUp()
        {
            temper = ScriptableObject.CreateInstance<Temper>();
            temper.ambushes = true;
            self = new Kinematics(new Vector2(3f, -4f), new Vector2(1f, 2f), 0f, 0f, 0f);
            them = new Kinematics(new Vector2(40f, 0f), Vector2.zero, 0f, 0f, 0f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(temper);

        private static Situation Mines(bool concealed = false, bool kitReady = false, bool mineReady = false,
            bool mineLive = false) =>
            new(1f, 1f, float.PositiveInfinity, hasTarget: true, distance: 15f, myRange: 20f, targetRange: 20f,
                selfConcealed: concealed, kitReady: kitReady, mineReady: mineReady, mineLive: mineLive);

        private BrainDecision FlyMineRun(MineRun run, Situation situation) => FlyMineRun(run, situation, self);

        private BrainDecision FlyMineRun(MineRun run, Situation situation, Kinematics at) =>
            run.Fly(Target, at, them, in situation, temper, Speed, flankSide: 1);

        [Test]
        public void AttackRun_FliesTheHoldRangePastItsGunRange_AndEngages()
        {
            var job = AttackRun.Fly(Target, self, them, GunRange, Margin, Speed);

            Assert.AreEqual(ArchetypeLaws.HoldRangeVelocity(self, them, GunRange + Margin, Speed),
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

        [Test]
        public void MineRun_Hides_ByPressingTheKeystoneWithGunsAndOrdnanceCold()
        {
            var job = FlyMineRun(new MineRun(), Mines(kitReady: true, mineReady: true));

            Assert.AreEqual(KeystoneUse.Press, job.keystone);
            Assert.IsFalse(job.engagePrimary);
            Assert.IsFalse(job.engageSecondary);
        }

        [Test]
        public void MineRun_Pass_AimsPastTheTarget_AndDropsOnlyWithTheTargetCloseBehind()
        {
            var run = new MineRun();
            var job = FlyMineRun(run, Mines(concealed: true, mineReady: true));

            var past = them.pos + (them.pos - self.pos).normalized * temper.passBeyond;
            Assert.AreEqual(ArchetypeRoam.SeekVelocity(self.pos, past, Speed), job.nav.planarVelocity);
            Assert.IsFalse(job.engagePrimary);
            Assert.IsFalse(job.engageSecondary, "the target is ahead");

            var justPast = new Kinematics(them.pos + Vector2.up * (temper.dropBehind * 0.5f), Vector2.up * Speed,
                0f, 0f, 0f);
            Assert.IsTrue(FlyMineRun(run, Mines(concealed: true, mineReady: true), justPast).engageSecondary,
                "the target is close behind");

            var farPast = new Kinematics(them.pos + Vector2.up * (temper.dropBehind + 1f), Vector2.up * Speed,
                0f, 0f, 0f);
            Assert.IsFalse(FlyMineRun(run, Mines(concealed: true, mineReady: true), farPast).engageSecondary,
                "the target is behind but past the drop distance");
        }

        [Test]
        public void MineRun_WithoutHiding_FliesThePassInTheOpen()
        {
            temper.ambushes = false;
            var job = FlyMineRun(new MineRun(), Mines(mineReady: true));

            var past = them.pos + (them.pos - self.pos).normalized * temper.passBeyond;
            Assert.AreEqual(ArchetypeRoam.SeekVelocity(self.pos, past, Speed), job.nav.planarVelocity);
            Assert.AreNotEqual(KeystoneUse.Press, job.keystone, "it never reaches for the keystone");
            Assert.IsFalse(job.engagePrimary);
        }

        [Test]
        public void MineRun_BreaksAway_FromTheTarget_WithOrdnanceCold()
        {
            var job = FlyMineRun(new MineRun(), Mines(mineLive: true));

            var away = (self.pos - them.pos).normalized;
            var velocity = job.nav.planarVelocity;
            Assert.That(Vector2.Dot(velocity.normalized, away), Is.EqualTo(1f).Within(1e-4f));
            Assert.AreEqual(Speed, velocity.magnitude, 1e-4f);
            Assert.IsTrue(job.engagePrimary, "the target is in my primary range");
            Assert.IsFalse(job.engageSecondary);
        }

        [Test]
        public void MineRun_AlternateHidings_FlyTheVanishDrop_WhichDropsOnItsFirstHiddenStep()
        {
            var run = new MineRun();
            var hidden = Mines(concealed: true, mineReady: true);
            var shown = Mines(kitReady: true, mineReady: true);

            Assert.IsFalse(FlyMineRun(run, hidden).engageSecondary, "the first hiding passes over the target ahead");
            FlyMineRun(run, shown);
            Assert.IsTrue(FlyMineRun(run, hidden).engageSecondary, "the next hiding drops where it vanished");
            FlyMineRun(run, shown);
            Assert.IsFalse(FlyMineRun(run, hidden).engageSecondary, "and the one after passes again");
        }
    }
}
#endif
