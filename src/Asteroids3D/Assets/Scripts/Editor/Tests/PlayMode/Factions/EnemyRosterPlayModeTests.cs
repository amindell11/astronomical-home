#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Game.Player.Recorders;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Ships.Loadout;
using Ships.Weapons;
using Substrate;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Projectiles;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>The shipped roster in flight: each faction's recipe rivals, its recipe minions and the elite its run sector ends at spawn through the unit service with their authored kit mounted, and fire it at a hero. The Shoal elite fires both its rippers and its trawl; the Veil elite drops its mines without breaking stealth.</summary>
    [TestFixture]
    [Category("AI")]
    public class EnemyRosterPlayModeTests : PlayModeWorldFixture
    {
        private const string RunPath = "Assets/Settings/Game/SurvivalTrialRun.asset";
        private const float FightSeconds = 30f;
        private const float PromptChargeSeconds = 8f;
        private const float HeroChase = 12f;
        private const float StartDistance = 20f;

        private UnitService _unitService;
        private ProjectileService _projectiles;
        private readonly List<Object> _tracked = new();
        private float _lastFightSeconds;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            _projectiles = ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: false);
        }

        [UnityTest]
        public IEnumerator WaveSetup_WarmsKits_WithoutPublishingOrLeakingEnemies()
        {
            SpawnHero();
            var nextSeedWithoutWarmup = SpawnHero().DecisionSeed;
            _unitService.Clear();
            yield return null;

            var hero = SpawnHero();
            var log = new SpawnLog();
            log.Bind(_unitService, () => hero.Id);
            log.Begin(Time.time);
            var registryChanges = 0;
            var activeShips = _unitService.ActiveRegistry.ActiveShips;
            activeShips.OnAdd += _ => registryChanges++;
            activeShips.OnRemove += _ => registryChanges++;

            var holder = Track(new GameObject("Wave setup"));
            holder.SetActive(false);
            var director = holder.AddComponent<WaveDirector>();
            director.Configure(new[] { new SectorPhase { seconds = 1f, sendsWaves = true } });

            foreach (var dealt in Deal())
            {
                var before = SceneObjects().ToHashSet();
                var randomState = Random.state;
                var context = new SectorBuildContext(_unitService, null, true, null, default, hero: hero, dealt: dealt);
                Assert.That(director.Build(context).MoveNext(), Is.False, dealt.Name);

                Assert.That(Random.state, Is.EqualTo(randomState), dealt.Name);
                Assert.That(activeShips, Is.EquivalentTo(new[] { hero }), dealt.Name);
                Assert.That(registryChanges, Is.Zero, dealt.Name);
                Assert.That(log.Entries(), Is.Empty, dealt.Name);
                Assert.That(_projectiles.ActiveCount, Is.Zero, dealt.Name);

                var warmed = Object.FindObjectsByType<Ship>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                    .Where(ship => !before.Contains(ship.gameObject)).ToArray();
                var expectedKits = dealt.Faction.Waves(false)
                    .SelectMany(recipe => recipe.minions.Select(entry => entry.kit).Append(recipe.rival.kit))
                    .Append(dealt.Faction.Rival.kit).Append(dealt.Faction.Minion.kit).ToHashSet();
                var mountedKits = warmed.Select(ship => ship.Weapons.PrimaryMountPrefab
                    ? ship.Weapons.PrimaryMountPrefab : ship.Weapons.SecondaryMountPrefab).ToHashSet();
                Assert.That(mountedKits, Is.EquivalentTo(expectedKits), dealt.Name);
                Assert.That(warmed.All(ship => !ship.gameObject.activeInHierarchy), Is.True, dealt.Name);

                var solvers = warmed.Select(ship => ((AIFlight)ship.Flight).Navigator.solver).ToArray();
                Assert.That(solvers.All(solver => solver.Obstacles.IsCreated), Is.True, dealt.Name);
                var fitted = warmed.SelectMany(ship => ship.GetComponentsInChildren<MeshCollider>(true))
                    .Select(collider => collider.sharedMesh).Where(mesh => mesh && !EditorUtility.IsPersistent(mesh))
                    .Distinct().ToArray();
                Assert.That(fitted, Is.Not.Empty, dealt.Name);

                yield return null;
                yield return null;

                Assert.That(SceneObjects(), Is.EquivalentTo(before), dealt.Name);
                Assert.That(fitted.All(mesh => !mesh), Is.True, dealt.Name);
                Assert.That(solvers.All(solver => !solver.Obstacles.IsCreated), Is.True, dealt.Name);
            }

            Assert.That(SpawnHero().DecisionSeed, Is.EqualTo(nextSeedWithoutWarmup));
            Assert.That(log.Entries(), Has.Count.EqualTo(1));
        }

        private static GameObject[] SceneObjects() =>
            Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None);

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
        public IEnumerator HeatGunCoupledMpc_CoolsAndResumesFiringAfterVenting(
            [Values("bastion:The Anvil:rival", "shoal:Flush:minion:1")] string spec)
        {
            var rank = HeatGun(spec);
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var enemy = SpawnEnemy(rank, rank.Loadout, null);

            var lasers = enemy.Weapons.Primary as Lasers;
            Assert.IsTrue(lasers, $"{spec} mounts lasers");

            var shots = 0;
            enemy.Weapons.Fired += firedSlot =>
            {
                if (firedSlot == WeaponSlot.Primary) shots++;
            };

            const float untilVentSeconds = 35f;
            for (var elapsed = 0f; elapsed < untilVentSeconds && !(shots > 0 && lasers.Venting); elapsed += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(lasers.Venting, $"{spec} vents after firing");
            Assert.Greater(shots, 0, $"{spec} fired until venting latched");

            var shotsAtVent = shots;
            const float resumeSeconds = 15f;
            for (var resumed = 0f; resumed < resumeSeconds && (lasers.Venting || shots <= shotsAtVent); resumed += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(lasers.Venting, $"{spec} cleared venting");
            Assert.Greater(shots, shotsAtVent, $"{spec} resumed firing after the vent");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator SectorElite_SpawnsWithItsProfilesKit_AndFiresItsWeapon(
            [Values("shoal", "bastion", "veil")] string factionId)
        {
            var dealt = Deal().Single(sector => sector.Faction.id == factionId);
            using var director = new SerializedObject(dealt.Layout.Spawners.OfType<WaveDirector>().Single());
            var profile = (EliteProfile)director.FindProperty("eliteProfile").objectReferenceValue;
            Assert.IsTrue(profile, $"{dealt.Name} ends at an elite");
            var faction = dealt.Faction;

            var mods = new LullModStack();
            foreach (var mod in profile.Mods) mods.Add(mod);
            var elite = new FactionRank(faction.EliteShip, profile.Primary, faction.ElitePilot, null);
            yield return FlyAndFire(elite, new ShipLoadout(elite.ship, profile.Primary, profile.Secondary),
                $"{factionId} elite ({profile.name})", mods);
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator ShoalElite_FiresPrimaryAndHarpoonTrawl()
        {
            var dealt = Deal().Single(sector => sector.Faction.id == "shoal");
            using var director = new SerializedObject(dealt.Layout.Spawners.OfType<WaveDirector>().Single());
            var profile = (EliteProfile)director.FindProperty("eliteProfile").objectReferenceValue;
            Assert.IsTrue(profile, "shoal sector ends at an elite");
            Assert.AreEqual("ShoalElite", profile.name);
            var primary = WeaponAt("Enemies/Shoal/ShoalAceRippers");
            var trawl = WeaponAt("Enemies/Shoal/ShoalHarpoonTrawl");
            Assert.AreSame(primary, profile.Primary, "ShoalElite's weapon");
            Assert.AreSame(trawl, profile.Secondary, "ShoalElite's ordnance");

            var faction = dealt.Faction;
            var mods = new LullModStack();
            foreach (var mod in profile.Mods) mods.Add(mod);
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var elite = SpawnEnemy(new FactionRank(faction.EliteShip, profile.Primary, faction.ElitePilot, null),
                new ShipLoadout(faction.EliteShip, profile.Primary, profile.Secondary), mods);
            Assert.AreSame(primary, elite.Weapons.PrimaryMountPrefab, "the elite mounts ShoalAceRippers");
            Assert.AreSame(trawl, elite.Weapons.SecondaryMountPrefab, "the elite mounts ShoalHarpoonTrawl");

            var primaryFired = false;
            var secondaryFired = false;
            elite.Weapons.Fired += slot =>
            {
                if (slot == WeaponSlot.Primary) primaryFired = true;
                if (slot == WeaponSlot.Secondary) secondaryFired = true;
            };
            var senses = ((AIFlight)elite.Flight).context.Senses;
            var sawHero = false;
            for (var elapsed = 0f; elapsed < FightSeconds && !(primaryFired && secondaryFired);
                 elapsed += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                sawHero |= senses.Target == hero;
            }

            Assert.IsTrue(sawHero, "the Shoal elite acquires the hero");
            Assert.IsTrue(primaryFired, $"ShoalAceRippers fires within {FightSeconds} s");
            Assert.IsTrue(secondaryFired, $"ShoalHarpoonTrawl fires within {FightSeconds} s");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator VeilElite_DropsVeilIonMinesWithoutBreakingStealth()
        {
            var dealt = Deal().Single(sector => sector.Faction.id == "veil");
            using var director = new SerializedObject(dealt.Layout.Spawners.OfType<WaveDirector>().Single());
            var profile = (EliteProfile)director.FindProperty("eliteProfile").objectReferenceValue;
            Assert.IsTrue(profile, "veil sector ends at an elite");
            Assert.AreEqual("VeilElite", profile.name);
            var mines = WeaponAt("Enemies/Veil/VeilIonMines");
            Assert.AreSame(mines, profile.Secondary, "VeilElite's ordnance");

            var faction = dealt.Faction;
            var mods = new LullModStack();
            foreach (var mod in profile.Mods) mods.Add(mod);
            var hero = SpawnHero();
            hero.Damage.AlwaysInvulnerable = true;
            var elite = SpawnEnemy(new FactionRank(faction.EliteShip, profile.Primary, faction.ElitePilot, null),
                new ShipLoadout(faction.EliteShip, profile.Primary, profile.Secondary), mods);
            Assert.AreSame(mines, elite.Weapons.SecondaryMountPrefab, "the elite mounts VeilIonMines");
            var stealth = elite.Keystone as Stealth;
            Assert.IsTrue(stealth && stealth.HasMirage, "the Veil elite carries Mirage Split");
            Assert.IsFalse(elite.Lock.IsConcealed, "the elite arrives visible");
            stealth.TriggerMirage(elite.Kinematics);
            Assert.IsTrue(elite.Lock.IsConcealed, "Mirage Split conceals the elite");

            var splitAt = Time.fixedTime;
            var secondaryFired = false;
            var concealedOnShot = false;
            var secondsToMine = 0f;
            elite.Weapons.Fired += slot =>
            {
                if (slot != WeaponSlot.Secondary || secondaryFired) return;
                secondaryFired = true;
                concealedOnShot = elite.Lock.IsConcealed;
                secondsToMine = Time.fixedTime - splitAt;
            };
            for (var elapsed = 0f; elapsed < FightSeconds && !secondaryFired; elapsed += Time.fixedDeltaTime)
            {
                Chase(hero, elite);
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(secondaryFired, $"VeilIonMines fires within {FightSeconds} s");
            Assert.That(secondsToMine, Is.GreaterThanOrEqualTo(1f - Time.fixedDeltaTime));
            Assert.IsTrue(concealedOnShot, "the mine leaves while the elite is concealed");
            yield return new WaitForFixedUpdate();
            Assert.IsTrue(elite && elite.Lock.IsConcealed, "the mine does not break stealth on the next fixed step");
        }

        [UnityTest]
        [Timeout(360000)]
        public IEnumerator RailgunKits_FireOnThreeBackToBackRuns()
        {
            var (faction, killBox) = Recipe("veil:Kill Box");
            var stock = AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Railgun.prefab");
            Assert.IsTrue(stock, "stock Railgun");

            var dealt = Deal().Single(sector => sector.Faction.id == "veil");
            EliteProfile profile;
            using (var director = new SerializedObject(dealt.Layout.Spawners.OfType<WaveDirector>().Single()))
                profile = (EliteProfile)director.FindProperty("eliteProfile").objectReferenceValue;
            Assert.IsTrue(profile, "veil sector ends at an elite");
            var mods = new LullModStack();
            foreach (var mod in profile.Mods) mods.Add(mod);
            var elite = new FactionRank(faction.EliteShip, profile.Primary, faction.ElitePilot, null);
            var eliteLoadout = new ShipLoadout(elite.ship, profile.Primary, profile.Secondary);

            for (var run = 0; run < 3; run++)
            {
                yield return FlyAndFire(faction.Rival.Wielding(killBox.rival.kit), null, $"veil:Kill Box run {run}");
                AssertPrompt($"veil:Kill Box run {run}");
                yield return ResetFight();
                yield return FlyAndFire(elite, eliteLoadout, $"veil elite run {run}", mods);
                AssertPrompt($"veil elite run {run}");
                yield return ResetFight();
                yield return FlyAndFire(faction.Rival.Wielding(stock), null, $"stock Railgun run {run}");
                AssertPrompt($"stock Railgun run {run}");
                yield return ResetFight();
            }
        }

        private void AssertPrompt(string who) =>
            Assert.That(_lastFightSeconds, Is.LessThan(PromptChargeSeconds),
                $"{who} fired at {_lastFightSeconds:F2}s");

        private IEnumerator ResetFight()
        {
            _unitService.Clear();
            yield return null;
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
            var senses = ((AIFlight)enemy.Flight).context.Senses;
            var fired = false;
            var sawHero = false;
            var elapsed = 0f;
            enemy.Weapons.Fired += firedSlot => fired |= firedSlot == slot;
            for (; elapsed < FightSeconds && !fired; elapsed += Time.fixedDeltaTime)
            {
                if (chases) Chase(hero, enemy);
                yield return new WaitForFixedUpdate();
                sawHero |= senses.Target == hero;
            }

            _lastFightSeconds = elapsed;
            TestContext.WriteLine($"{who} fired={(fired ? "yes" : "no")} at {elapsed:F2}s");
            Assert.IsTrue(sawHero, $"{who} acquires the hero as its target");
            Assert.IsTrue(fired, $"{who} fires its {rank.kit.name} within {FightSeconds} s");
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

        private static FactionRank HeatGun(string spec)
        {
            var parts = spec.Split(':');
            var (faction, dealt) = Recipe($"{parts[0]}:{parts[1]}");
            return parts[2] == "rival"
                ? faction.Rival.Wielding(dealt.rival.kit)
                : faction.Minion.Wielding(dealt.minions[int.Parse(parts[3])].kit);
        }

        private static (Faction faction, WaveRecipe recipe) Recipe(string key)
        {
            var parts = key.Split(':');
            var faction = Deal().Select(dealt => dealt.Faction).Single(f => f.id == parts[0]);
            return (faction, faction.waves.Single(recipe => recipe.name == parts[1]));
        }

        private static WeaponComponent WeaponAt(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private static DealtSector[] Deal()
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(RunPath);
            Assert.IsTrue(run, RunPath);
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
