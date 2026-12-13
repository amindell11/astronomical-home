using UnityEngine;

namespace Objectives.Presentation
{
    public enum GuardedSiteObjectiveStage { None, Approach, Fight, Elite }

    public readonly struct GuardedSiteObjectiveProgress
    {
        public GuardedSiteObjectiveStage Stage { get; }
        public Vector3 Target { get; }

        public GuardedSiteObjectiveProgress(GuardedSiteObjectiveStage stage, Vector3 target)
        {
            Stage = stage;
            Target = target;
        }
    }
}
