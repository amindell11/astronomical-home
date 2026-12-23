using System;
using Combat.Weapons;
using NUnit.Framework;
using Substrate.Sectors.Elements.Elites;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    [TestFixture]
    [Category("Sectors")]
    public class EliteProfileEditModeTests
    {
        private EliteProfile profile;

        [SetUp]
        public void SetUp()
        {
            profile = ScriptableObject.CreateInstance<EliteProfile>();
            profile.name = "TestElite";
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(profile);

        [TestCase(null, null, false, "primary weapon")]
        [TestCase("Missiles", null, false, "weapon slot")]
        [TestCase("TurboLasers", "Railgun", false, "ordnance slot")]
        [TestCase("TurboLasers", "Missiles", true, "escalation step")]
        [TestCase("TurboLasers", "Missiles", false, null)]
        public void Validate_RefusesAnEliteByName_WhenItsKitOrStepsCannotFly(
            string primary, string secondary, bool stepsRise, string fault)
        {
            var late = new EscalationStep { hull = 1f / 3f };
            var early = new EscalationStep { hull = 2f / 3f };
            profile.Configure(Weapon(primary), Weapon(secondary),
                escalation: stepsRise ? new[] { late, early } : new[] { early, late });

            if (fault == null)
            {
                Assert.DoesNotThrow(profile.Validate);
                return;
            }
            var thrown = Assert.Throws<InvalidOperationException>(profile.Validate);
            StringAssert.Contains("TestElite", thrown.Message);
            StringAssert.Contains(fault, thrown.Message);
        }

        [Test]
        public void Validate_RefusesAnEliteByName_WhenAnAddSlotOrTimerCannotFly()
        {
            var kit = Weapon("TurboLasers");
            void Refuses(string fault)
            {
                var thrown = Assert.Throws<InvalidOperationException>(profile.Validate);
                StringAssert.Contains("TestElite", thrown.Message);
                StringAssert.Contains(fault, thrown.Message);
            }

            profile.Configure(kit, Weapon("Missiles"), escalation: new[]
            {
                new EscalationStep { hull = 1f / 3f, adds = new[] { new EliteAdd() } },
            });
            Refuses("escalation step 0");
            Refuses("empty add slot");

            profile.Configure(kit, Weapon("Missiles"), addTimer: new EliteAddTimer
            {
                everySeconds = 10f,
                adds = new[] { new EliteAdd() },
            });
            Refuses("timer add");
            Refuses("empty add slot");

            profile.Configure(kit, Weapon("Missiles"), addsArrive: EliteAddTiming.Timer);
            Refuses("no timer adds");

            profile.Configure(kit, Weapon("Missiles"), addTimer: new EliteAddTimer
            {
                everySeconds = 0f,
                adds = new[] { new EliteAdd { kit = kit } },
            });
            Refuses("repeat");
        }

        private static WeaponComponent Weapon(string name) => name == null ? null
            : AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
    }
}
