using System;
using System.Collections;
using Cameras;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Damage;
using Loot;
using Substrate.Sectors;
using Substrate.Sessions;
using Substrate.Services.Units;
using Substrate.Services.Objectives;
using Game.Player;
using Game.Player.Recorders;
using Ships;
using Ships.Loadout;
using Ships.Command;
using Ships.Weapons;
using UI;
using UI.Projection;
using UI.Screens.Windows;
using UnityEngine;
using UnityEngine.Serialization;
using Ships.Registry;
using Substrate;
using Substrate.Sectors.Elements.Phases;

namespace Game
{
    /// <summary>
    /// Everything the interactive game puts into a session for the human: the player ship and its
    /// flight, the HUD (overlay, UI camera, minimap camera), the pending loadout, the damage
    /// ledger, run tally, spawn log, damage dealt, shield recovery and harpoon usage. Built
    /// <b>once</b> at session start against a viewport the host owns, and held for the whole session — sectors are swapped underneath it and reference the
    /// player by injection (<see cref="Sector.Initialize"/>), never building or clearing it. The
    /// player — ship, input and HUD — is parked (<see cref="Park"/>) from <see cref="Build"/> and
    /// from each sector's unload until <see cref="ApplyLoadout"/> unparks it at the end of the next
    /// hangar step, so the hangar never handles player presence. Pure mechanism with one exception, the
    /// HUD's first-run prompts at the first sector it enters: the host injects the player-death behavior
    /// via <see cref="Build"/> and the rig only wires it onto each player it builds. A host with no rig
    /// assigned has no player.
    /// </summary>
    public class PlayerRig : MonoBehaviour
    {
        [Header("Player")]
        [SerializeField] private Ship playerTemplate;
        [FormerlySerializedAs("playerCommander")]
        [SerializeField] private Flight playerFlight;
        [SerializeField] private Vector2 playerSpawnPosition = Vector2.zero;

        [Header("Camera")]
        [SerializeField] private CanopyProjection uiCamPrefab;
        [SerializeField] private Camera minimapCamPrefab;

        [Header("UI")]
        [SerializeField] private Overlay overlayPrefab;

        /// <summary>The persistent player ship, injected into each sector. Null until <see cref="Build"/>.</summary>
        public Ship Player { get; private set; }

        /// <summary>
        /// The player's pending module selection — seeded from the ship's authored build in
        /// <see cref="Build"/>, edited by the hangar, and installed by <see cref="ApplyLoadout"/> at
        /// each run's hangar step. Session-scoped; how session-scoped state should be owned across
        /// arenas is still an open question.
        /// </summary>
        public ShipLoadout Loadout { get; private set; }

        /// <summary>Per-life damage rows for the death recap; re-bound to each player the rig builds.</summary>
        public DamageLedger Ledger { get; } = new();

        /// <summary>Kills and time survived this run; the host stamps its clock, the loadout step resets it.</summary>
        public RunTally Tally { get; } = new();

        /// <summary>Every other ship spawned this run and its fate; reset with the tally at the loadout step.</summary>
        public SpawnLog Spawns { get; } = new();

        /// <summary>Damage the player dealt this run; reset with the tally at the loadout step.</summary>
        public DamageDealt Dealt { get; } = new();

        /// <summary>Shield regeneration for the open sector; reset with the tally at the loadout step.</summary>
        public ShieldRecovery Recovery { get; } = new();
        public HarpoonUsage HarpoonUsage { get; } = new();

        /// <summary>The run's lull picks; cleared at the loadout step, bound to each player the rig builds.</summary>
        public LullModStack Mods { get; } = new();

        /// <summary>The live HUD overlay this rig owns; null headless or before <see cref="Build"/>.</summary>
        public Overlay Overlay { get; private set; }

        /// <summary>The cameras screens draw through the canopy with; null headless or before Build.</summary>
        public ScreenCameras Screens { get; private set; }

