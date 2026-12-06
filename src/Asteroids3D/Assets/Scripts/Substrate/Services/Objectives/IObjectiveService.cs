using System;
using System.Collections.Generic;
using Objectives;
using Objectives.Presentation;
using UnityEngine;

namespace Substrate.Services.Objectives
{
    public interface IObjectiveService
    {
        ObjectiveTracker SpineTracker { get; }

        ObjectiveType? SpineState { get; }

        string SpineStep { get; }

        // The spine owner mutates the target through its handle; UI subscribers (the minimap marker) read it here.
        Transform SpineTarget { get; }

        event Action<Transform> OnSpineTargetChanged;

        SpineObjectiveHandle SetSpineObjective(
            MissionDefinition mission,
            IReadOnlyDictionary<string, Func<ObjectiveState>> builders,
            Transform target = null,
            Func<SectorPhaseProgress> phaseProgress = null);

        event Action<ObjectiveType, ObjectiveType> OnSpineStateChanged;

        // Step-level (string ids); fires for same-type step transitions and on install with the initial step.
        event Action<string> OnSpineStepChanged;

        LocalObjectiveHandle OpenLocal(
            MissionDefinition mission,
            IReadOnlyDictionary<string, Func<ObjectiveState>> builders,
            Transform target = null);

        IReadOnlyList<LocalObjectiveHandle> Locals { get; }

        FindMarker MarkFind(Transform target, Sprite icon, Color colour, FindOffer offer);

        IReadOnlyList<FindMarker> Finds { get; }

        SectorBoost ShowBoost(string label, float endsAt);

        SectorBoost HoldBoost(string label);

        IReadOnlyList<SectorBoost> Boosts { get; }

        void ClearAll();
    }
}
