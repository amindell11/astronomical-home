using System;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Player;
using Ships;
using Substrate;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using UI;
using UI.Prompts;
using UnityEngine;

namespace Game.Tutorial
{
    /// <summary>
    /// The guided first sector, owned and ticked by the host. Nothing shows until the first tick.
    /// Beats advance on input, distance, a finished companion line, or a dock. The ctor holds the
    /// hunt when the choreography is still unlearned, and that hold only lowers: patrols release at
    /// the flyby, and the clock starts at the first dock. Learned lessons arrive from outside;
    /// this type never touches player prefs.
    /// </summary>
    internal sealed class FirstSectorTutorial
    {
        private static readonly KeyHint[] HintOrder =
        {
            KeyHint.Thrust, KeyHint.Aim, KeyHint.Strafe, KeyHint.Keystone, KeyHint.Primary, KeyHint.Secondary,
        };

        private readonly Overlay overlay;
        private readonly SectorHunt hunt;
        private readonly ModStation station;
        private readonly FindStation.Station lead;
        private readonly Transform player;
        private readonly RunMomentStream moments;
        private readonly TutorialFeel feel;
        private readonly Action<TutorialLessons> learn;
        private TutorialLessons learned;
        private TutorialLessons raised;
        private FirstRunPrompt chip;
        private bool subscribed;
        private bool started;
        private bool flyby;
        private bool strayed;
        private bool docked;
        private bool combat;
        private bool alarmed;
        private bool ended;
        private float startDist;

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
            this.learn = learn;
            moments.Raised += OnMoment;
            hunt.PatrolProvoked += OnProvoked;
            subscribed = true;
            if (!learned.HasFlag(TutorialLessons.Choreography)) hunt.Hold();
        }

        public void Tick()
        {
            if (ended) return;
            if (!started)
            {
                started = true;
                startDist = Distance();
                Raise(OpeningCue.Destination, TutorialLessons.DestinationLine, () => !hunt.Alarmed);
            }

            foreach (var hint in HintOrder)
                if (overlay.Used(hint)) Learn(Bit(hint));

            var dist = Distance();
            if (!flyby && (startDist <= .01f || 1f - dist / startDist >= feel.flybyProgress))
            {
                flyby = true;
                hunt.ReleasePatrols();
                Raise(OpeningCue.Cone, TutorialLessons.ConeLine, () => hunt.Holding >= HuntHold.Sight);
            }

            if (!strayed && !docked && !hunt.Alarmed && dist > startDist + feel.wrongWayMargin)
            {
                strayed = true;
                Raise(OpeningCue.WrongWay, TutorialLessons.WrongWayLine, () => !docked && !hunt.Alarmed);
            }

            if (!docked && station.Claims > 0)
            {
                docked = true;
                if (!learned.HasFlag(TutorialLessons.Choreography))
                {
                    hunt.Resume();
                    Learn(TutorialLessons.Choreography);
                    Raise(OpeningCue.Clock, TutorialLessons.ClockLine, () => !hunt.Alarmed);
                }
            }

            if (!alarmed && hunt.Alarmed)
            {
                alarmed = true;
                Raise(OpeningCue.Alarm, TutorialLessons.AlarmLine, () => true);
            }

            if (chip) return;
            foreach (var hint in HintOrder)
            {
                var bit = Bit(hint);
                if (!Due(hint) || learned.HasFlag(bit) || !overlay.Offers(hint)) continue;
                chip = overlay.ShowHint(hint, () => ended || learned.HasFlag(bit));
                return;
            }
        }

        public void End()
        {
            ended = true;
            if (chip) UnityEngine.Object.Destroy(chip.gameObject);
            Unsubscribe();
        }

        private void OnMoment(IRunMoment moment)
        {
            if (moment is RivalIntroduced or CombatStarted) combat = true;
        }

        private void OnProvoked(int sectorIndex, Ship patrol) =>
            Raise(OpeningCue.EarlyFight, TutorialLessons.EarlyFightLine, () => !hunt.Alarmed);

        private void Raise(OpeningCue cue, TutorialLessons bit, Func<bool> stillDue)
        {
            if (learned.HasFlag(bit) || raised.HasFlag(bit)) return;
            raised |= bit;
            moments.Raise(new OpeningLine(cue, stillDue, () => Learn(bit)));
        }

        private void Learn(TutorialLessons bit)
        {
            if (learned.HasFlag(bit)) return;
            learned |= bit;
            learn(bit);
        }

        private bool Due(KeyHint hint) => hint switch
        {
            KeyHint.Thrust => true,
            KeyHint.Aim => learned.HasFlag(TutorialLessons.ThrustHint),
            KeyHint.Strafe => flyby,
            KeyHint.Keystone => docked,
            KeyHint.Primary => combat,
            KeyHint.Secondary => combat && learned.HasFlag(TutorialLessons.PrimaryHint),
            _ => throw new ArgumentOutOfRangeException(nameof(hint), hint, $"No due rule for hint '{hint}'."),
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

        private float Distance() => Vector2.Distance(
            GamePlane.WorldPointToPlane(player.position),
            GamePlane.WorldPointToPlane(lead.Position));

        private void Unsubscribe()
        {
            if (!subscribed) return;
            moments.Raised -= OnMoment;
            hunt.PatrolProvoked -= OnProvoked;
            subscribed = false;
        }
    }
}
