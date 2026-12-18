using Balance;
using System;
using System.Collections.Generic;
using Combat;
using Combat.Targeting;
using Combat.Tethers;
using Combat.Weapons;
using Combat.Weapons.Broadside;
using Loot;
using Ships.Command;
using Utils;
using Ships.Damage;
using Ships.Hitbox;
using Ships.Keystones;
using Ships.Loadout;
using Ships.Mods;
using Ships.Movement;
using Ships.Presentation;
using Ships.Weapons;
using Movement;
using UnityEngine;
using Ships.Registry;
using Ships.Status;
using Substrate.Services.Projectiles;
using Cameras.Shake;

namespace Ships
{
    [RequireComponent(typeof(MovementController))]
    [RequireComponent(typeof(DamageController))]
    [DefaultExecutionOrder(-90)]
    public class Ship : MonoBehaviour, ITargetable, IShipStatus, IShooter, IJumpDrive, IRockMods
    {
        [Header("Chassis")]
        [Tooltip("Ship mass (kg). Drives momentum and the physics inertia tensor.")]
        [Stat] public float mass = 800f;

        [Tooltip("Lives before the ship is permanently destroyed.")]
        [Stat] public int startingLives = 1;

        [Tooltip("Hull hit points.")]
        [Stat] public float maxHealth = 100f;

        [Tooltip("Maximum roll (bank) angle, in degrees, entered while turning.")]
        [Stat] public float maxBankAngle = 35f;

        [Tooltip("Multiplier on the duration of ion stalls received by this hull, before repeat diminishing returns.")]
        [Stat, SerializeField, Min(0.01f)] private float stallDurationScale = 1f;

        [Header("Modules")]
        [Tooltip("Engine module: movement/handling stats. Required for a mobile ship.")]
        [Stat] public EngineModule engine;

        [Tooltip("Shield module: shield capacity/regen. Null → the ship carries no shield.")]
        [Stat] public ShieldModule shield;

        [Tooltip("The hull's weapons controller, wired on the prefab so the prefab asset reaches its mounts. " +
                 "Null → the ship is unarmed.")]
        [Stat, SerializeField] private WeaponsController weapons;

        [Tooltip("Optional port and starboard flank battery kit prefab, instantiated on the ship. Leave empty on hulls that have no broadside.")]
        [SerializeField] private BroadsideBattery broadside;

        [Tooltip("The ship's keystone kit prefab: its locked ability, instantiated on the ship. Required.")]
        [Stat, SerializeField] private Keystone keystone;

        [Header("Visuals")]
        [Tooltip("The ship's visual rig, wired on the prefab so the prefab asset reaches its hull without a lookup. " +
                 "Null → the ship has no visuals.")]
        [SerializeField] private ShipVisualRig visualRig;

        [Tooltip("Shown below the hull name in the hangar. Keep the description within two lines at console size.")]
        [SerializeField, TextArea(1, 2)] private string hangarDescription;

        [Tooltip("Shown under the keystone's name in the hangar. Describe the ability in two lines or fewer.")]
        [SerializeField, TextArea(1, 2)] private string hangarKeystoneDescription;

        [Header("Passives")]
        [Stat, SerializeField] private Backstab backstab = new();

        [Stat, SerializeField] private ShrapnelRocks shrapnelRocks = new();

        [Stat, SerializeField] private Headstrong headstrong = new();

        [Stat, SerializeField] private Turret turret = new();

        [Stat, SerializeField] private LieInWait lieInWait = new();

        [Stat, SerializeField] private DuckAndLoad duckAndLoad = new();

        [Header("Collision")]
        [Tooltip("Multiplier on the ShipBody sphere radius for player-piloted ships, tightening gap clearance without shrinking asteroid cover for projectiles. Unitless. Sensible range is 0.6 to 1.1. Raising it widens the player's bumper toward the visual hull. Lowering it lets the player thread narrower rock gaps.")]
        [Stat, SerializeField, Min(0.1f)] private float playerBumperScale = 0.88f;

