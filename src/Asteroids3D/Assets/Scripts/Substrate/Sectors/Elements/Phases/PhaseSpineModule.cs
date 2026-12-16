using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI.Scanning;
using Asteroids.Fields.Core;
using Objectives;
using Objectives.Presentation;
using Objectives.States;
using Ships;
using Ships.Registry;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Placement;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Objectives;
using Substrate.Sessions;
using UnityEngine;

namespace Substrate.Sectors.Elements.Phases
{
    /// <summary>
    /// The wave director, hunt and elite supply the sector objective and phase progress.
    /// A repair-relay sector restores two sites, then calls its elite when the hero approaches the fixed jump gate.
    /// A Veil-network sector breaches a two-beat Sleeper Spine to open that gate; the optional Listening Arc
    /// keeps sending cloaked ambushes until its guard falls.
    /// Extraction opens after the phases, repairs or spine breach and any elite fight. A set fixed jump gate
    /// arms where it stands from arrival. Other sectors place the exit near the hero when it opens.
    /// A jump request inside commits extraction. Flying into a lull beacon claims it instead.
    /// Each unclaimed beacon stays through the lull and its grace into the next phase or elite fight.
    /// The arc and its rulings: https://github.com/amindell11/astronomical-home/issues/1051
    /// </summary>
    public class PhaseSpineModule : SectorModule
    {
        public const string StepSurvive = "survive";
        public const string StepElite = "elite";
        public const string StepExtract = "extract";
        public const string StepCompleted = "completed";
        private static readonly InteractionPrompt DockPrompt = new("F", "DOCK");

        [SerializeField] private WaveDirector director;
        [Tooltip("The sector's opening hunt, read for the HUD's countdown until the hunt releases; unset for none.")]
        [SerializeField] private SectorHunt hunt;
        [SerializeField] private ExtractionZone extractionZone;
        [Tooltip("Optional jump gate placed at its prefab pose under the sector on arrival. " +
                 "It arms in place and launches along local +Y. Empty uses the sector's usual extraction zone.")]
        [SerializeField] private FixedJumpGate jumpGate;

        [Tooltip("Use two ordered repair circles with a radius of 25 world units and 10 seconds of accumulated time in range per relay. " +
                 "The lead mod pick starts the opening wave. Clearing it reveals the first relay. Approaching the fixed jump gate after both relays summons the elite there.")]
        [SerializeField] private bool repairRelays;

        [Tooltip("Use the Veil network route: breach a two-beat Sleeper Spine lock to open the fixed jump gate approach while the optional Listening Arc sends periodic cloaked ambushes until its guard rival falls.")]
        [SerializeField] private bool veilNetwork;

        [Header("Zone placement")]
        [Tooltip("Plane distance from the hero the zone appears at when extraction opens.")]
        [SerializeField, Min(0f)] private float zoneDistance = 150f;
        [Tooltip("Asteroid clearance in world units for exit and beacon placement. A fixed jump gate reserves this radius in the field layout.")]
        [SerializeField, Min(0f)] private float zoneClearance = 35f;
        [Tooltip("Random angles tried for a clear point; the last one tried is used when none is clear.")]
        [SerializeField, Min(1)] private int placementAttempts = 8;

        [Header("Lull beacon")]
        [SerializeField] private ExtractionZone beaconZone;
        [Tooltip("Plane distance from the hero a lull beacon appears at.")]
        [SerializeField, Min(0f)] private float beaconDistance = 150f;
        [Tooltip("Seconds into the next sector phase an unclaimed beacon stays before it closes.")]
        [SerializeField, Min(0f)] private float beaconGraceSeconds = 10f;
        [Tooltip("Seconds before an unclaimed beacon closes that its marker starts blinking.")]
        [SerializeField, Min(0f)] private float beaconWarningSeconds = 3f;

        private SpineObjectiveHandle spine;
        private RepairRelayRun relays;
        private VeilNetworkRun veil;
#if UNITY_EDITOR
        private Vector2? veilSpineOverride;
        private Vector2? veilArcOverride;
#endif

        internal bool RepairRelays => repairRelays;

        internal bool VeilNetwork => veilNetwork;

        internal bool ControlsModOffers => repairRelays || veilNetwork;

