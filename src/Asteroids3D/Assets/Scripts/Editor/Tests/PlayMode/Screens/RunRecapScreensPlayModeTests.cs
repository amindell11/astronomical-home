#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using Combat.Weapons;
using Game.Runs;
using NUnit.Framework;
using UI.Recap;
using UI.Screens;
using UI.Screens.Windows;
using Ships;
using Ships.Loadout;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Screens
{
    [Category("UI"), Category("RequiresLfsPng")]
    public class RunRecapScreensPlayModeTests : PlayModeInputTestFixture
    {
        private const string FeelPath = "Assets/Settings/UI/RecapFeel.asset";

        private RunRecapScreen screen;
        private RecapFeelProfile feel;
        private float timeScale;
        private Keyboard keyboard;
        private GameObject playbackOwner;
        private RecapFeelProfile instantFeel;

        public override void Setup()
        {
            base.Setup();
            timeScale = Time.timeScale;
            keyboard = InputSystem.AddDevice<Keyboard>();
            feel = AssetDatabase.LoadAssetAtPath<RecapFeelProfile>(FeelPath);
            Assert.IsTrue(feel, $"feel profile asset at {FeelPath}");
        }

        public override void TearDown()
        {
            if (screen) Object.Destroy(screen.gameObject);
            if (playbackOwner) Object.Destroy(playbackOwner);
            if (instantFeel) Object.Destroy(instantFeel);
            Time.timeScale = timeScale;
            base.TearDown();
        }

        // The board slides on capped frame time, so a slow graphics frame can stretch it past its nominal length.
        private static IEnumerator Settle(Func<bool> done)
        {
            var deadline = Time.realtimeSinceStartup + 3f;
            while (!done() && Time.realtimeSinceStartup < deadline) yield return null;
        }

        private Text TextAt(string path) => screen.transform.Find("Panels/" + path).GetComponent<Text>();

        private void Play(RecapOutcomeContext context, RecapFeelProfile profile = null)
        {
            screen = RunRecapScreen.Create(null, context, null);
            screen.StartCoroutine(RecapPlayback.Run(new RecapOutcomeSequence(profile ? profile : feel, context),
                screen.Apply, () => screen.Continued || screen.Relaunched));
        }

        [Test]
        public void EveryOfferedWeapon_HasARecapIcon()
        {
            var icons = RecapWeaponIcons.Load();
            var offer = AssetDatabase.LoadAssetAtPath<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
            foreach (var weapon in offer.weapons) Assert.IsTrue(icons.Find(weapon.name), weapon.name);
            Assert.IsNull(icons.Find(""));
            Assert.IsNull(icons.Find("Removed historical weapon"));
        }

        [Test]
        public void EveryPlayableChassis_HasANonEmptyTransparentSilhouette()
        {
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs/Ships" }))
            {
                var ship = AssetDatabase.LoadAssetAtPath<Ship>(AssetDatabase.GUIDToAssetPath(guid));
                if (!ship || ship.name == "ShipBase") continue;
                var icon = Resources.Load<Texture2D>(RunRecapScreen.SilhouetteFolder + "/" + ship.name);
                Assert.IsNotNull(icon, ship.name);
                var pixels = new Texture2D(2, 2);
                try
                {
                    pixels.LoadImage(File.ReadAllBytes(AssetDatabase.GetAssetPath(icon)));
                    var ink = pixels.GetPixels32().Count(pixel => pixel.a > 128);
                    Assert.That(ink, Is.InRange(50, pixels.width * pixels.height / 2), ship.name);
                }
                finally { Object.DestroyImmediate(pixels); }
            }
        }

        [UnityTest]
        public IEnumerator SectorRecap_ShowsSectorKillsAndTime_WithoutScoreboard()
        {
            Play(RecapOutcomeContext.Extraction(new[] { "Valis", "Crimson" }, 2, 222.8f));
            yield return null;
            Assert.AreEqual("EXTRACTED", TextAt("Recap/Body/Outcome").text);
            Assert.AreEqual("Orbitron-Medium", TextAt("Recap/Body/Outcome").font.name);
            Assert.AreEqual("2", TextAt("Recap/Body/Kills").text);
            Assert.AreEqual("SECTOR 02", TextAt("Recap/Title").text);
            Assert.AreEqual("3:42", TextAt("Recap/Body/Time").text);
            Assert.IsNull(screen.transform.Find("Panels/Scoreboard"));
            Assert.IsNull(screen.transform.Find("Panels/Actions/LaunchAgain"));
            Assert.IsNull(screen.transform.Find("OutcomeIntro"));
            var window = screen.transform.Find("Panels/Recap").GetComponent<ScreenWindow>();
            Assert.That(window.Open, Is.LessThan(1f), "the sector window opens over time");
            yield return new WaitForSecondsRealtime(feel.BreakdownInSeconds + .1f);
            Assert.AreEqual(1f, window.Open);
            screen.transform.Find("Panels/Actions/Continue").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(screen.Continued);
        }

        [UnityTest]
        public IEnumerator SectorRecap_EnterStillFliesOn_AfterAClickOffTheButton()
        {
            screen = RunRecapScreen.Create(null, RecapOutcomeContext.Extraction(Array.Empty<string>(), 1, 60f), null);
            Press(keyboard.enterKey);
            yield return null;
            Assert.IsFalse(screen.Continued, "Enter waits for the card to open");
            Release(keyboard.enterKey);
            screen.Apply(BreakdownReady());
            yield return null;

            // A click on empty space leaves nothing selected.
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            Press(keyboard.enterKey);
            yield return null;
            Assert.IsTrue(screen.Continued, "the card's own key flies on to the next sector");
            Release(keyboard.enterKey);
        }

        [UnityTest]
        public IEnumerator Victory_ShowsGreenOutcome_AndOpensTheScoreboardInFront()
        {
            yield return RunEnding(true);
        }

        [UnityTest]
        public IEnumerator Defeat_ShowsRedOutcomeAndOnlyClearedSectors()
        {
            yield return RunEnding(false);
        }

        [UnityTest]
        public IEnumerator BannerHold_CentresShipLost_AndRaisesVictory()
        {
            yield return AssertBannerHold(false, Vector2.zero, new Vector2(0f, 16f));
            yield return AssertBannerHold(true, new Vector2(0f, 140f), new Vector2(0f, 156f));
        }

        private IEnumerator AssertBannerHold(bool victory, Vector2 introAt, Vector2 headlineAt)
        {
            if (screen)
            {
                Object.Destroy(screen.gameObject);
                screen = null;
                yield return null;
            }

            var board = new Scoreboard(Array.Empty<Scoreboard.Row>(),
                new Scoreboard.Row(victory ? 1 : 0, 0, 12f, DateTime.UtcNow));
            screen = RunRecapScreen.Create(null, victory
                ? RecapOutcomeContext.Victory(Array.Empty<string>(), 1, 1, board)
                : RecapOutcomeContext.Defeat(Array.Empty<string>(), 0, 1, board, Vector2.zero), null);
            yield return null;
            screen.Apply(new RecapState(RecapPhase.BannerHold, 0f, 0f, true, false, 1f, true, 0f, false));
            var intro = (RectTransform)screen.transform.Find("OutcomeIntro");
            var headline = screen.GetComponentsInChildren<Text>(true).Single(text => text.name == "Outcome");
            var title = victory ? "VICTORY" : "SHIP LOST";
            Assert.AreEqual(title, headline.text);
            Assert.AreSame(screen.transform, headline.transform.parent, title);
            Assert.AreEqual(1f, intro.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(introAt, intro.anchoredPosition, title);
            Assert.AreEqual(headlineAt, (Vector2)headline.rectTransform.localPosition, title);
            Assert.AreEqual(headlineAt, headline.rectTransform.anchoredPosition, title);
        }

        private IEnumerator RunEnding(bool victory)
        {
            var kills = Enumerable.Repeat("Nightshade", 17).ToArray();
            var cleared = victory ? 3 : 2;
            var previous = new LoadoutRow { chassis = "Valis", shield = "Light_Shield", primary = "Lasers", secondary = "Missiles" };
            var current = new LoadoutRow { chassis = "Bulwark", shield = "Bulwark_Shield", primary = "Railgun", secondary = "" };
            var board = new Scoreboard(new[] { new Scoreboard.Row(3, 25, 900, DateTime.UtcNow, previous) },
                new Scoreboard.Row(cleared, 17, 686, DateTime.UtcNow, current));
            Time.timeScale = 0f;
            Press(keyboard.spaceKey);
            Press(keyboard.wKey);
            Play(victory
                ? RecapOutcomeContext.Victory(kills, cleared, 3, board)
                : RecapOutcomeContext.Defeat(kills, cleared, 3, board, Vector2.zero));
            var details = screen.transform.Find("Panels").GetComponent<CanvasGroup>();
            var intro = screen.transform.Find("OutcomeIntro");
            var headline = screen.GetComponentsInChildren<Text>(true).Single(text => text.name == "Outcome");
            var button = screen.transform.Find("Panels/Actions/Continue").GetComponent<Button>();
            Assert.AreEqual(victory ? "VICTORY" : "SHIP LOST", headline.text);
            Assert.AreEqual(0f, details.alpha);
            Assert.IsFalse(button.IsInteractable());
            button.OnSubmit(null);
            Assert.IsFalse(screen.Continued, "the opening outcome cannot dismiss the recap");
            Assert.AreEqual(0f, intro.GetComponent<CanvasGroup>().alpha);
            var revealDelay = victory ? feel.HudFadeSeconds : Mathf.Max(feel.HudFadeSeconds, feel.DeathRevealDelaySeconds);
            yield return new WaitForSecondsRealtime(revealDelay + feel.BannerInSeconds + .1f);
            Assert.AreEqual(1f, intro.GetComponent<CanvasGroup>().alpha);
            Assert.AreEqual(0f, details.alpha, "a combat key held through the banner cannot advance it");
            Release(keyboard.wKey);
            yield return new WaitForSecondsRealtime(.2f);
            Assert.AreEqual(1f, intro.GetComponent<CanvasGroup>().alpha,
                "releasing one combat key while another stays held is not a fresh press");
            Release(keyboard.spaceKey);
            yield return null;
            yield return new WaitForSecondsRealtime(.5f);
            Assert.AreEqual(0f, details.alpha, "releasing the held key does not advance the banner");
            Press(keyboard.spaceKey);
            yield return null;
            yield return new WaitForSecondsRealtime(feel.BannerOutSeconds + feel.GapSeconds + feel.BreakdownInSeconds + .1f);
            Assert.AreEqual(1f, details.alpha, "the configured transition completes even while the key stays held");
            Assert.IsFalse(details.interactable, "the advancing press cannot also submit Continue");
            button.OnSubmit(null);
            Assert.IsFalse(screen.Continued);
            Release(keyboard.spaceKey);
            var deadline = Time.realtimeSinceStartup + .3f;
            while (!details.interactable && Time.realtimeSinceStartup < deadline) yield return null;
            yield return null;
            Assert.IsFalse(intro.gameObject.activeSelf, "the outcome fades away even while gameplay is paused");
            Assert.AreEqual(1f, details.alpha);
            Assert.IsTrue(button.IsInteractable());
            Assert.AreEqual(0f, Time.timeScale);
            Canvas.ForceUpdateCanvases();
            var outcome = TextAt("Recap/Body/Outcome");
            Assert.AreEqual(victory ? "VICTORY" : "SHIP LOST", outcome.text);
            Assert.That(victory ? outcome.color.g > outcome.color.r : outcome.color.r > outcome.color.g);
            Assert.AreEqual($"{cleared} / 3", TextAt("Recap/Body/Progress").text);
            Assert.AreEqual("17", TextAt("Recap/Body/Kills").text);
            Assert.AreEqual(17, screen.transform.Find("Panels/Recap/Body/Trophies/Content").childCount);
            foreach (var marker in screen.GetComponentsInChildren<RecapSectorMarker>())
                Assert.IsNotNull(marker.canvasRenderer, "sector markers need a renderer");
            Assert.AreEqual("2 OF 2", TextAt("Scoreboard/Corner").text);
            Assert.AreEqual("2", TextAt("Scoreboard/Body/Row2/Rank").text);
            Assert.AreEqual(cleared.ToString(), TextAt("Scoreboard/Body/Row2/Sectors").text);
            Assert.IsNotNull(screen.transform.Find("Panels/Scoreboard/Body/Row2/CurrentRun"), "this run's row is marked");
            foreach (var (number, loadout) in new[] { (1, previous), (2, current) })
            {
                var rowPath = $"Scoreboard/Body/Row{number}/";
                Assert.AreEqual(loadout.chassis, TextAt(rowPath + "Ship").text);
                var icon = screen.transform.Find("Panels/" + rowPath + "Silhouette").GetComponent<RawImage>();
                Assert.AreSame(Resources.Load<Texture2D>(RunRecapScreen.SilhouetteFolder + "/" + loadout.chassis), icon.texture);
                foreach (var (mount, weaponName) in new[] { ("Primary", loadout.primary), ("Secondary", loadout.secondary) })
                {
                    var weaponIcon = screen.transform.Find("Panels/" + rowPath + mount).GetComponent<Image>();
                    var firstIcon = (RectTransform)screen.transform.Find("Panels/Scoreboard/Body/Row1/" + mount);
                    Assert.AreEqual(firstIcon.anchoredPosition.x, weaponIcon.rectTransform.anchoredPosition.x,
                        "weapon columns align across different ship names and empty mounts");
                    Assert.AreEqual(!string.IsNullOrEmpty(weaponName), weaponIcon.enabled);
                    var weapon = string.IsNullOrEmpty(weaponName) ? null
                        : AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{weaponName}.prefab");
                    Assert.AreSame(weapon ? weapon.HudIcon : null, weaponIcon.sprite);
                }
            }
            var recorder = (RectTransform)screen.transform.Find("Panels/Recap");
            var scoreboard = (RectTransform)screen.transform.Find("Panels/Scoreboard");
            var boardWindow = scoreboard.GetComponent<ScreenWindow>();
            Assert.AreEqual(0f, boardWindow.Open,"the scoreboard waits for its button");
            Assert.IsNull(scoreboard.GetComponentInChildren<ScrollRect>());
            Assert.IsNull(screen.transform.Find("Panels/Recap/Body/Time"));
            var centred = recorder.anchoredPosition;
            screen.transform.Find("Panels/Actions/ScoreboardButton").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(screen.ScoreboardShown);
            yield return Settle(() => boardWindow.Open >= 1f);
            Assert.AreEqual(1f, boardWindow.Open, "the scoreboard opens while gameplay is paused");
            Assert.Less(recorder.anchoredPosition.x, centred.x, "the flight recorder slides aside");
            Assert.Greater(recorder.anchoredPosition.y, centred.y);
            var canvasBounds = ((RectTransform)screen.transform).rect;
            foreach (var window in new[] { recorder, scoreboard })
            {
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(screen.transform, window);
                Assert.GreaterOrEqual(bounds.min.x, canvasBounds.xMin, window.name);
                Assert.LessOrEqual(bounds.max.x, canvasBounds.xMax, window.name);
                Assert.GreaterOrEqual(bounds.min.y, canvasBounds.yMin, window.name);
                Assert.LessOrEqual(bounds.max.y, canvasBounds.yMax, window.name);
            }
            var recorderBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(screen.transform, recorder);
            var boardBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(screen.transform, scoreboard);
            Assert.IsTrue(recorderBounds.Intersects(boardBounds), "the scoreboard overlaps the recorder's corner");
            Assert.Greater(scoreboard.GetSiblingIndex(), recorder.GetSiblingIndex(), "the scoreboard draws in front");
            screen.ToggleScoreboard();
            yield return Settle(() => Vector2.Distance(recorder.anchoredPosition, centred) < .01f);
            Assert.AreEqual(0f, boardWindow.Open);
            // The getter rebuilds the position from a canvas that resized since `centred` was read.
            Assert.That(Vector2.Distance(centred, recorder.anchoredPosition), Is.LessThan(.01f));
            button.OnSubmit(null);
            Assert.IsTrue(screen.Continued);
        }

        [UnityTest]
        public IEnumerator ZeroDurationReveal_ShowsTheCardBeforeRelease_WithoutSubmittingContinue()
        {
            instantFeel = Object.Instantiate(feel);
            var properties = new SerializedObject(instantFeel);
            foreach (var field in new[] { "hudFadeSeconds", "bannerInSeconds", "bannerOutSeconds", "gapSeconds", "breakdownInSeconds" })
                properties.FindProperty(field).floatValue = 0f;
            properties.ApplyModifiedPropertiesWithoutUndo();
            Play(RecapOutcomeContext.Victory(Array.Empty<string>(), 3, 3,
                new Scoreboard(Array.Empty<Scoreboard.Row>(), new Scoreboard.Row(3, 0, 60f, DateTime.UtcNow))), instantFeel);
            yield return null;
            Press(keyboard.enterKey);
            yield return null;
            yield return null;
            var details = screen.transform.Find("Panels").GetComponent<CanvasGroup>();
            Assert.AreEqual(1f, details.alpha);
            Assert.IsFalse(details.interactable);
            Assert.IsFalse(screen.Continued);
            Release(keyboard.enterKey);
            yield return null;
            yield return null;
            Assert.IsTrue(details.interactable);
            Assert.IsFalse(screen.Continued);
        }

        [UnityTest]
        public IEnumerator ExtractionScreenOnly_KeepsTheClockAndCompletesOnce()
        {
            var context = RecapOutcomeContext.Extraction(new[] { "Valis" }, 1, 42f);
            playbackOwner = new GameObject("PlaybackOwner");
            var runner = playbackOwner.AddComponent<RunRecapScreen>();
            var completed = 0;
            Time.timeScale = .65f;
            IEnumerator ShowCard()
            {
                yield return RecapPlayback.RunScreen(new RecapOutcomeSequence(feel, context), playbackOwner.transform, null);
                completed++;
            }
            runner.StartCoroutine(ShowCard());
            yield return null;
            screen = playbackOwner.transform.GetChild(0).GetComponent<RunRecapScreen>();
            yield return new WaitForSecondsRealtime(feel.BreakdownInSeconds + .1f);
            Assert.AreEqual(.65f, Time.timeScale);
            Assert.AreEqual(0, completed, "cruise waits for the real card's Continue");
            screen.transform.Find("Panels/Actions/Continue").GetComponent<Button>().OnSubmit(null);
            yield return new WaitForSecondsRealtime(feel.BreakdownOutSeconds + .1f);
            yield return null;
            Assert.AreEqual(1, completed);
            Assert.IsFalse(screen, "completion destroys the owned screen");
            Assert.AreEqual(.65f, Time.timeScale);
        }

        [UnityTest]
        public IEnumerator CancellationDuringThePressHold_DisposesInputAndTheScreen()
        {
            var context = RecapOutcomeContext.Victory(Array.Empty<string>(), 3, 3,
                new Scoreboard(Array.Empty<Scoreboard.Row>(), new Scoreboard.Row(3, 0, 60f, DateTime.UtcNow)));
            playbackOwner = new GameObject("PlaybackOwner");
            var runner = playbackOwner.AddComponent<RunRecapScreen>();
            var cancelled = false;
            var completed = false;
            IEnumerator ShowCard()
            {
                yield return RecapPlayback.RunScreen(new RecapOutcomeSequence(feel, context), playbackOwner.transform, null,
                    cancelled: () => cancelled);
                completed = true;
            }
            var actionsBefore = InputSystem.ListEnabledActions().Count;
            runner.StartCoroutine(ShowCard());
            yield return AsyncAssert.WaitUntil(() => InputSystem.ListEnabledActions().Count > actionsBefore,
                5f, "the banner is listening for input");
            screen = playbackOwner.transform.GetChild(0).GetComponent<RunRecapScreen>();
            Assert.Greater(InputSystem.ListEnabledActions().Count, actionsBefore, "the banner is listening for input");
            cancelled = true;
            yield return null;
            yield return null;
            Assert.IsTrue(completed);
            Assert.IsFalse(screen);
            Assert.AreEqual(actionsBefore, InputSystem.ListEnabledActions().Count);
        }

        [UnityTest]
        public IEnumerator LongRun_KeepsEveryTrophy_AndOpensTheScoreboardOnThisRunsPage()
        {
            var previous = Enumerable.Range(0, 8).Select(i => new Scoreboard.Row(3, 100 + i, 900, DateTime.UtcNow)).ToArray();
            var board = new Scoreboard(previous, new Scoreboard.Row(2, 57, 600, DateTime.UtcNow));
            Play(RecapOutcomeContext.Defeat(Enumerable.Repeat("Bulwark", 57).ToArray(), 2, 3, board, Vector2.zero));
            yield return null;
            var scroll = screen.transform.Find("Panels/Recap/Body/Trophies").GetComponent<ScrollRect>();
            Assert.AreEqual(57, scroll.content.childCount);
            Assert.IsTrue(scroll.vertical);
            scroll.verticalNormalizedPosition = 0f;
            yield return null;
            Assert.Greater(scroll.content.anchoredPosition.y, 0f);
            Assert.AreEqual("9", TextAt("Scoreboard/Body/Row9/Rank").text);
            Assert.AreEqual("57", TextAt("Scoreboard/Body/Row9/Kills").text);
            Assert.AreEqual("9 OF 9", TextAt("Scoreboard/Corner").text);
            var body = screen.transform.Find("Panels/Scoreboard/Body");
            Assert.AreEqual("3 / 3", TextAt("Scoreboard/Body/Pager/Page").text, "the board opens on this run's page");
            Assert.IsTrue(body.Find("Row9").gameObject.activeSelf);
            Assert.IsNull(body.Find("Row8"));
            Assert.IsFalse(body.Find("Pager/Next").GetComponent<Button>().interactable, "no page after the last");
            body.Find("Pager/Previous").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("2 / 3", TextAt("Scoreboard/Body/Pager/Page").text);
            Assert.IsTrue(body.Find("Row5").gameObject.activeSelf);
            Assert.IsTrue(body.Find("Row8").gameObject.activeSelf);
            Assert.IsNull(body.Find("Row9"));
            Assert.IsNull(body.Find("Row4"));
        }

        [UnityTest]
        public IEnumerator LargeScoreboard_BuildsOnlyTheCurrentPage_AndRevisitsItsRank()
        {
            var previous = Enumerable.Range(0, 500)
                .Select(i => new Scoreboard.Row(3, 500 - i, 900, DateTime.UtcNow)).ToArray();
            var scores = new Scoreboard(previous, new Scoreboard.Row(2, 7, 600, DateTime.UtcNow));
            Play(RecapOutcomeContext.Defeat(Array.Empty<string>(), 2, 3, scores, Vector2.zero));
            yield return null;
            var body = screen.transform.Find("Panels/Scoreboard/Body");
            Assert.AreEqual("126 / 126", TextAt("Scoreboard/Body/Pager/Page").text);
            Assert.AreEqual("501", TextAt("Scoreboard/Body/Row501/Rank").text);
            Assert.IsNotNull(body.Find("Row501/CurrentRun"));
            Assert.AreEqual(1, body.Cast<Transform>().Count(child => child.name.StartsWith("Row")));
            body.Find("Pager/Previous").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual("125 / 126", TextAt("Scoreboard/Body/Pager/Page").text);
            Assert.AreEqual("497", TextAt("Scoreboard/Body/Row497/Rank").text);
            Assert.AreEqual("1", TextAt("Scoreboard/Body/Row500/Kills").text);
            Assert.AreEqual(4, body.Cast<Transform>().Count(child => child.name.StartsWith("Row")));
            Assert.IsNull(body.Find("Row501"));
            body.Find("Pager/Next").GetComponent<Button>().onClick.Invoke();
            Assert.IsNotNull(body.Find("Row501/CurrentRun"));
            Assert.AreEqual(1, body.Cast<Transform>().Count(child => child.name.StartsWith("Row")));
            yield return null;
            Assert.AreEqual(1, screen.GetComponentsInChildren<Transform>(true)
                .Count(child => child.name.StartsWith("Row")));
        }

        [UnityTest]
        public IEnumerator LongShipNames_EllipsizeWithinOneRow_AndLeaveEmptyWeaponSpaces()
        {
            var longName = string.Join(" ", Enumerable.Repeat("Long recorded component name", 5));
            var loadout = new LoadoutRow { chassis = longName, shield = longName, primary = longName, secondary = "" };
            var previous = Enumerable.Range(0, 4).Select(i => new Scoreboard.Row(3, 100 + i, 900, DateTime.UtcNow, loadout)).ToArray();
            var board = new Scoreboard(previous, new Scoreboard.Row(2, 1, 600, DateTime.UtcNow, loadout));
            Play(RecapOutcomeContext.Defeat(Array.Empty<string>(), 2, 3, board, Vector2.zero));
            yield return null;
            Canvas.ForceUpdateCanvases();
            var scoreboard = screen.transform.Find("Panels/Scoreboard/Body");
            scoreboard.Find("Pager/Previous").GetComponent<Button>().onClick.Invoke();
            for (var i = 1; i <= 5; i++)
            {
                if (i == 5) scoreboard.Find("Pager/Next").GetComponent<Button>().onClick.Invoke();
                var row = (RectTransform)scoreboard.Find("Row" + i);
                var ship = row.Find("Ship").GetComponent<Text>();
                StringAssert.EndsWith("…", ship.text);
                StringAssert.StartsWith(ship.text.Substring(0, ship.text.Length - 1), longName);
                Assert.LessOrEqual(ship.preferredWidth, ship.rectTransform.rect.width);
                Assert.IsFalse(row.Find("Primary").GetComponent<Image>().enabled);
                Assert.IsFalse(row.Find("Secondary").GetComponent<Image>().enabled);
                CollectionAssert.AreEquivalent(new[] { "Rank", "Ship", "Sectors", "Kills", "Time", "UnavailableIcon" },
                    row.GetComponentsInChildren<Text>(true).Select(label => label.name));
                foreach (var label in row.GetComponentsInChildren<Text>(true))
                    Assert.GreaterOrEqual(label.rectTransform.rect.height + .01f, label.preferredHeight, label.name);
                Assert.LessOrEqual(ship.rectTransform.anchoredPosition.x + ship.preferredWidth,
                    ((RectTransform)row.Find("Primary")).anchoredPosition.x);
                var secondary = (RectTransform)row.Find("Secondary");
                Assert.LessOrEqual(secondary.anchoredPosition.x + secondary.rect.width,
                    ((RectTransform)row.Find("Sectors")).anchoredPosition.x);
                if (i < RunRecapScreen.PageSize)
                    Assert.GreaterOrEqual(row.anchoredPosition.y - row.rect.height,
                        ((RectTransform)scoreboard.Find("Row" + (i + 1))).anchoredPosition.y);
            }
            Assert.AreEqual("5", TextAt("Scoreboard/Body/Row5/Rank").text);
        }

        [UnityTest]
        public IEnumerator Scoreboard_HasAnOpaqueBody_AndItsHeadingsShareOneBaseline()
        {
            var board = new Scoreboard(Array.Empty<Scoreboard.Row>(), new Scoreboard.Row(2, 1, 600, DateTime.UtcNow));
            Play(RecapOutcomeContext.Defeat(Array.Empty<string>(), 2, 3, board, Vector2.zero));
            yield return null;
            Assert.AreEqual(1f, screen.transform.Find("Panels/Scoreboard/Back").GetComponent<ChamferedShape>().color.a,
                "the Flight Recorder behind does not show through");
            var columns = screen.transform.Find("Panels/Scoreboard/Body/Columns");
            var baselines = new[] { "Rank", "ShipHeading", "LoadoutHeading", "Sectors", "Kills", "Time" }
                .Select(heading => ((RectTransform)columns.Find(heading)).anchoredPosition.y).ToArray();
            Assert.That(baselines, Is.All.EqualTo(baselines[0]));
        }

        [UnityTest]
        public IEnumerator LaunchAgain_LeadsDefeatAndVictory_AndShowsTheStartingLoadout()
        {
            var events = new GameObject("EventSystem", typeof(EventSystem));
            try
            {
                foreach (var victory in new[] { false, true })
                {
                    yield return BuildRunOutcome(victory, "Bulwark", "Railgun", "Missiles");
                    screen.Apply(BreakdownReady());
                    yield return null;
                    AssertRunActions(victory, withIcons: true);
                    if (victory) continue;
                    screen.transform.Find("Panels/Actions/LaunchAgain").GetComponent<Button>().onClick.Invoke();
                    Assert.IsTrue(screen.Relaunched);
                    Assert.IsFalse(screen.Continued);
                }

                yield return BuildRunOutcome(true, null, null, "no such weapon");
                screen.Apply(BreakdownReady());
                yield return null;
                AssertRunActions(true, withIcons: false);
            }
            finally
            {
                if (events) Object.DestroyImmediate(events);
            }
        }

        [UnityTest]
        public IEnumerator Hangar_DismissesOnClickEscapeAndEast_OnlyWhenTheBreakdownIsReady()
        {
            yield return BuildRunOutcome(false, "Bulwark", "Lasers", "Missiles");
            Press(keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(screen.Continued, "escape before the breakdown does not leave");
            Assert.IsFalse(screen.Relaunched);
            Release(keyboard.escapeKey);
            yield return null;
            screen.Apply(BreakdownReady());
            yield return null;
            Press(keyboard.escapeKey);
            yield return null;
            Assert.IsTrue(screen.Continued);
            Assert.IsFalse(screen.Relaunched);
            Release(keyboard.escapeKey);

            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return BuildRunOutcome(true, "Valis", "Lasers", "Grenades");
            Press(gamepad.buttonEast);
            yield return null;
            Assert.IsFalse(screen.Continued, "east before the breakdown does not leave");
            Release(gamepad.buttonEast);
            yield return null;
            screen.Apply(BreakdownReady());
            yield return null;
            Press(gamepad.buttonEast);
            yield return null;
            Assert.IsTrue(screen.Continued);
            Assert.IsFalse(screen.Relaunched);
            Release(gamepad.buttonEast);

            yield return BuildRunOutcome(false, "Bulwark", "Railgun", "");
            screen.Apply(BreakdownReady());
            yield return null;
            Assert.IsNull(screen.transform.Find("Panels/Actions/LaunchAgain/Ordnance"));
            screen.transform.Find("Panels/Actions/Continue").GetComponent<Button>().onClick.Invoke();
            Assert.IsTrue(screen.Continued);
            Assert.IsFalse(screen.Relaunched);
            screen.transform.Find("Panels/Actions/LaunchAgain").GetComponent<Button>().onClick.Invoke();
            Assert.IsFalse(screen.Relaunched, "hangar already took the choice");

            yield return BuildRunOutcome(false, "Bulwark", "Railgun", "Missiles");
            screen.Apply(BreakdownReady());
            yield return null;
            screen.ToggleScoreboard();
            Assert.IsTrue(screen.ScoreboardShown);
            Press(keyboard.escapeKey);
            yield return null;
            Assert.IsFalse(screen.ScoreboardShown, "Esc closes an open scoreboard before leaving the recap");
            Assert.IsFalse(screen.Continued);
            Release(keyboard.escapeKey);
            yield return null;
            Press(keyboard.escapeKey);
            yield return null;
            Assert.IsTrue(screen.Continued, "a second Esc returns to the hangar");
            Release(keyboard.escapeKey);

            yield return BuildRunOutcome(true, "Bulwark", "Railgun", "Missiles");
            screen.Apply(BreakdownReady());
            yield return null;
            screen.ToggleScoreboard();
            if (EventSystem.current) EventSystem.current.SetSelectedGameObject(null);
            Press(keyboard.enterKey);
            yield return null;
            Assert.IsTrue(screen.Relaunched, "Enter still relaunches after scoreboard interaction clears selection");
            Assert.IsFalse(screen.Continued);
            Release(keyboard.enterKey);
        }

        private IEnumerator BuildRunOutcome(bool victory, string chassis, string primary, string ordnance)
        {
            if (screen)
            {
                Object.Destroy(screen.gameObject);
                screen = null;
                yield return null;
            }

            var board = new Scoreboard(Array.Empty<Scoreboard.Row>(),
                new Scoreboard.Row(victory ? 1 : 0, 0, 12f, DateTime.UtcNow));
            screen = RunRecapScreen.Create(null, victory
                ? RecapOutcomeContext.Victory(Array.Empty<string>(), 1, 1, board, chassis, primary, ordnance)
                : RecapOutcomeContext.Defeat(Array.Empty<string>(), 0, 1, board, Vector2.zero, chassis, primary,
                    ordnance), null);
        }

        private static RecapState BreakdownReady() =>
            new(RecapPhase.Breakdown, 0f, 0f, false, true, 0f, false, 1f, true);

        private void AssertRunActions(bool victory, bool withIcons)
        {
            var headline = screen.GetComponentsInChildren<Text>(true).Single(text => text.name == "Outcome");
            Assert.AreEqual(victory ? "VICTORY" : "SHIP LOST", headline.text);
            var scoreboard = (RectTransform)screen.transform.Find("Panels/Actions/ScoreboardButton");
            var hangar = (RectTransform)screen.transform.Find("Panels/Actions/Continue");
            var launch = (RectTransform)screen.transform.Find("Panels/Actions/LaunchAgain");
            var recorder = (RectTransform)screen.transform.Find("Panels/Recap");
            var boardWindow = (RectTransform)screen.transform.Find("Panels/Scoreboard");
            Assert.AreEqual("SCOREBOARD", scoreboard.Find("Label").GetComponent<Text>().text);
            Assert.AreEqual("TAB", scoreboard.Find("Key").GetComponent<Text>().text);
            Assert.AreEqual("HANGAR", hangar.Find("Label").GetComponent<Text>().text);
            Assert.AreEqual("ESC", hangar.Find("Key").GetComponent<Text>().text);
            Assert.AreEqual("LAUNCH AGAIN", launch.Find("Label").GetComponent<Text>().text);
            Assert.AreEqual("ENTER ›", launch.Find("Key").GetComponent<Text>().text);
            Assert.AreSame(launch.gameObject, EventSystem.current.currentSelectedGameObject);
            Canvas.ForceUpdateCanvases();
            AssertKeyFits(scoreboard);
            AssertKeyFits(hangar);
            AssertKeyFits(launch);
            Assert.Less(scoreboard.anchoredPosition.x + scoreboard.rect.width + 12f, hangar.anchoredPosition.x);
            Assert.Less(hangar.anchoredPosition.x + hangar.rect.width + 12f, launch.anchoredPosition.x);
            var left = scoreboard.anchoredPosition.x;
            var right = launch.anchoredPosition.x + launch.rect.width;
            Assert.That((left + right) * .5f, Is.EqualTo(640f).Within(1f));
            Assert.GreaterOrEqual(left, 0f);
            Assert.LessOrEqual(right, 1280f);
            Assert.LessOrEqual(launch.anchoredPosition.y, recorder.anchoredPosition.y - recorder.rect.height - 16f);
            Assert.LessOrEqual(launch.anchoredPosition.y, boardWindow.anchoredPosition.y - boardWindow.rect.height);
            Assert.AreEqual(scoreboard.Find("Back").GetComponent<Image>().color,
                hangar.Find("Back").GetComponent<Image>().color);
            Assert.AreEqual(hangar.Find("Back").GetComponent<Image>().color,
                launch.Find("Back").GetComponent<Image>().color);
            if (!withIcons)
            {
                Assert.IsNull(launch.Find("Silhouette"));
                Assert.IsNull(launch.Find("Primary"));
                Assert.IsNull(launch.Find("Ordnance"));
                return;
            }

            var silhouette = launch.Find("Silhouette").GetComponent<RawImage>();
            Assert.AreSame(Resources.Load<Texture2D>(RunRecapScreen.SilhouetteFolder + "/Bulwark"), silhouette.texture);
            Assert.IsFalse(silhouette.raycastTarget);
            var primaryIcon = launch.Find("Primary").GetComponent<Image>();
            var ordnanceIcon = launch.Find("Ordnance").GetComponent<Image>();
            var icons = RecapWeaponIcons.Load();
            Assert.AreSame(icons.Find("Railgun"), primaryIcon.sprite);
            Assert.AreSame(icons.Find("Missiles"), ordnanceIcon.sprite);
            Assert.IsTrue(primaryIcon.enabled);
            Assert.IsTrue(ordnanceIcon.enabled);
            Assert.IsFalse(primaryIcon.raycastTarget);
            Assert.IsFalse(ordnanceIcon.raycastTarget);
            var label = launch.Find("Label").GetComponent<Text>();
            var key = launch.Find("Key").GetComponent<Text>();
            Assert.LessOrEqual(label.rectTransform.anchoredPosition.x + label.preferredWidth,
                silhouette.rectTransform.anchoredPosition.x);
            var iconsRight = ordnanceIcon.rectTransform.anchoredPosition.x + ordnanceIcon.rectTransform.rect.width;
            var keyLeft = key.rectTransform.anchoredPosition.x + key.rectTransform.rect.width - key.preferredWidth;
            Assert.LessOrEqual(iconsRight + 8f, keyLeft);
        }

        private static void AssertKeyFits(RectTransform button)
        {
            var label = button.Find("Label").GetComponent<Text>();
            var key = button.Find("Key").GetComponent<Text>();
            Assert.LessOrEqual(label.preferredWidth + key.preferredWidth + 36f, button.rect.width, button.name);
        }
    }
}
#endif
