using System;
using System.Linq;
using Damage;
using NUnit.Framework;
using Ships.Damage;
using Ships.Registry;
using UI.PlayerState;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.PlayerState
{
    [Category("UI")]
    public class HullShieldReadoutPlayModeTests
    {
        private GameObject root;
        private HullShieldReadout readout;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Hull shield readout");
            var canvas = new GameObject("HUD", typeof(RectTransform)).AddComponent<Canvas>();
            canvas.transform.SetParent(root.transform, false);
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            readout = HullShieldReadout.Create(canvas.transform,
                Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"), null, null, () => true);
        }

        [TearDown]
        public void TearDown()
        {
            if (root) Object.DestroyImmediate(root);
        }

        [Test]
        public void TheBarByEachLabel_FollowsThatResource_OfTheLastShipBound()
        {
            readout.Initialize(new FakeDamage());
            var damage = new FakeDamage();
            readout.Initialize(damage);
            damage.Shield.SetFraction(.3f);
            damage.Health.SetFraction(.55f);

            Assert.AreEqual(2, readout.GetComponentsInChildren<StatusBarUI>().Length, "Rebinding replaces both bars");
            Assert.AreEqual(.3f, BarBy("SHIELD").FillFraction, .001f);
            Assert.AreEqual(.55f, BarBy("HULL").FillFraction, .001f);
        }

        private StatusBarUI BarBy(string caption)
        {
            var label = readout.GetComponentsInChildren<Text>().Single(text => text.text == caption);
            return readout.GetComponentsInChildren<StatusBarUI>().Single(bar =>
                Mathf.Approximately(bar.rectTransform.anchoredPosition.x, label.rectTransform.anchoredPosition.x));
        }

        private sealed class FakeDamage : IDamageEvents
        {
            public event Action<AppliedDamage> OnDamaged { add { } remove { } }
            public event Action<ShipId, DamageInfo> OnDeath { add { } remove { } }
            public Resource Health { get; } = new Resource(400f);
            public RegenResource Shield { get; } = new RegenResource(50f, 0f, 999f);
        }
    }
}