        /// <summary>The player's flight controls as read this frame; null when the ship isn't player-flown.</summary>
        public IFlightInput FlightInput
        {
            get
            {
                var flight = Player.Flight as PlayerFlight;
                return flight ? flight.playerInput : null;
            }
        }

        // The session's unit service, captured at Build so the hangar can rebuild the player between runs.
        private IUnitService units;

        // The host's viewport, captured at Build so a rebuilt player can re-take the camera subject.
        private ObserverCam observer;

        // Host-supplied player-death behavior, stored at Build and wired onto every player the rig
        // builds (re-wired across RebuildPlayer). The rig owns no death policy — only this callback.
        private Action<ShipId, DamageInfo> onPlayerDeath;

        private SessionFrame frame;
        private CanopyProjection projection;
        private Camera minimapCamera;
        private CanopyPersonality personality;

        // The prefab the current Player instance was built from — a hangar ship change is detected
        // against this (the prefab is the archetype; see ShipLoadout.Ship).
        private Ship currentTemplate;

        /// <summary>
        /// Build the player and its HUD into the session's services, framed by the host's
        /// <paramref name="observer"/> with the overlay under its <paramref name="uiRoot"/>. Called
        /// once, before the first sector loads, and leaves the player parked. The ship is owned by
        /// the unit service and therefore cleared by the session's teardown; the overlay is the rig's
        /// own and goes in <see cref="Teardown"/>. The host-supplied <paramref name="onPlayerDeath"/> is stored and
        /// wired onto the player synchronously at spawn (before any yield), so a spawn-frame death
        /// already has a subscriber. <paramref name="isCloseUp"/> is observed by the objective banner.
        /// </summary>
        public IEnumerator Build(IUnitService units, IObjectiveService objectives, bool presentationEnabled,
            ObserverCam observer, Transform uiRoot, SessionFrame frame, Action<ShipId, DamageInfo> onPlayerDeath,
            Func<bool> isCloseUp = null)
        {
            this.units = units;
            this.observer = observer;
            this.frame = frame;
            this.onPlayerDeath = onPlayerDeath;

            Func<ShipId> currentPlayerId = () => Player ? Player.Id : ShipId.Invalid;
            Tally.Bind(units, currentPlayerId);
            Spawns.Bind(units, currentPlayerId);
            Dealt.Bind(units, currentPlayerId);
            BuildPlayer(playerTemplate);

            Ledger.Bind(Player.Damage, units.Registry);

            // Seed the pending loadout from the ship's authored build so an unedited hangar is a no-op.
            Loadout = new ShipLoadout(playerTemplate,
                Player.Weapons ? Player.Weapons.PrimaryMountPrefab : null,
                Player.Weapons ? Player.Weapons.SecondaryMountPrefab : null);

            // HUD/UI-cam/minimap are presentation: a headless/RL run builds no Canvas.
            if (presentationEnabled && observer && overlayPrefab && uiCamPrefab)
            {
                if (!minimapCamPrefab)
                    throw new InvalidOperationException($"PlayerRig on '{name}' needs a minimap camera for its HUD.");
                projection = Instantiate(uiCamPrefab, observer.transform);
                var uiCam = projection.Camera;

                Overlay = Instantiate(overlayPrefab, uiRoot);
                personality = CanopyPersonality.Create(gameObject, objectives, projection, () => Overlay.IsVisible);
                personality.Initialize(Player.Damage, Player.Shake);
                projection.Initialize(observer.Cam, personality.Observe);
                Screens = new ScreenCameras(uiCam, observer.Cam, projection);
                Screens.WindowOpened += TearForWindow;
                Overlay.ConfigureCameras(uiCam, observer.Cam, projection);
                Overlay.Initialize(BuildHudBinding());
                minimapCamera = Instantiate(minimapCamPrefab, observer.transform);
                Overlay.BindObjectives(objectives, observer.Cam, minimapCamera, units.ActiveRegistry.ActiveShips,
                    isCloseUp);
                Overlay.BindShips(units.ActiveRegistry.ActiveShips, observer.Cam);
            }

            Park();
            yield return null;
        }

        private void TearForWindow() => projection.Tear(projection.Profile.windowGlitch);

