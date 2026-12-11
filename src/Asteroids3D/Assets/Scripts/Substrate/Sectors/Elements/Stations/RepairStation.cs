using System;
using System.Collections;
using System.Collections.Generic;
using Balance;
using Objectives;
using Ships;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Stations
{
    /// <summary>
    /// A sector's repair stations: while the hero sits in one it restores hull at the feel's rate from that
    /// station's supply, a fraction of a full hull, which drains only by what it heals. The hunt's release
    /// closes one and keeps its supply for the sector; a hunt's guided opening keeps it dark. It opens again
    /// in each lull and for a grace window after, and stays closed once extraction is open. The wave
    /// director is held to observe, never commanded.
    /// Each station, its cradle, gives one visit per opening: it starts on the first heal while the hull is
    /// outside the full-hull tolerance, and ends at a full hull, an empty supply, a closing or the hero flying out.
    /// After a visit the cradle repairs again only in a later opening, once the hero has flown in while open.
    /// The crew calls out a visit's end and fly-ins to a dark cradle through <see cref="CrewCalled"/>; a
    /// call's listener reports when its line showed, and only a shown dry line earns the cradle's one
    /// grumble for the sector.
    /// </summary>
    public class RepairStation : FindStation, IDealtSectorReader
    {
        private const float FullSlack = 1e-4f;
        private const float HullLow = .5f;
        // Seconds after reading the dry line a parked hero gets to fly off.
        internal const float DepartSeconds = 3f;

        [Tooltip("Repair rate and supply.")]
        [Stat, SerializeField] private RepairStationFeelProfile feel;
        [Tooltip("The sector's wave director, read for its lulls; unset, stations stay dark after the hunt's release.")]
        [SerializeField] private WaveDirector director;
        [Tooltip("Repair stations this sector places, each with its own supply. 0 places none, so the hull " +
                 "recovers only from kill refills and patches; each one more is another refuge between waves.")]
        [Stat, SerializeField, Min(0)] private int repairStations;

        private readonly Dictionary<Station, Cradle> cradles = new();

        /// <summary>The crew has something to tell the hero about one cradle.</summary>
        public event Action<RepairCall> CrewCalled;

        public override StationKind Kind => StationKind.Repair;

        protected override int StationsPerSector => repairStations;

        protected override float Supply => feel.supply;

        protected override bool Open =>
            !Extracting && ((base.Open && !GuidedOpening)
                || (director && director.InLullWindow(feel.lullGraceSeconds)));

        protected override float OpenSecondsLeft(int index) => Extracting ? 0f : Mathf.Max(base.OpenSecondsLeft(index),
            director ? director.LullWindowSecondsLeft(feel.lullGraceSeconds) : 0f);

        protected override void CloseStation(Station station)
        {
            station.Close();
            var cradle = CradleOf(station);
            if (cradle.Visit != VisitState.Ready) cradle.Visit = VisitState.MustEnter;
            if (cradle.Present && station.Zone.IsPlayerPresent)
                Call(station, cradle, Extracting ? RepairCallReason.PostEliteClosed : RepairCallReason.WaveInterrupted);
        }

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            if (!feel)
                throw new InvalidOperationException($"RepairStation on '{name}' needs its feel profile.");
            cradles.Clear();
            return base.Setup(ctx);
        }

        public override IEnumerator Teardown(SectorBuildContext ctx)
        {
            cradles.Clear();
            return base.Teardown(ctx);
        }

        public void CheckDealt(DealtSector dealt)
        {
            if (repairStations < 0)
                throw new InvalidOperationException($"RepairStation on '{name}' asks for {repairStations} repair stations.");
            CheckPlacement(dealt, repairStations);
        }

        protected override void Watch(Station station, float deltaTime)
        {
            var cradle = CradleOf(station);
            var present = station.Zone.IsPlayerPresent;
            var entered = present && !cradle.Present;
            if (!present && cradle.Present && cradle.Visit == VisitState.Repairing) cradle.Visit = VisitState.Used;
            cradle.Present = present;
            cradle.SinceRead += deltaTime;
            cradle.Stayed += deltaTime;

            if (entered)
            {
                cradle.Stay++;
                cradle.Stayed = 0f;
                cradle.Lingered = false;
                FlewIn(station, cradle);
                return;
            }

            if (!present || cradle.Crew != CrewState.Explained || cradle.Lingered
                || cradle.Stayed < cradle.ReadSeconds + DepartSeconds)
                return;
            cradle.Lingered = true;
            Call(station, cradle, RepairCallReason.LingeringEmpty);
        }

        private void FlewIn(Station station, Cradle cradle)
        {
            if (station.Spent)
            {
                if (cradle.Crew == CrewState.Unexplained)
                    Call(station, cradle, RepairCallReason.ArrivedEmpty);
                else if (cradle.Crew == CrewState.Explained && cradle.SinceRead >= cradle.ReadSeconds)
                    Call(station, cradle, RepairCallReason.ReturnedEmpty);
                return;
            }

            if (station.Closed)
            {
                Call(station, cradle, Extracting ? RepairCallReason.PostEliteClosed : RepairCallReason.WaveClosed);
                return;
            }

            if (cradle.Visit == VisitState.MustEnter) cradle.Visit = VisitState.Ready;
        }

        protected override bool Wanted(Station station, Ship hero) =>
            hero.Damage.Health.Pct < HullLow && CradleOf(station).Visit != VisitState.Used;

        protected override void Visit(Station station, Ship hero, float deltaTime)
        {
            var cradle = CradleOf(station);
            if (cradle.Visit is VisitState.Used or VisitState.MustEnter) return;

            var hull = hero.Damage.Health;
            bool HullFull() => hull.Pct >= 1f - FullSlack;
            if (cradle.Visit == VisitState.Ready && HullFull()) return;

            var heal = Mathf.Min(feel.repairPerSecond * deltaTime, station.SupplyLeft, 1f - hull.Pct);
            if (heal > 0f)
            {
                hull.RestoreFraction(heal);
                // A last plate that also tops the hull out leaves no rounding sliver behind.
                var lastPlate = HullFull() && station.SupplyLeft - heal <= FullSlack;
                station.Draw(lastPlate ? station.SupplyLeft : heal);
                cradle.Visit = VisitState.Repairing;
            }

            if (cradle.Visit != VisitState.Repairing || (!station.Spent && !HullFull())) return;

            cradle.Visit = VisitState.Used;
            Call(station, cradle, station.Spent ? RepairCallReason.LastPlate : RepairCallReason.VisitComplete);
        }

        private Cradle CradleOf(Station station)
        {
            if (!cradles.TryGetValue(station, out var cradle))
                cradles[station] = cradle = new Cradle();
            return cradle;
        }

        private void Call(Station station, Cradle cradle, RepairCallReason reason)
        {
            var stay = cradle.Stay;
            CrewCalled?.Invoke(new RepairCall(reason, () => Due(station, cradle, stay, reason),
                readSeconds => cradle.Heard(reason, readSeconds)));
        }

        private bool Due(Station station, Cradle cradle, int stay, RepairCallReason reason)
        {
            if (!cradles.TryGetValue(station, out var live) || live != cradle) return false;
            var here = cradle.Present && cradle.Stay == stay;
            return reason switch
            {
                RepairCallReason.VisitComplete or RepairCallReason.LastPlate => true,
                RepairCallReason.WaveInterrupted or RepairCallReason.WaveClosed
                    or RepairCallReason.PostEliteClosed => here && station.Closed,
                RepairCallReason.ArrivedEmpty => here && cradle.Crew == CrewState.Unexplained,
                RepairCallReason.ReturnedEmpty or RepairCallReason.LingeringEmpty =>
                    here && cradle.Crew == CrewState.Explained,
                _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
            };
        }

        // Spine extract step: phase-done is already true while the elite fights.
        private bool Extracting => Objectives.SpineState == ObjectiveType.ExtractionChallenge;

        private enum VisitState { Ready, Repairing, Used, MustEnter }

        private enum CrewState { Unexplained, Explained, Grumbled }

        private sealed class Cradle
        {
            public VisitState Visit;
            public CrewState Crew;
            public bool Present;
            // Counts fly-ins, so a call bound to one stay is not said in the next.
            public int Stay;
            public float Stayed;
            public bool Lingered;
            public float ReadSeconds;
            public float SinceRead;

            public void Heard(RepairCallReason reason, float readSeconds)
            {
                switch (reason)
                {
                    case RepairCallReason.LastPlate or RepairCallReason.ArrivedEmpty
                        when Crew == CrewState.Unexplained:
                        Crew = CrewState.Explained;
                        ReadSeconds = readSeconds;
                        SinceRead = 0f;
                        Stayed = 0f;
                        break;
                    case RepairCallReason.ReturnedEmpty or RepairCallReason.LingeringEmpty:
                        Crew = CrewState.Grumbled;
                        break;
                }
            }
        }

#if UNITY_EDITOR
        internal void Configure(RepairStationFeelProfile feel, float distance, SectorHunt hunt = null,
            float spacing = 0f, WaveDirector director = null, int repairStations = 0)
        {
            this.feel = feel;
            this.repairStations = repairStations;
            this.director = director;
            ConfigurePlacement(distance, hunt, spacing);
        }
#endif
    }

    public enum RepairCallReason
    {
        VisitComplete,
        WaveInterrupted,
        WaveClosed,
        LastPlate,
        ArrivedEmpty,
        ReturnedEmpty,
        LingeringEmpty,
        PostEliteClosed,
    }

    /// <summary>One thing a repair crew has to say about its cradle, live until said or no longer due.</summary>
    public sealed class RepairCall
    {
        private readonly Func<bool> due;
        private readonly Action<float> heard;

        public RepairCallReason Reason { get; }

        /// <summary>Still worth saying; a call about the hero's stay stops being due once they leave.</summary>
        public bool Due => due();

        internal RepairCall(RepairCallReason reason, Func<bool> due, Action<float> heard)
        {
            Reason = reason;
            this.due = due;
            this.heard = heard;
        }

        /// <summary>The line showed and holds for the given seconds to be read.</summary>
        public void Heard(float readSeconds) => heard(readSeconds);
    }
}
