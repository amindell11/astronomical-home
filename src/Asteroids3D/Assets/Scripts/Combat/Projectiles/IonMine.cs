using Balance;
using System;
using Damage;
using UnityEngine;
using Utils;
using Substrate;

namespace Combat.Projectiles
{
    /// <summary>
    /// Slides out behind the carrier and settles as it arms, then goes off on an enemy in proximity
    /// or at the fuse. The detonation stalls enemy ships and kills their ordnance. Virus and the
    /// Static field share the stall. The field kills ordnance that enters it.
    /// Design: arc #1775.
    /// </summary>
    public class IonMine : Projectile<IonMine>, IDamageable, ITransientSpawner, IDetonating
    {
        [Header("Drop")]
        [Tooltip("Distance from the hull's rear to where the mine settles.")]
        [Stat, SerializeField, Min(0f)] private float dropGap = 1.5f;

        [Header("Fuse")]
        [Tooltip("Seconds after the drop before proximity can set the mine off. The fuse does not wait.")]
        [Stat, SerializeField, Min(0f)] private float armingTime = 0.5f;
        [Tooltip("Seconds from the drop until the mine goes off, armed or not.")]
        [Stat, SerializeField, Min(0.01f)] private float fuseTime = 4f;
        [Tooltip("An armed mine goes off when an enemy ship comes within this distance.")]
        [Stat, SerializeField, Min(0f)] private float proximityRadius = 4f;

        [Header("Blast")]
        [Stat, SerializeField] private IonBlast blastPrefab;

        [Header("Mods")]
        [Stat, SerializeField] private IonVirus virusPrefab;
        [Stat, SerializeField] private IonStaticField fieldPrefab;

        private bool detonated;
        private int carrierTeam;
        private Ships.Ship carrier;
        private float sinceLaunch;
        private bool carryVirus;
        private bool carryField;
        private Vector3 slideHeading;
        private float launchSpeed;

        // Never deals damage; the blast only stalls.
        protected override DamageKind Kind => DamageKind.ConcussionWave;

        public IonBlast BlastPrefab => blastPrefab;
        public IonVirus VirusPrefab => virusPrefab;
        public IonStaticField FieldPrefab => fieldPrefab;
        internal float DropGap => dropGap;
        internal float ArmingTime => armingTime;
        internal float FuseTime => fuseTime;
        internal float ProximityRadius => proximityRadius;
        internal float SinceLaunch => sinceLaunch;
        internal bool Armed => sinceLaunch >= armingTime;
        internal Vector3 SlideHeading => slideHeading;

        public event Action<MonoBehaviour, Action> Spawned;
        public event Action<Vector3> OnDetonated;

        protected override void Awake()
        {
            base.Awake();
            if (!virusPrefab)
                throw new InvalidOperationException("An ion mine needs its virus.");
            if (!fieldPrefab)
                throw new InvalidOperationException("An ion mine needs its static field.");
            SimplePool<IonBlast>.Warm(blastPrefab);
            SimplePool<IonVirus>.Warm(virusPrefab);
            SimplePool<IonStaticField>.Warm(fieldPrefab);
            DamageableColliders.Register(this, GetComponentsInChildren<Collider>(true));
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        public void Carry(bool virus, bool staticField)
        {
            carryVirus = virus;
            carryField = staticField;
        }

        public override void Launch(Vector3 direction, Vector3 targetPoint)
        {
            carrier = AttackerShip;
            if (!carrier)
                throw new InvalidOperationException("An ion mine drops behind a ship.");
            carrierTeam = carrier.teamNumber;
            // The hull's heading, not the muzzle's: a turret mount aims the muzzle at the cursor.
            slideHeading = -Vector3.ProjectOnPlane(carrier.transform.up, GamePlane.Normal).normalized;
            var along = carrier.ShipRadius + (armingTime <= 0f ? dropGap : 0f);
            var at = GamePlane.WorldPointOnPlane(carrier.transform.position + slideHeading * along);
            transform.position = at;
            rb.position = at;
            launchSpeed = armingTime <= 0f ? 0f : 2f * dropGap / armingTime;
            rb.linearVelocity = slideHeading * launchSpeed;
            base.Launch(direction, targetPoint);
        }

        // Shots and concussion waves leave it; an enemy ion blast kills it.
        internal override bool StruckByFire => false;

        public float TakeDamage(in DamageInfo hit) => 0f;

        protected override void FixedUpdate()
        {
            if (StepDead()) return;

            var wasArmed = Armed;
            sinceLaunch += Time.fixedDeltaTime;
            if (sinceLaunch >= fuseTime || Armed && EnemyInProximity())
            {
                Detonate();
                return;
            }

            if (!wasArmed && Armed) rb.linearVelocity = Vector3.zero;

            base.FixedUpdate();

            if (!Armed && launchSpeed > 0f)
                rb.AddForce(-slideHeading * launchSpeed / armingTime, ForceMode.Acceleration);
        }

        private bool EnemyInProximity()
        {
            var buffer = PhysicsBuffers.GetColliderBuffer();
            var hitCount = Physics.OverlapSphereNonAlloc(transform.position, proximityRadius, buffer,
                1 << LayerIds.Ship, QueryTriggerInteraction.Ignore);
            for (var i = 0; i < hitCount; i++)
                if (IonStallLedger.TryEnemy(buffer[i], carrierTeam, out _)) return true;
            return false;
        }

        // Cover settles the mine early without arming or detonating it.
        protected override void OnHit(IDamageable other)
        {
            if (other is not Asteroids.FixedCover) return;
            rb.linearVelocity = Vector3.zero;
            launchSpeed = 0f;
        }

        private void Detonate()
        {
            if (detonated) return;
            detonated = true;

            var ledger = new IonStallLedger(carrierTeam, carrier, blastPrefab.StallSeconds, blastPrefab.RepeatWindow,
                blastPrefab.RepeatScale, blastPrefab.FizzleSeconds);
            var blast = SimplePool<IonBlast>.Get(blastPrefab, transform.position, Quaternion.identity);
            blast.Begin(ledger);
            Spawned?.Invoke(blast, blast.ReturnToPoolImmediate);
            if (carryField)
            {
                var field = SimplePool<IonStaticField>.Get(fieldPrefab, transform.position, Quaternion.identity);
                field.Begin(ledger);
                Spawned?.Invoke(field, field.ReturnToPoolImmediate);
            }
            if (carryVirus)
            {
                var virus = SimplePool<IonVirus>.Get(virusPrefab, transform.position, Quaternion.identity);
                virus.Begin(ledger);
                Spawned?.Invoke(virus, virus.ReturnToPoolImmediate);
            }
            OnDetonated?.Invoke(transform.position);
            Dispose();
        }

        protected override void OnReturnToPool()
        {
            detonated = false;
            sinceLaunch = 0f;
            carryVirus = false;
            carryField = false;
            carrier = null;
            slideHeading = Vector3.zero;
            launchSpeed = 0f;
        }
    }
}
