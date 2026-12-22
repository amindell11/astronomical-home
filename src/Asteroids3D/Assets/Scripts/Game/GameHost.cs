using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.ExceptionServices;
using Balance;
using Cameras;
using Combat.Weapons;
using Combat.Weapons.Mods;
using Damage;
using Game.Audio;
using Game.CloseUps;
using Game.Companion;
using Game.Dev;
using Game.Display;
using Game.Moments;
using Game.Moments.Encounters;
using Game.Moments.Finds;
using Game.Player;
using Game.Player.Recorders;
using Game.Runs;
using Game.Travel;
using Game.Tutorial;
using Loot;
using Substrate;
using Substrate.Presentation;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Factions;
using Substrate.Sessions;
using Ships;
using Ships.Command;
using Ships.Mods;
using Ships.Keystones.Kits;
using Ships.Loadout;
using Ships.Weapons;
using UI;
using UI.Audio;
using UI.Comms;
using UI.Hangar.Hardware;
using UI.Projection;
using UI.Recap;
using UI.Screens;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using Ships.Registry;
using Substrate.Services.Units;
using Substrate.Services.Objectives;
using Substrate.Services.Locales;
using Utils.Coroutines;

namespace Game
{
    /// <summary>
    /// Runs the interactive game over one session: an optional title, then hangar, sectors (pausable in flight), extraction recaps, then final results.
    /// Owns the player rig, viewport, UI, music, companion, run records, each run's moment stream and clock;
    /// the session composes, loads and unloads.
    /// Hull carries between sectors. Death frames the explosion while surviving ships keep moving.
    /// Each sector's first wave slows time for a close-up on its rival.
    /// Presentation is read once alongside the session's snapshot.
    /// Shutdown finishes the current setup operation, releases input waits, then tears down the owned world.
    /// A fault in the run's coroutine stack is logged, and Shutdown rethrows it instead of tearing down.
    /// An optional jump profile makes every gate a protected jump held in hyperspace under its recap: extraction mid-run, victory and feedback at the end.
    /// The hangar, recap and restart stand in for Home Base and player progress.
    /// https://github.com/amindell11/astronomical-home/issues/295#issuecomment-5787867584
    /// </summary>
    [RequireComponent(typeof(UnitService))]
    [RequireComponent(typeof(ObjectiveService))]
    public class GameHost : MonoBehaviour
    {
        // Pinned: renaming the key replays the introduction for every save.
        private const string RepairIntroKey = "companion.repair-intro.v1";

        // Values are pinned: scenes serialize the numbers, so renumbering rewrites authored data.
        /// <summary>Session policy for what happens when the persistent player ship dies.</summary>
        public enum PlayerDeathBehavior { None = 0, RestartSector = 2 }

        [Header("Session")]
        [SerializeField] internal SessionProfile sessionProfile = new SessionProfile();

        [Tooltip("Prefab of the player and its HUD. The host builds its own copy once after session " +
                 "compose; it persists across sector restarts. Null → no player (spectator).")]
        [SerializeField] internal PlayerRig playerRig;

        [Header("View")]
        [Tooltip("Observer camera spawned once at session start and framed on the fleet; the player " +
                 "rig and the sector's modules are handed this instance.")]
        [SerializeField] internal ObserverCam observerCamPrefab;

        [Header("Splash")]
        [Tooltip("Full-screen splash shown over the non-interactive steps (boot, session compose, " +
                 "sector load/unload). Optional; skipped when presentation is off (headless/RL).")]
        [SerializeField] private LoadingSplash splashPrefab;

        [Header("Title")]
        [Tooltip("Opens the session on the title screen, over the hangar sky, before the first hangar. On in the " +
                 "shipped prefab; the preview host turns it off, and hosts built in code leave it off. Skipped when " +
                 "presentation is off.")]
        [SerializeField] internal bool openOnTitle;

        [Tooltip("The title screen's name face.")]
        [SerializeField] internal Font titleFont;

        [Tooltip("The face of the title, pause and settings screens' buttons and labels.")]
        [SerializeField] internal Font titleLabelFont;

        [Header("Music")]
        [Tooltip("The run's music, built once for the session and told each run step's state. Optional; " +
                 "skipped when presentation is off (headless/RL).")]
        [SerializeField] internal GameMusic musicPrefab;

        [Header("Hangar")]
        [Tooltip("Between-run hangar: the console, its displays and the ship hologram. " +
                 "Null → no interactive hangar (the standing loadout is applied silently).")]
        [SerializeField] internal HangarConsole hangarConsolePrefab;

        [Tooltip("Camera that shows the sky behind the hangar in place of the observer camera, drifting " +
                 "so its layers parallax. Null → the hangar shows the observer camera's view. Skipped " +
                 "when presentation is off.")]
        [SerializeField] internal DriftCam hangarCameraPrefab;

        [Tooltip("Modules the hangar offers per slot; its weapons are also the armory's weapon pick pool. " +
                 "Null → no hangar choices (the player flies its prefab-authored modules) and no weapon pick.")]
        [SerializeField] internal ItemSubset hangarOffer;

        [Header("Recap")]
        [Tooltip("Timings of the recap sequence: HUD fade, banner, gap, breakdown. The preview host tunes " +
                 "this same asset. Required whenever presentation is on.")]
        [SerializeField] internal RecapFeelProfile recapFeel;

        [Header("Sector travel")]
        [SerializeField] internal SectorJumpProfile jumpFeel;
        [SerializeField] internal SectorJumpFeature jumpFeature;

        [Header("Bulwark ram")]
        [Tooltip("Timing for the player's ram on visible contact. Set the pause in real seconds on this profile.")]
        [SerializeField] internal RamImpactFeel ramImpactFeel;

        [Header("Death Policy")]
        [Tooltip("What happens when the player ship dies. RestartSector ends the run (run record, death " +
                 "recap) and starts a new one from the hangar; None does nothing.")]
        [SerializeField] private PlayerDeathBehavior deathBehavior = PlayerDeathBehavior.RestartSector;

        [Header("Kill Refill")]
        [Tooltip("Hull points restored to the player on each counted kill that is neither a rival nor the elite: minions, hunt patrols and elite escorts.")]
        [SerializeField, Min(0f)] private float minionKillHeal = 10f;
        [Tooltip("Hull points restored to the player on each counted kill of a wave's rival or the sector's elite.")]
        [SerializeField, Min(0f)] private float rivalKillHeal = 40f;

        [Header("Lull pick")]
        [Tooltip("Lull mods offered when the player claims a mod station, three at a time with time stopped. " +
                 "Null → no lull picks.")]
        [SerializeField] internal LullModPool lullMods;

        [Header("Companion")]
        [Tooltip("The companion's lines, one line slot per moment. Null → the companion stays silent. The " +
                 "preview host tunes this same asset.")]
        [SerializeField] internal CompanionLineSheet companionLines;

        [Tooltip("The nag budget and line timings. Required when lines are assigned and presentation is on.")]
        [SerializeField] internal CompanionFeelProfile companionFeel;

        [Header("Rival close-up")]
        [Tooltip("How each sector's first wave shows its rival: time slows while the camera pans and zooms onto " +
                 "it. Presentation only.")]
        [SerializeField] internal CloseUpFeel closeUpFeel = new CloseUpFeel();

        [Header("Guided first sector")]
        [Tooltip("Teach sector 1 while the player's Tutorial prompts setting is on: one key chip at a time and " +
                 "the companion's opening lines on the flight to the lead mod station. A run that teaches opens in the " +
                 "sector whose hunt waits for the mod pick. Headless runs ignore it.")]
        [SerializeField] internal bool teachFirstSector;
        [SerializeField] internal TutorialFeel tutorialFeel = new TutorialFeel();

        [Header("Playtest")]
        [Tooltip("Show the Developer Options section (unlock all ships, sector order toggle, mod offers) in " +
                 "Settings during playtest builds. Off hides debug toggles while keeping Pause feedback and " +
                 "run export.")]
        [SerializeField] internal bool showDeveloperOptions = true;

        [Tooltip("Start every session with all ships unlocked in the hangar without requiring elite kills or " +
                 "the -unlock-all-ships flag. Off locks faction ships until their elite is defeated.")]
        [SerializeField] internal bool startAllShipsUnlocked;

        internal EvidenceSetup evidenceSetup;
        internal string runRecordPath;
        internal BuildIdentitySource buildIdentity;
        internal string runExportFolder;
        internal Action<string> revealExportedRun;
        internal ShipUnlocks unlocks;
        // Preview seam: deals each run in place of the run's own deal, from that run's random.
        internal Func<System.Random, IReadOnlyList<DealtSector>> stagedDeal;

