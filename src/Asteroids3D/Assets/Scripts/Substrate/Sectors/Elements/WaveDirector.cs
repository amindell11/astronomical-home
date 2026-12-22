using Balance;
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using AI.Pilots;
using AI.Scanning;
using AI.Tactics;
using Combat.Weapons;
using Loot;
using Ships;
using Ships.Command;
using Ships.Mods;
using Ships.Registry;
using Substrate.Sectors.Activation;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Waves;
using Substrate.Sectors.Factions;
using Substrate.Services.Units;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements
{
    /// <summary>
    /// Owns the sector's rival squads and any elite encounter. Timed phases send rivals with minions,
    /// or reinforce the least-escorted rival when the rival cap is full. Hunts and enemy clears pace
    /// the schedule, and regrouping minions rejoin the next new rival.
    /// Repair relays call waves while active. Guarded-site patrols run on independent alert states.
    /// An ambush run springs cloaked corridor ambushes, then summons the elite at the fixed jump gate.
    /// Each elite receives minions on the final phase's beat after its own grace period. Wave and elite
    /// escorts share formation places. The first live tick can spawn ships after the asteroid field lays out.
    /// </summary>
    public class WaveDirector : SectorSpawner, IDealtSectorReader, IWaveSignal
    {
        [Tooltip("The sector's faction. Each wave is its rival leading minions, on the dealt recipe's kits (else the rank's kit) and the rank's pilot.")]
        [SerializeField] private SectorFaction faction;
        [Tooltip("Team number assigned to this sector's enemies. Ships and pylons on this team are allies.")]
        [SerializeField] private int team = 1;

        [Header("Sector phases")]
        [Tooltip("Seconds each lull runs once the phase before it is clear. Higher gives more travel time.")]
        [Stat, SerializeField, Min(0f)] private float lullSeconds = 16f;
        [Tooltip("Minimum seconds after clearing every enemy before the next wave, between waves inside a phase. Higher gives late clears more recovery time.")]
        [Stat, SerializeField, Min(0f)] private float minimumRecoverySeconds = 6f;
        [Tooltip("Maximum seconds after clearing every enemy before the next wave, between waves inside a phase, at least the minimum. Lower brings the next wave sooner after a fast clear.")]
        [Stat, SerializeField, Min(0f)] private float maximumRecoverySeconds = 12f;
        [Tooltip("Seconds from the sector's start to phase one's opening, with nothing spawning.")]
        [Stat, SerializeField, Min(0f)] private float openingLullSeconds = 5f;
        [Tooltip("The sector's opening hunt. Set, the opening lull lasts until the hunt releases; unset, the seconds above.")]
        [SerializeField] private SectorHunt hunt;
        [Tooltip("The sector's elite; set, a lull follows the last phase, and when the table is done the director summons it and sends no more waves.")]
        [SerializeField] private EliteEncounter elite;
        [Tooltip("Seconds into the elite's fight before the last phase's beat starts sending it minions, up to the minion cap.")]
        [Stat, SerializeField, Min(0f)] private float eliteGraceSeconds = 30f;

        [Header("Encounter")]
        [Tooltip("This sector's phases, in the order it flies them: how long each lasts, whether it sends waves, " +
                 "how many minions fly with each wave's rival, and the seconds between waves. More or longer phases " +
                 "make the sector longer before its elite.")]
        [Stat(Ordered = true), SerializeField] private SectorPhase[] phases = Array.Empty<SectorPhase>();
        [Tooltip("Most rivals alive that this sector's waves fill to, at least 1. A wave comes only while there is " +
                 "room for its rival; with none, its minions reinforce a live rival instead. Raise it for crowded fights.")]
        [Stat, SerializeField, Min(1)] private int rivalCap = 1;
        [Tooltip("Most minions alive, hunt patrols included, that this sector's waves fill to. A wave's minions " +
                 "arrive trimmed to the room left; 0 sends rivals alone.")]
        [Stat, SerializeField, Min(0)] private int minionCap = 4;
        [Tooltip("How strong the elite this sector ends at is; it flies the sector's faction under that faction's " +
                 "elite name. None when no elite is wired above.")]
        [SerializeField] private EliteProfile eliteProfile;

        [Tooltip("Passive fitted to every guarded-site rival. Leave empty to use only the rival's loadout.")]
        [SerializeField] private PassiveMod guardedRivalMod;

        [Header("Placement")]
        [Tooltip("Plane distance from the hero; author it past the camera's widest view so ships arrive off screen.")]
        [SerializeField] private float spawnRadius = 55f;
        [Tooltip("Distance along the ring between ships of one wave.")]
        [SerializeField, Min(0f)] private float groupSpread = 8f;
        [Tooltip("How much farther from the hero the backline arrives than the front screen, in units (0 or more); higher values push it deeper and give the screen more room.")]
        [SerializeField, Min(0f)] private float backlineDepth = 10f;
        [Tooltip("Arc distance in units (0 or more) between flank ships and from the screen end; higher values spread flankers wider, 0 stacks them on the screen end.")]
        [SerializeField, Min(0f)] private float flankSpread = 14f;
        [Tooltip("A candidate point overlapping an asteroid within this radius is rejected.")]
        [SerializeField] private float clearanceRadius = 6f;
        [Tooltip("Random angles tried per spawn; none clear skips this tick.")]
        [SerializeField, Min(1)] private int placementAttempts = 4;
        [Tooltip("Plane distance ahead of the hero's nose at which an ambushing rival arrives concealed.")]
        [SerializeField] private float ambushSpawnAhead = 25f;

        private readonly List<Ship> products = new();
        private readonly HashSet<Ship> rivals = new();
        private readonly HashSet<Ship> jumped = new();
        private readonly List<Action> jumpHandlers = new();
        private readonly List<Ship> leaders = new();
        private readonly List<int> places = new();
        private IUnitService units;
        internal IObstacleField field;
        private Ship hero;
        private SectorPhaseSchedule schedule;
        private float startTime;
        private bool started;
        private bool huntReleased;
        private bool rivalAmbushes;
        private IReadOnlyList<WaveRecipe> recipes;
        private RecipeDeck deck;
        private int? dealtRecipe;
        private bool minionsRegroup;
        private int regrouping;
        private int openedPhase;
        private int sectorIndex;
        private int? pending;
        private float nextWaveAt;
        private int observedAlive;
        private float eliteSince;
        private SectorEventBus sectorBus;
        private PhaseSpineModule fixedSpine;
        private Sector fixedSector;
        private int engagedRelay;
        private StrongpointPatrol[] guardedSquads;
        private bool presentGuardedSites;
        private bool relayOpeningSent;
        private int ambushesSent;

        public event Action<int, Ship> WaveSent;

        public event Action<int> RivalFell;

        /// <summary>Where the phase table stands as of the last tick.</summary>
        public SectorPhaseMark Phase { get; private set; }

        /// <summary>The phase's last wave is out and enemies remain, so its lull waits for the clear.</summary>
        public bool HoldsForClear { get; private set; }

        public float NextWaveSeconds { get; private set; }

        public bool WaveAhead { get; private set; }

        /// <summary>True when a lull follows this sector's last phase, before its elite.</summary>
        public bool ClosingLull => schedule != null && schedule.HasClosingLull;

        internal bool SupportsRelays => elite && minionCap > 0 && phases.Length >= RepairRelayRun.Count
            && phases.Take(RepairRelayRun.Count).All(phase => phase.sendsWaves && phase.fewestMinions > 0);

        internal bool SupportsGuardedSites => hunt && elite && minionCap > 0 && phases.Length > 0
            && phases[^1].sendsWaves && phases[^1].fewestMinions > 0;
        internal bool SupportsAmbushRun => elite && minionCap > 0 && phases.Length > 0
            && phases[^1].sendsWaves && phases[^1].fewestMinions > 0;
        internal int GuardedSitesCleared { get; private set; }
        internal bool IsGuardedSiteCleared(int index) => guardedSquads != null && guardedSquads[index].Pylon.IsDestroyed;
        internal Ship GuardedElite => elite.Ship;

        public IEliteStatus Elite => elite ? elite : null;

        /// <summary>In a lull after a phase, or the graceSeconds after one ends.</summary>
        public bool InLullWindow(float graceSeconds)
        {
            if (Phase.InOpeningLull) return false;
            if (Phase.InLull) return true;
            if (Phase.Done) return ClosingLull && Phase.ElapsedSeconds < graceSeconds;
            return Phase.Index > 0 && Phase.ElapsedSeconds < graceSeconds;
        }

        /// <summary>Seconds until <see cref="InLullWindow"/> turns false as the schedule stands; 0 outside the window.</summary>
        public float LullWindowSecondsLeft(float graceSeconds)
        {
            if (Phase.InOpeningLull) return 0f;
            if (Phase.InLull) return Phase.SecondsLeft + graceSeconds;
            if (Phase.Done && !ClosingLull) return 0f;
            return Phase.Done || Phase.Index > 0 ? Mathf.Max(0f, graceSeconds - Phase.ElapsedSeconds) : 0f;
        }

        public int PhaseCount => phases.Length;

        /// <summary>No phases, a cap out of range, a phase whose minion range runs backwards, a wired elite without a valid profile, a recipe failing validation, or a rank missing its kit or pilot, fails when the sector is dealt.</summary>
        public void CheckDealt(DealtSector dealt)
        {
            if (phases.Length == 0)
                throw new InvalidOperationException($"WaveDirector on '{name}' has no phases.");
            if (minimumRecoverySeconds < 0f || maximumRecoverySeconds < minimumRecoverySeconds)
                throw new InvalidOperationException($"WaveDirector on '{name}' has invalid recovery bounds {minimumRecoverySeconds}..{maximumRecoverySeconds}.");
            if (rivalCap < 1)
                throw new InvalidOperationException($"WaveDirector on '{name}' asks for a rival cap of {rivalCap}.");
            if (minionCap < 0)
                throw new InvalidOperationException($"WaveDirector on '{name}' asks for a minion cap of {minionCap}.");
            for (var i = 0; i < phases.Length; i++)
            {
                var phase = phases[i];
                if (!phase.sendsWaves) continue;
                if (phase.fewestMinions < 0 || phase.fewestMinions > phase.mostMinions)
                    throw new InvalidOperationException(
                        $"WaveDirector on '{name}' phase {i} asks for {phase.fewestMinions}..{phase.mostMinions} minions.");
            }

            if (elite) elite.CheckProfile(eliteProfile);
            if (!faction)
                throw new InvalidOperationException($"WaveDirector on '{name}' needs its faction.");
            if (!dealt.Faction)
                throw new InvalidOperationException($"WaveDirector on '{name}' flies its sector's faction, and sector '{dealt.Name}' names none.");
            _ = dealt.Faction.Rival;
            _ = dealt.Faction.Minion;
            dealt.Faction.CheckWaves();
        }

        protected override IEnumerator Produce(SectorBuildContext ctx)
        {
            sectorIndex = ctx.Dealt.Position;
            var rivalTemper = TemperOf(ctx.Dealt.Faction.Rival.pilot);
            rivalAmbushes = rivalTemper && rivalTemper.ambushes;
            recipes = ctx.Dealt.Faction.Waves(rivalAmbushes);
            deck = new RecipeDeck(recipes.Count, n => UnityEngine.Random.Range(0, n));
            dealtRecipe = null;
            var minionTemper = TemperOf(ctx.Dealt.Faction.Minion.pilot);
            minionsRegroup = minionTemper && minionTemper.regroupsWithoutLeader;
            regrouping = 0;
            if (elite) elite.Begin(ctx, eliteProfile, AddWavePlacesAroundElite);
            products.Clear();
            jumped.Clear();
            jumpHandlers.Clear();
            leaders.Clear();
            places.Clear();
            rivals.Clear();
            Spawned = products;
            guardedSquads = null;
            GuardedSitesCleared = 0;
            ambushesSent = 0;

            if (!ctx.Hero)
            {
                Debug.LogError($"WaveDirector on '{name}' has no hero — director is inert.", this);
                yield break;
            }

            WarmEnemyKits(ctx.Dealt.Faction);
            BuildSchedule();

            units = ctx.Units;
            field = ctx.Field;
            hero = ctx.Hero;
            started = false;
            Phase = schedule.At(0f);
            var spine = ctx.Sector ? ctx.Sector.Module<PhaseSpineModule>() : null;
            if (spine && (spine.RepairRelays || spine.GuardedSites || spine.AmbushRun))
            {
                sectorBus = ctx.Bus;
                fixedSpine = spine;
                fixedSector = ctx.Sector;
                presentGuardedSites = ctx.PresentationEnabled;
                engagedRelay = -1;
                relayOpeningSent = false;
                pending = null;
                HoldsForClear = false;
                WaveAhead = false;
                NextWaveSeconds = 0f;
            }
        }

        private void WarmEnemyKits(Faction sectorFaction)
        {
            var rival = sectorFaction.Rival;
            var minion = sectorFaction.Minion;
            var warmed = new HashSet<(Ship, Flight, WeaponComponent)>();

            Warm(rival);
            Warm(minion);
            foreach (var recipe in recipes)
            {
                Warm(rival.Wielding(recipe.rival.kit));
                foreach (var entry in recipe.minions)
                    Warm(minion.Wielding(entry.kit));
            }

            void Warm(FactionRank rank)
            {
                if (warmed.Add((rank.ship, rank.pilot, rank.kit)))
                    Factory.WarmShip(rank.ship, rank.pilot, team, rank.Loadout);
            }
        }

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            if (guardedSquads != null)
                foreach (var squad in guardedSquads)
                    squad.Dispose();
            guardedSquads = null;
            sectorBus = null;
            fixedSpine = null;
            fixedSector = null;
            if (elite) elite.End();
            hero = null;
            for (var i = 0; i < products.Count; i++)
                if (products[i]) products[i].JumpRequested -= jumpHandlers[i];
            jumpHandlers.Clear();
            leaders.Clear();
            places.Clear();
            jumped.Clear();
            regrouping = 0;
            var teardown = base.OnTeardown(ctx);
            while (teardown.MoveNext()) yield return teardown.Current;
            products.Clear();
            rivals.Clear();
            units = null;
            field = null;
        }

        private void Update()
        {
            if (!hero || !hero.gameObject.activeInHierarchy) return;
            Tick(Time.time);
        }

        internal void Tick(float now)
        {
            if (fixedSpine)
            {
                if (sectorBus.Frozen) return;
                if (fixedSpine.GuardedSites) TickGuardedSites(now);
                else if (fixedSpine.AmbushRun) TickAmbushRun(now);
                else TickRelays(now);
                return;
            }

            if (!started)
            {
                started = true;
                BeginSchedule(now);
            }

            DespawnDead();
            HoldForHunt(now);
            Advance(now, Alive);
            SummonElite(now);
            SendDueWave(now);
            Observe(now, Alive);
        }

        private void TickRelays(float now)
        {
            DespawnDead();
            if (!sectorBus.Get(RepairRelayRun.OpeningWaveCleared))
            {
                TickRelayOpening(now);
                return;
            }
            if (sectorBus.Get(RepairRelayRun.BothRestored))
            {
                if (!sectorBus.Get(RepairRelayRun.GateApproached)) return;
                if (!elite.Summoned)
                {
                    Phase = new SectorPhaseMark(phases.Length - 1, false, false, true, 0f, 0f, 0f);
                    pending = null;
                    nextWaveAt = now;
                    SummonElite(now, fixedSpine.RelayEliteArrival(fixedSector));
                }
                SendDueWave(now);
                return;
            }

            var active = sectorBus.Get(RepairRelayRun.Active[1]) ? 1
                : sectorBus.Get(RepairRelayRun.Active[0]) ? 0 : -1;
            if (active < 0) return;
            var phase = phases[active];
            if (engagedRelay != active)
            {
                engagedRelay = active;
                Phase = new SectorPhaseMark(active, false, false, false, 0f, 0f, 0f);
                pending = null;
                nextWaveAt = now;
            }
            if (now < nextWaveAt) return;

            pending ??= Draw(phase);
            // Leave room for the second relay's first attackers even if the first group survives.
            if (Send(pending.Value, active == 0 ? 1 : 0)) Arrived(now);
        }

        private void TickAmbushRun(float now)
        {
            DespawnDead();
            if (sectorBus.Get(AmbushCorridor.GateApproached))
            {
                if (!elite.Summoned)
                {
                    Phase = new SectorPhaseMark(phases.Length - 1, false, false, true, 0f, 0f, 0f);
                    pending = null;
                    nextWaveAt = now;
                    SummonElite(now, fixedSpine.RelayEliteArrival(fixedSector));
                }
                SendDueWave(now);
                return;
            }

            if (ambushesSent < AmbushCorridor.AmbushCount && sectorBus.Get(AmbushCorridor.AmbushTriggered[ambushesSent]))
            {
                var phaseIndex = Mathf.Min(ambushesSent, phases.Length - 1);
                Phase = new SectorPhaseMark(phaseIndex, false, false, false, 0f, 0f, 0f);
                var rival = TrySend(AmbushCorridor.MinionsPerAmbush, canJump: false, cloakRival: true);
                if (!rival) return;
                WaveSent?.Invoke(sectorIndex, rival);
                ambushesSent++;
            }
        }

        private void TickGuardedSites(float now)
        {
            if (guardedSquads == null) StageGuardedSquads();
            DespawnDead();

            foreach (var squad in guardedSquads) squad.Tick(now);
            if (elite.Summoned) SendDueWave(now);
        }

        private void StageGuardedSquads()
        {
            guardedSquads = new StrongpointPatrol[PhaseSpineModule.GuardedSiteCount];
            for (var site = 0; site < guardedSquads.Length; site++)
            {
                var center = fixedSpine.GuardedSitePosition(fixedSector, site);
                var route = StrongpointPatrol.Route(site, center, fixedSector.StartPoint);
                var pylon = StrongpointPylon.Spawn(fixedSector.transform, center, team,
                    presentGuardedSites, fixedSector.StationDress);
                var recipe = recipes[deck.Deal()];
                var roster = Roster(recipe, site + 1, faction.Faction.Minion.kit);
                var ships = new Ship[roster.Length + 1];
                var heading = (route[1] - route[0]).normalized;
                LullModStack mods = null;
                if (guardedRivalMod)
                {
                    mods = new LullModStack();
                    mods.Add(guardedRivalMod);
                }

                var leader = Spawn(faction.Faction.Rival.Wielding(recipe.rival.kit), route[0],
                    route[0] + heading, asRival: true, canJump: false, mods: mods);
                ships[0] = leader;
                for (var i = 0; i < roster.Length; i++)
                {
                    var point = route[0] + StrongpointPatrol.EscortOffset(site, heading, i, groupSpread);
                    var minion = Spawn(faction.Faction.Minion.Wielding(roster[i].kit), point, point + heading,
                        canJump: false);
                    Follow(minion, leader, FreePlace(PlacesAround(leader)));
                    ships[i + 1] = minion;
                }

                guardedSquads[site] = new StrongpointPatrol(site, center, route, pylon, ships, hero, hunt,
                    presentGuardedSites, groupSpread, () => sectorBus.Frozen,
                    caller => WaveSent?.Invoke(sectorIndex, caller), ClearGuardedSite);
            }
        }

        private void ClearGuardedSite()
        {
            GuardedSitesCleared++;
            if (GuardedSitesCleared != guardedSquads.Length) return;

            var now = Time.time;
            Phase = new SectorPhaseMark(phases.Length - 1, false, false, true, 0f, 0f, 0f);
            nextWaveAt = now;
            SummonElite(now, GamePlane.PlanePointToWorld(fixedSpine.StrongholdPosition(fixedSector)));
        }

        private void TickRelayOpening(float now)
        {
            if (relayOpeningSent)
            {
                if (Alive == 0)
                {
                    HoldsForClear = false;
                    sectorBus.Latch(RepairRelayRun.OpeningWaveCleared);
                }
                return;
            }

            if (!fixedSpine.Hunt.Released) return;
            Phase = new SectorPhaseMark(0, false, false, false, 0f, 0f, 0f);
            pending ??= Draw(phases[0]);
            if (!Send(pending.Value)) return;

            Arrived(now);
            relayOpeningSent = true;
            HoldsForClear = true;
        }

        private bool Send(int drawn, int reservedMinionSlots = 0)
        {
            if (WavesOver) return TryReinforce(MinionRoom(drawn, AliveMinions), _ => elite.Ship);
            if (!RivalRoom(rivals.Count))
                return TryReinforce(MinionRoom(drawn, AliveMinions + reservedMinionSlots), LeastEscorted);
            var sent = MinionRoom(drawn + regrouping, AliveMinions + reservedMinionSlots);
            var rival = TrySend(sent);
            if (!rival) return false;
            regrouping = Rejoined(regrouping, sent);
            WaveSent?.Invoke(sectorIndex, rival);
            return true;
        }

        internal int Alive => products.Count + (hunt ? hunt.LivePatrols : 0);

        private int AliveMinions => Alive - rivals.Count;

        internal bool RivalRoom(int aliveRivals) => aliveRivals < rivalCap;

        internal int MinionRoom(int minions, int aliveMinions) => Mathf.Clamp(minionCap - aliveMinions, 0, minions);

        /// <summary>Held minions fill a sent wave's minion places first; the rest wait for a later wave.</summary>
        internal static int Rejoined(int regrouping, int sent) => regrouping - Mathf.Min(regrouping, sent);

        /// <summary>True for a rival of this director's waves until the tick after its death despawns it.</summary>
        public bool IsRival(ShipId ship)
        {
            foreach (var rival in rivals)
                if (rival.Id == ship) return true;
            return false;
        }

        /// <summary>The free place nearest the leader: -1, +1, -2, +2 and on.</summary>
        internal static int FreePlace(ICollection<int> taken)
        {
            for (var step = 1; ; step++)
            {
                if (!taken.Contains(-step)) return -step;
                if (!taken.Contains(step)) return step;
            }
        }

        private void BuildSchedule()
        {
            var closing = elite ? lullSeconds : 0f;
            schedule = new SectorPhaseSchedule(phases, lullSeconds, openingLullSeconds, closing);
        }

        internal void BeginSchedule(float now)
        {
            startTime = now;
            openedPhase = -1;
            huntReleased = false;
            pending = null;
            nextWaveAt = now;
            observedAlive = 0;
            Phase = schedule.At(0f);
            HoldsForClear = false;
            WaveAhead = false;
            NextWaveSeconds = 0f;
        }

        /// <summary>Holds the opening lull at its start until the hunt releases, then ends it, once.</summary>
        internal void HoldForHunt(float now)
        {
            if (!hunt || huntReleased || !Phase.InOpeningLull) return;
            huntReleased = hunt.Released;
            startTime = huntReleased ? now - openingLullSeconds : now;
        }

        internal void Advance(float now) => Phase = schedule.At(now - startTime);

        internal void Advance(float now, int alive)
        {
            var inPhase = InPhase;
            if (observedAlive > 0 && alive == 0 && inPhase)
                BoundRecovery(now);
            if (inPhase && WavesDone(now))
            {
                if (alive == 0) schedule.EndPhase(Phase.Index, now - startTime);
                else schedule.HoldPhase(Phase.Index);
            }
            Advance(now);
            HoldsForClear = !Phase.InLull && !Phase.Done && schedule.Held(Phase.Index);
        }

        private bool InPhase => !Phase.InLull && !Phase.Done && openedPhase == Phase.Index;

        private float PhaseEndAt => startTime + schedule.PhaseEnd(Phase.Index);

        private bool WavesDone(float now)
        {
            if (schedule.Held(Phase.Index) || now >= PhaseEndAt) return true;
            return phases[Phase.Index].sendsWaves && pending == null && nextWaveAt >= PhaseEndAt;
        }

        private void BoundRecovery(float now)
        {
            if (!phases[Phase.Index].sendsWaves || schedule.Held(Phase.Index) || nextWaveAt >= PhaseEndAt) return;
            var due = Mathf.Max(now, nextWaveAt);
            var adjusted = now + Mathf.Clamp(due - now, minimumRecoverySeconds, maximumRecoverySeconds);
            schedule.ShiftPhaseEnd(Phase.Index, adjusted - due);
            nextWaveAt = adjusted;
        }

        private void SummonElite(float now, Vector3? arrival = null)
        {
            if (!WavesOver || elite.Summoned) return;
            elite.Summon(arrival);
            eliteSince = now;
        }

        /// <summary>True once, on the first tick of each phase; a lull or the done table opens nothing.</summary>
        internal bool OpensPhase()
        {
            if (Phase.Done || Phase.InLull || Phase.Index == openedPhase) return false;
            openedPhase = Phase.Index;
            return true;
        }

        private bool WavesOver => elite && Phase.Done;

        private bool EliteCallsMinions(float now) => elite.Present && now >= eliteSince + eliteGraceSeconds;

        private void SendDueWave(float now)
        {
            var minions = WaveDue(now);
            if (minions != null && Send(minions.Value))
                Arrived(now);
        }

        internal int? WaveDue(float now)
        {
            if (Phase.InLull || HoldsForClear || (WavesOver && !EliteCallsMinions(now)))
                return null;

            var phase = phases[Phase.Index];
            if (OpensPhase())
            {
                nextWaveAt = now;
                pending = Draw(phase);
            }
            else if (now < nextWaveAt) return null;
            else if (pending == null) pending = Draw(phase);
            return pending;
        }

        internal void Arrived(float now)
        {
            pending = null;
            nextWaveAt = now + phases[Phase.Index].waveEvery;
        }

        internal void Observe(float now, int alive)
        {
            var phase = phases[Phase.Index];
            var untilWave = nextWaveAt - now;
            observedAlive = alive;
            var inPhase = !Phase.InLull && !Phase.Done;
            var waveLeft = !HoldsForClear && phase.sendsWaves && (pending != null || untilWave < Phase.SecondsLeft);
            var waveFits = inPhase && waveLeft;

            if (HoldsForClear)
                NextWaveSeconds = 0f;
            else if (waveFits)
                NextWaveSeconds = Mathf.Max(0f, untilWave);
            else
                NextWaveSeconds = !Phase.Closing && (Phase.InLull || Phase.Index < phases.Length - 1)
                    ? Phase.CountdownSeconds
                    : 0f;
            WaveAhead = waveFits || LaterPhaseSendsWaves();
        }

        private bool LaterPhaseSendsWaves()
        {
            if (Phase.Done || Phase.Closing) return false;
            var from = Phase.InLull ? Phase.Index : Phase.Index + 1;
            for (var i = from; i < phases.Length; i++)
                if (phases[i].sendsWaves) return true;
            return false;
        }

        private static int? Draw(SectorPhase phase) =>
            phase.sendsWaves
                ? UnityEngine.Random.Range(phase.fewestMinions, phase.mostMinions + 1)
                : null;

        /// <summary>Reads only the dealt sector's faction, so a prefab asset answers too.</summary>
        public SectorThreat Threat(DealtSector dealt)
        {
            var faction = dealt.Faction;
            var ships = new List<Ship>();
            AddDistinct(ships, faction.Rival.ship);
            AddDistinct(ships, faction.Minion.ship);
            AddDistinct(ships, faction.EliteShip);

            var weapons = new List<WeaponComponent>();
            AddDistinct(weapons, faction.Rival.kit);
            AddDistinct(weapons, faction.Minion.kit);
            foreach (var recipe in faction.waves)
            {
                AddDistinct(weapons, recipe.rival.kit);
                foreach (var entry in recipe.minions) AddDistinct(weapons, entry.kit);
            }
            return new SectorThreat(ships, weapons);
        }

        private static void AddDistinct<T>(List<T> list, T item) where T : UnityEngine.Object
        {
            if (item && !list.Contains(item)) list.Add(item);
        }

        private void DespawnDead()
        {
            var rivalFell = false;
            for (var i = products.Count - 1; i >= 0; i--)
            {
                var ship = products[i];
                var flying = Flying(ship);
                if (flying && !jumped.Contains(ship)) continue;
                if (flying && minionsRegroup && !rivals.Contains(ship)) regrouping++;
                if (!flying && rivals.Contains(ship) && HasFlyingMinions(ship)) rivalFell = true;
                if (ship) ship.JumpRequested -= jumpHandlers[i];
                jumpHandlers.RemoveAt(i);
                leaders.RemoveAt(i);
                places.RemoveAt(i);
                jumped.Remove(ship);
                rivals.Remove(ship);
                if (ship) units.DespawnShip(ship);
                products.RemoveAt(i);
            }

            if (rivalFell) RivalFell?.Invoke(sectorIndex);
        }

        private static bool Flying(Ship ship) => ship && ship.gameObject.activeInHierarchy;

        private bool HasFlyingMinions(Ship rival)
        {
            for (var i = 0; i < products.Count; i++)
                if (ReferenceEquals(leaders[i], rival) && Flying(products[i]) && !jumped.Contains(products[i]))
                    return true;
            return false;
        }

        private void Track(Ship ship, bool canJump)
        {
            Action handler = canJump ? () => jumped.Add(ship) : null;
            ship.JumpRequested += handler;
            jumpHandlers.Add(handler);
            leaders.Add(null);
            places.Add(0);
            products.Add(ship);
        }

        internal static WaveEntry[] Roster(WaveRecipe recipe, int minions, WeaponComponent baselineKit)
        {
            var roster = new WaveEntry[minions];
            for (var i = 0; i < minions; i++)
                roster[i] = i < recipe.minions.Length ? recipe.minions[i] : new WaveEntry(baselineKit, ArrivalRole.FrontScreen);
            return roster;
        }

        internal static ArrivalRole RivalArrival(ArrivalRole role, bool aheadClear) =>
            role == ArrivalRole.AmbushAhead && !aheadClear ? ArrivalRole.Backline : role;

        private Ship TrySend(int minions, bool canJump = true, bool cloakRival = false)
        {
            // Kept until it flies, so a blocked try never skips a recipe.
            dealtRecipe ??= deck.Deal();
            var recipe = recipes[dealtRecipe.Value];
            var roster = Roster(recipe, minions, faction.Faction.Minion.kit);
            var rivalRank = faction.Faction.Rival.Wielding(recipe.rival.kit);
            var center = GamePlane.WorldPointToPlane(hero.transform.position);
            var aheadWanted = recipe.rival.role == ArrivalRole.AmbushAhead;
            var ahead = aheadWanted ? center + hero.Kinematics.Forward * ambushSpawnAhead : default;
            var role = RivalArrival(recipe.rival.role, aheadWanted && ClearPoint.IsClear(field, ahead, clearanceRadius));
            var ambush = role == ArrivalRole.AmbushAhead;
            var roles = new[] { ambush ? ArrivalRole.FrontScreen : role }.Concat(roster.Select(entry => entry.role)).ToArray();
            for (var attempt = 0; attempt < placementAttempts; attempt++)
            {
                var (points, places) = WaveFormation.Place(center, UnityEngine.Random.Range(0f, 2f * Mathf.PI),
                    roles, spawnRadius, groupSpread, backlineDepth, flankSpread);
                if (Array.Exists(points, point => !ClearPoint.IsClear(field, point, clearanceRadius))) continue;
                var spawned = new Ship[roles.Length];
                if (ambush)
                    spawned[0] = Spawn(rivalRank, ahead, center, asRival: true, canJump: canJump);
                foreach (var i in Enumerable.Range(0, roles.Length).OrderBy(i => places[i]))
                {
                    if (i == 0)
                    {
                        if (!ambush) spawned[0] = Spawn(rivalRank, points[0], center, asRival: true, canJump: canJump);
                    }
                    else spawned[i] = Spawn(faction.Faction.Minion.Wielding(roster[i - 1].kit), points[i], center,
                        canJump: canJump);
                }
                if ((ambush || cloakRival) && rivalAmbushes && spawned[0].Keystone)
                    spawned[0].Keystone.ActivateOnArrival(spawned[0].Kinematics);
                var rival = spawned[0];
                foreach (var i in Enumerable.Range(0, roles.Length).OrderBy(i => places[i]))
                {
                    if (i != 0) Follow(spawned[i], rival, places[i]);
                    ((AIFlight)spawned[i].Flight).HuntBySight(hero);
                }
                dealtRecipe = null;
                return rival;
            }
            return null;
        }

        private bool TryReinforce(int minions, Func<Vector2, Ship> leaderFor)
        {
            if (minions == 0) return true;
            var center = GamePlane.WorldPointToPlane(hero.transform.position);
            var slots = ClearSlots(center, minions);
            if (slots == null) return false;

            var leader = leaderFor(slots[(minions - 1) / 2]);
            foreach (var slot in slots)
            {
                var minion = Spawn(faction.Faction.Minion, slot, center);
                Follow(minion, leader, FreePlace(PlacesAround(leader)));
                ((AIFlight)minion.Flight).HuntBySight(hero);
            }
            return true;
        }

        private Vector2[] ClearSlots(Vector2 center, int count)
        {
            for (var attempt = 0; attempt < placementAttempts; attempt++)
            {
                var slots = Slots(center, UnityEngine.Random.Range(0f, 2f * Mathf.PI), count);
                if (!Array.Exists(slots, slot => !ClearPoint.IsClear(field, slot, clearanceRadius)))
                    return slots;
            }
            return null;
        }

        private Ship LeastEscorted(Vector2 arrival)
        {
            Ship least = null;
            var fewest = int.MaxValue;
            var nearest = float.PositiveInfinity;
            foreach (var rival in rivals)
            {
                var followers = PlacesAround(rival).Count;
                var distance = Vector2.Distance(rival.Kinematics.pos, arrival);
                if (followers > fewest || (followers == fewest && distance >= nearest)) continue;
                least = rival;
                fewest = followers;
                nearest = distance;
            }
            return least;
        }

        private List<int> PlacesAround(Ship rival)
        {
            var taken = new List<int>();
            for (var i = 0; i < products.Count; i++)
                if (ReferenceEquals(leaders[i], rival)) taken.Add(places[i]);
            var eliteShip = elite ? elite.Ship : null;
            if (eliteShip && ReferenceEquals(rival, eliteShip))
                elite.AddTakenPlaces(taken);
            return taken;
        }

        private void AddWavePlacesAroundElite(List<int> taken)
        {
            var ship = elite ? elite.Ship : null;
            if (!ship) return;
            for (var i = 0; i < products.Count; i++)
                if (ReferenceEquals(leaders[i], ship) && Flying(products[i]) && !jumped.Contains(products[i]))
                    taken.Add(places[i]);
        }

        private void Follow(Ship minion, Ship rival, int place)
        {
            var index = products.IndexOf(minion);
            leaders[index] = rival;
            places[index] = place;
            ((AIFlight)minion.Flight).FollowLeader(rival, place);
        }

        private Ship Spawn(FactionRank rank, Vector2 planePoint, Vector2 center, bool asRival = false, bool canJump = true,
            LullModStack mods = null)
        {
            var outward = (planePoint - center).normalized;
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-outward));
            var ship = units.SpawnShip(rank.ship, rank.pilot, team, GamePlane.PlanePointToWorld(planePoint),
                facingHero, field, rank.Loadout, mods);
            // Counted before dressing, so a dressing throw cannot leave a live ship outside the caps.
            Track(ship, canJump);
            if (asRival) rivals.Add(ship);
            faction.Faction.Dress(ship, rank, faction.Locale);
            return ship;
        }

        private static Temper TemperOf(Flight pilot)
        {
            var brain = pilot.GetComponent<Pilot>();
            return brain && brain.AuthoredTemper ? brain.AuthoredTemper : null;
        }

        internal Vector2[] Slots(Vector2 center, float bearing, int count) =>
            WaveFormation.Slots(center, bearing, count, spawnRadius, groupSpread);

