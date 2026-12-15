using Damage;
using NUnit.Framework;
using Ships.Damage;
using Ships.Loadout;
using UnityEngine;
using Ships.Registry;

namespace Tests.EditMode
{
    [Category("Damage")]
    public class DamageControllerEditModeTests
    {
        private GameObject _go;

        private DamageController NewDamage(float maxHealth = 100f, float maxShield = 50f,
                                           float regenRate = 10f, float regenDelay = 0.5f)
        {
            _go = new GameObject("DamageTest");
            var dc = _go.AddComponent<DamageController>();
            var stats = new ResolvedShipStats
            {
                maxHealth = maxHealth,
                maxShield = maxShield,
                shieldRegenRate = regenRate,
                shieldRegenDelay = regenDelay,
            };
            dc.PopulateSettings(stats); // production init path — also runs without Awake
            return dc;
        }

        [TearDown]
        public void TearDown()
        {
            if (_go) Object.DestroyImmediate(_go);
            _go = null;
        }

        private static DamageInfo Hit(float amount,
            DamageKind kind = DamageKind.Laser, ShipId attackerId = default, bool bypassesShield = false) =>
            new(amount, kind, attackerId, 0f, Vector3.zero, Vector3.zero, bypassesShield);

        private static void Damage(DamageController dc, float amount) =>
            dc.TakeDamage(Hit(amount));

        [Test]
        public void TakeDamage_ShieldAbsorbsFirst_ThenHealth()
        {
            var dc = NewDamage(maxHealth: 120f, maxShield: 60f);
            Assert.AreEqual(60f, dc.Shield.CurrentValue, 0.001f, "a new ship starts with its whole shield");
            Assert.AreEqual(120f, dc.Health.CurrentValue, 0.001f, "a new ship starts with its whole hull");

            Damage(dc, 20f);
            Assert.AreEqual(40f, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(120f, dc.Health.CurrentValue, 0.001f, "Health untouched while shield remains");

            Damage(dc, 40f);
            Assert.AreEqual(0f, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(120f, dc.Health.CurrentValue, 0.001f, "Health full when shield hits exactly zero");

            Damage(dc, 25f);
            Assert.AreEqual(95f, dc.Health.CurrentValue, 0.001f);
        }

        [Test]
        public void TakeDamage_BleedThrough_RemainderOverShieldHitsHealth()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            Damage(dc, 35f);         // shield 50 -> 15
            Damage(dc, 15f + 30f);   // exceeds remaining shield by 30

            Assert.AreEqual(0f, dc.Shield.CurrentValue, 0.001f, "Shield fully depleted");
            Assert.AreEqual(70f, dc.Health.CurrentValue, 0.001f,
                "Remainder over the shield bleeds into hull (council §C3)");
        }

        [Test]
        public void TakeDamage_BleedThrough_SingleHitCanKillThroughShield()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            var eventDamage = 0f;
            dc.OnDamaged += hit => eventDamage = hit.Info.Amount;
            var died = false;
            dc.OnDeath += (_, _) => died = true;

            Damage(dc, 200f); // 50 shield + 100 hull absorbed; 50 lost past the hull floor

            Assert.AreEqual(0f, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(0f, dc.Health.CurrentValue, 0.001f);
            Assert.IsTrue(died, "A single hit exceeding shield + hull kills");
            Assert.AreEqual(150f, eventDamage, 0.001f,
                "OnDamaged reports total absorbed, capped at shield + hull");
        }

        [TestCase(0f, 200f, false, 50f)]
        [TestCase(0f, 149f, false, 0f)]
        [TestCase(0f, 500f, true, 0f)]
        [TestCase(150f, 40f, false, 40f)]
        public void TakeDamage_ReturnsTheDamageBeyondShieldAndHull(float before, float amount, bool invulnerable, float over)
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            dc.TakeDamage(Hit(before));
            if (invulnerable) dc.SetInvulnerability(10f);
            Assert.AreEqual(over, dc.TakeDamage(Hit(amount)), 0.001f);
        }

