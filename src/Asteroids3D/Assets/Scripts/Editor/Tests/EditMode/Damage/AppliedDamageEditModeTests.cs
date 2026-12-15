using Damage;
using NUnit.Framework;

namespace Tests.EditMode.Damage
{
    [Category("Damage")]
    public class AppliedDamageEditModeTests
    {
        [Test]
        public void HitSize_ReadsAHullHitBiggerThanAShieldHit_AndStopsAtFull()
        {
            const float maxHull = 100f;
            var hull = new AppliedDamage(default(DamageInfo), 0f, 5f).HitSize(maxHull);
            var shield = new AppliedDamage(default(DamageInfo), 5f, 0f).HitSize(maxHull);

            Assert.That(hull, Is.GreaterThan(shield));
            Assert.That(shield, Is.GreaterThan(0f));
            Assert.That(new AppliedDamage(default(DamageInfo), 0f, 0f).HitSize(maxHull), Is.Zero);
            Assert.That(new AppliedDamage(default(DamageInfo), 0f, 5f * maxHull).HitSize(maxHull), Is.EqualTo(1f));
        }
    }
}
