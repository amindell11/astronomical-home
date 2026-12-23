using System.Collections;
using System.Linq;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Presentation;
using Ships.Registry;
using Ships.Status;
using Ships.Visuals;
using Ships.Visuals.Shields;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation
{
    [Category("Ships")]
    public sealed class HullShieldFeedbackPlayModeTests : PlayModeWorldFixture
    {
        private const float HideWait = 2f;

        private Ship ship;
        private HullVisuals hull;
        private MeshRenderer shield;
        private Renderer[] surfaces;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            ship = Factory.CreateShip(TestAssets.Load<Ship>("Assets/Prefabs/Ships/Vanguard.prefab"),
                null, 0, 0, projectiles: null, Vector3.zero, Quaternion.identity);
            ship.Damage.enabled = false;
            ship.Damage.Health.Configure(100f);
            ship.Damage.Shield.Configure(100f, 20f, 1f);
            hull = ship.GetComponentInChildren<HullVisuals>();
            shield = ship.GetComponentInChildren<ShieldVisual>().GetComponent<MeshRenderer>();
            surfaces = ship.GetComponentInChildren<ShipVisualRig>().Silhouette.ToArray();
        }

        [TearDown]
        public override void TearDown()
        {
            ShipTestFactory.DestroyShip(ship);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Untouched_IsHidden_AnAbsorbedHitShowsItWithoutFlashingTheHull_ThenItHidesWhileDamaged()
        {
            yield return null;
            Assert.That(shield.enabled, Is.False);

            ship.Damage.TakeDamage(Hit(20f));
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.True);
            Assert.That(FlashStrength(), Is.Zero);

            yield return new WaitForSeconds(HideWait);
            Assert.That(shield.enabled, Is.False);
            Assert.That(ship.Damage.Shield.Pct, Is.LessThan(1f));
        }

        [UnityTest]
        public IEnumerator BypassHit_LeavesTheShieldHidden_FlashesTheHull_AndLeavesTheShieldValue()
        {
            yield return null;
            ship.Damage.TakeDamage(Hit(20f, true));
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.False);
            Assert.That(FlashStrength(), Is.GreaterThan(0f));
            Assert.That(ship.Damage.Shield.CurrentValue, Is.EqualTo(100f));
        }

        [UnityTest]
        public IEnumerator BreakingHit_ShowsTheShieldAndFlashesTheHull_ThenTheShieldHides()
        {
            yield return null;
            ship.Damage.TakeDamage(Hit(120f));
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.True);
            Assert.That(FlashStrength(), Is.GreaterThan(0f));

            yield return new WaitForSeconds(HideWait);
            Assert.That(shield.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Refill_ShowsTheShield_ABypassHitDoesNotHideIt_FullKeepsItBriefly_ThenItHides()
        {
            yield return null;
            ship.Damage.TakeDamage(Hit(40f));
            yield return new WaitForSeconds(HideWait);
            Assert.That(shield.enabled, Is.False, "test premise: the hit's shield has faded");

            ship.Damage.Shield.Update(1f, false);
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.True);

            ship.Damage.TakeDamage(Hit(10f, true));
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.True);

            ship.Damage.Shield.Update(4f, false);
            Assert.That(ship.Damage.Shield.Pct, Is.EqualTo(1f), "test premise: the shield is full");
            yield return null;
            Assert.That(shield.enabled, Is.True);

            yield return new WaitForSeconds(HideWait);
            Assert.That(shield.enabled, Is.False);
        }

        [UnityTest]
        public IEnumerator Respawn_HidesTheShieldAndTheHullFlash()
        {
            yield return null;
            ship.Damage.TakeDamage(Hit(120f));
            yield return null;
            yield return null;
            ship.gameObject.SetActive(false);
            ship.ResetShip();
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.False);
            Assert.That(FlashStrength(), Is.Zero);
        }

        [UnityTest]
        public IEnumerator HeldColors_ShowTheNewestHolder_AndReleasingOneLeavesTheOthers()
        {
            yield return null;
            var originals = surfaces.Select(ReadColor).ToArray();
            var first = new object();
            var second = new object();

            hull.HoldFlash(first, Color.white);
            hull.HoldFlash(second, Color.cyan);
            foreach (var surface in surfaces) Assert.That(ReadColor(surface), Is.EqualTo(Color.cyan), "the newest hold shows");

            ship.Damage.TakeDamage(Hit(10f, true));
            yield return new WaitForSeconds(0.1f);
            foreach (var surface in surfaces) Assert.That(ReadColor(surface), Is.EqualTo(Color.cyan), "a hit does not break the hold");

            hull.ReleaseFlash(second);
            foreach (var surface in surfaces) Assert.That(ReadColor(surface), Is.EqualTo(Color.white), "the older hold comes back");

            hull.ReleaseFlash(first);
            for (var i = 0; i < surfaces.Length; i++) Assert.That(ReadColor(surfaces[i]), Is.EqualTo(originals[i]), "the last release clears");
        }

        [UnityTest]
        public IEnumerator StatusTint_HoldsWhileTheEffectLasts_YieldsToAHeldColor_ThenClears()
        {
            yield return null;
            var originals = surfaces.Select(ReadColor).ToArray();
            float Off(int i, Color target) => Vector4.Distance(ReadColor(surfaces[i]), target);

            ship.Status.Apply(StatusEffect.Stunned, 0.4f);
            yield return null;
            for (var i = 0; i < surfaces.Length; i++)
                Assert.That(Off(i, StatusTint.Stunned), Is.LessThan(Vector4.Distance(originals[i], StatusTint.Stunned)),
                    "A stunned hull pulls toward the stun tint.");

            var holder = new object();
            hull.HoldFlash(holder, Color.white);
            yield return null;
            foreach (var surface in surfaces) Assert.That(ReadColor(surface), Is.EqualTo(Color.white), "A held color wins.");
            hull.ReleaseFlash(holder);
            yield return null;
            for (var i = 0; i < surfaces.Length; i++)
                Assert.That(Off(i, StatusTint.Stunned), Is.LessThan(Vector4.Distance(originals[i], StatusTint.Stunned)),
                    "The tint comes back once the held color lets go.");

            yield return new WaitForSeconds(0.5f);
            for (var i = 0; i < surfaces.Length; i++)
                Assert.That(Off(i, originals[i]), Is.LessThan(1e-4f), "The tint clears when the effect ends.");
        }

        [UnityTest]
        public IEnumerator Concealment_HidesAnActiveRefill_AndRevealingShowsIt()
        {
            yield return null;
            ship.Damage.TakeDamage(Hit(40f));
            ship.Damage.Shield.Update(1f, false);
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.True, "test premise: the refill is showing");

            shield.GetComponent<ShieldVisual>().Bind(new ShipView(ship.transform, ship.Damage, null, ship.Lock, false));
            ship.Lock.Conceal();
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.False);
            ship.Lock.Reveal();
            yield return null;
            yield return null;
            Assert.That(shield.enabled, Is.True);
        }

        private static DamageInfo Hit(float amount, bool bypass = false) =>
            new(amount, DamageKind.Laser, ShipId.Invalid, 1f, Vector3.left, Vector3.right, bypass);

        private float FlashStrength()
        {
            var block = new MaterialPropertyBlock();
            surfaces[0].GetPropertyBlock(block);
            return block.GetFloat("_DamageFlash");
        }

        private static Color ReadColor(Renderer surface)
        {
            var block = new MaterialPropertyBlock();
            surface.GetPropertyBlock(block);
            return block.HasColor("_BaseColor") ? block.GetColor("_BaseColor") : surface.sharedMaterial.GetColor("_BaseColor");
        }
    }
}
