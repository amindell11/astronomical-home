using Balance;
using Combat.Projectiles;
using Combat.Weapons.Conditions;
using Combat.Weapons.Mods;
using Substrate.Services.Projectiles;
using UnityEngine;

namespace Combat.Weapons.Arsenal
{
    /// <summary>
    /// Drops one ion mine at a time, with the Virus and Static field mods.
    /// An AI drops it only with its target inside the lay range; its pilot picks the moment.
    /// </summary>
    public class IonMines : WeaponBase<IonMine>
    {
        [Header("Virus")]
        [SerializeField] private WeaponBehaviourMod virus;

        [Header("Static field")]
        [SerializeField] private WeaponBehaviourMod staticField;

        [Header("AI")]
        [Tooltip("An AI carrier drops a mine only with its target this close.")]
        [Stat, SerializeField, Min(0f)] private float layRange = 25f;

        [Header("Conditions")]
        [Stat, SerializeField] private Rounds rounds;
        [Stat, SerializeField] private Cooldown cooldown;

        private IonMine live;

        public override bool AutoFire => false;
        public override bool IsOrdnance => true;
        internal override bool DropsBehindShip => true;
        public override float FireRange => layRange;
        public Rounds Rounds => rounds;
        public bool Live => live;
        internal IonMine LiveMine => live;
        internal IonMine ProjectilePrefab => projectilePrefab;
        internal Cooldown CooldownCondition => cooldown;
        public float LayRange => layRange;
        protected override WeaponCondition[] AuthoredConditions => new WeaponCondition[] { rounds, cooldown };
        public float BlastRadius => projectilePrefab.BlastPrefab.MaxRadius;
        public float StallSeconds => projectilePrefab.BlastPrefab.StallSeconds;

        protected override void Awake()
        {
            base.Awake();
            if (!rounds) rounds = GetComponent<Rounds>();
            if (!cooldown) cooldown = GetComponent<Cooldown>();
        }

        // The mine deals no damage, so damage mods never land on it.
        public override bool Supports(WeaponModField field) =>
            field != WeaponModField.Damage && base.Supports(field);

        public override ProjectileBase Fire(Vector3 targetPoint, IProjectileService projectiles)
        {
            var mine = (IonMine)base.Fire(targetPoint, projectiles);
            if (!mine) return null;
            mine.Carry(Behaviours.Holds(virus), Behaviours.Holds(staticField));
            live = mine;
            mine.ReturnedToPool += OnMineEnded;
            return mine;
        }

        public override bool CanFire() => !live && base.CanFire();

        public override bool InEnvelope(in TargetingContext context) =>
            context.distanceToTarget <= layRange;

        public override bool HoldTrigger(TargetingContext context) =>
            CanFire() && InEnvelope(in context);

        public override void Reset()
        {
            base.Reset();
            OnMineEnded();
        }

        private void OnMineEnded()
        {
            if (live)
                live.ReturnedToPool -= OnMineEnded;
            live = null;
        }
    }
}
