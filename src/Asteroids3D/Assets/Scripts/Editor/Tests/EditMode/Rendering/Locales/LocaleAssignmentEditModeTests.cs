using System.Collections.Generic;
using System.Linq;
using Game;
using NUnit.Framework;
using Substrate.Sectors.Factions;
using Substrate.Services.Locales;
using Substrate.Sessions;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace Tests.EditMode.Rendering.Locales
{
    /// <summary>
    /// The boot scene carries no sky, so every look the player sees comes from a locale prefab: each
    /// named row of an authored sector run names one, each faction a Random row can be dealt lists its own,
    /// and the host names the idle locale shown between sectors.
    /// Runs built at runtime (headless and RL sessions, which never show locales) are exempt.
    /// </summary>
    [Category("Sectors")]
    public class LocaleAssignmentEditModeTests
    {
        private static string[] SectorRunPaths() => AssetDatabase.FindAssets($"t:{nameof(SectorRun)}")
            .Select(AssetDatabase.GUIDToAssetPath).ToArray();

        [TestCaseSource(nameof(SectorRunPaths))]
        public void AuthoredSectorRun_NamesALocalePrefabOnEveryNamedRowAndFactionList(string runPath)
        {
            var run = AssetDatabase.LoadAssetAtPath<SectorRun>(runPath);
            Assert.That(run.Sectors, Is.Not.Empty, $"{runPath}: an authored run flies at least one sector.");
            for (var i = 0; i < run.Sectors.Count; i++)
                if (!run.Sectors[i].random)
                    AssertLocalePrefab(run.Sectors[i].locale, $"{runPath} row {i}");
            if (!run.Sectors.Any(row => row.random)) return;
            var seen = new HashSet<Faction>();
            for (var i = 0; i < run.Sectors.Count; i++)
            {
                var faction = run.Sectors[i].faction;
                if (!faction || !seen.Add(faction)) continue;
                Assert.That(faction.locales, Is.Not.Empty, $"{faction.name} lists no locale a Random row can draw.");
                for (var locale = 0; locale < faction.locales.Length; locale++)
                    AssertLocalePrefab(faction.locales[locale], $"{faction.name} locale {locale}");
            }
        }

        [Test]
        public void BootHost_NamesAnIdleLocalePrefab()
        {
            const string scenePath = "Assets/Scenes/InitScene.unity";
            var scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                var host = scene.GetRootGameObjects().Select(g => g.GetComponentInChildren<GameHost>(true)).Single(h => h);
                AssertLocalePrefab(host.sessionProfile.idleLocale, $"{scenePath} GameHost idle locale");
            }
            finally
            {
                EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void AssertLocalePrefab(LocaleSky locale, string owner)
        {
            Assert.IsTrue(locale, $"{owner}: no locale assigned, so it would render on black.");
            Assert.IsTrue(PrefabUtility.IsPartOfPrefabAsset(locale),
                $"{owner}: locale '{locale.name}' must be a prefab asset, not a scene object.");
        }
    }
}
