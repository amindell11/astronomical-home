using System;
using System.Collections;
using Cameras;
using Ships.Keystones.Kits;
using UnityEngine;

namespace Game.Player
{
    internal sealed class RamHitStop : IDisposable
    {
        private const double Duration = .09;
        private readonly RamDash ram;
        private readonly ObserverCam observer;
        private readonly ClockStops clock;
        private IDisposable hold;
        private Coroutine timer;

        internal RamHitStop(RamDash ram, ObserverCam observer, ClockStops clock)
        {
            this.ram = ram;
            this.observer = observer;
            this.clock = clock;
            ram.Contacted += OnContact;
        }

        private void OnContact(Vector3 point)
        {
            if (hold != null || !observer.isActiveAndEnabled || !observer.Cam.isActiveAndEnabled ||
                !CameraUtils.InView(observer.Cam, point)) return;

            hold = clock.Hold();
            timer = observer.StartCoroutine(ReleaseAt(Time.realtimeSinceStartupAsDouble + Duration));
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
