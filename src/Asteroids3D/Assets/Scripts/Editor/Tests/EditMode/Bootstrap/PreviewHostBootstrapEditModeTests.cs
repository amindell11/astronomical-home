using System.Linq;
using Game;
using Game.Preview;
using Game.Preview.Fixtures;
using Game.Preview.Targets;
using NUnit.Framework;
using Substrate.Services.Locales;
using UI.Projection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Asteroids.Fields;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using Substrate.Sessions;

namespace Tests.EditMode.Bootstrap
{
    [Category("Bootstrap")]
    public class PreviewHostBootstrapEditModeTests
    {
        private PreviewHost host;

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host.gameObject);
        }

        [TestCase(PreviewEntry.RunRecap)]
        [TestCase(PreviewEntry.Combat)]
        public void BuildHost_AssignsEntryTheShippedGameHostAndTheFixtureSectors(PreviewEntry entry)
        {
            host = PreviewHostBootstrap.BuildHost(entry);

            Assert.AreEqual(entry, host.Entry);
            Assert.IsFalse(host.gameObject.activeSelf, "the host waits for play mode to take the snapshot");
            Assert.AreEqual(PreviewHostBootstrap.GameHostPath, AssetDatabase.GetAssetPath(host.gameHostPrefab),
                "Playtest runs the GameHost prefab the boot scene instances");
            Assert.IsTrue(host.sessionProfile.presentation, "the preview shows presentation");
            var run = host.gameHostPrefab.sessionProfile.run;
            Assert.That(host.sessionProfile.run, Is.SameAs(run), "Replay flies the game's own sector run");
            Assert.That(host.crowdedJumpSectors.Select(fixture => fixture.layout.name),
                Is.EqualTo(new[] { "CrowdedJumpDeparture", "CrowdedJumpArrival" }));
            Assert.That(host.crowdedJumpSectors.Select((fixture, position) => fixture.Resolve(position).Locale.name),
                Is.EqualTo(new[] { "IllustratedBlue", "CopperTurquoise" }));
            var hud = new[] { host.hudQuietSector, host.hudExtractionSector };
            Assert.That(hud.Select(fixture => fixture.layout.name),
                Is.EqualTo(new[] { "HudQuietSector", "HudExtractionSector" }));
            Assert.AreEqual("EliteSector1", host.sector1EliteSector.layout.name);
            Assert.AreEqual("EliteSector2", host.sector2EliteSector.layout.name);
            Assert.AreEqual("BossSector", host.bossSector.layout.name);
            var fixtures = AssetDatabase.LoadAssetAtPath<PreviewFixtures>(PreviewHostBootstrap.FixturesPath).Entries;
            var flown = host.crowdedJumpSectors.Concat(hud)
                .Append(host.bossSector).Append(host.sector1EliteSector).Append(host.sector2EliteSector)
                .Append(host.crowdedFightSector).ToArray();
            Assert.That(flown, Is.EquivalentTo(fixtures), "each host field is that layout's fixture entry");
            Assert.That(fixtures.Where(fixture => fixture.layout.name != "CrowdedJumpArrival")
                    .Select(fixture => fixture.Resolve(0).Locale.name),
                Is.All.EqualTo("IllustratedBlue"), "every fixture but the jump's arrival shows Illustrated Blue");
            using var bossDirector = new SerializedObject(host.bossSector.layout.Spawners.OfType<WaveDirector>().Single());
            Assert.That(bossDirector.FindProperty("eliteProfile").objectReferenceValue.name, Is.EqualTo("BastionBoss"),
                "the boss fixture's own wave director ends at the boss");
        }

        [Test]
        public void CombatDeal_WithNoPick_LeavesTheGameHostDealing()
        {
            host = PreviewHostBootstrap.BuildHost(PreviewEntry.Combat);

            Assert.That(host.combatSector, Is.EqualTo(PreviewHost.WholeRun));
            Assert.IsFalse(host.combatLocale);
            Assert.IsNull(host.CombatDeal());
        }

        [TestCase(1, "CoralSunset")]
        [TestCase(PreviewHost.WholeRun, "CoralSunset")]
        [TestCase(1, null)]
        public void CombatDeal_FliesTheSectorPickAlone_InTheLocalePick_AndLeavesTheRunAsset(int sector, string locale)
        {
            var run = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath).sessionProfile.run;
            var shippedLocales = run.Sectors.Select(source => source.Locales.ToArray()).ToArray();
            var picked = locale == null ? null : AssetDatabase.LoadAssetAtPath<LocaleSky>($"Assets/Prefabs/Locales/{locale}.prefab");
            host = PreviewHostBootstrap.BuildHost(PreviewEntry.Combat, sector, picked);

            var combat = host.CombatDeal()(new System.Random(0));

            var flown = sector == PreviewHost.WholeRun ? run.Sectors.ToArray() : new[] { run.Sectors[sector] };
            Assert.That(combat.Select(dealt => dealt.Layout), Is.EqualTo(flown), "the written order, or the pick alone");
            foreach (var dealt in combat)
            {
                if (picked) Assert.AreSame(picked, dealt.Locale, dealt.Name);
                else Assert.That(dealt.Layout.Locales, Has.Member(dealt.Locale), dealt.Name);
            }
            Assert.That(combat.Select(dealt => dealt.Position), Is.EqualTo(Enumerable.Range(0, combat.Count)),
                "each dealt sector lands at its index in the deal");
            Assert.That(run.Sectors.Select(source => source.Locales.ToArray()), Is.EqualTo(shippedLocales),
                "a pick never writes to the run asset");
        }

        [TestCase(0)]
        [TestCase(int.MinValue)]
        public void CombatDeal_FliesThePickedAsteroidLayoutSeed_WithoutChangingNormalDeals(int seed)
        {
            const int sector = 1;
            host = PreviewHostBootstrap.BuildHost(PreviewEntry.Combat, sector, asteroidLayoutSeed: seed);
            var run = host.gameHostPrefab.sessionProfile.run;

            var deal = host.CombatDeal()(new System.Random(2)).Single();

            Assert.AreSame(run.Sectors[sector], deal.Layout);
            Assert.That(deal.AsteroidLayoutSeed, Is.EqualTo(seed));
            Assert.That(run.InOrder().Select(visit => visit.AsteroidLayoutSeed), Is.All.Null);

            host.CombatAsteroidLayoutSeed = null;
            Assert.IsNull(host.CombatDeal()(new System.Random(2)).Single().AsteroidLayoutSeed);
        }

        [Test]
        public void CombatDeal_SectorPickWithNoLocale_DrawsEachRunsLocaleFromThatSectorsList()
        {
            var run = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath).sessionProfile.run;
            host = PreviewHostBootstrap.BuildHost(PreviewEntry.Combat, 1);
            var deal = host.CombatDeal();
            var random = new System.Random(0);

            var runs = Enumerable.Range(0, 20).Select(_ => deal(random).Single()).ToArray();

            Assert.That(run.Sectors[1].Locales.Count, Is.GreaterThan(1), "test premise: the picked sector lists several locales");
            Assert.That(runs.Select(dealt => dealt.Name), Is.All.EqualTo(run.Sectors[1].name), "the Sector pick stays fixed");
            Assert.That(runs.Select(dealt => dealt.Locale).Distinct(), Is.EquivalentTo(run.Sectors[1].Locales),
                "successive runs draw every locale the sector lists, not only its first");
        }

        [Test]
        public void CombatDeal_LocalePickOverTheWholeRun_FliesTheWrittenOrderEachRun_AndKeepsTheLocale()
        {
            var run = AssetDatabase.LoadAssetAtPath<GameHost>(PreviewHostBootstrap.GameHostPath).sessionProfile.run;
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>("Assets/Prefabs/Locales/CoralSunset.prefab");
            host = PreviewHostBootstrap.BuildHost(PreviewEntry.Combat, PreviewHost.WholeRun, locale);
            var deal = host.CombatDeal();
            var random = new System.Random(0);

            var runs = Enumerable.Range(0, 20).Select(_ => deal(random)).ToArray();

            Assert.That(runs.SelectMany(dealt => dealt).Select(dealt => dealt.Locale), Is.All.SameAs(locale),
                "the Locale pick stays fixed");
            foreach (var dealt in runs)
                Assert.That(dealt.Select(sector => sector.Layout), Is.EqualTo(run.Sectors), "every run flies the written order");
        }

        [Test]
        public void CombatDeal_SectorAndLocalePicks_FlyTheSameVisitEveryRun()
        {
            var locale = AssetDatabase.LoadAssetAtPath<LocaleSky>("Assets/Prefabs/Locales/CoralSunset.prefab");
            host = PreviewHostBootstrap.BuildHost(PreviewEntry.Combat, 1, locale);
            var deal = host.CombatDeal();
            var random = new System.Random(0);

            var runs = Enumerable.Range(0, 5).Select(_ => deal(random).Single()).ToArray();

            Assert.That(runs.Select(dealt => (dealt.Name, dealt.Locale, dealt.Position)).Distinct().Count(), Is.EqualTo(1));
            Assert.AreEqual(0, runs[0].Position, "a picked sector flies alone at position 0");
        }

        [Test]
        public void Locales_ListsEveryLocalePrefabInTheLocalesFolder_ByName()
        {
            var locales = PreviewHostBootstrap.Locales();

            var names = locales.Select(locale => locale.name).ToArray();
            Assert.That(names, Is.SupersetOf(new[]
                { "BlueCrescent", "CopperTurquoise", "CoralSunset", "CyanAurora", "IllustratedBlue", "VerdantGiant" }));
            Assert.That(names, Is.EqualTo(names.OrderBy(name => name)), "listed by name");
            Assert.That(locales.Select(locale => AssetDatabase.GetAssetPath(locale)), Is.All.StartWith("Assets/Prefabs/Locales/"));
        }

        [Test]
        public void Activate_SnapshotsTheFeelsTheGameShips_ThenActivatesTheHost()
        {
            host = PreviewHostBootstrap.BuildHost();
            var snapshot = FeelSnapshot.instance;
            try
            {
                PreviewHostBootstrap.Activate(host, snapshot);

                Assert.IsTrue(host.gameObject.activeSelf);
                var game = host.gameHostPrefab;
                var canopy = AssetDatabase.LoadAssetAtPath<CanopyProjectionProfile>("Assets/Settings/UI/CanopyProjection.asset");
                Assert.That(HudTarget.CanopyProfile(game), Is.SameAs(canopy), "the rig's canopy prefab ships it");
                foreach (var feel in TuningTarget.ProfilesOfAll(game).Append(canopy))
                    Assert.IsFalse(snapshot.HasUnsavedEdits(feel), $"{feel.name} is under the snapshot");
            }
            finally
            {
                snapshot.Close();
            }
        }

        [Test]
        public void BootScene_InstancesTheGameHostPrefab_WithNoOverrides()
        {
            const string scenePath = "Assets/Scenes/InitScene.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var bootHost = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<GameHost>(true)).Single(h => h);
                Assert.AreEqual(PreviewHostBootstrap.GameHostPath,
                    AssetDatabase.GetAssetPath(PrefabUtility.GetCorrespondingObjectFromSource(bootHost)));
                Assert.IsFalse(PrefabUtility.HasPrefabInstanceAnyOverrides(bootHost.gameObject, false),
                    "Playtest runs the prefab, so a boot-scene override would split it from the shipped game");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
