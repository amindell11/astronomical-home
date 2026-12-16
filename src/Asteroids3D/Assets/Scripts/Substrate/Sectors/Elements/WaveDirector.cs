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
using Ships;
using Ships.Command;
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
    /// Sends a rival leading minions on each sector phase's wave-every beat while live rivals sit under the
    /// sector's rival cap. With the rival cap full, the beat's minions reinforce the live rival with the fewest
    /// followers instead, nearest first on a tie, at its free places, so minions never arrive without a
    /// rival. Minions are trimmed to the minion cap, which counts the hunt's live patrols. Each wave deals the
    /// faction's next wave recipe from a shuffled deck without back-to-back repeats; the recipe's minion entries
    /// are trimmed to the drawn count and filled with baseline minions. The rival takes its recipe's arrival
    /// role (an ambush with no clear point ahead falls back to the backline), with the other ships placed by
    /// theirs. Minions follow the rival at their places.
    /// Every wave ship hunts the hero by sight. A beat with no room is dropped. A phase opens with one.
    /// Clearing all live enemies between waves bounds the wait to the next wave. Once a phase's last wave is
    /// out, its lull waits for the clear and then runs flat.
    /// A rival that dies with its minions still flying raises RivalFell. When the faction's minion temper
    /// regroups, each minion that jumps out is held and arrives with the next rival's wave, on top of its
    /// drawn minions and still under the minion cap; a reinforcement never brings one, and the held count
    /// ends with the sector.
    /// Nothing arrives in a lull. With an elite, a closing lull follows the last phase; without one, the
    /// done table keeps the last phase's waves. It begins its elite, summons it on the tick the table is
    /// done, and ends it at teardown. Nothing arrives for the elite's grace; after it, while the elite
    /// lives, each beat of the last phase reinforces the elite instead of a rival,
    /// taking places the elite's live escalation escorts are not already holding.
    /// A Veil network sector ignores that table. Each Sleeper Spine beat and the Listening Arc send their
    /// guard at once, roaming arc ambushes run until that guard falls, and the elite arrives at the jump
    /// gate once the spine is breached and the hero closes on it.
    /// The opening lull is held for the hunt. Ships arrive facing the hero,
    /// each on its recipe's kit (or baseline kit), rank pilot and faction skin. Dead products and products that ask to
    /// jump despawn on the tick, which idles while the hero is inactive. Nothing spawns in Build, since
    /// the asteroid field lays out at its Start. The base class's "produce exactly once" is about the
    /// activation token, not lifetime.
    /// </summary>
    public class WaveDirector : SectorSpawner, IDealtSectorReader, IWaveSignal
    {
        [Tooltip("The sector's faction. Each wave is its rival leading minions, on the dealt recipe's kits (else the rank's kit) and the rank's pilot.")]
        [SerializeField] private SectorFaction faction;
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
        private SectorEventBus relayBus;
        private PhaseSpineModule relaySpine;
        private Sector relaySector;
        private int engagedRelay;
        private bool relayOpeningSent;
        private SectorEventBus veilBus;
        private PhaseSpineModule veilSpine;
        private Sector veilSector;
        private bool veilStarted;
        private float nextArcAmbushAt;
        private bool arcGuardSent;
        private Ship arcGuardRival;
        private int spineBeatSent;
        private Ship spineGuardRival;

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

        internal bool SupportsVeilNetwork => elite && phases.Length > 0 && phases[0].sendsWaves;

        internal Ship ArcGuardRival => arcGuardRival;

        internal Ship SpineGuardRival => spineGuardRival;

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
            veilBus = null;
            veilSpine = null;
            veilSector = null;
            arcGuardRival = null;
            spineGuardRival = null;
            veilStarted = false;
            arcGuardSent = false;
            spineBeatSent = 0;

            if (!ctx.Hero)
            {
                Debug.LogError($"WaveDirector on '{name}' has no hero — director is inert.", this);
                yield break;
            }

            BuildSchedule();

            units = ctx.Units;
            field = ctx.Field;
            hero = ctx.Hero;
            started = false;
            Phase = schedule.At(0f);
            var spine = ctx.Sector ? ctx.Sector.Module<PhaseSpineModule>() : null;
            if (spine && spine.RepairRelays)
            {
                relayBus = ctx.Bus;
                relaySpine = spine;
                relaySector = ctx.Sector;
                engagedRelay = -1;
                relayOpeningSent = false;
                pending = null;
                HoldsForClear = false;
                WaveAhead = false;
                NextWaveSeconds = 0f;
            }
            if (spine && spine.VeilNetwork)
            {
                veilBus = ctx.Bus;
                veilSpine = spine;
                veilSector = ctx.Sector;
                pending = null;
                HoldsForClear = false;
                WaveAhead = false;
                NextWaveSeconds = 0f;
            }
        }

        protected override IEnumerator OnTeardown(SectorBuildContext ctx)
        {
            relayBus = null;
            relaySpine = null;
            relaySector = null;
            veilBus = null;
            veilSpine = null;
            veilSector = null;
            arcGuardRival = null;
            spineGuardRival = null;
            veilStarted = false;
            arcGuardSent = false;
            spineBeatSent = 0;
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
            if (relayBus != null)
            {
                if (!relayBus.Frozen) TickRelays(now);
                return;
            }

            if (veilBus != null)
            {
                if (!veilBus.Frozen) TickVeil(now);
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
            if (!relayBus.Get(RepairRelayRun.OpeningWaveCleared))
            {
                TickRelayOpening(now);
                return;
            }
            if (relayBus.Get(RepairRelayRun.BothRestored))
            {
                if (!relayBus.Get(RepairRelayRun.GateApproached)) return;
                if (!elite.Summoned)
                {
                    Phase = new SectorPhaseMark(phases.Length - 1, false, false, true, 0f, 0f, 0f);
                    pending = null;
                    nextWaveAt = now;
                    SummonElite(now, relaySpine.GateEliteArrival(relaySector));
                }
                SendDueWave(now);
                return;
            }

            var active = relayBus.Get(RepairRelayRun.Active[1]) ? 1
                : relayBus.Get(RepairRelayRun.Active[0]) ? 0 : -1;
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

        private void TickRelayOpening(float now)
        {
            if (relayOpeningSent)
            {
                if (Alive == 0)
                {
                    HoldsForClear = false;
                    relayBus.Latch(RepairRelayRun.OpeningWaveCleared);
                }
                return;
            }

            if (!relaySpine.Hunt.Released) return;
            Phase = new SectorPhaseMark(0, false, false, false, 0f, 0f, 0f);
            pending ??= Draw(phases[0]);
            if (!Send(pending.Value)) return;

            Arrived(now);
            relayOpeningSent = true;
            HoldsForClear = true;
        }

        private void TickVeil(float now)
        {
            if (!veilStarted)
            {
                veilStarted = true;
                nextArcAmbushAt = now + VeilNetworkRun.FirstAmbushDelay;
            }

            DespawnDead();
            if (arcGuardSent && !veilBus.Get(VeilNetworkRun.ListeningArcSilenced)
                && (!arcGuardRival || !rivals.Contains(arcGuardRival)))
            {
                arcGuardRival = null;
                veilBus.Latch(VeilNetworkRun.ListeningArcSilenced);
            }

            if (spineBeatSent == 1 && !veilBus.Get(VeilNetworkRun.SpineBeatOneCleared)
                && (!spineGuardRival || !rivals.Contains(spineGuardRival)))
            {
                spineGuardRival = null;
                veilBus.Latch(VeilNetworkRun.SpineBeatOneCleared);
            }

            if (spineBeatSent == 2 && !veilBus.Get(VeilNetworkRun.SpineBeatTwoCleared)
                && (!spineGuardRival || !rivals.Contains(spineGuardRival)))
            {
                spineGuardRival = null;
                veilBus.Latch(VeilNetworkRun.SpineBeatTwoCleared);
            }

            // Organ guards skip the rival cap so a live ambush cannot stall them.
            if (veilBus.Get(VeilNetworkRun.ListeningArcEntered) && !arcGuardSent
                && !veilBus.Get(VeilNetworkRun.ListeningArcSilenced))
            {
                var guard = TrySendVeilCell(0);
                if (guard)
                {
                    arcGuardRival = guard;
                    arcGuardSent = true;
                    nextArcAmbushAt = Mathf.Max(nextArcAmbushAt, now + VeilNetworkRun.AmbushInterval);
                }
            }

            if (veilBus.Get(VeilNetworkRun.SpineBeatOneEntered) && spineBeatSent == 0)
            {
                var guard = TrySendVeilCell(0);
                if (guard)
                {
                    spineGuardRival = guard;
                    spineBeatSent = 1;
                }
            }
            else if (veilBus.Get(VeilNetworkRun.SpineBeatOneCleared) && spineBeatSent == 1)
            {
                var guard = TrySendVeilCell(Mathf.Min(1, phases.Length - 1));
                if (guard)
                {
                    spineGuardRival = guard;
                    spineBeatSent = 2;
                }
            }

            if (veilBus.Get(VeilNetworkRun.SpineBeatTwoCleared) && veilBus.Get(VeilNetworkRun.GateApproached))
            {
                if (!elite.Summoned)
                {
                    Phase = new SectorPhaseMark(phases.Length - 1, false, false, true, 0f, 0f, 0f);
                    pending = null;
                    SummonElite(now, veilSpine.GateEliteArrival(veilSector));
                    if (!veilBus.Get(VeilNetworkRun.ListeningArcSilenced))
                        nextArcAmbushAt = Mathf.Min(nextArcAmbushAt, now + VeilNetworkRun.EliteArcGraceSeconds);
                }

                if (elite.IsBeaten) return;
            }

            if (veilBus.Get(VeilNetworkRun.ListeningArcSilenced)) return;
            if (now < nextArcAmbushAt) return;

            var phaseIndex = elite.Summoned ? phases.Length - 1 : Mathf.Min(spineBeatSent, phases.Length - 1);
            var drawn = Draw(phases[phaseIndex]) ?? 0;
            if (elite.Summoned)
            {
                if (rivals.Count == 0)
                {
                    if (TrySendVeilCell(phaseIndex))
                        nextArcAmbushAt = now + VeilNetworkRun.AmbushInterval;
                }
                else if (TryReinforce(MinionRoom(drawn, AliveMinions), _ => elite.Ship))
                    nextArcAmbushAt = now + VeilNetworkRun.AmbushInterval;
            }
            else if (RivalRoom(rivals.Count))
            {
                if (TrySendVeilCell(phaseIndex))
                    nextArcAmbushAt = now + VeilNetworkRun.AmbushInterval;
            }
            else if (TryReinforce(MinionRoom(drawn, AliveMinions), LeastEscorted))
                nextArcAmbushAt = now + VeilNetworkRun.AmbushInterval;

            Ship TrySendVeilCell(int index)
            {
                var count = Draw(phases[index]) ?? 0;
                var sent = MinionRoom(count + regrouping, AliveMinions);
                var rival = TrySend(sent);
                if (!rival) return null;
                regrouping = Rejoined(regrouping, sent);
                WaveSent?.Invoke(sectorIndex, rival);
                return rival;
            }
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

        private void Track(Ship ship)
        {
            Action handler = () => jumped.Add(ship);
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

        private Ship TrySend(int minions)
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
                {
                    spawned[0] = Spawn(rivalRank, ahead, center, asRival: true);
                    if (rivalAmbushes && spawned[0].Keystone)
                        spawned[0].Keystone.ActivateOnArrival(spawned[0].Kinematics);
                }
                foreach (var i in Enumerable.Range(0, roles.Length).OrderBy(i => places[i]))
                {
                    if (i == 0)
                    {
                        if (!ambush) spawned[0] = Spawn(rivalRank, points[0], center, asRival: true);
                    }
                    else spawned[i] = Spawn(faction.Faction.Minion.Wielding(roster[i - 1].kit), points[i], center);
                }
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

        private Ship Spawn(FactionRank rank, Vector2 planePoint, Vector2 center, bool asRival = false)
        {
            var outward = (planePoint - center).normalized;
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-outward));
            var ship = units.SpawnShip(rank.ship, rank.pilot, team, GamePlane.PlanePointToWorld(planePoint),
                facingHero, field, rank.Loadout);
            // Counted before dressing, so a dressing throw cannot leave a live ship outside the caps.
            Track(ship);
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