        internal bool OffersMod(int index, IReadOnlyList<FindStation.Station> stations)
        {
            if (repairRelays)
                return index == 0 ? relays == null || !relays.PickClosed : relays?.Completed == 1;
            if (!veilNetwork) return true;
            if (veil == null) return index == 0;
            if (veil.ArcSilenced || stations == null || stations.Count < 2) return true;

            var arcStation = 0;
            var nearest = float.PositiveInfinity;
            var arc = veil.ListeningArcPlane;
            for (var i = 0; i < stations.Count; i++)
            {
                var distance = (GamePlane.WorldPointToPlane(stations[i].Position) - arc).sqrMagnitude;
                if (distance >= nearest) continue;
                nearest = distance;
                arcStation = i;
            }

            return index != arcStation;
        }

        public void ModPickClosed()
        {
            if (relays != null) relays.PickClosed = true;
            else if (hunt) hunt.PickClosed();
        }

        internal IEnumerable<ExclusionVolume> RelayClearings(Sector sector)
        {
            if (repairRelays)
            {
                for (var i = 0; i < RepairRelayRun.Count; i++)
                    yield return RepairRelayRun.Clearing(sector.StartPoint, i, zoneClearance);
                yield return new ExclusionVolume
                {
                    Center = GamePlane.WorldPointToPlane(GateEliteArrival(sector)),
                    Radius = zoneClearance
                };
                yield break;
            }

            if (!veilNetwork) yield break;
            yield return new ExclusionVolume
            {
                Center = GamePlane.WorldPointToPlane(GateEliteArrival(sector)),
                Radius = zoneClearance
            };
        }

        internal Vector3 GateEliteArrival(Sector sector)
        {
            var gate = sector.transform.TransformPoint(jumpGate.transform.localPosition);
            var outbound = sector.transform.rotation * jumpGate.transform.localRotation * Vector3.up;
            var direction = GamePlane.WorldDirToPlane(outbound).normalized;
            return GamePlane.PlanePointToWorld(GamePlane.WorldPointToPlane(gate) - 30f * direction);
        }
        private Ship hero;
        private IObstacleField field;
        private ExtractionJumpState extraction;
        private FixedJumpGate fixedGate;
        private FindStation[] stationKinds;
        private bool beaconsEnabled;
        private bool beaconOpen;
        // The last beacon's lull, kept after it closes so a claimed lull never reopens.
        private int beaconLull;

        public SectorPhaseMark Phase => director.Phase;

        public IEliteStatus Elite => director.Elite;

        public SectorHunt Hunt => hunt ? hunt : null;

        public IWaveSignal Waves => director;

        internal WaveDirector Director => director;

        internal ExclusionVolume? FixedGateClearing(Sector sector) => jumpGate
            ? new ExclusionVolume
            {
                Center = GamePlane.WorldPointToPlane(sector.transform.TransformPoint(jumpGate.transform.localPosition)),
                Radius = zoneClearance
            }
            : null;

        public bool IsRival(ShipId ship) => director.IsRival(ship);

        /// <summary>True from a lull beacon's claim until the next opens.</summary>
        public bool BeaconClaimed { get; private set; }

        /// <summary>What this sector's director can send as <paramref name="dealt"/>, readable off the sector prefab before it loads.</summary>
        public SectorThreat Threat(DealtSector dealt) => director.Threat(dealt);

