using System;
using System.Collections;
using NUnit.Framework;
using NUnit.Framework.Interfaces;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Common
{
    /// <summary>
    /// Starts every test under it at one fixed step per rendered frame, before the test's own setup. Waits on game
    /// time then cost CPU instead of seconds, and no test inherits a clock another one left behind. Unscaled time
    /// still follows the real clock. A test that needs real pacing sets <see cref="Time.captureDeltaTime"/> to 0.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class)]
    public sealed class LockedPacingAttribute : NUnitAttribute, IOuterUnityTestAction
    {
        public IEnumerator BeforeTest(ITest test)
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = Time.fixedDeltaTime;
            yield break;
        }

        public IEnumerator AfterTest(ITest test)
        {
            yield break;
        }
    }
}