        [Test]
        public void HullOnlyDamage_PostponesShieldRegen()
        {
            var dc = NewDamage(regenDelay: 1f);
            Damage(dc, 50f);
            dc.Shield.Update(0.5f, false);

            Damage(dc, 10f);
            Assert.AreEqual(90f, dc.Health.CurrentValue);

            dc.Shield.Update(0.5f, false);
            Assert.AreEqual(0f, dc.Shield.CurrentValue);
            Assert.IsFalse(dc.Shield.IsRegenerating);
            dc.Shield.Update(0.5f, false);
            Assert.IsTrue(dc.Shield.IsRegenerating);
            Assert.Greater(dc.Shield.CurrentValue, 0f);
        }

        [Test]
        public void ShieldBypassHit_OnFullShield_AllGoesToHull()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            var eventDamage = 0f;
            dc.OnDamaged += hit => eventDamage = hit.Info.Amount;

            dc.TakeDamage(Hit(35f, DamageKind.Missile, bypassesShield: true));

            Assert.AreEqual(50f, dc.Shield.CurrentValue, 0.001f, "Shield untouched");
            Assert.AreEqual(65f, dc.Health.CurrentValue, 0.001f, "Hull takes the full hit");
            Assert.AreEqual(35f, eventDamage, 0.001f, "OnDamaged reports the hull damage dealt");
        }

        [TestCase(50f)]
        [TestCase(20f)]
        public void ShieldBypassHit_OnAChargedOrDepletedShield_DoesNotPostponeShieldRegen(float shieldHit)
        {
            var dc = NewDamage(regenDelay: 1f);
            Damage(dc, shieldHit);
            dc.Shield.Update(0.5f, false);

            dc.TakeDamage(Hit(10f, DamageKind.Missile, bypassesShield: true));
            Assert.AreEqual(90f, dc.Health.CurrentValue);
            Assert.AreEqual(50f - shieldHit, dc.Shield.CurrentValue);
            dc.Shield.Update(0.5f, false);
            Assert.IsTrue(dc.Shield.IsRegenerating);
        }

        [TestCase(0f, false)]
        [TestCase(10f, true)]
        public void UnappliedHit_DoesNotPostponeShieldRegen(float amount, bool blocked)
        {
            var dc = NewDamage(regenDelay: 1f);
            Damage(dc, 50f);
            dc.Shield.Update(0.5f, false);
            dc.AlwaysInvulnerable = blocked;

            Damage(dc, amount);
            Assert.AreEqual(100f, dc.Health.CurrentValue);
            dc.Shield.Update(0.5f, false);
            Assert.IsTrue(dc.Shield.IsRegenerating);
        }

        [Test]
        public void SetInvulnerability_BlocksDamage_ResetClearsIt()
        {
            var dc = NewDamage();
            dc.SetInvulnerability(10f);
            Assert.IsTrue(dc.IsInvulnerable);

            Damage(dc, 20f);
            Assert.AreEqual(dc.Shield.MaxValue, dc.Shield.CurrentValue, 0.001f,
                "An invulnerable controller takes no damage");

            dc.ResetDamageState();
            Assert.IsFalse(dc.IsInvulnerable, "ResetDamageState clears invulnerability");
        }