        public override IEnumerator Setup(SectorBuildContext ctx)
        {
            if (!director || !extractionZone || !beaconZone)
                throw new InvalidOperationException(
                    $"PhaseSpineModule on '{name}' needs its wave director, extraction zone and beacon zone wired.");

            if (repairRelays && veilNetwork)
                throw new InvalidOperationException(
                    $"PhaseSpineModule on '{name}' cannot run repair relays and the Veil network together.");

            var mods = ctx.Sector.Module<ModStation>();
            if (repairRelays && (!jumpGate || !hunt || !hunt.CanHoldForRelay || !mods || !director.SupportsRelays || ctx.Bus == null))
                throw new InvalidOperationException(
                    $"PhaseSpineModule on '{name}' needs a fixed jump gate, a guided hunt without patrols, mod stations and two wave rows with an elite for repair relays.");
            if (veilNetwork && (!jumpGate || !director.SupportsVeilNetwork || ctx.Bus == null))
            {
                var missing = !jumpGate ? "a fixed jump gate"
                    : !director.SupportsVeilNetwork ? "a wave director that supports the Veil network"
                    : "a sector event bus";
                throw new InvalidOperationException(
                    $"PhaseSpineModule on '{name}' Veil network is missing {missing}.");
            }

            hero = ctx.Hero;
            field = ctx.Field;
            stationKinds = ctx.Sector.Modules.OfType<FindStation>().ToArray();
            extractionZone.gameObject.SetActive(false);
            beaconZone.BindPlayer(hero ? hero.Body : null);
            beaconZone.gameObject.SetActive(false);
            beaconsEnabled = !repairRelays && !veilNetwork && ctx.PresentationEnabled && hero;
            beaconLull = -1;
            beaconOpen = false;
            BeaconClaimed = false;
            var zone = extractionZone;
            if (jumpGate)
            {
                fixedGate = jumpGate.Place(ctx.Sector.transform);
                zone = fixedGate;
            }
            zone.BindPlayer(hero ? hero.Body : null);
            zone.Disarm();
            if (fixedGate) fixedGate.gameObject.SetActive(true);
            extraction = new ExtractionJumpState(zone, hero,
                () => RequestSectorEnd(SectorResult.Extracted(zone.DepartureHeading)), () => OpenExtraction(zone));

            var steps = new Dictionary<string, string>
            {
                { StepSurvive, StepExtract },
                { StepExtract, StepCompleted }
            };
            InteractionPrompt? Prompt() => mods && mods.AwaitingDockConfirm ? DockPrompt : null;
            Vector2? ReadHero() => hero && hero.gameObject.activeInHierarchy
                ? GamePlane.WorldPointToPlane(hero.Body.position)
                : (Vector2?)null;
            if (repairRelays)
                relays = new RepairRelayRun(ctx.Bus, ctx.Sector.StartPoint,
                    GamePlane.WorldPointToPlane(fixedGate.transform.position), ReadHero, Prompt,
                    ctx.PresentationEnabled ? null : () => mods.Claims > 0);
            if (veilNetwork)
            {
                Vector2? spineOverride = null;
                Vector2? arcOverride = null;
#if UNITY_EDITOR
                spineOverride = veilSpineOverride;
                arcOverride = veilArcOverride;
#endif
                var spineSite = ResolveVeilOrgan(ctx.Sector, VeilNetworkRun.SpineOrganName, spineOverride);
                var listeningArcSite = ResolveVeilOrgan(ctx.Sector, VeilNetworkRun.ListeningArcOrganName, arcOverride);
                veil = new VeilNetworkRun(ctx.Bus, spineSite, listeningArcSite,
                    GamePlane.WorldPointToPlane(fixedGate.transform.position), ReadHero);
            }
            var builders = new Dictionary<string, Func<ObjectiveState>>
            {
                [StepSurvive] = () => (ObjectiveState)relays ?? (ObjectiveState)veil ?? new SurviveState(director, Prompt),
                [StepExtract] = () => extraction,
                [StepCompleted] = () => new CompletedState()
            };
            var elite = director.Elite;
            if (elite != null)
            {
                steps[StepSurvive] = StepElite;
                steps[StepElite] = StepExtract;
                builders[StepElite] = () => new EliteState(elite);
            }
            var mission = new MissionDefinition(StepSurvive, steps);
            spine = ctx.Objectives.SetSpineObjective(mission, builders, phaseProgress: ReadPhaseProgress);
            yield break;
        }

        public override IEnumerator Teardown(SectorBuildContext ctx)
        {
            ReleaseExtraction();
            if (extractionZone) extractionZone.Disarm();
            if (fixedGate)
            {
                fixedGate.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(fixedGate.gameObject);
                else DestroyImmediate(fixedGate.gameObject);
                fixedGate = null;
            }
            beaconsEnabled = false;
            if (beaconOpen) CloseBeacon();
            spine?.Close();
            spine = null;
            relays = null;
            veil = null;
            hero = null;
            field = null;
            stationKinds = null;
            yield break;
        }

        private void ReleaseExtraction()
        {
            extraction?.Dispose();
            extraction = null;
        }

        private void OnDestroy() => ReleaseExtraction();

        private void Update() => Tick();

        internal void Tick()
        {
            if (!beaconsEnabled || !hero) return;
            var mark = director.Phase;
            var lull = LullAhead(mark);
            if (lull >= 0 && lull != beaconLull)
            {
                if (beaconOpen) CloseBeacon();
                OpenBeacon(lull);
            }
            else if (beaconOpen && beaconZone.IsPlayerInZone) ClaimBeacon();
            else if (beaconOpen && BeaconExpired(mark)) CloseBeacon();
        }

