using UnityEngine;

namespace Objectives.Presentation
{
    public enum GuardedSiteObjectiveStage { None, Approach, Elite }

    public readonly struct GuardedSiteObjectiveProgress
    {
        public GuardedSiteObjectiveStage Stage { get; }
        public Vector3 Target { get; }
        public Vector3? SecondaryTarget { get; }

        public GuardedSiteObjectiveProgress(GuardedSiteObjectiveStage stage, Vector3 target, Vector3? secondaryTarget = null)
        {
            Stage = stage;
            Target = target;
            SecondaryTarget = secondaryTarget;
        }
    }
}
