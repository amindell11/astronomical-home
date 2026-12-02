using System;
using UnityEngine.Profiling;

namespace Tests.Common
{
    public static class AllocationProbe
    {
        public static int LowestBatchCount(Action action)
        {
            const int iterations = 128;
            for (var i = 0; i < iterations; i++) action();

            var recorder = Recorder.Get("GC.Alloc");
            if (!recorder.isValid) throw new InvalidOperationException("GC.Alloc recorder is unavailable.");
            recorder.enabled = false;
            recorder.FilterToCurrentThread();
            var lowest = int.MaxValue;
            try
            {
                // Editor noise can add isolated samples; require a clean warmed batch.
                for (var batch = 0; batch < 3; batch++)
                {
                    recorder.enabled = true;
                    try
                    {
                        for (var i = 0; i < iterations; i++) action();
                    }
                    finally { recorder.enabled = false; }

                    lowest = Math.Min(lowest, recorder.sampleBlockCount);
                }
            }
            finally { recorder.CollectFromAllThreads(); }

            return lowest;
        }
    }
}
