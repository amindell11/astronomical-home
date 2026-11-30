using System;
using System.Collections;
using System.Linq;
using Substrate.Sectors;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Ships;
using UnityEngine;
using UnityEngine.SceneManagement;
using Substrate.Services.Units;
using Substrate.Services.Projectiles;
using Substrate.Services.Objectives;
using Substrate.Services.Locales;

namespace Substrate.Sessions
{
    /// <summary>
    /// One game session, orchestrating its own lifecycle over the substrate it is handed: it composes
    /// its services once, loads and unloads the profile's sectors any number of times, and
    /// tears everything down. It owns no player and no policy — a host (<c>GameHost</c> for the
    /// interactive game) paces these steps, owns the clock, hangar, death and restart, and hands the
    /// player it built to each load. The RL harness composes the same per-ship services
    /// through <see cref="ShipServices"/> and never drives a session. Presentation is read from the
    /// profile once, at construction. The session creates its own scene, builds its arena there and
    /// keeps it active until teardown, so an object created without a parent dies with the session;
    /// a <see cref="SessionSceneLease"/> on the owner unloads the scene if the owner dies first. The
    /// active scene is process-wide: with several sessions alive, the newest one's scene is active.
    /// </summary>
    public sealed class Session
    {
        private enum Phase { Created, Composed, Loaded, TornDown }

        private readonly Transform root;
        private readonly SessionSceneLease sceneLease;
        private Transform sectorRoot;
        private readonly UnitService units;
        private readonly ObjectiveService objectives;
        private LocaleService locale;
        private readonly SessionProfile profile;
        private readonly bool presentation;
        private Action<SectorResult> onSectorComplete;
        private Phase phase = Phase.Created;

        /// <summary>The in-plane frame this session's authored content is placed in.</summary>
        public SessionFrame Frame { get; }

        /// <summary>Unit registry owned by this session; null once torn down.</summary>
        public IUnitService Units { get; private set; }

        /// <summary>Projectile pool owned by this session; null once torn down.</summary>
        public IProjectileService Projectiles { get; private set; }

        /// <summary>Objective registry owned by this session; null once torn down.</summary>
        public IObjectiveService Objectives { get; private set; }

        public Sector ActiveSector { get; private set; }

        /// <summary>The locale the active sector shows; null headless or with no sector loaded.</summary>
        public LocaleSky ActiveLocale { get; private set; }

        public LocaleBackdropPair PrepareTravelBackdrop(LocaleSky destination, Transform parent)
        {
            Require(Phase.Loaded, nameof(PrepareTravelBackdrop));
            if (!presentation) throw new InvalidOperationException("Travel presentation requires a visible session.");
            return locale.PrepareBackdrop(destination, parent);
        }

        public Session(SessionProfile profile, GameObject owner, UnitService units, ObjectiveService objectives)
        {
            this.profile = profile ?? throw new ArgumentNullException(nameof(profile));
            if (!owner) throw new ArgumentNullException(nameof(owner));
            this.units = units ? units : throw new ArgumentNullException(nameof(units));
            this.objectives = objectives ? objectives : throw new ArgumentNullException(nameof(objectives));
            presentation = profile.presentation;
            RequireRows(profile);
            Frame = new SessionFrame(profile.offset);

            var previous = SceneManager.GetActiveScene();
            var scene = SceneManager.CreateScene($"Session {Guid.NewGuid():N}", new CreateSceneParameters(LocalPhysicsMode.None));
            SceneManager.SetActiveScene(scene);
            root = new GameObject("Arena").transform;
            sceneLease = SessionSceneLease.Attach(owner, scene, previous);
        }

        /// <summary>Compose the services — once; they persist across sector loads until <see cref="Teardown"/>. With presentation, shows the idle locale.</summary>
        public IEnumerator Compose()
        {
            Require(Phase.Created, nameof(Compose));

            // Placed at the frame offset before anything composes against the arena root.
            root.position = GamePlane.Origin + GamePlane.PlaneDirToWorld(Frame.Offset);

            sectorRoot = NewChild("Sector");
            Projectiles = ShipServices.Compose(units, root, NewChild("Transients"), presentation);
            Units = units;
            Objectives = objectives;

            if (presentation)
            {
                locale = new LocaleService(NewChild("Locale"), profile.idleLocale);
                locale.ShowIdle();
            }

            phase = Phase.Composed;
            yield break;
        }