        // The lull in progress, past the opening one. The closing lull is numbered PhaseCount,
        // apart from the lull before the last phase.
        private int LullAhead(SectorPhaseMark mark)
        {
            if (!mark.InLull || mark.InOpeningLull) return -1;
            return mark.Closing ? director.PhaseCount : mark.Index;
        }

        private bool InBeaconGrace(SectorPhaseMark mark) =>
            !mark.InLull && (mark.Done ? beaconLull == director.PhaseCount : mark.Index == beaconLull);

        private bool BeaconExpired(SectorPhaseMark mark) =>
            InBeaconGrace(mark)
                ? mark.ElapsedSeconds >= beaconGraceSeconds
                : !mark.InLull && (mark.Done || mark.Index > beaconLull);

        private void OpenBeacon(int lull)
        {
            beaconZone.transform.position = ClearPointAround(GamePlane.WorldPointToPlane(hero.transform.position), beaconDistance);
            beaconZone.gameObject.SetActive(true);
            beaconZone.Arm();
            spine.Target = beaconZone.transform;
            beaconOpen = true;
            beaconLull = lull;
            BeaconClaimed = false;
        }

        private void ClaimBeacon()
        {
            BeaconClaimed = true;
            CloseBeacon();
        }

        private void CloseBeacon()
        {
            beaconOpen = false;
            beaconZone.Disarm();
            beaconZone.gameObject.SetActive(false);
            // Extraction may already hold the marker; the beacon clears only its own.
            if (spine.Target == beaconZone.transform) spine.Target = null;
        }

        private float? BeaconGraceLeft(SectorPhaseMark mark) =>
            beaconOpen && InBeaconGrace(mark)
                ? Mathf.Max(0f, beaconGraceSeconds - mark.ElapsedSeconds)
                : null;

        private SectorPhaseProgress ReadPhaseProgress()
        {
            if (veil != null) return ReadVeilProgress();
            if (relays != null && relays.OpeningCleared) return ReadRelayProgress();
            var mark = director.Phase;
            if (hunt && (mark.InOpeningLull || relays != null))
            {
                if (!hunt.Alarmed)
                {
                    var reading = hunt.WaitsForPick && hunt.SpottedFill <= 0f
                        ? HuntReading.Held
                        : hunt.SpottedFill > 0f ? HuntReading.Spotted : HuntReading.Searching;
                    return new SectorPhaseProgress(-1, director.PhaseCount, hunt.SearchSecondsLeft, false,
                        reading, hunt.SpottedFill, elite: director.Elite != null);
                }
                if (!hunt.Released)
                    return new SectorPhaseProgress(-1, director.PhaseCount, hunt.GraceSecondsLeft, false,
                        HuntReading.Coming, elite: director.Elite != null);
            }

            var graceLeft = BeaconGraceLeft(mark);
            var beaconFill = graceLeft.HasValue && beaconGraceSeconds > 0f ? graceLeft.Value / beaconGraceSeconds : 1f;
            var beaconExpiring = graceLeft <= beaconWarningSeconds;
            ReadCaption(mark, out var caption, out var captionSeconds);
            var index = mark.InLull && !mark.Closing ? mark.Index - 1 : mark.Index;
            return new SectorPhaseProgress(index,
                director.PhaseCount, captionSeconds, mark.Done,
                beaconFill: beaconFill, beaconExpiring: beaconExpiring,
                caption: caption, elite: director.Elite != null);
        }

