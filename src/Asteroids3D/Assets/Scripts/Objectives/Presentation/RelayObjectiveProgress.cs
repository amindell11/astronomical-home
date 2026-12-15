using UnityEngine;

namespace Objectives.Presentation
{
    public enum RelayObjectiveStage { None, Held, Repair, ApproachGate, Elite }

    public readonly struct RelayObjectiveProgress
    {
        public RelayObjectiveStage Stage { get; }
        public int Completed { get; }
        public Vector3 Center { get; }
        public float Radius { get; }
        public float Fill { get; }
        public bool Inside { get; }

        public RelayObjectiveProgress(RelayObjectiveStage stage, int completed = 0,
            Vector3 center = default, float radius = 0f, float fill = 0f, bool inside = false)
        {
            Stage = stage;
            Completed = completed;
            Center = center;
            Radius = radius;
            Fill = fill;
            Inside = inside;
        }
    }
}
