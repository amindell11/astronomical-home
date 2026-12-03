using System;
using System.Collections;
using System.Collections.Generic;
using AI;
using AI.Pilots;
using AI.Scanning;
using Balance;
using Damage;
using Ships;
using Ships.Presentation;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Factions;
using Substrate.Services.Units;
using Substrate.Sessions;
using UnityEngine;
using Utils;

namespace Substrate.Sectors.Elements.Hunt
{
    public enum HuntAlarmReason { Patrol, SearchClock }

    public enum PatrolMode { Route, Chase, Search }

    /// <summary>How much of an opening hunt is still held. A hold only ever lowers.</summary>
    public enum HuntHold { None, Clock, Sight, Patrols }

    /// <summary>
    /// A sector's opening hunt. Patrols spawn clear of the hero and fly a looped route past the start, the
    /// sector center and back, scouts unaware so they hold fire until the alarm; in a sector laid out for the
    /// guided opening the first instead waits beside the route to the lead station and crosses it by the cover
    /// rock. One spotted meter fills while any patrol sees the hero, inside the close radius or the forward
    /// cone, clear of asteroids and not concealed, and drains while none does. A hero hit adds its share.
    /// Seeing the hero, or a hero hit, pulls that patrol off its route to chase. Losing the hero, it follows the
    /// last heading and circles there until the meter empties, then takes the nearest waypoint of its own
    /// route. The alarm sounds when the meter fills or the search clock runs out, and every live patrol wakes
    /// and hunts the hero by sight. The marker pulses while a patrol sees the hero. The sight wedge, on the
    /// minimap and in the play view, is faint on the route, red while it sees, and amber while it chases or
    /// searches blind. The wave director holds its opening lull until <see cref="Released"/> and counts
    /// <see cref="LivePatrols"/> as enemies alive. <see cref="Holding"/> starts with the patrols waiting and only
    /// lowers: routes with sight off, then sight on with the clock still pinned. A resume or the alarm clears it.
    /// A patrol's sight stamps the hero's
    /// sighting. The events are plain C#, for listeners outside the sector.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1319
    /// </summary>
    public class SectorHunt : SectorSpawner, ISectorRowReader
    {
        [Tooltip("Sight cone and spotted-meter timing.")]
        [Stat, SerializeField] private HuntFeelProfile feel;
        [Tooltip("The sector's faction. Every patrol flies its minion rank, on that rank's kit, pilot and scale, in the faction skin.")]
        [Stat, SerializeField] private SectorFaction faction;
        [Tooltip("Material for each patrol's sight wedge on the minimap. Tinted per patrol, one instance each.")]
        [SerializeField] private Material sightWedge;
        [SerializeField] private int team = 1;

        [Header("Placement")]
        [Tooltip("Plane distances from the hero's start that patrols spawn between; author them past the sight radius.")]
        [SerializeField, Min(0f)] private float spawnDistanceMin = 100f;
        [SerializeField, Min(0f)] private float spawnDistanceMax = 150f;
        [Tooltip("A candidate point with an asteroid within this radius is passed over.")]
        [SerializeField, Min(0f)] private float clearanceRadius = 10f;
        [Tooltip("Asteroids that give cover from a patrol's sight.")]
        [SerializeField] private LayerMask asteroidMask = 1 << 8;
        [Tooltip("Random points tried per patrol; the last one tried is used when none is clear.")]
        [SerializeField, Min(1)] private int placementAttempts = 8;

