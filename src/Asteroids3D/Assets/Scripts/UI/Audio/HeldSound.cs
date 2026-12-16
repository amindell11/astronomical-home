using FMOD.Studio;
using FMODUnity;
using STOP_MODE = FMOD.Studio.STOP_MODE;

namespace UI.Audio
{
    internal static class HeldSound
    {
        internal static void Start(ref EventInstance sound, EventReference reference)
        {
            if (sound.isValid()) return;
            sound = RuntimeManager.CreateInstance(reference);
            sound.start();
        }

        internal static void Stop(ref EventInstance sound)
        {
            if (!sound.isValid()) return;
            sound.stop(STOP_MODE.ALLOWFADEOUT);
            sound.release();
            sound = default;
        }
    }
}
