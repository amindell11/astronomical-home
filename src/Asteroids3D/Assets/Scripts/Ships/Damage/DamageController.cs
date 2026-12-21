using System;
using Damage;
using UnityEngine;
using Ships.Keystones;
using Ships.Loadout;
using Ships.Mods;
using Ships.Registry;

namespace Ships.Damage
{
    public class DamageController : MonoBehaviour, IDamageable, IDamageEvents
    {
        public event Action<AppliedDamage> OnDamaged;
        public event Action<ShipId, DamageInfo> OnDeath; // victimId, killing blow
        public event Action<DamageInfo> OnBlocked; // dropped by invulnerability or the keystone
        public event Action OnEffectBlocked;

        public float maxHealth = 100f;
        public float maxShield = 100f;
        public float shieldRegenDelay = 3f;
        public float shieldRegenRate = 25f;

        public Ship Ship => myShip;

        public bool LetsShotsPass => keystone && keystone.LetsShotsPass;

        public Resource Health { get; private set; }
        public RegenResource Shield { get; private set; }

        private Ship myShip;
        private Keystone keystone;
        private bool deathFired;

        private float invulnerableUntil;
        public bool IsInvulnerable { get; private set; }

        // ResetDamageState leaves it, so refits, respawns and jumps can't clear it.
        public bool AlwaysInvulnerable { get; set; }

        public float InvulTimeLeft => invulnerableUntil - Time.fixedTime;

        private void Awake()
        {
            myShip = GetComponent<Ship>();
            Health = new Resource(maxHealth);
            Shield = new RegenResource(maxShield, shieldRegenRate, shieldRegenDelay);
            DamageableColliders.Register(this, GetComponentsInChildren<Collider>(true));
        }

        private void OnDestroy() => DamageableColliders.Unregister(this);

        private void FixedUpdate()
        {
            IsInvulnerable = IsInvulnerable && InvulTimeLeft >= 0;
            Shield.Update(Time.fixedDeltaTime, myShip && !myShip.Status.CanRegenShield);
        }

        public void Initialize(Keystone keystone) => this.keystone = keystone;

        public bool Blocks(in DamageInfo hit) => IsInvulnerable || AlwaysInvulnerable || (keystone && keystone.Blocks(in hit));

        // AlwaysInvulnerable keeps preview and test targets alive without hiding status or physics effects.
        public bool BlocksHitEffect(in DamageInfo hit) => IsInvulnerable || (keystone && keystone.Blocks(in hit));

        public bool BlocksEffects => IsInvulnerable || (keystone && keystone.BlocksEffects);

        public bool TryBlockEffect()
        {
            if (!BlocksEffects) return false;
            OnEffectBlocked?.Invoke();
            return true;
        }

        public float TakeDamage(in DamageInfo hit)
        {
            if (hit.Amount <= 0) return 0f;
            if (Blocks(in hit))
            {
                OnBlocked?.Invoke(hit);
                return 0f;
            }

            var taken = keystone ? hit.WithAmount(hit.Amount * keystone.DamageScale(in hit)) : hit;
            var shieldScale = myShip ? myShip.Headstrong.ShieldScale(transform, taken.HitPoint) : 1f;
            var backstabs = taken.Attacker && taken.Attacker.Backstab.Pierces(transform, taken.HitPoint);
            if (backstabs) taken.Attacker.Words.Raise(Backstab.PiercedWord, taken.HitPoint);
            var pierces = shieldScale <= 0f || taken.BypassesShield || backstabs;
            var shieldAbsorbed = pierces ? 0f : Shield.ApplyDamage(taken.Amount / shieldScale) * shieldScale;
            var hullDamage = Health.ApplyDamage(taken.Amount - shieldAbsorbed);
            if (!pierces && hullDamage > 0f) Shield.RestartRegenDelay();
            var applied = new AppliedDamage(taken, shieldAbsorbed, hullDamage);
            if (applied.Info.Amount > 0)
            {
                OnDamaged?.Invoke(applied);
            }

            if (Health.CurrentValue > 0f) return 0f;

            BroadcastDeath(applied.Info);
            return taken.Amount - applied.Info.Amount;
        }

        private void BroadcastDeath(in DamageInfo killingBlow)
        {
            // One physics step can deliver several lethal hits; only the first is the killing blow.
            if (deathFired) return;
            deathFired = true;
            var victimId = myShip ? myShip.Id : ShipId.Invalid;
            OnDeath?.Invoke(victimId, killingBlow);
        }
   
        /// <summary>
        /// Grant temporary invulnerability for the given duration (seconds).
        /// </summary>
        /// <param name="duration">Duration in seconds. Pass 0 or negative to clear immediately.</param>
        public void SetInvulnerability(float duration)
        {
            var clamped = Mathf.Max(duration, 0f);
            invulnerableUntil = Time.fixedTime + clamped;
            IsInvulnerable = clamped > 0f;
        }
    
        public void ResetDamageState()
        {
            Health.Reset();
            Shield.Reset();
            SetInvulnerability(0f);
            deathFired = false;
        }
        
        public void PopulateSettings(ResolvedShipStats s)
        {
            if (s == null) return;

            Health ??= new Resource(maxHealth);
            Shield ??= new RegenResource(maxShield, shieldRegenRate, shieldRegenDelay);

            maxHealth       = s.maxHealth;
            maxShield       = s.maxShield;
            shieldRegenDelay= s.shieldRegenDelay;
            shieldRegenRate = s.shieldRegenRate;

            Health.Configure(maxHealth);
            Shield.Configure(maxShield, shieldRegenRate, shieldRegenDelay);

            ResetDamageState();
        }

        /// <summary>A mid-run max change: the bars keep their fractions and the regen clock keeps running.</summary>
        public void Rescale(ResolvedShipStats s)
        {
            maxHealth       = s.maxHealth;
            maxShield       = s.maxShield;
            shieldRegenDelay= s.shieldRegenDelay;
            shieldRegenRate = s.shieldRegenRate;

            Health.Rescale(maxHealth);
            Shield.Rescale(maxShield, shieldRegenRate, shieldRegenDelay);
        }
    }
}
