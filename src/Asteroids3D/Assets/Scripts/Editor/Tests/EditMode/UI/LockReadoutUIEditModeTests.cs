using System;
using Combat.Targeting;
using NUnit.Framework;
using UI;
using UnityEditor;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.EditMode.UI
{
    [Category("UI")]
    public class LockReadoutUIEditModeTests
    {
        private const string PrefabPath = "Assets/Prefabs/UI/Readouts/LockReadout.prefab";

        private sealed class StubLock : ILockStateSource
        {
            public LockState State { get; private set; }
            public event Action<LockState, LockState> OnStateChanged;

            public void Enter(LockState next)
            {
                var previous = State;
                State = next;
                OnStateChanged?.Invoke(previous, next);
            }
        }

        [Test]
        public void Spinner_ShowsOnlyWhileTheLockIsOnCooldown()
        {
            var readout = Object.Instantiate(AssetDatabase.LoadAssetAtPath<LockReadoutUI>(PrefabPath));
            try
            {
                var source = new StubLock();
                var spinner = readout.GetComponentInChildren<Image>(true);

                readout.Initialize(source);
                Assert.IsFalse(spinner.enabled, "idle");

                foreach (var state in new[] { LockState.Locking, LockState.Locked, LockState.Cooldown, LockState.Idle })
                {
                    source.Enter(state);
                    Assert.AreEqual(state == LockState.Cooldown, spinner.enabled, state.ToString());
                }
            }
            finally
            {
                Object.DestroyImmediate(readout.gameObject);
            }
        }
    }
}