        /// <summary>
        /// Load the profile's sector at <paramref name="index"/>, inject the host's hero into it, subscribe
        /// <paramref name="onSectorComplete"/> for the life of this load, and reset the hero to the
        /// sector's declared start. The hero is the main character the sector lays out around — the
        /// player today, possibly an AI; the sector side still names it the player. A Random row shows
        /// <paramref name="drawnLocale"/>, the locale its run drew; a named row shows its own; the sector reads
        /// the shown locale as its row's. A
        /// <paramref name="dealtFaction"/> replaces the row's faction. Every argument is optional: a
        /// headless session loads its first sector with none.
        /// </summary>
        public IEnumerator LoadSector(int index = 0, Ship hero = null, Action<SectorResult> onSectorComplete = null,
            LocaleSky drawnLocale = null, Faction dealtFaction = null)
        {
            Require(Phase.Composed, nameof(LoadSector));
            var sectors = profile.run ? profile.run.Sectors : Array.Empty<SectorEntry>();
            if (index < 0 || index >= sectors.Count)
                throw new InvalidOperationException($"No sector entry {index} in the session profile's run.");
            var entry = dealtFaction ? sectors[index].WithFaction(dealtFaction) : sectors[index];

            // Show the sector's locale before content builds; skipped headless, where a row may leave it unassigned.
            if (presentation)
            {
                var shown = entry.random ? drawnLocale : entry.locale;
                if (!shown)
                    throw new InvalidOperationException(
                        $"Row {index} is Random; a presented load shows the locale its run drew, and none was passed.");
                locale.Show(shown);
                ActiveLocale = shown;
                entry = entry.WithLocale(shown, entry.random);
            }

            // Inactive holder under the sector root: authored children Awake only after adoption wires them.
            var holder = new GameObject("SectorLoad") { hideFlags = HideFlags.HideAndDontSave };
            holder.SetActive(false);
            holder.transform.SetParent(sectorRoot, false);

            var sector = UnityEngine.Object.Instantiate(ResolvePrefab(entry), holder.transform);
            ActiveSector = sector;
            // Loaded from here: a sector completing inside its own Setup must already be unloadable.
            phase = Phase.Loaded;
            // Inject the host's session-lifetime references — the sector reads them, never builds or owns them.
            sector.Initialize(Units, Objectives, presentation, Frame, hero, entry, index);

            this.onSectorComplete = onSectorComplete;
            if (onSectorComplete != null)
                sector.OnSectorComplete += onSectorComplete;

            // The sector only DECLARES its start point; the session does the entry reset.
            // It must precede Setup: the obstacle field lays out and anchors against the placed hero.
            if (hero)
                Units.RespawnShip(hero.Id, sector.StartPoint, 0f);

            yield return sector.Setup();

            sector.transform.SetParent(sectorRoot, true);
            UnityEngine.Object.Destroy(holder);
        }

        /// <summary>Unload the sector (run its teardown phase, destroy its content) and, with presentation, return to the idle locale; the registries persist — pair with <see cref="LoadSector"/> for an episode reset.</summary>
        public IEnumerator UnloadSector()
        {
            Require(Phase.Loaded, nameof(UnloadSector));
            yield return UnloadContent();

            if (presentation)
                locale.ShowIdle();
        }

        public IEnumerator TransferSector(int index, Ship hero, Action<SectorResult> onComplete,
            LocaleSky drawnLocale = null, Faction dealtFaction = null)
        {
            Require(Phase.Loaded, nameof(TransferSector));
            yield return UnloadContent();
            yield return LoadSector(index, hero, onComplete, drawnLocale, dealtFaction);
        }

