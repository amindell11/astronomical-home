using System;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Player;
using Substrate;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using UI;
using UI.Prompts;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// The guided first sector, owned and ticked by the host. Lines and chips start on the first tick.
    /// Holds the destination during HUD power-on and the early lessons.
    /// Early input counts toward later lessons. The player can dock before finishing the kit check;
    /// the remaining weapon and keystone lessons then wait for combat. Learned lessons arrive from outside.
    /// </summary>
    internal sealed class FirstSectorTutorial
    {
        private static readonly KeyHint[] HintOrder =
        {
            KeyHint.Thrust, KeyHint.Aim, KeyHint.Strafe, KeyHint.Primary, KeyHint.Secondary, KeyHint.Keystone,
        };

        private const TutorialLessons OpeningLessons = TutorialLessons.ThrustHint | TutorialLessons.AimHint
            | TutorialLessons.StrafeHint | TutorialLessons.PrimaryHint | TutorialLessons.SecondaryHint
            | TutorialLessons.KeystoneHint | TutorialLessons.DestinationLine | TutorialLessons.WrongWayLine
            | TutorialLessons.AlarmLine;

        private readonly Overlay overlay;
        private readonly SectorHunt hunt;
        private readonly ModStation station;
        private readonly FindStation.Station lead;
        private readonly Transform player;
        private readonly RunMomentStream moments;
        private readonly TutorialFeel feel;
        private readonly Action<TutorialLessons> learn;
        private readonly bool allLessonsLearned;
        private TutorialLessons learned;
        private TutorialLessons raised;
        private FirstRunPrompt chip;
        private bool subscribed;
        private bool started;
        private bool arrivalReady;
        private bool strafeDue;
        private bool kitEntered;
        private bool keystoneUsedEarly;
        private bool kitAckRaised;
        private bool kitAckHeard;
        private bool kitAckDone;
        private bool destinationRevealed;
        private bool dockLineRaised;
        private bool strayed;
        private bool docked;
        private bool combat;
        private bool alarmed;
        private bool ended;
        private Vector2 lastPosition;
        private float arrivalElapsed;
        private float travelAfterAim;
        private float timeAfterAim;
        private float kitAckDelayElapsed;
        private float revealDist;
        private float dockDwell;
        private float alarmElapsed;

        public FirstSectorTutorial(Overlay overlay, SectorHunt hunt, ModStation station, Transform player,
            RunMomentStream moments, TutorialFeel feel, TutorialLessons learned, Action<TutorialLessons> learn)
        {
            if (!overlay) throw new ArgumentNullException(nameof(overlay));
            if (!hunt) throw new ArgumentNullException(nameof(hunt));
            if (!station || station.Stations.Count == 0)
                throw new InvalidOperationException(
                    "A guided first sector needs its lead mod station.");
            if (!player) throw new ArgumentNullException(nameof(player));
            if (moments == null) throw new ArgumentNullException(nameof(moments));
            if (feel == null) throw new ArgumentNullException(nameof(feel));
            if (learn == null) throw new ArgumentNullException(nameof(learn));

            this.overlay = overlay;
            this.hunt = hunt;
            this.station = station;
            lead = station.Stations[0];
            this.player = player;
            this.moments = moments;
            this.feel = feel;
            this.learned = learned;
            allLessonsLearned = learned.HasFlag(OpeningLessons);
            this.learn = learn;
            overlay.HoldOpeningObjective = !allLessonsLearned && station.Claims == 0
                && !hunt.Alarmed && !station.AwaitingDockConfirm;
            moments.Raised += OnMoment;
            subscribed = true;
        }

        public void Tick()
        {
            if (ended || allLessonsLearned) return;
            var position = PlanePos();
            if (!started)
            {
                started = true;
                lastPosition = position;
            }

            foreach (var hint in HintOrder)
                if (overlay.Used(hint)) Learn(Bit(hint));
            if (!kitEntered && learned.HasFlag(TutorialLessons.KeystoneHint))
                keystoneUsedEarly = true;

            var dt = Time.timeScale > 0f ? Time.deltaTime : 0f;
            var moved = Vector2.Distance(position, lastPosition);
            lastPosition = position;

            if (station.AwaitingDockConfirm)
            {
                overlay.HoldOpeningObjective = false;
                dockDwell += dt;
                if (!dockLineRaised && !docked && !hunt.Alarmed && dockDwell >= feel.dockStuckSeconds)
                {
                    dockLineRaised = true;
                    moments.Raise(new OpeningLine(OpeningCue.Dock,
                        () => station && station.AwaitingDockConfirm && !docked && !hunt.Alarmed, () => { }));
                }
            }
            else dockDwell = 0f;

            if (!docked && station.Claims > 0)
            {
                docked = true;
                overlay.HoldOpeningObjective = false;
                if (chip && !combat) UnityEngine.Object.Destroy(chip.gameObject);
            }

            if (hunt.Alarmed)
            {
                if (!alarmed)
                {
                    alarmed = true;
                    overlay.HoldOpeningObjective = false;
                    alarmElapsed = 0f;
                    if (chip && !combat) UnityEngine.Object.Destroy(chip.gameObject);
                }
                alarmElapsed += dt;
                if (alarmElapsed >= feel.alarmLineDelaySeconds)
                    Raise(OpeningCue.Alarm, TutorialLessons.AlarmLine, () => true);
            }

            if (!docked && !hunt.Alarmed)
                AdvanceOpening(dt, moved);

            if (overlay.HintShowing || station.AwaitingDockConfirm) return;
            foreach (var hint in HintOrder)
            {
                var bit = Bit(hint);
                if (!Due(hint) || learned.HasFlag(bit) || !overlay.Offers(hint)) continue;
                bool LessonActive() => !ended && !learned.HasFlag(bit) && Due(hint);
                bool TeachingLineDue() => !docked && !combat && !hunt.Alarmed && station
                    && !station.AwaitingDockConfirm && LessonActive() && !overlay.Used(hint);
                chip = overlay.ShowHint(hint, () => !LessonActive());
                if (TeachingLineDue())
                    moments.Raise(new OpeningLine(TeachingCue(hint), TeachingLineDue, () => { }));
                return;
            }
        }

        private void AdvanceOpening(float dt, float moved)
        {
            bool StillDue() => !ended && !docked && !hunt.Alarmed;

            if (!arrivalReady)
            {
                arrivalElapsed += dt;
                arrivalReady = arrivalElapsed >= feel.arrivalQuietSeconds;
            }

            if (learned.HasFlag(TutorialLessons.ThrustHint | TutorialLessons.AimHint))
            {
                travelAfterAim += moved;
                timeAfterAim += dt;
                strafeDue = travelAfterAim >= feel.strafeTravelDistance || timeAfterAim >= feel.strafeDelaySeconds;
            }

            if (!kitEntered && arrivalReady && learned.HasFlag(TutorialLessons.ThrustHint
                | TutorialLessons.AimHint | TutorialLessons.StrafeHint))
                kitEntered = true;

            if (kitEntered && KitLearned && !kitAckDone && !kitAckRaised)
            {
                var cue = KeystoneCue(overlay.KeystoneName);
                if (keystoneUsedEarly || !cue.HasValue) kitAckDone = true;
                else
                {
                    kitAckDelayElapsed += dt;
                    var delay = cue == OpeningCue.KitDoneStealth ? feel.stealthAckDelaySeconds : 0f;
                    if (kitAckDelayElapsed >= delay)
                    {
                        kitAckRaised = true;
                        moments.Raise(new OpeningLine(cue.Value, StillDue, () => kitAckHeard = true));
                    }
                }
            }

            if (!destinationRevealed && (kitAckDone || kitAckHeard && !overlay.PromptsWaiting))
            {
                destinationRevealed = true;
                overlay.HoldOpeningObjective = false;
                revealDist = Distance();
                Raise(OpeningCue.Destination, TutorialLessons.DestinationLine, StillDue,
                    station.Icon, FindColours.Of(StationKind.Mod));
            }

            if (destinationRevealed && !strayed && Distance() > revealDist + feel.wrongWayMargin)
            {
                strayed = true;
                Raise(OpeningCue.WrongWay, TutorialLessons.WrongWayLine, StillDue);
            }
        }

        private bool WeaponsLearned => (!overlay.Offers(KeyHint.Primary) || learned.HasFlag(TutorialLessons.PrimaryHint))
            && (!overlay.Offers(KeyHint.Secondary) || learned.HasFlag(TutorialLessons.SecondaryHint));

        private bool KitLearned => WeaponsLearned && learned.HasFlag(TutorialLessons.KeystoneHint);

        private static OpeningCue? KeystoneCue(string name) => name?.ToUpperInvariant() switch
        {
            "DASH" => OpeningCue.KitDoneDash,
            "BLINK" => OpeningCue.KitDoneBlink,
            "OVERDRIVE" => OpeningCue.KitDoneOverdrive,
            "STEALTH" => OpeningCue.KitDoneStealth,
            "RAM" => OpeningCue.KitDoneRam,
            _ => null,
        };

        public void End()
        {
            ended = true;
            overlay.HoldOpeningObjective = false;
            if (chip) UnityEngine.Object.Destroy(chip.gameObject);
            Unsubscribe();
        }

        private void OnMoment(IRunMoment moment)
        {
            if (moment is RivalIntroduced or CombatStarted) combat = true;
        }

        private void Raise(OpeningCue cue, TutorialLessons bit, Func<bool> stillDue,
            Sprite icon = null, Color iconColor = default)
        {
            if (learned.HasFlag(bit) || raised.HasFlag(bit)) return;
            raised |= bit;
            moments.Raise(new OpeningLine(cue, stillDue, () => Learn(bit), icon, iconColor));
        }

        private void Learn(TutorialLessons bit)
        {
            if (learned.HasFlag(bit)) return;
            learned |= bit;
            learn(bit);
        }

        private bool Due(KeyHint hint) => hint switch
        {
            KeyHint.Thrust => !docked && !hunt.Alarmed && arrivalReady,
            KeyHint.Aim => !docked && !hunt.Alarmed && arrivalReady && learned.HasFlag(TutorialLessons.ThrustHint),
            KeyHint.Strafe => !docked && !hunt.Alarmed && arrivalReady && strafeDue,
            KeyHint.Primary => docked || hunt.Alarmed ? combat : kitEntered,
            KeyHint.Secondary => (docked || hunt.Alarmed ? combat : kitEntered)
                && (!overlay.Offers(KeyHint.Primary) || learned.HasFlag(TutorialLessons.PrimaryHint)),
            KeyHint.Keystone => (docked || hunt.Alarmed ? combat : kitEntered) && WeaponsLearned,
            _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, $"No due rule for hint '{hint}'."),
        };

        private static OpeningCue TeachingCue(KeyHint hint) => hint switch
        {
            KeyHint.Thrust => OpeningCue.Arrival,
            KeyHint.Aim => OpeningCue.Aim,
            KeyHint.Strafe => OpeningCue.Strafe,
            KeyHint.Primary => OpeningCue.Kit,
            KeyHint.Secondary => OpeningCue.Secondary,
            KeyHint.Keystone => OpeningCue.Keystone,
            _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, $"No teaching cue for hint '{hint}'."),
        };

        private static TutorialLessons Bit(KeyHint hint) => hint switch
        {
            KeyHint.Thrust => TutorialLessons.ThrustHint,
            KeyHint.Aim => TutorialLessons.AimHint,
            KeyHint.Strafe => TutorialLessons.StrafeHint,
            KeyHint.Keystone => TutorialLessons.KeystoneHint,
            KeyHint.Primary => TutorialLessons.PrimaryHint,
            KeyHint.Secondary => TutorialLessons.SecondaryHint,
            _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, $"No lesson for hint '{hint}'."),
        };

        private Vector2 PlanePos() => GamePlane.WorldPointToPlane(player.position);

        private float Distance() => Vector2.Distance(PlanePos(), GamePlane.WorldPointToPlane(lead.Position));

        private void Unsubscribe()
        {
            if (!subscribed) return;
            moments.Raised -= OnMoment;
            subscribed = false;
        }
    }
}