        private RunRecordStore runRecords;
        private IReadOnlyList<Scoreboard.Row> runHistory;
        private DamageInfo lastKillingBlow;
        private Vector2 deathPosition;
        private bool playerDied;
        private bool sectorEnded;
        private float sectorEndTime;
        private readonly ClockStops clock = new();
        private IDisposable recapStop;
        private InputAction pauseKey;
        private bool pauseRequested;
        private bool pauseRequestedFromGamepad;
        private bool playedFromTitle;
        private bool powerUpNextHangar;
        private bool launchAgain;
        private bool quitRun;
        private bool quitToMainMenu;
        private bool shutdownRequested;
        private bool restartRequested;
        private EvidenceSetup.Resolved evidence;
        private bool StoppingRun => shutdownRequested || restartRequested;
        private bool runOpen;
        private bool randomizeSectorOrder;
        private string dealtSectorOrderTag;
        private readonly LullModPins modPins = new();
        private static readonly string[] ModPinChoices = { "NORMAL", "ALWAYS", "NEVER" };
        private int clearedSectors;
        private RunCourse course;
        private string runLoadoutHash;
        private IReadOnlyList<DealtSector> deal;
        private bool shutdownComplete;
        private int activeSectorIndex;
        private string activeSectorFaction = string.Empty;
        private SectorJumpFlight jump;
        private ExceptionDispatchInfo fault;

        private UnitService unitService;
        private ObjectiveService objectiveService;

        private Session session;
        private ObserverCam observer;
        private DriftCam hangarCamera;
        private PlayerRig rigInstance;
        private LoadingSplash splash;
        private GameMusic music;
        private UIScreenAudio screenAudio;
        private CompanionVoice voice;
        private RunMomentStream moments;
        private Ship closeUpRival;
        private bool inCloseUp;

        private Transform viewport;
        private Transform ui;

        public Sector ActiveSector => session?.ActiveSector;
        public SectorJumpFlight Jump => jump;
        internal IUnitService Units => unitService;

        private void Awake()
        {
            unitService = GetComponent<UnitService>();
            objectiveService = GetComponent<ObjectiveService>();
            screenAudio = GetComponent<UIScreenAudio>();

            viewport = NewRoot("Viewport");
            ui = NewRoot("UI");

            evidenceSetup ??= EvidenceSetup.ReadPlayerFile();
            if (evidenceSetup != null)
            {
                evidence = evidenceSetup.Resolve(this);
                stagedDeal = _ => new[] { evidence.NextVisit() };
                runRecordPath = evidenceSetup.NewRecordPath();
            }

            buildIdentity ??= BuildIdentity.Source();
            runRecords = new RunRecordStore(runRecordPath);
            sessionProfile.run.Check();
            randomizeSectorOrder = sessionProfile.run.ShuffleOrder;
            var unlockedByElite = new Dictionary<string, string>();
            foreach (var sector in sessionProfile.run.Sectors)
                unlockedByElite.TryAdd(sector.Faction.EliteShip.name, sector.Faction.Unlocks.name);
            unlocks = new ShipUnlocks(runRecords.Path, unlockedByElite,
                startAllShipsUnlocked || LaunchArgs.UnlockAllShips(System.Environment.GetCommandLineArgs()));

            DontDestroyOnLoad(gameObject);
            StartCoroutine(CatchingRoutine.Run(Run(), exception =>
            {
                fault = ExceptionDispatchInfo.Capture(exception);
                Debug.LogException(exception, this);
            }));
        }

        private IEnumerator Run()
        {
            // No yield separates this read from the session's own snapshot, so the two cannot disagree.
            var presentation = sessionProfile.presentation;
            if (presentation && !recapFeel)
                throw new InvalidOperationException("GameHost presents but has no recap feel profile assigned.");
            if (presentation && !screenAudio)
                throw new InvalidOperationException("GameHost presents but has no UIScreenAudio component attached.");
            if (presentation && jumpFeel && !jumpFeature)
                throw new InvalidOperationException("GameHost enables jump travel but has no jump feature assigned.");
            if (presentation && companionLines && !companionFeel)
                throw new InvalidOperationException("GameHost has companion lines but no companion feel profile assigned.");
            session = new Session(sessionProfile, gameObject, unitService, objectiveService);
            if (presentation)
                BuildEventSystem(ui);
            if (splashPrefab && presentation)
                splash = Instantiate(splashPrefab, ui);
            if (musicPrefab && presentation)
            {
                music = Instantiate(musicPrefab, transform);
                music.Initialize(objectiveService);
            }
            if (presentation)
            {
                VolumeSettings.Apply();
                DisplaySettings.Apply();
            }

            SetSplashVisible(true);
            yield return null;

            yield return session.Compose();
            observer = BuildObserver(session.Units, presentation, viewport);
            if (hangarCameraPrefab && presentation)
            {
                hangarCamera = Instantiate(hangarCameraPrefab, viewport);
                SetHangarViewVisible(false);
            }
            if (playerRig)
            {
                // An asset gets no lifecycle, and state parked on it would outlive the session.
                rigInstance = Instantiate(playerRig, transform);
                yield return rigInstance.Build(session.Units, session.Objectives, presentation,
                    observer, ui, session.Frame, BuildDeathCallback(), () => inCloseUp);
                rigInstance.Tally.Killed += RefillPlayerHull;
                if (evidence == null)
                {
                    rigInstance.Spawns.EliteKilled += unlocks.Claim;
                    unlocks.Unlocked += OnShipUnlocked;
                }
                if (presentation && rigInstance.Screens != null)
                    rigInstance.Screens.WindowOpened += screenAudio.PlayCrtWindowOpen;
            }
            if (presentation && rigInstance)
            {
                pauseKey = new InputAction("Pause", InputActionType.Button, "<Keyboard>/escape");
                pauseKey.AddBinding("<Gamepad>/start");
                pauseKey.performed += input =>
                {
                    pauseRequestedFromGamepad = input.control.device is Gamepad;
                    pauseRequested = true;
                };
                pauseKey.Enable();
            }
            if (presentation && companionLines && rigInstance && rigInstance.Overlay)
                voice = CompanionVoice.Create(transform, companionLines, companionFeel, rigInstance.Overlay.CommLine,
                    () => rigInstance.Overlay.IsVisible, Debug.isDebugBuild);

            var evidenceOverlay = evidence != null
                ? EvidenceOverlay.Create(ui, evidenceSetup, RequestEvidenceRestart) : null;
            if (evidence != null)
                SoftSceneryTrial.Create(ui, () => deal != null && deal.Count > 0 ? deal[0].Locale.name : null);
            if (openOnTitle && presentation && evidence == null)
                yield return RunTitle();

            yield return PlayRuns(presentation);
            if (evidenceOverlay) Destroy(evidenceOverlay.gameObject);
            RecordAbandonedRun();

            if (jump)
            {
                jump.Release(false);
                Destroy(jump.gameObject);
                jump = null;
                yield return null;
            }

            // The voice reads the rig's overlay each frame, so it goes first.
            if (voice) Destroy(voice.gameObject);
            if (rigInstance)
            {
                if (presentation && rigInstance.Screens != null)
                    rigInstance.Screens.WindowOpened -= screenAudio.PlayCrtWindowOpen;
                rigInstance.Tally.Killed -= RefillPlayerHull;
                rigInstance.Spawns.EliteKilled -= unlocks.Claim;
                unlocks.Unlocked -= OnShipUnlocked;
                rigInstance.Teardown();
            }
            clock.ReleaseAll();
            yield return session.Teardown();
            if (rigInstance) Destroy(rigInstance.gameObject);
            if (music) Destroy(music.gameObject);
            Destroy(ui.gameObject);
            Destroy(viewport.gameObject);
            yield return null;
            shutdownComplete = true;
        }

        public IEnumerator Shutdown()
        {
            shutdownRequested = true;
            while (!shutdownComplete)
            {
                fault?.Throw();
                yield return null;
            }
        }

        internal void RequestEvidenceRestart() => restartRequested = true;