        [Tooltip("Multiplier on the ShipBody sphere radius for non-player ships. Unitless. Sensible range is 0.9 to 1.8. At 1.0 enemies keep their authored bumper while the player's tighter scale gives a gap-clearance edge; raising it makes enemies snag wider gaps.")]
        [Stat, SerializeField, Min(0.1f)] private float enemyBumperScale = 1f;

        [Tooltip("Gentle deceleration, in units per second squared, applied via AddForce while an outer wing hull overlaps an asteroid without hitting the inner bumper. Sensible range is 0 to 12. Raising it slows scrapes harder. Lowering it makes them purely cosmetic.")]
        [Stat, SerializeField, Min(0f)] private float wingtipScrapeDecel = 4f;

        [Tooltip("Minimum seconds between outer wingtip scrape spark and audio pulses on the same ship. Sensible range is 0.05 to 0.4. Lowering it emits denser sparks. Raising it spaces pulses out.")]
        [SerializeField, Min(0.02f)] private float wingtipScrapeEffectInterval = 0.12f;

        public float StallDurationScale => stallDurationScale;

        public EngineModule Engine => engine;

        /// <summary>Null if the ship carries no shield.</summary>
        public ShieldModule Shield => shield;

        /// <summary>Null if the ship has no visual rig.</summary>
        public ShipVisualRig VisualRig => visualRig;

        public Keystone KeystonePrefab => keystone;

        public BroadsideBattery BroadsidePrefab => broadside;

        public string HangarDescription => hangarDescription;
        public string HangarKeystoneDescription => hangarKeystoneDescription;

        public Backstab Backstab => backstab;

        public ShrapnelRocks ShrapnelRocks => shrapnelRocks;

        public Headstrong Headstrong => headstrong;

        public Turret Turret => turret;

        public LieInWait LieInWait => lieInWait;

        public DuckAndLoad DuckAndLoad => duckAndLoad;

        public bool CountsForLieInWait(Collider rock) => lieInWait.Held && lieInWait.IsHeavy(rock.attachedRigidbody, Rigidbody.mass);

        public bool CountsForOrbit(Collider rock) => Keystone && Keystone.CountsForOrbit(rock);

        public float LieInWaitReach => lieInWait.ContactGap;

        public float OrbitReach => Keystone ? Keystone.OrbitReach : 0f;

        /// <summary>The live kit instance; null until Awake, or when the prefab carries none.</summary>
        public Keystone Keystone { get; private set; }

        public ResolvedShipStats Stats { get; private set; }

        [Header("Team Settings")]
        [Tooltip("Team number for this ship. Ships with the same team number are considered friendly.")]
        public int teamNumber;

        public KinematicsPoller KinematicsPoller { get; private set; }
        public Flight Flight { get; private set; }
        public MovementController Movement { get; private set; }
        public DamageController Damage { get; private set; }
        internal BankHitbox BankHitbox { get; private set; }

        /// <summary>Null if the ship is unarmed.</summary>
        public WeaponsController Weapons => weapons;

        /// <summary>The live broadside battery instance; null until Awake, or when the prefab carries none.</summary>
        public BroadsideBattery Broadside { get; private set; }

        /// <summary>Null if no mounted weapon carries a sensor; reads through the weapons controller so it stays current across reequips.</summary>
        public LockOnSensor Targeting => Weapons ? Weapons.Sensor : null;

        public Rigidbody Rigidbody { get; private set; }
        public ShipId Id { get; private set; }
        public int DecisionSeed { get; private set; }
        public Collider[] Colliders {get; private set;}
        public IReadOnlyList<Collider> Hulls => hulls;
        public Dynamics Dynamics => Keystone
            ? baseDynamics.Scaled(Keystone.SpeedScale, Keystone.ThrustScale, Keystone.ManeuverabilityScale)
            : baseDynamics;

