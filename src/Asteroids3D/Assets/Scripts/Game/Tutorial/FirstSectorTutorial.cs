using System;
using System.Collections.Generic;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Elements.Hunt;
using Ships;
using UI;
using UI.Prompts;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// After the station overview, each controls step runs until its inputs are used or its visible time expires.
    /// The host holds the hunt through the patrol warning and resumes it when the camera returns.
    /// </summary>
    internal sealed class FirstSectorTutorial
    {
        public static string StationsText(IReadOnlyList<StationKind> kinds)
        {
            if (kinds == null || kinds.Count == 0)
                throw new ArgumentException("The stations card needs at least one kind.", nameof(kinds));
            var parts = new List<string>();
            foreach (var kind in kinds) parts.Add(Does(kind));
            return "FLY IN BEFORE THE ALARM\n" + string.Join("\n", parts);
        }

        public const string IntroText = "WATCH THE SIGHT CONE\nKeep an asteroid between you and the patrol to stay hidden.";
        public const string WavesText = "WAVES OF ENEMIES ARE COMING. SURVIVE THEM AND REACH EXTRACTION.";

        private enum Step { Movement, Weapons, Intro, Hunting, Done }

        private readonly Overlay overlay;
        private readonly SectorHunt hunt;
        private readonly float wavesCardSeconds;
        private readonly float promptStepSeconds;
        private IReadOnlyList<FirstRunPrompt> lines;
        private Step step;
        private bool ended;
        private float stepShownSeconds;
        private bool stepTimedOut;

        public FirstSectorTutorial(Overlay overlay, SectorHunt hunt, float wavesCardSeconds, float promptStepSeconds)
        {
            this.overlay = overlay;
            this.hunt = hunt;
            this.wavesCardSeconds = wavesCardSeconds;
            this.promptStepSeconds = promptStepSeconds;
            lines = overlay.ShowMovementPrompts(() => ended || stepTimedOut);
        }

        public bool IntroDue => step == Step.Intro;

        public Ship Patrol
        {
            get
            {
                foreach (var ship in hunt.Spawned)
                    if (ship && ship.gameObject.activeInHierarchy) return ship;
                return null;
            }
        }

        public void Tick()
        {
            if (!stepTimedOut && (step == Step.Movement || step == Step.Weapons))
            {
                if (!overlay.PromptsWaiting)
                    stepShownSeconds += Time.unscaledDeltaTime;
                if (stepShownSeconds >= promptStepSeconds)
                    stepTimedOut = true;
            }

            switch (step)
            {
                case Step.Movement when Gone(lines):
                    stepShownSeconds = 0f;
                    stepTimedOut = false;
                    lines = overlay.ShowFirstRunPrompts(() => ended || stepTimedOut);
                    step = Step.Weapons;
                    break;
                case Step.Weapons when Gone(lines):
                    step = Step.Intro;
                    break;
                case Step.Hunting when hunt.Alarmed:
                    var until = Time.unscaledTime + wavesCardSeconds;
                    overlay.ShowTutorialCard(WavesText, TutorialCard.Spot.UnderBanner, () => ended || Time.unscaledTime >= until);
                    step = Step.Done;
                    break;
            }
        }

        public void IntroDone() => step = Step.Hunting;

        public void End() => ended = true;

        private static string Does(StationKind kind) => kind switch
        {
            StationKind.Repair => "REPAIR   Patch your hull",
            StationKind.Mod => "MOD   Install an upgrade",
            StationKind.Armory => "ARMORY   Change a weapon",
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "A station kind with no tutorial line."),
        };

        private static bool Gone(IReadOnlyList<FirstRunPrompt> shown)
        {
            foreach (var line in shown)
                if (line) return false;
            return true;
        }
    }
}