        private IEnumerator PlayRuns(bool presentation)
        {
            launchAgain = false;
            while (!shutdownRequested)
            {
                SetSplashVisible(false);
                if (evidence != null)
                {
                    restartRequested = false;
                    evidence.ApplyLoadout(rigInstance);
                    if (evidence.StartingMod) rigInstance.PickMod(evidence.StartingMod);
                }
                else if (rigInstance)
                {
                    if (launchAgain)
                    {
                        launchAgain = false;
                        pauseRequested = false;
                        yield return FadeLaunchBlackout();
                        if (!shutdownRequested) rigInstance.ApplyLoadout();
                    }
                    else
                    {
                        SetMusic(GameMusic.State.Hangar);
                        SetHangarViewVisible(true);
                        pauseRequested = false;
                        var playPowerUp = powerUpNextHangar;
                        powerUpNextHangar = false;
                        yield return RunHangar(rigInstance, presentation, ui, playPowerUp);
                        SetHangarViewVisible(false);
                    }
                }
                if (shutdownRequested) yield break;
                if (quitToMainMenu)
                {
                    quitToMainMenu = false;
                    yield return RunTitle();
                    continue;
                }

                playerDied = false;
                if (moments != null) moments.Raised -= OnMomentRaised;
                moments = new RunMomentStream();
                moments.Raised += OnMomentRaised;
                var hull = 1f;
                var index = 0;
                var transferred = false;
                var random = new System.Random();
                dealtSectorOrderTag = stagedDeal == null && presentation
                    && randomizeSectorOrder != sessionProfile.run.ShuffleOrder
                    ? (randomizeSectorOrder ? "sector-order:shuffled" : "sector-order:written")
                    : null;
                deal = stagedDeal != null ? stagedDeal(random) : presentation
                    ? DealPresented(random, LaunchArgs.FirstFaction(System.Environment.GetCommandLineArgs()),
                        randomizeSectorOrder)
                    : sessionProfile.run.InOrder();
                for (var i = 0; i < deal.Count; i++)
                    if (deal[i].Position != i)
                        throw new InvalidOperationException(
                            $"Dealt sector '{deal[i].Name}' is entry {i} of the deal but says position {deal[i].Position}; " +
                            "every entry's position is its index.");
                while (true)
                {
                    var launch = index == 0 && splash && splash.CoveringLaunch;
                    if (!transferred)
                    {
                        if (!launch) SetSplashVisible(true);
                        sectorEnded = false;
                        activeSectorIndex = index;
                        if (rigInstance) rigInstance.BeginSector(index + 1);
                        yield return session.LoadSector(deal[index], rigInstance ? rigInstance.Player : null,
                            OnSectorComplete);
                    }
                    transferred = false;
                    if (shutdownRequested) yield break;
                    var modStations = presentation && lullMods && rigInstance
                        ? session.ActiveSector.Module<ModStation>() : null;
                    if (evidence != null && evidence.StationOffer && !StoppingRun)
                        yield return EnterAtEvidenceStation(modStations);
                    if (shutdownRequested) yield break;
                    var spine = session.ActiveSector.Module<PhaseSpineModule>();
                    var guided = index == 0 && presentation && rigInstance && rigInstance.Overlay
                        && Teaches(session.ActiveSector);
                    var openingLessons = evidence == null ? TutorialSetting.Learned : TutorialLessons.None;
                    if (index == 0)
                    {
                        if (voice) voice.Initialize(moments, deal.Select(sector => sector.Faction).ToList(),
                            guided);
                        runLoadoutHash = rigInstance ? BeginRun() : null;
                        if (rigInstance)
                        {
                            var history = Scoreboard.ReadRuns(runRecords.Path);
                            runHistory = history?.ConvertAll(run => run.Row);
                            moments.Raise(new RunStarted(PastRuns.FromRuns(history)));
                        }
                    }
                    else if (rigInstance)
                        rigInstance.Player.Damage.Health.SetFraction(hull);
                    var factionModule = session.ActiveSector.Module<SectorFaction>();
                    var faction = factionModule ? factionModule.Faction.id : string.Empty;
                    activeSectorFaction = faction;
                    moments.Raise(new SectorEntered(index + 1, faction));
                    if (!launch) SetSplashVisible(false);
                    if (music) music.EnterSector(session.ActiveSector, session.ActiveLocale);
                    if (rigInstance) rigInstance.EnterSector(spine);
                    FirstSectorTutorial tutorial = null;
                    if (guided)
                        tutorial = new FirstSectorTutorial(rigInstance.Overlay, spine.Hunt,
                            session.ActiveSector.Module<ModStation>(), rigInstance.Player.transform, moments,
                            tutorialFeel, TutorialLessons.None, TutorialSetting.Learn);
                    var reloadLesson = evidence == null && presentation && rigInstance && rigInstance.Overlay
                        && !openingLessons.HasFlag(TutorialLessons.ReloadHint)
                        ? new ReloadLesson(rigInstance.Overlay, TutorialSetting.Learn) : null;
                    var sectorStartTime = Time.time;
                    OpenSector(index);
                    var picksOpened = 0;
                    var evidenceOfferUsed = false;
                    var armory = presentation && hangarOffer && rigInstance
                        ? session.ActiveSector.Module<Armory>() : null;
                    var armoryPicks = 0;
                    var caches = presentation && rigInstance ? session.ActiveSector.Module<BeaconCache>() : null;
                    var cachesClaimed = 0;
                    var ram = presentation && rigInstance ? rigInstance.Player.Keystone as RamDash : null;
                    var ramStop = ram && SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null
                        ? new RamHitStop(ram, observer, clock, ramImpactFeel) : null;
                    var closeCalls = rigInstance
                        ? new CloseCallWatch(rigInstance.Player.Damage.Health, moments, index + 1) : null;
                    Action<StationKind> onStationArrived = kind =>
                    {
                        var arrived = StationArrived.On(kind, index + 1, rigInstance.Player.Damage.Health.Pct);
                        if (arrived != null) moments.Raise(arrived);
                    };
                    var repairs = session.ActiveSector.Module<RepairStation>();
                    Action<RepairCall> onRepairCall = call => moments.Raise(new RepairCrewCalled(call, index + 1));
                    var findStations = new FindStation[]
                    {
                        repairs,
                        session.ActiveSector.Module<ModStation>(),
                        session.ActiveSector.Module<Armory>(),
                    };
                    foreach (var station in findStations)
                        if (station) station.Arrived += onStationArrived;
                    if (repairs) repairs.CrewCalled += onRepairCall;
                    var objectiveStatus = evidence == null && presentation && rigInstance && rigInstance.Overlay
                        && PlayerPrefs.GetInt(RepairIntroKey, 0) == 0 ? rigInstance.Overlay.ObjectiveStatus : null;
                    var repairIntroRaised = false;
                    Action onRepairObjective = () =>
                    {
                        if (repairIntroRaised || PlayerPrefs.GetInt(RepairIntroKey, 0) != 0) return;
                        repairIntroRaised = true;
                        moments.Raise(new RepairIntroduced(index + 1,
                            () => ObjectiveCall.Of(session.Objectives) == ObjectiveCallKind.Repair,
                            () =>
                            {
                                PlayerPrefs.SetInt(RepairIntroKey, 1);
                                PlayerPrefs.Save();
                            }));
                    };
                    if (objectiveStatus) objectiveStatus.RepairObjectiveShown += onRepairObjective;
                    var sectorMoments = new SectorMoments(moments, faction, spine ? spine.Hunt : null,
                        spine ? spine.Elite : null, spine ? spine.Waves : null, Introduces,
                        evidence == null && factionModule && unlocks.Earned(factionModule.Faction.Unlocks));
                    closeUpRival = null;

                    pauseRequested = false;
                    if (launch) yield return RevealFlightHud();
                    while (!playerDied && !sectorEnded && !StoppingRun && !quitRun)
                    {
                        if (pauseRequested)
                        {
                            yield return tutorial != null ? PauseOpening(rigInstance.Overlay.CommLine) : RunPause();
                            if (!TutorialSetting.On) tutorial?.End();
                        }
                        else
                        {
                            if (modStations && modStations.Claims > picksOpened)
                            {
                                picksOpened++;
                                LullMod guaranteed = null;
                                if (evidence != null && evidence.StationOffer && !evidenceOfferUsed
                                    && modStations.Stations[0].Spent)
                                {
                                    guaranteed = evidence.StationOffer;
                                    evidenceOfferUsed = true;
                                }
                                yield return RunLullPick(index + 1, guaranteed);
                                if (StoppingRun) break;
                                if (spine) spine.ModPickClosed();
                            }
                            if (armory && armory.Claims > armoryPicks)
                            {
                                armoryPicks++;
                                yield return RunWeaponPick(armory, index);
                                if (StoppingRun) break;
                            }
                            if (caches && caches.Claims > cachesClaimed)
                            {
                                cachesClaimed++;
                                moments.Raise(new CacheClaimed(index + 1, caches.LastBonus));
                            }
                            if (closeUpRival)
                            {
                                var rival = closeUpRival;
                                closeUpRival = null;
                                yield return RunCloseUp(rival);
                                // A pause cuts the close-up short and must survive the drop below.
                                if (pauseRequested) continue;
                            }
                            tutorial?.Tick();
                            reloadLesson?.Tick();
                        }

                        // Drops presses that arrived while a pick, pause or other screen blocked.
                        pauseRequested = false;
                        yield return null;
                    }
                    foreach (var station in findStations)
                        if (station) station.Arrived -= onStationArrived;
                    if (repairs) repairs.CrewCalled -= onRepairCall;
                    if (objectiveStatus) objectiveStatus.RepairObjectiveShown -= onRepairObjective;
                    sectorMoments.Dispose();
                    closeCalls?.Dispose();
                    ramStop?.Dispose();
                    tutorial?.End();
                    reloadLesson?.End();
                    if (shutdownRequested) yield break;
                    CloseOpenSector();

                    if (playerDied || quitRun || restartRequested || index == deal.Count - 1) break;

                    // The unload despawns this sector's ships, and the next load resets the player's hull.
                    if (rigInstance)
                    {
                        hull = rigInstance.Player.Damage.Health.Pct;
                        rigInstance.Spawns.EndSector(sectorEndTime);
                        SetMusic(GameMusic.State.Recap);
                    }
                    if (jump)
                    {
                        yield return RunJump(ExtractionContext(index, sectorStartTime), index + 1, deal[index + 1], hull);
                        transferred = true;
                    }
                    else
                    {
                        if (rigInstance && presentation)
                            yield return RunRecap(ExtractionContext(index, sectorStartTime));
                        if (shutdownRequested) yield break;
                        SetSplashVisible(true);
                        if (rigInstance) rigInstance.EnterSector(null);
                        yield return session.UnloadSector();
                    }
                    if (shutdownRequested) yield break;
                    index++;
                }

                if (rigInstance)
                {
                    if (!playerDied) EndRun();
                    runOpen = false;
                    var abandoned = quitRun || restartRequested;
                    var board = AppendRunRecord(runLoadoutHash, index,
                        abandoned || !playerDied ? (DamageInfo?)null : lastKillingBlow, RunLocales(), abandoned,
                        out var record);
                    if (!abandoned)
                    {
                        // Victory has no cue of its own in Studio, so the sector's cue plays on under it.
                        if (playerDied) SetMusic(GameMusic.State.Defeat);
                        if (presentation)
                        {
                            var victoryJump = !playerDied && jump;
                            var parked = !playerDied && !victoryJump;
                            IEnumerator Feedback()
                            {
                                if (evidence == null && !shutdownRequested && record is { buildIdentity: { playtest: true } } run)
                                    yield return AskFeedback(RunFeedbackScreen.Create(ui, rigInstance.Screens, victory: !playerDied),
                                        note => RunFeedback.Of(run, DateTime.UtcNow, note));
                            }
                            if (parked) StandDown(true);
                            if (victoryJump)
                                yield return RunVictoryJump(OutcomeContext(board, index), Feedback(),
                                    again => launchAgain = again);
                            else
                            {
                                yield return RunRecap(OutcomeContext(board, index), again => launchAgain = again);
                                yield return Feedback();
                            }
                            if (parked) StandDown(false);
                        }
                    }
                }
                if (jump)
                {
                    jump.Release(false);
                    Destroy(jump.gameObject);
                    jump = null;
                }
                if (shutdownRequested) yield break;

                SetSplashVisible(true);
                if (rigInstance) rigInstance.EnterSector(null);
                yield return session.UnloadSector();
                if (rigInstance) rigInstance.Park();
                if (quitRun)
                {
                    quitRun = false;
                    if (openOnTitle && presentation) yield return RunTitle();
                }
            }
        }

