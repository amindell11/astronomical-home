#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using NUnit.Framework;
using Ships.Loadout;
using Tests.PlayMode.Common;
using UI.Hangar.Displays.Range;
using UI.Hangar.Displays.Range.Ordnance;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Hangar
{
    /// <summary>
    /// The hangar demos replay their own copy of the weapons' firing rules. Each offered weapon's demo
    /// is stepped beside the real conditions, so it must overheat, run dry and reload when they do.
    /// </summary>
    [Category("UI")]
    public sealed class RangeDemoPlayModeTests
    {
        private RangeLook look;
        private ItemSubset offer;
        private WeaponComponent live;

        [SetUp]
        public void SetUp()
        {
            look = TestAssets.Load<RangeLook>("Assets/Settings/UI/HangarRangeLook.asset");
            offer = TestAssets.Load<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
        }

        [TearDown]
        public void TearDown()
        {
            if (live) Object.DestroyImmediate(live.gameObject);
        }

        [Test]
        public void EveryOfferedGun_DemoFiresAndRecovers_InStepWithTheRealOne()
        {
            foreach (var gun in offer.weapons.Where(weapon => !weapon.IsOrdnance))
            {
                var scene = SceneOf(gun);
                // One charged beam per loop has no cadence to compare.
                if (scene is RailgunScene) continue;
                var demo = DemoShots(gun, scene);
                var real = HoldTheRealTrigger(gun, demo.Count);
                for (var i = 0; i < demo.Count; i++)
                    Assert.That(demo[i], Is.EqualTo(real[i]).Within(HoldReplay.Step),
                        $"{gun.name} shot {i + 1} of {demo.Count}");
            }
        }

        [Test]
        public void EveryOfferedOrdnance_DemoRackRefills_InStepWithTheRealOne()
        {
            foreach (var ordnance in offer.weapons.Where(weapon => weapon.IsOrdnance))
            {
                var (launch, shown) = Rack(SceneOf(ordnance));
                var rounds = Live(ordnance).GetComponent<Rounds>();
                Assert.AreEqual(rounds.AmmoCount, shown(0f).Count, $"{ordnance.name} starts full");
                rounds.ProcessFire();
                var steps = Mathf.CeilToInt(rounds.ReloadTime / HoldReplay.Step) + 2;
                for (var step = 0; step <= steps; step++)
                {
                    var since = step * HoldReplay.Step;
                    // Float clocks may land either side of the step the round returns on.
                    if (Mathf.Abs(since - rounds.ReloadTime) > HoldReplay.Step)
                        Assert.AreEqual(rounds.AmmoCount, shown(launch + since).Count,
                            $"{ordnance.name} {since:F2} s after the launch");
                    rounds.Tick(HoldReplay.Step);
                }
            }
        }

        private RangeScene SceneOf(WeaponComponent weapon) =>
            RangeScenes.For(weapon, offer.starter, look, new RangeLane(look, 786f));

        // Seconds from the first pull; a gun that locks out ends with the shot after it recovers.
        private List<float> DemoShots(WeaponComponent gun, RangeScene scene)
        {
            if (scene is CannonScene cannon)
                return Enumerable.Range(0, cannon.Shots).Select(i => cannon.Fired(i) - cannon.Fired(0)).ToList();
            var held = HoldReplay.Run(gun, look);
            return held.Shots.Select(shot => shot.Time).Append(held.EndT).ToList();
        }

        private List<float> HoldTheRealTrigger(WeaponComponent prefab, int shots)
        {
            var gun = Live(prefab);
            var conditions = gun.GetComponents<WeaponCondition>();
            var fired = new List<float>();
            for (var step = 0; step < 6000 && fired.Count < shots; step++)
            {
                if (gun.CanFire())
                {
                    fired.Add(step * HoldReplay.Step);
                    foreach (var condition in conditions) condition.ProcessFire();
                }

                foreach (var condition in conditions) Tick(condition);
            }

            Assert.AreEqual(shots, fired.Count, $"{prefab.name} recovers and fires again");
            return fired;
        }

        private static void Tick(WeaponCondition condition)
        {
            var cooldown = condition as Cooldown;
            var heat = condition as Heat;
            var rounds = condition as Rounds;
            if (cooldown) cooldown.Tick(HoldReplay.Step);
            else if (heat) heat.Tick(HoldReplay.Step);
            else if (rounds) rounds.Tick(HoldReplay.Step);
            else throw new InvalidOperationException($"{condition.GetType().Name} has no step here.");
        }

        private static (float launch, Func<float, AmmoFill> ammo) Rack(RangeScene scene)
        {
            switch (scene)
            {
                case MissilesScene missiles: return (missiles.LaunchTime, missiles.AmmoAt);
                case GrenadeScene grenades: return (grenades.Press, grenades.AmmoAt);
                case IonMineScene mines: return (mines.DropTime, mines.AmmoAt);
                case HarpoonScene harpoons: return (harpoons.Press, harpoons.AmmoAt);
                default: throw new InvalidOperationException($"{scene.GetType().Name} shows no rack here.");
            }
        }

        private WeaponComponent Live(WeaponComponent prefab)
        {
            if (live) Object.DestroyImmediate(live.gameObject);
            return live = Object.Instantiate(prefab);
        }
    }
}
#endif