        private Dynamics baseDynamics;
        public Transform TargetPoint => transform;
        public LockChannel Lock { get; } = new LockChannel();
        public ShakeChannel Shake { get; } = new ShakeChannel();
        public WordChannel Words { get; } = new WordChannel();
        public CollisionChannel Collisions { get; } = new CollisionChannel();
        public StatusEffects Status { get; } = new StatusEffects();
        public TetherChannel Tethers { get; } = new TetherChannel();

        /// <summary>The held passive mods, which ship-level consumers read.</summary>
        public HeldBehaviours Behaviours { get; } = new HeldBehaviours();
        public event Action JumpRequested;
        public Vector3 Velocity => Movement ? Movement.Kinematics.WorldVel : Vector3.zero;
        public Rigidbody Body => Rigidbody;
        public float ShotDamageScale => Keystone ? Keystone.ShotDamageScale : 1f;
        public virtual float ClaimShotDamageScale(float baseDamage) => Keystone ? Keystone.ClaimShotDamageScale(baseDamage) : 1f;
        public Word? ShotWord => Keystone ? Keystone.ShotWord : null;
        public float RecoveryScale => duckAndLoad.RecoveryScale(Lock, Time.time);
        bool IShooter.UsesAimTrim => Flight && Flight.IsPlayer;
        float IShooter.AimTrimShipRadius => Stats != null ? Stats.shipRadius : 0f;

        Transform IShipStatus.Transform => transform;
        void IJumpDrive.RequestJump() => JumpRequested?.Invoke();
        public Kinematics Kinematics => Movement ? Movement.Kinematics : default;
        public float HealthPct => Damage ? Damage.Health.Pct : 1f;
        public float ShieldPct => Damage ? Damage.Shield.Pct : 1f;
        public bool BoostAvailable => Keystone && Keystone.Ready;
        public bool CanKeystone => Status.CanKeystone;
        public bool KeystoneTakesPress => Keystone && Keystone.TakesPress;
        public bool KeystoneFollowUpOpen => Keystone && Keystone.FollowUpOpen;
        public int KeystoneCharges => Keystone ? Keystone.Charges : 1;
        public float BoostCooldownRemaining => Keystone ? Keystone.CooldownRemaining : 0f;
        public float BoostCooldownPct => Keystone ? Keystone.CooldownPct : 0f;
        public float MaxSpeed => Stats != null ? Stats.maxSpeed : 0f;
        public float MaxYawRate => Stats != null ? Stats.maxYawRate * (Keystone ? Keystone.ManeuverabilityScale : 1f) : 0f;
        public IReadOnlyList<ITrackingMissile> TrackingMissiles => Lock.Trackers;
        public IReadOnlyList<Tether> LiveTethers => Tethers.Live;

        /// <summary>Collision radius derived from collider bounds in <see cref="Initialize"/>; 1 until then.</summary>
        public float ShipRadius => Stats?.shipRadius ?? 1f;

        internal float BodyBumperRadius => bodyBumper ? bodyBumper.radius : 0f;

        private bool isInitialized = false;
        private Collider[] hulls;
        private SphereCollider bodyBumper;
        private float baseBodyBumperRadius;
        private float lastWingtipScrapeAt = float.NegativeInfinity;
        private readonly HashSet<Rigidbody> struckBodies = new();
        private IProjectileService projectiles;
        private LullModStack mods;

        protected virtual void Awake()
        {
            Id = new ShipId(GetInstanceID());
            KinematicsPoller = GetComponent<KinematicsPoller>();
            Movement         = GetComponent<MovementController>();
            Damage           = GetComponent<DamageController>();
            BankHitbox       = GetComponent<BankHitbox>();
            Colliders        = GetComponentsInChildren<Collider>();
            hulls            = Array.FindAll(Colliders, c => !c.isTrigger && c.gameObject.layer == Substrate.LayerIds.Ship);
            Rigidbody        = GetComponent<Rigidbody>();
            var shipBody = LayerMask.NameToLayer("ShipBody");
            for (var i = 0; i < Colliders.Length; i++)
            {
                var sphere = Colliders[i] as SphereCollider;
                if (!sphere || sphere.isTrigger || sphere.gameObject.layer != shipBody)
                    continue;
                bodyBumper = sphere;
                baseBodyBumperRadius = bodyBumper.radius;
                break;
            }

            if (!weapons) weapons = GetComponent<WeaponsController>();
            if (broadside) Broadside = Instantiate(broadside, transform);
            if (keystone) Keystone = Instantiate(keystone, transform);
            if (weapons) weapons.Initialize(() => Kinematics, Status, turret, Keystone);
            Behaviours.Changed += ReadPassives;
        }

