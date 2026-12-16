using UnityEngine;

namespace Harness.Hosts
{
    /// <summary>The one sim-semantics rule for harness runs: every rendered frame advances exactly one fixed step at any speed. The host applies it.</summary>
    public static class PacingContract
    {
        public static void Apply()
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = Time.fixedDeltaTime;
        }
    }
}