        public void Teardown()
        {
            // The service-owned ship outlives this call; parking stops its flight reading the cleared observer.
            Park();
            UnwirePlayerDeath();
            Ledger.Bind(null, null);
            Tally.Bind(null, null);
            Spawns.Bind(null, null);
            Dealt.Bind(null, null);
            HarpoonUsage.End();
            HarpoonUsage.Bind(null);
            if (Overlay)
                Destroy(Overlay.gameObject);
            if (projection)
                Destroy(projection.gameObject);
            if (personality)
                Destroy(personality);
            personality = null;
            projection = null;
            if (Screens != null) Screens.WindowOpened -= TearForWindow;
            Screens = null;
            Overlay = null;
            Player = null;
            observer = null;
            units = null;
        }

        /// <summary>
        /// Withdraw the player between sectors; deactivating the ship (death's state too) also
        /// silences its input.
        /// </summary>
        public void Park()
        {
            Player.gameObject.SetActive(false);
            if (!Overlay) return;
            Overlay.SetVisible(false);
            minimapCamera.enabled = false;
            Overlay.CommLine.Clear();
        }

        // A fire button held across the revive reads unpressed until pressed afresh (initialStateCheck off).
        private void Unpark()
        {
            Player.ResetShip();
            if (!Overlay) return;
            minimapCamera.enabled = true;
            Overlay.SetVisible(true);
        }

        /// <summary>
        /// Install the pending <see cref="Loadout"/> onto the persistent player ship. A weapon change
        /// is a mount swap (<see cref="Ship.Reequip"/>); a ship change is a whole-player rebuild
        /// (<see cref="RebuildPlayer"/>) followed by the weapon equip. Called at each run's
        /// hangar step — never mid-sector; leaves the player live for the next sector load.
        /// </summary>
        public void ApplyLoadout()
        {
            if (!Player || Loadout == null) return;

            // A new run starts here; the previous life's recap has already consumed the rows.
            Ledger.Clear();
            Tally.Reset();
            Spawns.Reset();
            Dealt.Reset();
            HarpoonUsage.Bind(null);
            HarpoonUsage.Reset();
            Recovery.Reset();
            Mods.Clear();

            // The player is always parked here. Unpark it before applying so swapped-in weapon mounts
            // instantiate active and Awake-wire; the subsequent LoadSector repositions and resets it anyway.
            Unpark();

            if (Loadout.Ship && Loadout.Ship != currentTemplate)
                RebuildPlayer(Loadout.Ship);

            Player.Reequip(Loadout.PrimaryWeapon, Loadout.SecondaryWeapon);
            HarpoonUsage.Bind(Player.Weapons ? Player.Weapons.Secondary as Harpoons : null);

            // Swapped-in weapon mounts carry world-facing parts (lock sensor) that the service
            // wired at spawn; ask it to re-wire (the player is never AI, so no field), then re-bind the HUD.
            units.WireShipDependencies(Player, field: null);
            RebindHud();
        }

        public void BeginSector(int sectorNumber)
        {
            Spawns.BeginSector();
            Dealt.BeginSector(sectorNumber);
        }

        private void Update()
        {
            // A parked player is inactive, so its shield clock stays frozen.
            if (!Player || !Player.gameObject.activeInHierarchy) return;
            Recovery.Tick(Player.Damage.Shield, Spawns.AnyOtherAlive(), Time.deltaTime);
        }

        /// <summary>Adds a lull pick to the run; the bound player applies it at once.</summary>
        public void PickMod(LullMod mod) => Mods.Add(mod);

        /// <summary>Mounts a sector-break pick mid-run; unlike <see cref="ApplyLoadout"/>, vitals, run clocks and hangar loadout stay.</summary>
        public void SwapWeapon(WeaponComponent weapon)
        {
            var weapons = Player.Weapons;
            var slot = WeaponsController.SlotFor(weapon);
            weapons.Reequip(slot == WeaponSlot.Primary ? weapon : weapons.PrimaryMountPrefab,
                slot == WeaponSlot.Secondary ? weapon : weapons.SecondaryMountPrefab);
            HarpoonUsage.Bind(weapons.Secondary as Harpoons);
            units.WireShipDependencies(Player, field: null);
            RebindHud();
        }

