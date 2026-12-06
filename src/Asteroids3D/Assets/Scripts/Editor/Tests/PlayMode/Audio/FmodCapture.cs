#if UNITY_EDITOR && ASTRO_FMOD
using System.Collections;
using FMOD.Studio;
using FMODUnity;
using NUnit.Framework;
using UnityEngine;

namespace Tests.PlayMode.Audio
{
    /// <summary>
    /// Phases of a WAVWRITER capture: each logs the mixer's output sample, which is the sample's
    /// position in fmodoutput.wav, and holds long enough to hear.
    /// </summary>
    public static class FmodCapture
    {
        public static IEnumerator Phase(string label, float seconds)
        {
            RuntimeManager.StudioSystem.flushCommands();
            RuntimeManager.CoreSystem.getMasterChannelGroup(out var master);
            master.getDSPClock(out var sample, out _);
            RuntimeManager.CoreSystem.getSoftwareFormat(out var rate, out _, out _);
            Debug.Log($"[FMOD capture] phase={label} sample={sample} rate={rate}");
            yield return new WaitForSecondsRealtime(seconds);
        }

        public static int Instances(string eventPath)
        {
            RuntimeManager.StudioSystem.flushCommands();
            RuntimeManager.GetEventDescription(eventPath).getInstanceList(out var instances);
            return instances.Length;
        }

        public static int Sounding(string eventPath)
        {
            RuntimeManager.StudioSystem.flushCommands();
            RuntimeManager.GetEventDescription(eventPath).getInstanceList(out var instances);
            var sounding = 0;
            foreach (var instance in instances)
            {
                instance.getPlaybackState(out var state);
                if (state is PLAYBACK_STATE.PLAYING or PLAYBACK_STATE.STARTING or PLAYBACK_STATE.SUSTAINING) sounding++;
            }
            return sounding;
        }

        public static void AssertWorldPlaysOn()
        {
            RuntimeManager.StudioSystem.flushCommands();
            RuntimeManager.GetBus(Game.Audio.MixBuses.World).getPaused(out var paused);
            Assert.IsFalse(paused, "world audio plays on through a menu");
            RuntimeManager.GetBus("bus:/Reverb").getPaused(out var reverbPaused);
            Assert.IsFalse(reverbPaused, "the reverb return plays on through a menu");
        }
    }
}
#endif
