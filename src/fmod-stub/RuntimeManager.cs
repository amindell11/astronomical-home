using UnityEngine;

namespace FMODUnity
{
    public static class RuntimeManager
    {
        public static FMOD.Studio.EventInstance CreateInstance(EventReference eventReference) => default;

        public static FMOD.Studio.EventInstance CreateInstance(string path) => default;

        public static void AttachInstanceToGameObject(FMOD.Studio.EventInstance instance, GameObject gameObject, bool nonRigidbodyVelocity = false) { }

        public static void AttachInstanceToGameObject(FMOD.Studio.EventInstance instance, GameObject gameObject, Rigidbody rigidBody) { }

        public static void DetachInstanceFromGameObject(FMOD.Studio.EventInstance instance) { }

        public static void PlayOneShot(EventReference eventReference, Vector3 position = new Vector3()) { }

        public static void SetListenerLocation(int listenerIndex, GameObject gameObject, GameObject attenuationObject = null, Vector3 velocity = new Vector3()) { }

        public static void PlayOneShotAttached(EventReference eventReference, GameObject gameObject) { }

        public static FMOD.Studio.Bus GetBus(string path) => default;
    }
}