        private void ReadPassives()
        {
            backstab.Read(Behaviours);
            shrapnelRocks.Read(Behaviours);
            headstrong.Read(Behaviours);
            turret.Read(Behaviours);
            lieInWait.Read(Behaviours);
            duckAndLoad.Read(Behaviours);
        }

        private void OnEnable() => PopulateSettings();

        private void OnDisable() => Unsubscribe();

        private void PopulateSettings()
        {
            Resolve();
            Movement?.PopulateSettings(Stats);
            Damage?.PopulateSettings(Stats);
            Subscribe();
        }

        // Only Initialize derives the radius from geometry, so every resolve carries it forward.
        private void Resolve()
        {
            var radius = Stats?.shipRadius ?? 1f;
            Stats = ResolvedShipStats.Resolve(this, engine, shield, mods?.ForShip() ?? ShipMods.None);
            Stats.shipRadius = radius;
            turret.Scale(Stats);
        }

        /// <summary>Authored stats, without run mods or instantiating; shipRadius stays default until <see cref="Initialize"/> derives it from live colliders.</summary>
        public ResolvedShipStats ResolveStats() => ResolvedShipStats.Resolve(this, engine, shield);

        /// <summary>The run's lull mods bound by <see cref="BindMods"/>; null for a ship that carries none.</summary>
        public LullModStack Mods => mods;

        /// <summary>Binds the run's lull mods once; every change re-applies them, keeping the vitals' fractions.</summary>
        public void BindMods(LullModStack stack)
        {
            if (mods != null)
                throw new InvalidOperationException($"Ship '{name}' already has its run mods bound; a ship binds once.");
            mods = stack;
            mods.Changed += OnModsChanged;
            OnModsChanged();
        }

        private void OnModsChanged()
        {
            if (Weapons) Weapons.SetMods(mods, mod => mod.Fits(this));
            HandKeystoneMods();
            Behaviours.Set(mods.Behaviours(mod => mod.LandsOnShip));
            ReResolve(Vitals.Rescale);
        }

        // A combo key fits only while its weapon is carried too, so a weapon swap re-hands the kit's keys.
        private void HandKeystoneMods()
        {
            if (Keystone) Keystone.Behaviours.Set(mods.Behaviours(mod => mod.LandsOn(keystone) && mod.Fits(this)));
        }

        private void OnDestroy()
        {
            if (mods != null) mods.Changed -= OnModsChanged;
        }

        /// <summary>Between-run weapon swap (null mounts are valid) that refills vitals; callers re-run <c>IUnitService.WireShipDependencies</c> for lock sensors.</summary>
        public void Reequip(WeaponComponent newPrimaryWeapon, WeaponComponent newSecondaryWeapon)
        {
            if (Weapons)
                Weapons.Reequip(newPrimaryWeapon, newSecondaryWeapon);
            if (mods != null) HandKeystoneMods();

            if (!isInitialized) return;

            ReResolve(Vitals.Refill);
        }

        // Keep for live inspector tuning, Rescale for a lull pick, Refill for a hangar equip.
        private enum Vitals { Keep, Rescale, Refill }

        private void ReResolve(Vitals vitals)
        {
            Resolve();
            if (Movement) Movement.PopulateSettings(Stats);
            if (Damage && vitals == Vitals.Refill) Damage.PopulateSettings(Stats);
            if (Damage && vitals == Vitals.Rescale) Damage.Rescale(Stats);
            if (isInitialized)
                baseDynamics = Stats.BuildDynamics(Rigidbody ? Rigidbody.inertiaTensor.z : 0f);
        }