        [Test]
        public void AlwaysInvulnerable_BlocksTheHit_AndRaisesOnBlocked()
        {
            var dc = NewDamage();
            dc.AlwaysInvulnerable = true;
            var blocked = 0;
            DamageInfo blockedHit = default;
            var damaged = 0;
            var died = false;
            dc.OnBlocked += hit =>
            {
                blocked++;
                blockedHit = hit;
            };
            dc.OnDamaged += _ => damaged++;
            dc.OnDeath += (_, _) => died = true;

            Assert.AreEqual(0f, dc.TakeDamage(Hit(500f)));
            Assert.AreEqual(dc.Shield.MaxValue, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(dc.Health.MaxValue, dc.Health.CurrentValue, 0.001f);
            Assert.AreEqual(1, blocked);
            Assert.AreEqual(500f, blockedHit.Amount, 0.001f);
            Assert.AreEqual(0, damaged);
            Assert.IsFalse(died);
        }

        [Test]
        public void AlwaysInvulnerable_SurvivesResetsRefillsAndTheTimer()
        {
            var dc = NewDamage();
            dc.AlwaysInvulnerable = true;
            var stats = new ResolvedShipStats
            {
                maxHealth = 100f,
                maxShield = 50f,
                shieldRegenRate = 10f,
                shieldRegenDelay = 0.5f,
            };

            void StillBlocks()
            {
                Assert.IsTrue(dc.AlwaysInvulnerable);
                dc.TakeDamage(Hit(500f));
                Assert.AreEqual(dc.Health.MaxValue, dc.Health.CurrentValue, 0.001f);
                Assert.AreEqual(dc.Shield.MaxValue, dc.Shield.CurrentValue, 0.001f);
            }

            dc.ResetDamageState();
            StillBlocks();
            dc.PopulateSettings(stats);
            StillBlocks();
            dc.SetInvulnerability(float.PositiveInfinity);
            dc.SetInvulnerability(0f);
            StillBlocks();
        }

        [Test]
        public void OnDeath_CarriesTheKillingBlow_AttackerAndKind()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            var attackerId = new ShipId(7);
            DamageInfo killingBlow = default;
            dc.OnDeath += (_, blow) => killingBlow = blow;

            dc.TakeDamage(Hit(500f, DamageKind.Collision, attackerId));

            Assert.AreEqual(attackerId, killingBlow.AttackerId,
                "The killing blow must carry the producer's attacker id");
            Assert.AreEqual(DamageKind.Collision, killingBlow.Kind,
                "The killing blow must carry the producer's damage kind");
            Assert.AreEqual(150f, killingBlow.Amount, 0.001f,
                "The killing blow's amount is the applied damage, capped at shield + hull");
        }

        [Test]
        public void OnDeath_FiresOncePerLife_ResetRearms()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            var deaths = 0;
            dc.OnDeath += (_, _) => deaths++;

            Damage(dc, 500f);
            Damage(dc, 500f); // second lethal hit in the same life must not re-fire
            Assert.AreEqual(1, deaths, "OnDeath fires once per life");

            dc.ResetDamageState();
            Assert.AreEqual(dc.Shield.MaxValue, dc.Shield.CurrentValue, 0.001f, "a respawned ship has its whole shield");
            Assert.AreEqual(dc.Health.MaxValue, dc.Health.CurrentValue, 0.001f, "a respawned ship has its whole hull");
            Damage(dc, 500f);
            Assert.AreEqual(2, deaths, "ResetDamageState re-arms the death latch");
        }

        [Test]
        public void TimedInvulnerability_BlocksHitsAndEffects_ButAnUnkillableTargetStillTakesEffects()
        {
            var dc = NewDamage();
            var hit = Hit(10f);
            Assert.IsFalse(dc.Blocks(in hit) || dc.BlocksHitEffect(in hit) || dc.TryBlockEffect());

            dc.SetInvulnerability(10f);
            Assert.IsTrue(dc.Blocks(in hit) && dc.BlocksHitEffect(in hit) && dc.TryBlockEffect());
            dc.SetInvulnerability(0f);
            Assert.IsFalse(dc.Blocks(in hit) || dc.BlocksHitEffect(in hit) || dc.TryBlockEffect());

            dc.AlwaysInvulnerable = true;
            Assert.IsTrue(dc.Blocks(in hit));
            Assert.IsFalse(dc.BlocksHitEffect(in hit) || dc.TryBlockEffect(), "preview targets still show stalls");
        }
    }
}