        [Header("Guided opening")]
        [Tooltip("Plane distance, in units, past the cover rock's level that the first patrol's first leg crosses " +
                 "the route to the lead station, in a sector laid out for the guided opening. Raise it to cross " +
                 "nearer the station; the leg must still pass clear of the rock.")]
        [SerializeField, Min(0f)] private float openingCrossingAhead = 11f;
        [Tooltip("Degrees the guided opening's first patrol waits swung back toward the start from square to the " +
                 "route, on the side away from the rock, 0 to 90. Zero sweeps square across the route so frame zero " +
                 "starts clear of the patrol; raise it to pull the patrol back toward the start.")]
        [SerializeField, Range(0f, 90f)] private float openingSwingDegrees = 0f;
        [Tooltip("Seconds the guided opening's first patrol, at its route speed, takes from the far end of its loop " +
                 "to the crossing. The loop turns back route speed times this out from the crossing, on the side away " +
                 "from the rock, and the first leg runs that far past it plus the arrival radius. Lower it to tighten " +
                 "the loop, so the patrol comes back past the lead station sooner on each lap.")]
        [SerializeField, Min(0f)] private float openingCrossingSeconds = 5.8f;
        [Tooltip("Seconds from the patrols' release at the flyby until the guided opening's first patrol, at its " +
                 "route speed, reaches the crossing; it waits route speed times this from it, on its first leg. " +
                 "Keep it near half a second: from much farther out, it is still flying toward the crossing with the " +
                 "lead station in its cone when a player who flew straight there docks and sight comes back. " +
                 "Raise it to cross later.")]
        [SerializeField, Min(0f)] private float openingWaitSeconds = .5f;

        private readonly List<Ship> products = new();
        private readonly List<Patrol> patrols = new();
        private IUnitService units;
        private IObstacleField field;
        private Ship hero;
        private Sector sector;
        private OpeningLayout? opening;
        private int sectorIndex;
        private int patrolCount;
        private float searchSeconds;
        private bool started;
        private bool hasTicked;
        private float startTime;
        private float lastNow;
        private float alarmAt;

        /// <summary>A patrol went from not seeing the hero to seeing it: sector index, patrol.</summary>
        public event Action<int, Ship> PatrolSpotted;

        /// <summary>The hunt ends: sector index, reason, the patrol that filled the meter (null when the search clock ran out).</summary>
        public event Action<int, HuntAlarmReason, Ship> AlarmRaised;

        /// <summary>A patrol died before the alarm: sector index, patrol.</summary>
        public event Action<int, Ship> PatrolSilenced;

        /// <summary>A patrol took a counted hero hit before the alarm: sector index, patrol.</summary>
        public event Action<int, Ship> PatrolProvoked;

        public bool Alarmed { get; private set; }

        /// <summary>What the guided opening is still holding. Patrols wait, then fly blind, then see, and the clock stays pinned until this is <see cref="HuntHold.None"/>.</summary>
        public HuntHold Holding { get; private set; }

        /// <summary>True once <see cref="GraceSecondsLeft"/> has run out after the alarm. The first wave waits for it.</summary>
        public bool Released { get; private set; }

        public int LivePatrols => patrols.Count;

        public float SearchSecondsLeft { get; private set; }

        /// <summary>The spotted meter, 0 empty to 1 at the alarm. Patrols that see the hero do not stack.</summary>
        public float SpottedFill { get; private set; }

        /// <summary>Seconds from the alarm until <see cref="Released"/>. The full gap before the alarm.</summary>
        public float GraceSecondsLeft { get; private set; }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            products.Clear();
            patrols.Clear();
            Spawned = products;
            if (!feel)
                throw new InvalidOperationException($"SectorHunt on '{name}' needs its feel profile.");
            patrolCount = ctx.Row.patrols;
            searchSeconds = ctx.Row.searchSeconds;
            if (patrolCount > 0 && (!faction || !ctx.Sector))
                throw new InvalidOperationException(
                    $"SectorHunt on '{name}' needs a faction and sector when it spawns patrols.");
            if (patrolCount > 0 && !sightWedge)
                throw new InvalidOperationException(
                    $"SectorHunt on '{name}' needs its sight wedge when it spawns patrols.");