        private IEnumerator UnloadContent()
        {
            // Drop any queued player/NPC revives so a pending respawn cannot fire into the torn-down sector.
            Units.CancelPendingRespawns();
            // Old-sector transients must not survive into the next sector (they live under the session root, not the sector).
            Projectiles.ReturnAllToPool();

            yield return DestroyActiveSector(runTeardown: true);

            phase = Phase.Composed;
        }

        /// <summary>Session exit: drop the sector (without running its teardown phase) and wipe every registry.</summary>
        public IEnumerator Teardown()
        {
            if (phase is not (Phase.Composed or Phase.Loaded))
                throw new InvalidOperationException($"{nameof(Teardown)} requires a composed session; it is {phase}.");

            yield return DestroyActiveSector(runTeardown: false);

            if (presentation)
                locale.Clear();

            Projectiles.ReturnAllToPool();
            Units.Clear();
            Objectives.ClearAll();
            Projectiles = null;
            Units = null;
            Objectives = null;
            yield return sceneLease.Release();
            phase = Phase.TornDown;
        }

        private Transform NewChild(string name)
        {
            var child = new GameObject(name).transform;
            child.SetParent(root, false);
            return child;
        }

        private static void RequireRows(SessionProfile profile)
        {
            var run = profile.run;
            if (!run) return;
            for (var i = 0; i < run.Sectors.Count; i++)
            {
                var row = run.Sectors[i];
                var sectorPrefab = ResolvePrefab(row);
                if (row == null || !sectorPrefab)
                    throw new ArgumentException($"Row {i} of sector run '{run.name}' has no sector.", nameof(profile));
                try
                {
                    sectorPrefab.CheckRow(row);
                }
                catch (InvalidOperationException missing)
                {
                    throw new ArgumentException($"Row {i} of sector run '{run.name}': {missing.Message}", nameof(profile),
                        missing);
                }
                if (profile.presentation && !row.random && !row.locale)
                    throw new ArgumentException(
                        $"Row {i} of sector run '{run.name}' has no locale; a presented session shows one.", nameof(profile));
            }
            if (!profile.presentation) return;
            if (run.LocalePool.Any(pooled => !pooled))
                throw new ArgumentException($"Sector run '{run.name}' has an empty entry in its locale pool.",
                    nameof(profile));
            var randomRows = run.Sectors.Count(row => row.random);
            var drawable = run.DrawableLocales().Count;
            if (drawable < randomRows)
                throw new ArgumentException(
                    $"Sector run '{run.name}' can't give its {randomRows} Random rows a locale each without repeats: " +
                    $"its pool has {drawable} left after the locales named rows use.", nameof(profile));
        }

        private static Sector ResolvePrefab(SectorEntry row) =>
            row != null && row.faction && row.faction.sectorPrefab ? row.faction.sectorPrefab : row?.prefab;

        private void Require(Phase expected, string operation)
        {
            if (phase != expected)
                throw new InvalidOperationException($"{operation} requires the session to be {expected}; it is {phase}.");
        }

        private IEnumerator DestroyActiveSector(bool runTeardown)
        {
            var sector = ActiveSector;
            if (!sector) yield break;

            if (onSectorComplete != null)
                sector.OnSectorComplete -= onSectorComplete;
            onSectorComplete = null;

            if (runTeardown)
                yield return sector.Teardown();

            UnityEngine.Object.Destroy(sector.gameObject);
            ActiveSector = null;
            ActiveLocale = null;
        }
    }

    /// <summary>The in-plane frame a session's authored content is placed in: zero for the single-arena game, a per-arena offset for anything fanning sessions out across one plane.</summary>
    public readonly struct SessionFrame
    {
        public Vector2 Offset { get; }

        public SessionFrame(Vector2 offset) => Offset = offset;

        /// <summary>World position of an AUTHORED plane-space point. Live entity positions already carry the offset and round-trip through <see cref="GamePlane"/> instead.</summary>
        public Vector3 Place(Vector2 planePoint) => GamePlane.PlanePointToWorld(planePoint + Offset);
    }
}
