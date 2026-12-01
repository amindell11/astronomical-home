using System;

namespace Combat.Targeting
{
    public class TargetLock
    {
        private const float LateBreakProgress = 0.75f;
        private readonly float lockOnTime;
        private readonly float lockExpiry;
        private readonly Func<bool> canFireCheck;
        private readonly float lateBreakRecovery;

        private float lockTimer;
        private float lockDuration;
        private float recoveryRemaining;

        public event Action<LockState, LockState> OnStateChanged;

        public LockState State { get; private set; } = LockState.Idle;
        public ITargetable CurrentTarget { get; private set; }
        public float LockProgress => State == LockState.Locking && lockOnTime > 0f ? UnityEngine.Mathf.Clamp01(lockTimer / lockOnTime) : 0f;
        public bool IsLocked => State == LockState.Locked;
        public float LockedFor => State == LockState.Locked ? lockDuration : 0f;

        public TargetLock(float lockOnTime, float lockExpiry, Func<bool> canFireCheck, float lateBreakRecovery = 0f)
        {
            this.lockOnTime = lockOnTime;
            this.lockExpiry = lockExpiry;
            this.canFireCheck = canFireCheck;
            this.lateBreakRecovery = lateBreakRecovery;
        }

        public bool CanStartNewLock() => State == LockState.Idle && canFireCheck();

        public void Update(float deltaTime, bool isAcquired)
        {
            switch (State)
            {
                case LockState.Idle:
                    break;
                case LockState.Locking:
                    UpdateLockingState(deltaTime, isAcquired);
                    break;
                case LockState.Locked:
                    UpdateLockedState(deltaTime, isAcquired);
                    break;
                case LockState.Cooldown:
                    UpdateCooldownState(deltaTime);
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public bool TryStartLock(ITargetable candidate)
        {
            if (candidate == null || State != LockState.Idle || candidate.Lock.IsConcealed) return false;

            CurrentTarget = candidate;
            CurrentTarget.Lock.Concealed += BreakLock;
            lockTimer = 0f;
            SetState(LockState.Locking);
            return true;
        }

        public ITargetable ConsumeLock()
        {
            if (!IsLocked) return null;

            var lockedTarget = CurrentTarget;
            ResetLock();
            SetState(LockState.Cooldown);
            return lockedTarget;
        }

        private void UpdateLockingState(float deltaTime, bool isAcquired)
        {
            if (!isAcquired)
            {
                BreakLock();
                return;
            }

            lockTimer += deltaTime;
            CurrentTarget?.Lock.RaiseProgress(LockProgress);

            if (lockTimer < lockOnTime) return;

            SetState(LockState.Locked);
            lockDuration = 0f;
            CurrentTarget?.Lock.RaiseAcquired();
        }

        private void UpdateLockedState(float deltaTime, bool isAcquired)
        {
            lockDuration += deltaTime;
            var lockExpired = lockDuration > lockExpiry;

            if (lockExpired || !isAcquired)
            {
                Cancel();
            }
        }

        private void BreakLock()
        {
            var recovery = LockProgress >= LateBreakProgress ? lateBreakRecovery : 0f;
            ResetLock();
            recoveryRemaining = recovery;
            SetState(recovery > 0f ? LockState.Cooldown : LockState.Idle);
        }

        private void UpdateCooldownState(float deltaTime)
        {
            recoveryRemaining = Math.Max(0f, recoveryRemaining - deltaTime);
            if (recoveryRemaining == 0f && canFireCheck())
                SetState(LockState.Idle);
        }

        /// <summary>Drops any lock in progress or held and returns to Idle (also the respawn reset).</summary>
        public void Cancel()
        {
            ResetLock();
            SetState(LockState.Idle);
        }

        private void ResetLock()
        {
            if (CurrentTarget != null)
            {
                CurrentTarget.Lock.Concealed -= BreakLock;
                CurrentTarget.Lock.RaiseReleased();
            }
            CurrentTarget = null;
            lockTimer = 0f;
            lockDuration = 0f;
            recoveryRemaining = 0f;
        }

        private void SetState(LockState newState)
        {
            if (State == newState) return;
            var previous = State;
            State = newState;
            OnStateChanged?.Invoke(previous, newState);
        }
    }
}