        private void OnSettingsChanged() => ReResolve(Vitals.Keep);

        private EngineModule subEngine;
        private ShieldModule subShield;

        private void Subscribe()
        {
            Unsubscribe();
            subEngine = engine;
            subShield = shield;
            if (subEngine) subEngine.onChanged.AddListener(OnSettingsChanged);
            if (subShield) subShield.onChanged.AddListener(OnSettingsChanged);
        }

        private void Unsubscribe()
        {
            if (subEngine) subEngine.onChanged.RemoveListener(OnSettingsChanged);
            if (subShield) subShield.onChanged.RemoveListener(OnSettingsChanged);
            subEngine = null;
            subShield = null;
        }

        /// <summary>The registry may be null only for a ship that never arms a flight (unarmed or flight-less); arming demands it.</summary>
        public virtual void Initialize(int team, int decisionSeed, IProjectileService projectiles)
        {
            if (isInitialized) return;
            if (!keystone)
                throw new InvalidOperationException($"Ship '{name}' has no keystone: every ship carries a keystone kit prefab.");
            teamNumber = team;
            DecisionSeed = decisionSeed;
            this.projectiles = projectiles;
            if (Broadside) Broadside.Initialize(this, projectiles);
            Resolve();
            Movement.Initialize(Stats, ()=>KinematicsPoller.Kinematics, Keystone, Weapons, Status);
            Damage.Initialize(Keystone);
            Damage.OnBlocked += Keystone.NotifyBlocked;
            Damage.OnDamaged += Keystone.NotifyDamaged;
            Damage.OnEffectBlocked += Keystone.NotifyEffectBlocked;
            Keystone.Popped += Words.Raise;
            if (Weapons) Weapons.Fired += Keystone.NotifyFired;
            if (Weapons) Weapons.Fired += lieInWait.NotifyFired;
            var blink = Keystone as Keystones.Kits.Blink;
            if (blink && Weapons) blink.Arrived += position => Weapons.NotifyKeystoneArrived(position, projectiles);
            Damage?.PopulateSettings(Stats);
            Subscribe();

            // Collider bounds must reflect authored root scale before deriving radius.
            Physics.SyncTransforms();

            // Consumers wired straight after spawn read the snapshot before the poller's first FixedUpdate.
            KinematicsPoller.Poll();

            if (Rigidbody && Rigidbody.automaticInertiaTensor) Rigidbody.ResetInertiaTensor();

            Stats.shipRadius = DeriveShipRadius();
            Keystone.Initialize(new KeystoneHost(this, Rigidbody, Stats.shipRadius, Lock, this, projectiles));

            baseDynamics = Stats.BuildDynamics(Rigidbody ? Rigidbody.inertiaTensor.z : 0f);

            if (Damage)
                Damage.OnDeath += (_, _) => HandleShipDeath();

            isInitialized = true;
            if (Flight) Flight.Initialize(BuildShipControl());
            ApplyBumperScale();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (!isInitialized) return;
            var contact = collision.GetContact(0);
            var relative = collision.relativeVelocity;
            var closing = relative.sqrMagnitude > 1e-6f ? Mathf.Abs(Vector3.Dot(relative.normalized, contact.normal)) : 0f;
            Keystone.OnContact(new KeystoneContact(Id, Rigidbody.mass, Rigidbody.linearVelocity,
                collision.collider, collision.rigidbody, contact.point, closing, relative.magnitude));

            var ram = Keystone as Ships.Keystones.Kits.RamDash;
            if (ram && ram.RamLive) return;
            if (!global::Damage.DamageableColliders.TryGet(collision.collider, out var struck)
                || struck is not Asteroids.AsteroidDamage) return;

            var energy = 0.5f * collision.impulse.magnitude * relative.magnitude;
            if (energy <= 0f)
            {
                var closingSpeed = relative.magnitude * closing;
                var otherMass = collision.rigidbody && !collision.rigidbody.isKinematic
                    ? collision.rigidbody.mass : float.PositiveInfinity;
                var reducedMass = float.IsPositiveInfinity(otherMass)
                    ? Rigidbody.mass : Rigidbody.mass * otherMass / (Rigidbody.mass + otherMass);
                energy = 0.5f * reducedMass * closingSpeed * closingSpeed;
            }

            Collisions.Raise(new ShipCollision(contact.point, energy));
        }