        private SectorPhaseProgress ReadVeilProgress()
        {
            if (!veil.SpineBreached)
            {
                var subtitle = veil.ArcSilenced
                    ? "NETWORK BLINDED"
                    : "LISTENING ARC TRACKING · DISABLE TO STOP AMBUSHES";
                Vector3? secondary = veil.ArcSilenced ? null : veil.ListeningArcCenter;
                return new SectorPhaseProgress(veil.SpineBeatsCleared, VeilNetworkRun.SpineBeats, 0f, false,
                    elite: true, cue: new ObjectiveCue(ObjectiveCueKind.Site,
                        $"BREACH THE SLEEPER SPINE · {veil.SpineBeatsCleared}/{VeilNetworkRun.SpineBeats}",
                        subtitle, target: veil.SpineCenter, secondaryTarget: secondary,
                        ringRadius: VeilNetworkRun.SpineRadius, ringActive: veil.SpineEngaged));
            }

            if (!veil.GateReached)
            {
                var subtitle = veil.ArcSilenced ? null : "LISTENING ARC TRACKING · DISABLE TO STOP AMBUSHES";
                return new SectorPhaseProgress(VeilNetworkRun.SpineBeats - 1, VeilNetworkRun.SpineBeats, 0f, false,
                    elite: true, cue: new ObjectiveCue(ObjectiveCueKind.JumpGate, "GET TO THE JUMP GATE", subtitle,
                        target: fixedGate.transform.position));
            }

            if (director.Elite.IsBeaten)
                return new SectorPhaseProgress(VeilNetworkRun.SpineBeats - 1, VeilNetworkRun.SpineBeats, 0f, true,
                    caption: PhaseCaption.Extraction, elite: true);

            var threat = veil.ArcSilenced ? null : "LISTENING ARC TRACKING";
            return new SectorPhaseProgress(VeilNetworkRun.SpineBeats - 1, VeilNetworkRun.SpineBeats, 0f, false,
                elite: true, cue: new ObjectiveCue(ObjectiveCueKind.Threat, "DEFEAT THE VEIL ELITE", threat,
                    target: fixedGate.transform.position));
        }

        private Vector2 ResolveVeilOrgan(Sector sector, string organName, Vector2? overrideOffset)
        {
            if (overrideOffset.HasValue)
                return GamePlane.WorldPointToPlane(sector.transform.TransformPoint(
                    GamePlane.PlanePointToWorld(sector.StartPoint + overrideOffset.Value)));

            var fieldRoot = sector.transform.Find("Veil Sector Field");
            var organ = fieldRoot ? fieldRoot.Find(organName) : null;
            if (!organ)
                throw new InvalidOperationException(
                    $"PhaseSpineModule on '{name}' Veil network is missing '{organName}' under 'Veil Sector Field'.");
            return GamePlane.WorldPointToPlane(organ.position);
        }

        private SectorPhaseProgress ReadRelayProgress()
        {
            if (!relays.RelaysRestored)
            {
                var subtitle = relays.Inside
                    ? $"ELLIS REPAIRING RELAY · {Mathf.FloorToInt(relays.Fill * 100f)}%"
                    : relays.Fill > 0f ? "REPAIR PAUSED · RETURN TO RELAY" : "ENTER RELAY RANGE";
                return new SectorPhaseProgress(relays.Completed, RepairRelayRun.Count, 0f, false,
                    elite: true, cue: new ObjectiveCue(ObjectiveCueKind.Site,
                        $"RESTORE POWER TO THE JUMP GATE · {relays.Completed}/2", subtitle,
                        target: relays.Center, fill: relays.Fill, ringRadius: RepairRelayRun.Radius,
                        ringActive: relays.Inside));
            }
            if (!relays.GateReached)
                return new SectorPhaseProgress(RepairRelayRun.Count - 1, RepairRelayRun.Count, 0f, false,
                    elite: true, cue: new ObjectiveCue(ObjectiveCueKind.JumpGate, "GET TO THE JUMP GATE",
                        target: fixedGate.transform.position));
            if (director.Elite.IsBeaten)
                return new SectorPhaseProgress(RepairRelayRun.Count - 1, RepairRelayRun.Count, 0f, true,
                    caption: PhaseCaption.Extraction, elite: true);
            return new SectorPhaseProgress(RepairRelayRun.Count - 1, RepairRelayRun.Count, 0f, false,
                elite: true, cue: new ObjectiveCue(ObjectiveCueKind.Threat, "DEFEAT THE SHOAL ELITE",
                    target: fixedGate.transform.position));
        }

        private void ReadCaption(SectorPhaseMark mark, out PhaseCaption caption, out float seconds)
        {
            seconds = mark.CountdownSeconds;
            if (director.HoldsForClear)
            {
                caption = PhaseCaption.ClearHostiles;
                seconds = 0f;
            }
            else if (mark.InLull && mark.Closing) caption = PhaseCaption.EliteIn;
            else if (mark.InOpeningLull) caption = PhaseCaption.NextWave;
            else if (mark.InLull) caption = PhaseCaption.Lull;
            else if (director.WaveAhead)
            {
                caption = PhaseCaption.NextWave;
                seconds = director.NextWaveSeconds;
            }
            else
            {
                caption = director.Elite != null ? PhaseCaption.EliteIn : PhaseCaption.Extraction;
                if (!float.IsFinite(seconds)) seconds = 0f;
            }
        }

