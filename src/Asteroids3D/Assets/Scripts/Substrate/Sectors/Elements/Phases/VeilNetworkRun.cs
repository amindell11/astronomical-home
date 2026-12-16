using System;
using Objectives;
using Substrate.Sectors.Activation;
using UnityEngine;

namespace Substrate.Sectors.Elements.Phases
{
    internal sealed class VeilNetworkRun : ObjectiveState
    {
        internal const int SpineBeats = 2;
        internal const float SpineRadius = 32f;
        internal const float ListeningArcRadius = 30f;
        internal const float GateAmbushRadius = 45f;
        internal const float FirstAmbushDelay = 18f;
        internal const float AmbushInterval = 28f;
        internal const float EliteArcGraceSeconds = 12f;
        internal const string SpineOrganName = "NE spine";
        internal const string ListeningArcOrganName = "SE arc";
        internal const string SpineBeatOneEntered = "veil.spine.beat-1.entered";
        internal const string SpineBeatOneCleared = "veil.spine.beat-1.cleared";
        internal const string SpineBeatTwoCleared = "veil.spine.beat-2.cleared";
        internal const string ListeningArcEntered = "veil.arc.entered";
        internal const string ListeningArcSilenced = "veil.arc.silenced";
        internal const string GateApproached = "veil.gate.approached";

        private readonly SectorEventBus bus;
        private readonly Vector2 spineSite;
        private readonly Vector2 listeningArcSite;
        private readonly Vector2 gate;
        private readonly Func<Vector2?> readHero;

        internal VeilNetworkRun(SectorEventBus bus, Vector2 spineSite, Vector2 listeningArcSite, Vector2 gate,
            Func<Vector2?> readHero)
        {
            this.bus = bus;
            this.spineSite = spineSite;
            this.listeningArcSite = listeningArcSite;
            this.gate = gate;
            this.readHero = readHero;
        }

        internal bool SpineEngaged => bus.Get(SpineBeatOneEntered);

        internal int SpineBeatsCleared => bus.Get(SpineBeatTwoCleared) ? 2 : bus.Get(SpineBeatOneCleared) ? 1 : 0;

        internal bool SpineBreached => bus.Get(SpineBeatTwoCleared);

        internal bool ArcEntered => bus.Get(ListeningArcEntered);

        internal bool ArcSilenced => bus.Get(ListeningArcSilenced);

        internal bool GateReached { get; private set; }

        internal Vector3 SpineCenter => GamePlane.PlanePointToWorld(spineSite);

        internal Vector3 ListeningArcCenter => GamePlane.PlanePointToWorld(listeningArcSite);

        internal Vector2 ListeningArcPlane => listeningArcSite;

        public override ObjectiveType StateType => ObjectiveType.Survive;

        public override bool IsComplete => SpineBreached && GateReached;

        public override void Tick(float deltaTime)
        {
            if (bus.Frozen || IsComplete || deltaTime <= 0f) return;
            if (readHero() is not { } hero) return;

            if (!ArcSilenced && !ArcEntered
                && (hero - listeningArcSite).sqrMagnitude <= ListeningArcRadius * ListeningArcRadius)
                bus.Latch(ListeningArcEntered);

            if (!SpineBreached && !SpineEngaged
                && (hero - spineSite).sqrMagnitude <= SpineRadius * SpineRadius)
                bus.Latch(SpineBeatOneEntered);

            if (SpineBreached && !GateReached
                && (hero - gate).sqrMagnitude <= GateAmbushRadius * GateAmbushRadius)
            {
                GateReached = true;
                bus.Latch(GateApproached);
            }
        }
    }
}
