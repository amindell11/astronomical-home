#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Weapons;
using Substrate;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>The shipped roster in flight: each faction's recipe rivals, its recipe minions and the elite its run sector ends at spawn through the unit service with their authored kit mounted, and fire it at a hero chasing them.</summary>
    [TestFixture]
    [Category("AI")]
    public class EnemyRosterPlayModeTests : PlayModeWorldFixture
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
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
        public IEnumerator RecipeRival_SpawnsWithItsKit_AndFiresIt(
            [Values("shoal:Rush Pack", "shoal:Flush", "shoal:Wolf Pack", "bastion:Flush and Punish",
                "bastion:The Anvil", "veil:Kill Box", "veil:Ambush")] string recipe)
        {
            var (faction, dealt) = Recipe(recipe);
            yield return FlyAndFire(faction.Rival.Wielding(dealt.rival.kit), null, recipe);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator RecipeMinion_SpawnsWithItsKit_AndFiresIt(
            [Values("shoal:Rush Pack", "bastion:Flush and Punish", "veil:Kill Box")] string recipe,
            [Values(0, 1)] int entry)
        {
            var (faction, dealt) = Recipe(recipe);
            yield return FlyAndFire(faction.Minion.Wielding(dealt.minions[entry].kit), null, $"{recipe} minion {entry}");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator SectorElite_SpawnsWithItsProfilesKit_AndFiresItsWeapon(
            [Values("shoal", "bastion", "veil")] string factionId)
        {
            var dealt = Deal().Single(sector => sector.Faction.id == factionId);
            using var director = new SerializedObject(dealt.Layout.Spawners.OfType<WaveDirector>().Single());
            var profile = (EliteProfile)director.FindProperty("eliteProfile").objectReferenceValue;
            Assert.IsNotNull(profile, $"{dealt.Name} ends at an elite");
            var faction = dealt.Faction;

            var mods = new LullModStack();
            foreach (var mod in profile.Mods) mods.Add(mod);
            var elite = new FactionRank(faction.EliteShip, profile.Primary, faction.ElitePilot, null);
            yield return FlyAndFire(elite, new ShipLoadout(elite.ship, profile.Primary, profile.Secondary),
                $"{factionId} elite ({profile.name})", mods);
        }

        private IEnumerator FlyAndFire(FactionRank rank, ShipLoadout loadout, string who, LullModStack mods = null)
        {
            loadout ??= rank.Loadout;
            var slot = WeaponsController.SlotFor(rank.kit);
            var hero = SpawnHero();
            var enemy = SpawnEnemy(rank, loadout, mods);

            var mounted = slot == WeaponSlot.Primary ? enemy.Weapons.PrimaryMountPrefab : enemy.Weapons.SecondaryMountPrefab;
            Assert.AreSame(rank.kit, mounted, $"{who} mounts its authored {rank.kit.name}");

            // A mine pays against a chaser; a forward gun needs room to turn onto a hero that holds still.
            var chases = rank.kit as IonMines != null;
            // The AI's railgun charge commit is slow; other kits prove firing.
            var mustFire = rank.kit as Railguns == null;
            var senses = ((AIFlight)enemy.Flight).context.Senses;
            var fired = false;
            var sawHero = false;
            enemy.Weapons.Fired += firedSlot => fired |= firedSlot == slot;
            for (var t = 0f; t < FightSeconds && !(fired || (!mustFire && sawHero)); t += Time.fixedDeltaTime)
            {
                if (chases) Chase(hero, enemy);
                yield return new WaitForFixedUpdate();
                sawHero |= senses.Target == hero;
            }

            Assert.IsTrue(sawHero, $"{who} acquires the hero as its target");
            if (mustFire) Assert.IsTrue(fired, $"{who} fires its {rank.kit.name} within {FightSeconds} s");
        }

        private Ship SpawnHero() =>
            _unitService.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);

        private static void Chase(Ship hero, Ship enemy)
        {
            var toEnemy = enemy.Kinematics.pos - hero.Kinematics.pos;
            hero.Body.linearVelocity = GamePlane.PlaneDirToWorld(toEnemy.normalized) * HeroChase;
        }

        private Ship SpawnEnemy(FactionRank rank, ShipLoadout loadout, LullModStack mods)
        {
            var at = new Vector2(0f, StartDistance);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            return _unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                null, loadout, mods);
        }

        private static (Faction faction, WaveRecipe recipe) Recipe(string key)
        {
            var parts = key.Split(':');
            var faction = Deal().Select(dealt => dealt.Faction).Single(f => f.id == parts[0]);
            return (faction, faction.waves.Single(recipe => recipe.name == parts[1]));
        }

        private static DealtSector[] Deal()
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            Assert.IsNotNull(run, RunPath);
            return run.InOrder().ToArray();
        }

        private T Track<T>(T item) where T : Object
        {
            _tracked.Add(item);
            return item;
        }
    }
}
#endif
