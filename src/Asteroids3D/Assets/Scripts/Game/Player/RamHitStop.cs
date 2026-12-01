using System;
using System.Collections;
using Cameras;
using Ships.Keystones.Kits;
using UnityEngine;

namespace Game.Player
{
    internal sealed class RamHitStop : IDisposable
    {
        private readonly RamImpactFeel feel;
        private readonly RamDash ram;
        private readonly ObserverCam observer;
        private readonly ClockStops clock;
        private IDisposable hold;
        private Coroutine timer;

        internal RamHitStop(RamDash ram, ObserverCam observer, ClockStops clock, RamImpactFeel feel)
        {
            if (!feel) throw new ArgumentNullException(nameof(feel));
            this.feel = feel;
            this.ram = ram;
            this.observer = observer;
            this.clock = clock;
            ram.Contacted += OnContact;
        }

        private void OnContact(Vector3 point)
        {
            if (feel.holdSeconds <= 0f || hold != null || !observer.isActiveAndEnabled || !observer.Cam.isActiveAndEnabled ||
                !CameraUtils.InView(observer.Cam, point)) return;

            hold = clock.Hold();
            timer = observer.StartCoroutine(ReleaseAt(Time.realtimeSinceStartupAsDouble + feel.holdSeconds));
        }

        private IEnumerator ReleaseAt(double end)
        {
            do { yield return null; } while (Time.realtimeSinceStartupAsDouble < end);
            hold.Dispose();
            hold = null;
            timer = null;
        }

        public void Dispose()
        {
            ram.Contacted -= OnContact;
            if (timer != null && observer) observer.StopCoroutine(timer);
            timer = null;
            hold?.Dispose();
            hold = null;
        }
    }
}
