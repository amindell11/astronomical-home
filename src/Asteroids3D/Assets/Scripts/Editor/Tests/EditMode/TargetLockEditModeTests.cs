using System.Collections.Generic;
using Combat.Targeting;
using NUnit.Framework;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Targeting")]
    public class TargetLockEditModeTests
    {
        [Test]
        public void ASpentLock_AnnouncesEachStateFromLockingBackToIdle()
        {
            var targetGo = new GameObject("Target");
            try
            {
                var target = new TestTargetable(targetGo.transform);
                var tracker = new TargetLock(0.1f, 0.1f, () => true);
                var transitions = new List<(LockState from, LockState to)>();
                tracker.OnStateChanged += (from, to) => transitions.Add((from, to));

                Assert.IsTrue(tracker.TryStartLock(target));
                tracker.Update(0.2f, true);
                tracker.ConsumeLock();
                tracker.Update(0.01f, true);

                CollectionAssert.AreEqual(
                    new[]
                    {
                        (LockState.Idle, LockState.Locking),
                        (LockState.Locking, LockState.Locked),
                        (LockState.Locked, LockState.Cooldown),
                        (LockState.Cooldown, LockState.Idle)
                    },
                    transitions);
            }
            finally
            {
                Object.DestroyImmediate(targetGo);
            }
        }

        [TestCase(0.749f, false, false)]
        [TestCase(0.75f, false, true)]
        [TestCase(0.90f, true, true)]
        [TestCase(1f, true, false)]
        public void BrokenLock_ReleasesImmediatelyAndRecoversOnlyDuringLateAcquisition(
            float timeInCone, bool conceal, bool expectsRecovery)
        {
            var targetGo = new GameObject("Target");
            try
            {
                var target = new TestTargetable(targetGo.transform);
                var tracker = new TargetLock(1f, 3f, () => true, lateBreakRecovery: 1.5f);
                var releases = 0;
                target.Lock.Released += () => releases++;
                Assert.IsTrue(tracker.TryStartLock(target));
                tracker.Update(timeInCone, true);
                if (conceal)
                {
                    target.Lock.Conceal();
                    target.Lock.Reveal();
                }
                else
                    tracker.Update(0.02f, false);

                Assert.AreEqual(1, releases);
                Assert.IsNull(tracker.CurrentTarget);
                if (expectsRecovery)
                {
                    tracker.Update(1.499f, true);
                    Assert.IsFalse(tracker.TryStartLock(target));
                    tracker.Update(0.002f, true);
                }
                Assert.IsTrue(tracker.TryStartLock(target));
                Assert.AreEqual(0f, tracker.LockProgress);
            }
            finally
            {
                Object.DestroyImmediate(targetGo);
            }
        }

        private sealed class TestTargetable : ITargetable
        {
            public TestTargetable(Transform targetPoint)
            {
                TargetPoint = targetPoint;
            }

            public Transform TargetPoint { get; }
            public LockChannel Lock { get; } = new();
        }
    }
}
