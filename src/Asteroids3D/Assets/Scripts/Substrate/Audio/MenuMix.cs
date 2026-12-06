using FMOD.Studio;
using FMODUnity;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace Substrate.Audio
{
    /// <summary>
    /// The mix while a screen holds the run. Ongoing world audio plays on through the Menu snapshot's
    /// low-pass; a conditional sustain, a loop started and stopped by a live condition the stopped clock
    /// would freeze, reads <see cref="Held"/> as its condition being off, so it releases and follows live
    /// state once the screen closes. Process-wide like the FMOD mixer it fronts; interim until
    /// world-scoped state has a home.
    /// </summary>
    public static class MenuMix
    {
        public const string Snapshot = "snapshot:/Menu";

        private static EventInstance snapshot;

        public static bool Held { get; private set; }

        public static void Set(bool held)
        {
            if (Held == held) return;
            Held = held;
            if (held)
            {
                snapshot = RuntimeManager.CreateInstance(Snapshot);
                snapshot.start();
                return;
            }
            snapshot.stop(STOP_MODE.ALLOWFADEOUT);
            snapshot.release();
            snapshot = default;
        }
    }
}
