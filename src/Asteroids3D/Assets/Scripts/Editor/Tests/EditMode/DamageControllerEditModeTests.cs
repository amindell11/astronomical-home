using Damage;
using Movement;
using NUnit.Framework;
using Ships.Damage;
using Ships.Keystones.Kits;
using Ships.Loadout;
using UnityEditor;
using UnityEngine;
using Ships.Registry;

namespace Tests.EditMode
{
    /// <summary>
    /// EditMode coverage for DamageController's routing / reset / regen logic. These were previously
    /// slow PlayMode tests (ShipRespawnDamage) that spun up a full ship through the factory. The
    /// routing is Time-free and configured through the production <see cref="ResolvedShipStats"/> path
    /// (<see cref="DamageController.PopulateSettings"/>), so it runs here without play mode, physics,
    /// or a prefab. Behaviour that genuinely needs a real ship — OnDeath victim/killing-blow ids
    /// from an enemy ship — and presentation (hull smoke) stay in PlayMode.
    /// </summary>
    [Category("Damage")]
    public class DamageControllerEditModeTests
    {
        private GameObject _go;
        private GameObject _kit;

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
            if (_kit) Object.DestroyImmediate(_kit);
            _go = null;
            _kit = null;
        }

        private static DamageInfo Hit(float amount,
            DamageKind kind = DamageKind.Laser, ShipId attackerId = default, bool bypassesShield = false) =>
            new(amount, kind, attackerId, 0f, Vector3.zero, Vector3.zero, bypassesShield);

        private static void Damage(DamageController dc, float amount) =>
            dc.TakeDamage(Hit(amount));

        [Test]
        public void NewController_StartsWithFullHealthAndShield()
        {
            var dc = NewDamage(maxHealth: 120f, maxShield: 60f);
            Assert.AreEqual(120f, dc.Health.MaxValue, 0.001f);
            Assert.AreEqual(120f, dc.Health.CurrentValue, 0.001f);
            Assert.AreEqual(60f, dc.Shield.MaxValue, 0.001f);
            Assert.AreEqual(60f, dc.Shield.CurrentValue, 0.001f);
        }