        private void OpenExtraction(ExtractionZone zone)
        {
            if (zone == extractionZone && hero)
                zone.transform.position = ClearPoint.Around(GamePlane.WorldPointToPlane(hero.transform.position),
                    zoneDistance, zoneDistance, zoneClearance, field, placementAttempts, StationReservations());
            zone.gameObject.SetActive(true);
            zone.Arm();
            spine.Target = zone.transform;
        }

        private ExclusionVolume[] StationReservations() =>
            stationKinds.SelectMany(kind => kind.Stations.Select(station => new ExclusionVolume
            {
                Center = GamePlane.WorldPointToPlane(station.Position),
                Radius = kind.ClearRadius + zoneClearance
            })).ToArray();

        private Vector3 ClearPointAround(Vector2 center, float distance)
        {
            var position = Vector3.zero;
            for (var attempt = 0; attempt < placementAttempts; attempt++)
            {
                var angle = UnityEngine.Random.Range(0f, 2f * Mathf.PI);
                var outward = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                var planePoint = center + outward * distance;
                position = GamePlane.PlanePointToWorld(planePoint);
                if (ClearPoint.IsClear(field, planePoint, zoneClearance)) break;
            }
            return position;
        }

        private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        private sealed class EliteState : ObjectiveState
        {
            private readonly IEliteStatus elite;

            public EliteState(IEliteStatus elite) => this.elite = elite;

            public override ObjectiveType StateType => ObjectiveType.ClearHostiles;

            public override void Tick(float deltaTime) { }

            public override bool IsComplete => elite.IsBeaten;
        }

        private sealed class SurviveState : ObjectiveState
        {
            private readonly WaveDirector director;
            private string line;
            private int shownIndex = -1;
            private int shownSeconds = -1;
            private bool shownLull;
            private bool shownClosing;

            private readonly Func<InteractionPrompt?> prompt;

            public SurviveState(WaveDirector director, Func<InteractionPrompt?> prompt = null)
            {
                this.director = director;
                this.prompt = prompt;
            }

            public override InteractionPrompt? Prompt => prompt?.Invoke();

            public override ObjectiveType StateType => ObjectiveType.Survive;

            public override void Tick(float deltaTime) { }

            public override bool IsComplete => director.Phase.Done;

            // Rebuilt only when the phase or the shown second changes; the HUD polls it every frame.
            public override string StatusLine
            {
                get
                {
                    if (director.HoldsForClear) return "CLEAR HOSTILES";
                    var mark = director.Phase;
                    var seconds = Mathf.CeilToInt(mark.SecondsLeft);
                    if (mark.Index == shownIndex && mark.InLull == shownLull && mark.Closing == shownClosing
                        && seconds == shownSeconds)
                        return line;

                    shownIndex = mark.Index;
                    shownLull = mark.InLull;
                    shownClosing = mark.Closing;
                    shownSeconds = seconds;
                    if (mark.Closing)
                        line = $"ELITE IN {Clock(seconds)}";
                    else
                    {
                        var phase = $"PHASE {mark.Index + 1}/{director.PhaseCount}";
                        line = mark.InLull ? $"{phase} IN {Clock(seconds)}" : $"{phase}    {Clock(seconds)}";
                    }
                    return line;
                }
            }
        }

#if UNITY_EDITOR
        internal void Bind(WaveDirector director, ExtractionZone zone, ExtractionZone beacon,
            float? graceSeconds = null, SectorHunt hunt = null,
            float? warningSeconds = null, FixedJumpGate jumpGate = null)
        {
            this.director = director;
            this.jumpGate = jumpGate;
            this.hunt = hunt;
            extractionZone = zone;
            beaconZone = beacon;
            if (graceSeconds.HasValue) beaconGraceSeconds = graceSeconds.Value;
            if (warningSeconds.HasValue) beaconWarningSeconds = warningSeconds.Value;
        }

        internal void BindVeilNetwork(Vector2 spineOffset, Vector2 listeningArcOffset)
        {
            veilNetwork = true;
            veilSpineOverride = spineOffset;
            veilArcOverride = listeningArcOffset;
        }
#endif
    }
}
