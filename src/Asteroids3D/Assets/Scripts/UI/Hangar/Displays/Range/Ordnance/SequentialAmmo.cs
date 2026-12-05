using System.Collections.Generic;
using UnityEngine;

namespace UI.Hangar.Displays.Range.Ordnance
{
    internal readonly struct AmmoFill
    {
        public AmmoFill(int count, float progress)
        {
            Count = count;
            Progress = progress;
        }

        public int Count { get; }
        public float Progress { get; }
    }

    /// <summary>
    /// One ordnance rack on the glass. A round comes back each reload, counted from the first
    /// launch, and the next cell fills while it is on the way. That is how a sequential magazine refills.
    /// </summary>
    internal static class SequentialAmmo
    {
        public static AmmoFill At(int max, float reload, IReadOnlyList<float> shots, float time)
        {
            var fired = 0;
            for (var i = 0; i < shots.Count; i++)
                if (time >= shots[i]) fired++;
            if (fired == 0) return new AmmoFill(max, 0f);
            if (reload <= 0f) return new AmmoFill(max - fired, 0f);

            var since = time - shots[0];
            var back = Mathf.Min(fired, Mathf.FloorToInt(since / reload + 1e-6f));
            var count = max - fired + back;
            var progress = count < max ? since / reload % 1f : 0f;
            return new AmmoFill(count, progress);
        }
    }
}