            units = ctx.Units;
            field = ctx.Field;
            hero = ctx.Hero;
            sector = ctx.Sector;
            opening = OpeningLayout.Of(ctx);
            sectorIndex = ctx.SectorIndex;
            started = false;
            hasTicked = false;
            Alarmed = false;
            Holding = HuntHold.None;
            Released = false;
            SpottedFill = 0f;
            SearchSecondsLeft = searchSeconds;
            GraceSecondsLeft = feel.alarmGraceSeconds;
            yield break;
        }

        public void CheckRow(SectorEntry row)
        {
            if (row.patrols < 0)
                throw new InvalidOperationException($"SectorHunt on '{name}' spawns the row's patrols, and the row asks for {row.patrols}.");
            if (row.searchSeconds < 0)
                throw new InvalidOperationException($"SectorHunt on '{name}' runs the row's search clock, and the row asks for {row.searchSeconds} s.");
        }

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            foreach (var patrol in patrols)
            {
                patrol.Ship.JumpRequested -= patrol.OnJumpRequested;
                patrol.Ship.Damage.OnDamaged -= patrol.OnDamaged;
                patrol.Release();
                DestroyWedge(patrol);
            }
            patrols.Clear();
            hero = null;
            sector = null;
            opening = null;
            var teardown = base.OnTeardown(ctx);
            while (teardown.MoveNext()) yield return teardown.Current;
            products.Clear();
            units = null;
            field = null;
        }

        public void Hold()
        {
            if (Alarmed) throw new InvalidOperationException($"SectorHunt on '{name}' cannot hold a hunt whose alarm has sounded.");
            Holding = HuntHold.Patrols;
            SpottedFill = 0f;
        }

        public void ReleasePatrols() =>
            Holding = (HuntHold)Mathf.Min((int)Holding, (int)HuntHold.Sight);

        public void Resume() => Holding = HuntHold.None;

        private void Update()
        {
            if (!hero || !hero.gameObject.activeInHierarchy) return;
            Tick(Time.time);
        }

        internal void Tick(float now)
        {
            if (!started)
            {
                started = true;
                startTime = now;
                SpawnPatrols();
            }

            var dt = hasTicked ? now - lastNow : 0f;
            hasTicked = true;
            lastNow = now;

            DespawnDead();
            if (Holding == HuntHold.Patrols)
            {
                foreach (var patrol in patrols) patrol.Wait();
                startTime = now;
                SearchSecondsLeft = searchSeconds;
                return;
            }
            if (Alarmed)
            {
                if (!Released)
                {
                    GraceSecondsLeft = Mathf.Max(0f, alarmAt + feel.alarmGraceSeconds - now);
                    if (GraceSecondsLeft <= 0f) Released = true;
                }
                return;
            }

            var seen = false;
            foreach (var patrol in patrols)
            {
                Watch(patrol);
                if (patrol.Seeing) seen = true;
            }

            if (seen)
                SpottedFill = feel.spotFillSeconds <= 0f
                    ? 1f
                    : Mathf.Min(1f, SpottedFill + dt / feel.spotFillSeconds);
            else
                SpottedFill = feel.spotDrainSeconds <= 0f
                    ? 0f
                    : Mathf.Max(0f, SpottedFill - dt / feel.spotDrainSeconds);

            if (SpottedFill >= 1f)
            {
                Ship caller = null;
                foreach (var patrol in patrols)
                    if (patrol.Seeing) { caller = patrol.Ship; break; }
                Sound(HuntAlarmReason.Patrol, caller, now);
                return;
            }

            if (SpottedFill <= 0f)
                foreach (var patrol in patrols) patrol.ReturnToRoute();

            foreach (var patrol in patrols) patrol.Fly(feel, hero);

            if (Holding != HuntHold.None)
            {
                startTime = now;
                SearchSecondsLeft = searchSeconds;
                return;
            }

            SearchSecondsLeft = Mathf.Max(0f, searchSeconds - (now - startTime));
            if (SearchSecondsLeft <= 0f) Sound(HuntAlarmReason.SearchClock, null, now);
        }

        private bool Sees(Ship patrol) =>
            Holding < HuntHold.Sight && !hero.Lock.IsConcealed && Sees(patrol, hero.transform.position, hero.transform);

        private bool Sees(Ship patrol, Vector3 to, Transform target)
        {
            var from = patrol.transform.position;
            var offset = GamePlane.WorldPointToPlane(to) - GamePlane.WorldPointToPlane(from);
            var distance = offset.magnitude;
            var inSight = distance <= feel.closeSightRadius || distance <= feel.sightRadius
                && Vector2.Angle(GamePlane.WorldDirToPlane(patrol.transform.up), offset) <= feel.coneDegrees * .5f;
            return inSight && LineOfSight.IsClear(from, to, target, asteroidMask);
        }

        private void Watch(Patrol patrol)
        {
            var sees = Sees(patrol.Ship);
            if (sees)
            {
                patrol.NoteSeen(GamePlane.WorldPointToPlane(hero.transform.position));
                hero.Lock.NoteSighted(lastNow);
            }
            else if (patrol.Seeing)
                patrol.NoteHeading(PlanarVelocity(hero));

            if (sees == patrol.Seeing) return;
            patrol.Seeing = sees;
            if (sees) patrol.Chase();
            if (patrol.Rig) patrol.Rig.PulseMinimapMarker(sees);
            patrol.Show();
            if (sees) PatrolSpotted?.Invoke(sectorIndex, patrol.Ship);
        }

        private static Vector2 PlanarVelocity(Ship ship) =>
            GamePlane.WorldDirToPlane(ship.Body.linearVelocity);

        private void Sound(HuntAlarmReason reason, Ship caller, float now)
        {
            Alarmed = true;
            Holding = HuntHold.None;
            alarmAt = now;
            GraceSecondsLeft = feel.alarmGraceSeconds;
            Released = GraceSecondsLeft <= 0f;
            foreach (var patrol in patrols)
            {
                patrol.Release();
                patrol.Scout.Unaware = false;
                DestroyWedge(patrol);
                if (patrol.Live) patrol.Flight.HuntBySight(hero);
            }
            AlarmRaised?.Invoke(sectorIndex, reason, caller);
        }

        private void SpawnPatrols()
        {
            var center = GamePlane.WorldPointToPlane(hero.transform.position);
            for (var i = 0; i < patrolCount; i++)
            {
                var sectorCenter = GamePlane.WorldPointToPlane(sector.transform.position);
                Vector3 position;
                Vector3 heading;
                Vector2[] route;
                if (i == 0 && opening is { } layout)
                {
                    var approach = feel.routeSpeed * openingCrossingSeconds;
                    route = PatrolRoute.Opening(layout, sectorCenter, openingCrossingAhead, openingSwingDegrees,
                        feel.routeSpeed * openingWaitSeconds, approach, approach + feel.arrivalRadius, out var spawn);
                    position = GamePlane.PlanePointToWorld(spawn);
                    heading = GamePlane.PlaneDirToWorld((route[0] - spawn).normalized);
                }
                else
                {
                    var angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                    heading = GamePlane.PlaneDirToWorld(new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)));
                    position = ClearPoint.Around(center, spawnDistanceMin, spawnDistanceMax, clearanceRadius,
                        field, placementAttempts);
                    route = PatrolRoute.Waypoints(center, sectorCenter, GamePlane.WorldPointToPlane(position),
                        feel.routeStartPass);
                }
                var minion = faction.Faction.Minion;
                var ship = units.SpawnShip(minion.ship, minion.pilot, team, position,
                    GamePlane.PlanePose(GamePlane.Normal, heading), field, minion.Loadout, minion.scale);
                faction.Faction.Dress(ship, minion, faction.Locale);
                var patrol = new Patrol(ship, (AIFlight)ship.Flight, route);
                patrol.Scout.Unaware = true;
                patrol.Wedge = SpawnWedge(ship);
                patrol.OnDamaged = hit =>
                {
                    if (Alarmed || Holding == HuntHold.Patrols || !hero || hit.Info.AttackerId != hero.Id) return;
                    Holding = (HuntHold)Mathf.Min((int)Holding, (int)HuntHold.Clock);
                    SpottedFill = Mathf.Min(1f, SpottedFill + feel.hitFill);
                    if (!patrol.Seeing)
                        patrol.ChaseBlind(GamePlane.WorldPointToPlane(hero.transform.position), PlanarVelocity(hero));
                    PatrolProvoked?.Invoke(sectorIndex, patrol.Ship);
                    if (SpottedFill >= 1f) Sound(HuntAlarmReason.Patrol, patrol.Ship, lastNow);
                };
                ship.Damage.OnDamaged += patrol.OnDamaged;
                patrol.OnJumpRequested = () => patrol.Jumped = true;
                ship.JumpRequested += patrol.OnJumpRequested;
                patrols.Add(patrol);
                products.Add(ship);
            }
        }

        private PatrolSightWedge SpawnWedge(Ship ship)
        {
            var wedgeObject = new GameObject("Patrol sight");
            wedgeObject.transform.SetParent(ship.transform, false);
            var wedge = wedgeObject.AddComponent<PatrolSightWedge>();
            wedge.Build(feel, sightWedge, asteroidMask);
            return wedge;
        }

        private static void DestroyWedge(Patrol patrol)
        {
            if (!patrol.Wedge) return;
            var wedge = patrol.Wedge.gameObject;
            patrol.Wedge = null;
            Destroy(wedge);
        }

        private void DespawnDead()
        {
            for (var i = patrols.Count - 1; i >= 0; i--)
            {
                var patrol = patrols[i];
                if (patrol.Live) continue;
                var ship = patrol.Ship;
                patrols.RemoveAt(i);
                products.Remove(ship);
                if (!ship) continue;
                ship.JumpRequested -= patrol.OnJumpRequested;
                ship.Damage.OnDamaged -= patrol.OnDamaged;
                patrol.Release();
                DestroyWedge(patrol);
                if (!Alarmed) PatrolSilenced?.Invoke(sectorIndex, ship);
                units.DespawnShip(ship);
            }
        }

        private sealed class Patrol
        {
            private const float StillSpeed = 1f;
            // A short lead keeps the orbit near the circle.
            private const float OrbitLead = 40f * Mathf.Deg2Rad;

            public readonly Ship Ship;
            public readonly AIFlight Flight;
            public readonly Pilot Pilot;
            public readonly Scout Scout;
            // A presentation-less ship has no rig, or a dark one: nothing pulses.
            public readonly ShipVisualRig Rig;
            private readonly Vector2[] route;
            private int leg;
            private PatrolMode mode;
            private Vector2 lastSeen;
            private Vector2 lastHeading;
            private float lastSpeed;
            private Vector2 searchCenter;
            private bool circling;
            public Action<AppliedDamage> OnDamaged;
            public PatrolSightWedge Wedge;
            public Action OnJumpRequested;
            public bool Seeing;
            public bool Jumped;

            public bool Live => Ship && Ship.gameObject.activeInHierarchy && !Jumped;

            public Patrol(Ship ship, AIFlight flight, Vector2[] route)
            {
                Ship = ship;
                Flight = flight;
                Pilot = flight.Brain as Pilot;
                if (!Pilot)
                    throw new InvalidOperationException($"Patrol '{ship.name}' needs a pilot to fly its route.");
                Scout = flight.Scout;
                Rig = ship.VisualRig;
                this.route = route;
            }

            public void NoteSeen(Vector2 planePoint) => lastSeen = planePoint;

            public void NoteHeading(Vector2 planarVelocity)
            {
                lastSpeed = planarVelocity.magnitude;
                if (lastSpeed > 0f)
                    lastHeading = planarVelocity / lastSpeed;
            }

            public void Chase()
            {
                mode = PatrolMode.Chase;
                circling = false;
            }

            public void ChaseBlind(Vector2 planePoint, Vector2 planarVelocity)
            {
                Chase();
                NoteSeen(planePoint);
                NoteHeading(planarVelocity);
                Show();
            }

            public void ReturnToRoute()
            {
                if (mode == PatrolMode.Route) return;
                mode = PatrolMode.Route;
                circling = false;
                var here = Here();
                var nearest = 0;
                var best = float.PositiveInfinity;
                for (var i = 0; i < route.Length; i++)
                {
                    var dist = (route[i] - here).sqrMagnitude;
                    if (dist >= best) continue;
                    best = dist;
                    nearest = i;
                }
                leg = nearest;
                Show();
            }

            public void Fly(HuntFeelProfile feel, Ship hero)
            {
                switch (mode)
                {
                    case PatrolMode.Route:
                        FlyRoute(feel.routeSpeed, feel.arrivalRadius);
                        break;
                    case PatrolMode.Chase:
                        FlyChase(feel, hero);
                        break;
                    case PatrolMode.Search:
                        FlySearch(feel);
                        break;
                    default:
                        throw new InvalidOperationException($"Patrol '{Ship.name}' has no fly for mode {mode}.");
                }
            }

            public void Show()
            {
                if (Wedge) Wedge.SetMode(mode, Seeing);
            }

            private void FlyChase(HuntFeelProfile feel, Ship hero)
            {
                if (Seeing)
                {
                    Pilot.SteerTo(GamePlane.WorldPointToPlane(hero.transform.position), feel.seekSpeed);
                    return;
                }

                var here = Here();
                if ((lastSeen - here).sqrMagnitude <= feel.arrivalRadius * feel.arrivalRadius)
                {
                    BeginSearch(feel, here);
                    FlySearch(feel);
                    return;
                }

                Pilot.SteerTo(lastSeen, feel.seekSpeed);
            }

            private void BeginSearch(HuntFeelProfile feel, Vector2 here)
            {
                mode = PatrolMode.Search;
                searchCenter = lastSpeed < StillSpeed ? lastSeen : lastSeen + lastHeading * feel.followDistance;
                circling = (searchCenter - here).sqrMagnitude <= feel.arrivalRadius * feel.arrivalRadius;
                Show();
            }

            private void FlySearch(HuntFeelProfile feel)
            {
                var here = Here();
                if (!circling)
                {
                    if ((searchCenter - here).sqrMagnitude <= feel.arrivalRadius * feel.arrivalRadius)
                        circling = true;
                    else
                    {
                        Pilot.SteerTo(searchCenter, feel.seekSpeed);
                        return;
                    }
                }

                var offset = here - searchCenter;
                var bearing = Mathf.Atan2(offset.y, offset.x);
                var ahead = bearing + OrbitLead;
                Pilot.SteerTo(
                    searchCenter + new Vector2(Mathf.Cos(ahead), Mathf.Sin(ahead)) * feel.searchRadius,
                    feel.seekSpeed);
            }

            private Vector2 Here() => GamePlane.WorldPointToPlane(Ship.transform.position);

            // Steering at zero speed brakes the ship where it is, guns cold; clearing it would hand it back to its brain.
            public void Wait() => Pilot.SteerTo(Here(), 0f);

            private void FlyRoute(float speed, float arrivalRadius)
            {
                var here = Here();
                if ((route[leg] - here).sqrMagnitude <= arrivalRadius * arrivalRadius) leg = (leg + 1) % route.Length;
                Pilot.SteerTo(route[leg], speed);
            }

            public void Release()
            {
                Pilot.ClearSteer();
                if (Rig) Rig.PulseMinimapMarker(false);
            }
        }

#if UNITY_EDITOR
        internal void Configure(HuntFeelProfile feel, SectorFaction faction, float spawnDistance,
            Material sightWedge = null)
        {
            this.feel = feel;
            this.faction = faction;
            spawnDistanceMin = spawnDistanceMax = spawnDistance;
            this.sightWedge = sightWedge;
        }
#endif
    }
}