        /// <summary>Silences or restores the player's controls while a screen holds the run with the ship live.</summary>
        public void SetInputEnabled(bool enabled)
        {
            if (Player && Player.Flight) Player.Flight.enabled = enabled;
        }

        public void SetAssist(bool on)
        {
            var flight = Player.Flight as PlayerFlight;
            if (flight) flight.SetAssist(on);
        }

        /// <summary>
        /// Replace the persistent player with a fresh build of <paramref name="newTemplate"/>: despawn
        /// the old ship, re-run the standard player build/wiring (registry, camera subject, flight,
        /// screen-to-plane), and re-wire the injected death callback. The caller
        /// (<see cref="ApplyLoadout"/>) re-binds the HUD after the module equip that follows. Runs
        /// only in the between-run hangar gap, where no sector is loaded — the subsequent
        /// <c>LoadSector</c> injects and positions the new player as usual.
        /// </summary>
        private void RebuildPlayer(Ship newTemplate)
        {
            UnwirePlayerDeath();
            units.DespawnShip(Player);

            BuildPlayer(newTemplate);

            Ledger.Bind(Player.Damage, units.Registry);
        }

        // The death hook is wired here so a spawn-frame death already has a subscriber.
        private void BuildPlayer(Ship template)
        {
            // Player is team 0 by construction; only adopted enemies need a non-zero team.
            Player = units.SpawnShip(
                template,
                playerFlight,
                0,
                frame.Place(playerSpawnPosition),
                GamePlane.Rotation,
                field: null);
            Player.tag = "Player";
            currentTemplate = template;
            Player.BindMods(Mods);

            WirePlayerDeath();

            if (!observer) return;

            observer.SetSubject(Player.transform, Player.Rigidbody, newHull: Player, newDamage: Player.Damage, newShake: Player.Shake);
            Player.Lock.LimitLockStartsTo(OnScreen);
            var screenFlight = Player.Flight as PlayerFlight;
            if (screenFlight)
                screenFlight.SetScreenToGamePlane(pos =>
                    GamePlane.ProjectOntoPlane(observer.Cam.ScreenToWorldPoint(pos))
                    + GamePlane.Origin);
        }

        private bool OnScreen(Vector3 world)
        {
            var view = observer.Cam.WorldToViewportPoint(world);
            return view.z > 0f && view.x is >= 0f and <= 1f && view.y is >= 0f and <= 1f;
        }

        // The overlay instance persists across player rebuilds and loadout changes; re-Initialize
        // re-binds every widget (readout builder clears and regenerates; audio binders unsubscribe
        // their old source).
        private void RebindHud()
        {
            if (personality) personality.Initialize(Player.Damage, Player.Shake);
            if (Overlay)
                Overlay.Initialize(BuildHudBinding());
        }

        public void EnterSector(PhaseSpineModule phase)
        {
            Spawns.Watch(phase ? phase.Elite : null);
            if (personality) personality.EnterSector(phase);
            if (Overlay) Overlay.BindElite(phase ? phase.Elite : null);
        }

        // The HUD binds narrow read surfaces, never the Ship itself (see HudBinding).
        private HudBinding BuildHudBinding()
        {
            return new HudBinding(Player, Player.Damage, Player.Weapons ? Player.Weapons.ReadoutContext : null, Tally,
                Mods, Player, FlightInput, Player.Keystone.DisplayName, Player.Keystone.Icon);
        }

        private void WirePlayerDeath()
        {
            if (onPlayerDeath != null && Player && Player.Damage)
                Player.Damage.OnDeath += onPlayerDeath;
        }

        private void UnwirePlayerDeath()
        {
            if (onPlayerDeath != null && Player && Player.Damage)
                Player.Damage.OnDeath -= onPlayerDeath;
        }
    }
}