        [Test]
        public void TakeDamage_ShieldAbsorbsFirst_ThenHealth()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);

            Damage(dc, 20f); // shield 50 -> 30
            Assert.AreEqual(30f, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(100f, dc.Health.CurrentValue, 0.001f, "Health untouched while shield remains");

            Damage(dc, 30f); // shield 30 -> 0 exactly
            Assert.AreEqual(0f, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(100f, dc.Health.CurrentValue, 0.001f, "Health full when shield hits exactly zero");

            Damage(dc, 25f); // shield depleted -> health 100 -> 75
            Assert.AreEqual(75f, dc.Health.CurrentValue, 0.001f);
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

        [Test]
        public void TakeDamage_KillingBlow_ReturnsTheDamageBeyondShieldAndHull()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            Assert.AreEqual(50f, dc.TakeDamage(Hit(200f)), 0.001f, "200 into 50 shield + 100 hull leaves 50 over");
        }

        [Test]
        public void TakeDamage_Survivor_ReturnsNoOverkill()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            Assert.AreEqual(0f, dc.TakeDamage(Hit(149f)), "one point of hull left: nothing passes on");
        }

        [Test]
        public void TakeDamage_Invulnerable_ReturnsNoOverkill()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            dc.SetInvulnerability(10f);
            Assert.AreEqual(0f, dc.TakeDamage(Hit(500f)), "an invulnerable ship absorbs the whole hit");
        }

        [Test]
        public void TakeDamage_AlreadyDead_PassesTheWholeHitOn()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f);
            dc.TakeDamage(Hit(150f));
            Assert.AreEqual(40f, dc.TakeDamage(Hit(40f)), 0.001f, "a dead ship no longer soaks damage");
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

        [Test]
        public void ShieldBypassHit_DoesNotPostponeShieldRegen()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 50f, regenRate: 10f, regenDelay: 0.5f);
            Damage(dc, 20f);        // shield 50 -> 30; delay clock starts
            dc.Shield.Update(0.2f, false); // inside the delay window

            dc.TakeDamage(Hit(10f, DamageKind.Missile, bypassesShield: true));
            Assert.AreEqual(30f, dc.Shield.CurrentValue, 0.001f, "A bypass hit leaves a charged shield alone");

            dc.Shield.Update(0.4f, false); // clock 0.6 > 0.5: regen due from the shield-first hit's delay
            Assert.Greater(dc.Shield.CurrentValue, 30f, "A bypass hit must not reset the regen delay");
        }

        [Test]
        public void ShieldBypassHit_OnDepletedShield_DoesNotPostponeShieldRegen()
        {
            var dc = NewDamage(regenDelay: 1f);
            Damage(dc, 50f);
            dc.Shield.Update(0.5f, false);

            dc.TakeDamage(Hit(10f, DamageKind.Missile, bypassesShield: true));
            Assert.AreEqual(90f, dc.Health.CurrentValue);
            Assert.AreEqual(0f, dc.Shield.CurrentValue);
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
        public void HitOnDepletedHullAndShield_DoesNotPostponeShieldRegen()
        {
            var dc = NewDamage(regenDelay: 1f);
            Damage(dc, 150f);
            dc.Shield.Update(0.5f, false);

            Assert.AreEqual(10f, dc.TakeDamage(Hit(10f)));
            dc.Shield.Update(0.5f, false);
            Assert.IsTrue(dc.Shield.IsRegenerating);
        }

        [Test]
        public void MultipleResetCycles_NoHealthOrShieldDrift()
        {
            var dc = NewDamage();
            var maxH = dc.Health.MaxValue;
            var maxS = dc.Shield.MaxValue;

            for (var i = 0; i < 5; i++)
            {
                Damage(dc, maxS + 50f);
                Damage(dc, maxH + 50f);
                dc.ResetDamageState();

                Assert.AreEqual(maxH, dc.Health.MaxValue, 0.001f, $"cycle {i}: max health drift");
                Assert.AreEqual(maxS, dc.Shield.MaxValue, 0.001f, $"cycle {i}: max shield drift");
                Assert.AreEqual(maxH, dc.Health.CurrentValue, 0.001f, $"cycle {i}: current health");
                Assert.AreEqual(maxS, dc.Shield.CurrentValue, 0.001f, $"cycle {i}: current shield");
            }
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
        public void AlwaysInvulnerableOff_DamageLands()
        {
            var dc = NewDamage(maxShield: 50f);
            dc.AlwaysInvulnerable = true;
            dc.AlwaysInvulnerable = false;

            Damage(dc, 80f);

            Assert.AreEqual(0f, dc.Shield.CurrentValue, 0.001f);
            Assert.AreEqual(70f, dc.Health.CurrentValue, 0.001f);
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
            Damage(dc, 500f);
            Assert.AreEqual(2, deaths, "ResetDamageState re-arms the death latch");
        }

        [Test]
        public void Shield_RegenNeverExceedsMax_AndReachesMax()
        {
            var dc = NewDamage(maxShield: 50f, regenRate: 100f, regenDelay: 0.5f);
            Damage(dc, 30f); // shield 50 -> 20
            Assert.AreEqual(20f, dc.Shield.CurrentValue, 0.001f);

            const float dt = 0.05f;
            for (var t = 0f; t < 2f; t += dt)
            {
                dc.Shield.Update(dt, false);
                Assert.LessOrEqual(dc.Shield.CurrentValue, dc.Shield.MaxValue + 0.001f,
                    $"Shield exceeded max during regen at t={t:F2}");
            }

            Assert.AreEqual(dc.Shield.MaxValue, dc.Shield.CurrentValue, 0.001f,
                "Shield should refill to exactly max given enough time");
        }

        [Test]
        public void Health_RestoreFraction_AddsFractionOfMax_AndReportsPrevious()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 0f);
            Damage(dc, 60f); // health -> 40
            float current = -1f, previous = -1f;
            dc.Health.OnValueChanged += (cur, prev, _) => { current = cur; previous = prev; };

            dc.Health.RestoreFraction(0.25f);

            Assert.AreEqual(65f, dc.Health.CurrentValue, 0.001f);
            Assert.AreEqual(65f, current, 0.001f);
            Assert.AreEqual(40f, previous, 0.001f);
        }

        [Test]
        public void Health_RestoreFraction_CapsAtMax()
        {
            var dc = NewDamage(maxHealth: 100f, maxShield: 0f);
            Damage(dc, 10f); // health -> 90

            dc.Health.RestoreFraction(0.25f);

            Assert.AreEqual(100f, dc.Health.CurrentValue, 0.001f);
        }

        [Test]
        public void BlocksEffects_FollowsInvulnerability_AndAGuardingDash()
        {
            var dc = NewDamage();
            var hit = Hit(10f);
            Assert.IsFalse(dc.BlocksEffects);
            Assert.IsFalse(dc.Blocks(in hit));
            Assert.IsFalse(dc.TryBlockEffect());

            dc.SetInvulnerability(10f);
            Assert.IsTrue(dc.BlocksEffects);
            Assert.IsTrue(dc.Blocks(in hit));
            Assert.IsTrue(dc.BlocksHitEffect(in hit));
            Assert.IsTrue(dc.TryBlockEffect());
            dc.SetInvulnerability(0f);
            Assert.IsFalse(dc.BlocksEffects);
            Assert.IsFalse(dc.BlocksHitEffect(in hit));
            Assert.IsFalse(dc.TryBlockEffect());

            dc.AlwaysInvulnerable = true;
            Assert.IsTrue(dc.Blocks(in hit));
            Assert.IsFalse(dc.BlocksHitEffect(in hit), "AlwaysInvulnerable keeps preview and test targets taking effects");
            Assert.IsFalse(dc.BlocksEffects);
            Assert.IsFalse(dc.TryBlockEffect());
            dc.AlwaysInvulnerable = false;

            _kit = new GameObject("Guard");
            var guard = _kit.AddComponent<GuardDash>();
            var window = new SerializedObject(guard);
            window.FindProperty("window").floatValue = 0.4f;
            window.FindProperty("doubleDash").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/Ships/Keystones/Mods/DoubleDash.asset");
            window.FindProperty("riposte").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<Object>("Assets/Settings/Ships/Keystones/Mods/Riposte.asset");
            window.ApplyModifiedPropertiesWithoutUndo();
            dc.Initialize(guard);
            dc.OnEffectBlocked += guard.NotifyEffectBlocked;
            var effectBlocks = 0;
            dc.OnEffectBlocked += () => effectBlocks++;
            Assert.IsFalse(dc.BlocksEffects, "a dash that has not fired blocks nothing");
            Assert.IsFalse(dc.TryBlockEffect());
            Assert.AreEqual(0, effectBlocks);

            var kin = new Kinematics(Vector2.zero, Vector2.zero, 0f, 0f, 0f);
            guard.Step(in kin, 1f, 0.02f, out _);
            Assert.IsTrue(guard.Guarding);
            Assert.IsTrue(dc.BlocksEffects);
            Assert.IsTrue(dc.Blocks(in hit));
            Assert.IsTrue(dc.BlocksHitEffect(in hit));
            Assert.IsTrue(dc.TryBlockEffect());
            Assert.AreEqual(1, effectBlocks);
            Assert.AreEqual(1, guard.PaidActivations);
            Assert.IsTrue(dc.TryBlockEffect());
            Assert.AreEqual(2, effectBlocks);
            Assert.AreEqual(1, guard.PaidActivations, "one guard pays once");
            Assert.AreEqual(0, guard.Ripostes);
        }

        [Test]
        public void Shield_RegenRespectsDelay()
        {
            var dc = NewDamage(maxShield: 50f, regenRate: 10f, regenDelay: 0.5f);
            Damage(dc, 20f); // shield -> 30
            var afterHit = dc.Shield.CurrentValue;

            // Within the delay window: no regen.
            dc.Shield.Update(0.2f, false);
            dc.Shield.Update(0.2f, false); // clock 0.4 < 0.5
            Assert.AreEqual(afterHit, dc.Shield.CurrentValue, 0.001f,
                "Shield must not regen before regenDelay elapses");

            // Cross the delay: regen resumes.
            dc.Shield.Update(0.2f, false); // clock 0.6 > 0.5
            Assert.Greater(dc.Shield.CurrentValue, afterHit, "Shield should regen after the delay");
        }
    }
}