        private void FixedUpdate()
        {
            Status.Tick(Time.fixedDeltaTime);
            if (isInitialized && lieInWait.Held)
                lieInWait.Step(Time.fixedDeltaTime, transform.position, ShipRadius, Rigidbody.mass, Kinematics.vel,
                    Movement.CurrentCommand, Lock);
            if (isInitialized && Keystone && Keystone.ContactsByHull)
                ReportHullContacts();
            if (isInitialized && hulls != null && hulls.Length > 0 && Rigidbody && !Rigidbody.isKinematic
                && !(Keystone && Keystone.PassesRocks))
                CheckWingtipScrape();
        }

        private void CheckWingtipScrape()
        {
            var ram = Keystone as Ships.Keystones.Kits.RamDash;
            if (ram && ram.RamLive) return;

            var vel = Rigidbody.linearVelocity;
            var speed = vel.magnitude;
            if (speed <= 1.5f) return;

            var overlaps = PhysicsBuffers.GetColliderBuffer();
            for (var h = 0; h < hulls.Length; h++)
            {
                var hull = hulls[h];
                if (!hull || !hull.enabled) continue;

                var bounds = hull.bounds;
                var count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, overlaps, Quaternion.identity,
                    1 << Substrate.LayerIds.Asteroid, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < count; i++)
                {
                    var rock = overlaps[i];
                    if (!rock || rock.isTrigger) continue;
                    if (!Physics.ComputePenetration(hull, hull.transform.position, hull.transform.rotation,
                            rock, rock.transform.position, rock.transform.rotation, out var separationDir, out _))
                        continue;
                    if (bodyBumper && Physics.ComputePenetration(bodyBumper, bodyBumper.transform.position,
                            bodyBumper.transform.rotation, rock, rock.transform.position, rock.transform.rotation,
                            out _, out _))
                        continue;

                    if (wingtipScrapeDecel > 0f)
                        Rigidbody.AddForce(-(vel / speed) * (Rigidbody.mass * wingtipScrapeDecel), ForceMode.Force);
                    if (Time.fixedTime - lastWingtipScrapeAt >= wingtipScrapeEffectInterval)
                    {
                        lastWingtipScrapeAt = Time.fixedTime;
                        var meshRock = rock as MeshCollider;
                        var point = meshRock && !meshRock.convex
                            ? hull.ClosestPoint(bounds.center - separationDir * (bounds.extents.magnitude + 1f))
                            : rock.ClosestPoint(bounds.center);
                        var scrapeEnergy = Mathf.Clamp(speed * 200f, 1600f, 8000f);
                        Collisions.Raise(new ShipCollision(point, scrapeEnergy, isScrape: true));
                    }

                    return;
                }
            }
        }