#if UNITY_EDITOR
        internal void Configure(SectorPhase[] phases, float lullSeconds = 5f, float spawnRadius = 55f,
            SectorFaction faction = null, float openingLullSeconds = 0f, SectorHunt hunt = null,
            EliteEncounter elite = null, float groupSpread = 8f, int rivalCap = 1, int minionCap = 4,
            float eliteGraceSeconds = 30f, EliteProfile eliteProfile = null, float backlineDepth = 10f, float flankSpread = 14f)
        {
            this.hunt = hunt;
            this.elite = elite;
            this.eliteProfile = eliteProfile;
            this.eliteGraceSeconds = eliteGraceSeconds;
            this.faction = faction;
            this.phases = phases;
            this.rivalCap = rivalCap;
            this.minionCap = minionCap;
            this.lullSeconds = lullSeconds;
            this.openingLullSeconds = openingLullSeconds;
            this.spawnRadius = spawnRadius;
            this.groupSpread = groupSpread;
            this.backlineDepth = backlineDepth;
            this.flankSpread = flankSpread;
            BuildSchedule();
        }
#endif
    }

    /// <summary>What a sector can send: its ships and the weapons they can carry, each listed once.</summary>
    public readonly struct SectorThreat
    {
        public IReadOnlyList<Ship> Ships { get; }
        public IReadOnlyList<WeaponComponent> Weapons { get; }

        public SectorThreat(IReadOnlyList<Ship> ships, IReadOnlyList<WeaponComponent> weapons)
        {
            Ships = ships;
            Weapons = weapons;
        }
    }
}
