using System;
using Asteroids.Fields.Core;
using Objectives;
using Objectives.Presentation;
using Substrate.Sectors.Activation;
using UnityEngine;

namespace Substrate.Sectors.Elements.Phases
{
    internal sealed class RepairRelayRun : ObjectiveState
    {
        internal const int Count = 2;
        internal const float Radius = 25f;
        internal const float Seconds = 10f;
        internal const float GateAmbushRadius = 45f;
        internal const string OpeningPickClosed = "relay.opening-pick.closed";
        internal const string OpeningWaveCleared = "relay.opening-wave.cleared";
        internal const string BothRestored = "relay.both.restored";
        internal const string GateApproached = "relay.gate.approached";
        internal static readonly string[] Active = { "relay.first.active", "relay.second.active" };

        private static readonly Vector2[] Offsets = { new(59f, -63f), new(222f, -55f) };

        private readonly SectorEventBus bus;
        private readonly Vector2 start;
        private readonly Vector2 gate;
        private readonly Func<Vector2?> readHero;
        private readonly Func<InteractionPrompt?> readPrompt;
        private readonly Func<bool> autoClosePick;
        private bool pickClosed;
        private float elapsed;

        internal RepairRelayRun(SectorEventBus bus, Vector2 start, Vector2 gate, Func<Vector2?> readHero,
            Func<InteractionPrompt?> readPrompt, Func<bool> autoClosePick)
        {
            this.bus = bus;
            this.start = start;
            this.gate = gate;
            this.readHero = readHero;
            this.readPrompt = readPrompt;
            this.autoClosePick = autoClosePick;
        }

        internal bool PickClosed
        {
            get => pickClosed || autoClosePick?.Invoke() == true;
            set => pickClosed = value;
        }
        internal bool OpeningCleared => bus.Get(OpeningWaveCleared);
        internal int Completed { get; private set; }
        internal bool RelaysRestored => Completed == Count;
        internal bool GateReached { get; private set; }
        internal float Fill => elapsed / Seconds;
        internal bool Inside { get; private set; }
        internal Vector3 Center => GamePlane.PlanePointToWorld(start + Offsets[Completed]);

        public override ObjectiveType StateType => ObjectiveType.Survive;
        public override InteractionPrompt? Prompt => readPrompt();
        public override bool IsComplete => RelaysRestored && GateReached;

        public override void Tick(float deltaTime)
        {
            if (bus.Frozen || !PickClosed || IsComplete || deltaTime <= 0f) return;
            if (!OpeningCleared)
            {
                bus.Latch(OpeningPickClosed);
                return;
            }

            if (RelaysRestored)
            {
                if (readHero() is { } heroPos && (heroPos - gate).sqrMagnitude <= GateAmbushRadius * GateAmbushRadius)
                {
                    GateReached = true;
                    bus.Latch(GateApproached);
                }
                return;
            }

            Inside = readHero() is { } hero && (hero - start - Offsets[Completed]).sqrMagnitude <= Radius * Radius;
            if (!Inside) return;

            bus.Set(Active[Completed], true);
            elapsed += deltaTime;
            if (elapsed < Seconds) return;

            bus.Set(Active[Completed], false);
            Completed++;
            elapsed = 0f;
            Inside = false;
            if (RelaysRestored) bus.Latch(BothRestored);
        }

        internal static ExclusionVolume Clearing(Vector2 start, int index, float radius) =>
            new() { Center = start + Offsets[index], Radius = radius };
    }
}
