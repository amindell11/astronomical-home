using NUnit.Framework;
using Ships.Damage;

namespace Tests.EditMode.Ships
{
    [Category("Ships")]
    public sealed class ResourceEditModeTests
    {
        [Test]
        public void Restore_AddsItsPoints_AndAFractionAddsItsShareOfMax_BothStoppingAtMax()
        {
            var resource = new Resource(200f);
            resource.ApplyDamage(150f);
            float previous = -1f;
            resource.OnValueChanged += (_, was, _) => previous = was;

            resource.Restore(10f);
            Assert.That(resource.CurrentValue, Is.EqualTo(60f), "a restore adds its points, not a share of max");
            resource.RestoreFraction(.25f);
            Assert.That(resource.CurrentValue, Is.EqualTo(110f), "a fraction is of max, not of what is left");
            Assert.That(previous, Is.EqualTo(60f));

            resource.Restore(150f);
            Assert.That(resource.CurrentValue, Is.EqualTo(200f));
            resource.ApplyDamage(10f);
            resource.RestoreFraction(.25f);
            Assert.That(resource.CurrentValue, Is.EqualTo(200f));
        }
    }
}
