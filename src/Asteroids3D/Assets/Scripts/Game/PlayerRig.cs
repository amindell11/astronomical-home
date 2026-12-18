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
    /// Everything the interactive game puts into a session for the human: the player ship and its flight,
    /// the HUD, the pending loadout and the run recorders. Built once against the host's viewport and held
    /// for the whole session; sectors are swapped underneath it and take the player by injection. The ship,
    /// its input and the HUD stay parked from <see cref="Build"/>, and from each sector's unload, until
    /// <see cref="ApplyLoadout"/> unparks them, so the hangar never handles player presence. The host
    /// supplies the player-death behaviour. A host with no rig assigned has no player.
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

        public Ship Player { get; private set; }

        /// <summary>The hangar's pending selection; the ship takes it at <see cref="ApplyLoadout"/>.</summary>
        public ShipLoadout Loadout { get; private set; }

        public DamageLedger Ledger { get; } = new();
        public RunTally Tally { get; } = new();
        public SpawnLog Spawns { get; } = new();
        public DamageDealt Dealt { get; } = new();
        public ShieldRecovery Recovery { get; } = new();
        public HarpoonUsage HarpoonUsage { get; } = new();
        public LullModStack Mods { get; } = new();

        /// <summary>Null when presentation is off.</summary>
        public Overlay Overlay { get; private set; }

        /// <summary>The cameras screens draw through the canopy with; null when presentation is off.</summary>
        public ScreenCameras Screens { get; private set; }

        /// <summary>Null when the ship isn't player-flown.</summary>
        public IFlightInput FlightInput => Pilot ? Pilot.playerInput : null;

        private PlayerFlight Pilot => Player.Flight as PlayerFlight;

        private IUnitService units;
        private ObserverCam observer;
        private Action<ShipId, DamageInfo> onPlayerDeath;
        private SessionFrame frame;
        private CanopyProjection projection;
        private Camera minimapCamera;
        private CanopyPersonality personality;
        private Ship currentTemplate;

        /// <summary>Called once, before the first sector loads; leaves the player parked.</summary>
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

            Ledger.Bind(Player.Damage, units.ActiveRegistry);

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
            Player.Damage.OnDeath -= onPlayerDeath;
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
            if (Screens != null) Screens.WindowOpened -= TearForWindow;
            Screens = null;
            Overlay = null;
            Player = null;
            observer = null;
            units = null;
        }

        /// <summary>Withdraws the player between sectors; the inactive ship also silences its input.</summary>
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
        /// Starts a new run on the pending <see cref="Loadout"/>: a ship change rebuilds the whole player, a
        /// weapon change swaps mounts. Never called mid-sector; leaves the player live for the next load.
        /// </summary>
        public void ApplyLoadout()
        {
            Ledger.Clear();
            Tally.Reset();
            Spawns.Reset();
            Dealt.Reset();
            HarpoonUsage.Bind(null);
            HarpoonUsage.Reset();
            Recovery.Reset();
            Mods.Clear();

            // Swapped-in weapon mounts only wake on an active ship.
            Unpark();

            if (Loadout.Ship != currentTemplate)
            {
                Player.Damage.OnDeath -= onPlayerDeath;
                units.DespawnShip(Player);
                BuildPlayer(Loadout.Ship);
                Ledger.Bind(Player.Damage, units.ActiveRegistry);
            }

            Player.Reequip(Loadout.PrimaryWeapon, Loadout.SecondaryWeapon);
            HarpoonUsage.Bind(Player.Weapons ? Player.Weapons.Secondary as Harpoons : null);
            RebindShip();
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
            RebindShip();
        }

        /// <summary>Silences or restores the player's controls while a screen holds the run with the ship live.</summary>
        public void SetInputEnabled(bool enabled)
        {
            if (Player && Player.Flight) Player.Flight.enabled = enabled;
        }

        private void BuildPlayer(Ship template)
        {
            Player = units.SpawnShip(template, playerFlight, 0, frame.Place(playerSpawnPosition), GamePlane.Rotation,
                field: null);
            Player.tag = "Player";
            currentTemplate = template;
            Player.BindMods(Mods);
            Player.Damage.OnDeath += onPlayerDeath;

            if (!observer) return;

            observer.SetSubject(Player.transform, Player.Rigidbody, newHull: Player, newDamage: Player.Damage, newShake: Player.Shake);
            Player.Lock.LimitLockStartsTo(OnScreen);
            if (Pilot)
                Pilot.SetScreenToGamePlane(pos =>
                    GamePlane.ProjectOntoPlane(observer.Cam.ScreenToWorldPoint(pos))
                    + GamePlane.Origin);
        }

        private bool OnScreen(Vector3 world)
        {
            var view = observer.Cam.WorldToViewportPoint(world);
            return view.z > 0f && view.x is >= 0f and <= 1f && view.y is >= 0f and <= 1f;
        }

        // New mounts carry world-facing parts, such as the lock sensor, that the service wires.
        private void RebindShip()
        {
            units.WireShipDependencies(Player, field: null);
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
        private HudBinding BuildHudBinding() =>
            new(Player, Player.Damage, Player.Weapons ? Player.Weapons.ReadoutContext : null, Tally, Mods, Player,
                FlightInput, Player.Keystone.DisplayName, Player.Keystone.Icon);
    }
}
