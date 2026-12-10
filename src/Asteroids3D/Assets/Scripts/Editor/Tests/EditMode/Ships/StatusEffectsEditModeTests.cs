using NUnit.Framework;
using Ships;
using UnityEditor;
using Ships.Status;

namespace Tests.EditMode.Ships
{
    [Category("Ships")]
    public sealed class StatusEffectsEditModeTests
    {
        [Test]
        public void Stalled_BlocksMovementShieldRegenAndGuns_AndWearsOff()
        {
            var status = new StatusEffects();
            Assert.That(status.CanRegenShield, Is.True);

            status.Apply(StatusEffect.Stalled, 1f);
            Assert.That(status.CanThrust, Is.False);
            Assert.That(status.CanTurn, Is.False);
            Assert.That(status.CanKeystone, Is.False);
            Assert.That(status.CanRegenShield, Is.False);
            Assert.That(status.CanFire, Is.False);
            Assert.That(status.CanLock, Is.False);

            status.Tick(1f);
            Assert.That(status.Has(StatusEffect.Stalled), Is.False);
            Assert.That(status.CanThrust && status.CanTurn && status.CanKeystone && status.CanRegenShield, Is.True);
            Assert.That(status.CanFire && status.CanLock, Is.True);
        }

        [Test]
        public void HarpoonAttributionExpiresIndependentlyOfVulnerability_AndClearForgetsIt()
        {
            var attacker = AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/Crimson.prefab");
            Assert.IsTrue(attacker);
            var status = new StatusEffects();
            status.ApplySlamVulnerability(3f, 2f);
            status.ApplySlamAttribution(attacker, 1f);
            Assert.AreSame(attacker, status.SlamAttacker);
            Assert.AreEqual(3f, status.SlamDamageScale);

            status.Tick(1f);
            Assert.IsNull(status.SlamAttacker);
            Assert.AreEqual(3f, status.SlamDamageScale);
            status.ApplySlamAttribution(attacker, 1f);
            status.Clear();
            Assert.IsNull(status.SlamAttacker);
            Assert.AreEqual(1f, status.SlamDamageScale);
        }

        [Test]
        public void ApplyDiminishing_ShortensARepeatInsideTheWindow_AndClearForgetsIt()
        {
            var status = new StatusEffects();
            const float seconds = 2f;
            const float window = 6f;
            const float scale = 0.5f;

            status.ApplyDiminishing(StatusEffect.Stalled, seconds, window, scale);
            Assert.That(status.Remaining(StatusEffect.Stalled), Is.EqualTo(seconds));

            status.Tick(seconds);
            status.ApplyDiminishing(StatusEffect.Stalled, seconds, window, scale);
            Assert.That(status.Remaining(StatusEffect.Stalled), Is.EqualTo(seconds * scale));

            status.Tick(seconds * scale + window);
            status.ApplyDiminishing(StatusEffect.Stalled, seconds, window, scale);
            Assert.That(status.Remaining(StatusEffect.Stalled), Is.EqualTo(seconds));

            status.Clear();
            status.ApplyDiminishing(StatusEffect.Stalled, seconds, window, scale);
            Assert.That(status.Remaining(StatusEffect.Stalled), Is.EqualTo(seconds));

            status.Clear();
            status.Apply(StatusEffect.Stalled, seconds);
            status.Tick(seconds);
            status.ApplyDiminishing(StatusEffect.Stalled, seconds, window, scale);
            Assert.That(status.Remaining(StatusEffect.Stalled), Is.EqualTo(seconds));
        }
    }
}