        private IEnumerator EnterAtEvidenceStation(ModStation station)
        {
            var sector = session.ActiveSector;
            var lead = station.Stations[0];
            if (!station.Offered(0))
                throw new InvalidOperationException($"Evidence sector '{sector.name}' has no open lead mod station.");

            rigInstance.SetInputEnabled(false);
            try
            {
                while (!lead.Body.activeInHierarchy && !StoppingRun) yield return null;
                if (StoppingRun) yield break;

                Physics.SyncTransforms();
                var zone = lead.Zone.TriggerBounds;
                var centre = GamePlane.WorldPointToPlane(zone.center);
                var heading = (centre - sector.StartPoint).normalized;
                if (heading == Vector2.zero) heading = Vector2.up;
                var radius = Mathf.Max(zone.extents.x, zone.extents.y);
                var distance = radius + rigInstance.Player.ShipRadius + 5f;
                session.Units.RespawnShip(rigInstance.Player.Id, centre - heading * distance,
                    Vector2.SignedAngle(Vector2.up, heading));
            }
            finally { rigInstance.SetInputEnabled(true); }
        }

        private void OnSectorComplete(SectorResult result)
        {
            sectorEndTime = Time.time;
            sectorEnded = true;
            if (!result.Success || !jumpFeel || !sessionProfile.presentation || !rigInstance) return;
            jump = SectorJumpFlight.Begin(transform, rigInstance, session.Units, observer, jumpFeel,
                jumpFeature, result.DepartureHeading.Value);
        }

        private IEnumerator RunJump(RecapOutcomeContext context, int destination, DealtSector destinationSector,
            float hull)
        {
            LocaleBackdropPair backdrop = null;
            var arrived = false;
            var exited = false;
            IDisposable stop = null;
            try
            {
                backdrop = session.PrepareTravelBackdrop(destinationSector.Locale, transform);
                if (!shutdownRequested)
                {
                    jump.BindBackdrop(ui, backdrop);
                    while ((!jump.Holding || jump.State.LocaleBlend < .9f) && !shutdownRequested) yield return null;
                }
                Coroutine recap = null;
                var destinationReady = false;
                var continued = false;
                if (!shutdownRequested)
                {
                    stop = clock.Hold();
                    recap = StartCoroutine(RecapPlayback.RunScreen(new RecapOutcomeSequence(recapFeel, context), ui,
                        rigInstance.Screens,
                        cancelled: () => shutdownRequested || exited,
                        ready: () => destinationReady && jump.State.LocaleBlend >= 1f,
                        onContinue: () =>
                        {
                            screenAudio.PlayCrtConfirm();
                            continued = true;
                        },
                        onBannerAdvance: screenAudio.PlayCrtConfirm,
                        onScoreboardClosed: screenAudio.PlayCrtWindowClose,
                        onPageChanged: screenAudio.PlayCrtConfirm));
                }
                if (!shutdownRequested)
                {
                    sectorEnded = false;
                    activeSectorIndex = destination;
                    rigInstance.BeginSector(destination + 1);
                    rigInstance.EnterSector(null);
                    yield return session.TransferSector(destinationSector, rigInstance.Player, OnSectorComplete);
                    var spine = session.ActiveSector.Module<PhaseSpineModule>();
                    rigInstance.EnterSector(spine);
                    rigInstance.Player.Damage.Health.SetFraction(hull);
                    destinationReady = true;
                }
                if (recap != null) yield return recap;
                if (continued && !shutdownRequested)
                {
                    jump.ResumeArrival();
                    stop?.Dispose();
                }
                if (!shutdownRequested)
                {
                    while (!jump.Complete && !shutdownRequested) yield return null;
                }
                arrived = !shutdownRequested;
            }
            finally
            {
                exited = true;
                jump.Release(arrived);
                Destroy(jump.gameObject);
                jump = null;
                if (backdrop) Destroy(backdrop.gameObject);
                stop?.Dispose();
            }
            yield return null;
        }

