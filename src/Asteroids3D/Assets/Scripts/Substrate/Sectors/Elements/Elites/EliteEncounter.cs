using System;
using System.Collections.Generic;
using AI;
using AI.Scanning;
using Damage;
using Loot;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Ships.Loadout;
using Ships.Registry;
using Substrate.Sectors.Factions;
using Substrate.Services.Units;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Elites
{
    /// <summary>
    /// A sector's elite: one upgraded ship summoned once the sector's phases run out, whose
    /// death opens extraction. The sector's wave director (<see cref="WaveDirector"/>) owns it and drives
    /// it (Begin, Summon, End), so it is neither a spawner nor a module in the sector's manifest. As the
    /// elite's hull falls through its profile's escalation steps, fire mods stack and a mirage-split
    /// stealth kit splits at once. Adds arrive at those hull steps or on the profile's timer, never both.
    /// Its ships come from the sector's faction: the elite flies that faction's elite chassis and pilot
    /// in its hull paint; adds fly the minion rank and its pilot with the slot's kit, hold places on the
    /// elite's ring, and dead or jumped adds despawn the next tick.
    /// Its profile is its wave director's, handed to <see cref="Begin"/>.
    /// <see cref="Announced"/> and <see cref="Beaten"/> carry data only, with no display strings.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1318
    /// </summary>
    public sealed class EliteEncounter : MonoBehaviour, IEliteStatus
    {
        private const float EscortDistanceInEliteRadii = 3f;

        [Header("Ships")]
        [Tooltip("The sector's faction. The elite flies its elite chassis and pilot in its hull paint. Escorts fly the " +
                 "minion rank and its pilot.")]
        [SerializeField] private SectorFaction faction;
        [SerializeField] private int team = 1;

        [Header("Placement")]
        [Tooltip("Plane distance from the hero the elite arrives at.")]
        [SerializeField] private float spawnRadius = 55f;
        [Tooltip("World-unit radius around a candidate spawn that must be clear of asteroids. The elite and its " +
                 "escorts share it. Raising it rejects more crowded points.")]
        [SerializeField] private float clearanceRadius = 6f;
        [Tooltip("Random angles tried for a clear point; the last one tried is used when none is clear.")]
        [SerializeField, Min(1)] private int placementAttempts = 8;

        private readonly List<Ship> escorts = new();
        private readonly List<int> places = new();
        private readonly List<Action> jumpHandlers = new();
        private readonly HashSet<Ship> jumped = new();
        private EliteProfile profile;
        private IUnitService units;
        private IObstacleField field;
        private Ship hero;
        private Ship elite;
        private LullModStack stack;
        private EliteMoment moment;
        private int sectorIndex;
        private int nextStep;
        private Ship[] timerShips;
        private float nextTimerAt;

        public event Action<EliteMoment> Announced;
        public event Action<EliteMoment> Beaten;

        public bool IsBeaten { get; private set; }

        public bool Summoned { get; private set; }

        public string Name => faction.Faction.EliteName;
        public bool Present => elite && elite.gameObject.activeInHierarchy;
        internal Ship Ship => elite;
        public float HullPct => Present ? elite.HealthPct : 0f;
        public float ShieldPct => Present ? elite.ShieldPct : 0f;

        /// <summary>Throws, naming the fault, when <paramref name="profile"/> cannot drive this encounter.</summary>
        internal void CheckProfile(EliteProfile profile)
        {
            if (!profile)
                throw new InvalidOperationException($"EliteEncounter on '{name}' needs its wave director's elite profile, and it names none.");
            try
            {
                profile.Validate();
            }
            catch (InvalidOperationException invalid)
            {
                throw new InvalidOperationException($"EliteEncounter on '{name}': {invalid.Message}", invalid);
            }
        }

        public void Begin(SectorBuildContext ctx, EliteProfile profile)
        {
            this.profile = profile;
            if (!faction)
                throw new InvalidOperationException(
                    $"EliteEncounter on '{name}' needs a sector faction wired.");

            ResetState();
            units = ctx.Units;
            field = ctx.Field;
            hero = ctx.Hero;
            sectorIndex = ctx.Dealt.Position;
        }

        public void Summon() => Summon(null);

        internal void Summon(Vector3? arrival)
        {
            if (Summoned)
                throw new InvalidOperationException($"EliteEncounter on '{name}' already summoned its elite this sector.");
            if (!hero)
                throw new InvalidOperationException($"EliteEncounter on '{name}' places its elite around the hero, and the sector has none.");
            Summoned = true;

            var center = GamePlane.WorldPointToPlane(hero.transform.position);
            var position = arrival ?? ClearPoint(center, spawnRadius, clearanceRadius);
            stack = new LullModStack();
            foreach (var mod in profile.Mods) stack.Add(mod);
            var ship = faction.Faction.EliteShip;
            elite = units.SpawnShip(ship, faction.Faction.ElitePilot, team, position, FacingHero(position), field,
                new ShipLoadout(ship, profile.Primary, profile.Secondary), stack);
            faction.Faction.DressElite(elite, faction.Locale);
            elite.Damage.OnDeath += OnEliteDeath;
            moment = new EliteMoment(sectorIndex, faction.Faction.id, elite.Id);
            var timerAdds = profile.AddTimer.adds;
            timerShips = new Ship[timerAdds == null ? 0 : timerAdds.Length];
            nextTimerAt = Time.time + profile.AddTimer.startSeconds;
            Announced?.Invoke(moment);
        }

        public void End()
        {
            if (elite)
            {
                elite.Damage.OnDeath -= OnEliteDeath;
                units.DespawnShip(elite);
            }
            for (var i = 0; i < escorts.Count; i++)
            {
                var ship = escorts[i];
                if (!ship) continue;
                ship.JumpRequested -= jumpHandlers[i];
                units.DespawnShip(ship);
            }
            ResetState();
            units = null;
            field = null;
            hero = null;
        }

        private void ResetState()
        {
            escorts.Clear();
            places.Clear();
            jumpHandlers.Clear();
            jumped.Clear();
            elite = null;
            stack = null;
            nextStep = 0;
            timerShips = null;
            nextTimerAt = 0f;
            Summoned = false;
            IsBeaten = false;
        }

        private void Update() => Tick(Time.time);

        internal void Tick(float now)
        {
            PruneEscorts();
            if (!Present) return;
            var steps = profile.Escalation;
            while (nextStep < steps.Length && elite.HealthPct <= steps[nextStep].hull)
                Escalate(steps[nextStep++]);
            if (profile.AddsArrive != EliteAddTiming.Timer) return;
            if (!hero || !hero.gameObject.activeInHierarchy) return;
            if (now < nextTimerAt) return;
            var adds = profile.AddTimer.adds;
            for (var i = 0; i < timerShips.Length; i++)
            {
                if (timerShips[i] && escorts.Contains(timerShips[i])) continue;
                timerShips[i] = SpawnAdd(adds[i]);
            }
            nextTimerAt = now + profile.AddTimer.everySeconds;
        }

        private void Escalate(EscalationStep step)
        {
            if (profile.AddsArrive == EliteAddTiming.HullSteps && step.adds != null)
                foreach (var add in step.adds)
                    SpawnAdd(add);
            if (step.fireMods != null)
                foreach (var mod in step.fireMods) stack.Add(mod);
            var stealth = elite.Keystone as Stealth;
            if (stealth && stealth.HasMirage)
                stealth.TriggerMirage(elite.Kinematics);
        }

        private Ship SpawnAdd(EliteAdd add)
        {
            var center = GamePlane.WorldPointToPlane(elite.transform.position);
            var distance = EscortDistanceInEliteRadii * elite.ShipRadius;
            var rank = faction.Faction.Minion.Wielding(add.kit);
            var position = ClearPoint(center, distance, clearanceRadius);
            var escort = units.SpawnShip(rank.ship, rank.pilot, team, position, FacingHero(position), field,
                rank.Loadout);
            faction.Faction.Dress(escort, rank, faction.Locale);
            var place = FreePlace();
            var flight = (AIFlight)escort.Flight;
            flight.FollowLeader(elite, place);
            flight.HuntBySight(hero);
            Action handler = () => jumped.Add(escort);
            escort.JumpRequested += handler;
            escorts.Add(escort);
            places.Add(place);
            jumpHandlers.Add(handler);
            return escort;
        }

        private void PruneEscorts()
        {
            for (var i = escorts.Count - 1; i >= 0; i--)
            {
                var ship = escorts[i];
                if (Flying(ship) && !jumped.Contains(ship)) continue;
                if (ship) ship.JumpRequested -= jumpHandlers[i];
                if (ship) units.DespawnShip(ship);
                jumpHandlers.RemoveAt(i);
                places.RemoveAt(i);
                jumped.Remove(ship);
                escorts.RemoveAt(i);
            }
        }

        private static bool Flying(Ship ship) => ship && ship.gameObject.activeInHierarchy;

        private int FreePlace()
        {
            var taken = new List<int>();
            for (var i = 0; i < escorts.Count; i++)
                if (Flying(escorts[i]) && !jumped.Contains(escorts[i]))
                    taken.Add(places[i]);
            return WaveDirector.FreePlace(taken);
        }

        private void OnEliteDeath(ShipId victim, DamageInfo killingBlow)
        {
            IsBeaten = true;
            Beaten?.Invoke(moment);
        }

        private Vector3 ClearPoint(Vector2 center, float distance, float clearance)
        {
            var position = Vector3.zero;
            for (var attempt = 0; attempt < placementAttempts; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var planePoint = center + outward * distance;
                position = GamePlane.PlanePointToWorld(planePoint);
                if (Placement.ClearPoint.IsClear(field, planePoint, clearance)) break;
            }
            return position;
        }

        private Quaternion FacingHero(Vector3 position)
        {
            var toHero = GamePlane.WorldPointToPlane(hero.transform.position) - GamePlane.WorldPointToPlane(position);
            return GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(toHero.normalized));
        }

#if UNITY_EDITOR
        internal void Configure(SectorFaction faction)
        {
            this.faction = faction;
        }
#endif
    }
}
