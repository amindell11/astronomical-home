using System;
using Objectives;
using Substrate.Sectors.Activation;
using UnityEngine;

namespace Substrate.Sectors.Elements.Phases
{
    internal sealed class AmbushCorridor : ObjectiveState
    {
        internal const int AmbushCount = 2;
        internal const int MinionsPerAmbush = 2;
        internal const float GateAmbushRadius = 45f;
        internal static readonly float[] TriggerProgress = { 0.28f, 0.62f };
        internal static readonly string[] AmbushTriggered = { "ambush.first.triggered", "ambush.second.triggered" };
        internal const string GateApproached = "ambush.gate.approached";

        private readonly SectorEventBus bus;
        private readonly Vector2 start;
        private readonly Vector2 gate;
        private readonly Func<Vector2?> readHero;

        internal AmbushCorridor(SectorEventBus bus, Vector2 start, Vector2 gate, Func<Vector2?> readHero)
        {
            this.bus = bus;
            this.start = start;
            this.gate = gate;
            this.readHero = readHero;
        }

        internal int TriggeredCount { get; private set; }
        internal bool GateReached { get; private set; }

        public override ObjectiveType StateType => ObjectiveType.Survive;
        public override bool IsComplete => GateReached;

        internal static float Progress(Vector2 point, Vector2 start, Vector2 gate)
        {
            var span = gate - start;
            return span.sqrMagnitude <= 1e-4f ? 1f : Vector2.Dot(point - start, span) / span.sqrMagnitude;
        }

        public override void Tick(float deltaTime)
        {
            if (bus.Frozen || IsComplete || deltaTime <= 0f) return;
            if (readHero() is not { } heroPos) return;
            if ((heroPos - gate).sqrMagnitude <= GateAmbushRadius * GateAmbushRadius)
            {
                GateReached = true;
                bus.Latch(GateApproached);
                return;
            }

            var progress = Progress(heroPos, start, gate);
            while (TriggeredCount < AmbushCount && progress >= TriggerProgress[TriggeredCount])
            {
                bus.Latch(AmbushTriggered[TriggeredCount]);
                TriggeredCount++;
            }
        }
    }
}
