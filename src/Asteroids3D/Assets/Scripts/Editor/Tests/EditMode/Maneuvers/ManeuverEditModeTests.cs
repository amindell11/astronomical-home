#if UNITY_EDITOR
using AI.Maneuvers;
using AI.Pilots;
using AI.Tactics;
using Movement;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode.Maneuvers
{
    [Category("AI")]
    public class ManeuverEditModeTests
    {
        private const float Speed = 12f;
        private const float GunRange = 10f;

        private TacticsSettings temper;
        private Kinematics self;
        private Kinematics them;

        [SetUp]
        public void SetUp()
        {
            temper = ScriptableObject.CreateInstance<TacticsSettings>();
            temper.attackRunMargin = 4f;
            self = new Kinematics(new Vector2(3f, -4f), new Vector2(1f, 2f), 0f, 0f, 0f);
            them = new Kinematics(new Vector2(40f, 0f), Vector2.zero, 0f, 0f, 0f);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(temper);

        private static Situation Fight(bool inTargetsCone) =>
            new(1f, 1f, float.PositiveInfinity, hasTarget: true, distance: 15f, targetRange: 20f,
                inTargetsCone: inTargetsCone, alliesInLane: 0);

        private ManeuverFrame Frame(Situation situation) => Frame(situation, self);

        private ManeuverFrame Frame(Situation situation, Kinematics at) =>
            new(at, them, situation, temper, Speed, maxSpeed: 20f, speedFraction: 0.8f, gunRange: GunRange,
                flankSide: 1, place: 0, wounded: false);

        private static Situation Mines(bool concealed = false, bool kitReady = false, bool mineReady = false,
            bool mineLive = false) =>
            new(1f, 1f, float.PositiveInfinity, hasTarget: true, distance: 15f, myRange: 20f, targetRange: 20f,
                selfConcealed: concealed, kitReady: kitReady, mineReady: mineReady, mineLive: mineLive);

        [Test]
        public void AttackRun_FliesTheHoldRangePastItsGunRange_AndEngages()
        {
            var frame = Frame(Fight(inTargetsCone: false));
            var step = new AttackRun().Fly(in frame);

            Assert.AreEqual(RangerBrain.HoldRangeVelocity(self, them, GunRange + temper.attackRunMargin, Speed),
                step.velocity);
            Assert.IsTrue(step.engages);
        }

        [Test]
        public void StandOff_DoesNotEngage_InTheTargetsCone()
        {
            var frame = Frame(Fight(inTargetsCone: true));
            var step = new StandOff().Fly(in frame);

            Assert.IsFalse(step.engages);
        }

        [Test]
        public void BreakOff_CallsFleeOnce_AndDoesNotEngage()
        {
            var calls = 0;
            var frame = Frame(Fight(inTargetsCone: false));
            var step = new BreakOff((_, _, _) =>
            {
                calls++;
                return Vector2.left;
            }).Fly(in frame);

            Assert.AreEqual(1, calls);
            Assert.IsFalse(step.engages);
        }

        [Test]
        public void MineRun_Hides_ByBoostingWithGunsAndOrdnanceCold()
        {
            var frame = Frame(Mines(kitReady: true, mineReady: true));
            var step = new MineRun().Fly(in frame);

            Assert.IsTrue(step.boost);
            Assert.IsFalse(step.engages);
            Assert.IsFalse(step.engagesOrdnance);
        }

        [Test]
        public void MineRun_Pass_AimsPastTheTarget_AndDropsOnlyWithTheTargetCloseBehind()
        {
            var run = new MineRun();
            var ahead = Frame(Mines(concealed: true, mineReady: true));
            var step = run.Fly(in ahead);

            var past = them.pos + (them.pos - self.pos).normalized * temper.passBeyond;
            Assert.AreEqual(ArchetypeRoam.SeekVelocity(self.pos, past, Speed), step.velocity);
            Assert.IsFalse(step.engages);
            Assert.IsFalse(step.engagesOrdnance, "the target is ahead");

            var justPast = new Kinematics(them.pos + Vector2.up * (temper.dropBehind * 0.5f), Vector2.up * Speed,
                0f, 0f, 0f);
            var behind = Frame(Mines(concealed: true, mineReady: true), justPast);
            Assert.IsTrue(run.Fly(in behind).engagesOrdnance, "the target is close behind");

            var farPast = new Kinematics(them.pos + Vector2.up * (temper.dropBehind + 1f), Vector2.up * Speed,
                0f, 0f, 0f);
            var far = Frame(Mines(concealed: true, mineReady: true), farPast);
            Assert.IsFalse(run.Fly(in far).engagesOrdnance, "the target is behind but past the drop distance");
        }

        [Test]
        public void MineRun_BreaksAway_FromTheTarget_WithOrdnanceCold()
        {
            var frame = Frame(Mines(mineLive: true));
            var step = new MineRun().Fly(in frame);

            var away = (self.pos - them.pos).normalized;
            Assert.That(Vector2.Dot(step.velocity.normalized, away), Is.EqualTo(1f).Within(1e-4f));
            Assert.AreEqual(Speed, step.velocity.magnitude, 1e-4f);
            Assert.IsTrue(step.engages, "the target is in my primary range");
            Assert.IsFalse(step.engagesOrdnance);
        }

        [Test]
        public void MineRun_AlternateHidings_FlyTheVanishDrop_WhichDropsOnItsFirstHiddenStep()
        {
            var run = new MineRun();
            var hidden = Frame(Mines(concealed: true, mineReady: true));
            var shown = Frame(Mines(kitReady: true, mineReady: true));

            Assert.IsFalse(run.Fly(in hidden).engagesOrdnance, "the first hiding passes over the target ahead");
            run.Fly(in shown);
            Assert.IsTrue(run.Fly(in hidden).engagesOrdnance, "the next hiding drops where it vanished");
            run.Fly(in shown);
            Assert.IsFalse(run.Fly(in hidden).engagesOrdnance, "and the one after passes again");
        }
    }
}
#endif