        // Ship-to-ship physics only meets at the ShipBody bumpers, which sit inside the hulls.
        private void ReportHullContacts()
        {
            var overlaps = PhysicsBuffers.GetColliderBuffer();
            struckBodies.Clear();
            foreach (var hull in hulls)
            {
                var bounds = hull.bounds;
                var count = Physics.OverlapBoxNonAlloc(bounds.center, bounds.extents, overlaps, Quaternion.identity,
                    1 << Substrate.LayerIds.Ship, QueryTriggerInteraction.Ignore);
                for (var i = 0; i < count; i++)
                {
                    var other = overlaps[i];
                    var body = other.attachedRigidbody;
                    if (body == Rigidbody) continue;
                    if (!Physics.ComputePenetration(hull, hull.transform.position, hull.transform.rotation,
                            other, other.transform.position, other.transform.rotation, out var normal, out _))
                        continue;
                    var relative = (body ? body.linearVelocity : Vector3.zero) - Rigidbody.linearVelocity;
                    var closing = relative.sqrMagnitude > 1e-6f ? Mathf.Abs(Vector3.Dot(relative.normalized, normal)) : 0f;
                    var collisionDelta = body && struckBodies.Add(body)
                        ? Collide(body, Vector3.ProjectOnPlane(normal, Substrate.GamePlane.Normal).normalized) : Vector3.zero;
                    Keystone.OnContact(new KeystoneContact(Id, Rigidbody.mass, Rigidbody.linearVelocity,
                        other, body, other.ClosestPoint(Rigidbody.worldCenterOfMass), closing, relative.magnitude, collisionDelta));
                }
            }
        }

        // The bumpers would have met a step later; land that collision here so the knockback isn't
        // followed by the rammer catching the target and pushing it along.
        private Vector3 Collide(Rigidbody other, Vector3 normal)
        {
            var closing = Vector3.Dot(Rigidbody.linearVelocity - other.linearVelocity, normal);
            if (closing >= 0f) return Vector3.zero;
            var impulse = -closing * Rigidbody.mass * other.mass / (Rigidbody.mass + other.mass) * normal;
            Rigidbody.AddForce(impulse, ForceMode.Impulse);
            other.AddForce(-impulse, ForceMode.Impulse);
            return impulse / Rigidbody.mass;
        }

        // Extents-magnitude × 0.5 mirrors the single-collider radius convention in AI.Scout.
        private float DeriveShipRadius()
        {
            if (Colliders == null || Colliders.Length == 0)
                return Stats?.shipRadius ?? 1f;

            var bounds = Colliders[0].bounds;
            for (var i = 1; i < Colliders.Length; i++)
                bounds.Encapsulate(Colliders[i].bounds);
            return bounds.extents.magnitude * 0.5f;
        }

        private ShipControl BuildShipControl() =>
            Weapons
                ? new(this, Movement, new SeedScope(DecisionSeed), Weapons.Context, Weapons.Arm(projectiles), Keystone, jump: this)
                : new(this, Movement, new SeedScope(DecisionSeed), keystone: Keystone, jump: this);

        private void SetFlight(Flight flight)
        {
            Flight = flight;
            if (isInitialized && Flight != null)
                Flight.Initialize(BuildShipControl());
            if (isInitialized)
                ApplyBumperScale();
        }

        private void ApplyBumperScale()
        {
            if (!bodyBumper || !Flight) return;
            bodyBumper.radius = baseBodyBumperRadius * (Flight.IsPlayer ? playerBumperScale : enemyBumperScale);
        }

        public void AddFlight(Flight flightPrefab)
        {
            if (!flightPrefab) return;
            if (Flight != null) throw new Exception("Flight already set");
            var instance = Instantiate(flightPrefab, transform);
            SetFlight(instance);
        }

        public void AdoptFlight(Flight flight)
        {
            if (!flight) return;
            if (Flight != null) throw new Exception("Flight already set");
            SetFlight(flight);
        }


        protected virtual void HandleShipDeath()
        {
            if (Broadside) Broadside.ResetBattery();
            Weapons?.OnShipDeath();
            Lock.RaiseReleased();
            gameObject.SetActive(false);
        }

        public virtual void ResetShip()
        {
            lastWingtipScrapeAt = float.NegativeInfinity;
            if (Broadside) Broadside.ResetBattery();
            Weapons?.ResetSystem();
            Movement.ResetMovement();
            Keystone.ResetKeystone();
            lieInWait.Reset(Lock);
            Status.Clear();
            Damage.ResetDamageState();
            KinematicsPoller?.Poll();
            gameObject.SetActive(true);
        }
    }
}
