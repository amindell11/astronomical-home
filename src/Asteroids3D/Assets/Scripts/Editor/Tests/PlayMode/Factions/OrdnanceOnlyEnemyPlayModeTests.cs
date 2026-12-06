#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI;
using AI.Pilots;
using AI.Tactics;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>A Veil rank flown with only an ordnance kit, spawned through the unit service the way a wave spawns it: the weapon slot stays empty, the pilot ranges, holds and aims by its ordnance and fires it at a hero chasing it, and a minion carrying ion mines runs its mine in the open.</summary>
    [TestFixture]
    [Category("AI")]
    public class OrdnanceOnlyEnemyPlayModeTests : PlayModeWorldFixture
    {
        private const string VeilPath = "Assets/Settings/Factions/Veil.asset";
        private const float FightSeconds = 30f;
        private const float HeroChase = 12f;
        private const float StartDistance = 20f;

        private UnitService _unitService;
        private readonly List<Object> _tracked = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: false);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();
            foreach (var item in _tracked)
                if (item) Object.DestroyImmediate(item);
            _tracked.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OrdnanceOnlyMinion_RangesAndAimsByItsOrdnance_AndFiresIt(
            [Values("IonMines", "Grenades", "Missiles")] string ordnance)
        {
            var kit = Weapon(ordnance);
            var minion = Veil().Minion;
            var hero = SpawnHero();
            var enemy = SpawnEnemy(new FactionRank(minion.ship, kit, minion.pilot, null));

            Assert.IsFalse(enemy.Weapons.Primary, "the weapon slot stays empty");
            Assert.IsTrue(enemy.Weapons.Secondary, "the ordnance slot carries the kit");
            Assert.AreEqual(kit.GetType(), enemy.Weapons.Secondary.GetType());

            var flight = (AIFlight)enemy.Flight;
            Assert.IsTrue(flight.Gunner, "an ordnance-only ship is armed");
            Assert.AreEqual(enemy.Weapons.Secondary.HoldRange, flight.context.HoldRange,
                "the pilot holds at its ordnance's range");

            var fired = false;
            enemy.Weapons.Fired += slot => fired |= slot == WeaponSlot.Secondary;
            var ranged = false;
            var aimed = false;
            for (var t = 0f; t < FightSeconds && !(fired && ranged && aimed); t += Time.fixedDeltaTime)
            {
                Chase(hero, enemy);
                yield return new WaitForFixedUpdate();
                if (!flight.context.Senses.HasTarget) continue;
                var situation = Situation.Read(flight.context, Brain(enemy).AuthoredTemper);
                ranged |= situation.myRange > 0f
                          && Mathf.Approximately(situation.myRange, enemy.Weapons.Secondary.FireRange);
                aimed |= flight.Gunner.PrimaryAimReference().live;
            }

            Assert.IsTrue(ranged, "the situation reads the ordnance's range as the ship's own");
            Assert.IsTrue(aimed, "the gunner aims by the ordnance slot");
            Assert.IsTrue(fired, $"the minion fires its {ordnance} within {FightSeconds} s");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator IonMineMinion_RunsItsMineInTheOpen_AndDropsIt()
        {
            var minion = Veil().Minion;
            var hero = SpawnHero();
            var enemy = SpawnEnemy(new FactionRank(minion.ship, Weapon("IonMines"), minion.pilot, null));
            Assert.IsFalse(Brain(enemy).AuthoredTemper.ambushes, "test premise: the Veil minion never hides");

            var dropped = false;
            enemy.Weapons.Fired += slot => dropped |= slot == WeaponSlot.Secondary;
            var ranMines = false;
            for (var t = 0f; t < FightSeconds && !(dropped && ranMines); t += Time.fixedDeltaTime)
            {
                Chase(hero, enemy);
                yield return new WaitForFixedUpdate();
                ranMines |= Brain(enemy).CurrentTactic == Tactic.MineRun;
            }

            Assert.IsTrue(ranMines, "a minion with an ion mine mounted flies the mine run, on its own temper");
            Assert.IsTrue(dropped, "and drops its mine");
        }

        private Ship SpawnHero() =>
            _unitService.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);

        // The mine pays against a chaser, so the hero flies straight at the enemy.
        private static void Chase(Ship hero, Ship enemy)
        {
            var toEnemy = enemy.Kinematics.pos - hero.Kinematics.pos;
            hero.Body.linearVelocity = GamePlane.PlaneDirToWorld(toEnemy.normalized) * HeroChase;
        }

        private Ship SpawnEnemy(FactionRank rank)
        {
            var at = new Vector2(0f, StartDistance);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            return _unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                null, rank.Loadout);
        }

        private static Pilot Brain(Ship ship) => ship.Flight.GetComponent<Pilot>();

        private static Faction Veil()
        {
            var veil = AssetDatabase.LoadAssetAtPath<Faction>(VeilPath);
            Assert.IsNotNull(veil, VeilPath);
            return veil;
        }

        private static WeaponComponent Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private T Track<T>(T item) where T : Object
        {
            _tracked.Add(item);
            return item;
        }
    }
}
#endif
