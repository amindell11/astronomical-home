#if UNITY_EDITOR
using NUnit.Framework;
using Game;
using UnityEngine;

namespace Tests.PlayMode.Bootstrap
{
    public class ClockStopsPlayModeTests
    {
        [TearDown]
        public void TearDown() => Time.timeScale = 1f;

#if ASTRO_FMOD
        [Test]
        public void ScreenHolds_PauseWorldUntilTheLastScreenCloses()
        {
            var clock = new ClockStops();
            try
            {
                var hitStop = clock.Hold();
                AssertWorldPaused(false);
                var pick = clock.HoldForScreen();
                AssertWorldPaused(true);
                var pause = clock.HoldForScreen();
                pick.Dispose();
                AssertWorldPaused(true);
                pause.Dispose();
                AssertWorldPaused(false);
                Assert.AreEqual(0f, Time.timeScale, "the hit stop still holds the clock");
                hitStop.Dispose();
                var nextPick = clock.HoldForScreen();
                AssertWorldPaused(true);
                clock.ReleaseAll();
                AssertWorldPaused(false);
                nextPick.Dispose();
                AssertWorldPaused(false);
            }
            finally { clock.ReleaseAll(); }
        }

        private static void AssertWorldPaused(bool expected)
        {
            FMODUnity.RuntimeManager.StudioSystem.flushCommands();
            var world = FMODUnity.RuntimeManager.GetBus(Game.Audio.MixBuses.World);
            Assert.AreEqual(FMOD.RESULT.OK, world.getPaused(out var paused));
            Assert.AreEqual(expected, paused);
            var reverb = FMODUnity.RuntimeManager.GetBus(Game.Audio.MixBuses.Reverb);
            Assert.AreEqual(FMOD.RESULT.OK, reverb.getPaused(out var reverbPaused));
            Assert.AreEqual(expected, reverbPaused, "the world-only return cannot sustain through pause");
            FMODUnity.RuntimeManager.GetBus(Game.Audio.MixBuses.Ui).getPaused(out var uiPaused);
            FMODUnity.RuntimeManager.GetBus(Game.Audio.MixBuses.Music).getPaused(out var musicPaused);
            Assert.IsFalse(uiPaused, "menu audio stays live");
            Assert.IsFalse(musicPaused, "music stays live");
        }
#endif

        [Test]
        public void ReleasingPause_KeepsTimeStoppedUntilThePickReleases()
        {
            Time.timeScale = .5f;
            var clock = new ClockStops();
            var pick = clock.Hold();
            var pause = clock.Hold();

            Assert.AreEqual(0f, Time.timeScale);
            pause.Dispose();
            Assert.AreEqual(0f, Time.timeScale, "the pick still holds the clock");
            Assert.IsTrue(clock.Stopped);
            pick.Dispose();
            Assert.AreEqual(.5f, Time.timeScale);
            Assert.IsFalse(clock.Stopped);
        }

        [Test]
        public void DisposingAHoldTwice_ChangesNothing()
        {
            Time.timeScale = .5f;
            var clock = new ClockStops();
            var pick = clock.Hold();
            var pause = clock.Hold();

            pause.Dispose();
            pause.Dispose();
            Assert.AreEqual(0f, Time.timeScale, "a second dispose does not release the pick");
            pick.Dispose();
            pick.Dispose();
            Assert.AreEqual(.5f, Time.timeScale);
            Assert.IsFalse(clock.Stopped);
        }

        [Test]
        public void Slow_RunsAtItsScaleOfTheRunningSpeed_AndFollowsItsChanges()
        {
            Time.timeScale = .5f;
            var clock = new ClockStops();
            var slow = clock.Slow(.2f);

            Assert.AreEqual(.1f, Time.timeScale, 1e-6f);
            Assert.IsFalse(clock.Stopped, "a slow is not a stop");
            slow.Scale = .6f;
            Assert.AreEqual(.3f, Time.timeScale, 1e-6f);
            slow.Dispose();
            Assert.AreEqual(.5f, Time.timeScale);
        }

        [Test]
        public void StopOverASlow_HoldsTimeStill_AndTheSlowEndingCannotRestartIt()
        {
            Time.timeScale = 1f;
            var clock = new ClockStops();
            var slow = clock.Slow(.2f);
            var pause = clock.Hold();

            Assert.AreEqual(0f, Time.timeScale);
            slow.Scale = .8f;
            slow.Dispose();
            Assert.AreEqual(0f, Time.timeScale, "the pause still holds the clock");
            pause.Dispose();
            Assert.AreEqual(1f, Time.timeScale);
        }

        [Test]
        public void ReleaseAll_RestoresTheSavedScale()
        {
            Time.timeScale = .5f;
            var clock = new ClockStops();
            var hold = clock.Hold();
            clock.Hold();

            clock.ReleaseAll();
            Assert.AreEqual(.5f, Time.timeScale);
            Assert.IsFalse(clock.Stopped);
            hold.Dispose();
            Assert.AreEqual(.5f, Time.timeScale, "a leftover dispose does not move the clock");
        }
    }
}
#endif
