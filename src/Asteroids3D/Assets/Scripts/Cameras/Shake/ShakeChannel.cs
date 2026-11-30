using System;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Cameras.Shake
{
    /// <summary>
    /// Carries a ship's shakes and Concussion detonations to its flight camera. The canopy also listens for shakes.
    /// </summary>
    public sealed class ShakeChannel
    {
        public event Action<Object, CameraShakeProfile, Vector2> Raised;
        public event Action<Vector3> Impacted;
        public event Action<Object> Released;
        public event Action<Object, float> Scaled;

        public void Raise(Object source, CameraShakeProfile profile, Vector2 direction)
        {
            if (!source) throw new ArgumentNullException(nameof(source));
            if (!profile) throw new ArgumentNullException(nameof(profile));
            Raised?.Invoke(source, profile, direction);
        }

        public void RaiseImpact(Vector3 position) => Impacted?.Invoke(position);

        public void Release(Object source) => Released?.Invoke(source);

        public void Scale(Object source, float strength) => Scaled?.Invoke(source, strength);
    }
}
