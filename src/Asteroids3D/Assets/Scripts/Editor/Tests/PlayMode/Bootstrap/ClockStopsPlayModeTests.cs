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

        [Test]
        public void ScreenHolds_HoldTheMenuMixUntilTheLastScreenCloses()
        {
            var clock = new ClockStops();
            try
            {
                var hitStop = clock.Hold();
                AssertMenuMix(false);
                var pick = clock.HoldForScreen();
                AssertMenuMix(true);
                var pause = clock.HoldForScreen();
                pick.Dispose();
                AssertMenuMix(true);
                pause.Dispose();
                AssertMenuMix(false);
                Assert.AreEqual(0f, Time.timeScale, "the hit stop still holds the clock");
                hitStop.Dispose();
                var nextPick = clock.HoldForScreen();
                AssertMenuMix(true);
                clock.ReleaseAll();
                AssertMenuMix(false);
                nextPick.Dispose();
                AssertMenuMix(false);
            }
            finally { clock.ReleaseAll(); }
        }

        private static void AssertMenuMix(bool held)
        {
            Assert.AreEqual(held, Substrate.Audio.MenuMix.Held);
#if ASTRO_FMOD
            Tests.PlayMode.Audio.FmodCapture.AssertWorldPlaysOn();
            FMODUnity.RuntimeManager.GetEventDescription(Substrate.Audio.MenuMix.Snapshot)
                .getInstanceList(out var instances);
            var sounding = 0;
            foreach (var instance in instances)
            {
                instance.getPlaybackState(out var state);
                if (state is FMOD.Studio.PLAYBACK_STATE.PLAYING or FMOD.Studio.PLAYBACK_STATE.STARTING)
                    sounding++;
            }
            Assert.AreEqual(held ? 1 : 0, sounding, "the Menu snapshot sounds exactly while held");
            FMODUnity.RuntimeManager.GetBus(Game.Audio.MixBuses.Ui).getPaused(out var uiPaused);
            FMODUnity.RuntimeManager.GetBus(Game.Audio.MixBuses.Music).getPaused(out var musicPaused);
            Assert.IsFalse(uiPaused, "menu audio stays live");
            Assert.IsFalse(musicPaused, "music stays live");
#endif
        }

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