        // The feedback prompt plays inside the hold, so the sector never shows again behind it.
        private IEnumerator RunVictoryJump(RecapOutcomeContext context, IEnumerator afterRecap,
            Action<bool> relaunched = null)
        {
            LocaleBackdropPair backdrop = null;
            IDisposable stop = null;
            try
            {
                backdrop = session.PrepareTravelBackdrop(
                    sessionProfile.idleLocale ? sessionProfile.idleLocale : deal[activeSectorIndex].Locale, transform);
                if (!StoppingRun)
                {
                    jump.BindBackdrop(ui, backdrop);
                    while ((!jump.Holding || jump.State.LocaleBlend < .9f) && !StoppingRun) yield return null;
                }
                if (!StoppingRun)
                {
                    stop = clock.Hold();
                    yield return RecapPlayback.RunScreen(new RecapOutcomeSequence(recapFeel, context), ui,
                        rigInstance.Screens,
                        cancelled: () => StoppingRun,
                        onContinue: screenAudio.PlayCrtConfirm,
                        onBannerAdvance: screenAudio.PlayCrtConfirm,
                        onScoreboardClosed: screenAudio.PlayCrtWindowClose,
                        onPageChanged: screenAudio.PlayCrtConfirm,
                        onDismissed: screen => relaunched?.Invoke(screen.Relaunched),
                        canReturnToHangar: evidence == null);
                }
                if (!StoppingRun) yield return afterRecap;
            }
            finally
            {
                jump.Release(false);
                Destroy(jump.gameObject);
                jump = null;
                if (backdrop) Destroy(backdrop.gameObject);
                stop?.Dispose();
            }
        }

        private IEnumerator RunTitle()
        {
            SetSplashVisible(false);
            SetMusic(GameMusic.State.Hangar);
            SetHangarViewVisible(true);
            string exportResult = null;
            while (true)
            {
                var screen = TitleScreen.Create(ui, titleFont, titleLabelFont, exportResult);
                try
                {
                    while (!screen.Choice.HasValue && !shutdownRequested) yield return null;
                    if (screen.Choice.HasValue)
                    {
                        if (screen.Choice == TitleScreen.Option.Quit) screenAudio.PlayBack();
                        else screenAudio.PlayConfirm();
                    }
                    if (screen.Choice == TitleScreen.Option.Quit)
                    {
                        QuitGame();
                        // Quitting lands after this frame; the hangar must not open meanwhile.
                        while (!shutdownRequested) yield return null;
                    }

                    if (screen.Choice == TitleScreen.Option.Export)
                    {
                        exportResult = ExportRuns();
                        continue;
                    }

                    if (screen.Choice == TitleScreen.Option.Play && !playedFromTitle && !shutdownRequested)
                    {
                        playedFromTitle = true;
                        powerUpNextHangar = true;
                    }
                    if (screen.Choice != TitleScreen.Option.Settings) yield break;
                }
                finally
                {
                    Destroy(screen.gameObject);
                }

                exportResult = null;
                yield return RunSettings();
            }
        }

        private string ExportRuns()
        {
            if (!buildIdentity(out var identity, out var failure))
            {
                Debug.LogError($"Runs not exported, build identity unreadable: {failure}", this);
                return "Could not save the runs file";
            }

            var folder = string.IsNullOrEmpty(runExportFolder)
                ? Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)
                : runExportFolder;
            var export = runRecords.Export(folder, identity);
            if (export.Outcome == RunRecordExport.Kind.Saved)
            {
                (revealExportedRun ?? RevealExportedFile)(export.WrittenPath);
                return "Saved to Desktop: " + System.IO.Path.GetFileName(export.WrittenPath);
            }

            if (export.Outcome == RunRecordExport.Kind.NothingYet)
                return "No runs recorded yet";
            return "Could not save the runs file";
        }

        private static void RevealExportedFile(string path)
        {
            if (Application.platform != RuntimePlatform.WindowsPlayer)
                return;
            var start = new System.Diagnostics.ProcessStartInfo("explorer.exe", "/select,\"" + path + "\"")
            {
                UseShellExecute = true,
            };
            using var explorer = System.Diagnostics.Process.Start(start);
        }

        private IEnumerator RunPause(bool runActive = true)
        {
            var stop = clock.HoldForScreen();
            if (runActive) rigInstance.SetInputEnabled(false);
            screenAudio.PlayPauseOpen();
            try
            {
                var identityRead = buildIdentity(out var identity, out var failure);
                if (!identityRead)
                    Debug.LogError($"Pause feedback unavailable, build identity unreadable: {failure}", this);

                while (!StoppingRun)
                {
                    var screen = PauseScreen.Create(ui, titleLabelFont,
                        evidence == null && identityRead && identity.playtest, runActive, canQuit: evidence == null);
                    PauseScreen.Option? choice;
                    try
                    {
                        while (!screen.Choice.HasValue && !StoppingRun) yield return null;
                        if (StoppingRun) yield break;
                        choice = screen.Choice;
                        if (choice.HasValue)
                        {
                            if (choice == PauseScreen.Option.Resume) screenAudio.PlayPauseClose();
                            else screenAudio.PlayConfirm();
                        }
                    }
                    finally { Destroy(screen.gameObject); }

                    if (runActive) quitRun = choice == PauseScreen.Option.QuitRun;
                    else quitToMainMenu = choice == PauseScreen.Option.QuitToMainMenu;
                    if (choice == PauseScreen.Option.Settings) yield return RunSettings();
                    else if (choice == PauseScreen.Option.LeaveFeedback)
                        yield return runActive
                            ? AskFeedback(RunFeedbackScreen.CreateForPause(ui, rigInstance.Screens),
                                note => RunFeedback.DuringRun(activeSectorIndex, identity, DateTime.UtcNow, note))
                            : AskFeedback(RunFeedbackScreen.CreateForHangar(ui),
                                note => RunFeedback.InHangar(identity, DateTime.UtcNow, note));
                    else yield break;

                    // Let the previous modal release its input actions before rebinding pause.
                    yield return null;
                }
            }
            finally
            {
                if (runActive) rigInstance.SetInputEnabled(true);
                stop.Dispose();
            }
        }

        private IEnumerator RunSettings()
        {
            var returnToModOffers = false;
            try
            {
                while (!StoppingRun)
                {
                    SettingsScreen screen = null;
                    var editOffers = false;
                    var rows = SettingsRows(() =>
                    {
                        editOffers = true;
                        screen.Close();
                    });
                    screen = SettingsScreen.Create(ui, titleLabelFont, "SETTINGS", rows);
                    try
                    {
                        if (returnToModOffers)
                        {
                            returnToModOffers = false;
                            screen.Select(RowIndex(rows, "MOD OFFERS"));
                        }
                        while (!screen.Closed && !StoppingRun) yield return null;
                        if (!editOffers || !screen.Closed || StoppingRun)
                        {
                            if (screen.Closed && !StoppingRun) screenAudio.PlayBack();
                            yield break;
                        }
                    }
                    finally
                    {
                        Destroy(screen.gameObject);
                    }

                    var offers = SettingsScreen.Create(ui, titleLabelFont, "MOD OFFERS", ModOfferRows());
                    try
                    {
                        while (!offers.Closed && !shutdownRequested) yield return null;
                        if (offers.Closed && !shutdownRequested) screenAudio.PlayBack();
                    }
                    finally
                    {
                        Destroy(offers.gameObject);
                    }
                    if (shutdownRequested) yield break;
                    returnToModOffers = true;
                }
            }
            finally
            {
                PlayerPrefs.Save();
            }
        }

        private List<SettingsRow> SettingsRows(Action editOffers)
        {
            var resolutions = DisplaySettings.Resolutions();
            var shownResolution = DisplaySettings.IndexOf(resolutions, DisplaySettings.Resolution);
            var rows = new List<SettingsRow>();
            foreach (var channel in VolumeSettings.Channels)
                rows.Add(SettingsRow.Slider(VolumeSettings.Label(channel), VolumeSettings.Get(channel),
                    v => VolumeSettings.Set(channel, v)));
            if (evidence == null)
                rows.Add(SettingsRow.Toggle("TUTORIAL PROMPTS", TutorialSetting.On, on =>
                {
                    TutorialSetting.Set(on);
                    screenAudio.PlayToggle();
                }));
            rows.Add(SettingsRow.Slider("SCREEN SHAKE", CameraSettings.ShakeScale, v => CameraSettings.ShakeScale = v));
            rows.Add(SettingsRow.Toggle("CANOPY EFFECTS", CanopyEffectsSetting.Enabled, on =>
            {
                CanopyEffectsSetting.Enabled = on;
                screenAudio.PlayToggle();
            }, "On adds phosphor glow, scanlines, and distortion to the HUD. Off keeps the HUD crisp."));
            rows.Add(SettingsRow.Toggle("FULLSCREEN", DisplaySettings.Fullscreen, on =>
            {
                DisplaySettings.Set(resolutions[shownResolution], on);
                screenAudio.PlayToggle();
            }, "On fills the screen. Off plays in a window the size set by RESOLUTION."));
            rows.Add(SettingsRow.Choice("RESOLUTION", resolutions.Select(DisplaySettings.Label).ToList(),
                shownResolution, i =>
                {
                    shownResolution = i;
                    DisplaySettings.Set(resolutions[i], DisplaySettings.Fullscreen);
                    screenAudio.PlayToggle();
                }, "How sharp the picture is, and how big the window is. A lower one can run faster."));

            if (evidence != null) return rows;

            var identityRead = buildIdentity(out var identity, out var failure);
            if (!identityRead)
                Debug.LogError($"Developer options unavailable, build identity unreadable: {failure}", this);
            if (showDeveloperOptions && identityRead && identity.playtest)
            {
                rows.Add(SettingsRow.Section("DEVELOPER OPTIONS"));
                rows.Add(SettingsRow.Button("UNLOCK ALL SHIPS", "UNLOCK", "UNLOCKED", unlocks.AllUnlocked, () =>
                {
                    unlocks.UnlockAll();
                    screenAudio.PlayConfirm();
                }, "Lets you fly every ship until you restart the game. Does not earn permanent unlocks."));
                rows.Add(SettingsRow.Toggle("RANDOMIZE SECTOR ORDER", randomizeSectorOrder, on =>
                {
                    randomizeSectorOrder = on;
                    screenAudio.PlayToggle();
                }, "On shuffles each new run; Off follows the written order. Resets on restart."));
                if (lullMods)
                    rows.Add(SettingsRow.Link("MOD OFFERS", "EDIT", editOffers,
                        "Choose mods that every mod station always offers or never offers. Resets on restart."));
            }
            return rows;
        }

