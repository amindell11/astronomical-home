using System;
using System.Collections.Generic;
using AI.Formations;
using AI.Jobs;
using AI.Strategy;
using Movement;
using Ships;
using UnityEngine;
using Random = System.Random;

namespace AI.Plays
{
    /// <summary>
    /// The play one wave shares and its sole coordinator. It owns the formation frame and the timing, and hands each
    /// ship its job. The wave director advances it on the rival's senses and breaks it when the rival is gone.
    /// </summary>
    public sealed class PlayRun
    {
        private readonly List<Ship> members = new();
        private readonly Dictionary<Ship, FormationStation> stations = new();
        private readonly Random random;
        private bool clocked;
        private float imposeStart;
        private float stageStart;
        private float frozenImposed;
        private float answeredFor;
        private PlayRead read;
        private bool broken;

        public PlayRun(Ship rival, WavePlay[] book, Random random)
        {
            if (book == null || book.Length == 0)
                throw new ArgumentException("A wave play needs a book with at least one play.", nameof(book));
            Rival = rival;
            Play = book[random.Next(book.Length)];
            this.random = random;
            Mirror = random.Next(2) == 0 ? -1 : 1;
            Stage = PlayStage.Imposing;
        }

        internal Ship Rival { get; }
        internal WavePlay Play { get; }
        internal Formation Frame { get; } = new();
        internal PlayStage Stage { get; private set; }
        internal int Mirror { get; private set; }
        internal IReadOnlyList<Ship> Members => members;
        internal bool Idle => Flying == 0;

        internal bool Broken => broken;

        internal void Break() => broken = true;

        internal void Join(Ship minion) => members.Add(minion);

        internal int RankOf(Ship minion)
        {
            var rank = 0;
            for (var i = 0; i < members.Count; i++)
            {
                var ship = members[i];
                var flying = ship && ship.gameObject.activeInHierarchy;
                if (flying) rank++;
                if (!ReferenceEquals(ship, minion)) continue;
                if (!flying)
                    throw new InvalidOperationException("A play ranks a minion that is flying.");
                return rank;
            }

            throw new InvalidOperationException("A play ranks only a minion that joined it.");
        }

        internal int Flying
        {
            get
            {
                var count = 0;
                for (var i = 0; i < members.Count; i++)
                {
                    var ship = members[i];
                    if (ship && ship.gameObject.activeInHierarchy) count++;
                }

                return count;
            }
        }

        internal PlayView View(in Kinematics rival, in Kinematics target, float now)
        {
            var stageSeconds = clocked ? now - stageStart : 0f;
            var imposedSeconds = !clocked || Stage == PlayStage.Searching
                ? 0f
                : Stage is PlayStage.AnswerA or PlayStage.AnswerB or PlayStage.Reforming
                    ? frozenImposed
                    : now - imposeStart;
            return new PlayView(rival, target, Stage, stageSeconds, imposedSeconds, Mirror, Flying, read, answeredFor);
        }

        internal void Advance(in Kinematics rival, in Kinematics target, float now, float maxSpeed)
        {
            if (Flying == 0)
            {
                clocked = false;
                return;
            }

            if (!clocked || Stage == PlayStage.Searching)
                BeginImpose(now, rival, target);
            else if (Stage == PlayStage.Imposing)
            {
                var taken = Play.Read(View(rival, target, now), Frame, now);
                if (taken != PlayRead.None)
                {
                    read = taken;
                    Enter(PlayStage.Committing, now);
                }
            }
            else if (Stage == PlayStage.Committing)
            {
                if (now - stageStart >= Play.readDelay)
                {
                    frozenImposed = now - imposeStart;
                    if (read != PlayRead.A && read != PlayRead.B)
                        throw new InvalidOperationException("A committing play has no read.");
                    Enter(read == PlayRead.A ? PlayStage.AnswerA : PlayStage.AnswerB, now);
                }
            }
            else if (Stage == PlayStage.AnswerA || Stage == PlayStage.AnswerB)
            {
                if (now - stageStart >= Play.AnswerSeconds)
                {
                    answeredFor = now - stageStart;
                    Enter(PlayStage.Reforming, now);
                }
            }
            else if (Stage == PlayStage.Reforming)
            {
                if (now - stageStart >= Play.reformSeconds)
                {
                    Mirror = random.Next(2) == 0 ? -1 : 1;
                    BeginImpose(now, rival, target);
                }
            }
            else
                throw new InvalidOperationException($"A play run cannot be advanced while {Stage}.");

            if (Stage == PlayStage.Searching) return;

            var origin = Frame.ToWorld(Vector2.zero, now);
            var radialFrom = (origin - target.pos).sqrMagnitude <= 0f ? rival.pos : origin;
            var offTarget = radialFrom - target.pos;
            if (offTarget.sqrMagnitude <= 0f)
                throw new InvalidOperationException("A formation standoff needs a direction off the target.");
            var goal = target.pos + offTarget.normalized * Play.standoff;
            var heldStill = Stage is PlayStage.AnswerA or PlayStage.AnswerB;
            Frame.Advance(now, goal, HeadingToward(radialFrom, target.pos),
                heldStill ? 0f : Play.frameSpeed * maxSpeed,
                heldStill ? 0f : Play.frameTurnRate);
        }

