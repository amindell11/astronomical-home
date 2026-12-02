using System;
using System.Collections.Generic;
using Game.Player;
using Substrate.Sectors.Elements.Hunt;
using Ships;
using UI;
using UI.Prompts;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// The guided first sector while the player flies. The goal card and the movement lines show at once; the
    /// weapon lines follow, each step ending when its inputs are used or its visible time expires. The player's
    /// first thrust or strafe resumes the hunt the host holds, and lets the goal card go once read; the sight-cone
    /// card follows when the first patrol is in view. <see cref="CardsDone"/> lets the companion's opening lines
    /// follow the cards.
    /// </summary>
    internal sealed class FirstSectorTutorial
    {
        public const string GoalText = "REACH THE MOD STATION\nTake an upgrade before the alarm.";
        public const string IntroText = "WATCH THE SIGHT CONE\nKeep the asteroid between you and the patrol to stay hidden.";
        public const string WavesText = "WAVES OF ENEMIES ARE COMING. SURVIVE THEM AND REACH EXTRACTION.";

        private enum Step { Movement, Weapons, Done }

        private enum Card { Goal, Patrol, Showing, Done }

        private readonly Overlay overlay;
        private readonly IFlightInput input;
        private readonly SectorHunt hunt;
        private readonly Camera view;
        private readonly float goalCardSeconds;
        private readonly float patrolCardSeconds;
        private readonly float wavesCardSeconds;
        private readonly float promptStepSeconds;
        private readonly float goalShownAt;
        private IReadOnlyList<FirstRunPrompt> lines;
        private Step step;
        private Card card;
        private bool wavesShown;
        private bool flown;
        private bool ended;
        private float stepShownSeconds;
        private bool stepTimedOut;
        private float patrolCardUntil;

        public FirstSectorTutorial(Overlay overlay, IFlightInput input, SectorHunt hunt, Camera view,
            float goalCardSeconds, float patrolCardSeconds, float wavesCardSeconds, float promptStepSeconds)
        {
            this.overlay = overlay;
            this.input = input ?? throw new ArgumentNullException(nameof(input));
            this.hunt = hunt;
            this.view = view;
            this.goalCardSeconds = goalCardSeconds;
            this.patrolCardSeconds = patrolCardSeconds;
            this.wavesCardSeconds = wavesCardSeconds;
            this.promptStepSeconds = promptStepSeconds;
            goalShownAt = Time.unscaledTime;
            overlay.ShowTutorialCard(GoalText, TutorialCard.Spot.High, GoalRead);
            lines = overlay.ShowMovementPrompts(() => ended || stepTimedOut);
        }

        public bool CardsDone => card == Card.Done;

        public void Tick()
        {
            if (!flown && (input.Thrust != 0f || input.Strafe != 0f))
            {
                flown = true;
                hunt.Resume();
            }

            if (!stepTimedOut && step != Step.Done)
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
                    step = Step.Done;
                    break;
            }

            switch (card)
            {
                case Card.Goal when GoalRead():
                    card = Card.Patrol;
                    break;
                case Card.Patrol when hunt.Alarmed || !Patrol:
                    card = Card.Done;
                    break;
                case Card.Patrol when InView(Patrol):
                    patrolCardUntil = Time.unscaledTime + patrolCardSeconds;
                    overlay.ShowTutorialCard(IntroText, TutorialCard.Spot.High, PatrolCardRead);
                    card = Card.Showing;
                    break;
                case Card.Showing when PatrolCardRead():
                    card = Card.Done;
                    break;
            }

            if (!wavesShown && hunt.Alarmed)
            {
                var until = Time.unscaledTime + wavesCardSeconds;
                overlay.ShowTutorialCard(WavesText, TutorialCard.Spot.UnderBanner,
                    () => ended || Time.unscaledTime >= until);
                wavesShown = true;
            }
        }

        public void End() => ended = true;

        private bool GoalRead() => ended || hunt.Alarmed
            || flown && (Time.unscaledTime - goalShownAt >= goalCardSeconds || Patrol && InView(Patrol));

        private bool PatrolCardRead() => ended || hunt.Alarmed || Time.unscaledTime >= patrolCardUntil;

        private Ship Patrol
        {
            get
            {
                foreach (var ship in hunt.Spawned)
                    if (ship && ship.gameObject.activeInHierarchy) return ship;
                return null;
            }
        }

        private bool InView(Ship ship)
        {
            var at = view.WorldToViewportPoint(ship.transform.position);
            return at.x >= 0f && at.x <= 1f && at.y >= 0f && at.y <= 1f;
        }

        private static bool Gone(IReadOnlyList<FirstRunPrompt> shown)
        {
            foreach (var line in shown)
                if (line) return false;
            return true;
        }
    }
}
