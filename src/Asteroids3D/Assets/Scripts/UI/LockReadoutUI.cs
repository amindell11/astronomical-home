using Combat.Targeting;
using UnityEngine;
using UnityEngine.UI;

namespace UI
{
    /// <summary>
    /// Lock readout widget: a spinner shown while the weapon's lock is on cooldown. One is
    /// generated per lock-capable weapon by <see cref="Weapons.WeaponReadoutBuilder"/>.
    /// </summary>
    public sealed class LockReadoutUI : MonoBehaviour
    {
        [Tooltip("Spinner shown (and rotated) while the lock is on cooldown.")]
        [SerializeField] private Image spinner;

        private ILockStateSource lockSource;

        public void Initialize(ILockStateSource source)
        {
            lockSource = source;
            lockSource.OnStateChanged += HandleStateChanged;
            spinner.enabled = lockSource.State == LockState.Cooldown;
        }

        private void Update()
        {
            if (spinner.enabled) spinner.transform.Rotate(0f, 0f, -360f * Time.unscaledDeltaTime);
        }

        private void OnDestroy() => lockSource.OnStateChanged -= HandleStateChanged;

        private void HandleStateChanged(LockState _, LockState next) => spinner.enabled = next == LockState.Cooldown;
    }
}