        internal FormationStation StationFor(Ship ship, in Kinematics rival, in Kinematics target, float now)
        {
            if (!ship)
                throw new ArgumentException("A formation station needs a ship.", nameof(ship));
            var rank = ship == Rival ? 0 : RankOf(ship);
            var local = Play.LocalSlot(View(rival, target, now), rank);
            if (!stations.TryGetValue(ship, out var station))
            {
                station = new FormationStation(Frame, local);
                station.MoveTo(local, now);
                stations.Add(ship, station);
                return station;
            }

            station.MoveTo(local, now);
            return station;
        }

        /// <summary>Updates every active formation station at physics rate so local slot motion stays smooth between 5 Hz brain recomputes.</summary>
        internal void SyncStations(in Kinematics rival, in Kinematics target, float now)
        {
            if (Stage == PlayStage.Searching || stations.Count == 0) return;
            var view = View(rival, target, now);
            if (Rival && stations.TryGetValue(Rival, out var rivalStation))
                rivalStation.MoveTo(Play.LocalSlot(view, 0), now);

            var rank = 0;
            for (var i = 0; i < members.Count; i++)
            {
                var ship = members[i];
                if (!ship || !ship.gameObject.activeInHierarchy) continue;
                rank++;
                if (stations.TryGetValue(ship, out var station))
                    station.MoveTo(Play.LocalSlot(view, rank), now);
            }
        }

        /// <summary>The job this play gives a ship this tick, or null when the ship flies its own tactic. A null or vanished target is one the ship cannot see.</summary>
        internal BrainDecision? JobFor(Ship ship, in Kinematics self, Ship target, bool laneClear, float speed,
            float maxSpeed, float now)
        {
            if (broken)
                throw new InvalidOperationException("A broken play hands out no jobs.");
            var seen = target && target.gameObject.activeInHierarchy;
            if (ship == Rival)
            {
                if (!seen || Idle) return null;
                var them = target.Kinematics;
                var rivalJob = Play.RivalJob(View(self, them, now), target.Id, maxSpeed);
                if (rivalJob.HasValue) return rivalJob;
                if (Stage is PlayStage.Imposing or PlayStage.Committing or PlayStage.Reforming)
                    return Station(ship, 0, self, target, laneClear, now);
                return null;
            }

            var rank = RankOf(ship);
            var rival = Rival.Kinematics;
            if (!seen) return SearchAstern.Blind(rival, self, rank, Play.searchSpacing, speed);
            if (Stage == PlayStage.Searching)
                return SearchAstern.Fly(target.Id, rival, self, rank, Play.searchSpacing, speed);
            return Station(ship, rank, rival, target, laneClear, now);
        }

        private BrainDecision Station(Ship ship, int rank, in Kinematics rival, Ship target, bool laneClear, float now)
        {
            var them = target.Kinematics;
            var station = StationFor(ship, rival, them, now);
            var engages = Play.Engages(View(rival, them, now), rank) && laneClear;
            return HoldStation.Fly(target.Id, station, Play.positionAuthority, Play.velocityMatchAuthority,
                Play.facingAuthority, engages);
        }

        internal Vector2 SlotPoint(int rank, in Kinematics rival, in Kinematics target, float now) =>
            Frame.ToWorld(Play.LocalSlot(View(rival, target, now), rank), now);

        internal void LoseTarget()
        {
            if (Stage == PlayStage.Searching) return;
            Stage = PlayStage.Searching;
            clocked = false;
        }

        private void BeginImpose(float now, in Kinematics rival, in Kinematics target)
        {
            Frame.Place(rival.pos, HeadingToward(rival.pos, target.pos), now);
            Stage = PlayStage.Imposing;
            imposeStart = now;
            stageStart = now;
            clocked = true;
            read = PlayRead.None;
        }

        private void Enter(PlayStage stage, float now)
        {
            Stage = stage;
            stageStart = now;
        }

        private static float HeadingToward(Vector2 from, Vector2 to)
        {
            var toward = to - from;
            if (toward.sqrMagnitude <= 0f)
                throw new InvalidOperationException("A formation heading needs a direction.");
            return Mathf.Atan2(-toward.x, toward.y) * Mathf.Rad2Deg;
        }
    }
}
