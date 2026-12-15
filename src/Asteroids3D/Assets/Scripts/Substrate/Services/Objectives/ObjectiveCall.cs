using Objectives;
using Objectives.Presentation;

namespace Substrate.Services.Objectives
{
    /// <summary>
    /// The one home for the objective line's priority: the guided opening's mod station first, then in a
    /// lull a wanted repair, then wanted upgrades or the open lull beacon. The top band, the find
    /// pointers and the lull beacon read it each frame, so it walks the finds without allocating.
    /// </summary>
    public static class ObjectiveCall
    {
        public static ObjectiveCallKind Of(IObjectiveService objectives)
        {
            var progress = objectives.SpineTracker?.PhaseProgress;
            if (progress is not { } phase) return ObjectiveCallKind.None;
            if (phase.GuardedSite.Stage != GuardedSiteObjectiveStage.None) return ObjectiveCallKind.None;
            if (phase.Relay.Stage is RelayObjectiveStage.Repair or RelayObjectiveStage.ApproachGate or RelayObjectiveStage.Elite)
                return ObjectiveCallKind.None;
            if (phase.Hunt == HuntReading.Held) return ObjectiveCallKind.FlyToModStation;
            if (!InLull(objectives, phase)) return ObjectiveCallKind.None;
            if (AnyWanted(objectives, FindOffer.Repair)) return ObjectiveCallKind.Repair;
            if (AnyWanted(objectives, FindOffer.Upgrade) || objectives.SpineTarget) return ObjectiveCallKind.Upgrades;
            return ObjectiveCallKind.None;
        }

        public static bool Pulses(ObjectiveCallKind call, FindMarker find) => call switch
        {
            ObjectiveCallKind.FlyToModStation => find.Offer == FindOffer.Upgrade,
            ObjectiveCallKind.Repair => find.Offer == FindOffer.Repair && find.Wanted,
            ObjectiveCallKind.Upgrades => find.Offer == FindOffer.Upgrade && find.Wanted,
            _ => false,
        };

        // The elite fight also reads EliteIn once the table is done, so the spine must still be surviving.
        private static bool InLull(IObjectiveService objectives, SectorPhaseProgress phase) =>
            phase.Hunt == HuntReading.None && !phase.ExtractionOpen
            && phase.Caption is PhaseCaption.Lull or PhaseCaption.EliteIn
            && objectives.SpineState == ObjectiveType.Survive;

        private static bool AnyWanted(IObjectiveService objectives, FindOffer offer)
        {
            var finds = objectives.Finds;
            for (var i = 0; i < finds.Count; i++)
                if (finds[i].Offer == offer && finds[i].Wanted) return true;
            return false;
        }
    }
}