        private static int RowIndex(List<SettingsRow> rows, string label)
        {
            var index = 0;
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].IsSection) continue;
                if (rows[i].Label == label) return index;
                index++;
            }
            throw new InvalidOperationException($"Settings has no {label} row.");
        }

        private List<SettingsRow> ModOfferRows()
        {
            var weapon = new List<LullMod>();
            var keystone = new List<LullMod>();
            var combo = new List<LullMod>();
            var passive = new List<LullMod>();
            foreach (var mod in lullMods.mods)
            {
                if (!mod) continue;
                if (typeof(WeaponBehaviourMod).IsInstanceOfType(mod) || typeof(WeaponMod).IsInstanceOfType(mod))
                    weapon.Add(mod);
                else if (typeof(KeystoneMod).IsInstanceOfType(mod)) keystone.Add(mod);
                else if (typeof(ComboMod).IsInstanceOfType(mod)) combo.Add(mod);
                else if (typeof(PassiveMod).IsInstanceOfType(mod) || typeof(ShipMod).IsInstanceOfType(mod))
                    passive.Add(mod);
                else throw new InvalidOperationException(
                    $"'{mod.name}' is a {mod.GetType().Name}, which a mod offer cannot pin.");
            }

            var rows = new List<SettingsRow>();
            AddModSection(rows, "WEAPON", weapon);
            AddModSection(rows, "KEYSTONE", keystone);
            AddModSection(rows, "COMBO", combo);
            AddModSection(rows, "PASSIVE", passive);
            return rows;
        }

        private void AddModSection(List<SettingsRow> rows, string title, List<LullMod> mods)
        {
            if (mods.Count == 0) return;
            const string tooltip = "ALWAYS deals it first when it fits; NEVER keeps it out. Resets on restart.";
            rows.Add(SettingsRow.Section(title));
            foreach (var mod in mods)
            {
                var pinned = mod;
                rows.Add(SettingsRow.Choice(pinned.DisplayName, ModPinChoices, (int)modPins.Get(pinned), index =>
                {
                    modPins.Set(pinned, (LullModPin)index);
                    screenAudio.PlayToggle();
                }, tooltip));
            }
        }

        private static void QuitGame()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        // Like the lull pick, the clock stops for it; only a taken weapon spends the armory.
        private IEnumerator RunWeaponPick(Armory armory, int index)
        {
            var weapons = rigInstance.Player.Weapons;
            if (!weapons) yield break;
            var primary = weapons.PrimaryMountPrefab;
            var secondary = weapons.SecondaryMountPrefab;
            var offers = LootOffers.Draw(hangarOffer.weapons, weapon => weapon != primary && weapon != secondary,
                WeaponPickScreen.MaxOffers, n => UnityEngine.Random.Range(0, n));
            if (offers.Count == 0) yield break;

            var stop = clock.HoldForScreen();
            rigInstance.SetInputEnabled(false);
            var overlay = rigInstance.Overlay;
            if (overlay)
            {
                overlay.SetVisible(false);
                overlay.CommLine.SetPaused(true);
            }
            var screen = WeaponPickScreen.Create(ui, offers, primary, secondary, rigInstance.Mods,
                rigInstance.Screens);
            try
            {
                while (!screen.Choice.HasValue && !StoppingRun) yield return null;
                if (StoppingRun) yield break;
                var pick = screen.Choice.Value;
                if (pick == WeaponPickScreen.Skip) screenAudio.PlayCrtBack();
                else screenAudio.PlayCrtConfirm();
                var taken = string.Empty;
                var replaced = string.Empty;
                if (pick != WeaponPickScreen.Skip)
                {
                    var chosen = offers[pick];
                    var mount = WeaponsController.SlotFor(chosen) == WeaponSlot.Primary ? primary : secondary;
                    replaced = mount ? mount.name : string.Empty;
                    taken = chosen.name;
                    rigInstance.SwapWeapon(chosen);
                    armory.Take();
                    moments.Raise(new ArmoryPicked(index + 1, chosen));
                }
                course.NotePick(RunRecord.PickWeapon, index + 1, rigInstance.Tally.SecondsSurvived,
                    AssetNames(offers), taken, replaced);
            }
            finally
            {
                Destroy(screen.gameObject);
                if (overlay)
                {
                    overlay.SetVisible(true);
                    overlay.CommLine.SetPaused(false);
                }
                rigInstance.SetInputEnabled(true);
                stop.Dispose();
            }
        }

        // The clock stops for the pick and runs on after it; a claim can land mid-phase.
        private IEnumerator RunLullPick(int sector, LullMod guaranteed)
        {
            NoteDevOverrides();
            var player = rigInstance.Player;
            var pins = modPins;
            if (guaranteed)
            {
                pins = new LullModPins();
                pins.Set(guaranteed, LullModPin.Always);
            }
            var offers = pins.Offer(lullMods.mods, mod => rigInstance.Mods.Offers(mod, player), LullPickScreen.MaxOffers,
                n => UnityEngine.Random.Range(0, n));
            if (offers.Count == 0) yield break;

            var stop = clock.HoldForScreen();
            rigInstance.SetInputEnabled(false);
            var overlay = rigInstance.Overlay;
            if (overlay)
            {
                overlay.SetVisible(false);
                overlay.CommLine.SetPaused(true);
            }
            var screen = LullPickScreen.Create(ui, offers, mod => mod.Landing(player),
                mod => mod.LandingIcon(player), rigInstance.Screens);
            try
            {
                while (!screen.Choice.HasValue && !StoppingRun) yield return null;
                if (StoppingRun) yield break;
                var pick = screen.Choice.Value;
                if (pick == LullPickScreen.Skip) screenAudio.PlayCrtBack();
                else screenAudio.PlayCrtConfirm();
                var taken = string.Empty;
                if (pick != LullPickScreen.Skip)
                {
                    taken = offers[pick].name;
                    rigInstance.PickMod(offers[pick]);
                    moments.Raise(new ModPicked(offers[pick]));
                }
                course.NotePick(RunRecord.PickMod, sector, rigInstance.Tally.SecondsSurvived,
                    AssetNames(offers), taken, string.Empty);
                if (pick != LullPickScreen.Skip && overlay)
                {
                    var point = screen.ChoicePoint;
                    Destroy(screen.gameObject);
                    overlay.SetVisible(true);
                    overlay.CommLine.SetPaused(false);
                    yield return overlay.HeldMods.Arrive(offers[pick], point);
                }
            }
            finally
            {
                if (screen) Destroy(screen.gameObject);
                if (overlay)
                {
                    overlay.SetVisible(true);
                    overlay.CommLine.SetPaused(false);
                }
                rigInstance.SetInputEnabled(true);
                stop.Dispose();
            }
        }

        private Transform NewRoot(string name)
        {
            var root = new GameObject(name).transform;
            root.SetParent(transform, false);
            return root;
        }

        // The hangar and recap screens click through uGUI, which needs exactly one EventSystem.
        private static void BuildEventSystem(Transform parent)
        {
            var eventSystem = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            eventSystem.transform.SetParent(parent, false);
        }

        private void SetSplashVisible(bool visible)
        {
            if (splash) splash.SetVisible(visible);
        }

        private void SetMusic(GameMusic.State state)
        {
            if (music) music.Set(state);
        }

        private void SetHangarViewVisible(bool visible)
        {
            if (!hangarCamera) return;
            hangarCamera.gameObject.SetActive(visible);
            observer.SetVisible(!visible);
        }

        /// <summary>Stays callable without a session so the presentation gate can be driven directly.</summary>
        internal ObserverCam BuildObserver(IUnitService units, bool presentationEnabled, Transform parent)
        {
            var built = Instantiate(observerCamPrefab, parent);

            // The authored prefab sees the locale's Sky layer; presentation-off does not draw it.
            if (!presentationEnabled)
                built.Cam.cullingMask &= ~(1 << LayerIds.Sky);

            // The camera carries authored presentation of its own (the reverb zone).
            PresentationApplier.Apply(built.gameObject, presentationEnabled);

            var registry = units.ActiveRegistry;
            if (registry == null)
                return built;

            registry.ActiveShips.OnAdd += s => built.AddSecondarySubject(s.transform);
            registry.ActiveShips.OnRemove += s => built.RemoveSecondarySubject(s.transform);
            return built;
        }

        private Action<ShipId, DamageInfo> BuildDeathCallback()
        {
            switch (deathBehavior)
            {
                case PlayerDeathBehavior.RestartSector:
                    return (_, killingBlow) =>
                    {
                        EndRun();
                        lastKillingBlow = killingBlow;
                        deathPosition = GamePlane.WorldPointToPlane(rigInstance.Player.transform.position);
                        playerDied = true;
                        var byEnemy = killingBlow.AttackerId != ShipId.Invalid && killingBlow.AttackerId != rigInstance.Player.Id;
                        var faction = byEnemy ? activeSectorFaction : string.Empty;
                        moments.Raise(new PlayerDied(activeSectorIndex + 1, killingBlow.Kind, faction));
                    };
                case PlayerDeathBehavior.None:
                default:
                    return null;
            }
        }

        /// <summary>Starts the rig's run clocks and returns the loadout stat hash the player flies this run.</summary>
        private string BeginRun()
        {
            rigInstance.Tally.Begin(Time.time);
            rigInstance.Spawns.Begin(Time.time);
            rigInstance.Dealt.Begin();
            rigInstance.HarpoonUsage.Begin();
            course = new RunCourse();
            clearedSectors = 0;
            runOpen = true;
            NoteDevOverrides();
            return StatHash.OfLoadout(rigInstance.Player);
        }

        private void NoteDevOverrides()
        {
            if (evidence != null) course.NoteDev("evidence:" + evidenceSetup.id);
            else if (unlocks.AllUnlocked && !startAllShipsUnlocked) course.NoteDev("unlock-all-ships");
            if (dealtSectorOrderTag != null) course.NoteDev(dealtSectorOrderTag);
            foreach (var tag in modPins.Tags()) course.NoteDev(tag);
        }

        private void EndRun()
        {
            rigInstance.Tally.End(Time.time);
            rigInstance.Spawns.End(Time.time);
            rigInstance.Dealt.End();
            rigInstance.HarpoonUsage.End();
        }

        // A window close never reaches Shutdown, so the run loop cannot write this itself.
        private void OnApplicationQuit() => RecordAbandonedRun();

        private void RecordAbandonedRun()
        {
            if (!runOpen || !rigInstance) return;
            runOpen = false;
            EndRun();
            CloseOpenSector();
            var endedIn = course.Sectors.Count > 0
                ? course.Sectors[course.Sectors.Count - 1].sector - 1
                : activeSectorIndex;
            AppendRunRecord(runLoadoutHash, endedIn, null, RunLocales(), true, out _);
        }

        private void OpenSector(int index)
        {
            if (course == null) return;
            var damage = rigInstance.Player.Damage;
            course.Enter(index + 1, Time.time, damage.Health.Pct, damage.Shield.Pct);
            rigInstance.Recovery.Open();
        }

        private void CloseOpenSector()
        {
            if (course == null || !course.IsOpen) return;
            if (sectorEnded && !playerDied && !quitRun && !restartRequested) clearedSectors = activeSectorIndex + 1;
            var damage = rigInstance.Player.Damage;
            course.End(sectorEnded ? sectorEndTime : Time.time, rigInstance.Spawns.KillsSinceSectorStart(),
                damage.Health.Pct, damage.Shield.Pct, rigInstance.Spawns.EliteMet(activeSectorIndex),
                rigInstance.Spawns.EliteBeaten(activeSectorIndex), rigInstance.Recovery.Close());
        }

        // Headless runs record no locales.
        private LocaleSky[] RunLocales() =>
            sessionProfile.presentation ? deal.Select(sector => sector.Locale).ToArray() : null;

        internal string SettingHash(IReadOnlyList<DealtSector> visits) => stagedDeal != null
            ? StatHash.OfSetting(hangarOffer, lullMods, visits, minionKillHeal, rivalKillHeal)
            : StatHash.OfSetting(hangarOffer, lullMods, visits.Select(visit => visit.Layout), minionKillHeal, rivalKillHeal);

        // An unreadable build identity leaves the run unrecorded, like a failed write.
        private Scoreboard AppendRunRecord(string playerLoadoutStatHash, int endedIn, DamageInfo? killingBlow,
            LocaleSky[] locales, bool abandoned, out RunRecord? appended)
        {
            appended = null;
            if (!buildIdentity(out var identity, out var failure))
            {
                Debug.LogError($"Run record skipped, build identity unreadable: {failure}", this);
                return Scoreboard.FromHistory(runHistory, null);
            }

            var sectorsCleared = abandoned ? clearedSectors : killingBlow.HasValue ? endedIn : endedIn + 1;
            var endedUtc = DateTime.UtcNow;
            var record = RunRecord.Compose(endedUtc, sectorsCleared, endedIn, locales, identity,
                SettingHash(deal), rigInstance.Loadout,
                playerLoadoutStatHash, rigInstance.Tally, rigInstance.Ledger, rigInstance.Spawns, killingBlow,
                course, MountedLoadout(rigInstance.Player), rigInstance.Mods.PickedNames(), ReadEndPhase(),
                Application.isEditor ? RunRecord.OriginEditor : RunRecord.OriginBuild, DealtRows(rigInstance.Dealt),
                rigInstance.HarpoonUsage.Rows(), abandoned);
            if (abandoned)
            {
                runRecords.Append(record);
                return Scoreboard.FromHistory(runHistory, null);
            }

            var board = Scoreboard.FromHistory(runHistory, record);
            if (!runRecords.Append(record)) return Scoreboard.FromHistory(runHistory, null);
            appended = record;
            return board;
        }

        private EndPhaseRow ReadEndPhase()
        {
            var sector = session != null ? session.ActiveSector : null;
            var spine = sector ? sector.Module<PhaseSpineModule>() : null;
            if (!spine) return default;
            return EndPhaseRow.Of(spine.Phase,
                rigInstance.Spawns.EliteMet(activeSectorIndex) && !rigInstance.Spawns.EliteBeaten(activeSectorIndex));
        }

        private static LoadoutRow MountedLoadout(Ship ship)
        {
            var weapons = ship.Weapons;
            return new LoadoutRow
            {
                chassis = SpawnLog.NameOf(ship),
                engine = SpawnLog.NameOf(ship.Engine),
                shield = SpawnLog.NameOf(ship.Shield),
                primary = SpawnLog.NameOf(weapons ? weapons.PrimaryMountPrefab : null),
                secondary = SpawnLog.NameOf(weapons ? weapons.SecondaryMountPrefab : null),
                statHash = StatHash.OfLoadout(ship),
            };
        }

        private static List<DealtRow> DealtRows(DamageDealt dealt)
        {
            var rows = new List<DealtRow>(dealt.Rows.Count);
            foreach (var row in dealt.Rows)
                rows.Add(new DealtRow
                {
                    sector = row.Sector,
                    kind = row.Kind.ToString(),
                    total = row.Total,
                    shield = row.Shield,
                    hull = row.Hull,
                    hits = row.Hits,
                });
            return rows;
        }

        private static List<string> AssetNames<T>(IReadOnlyList<T> assets) where T : UnityEngine.Object
        {
            var names = new List<string>(assets.Count);
            foreach (var asset in assets)
                names.Add(asset ? asset.name : string.Empty);
            return names;
        }

        private void RefillPlayerHull(ShipId victim, Vector3 diedAt)
        {
            var hull = rigInstance.Player.Damage.Health;
            var before = hull.CurrentValue;
            hull.Restore(PaysRivalHeal(victim) ? rivalKillHeal : minionKillHeal);
            var gained = hull.CurrentValue - before;
            if (gained > 0f && rigInstance.Overlay) rigInstance.Overlay.ShowHullGain(gained, diedAt);
        }

        private bool PaysRivalHeal(ShipId victim)
        {
            var sector = session != null ? session.ActiveSector : null;
            var spine = sector ? sector.Module<PhaseSpineModule>() : null;
            return (spine && spine.IsRival(victim)) || rigInstance.Spawns.IsElite(victim);
        }

        private void OnShipUnlocked(ShipUnlocked unlocked)
        {
            if (rigInstance.Overlay) rigInstance.Overlay.ShowShipUnlocked(unlocked.Chassis);
            moments.Raise(new ShipEarned(unlocked));
        }

        /// <summary>Never blocks on a click when not presenting; callable without a session for tests.</summary>
        internal IEnumerator RunHangar(PlayerRig rig, bool presentationEnabled, Transform uiRoot,
            bool playPowerUp = false)
        {
            unlocks.Read();
            if (!rig || !rig.Player || rig.Loadout == null || !hangarConsolePrefab || !presentationEnabled)
            {
                if (rig) rig.ApplyLoadout();
                yield break;
            }

            var console = Instantiate(hangarConsolePrefab, uiRoot);
            // Its own world, away from the sector and the preview stage.
            console.transform.position = new Vector3(0f, -2000f, 0f);
            var launched = false;
            Action<CommLine> greet = voice ? onto => voice.SpeakNow(new HangarOpened(), onto) : null;
            console.Show(hangarOffer, rig.Loadout, unlocks.Earned, TutorialSetting.On, greet, () => launched = true,
                playPowerUp);

            pauseRequested = false;
            while (!launched && !shutdownRequested && !quitToMainMenu)
            {
                if (pauseRequested && !console.InputLocked && !(console.PoweringUp && pauseRequestedFromGamepad))
                {
                    console.SetPaused(true, TutorialSetting.On);
                    try { yield return RunPause(runActive: false); }
                    finally
                    {
                        if (!quitToMainMenu && !shutdownRequested) console.SetPaused(false, TutorialSetting.On);
                    }
                }
                pauseRequested = false;
                yield return null;
            }

            if (quitToMainMenu)
            {
                Destroy(console.gameObject);
                yield break;
            }

            yield return FadeLaunchBlackout();
            if (!shutdownRequested) rig.ApplyLoadout();
            Destroy(console.gameObject);
        }

        private RecapOutcomeContext ExtractionContext(int index, float sectorStartTime) =>
            RecapOutcomeContext.Extraction(rigInstance.Spawns.KilledShips(currentSector: true), index + 1,
                Mathf.Max(0f, sectorEndTime - sectorStartTime));

        private RecapOutcomeContext OutcomeContext(Scoreboard board, int index)
        {
            var kills = rigInstance.Spawns.KilledShips();
            var count = deal.Count;
            string chassis = null;
            string primary = null;
            string ordnance = null;
            var loadout = rigInstance.Loadout;
            if (loadout != null)
            {
                if (loadout.Ship) chassis = loadout.Ship.name;
                if (loadout.PrimaryWeapon) primary = loadout.PrimaryWeapon.name;
                if (loadout.SecondaryWeapon) ordnance = loadout.SecondaryWeapon.name;
            }

            return playerDied
                ? RecapOutcomeContext.Defeat(kills, index, count, board, deathPosition, chassis, primary, ordnance)
                : RecapOutcomeContext.Victory(kills, index + 1, count, board, chassis, primary, ordnance);
        }

        private IEnumerator FadeLaunchBlackout()
        {
            if (!splash || shutdownRequested) yield break;
            const float fadeSeconds = .3f;
            for (var t = 0f; t < fadeSeconds && !shutdownRequested; t += Time.unscaledDeltaTime)
            {
                splash.SetBlackout(Mathf.SmoothStep(0f, 1f, t / fadeSeconds));
                yield return null;
            }
            splash.SetBlackout(1f);
        }

        private IEnumerator RunRecap(RecapOutcomeContext context, Action<bool> relaunched = null)
        {
            var sequence = new RecapOutcomeSequence(recapFeel, context);
            var presenter = new RecapPresenter(context, rigInstance.Overlay, session.Units.ActiveRegistry.ActiveShips,
                observer);
            try
            {
                yield return RecapPlayback.RunScreen(sequence, ui, rigInstance.Screens, state =>
                    {
                        presenter.Apply(state);
                        SetRecapClock(state.SimulationFrozen);
                    }, () => StoppingRun,
                    onContinue: screenAudio.PlayCrtConfirm,
                    onBannerAdvance: screenAudio.PlayCrtConfirm,
                    onScoreboardClosed: screenAudio.PlayCrtWindowClose,
                    onPageChanged: screenAudio.PlayCrtConfirm,
                    onDismissed: screen => relaunched?.Invoke(screen.Relaunched),
                    canReturnToHangar: evidence == null);
            }
            finally
            {
                recapStop?.Dispose();
                recapStop = null;
                presenter.Restore();
            }
        }

        private bool Introduces(Ship rival) => sessionProfile.presentation && rigInstance && rival;

        private void OnMomentRaised(IRunMoment moment)
        {
            if (moment is RivalIntroduced introduced) closeUpRival = introduced.Rival;
        }

        // The lesson is written for the hunt that waits for the first mod pick.
        internal bool Teaches(Sector sector)
        {
            var spine = sector.Module<PhaseSpineModule>();
            return evidence == null && teachFirstSector && TutorialSetting.On && spine && spine.Hunt &&
                spine.Hunt.WaitsForPick;
        }

        internal IReadOnlyList<DealtSector> DealPresented(System.Random random, string firstFaction, bool shuffle)
        {
            var lesson = string.IsNullOrEmpty(firstFaction) ? sessionProfile.run.Sectors.FirstOrDefault(Teaches) : null;
            return sessionProfile.run.Deal(random, lesson ? lesson.Faction.id : firstFaction, shuffle);
        }

        private IEnumerator RevealFlightHud()
        {
            var hud = rigInstance.Overlay;
            for (var t = 0f; t < 1f && !shutdownRequested; t += Time.unscaledDeltaTime)
            {
                splash.SetBlackout(1f - Mathf.SmoothStep(0f, 1f, t / .4f));
                if (hud) hud.PowerOn(Mathf.InverseLerp(.22f, 1f, t));
                yield return null;
            }
            splash.SetVisible(false);
            if (hud) hud.SetOpacity(1f);
        }

        private IEnumerator PauseOpening(CommLine comm)
        {
            comm.SetPaused(true);
            try { yield return RunPause(); }
            finally { comm.SetPaused(false); }
        }

        private IEnumerator RunCloseUp(Ship rival)
        {
            rigInstance.SetInputEnabled(false);
            try
            {
                inCloseUp = true;
                yield return CloseUp.Run(closeUpFeel, observer, rigInstance.Player.transform, rival,
                    clock.Slow(1f), () => playerDied || sectorEnded || StoppingRun || quitRun || pauseRequested);
            }
            finally
            {
                inCloseUp = false;
                rigInstance.SetInputEnabled(true);
            }
        }

        private IEnumerator AskFeedback(RunFeedbackScreen screen, Func<string, RunFeedback> compose)
        {
            try
            {
                while (screen.Note == null && !shutdownRequested) yield return null;
                if (screen.Note != null && !shutdownRequested)
                {
                    if (screen.Saved) screenAudio.PlayCrtConfirm();
                    else screenAudio.PlayCrtBack();
                }
                if (!string.IsNullOrEmpty(screen.Note))
                    runRecords.AppendFeedback(compose(screen.Note));
            }
            finally { Destroy(screen.gameObject); }
        }

        // The winner stays protected while the world plays on.
        private void StandDown(bool down)
        {
            rigInstance.SetInputEnabled(!down);
            rigInstance.Player.Damage.SetInvulnerability(down ? float.PositiveInfinity : 0f);
        }

        private void SetRecapClock(bool frozen)
        {
            if (frozen) recapStop ??= clock.Hold();
            else
            {
                recapStop?.Dispose();
                recapStop = null;
            }
        }

        private void OnDestroy()
        {
            pauseKey?.Dispose();
            clock.ReleaseAll();
        }
    }
}
