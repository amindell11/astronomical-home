#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Screens;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Screens
{
    [Category("UI")]
    public class PauseScreenPlayModeTests
    {
        private readonly PlayModeInputTestFixture input = new();
        private GameObject root;
        private PauseScreen screen;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            root = new GameObject("UI");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            input.TearDown();
        }

        private void Open(bool runActive)
        {
            if (screen) Object.DestroyImmediate(screen.gameObject);
            screen = PauseScreen.Create(root.transform,
                TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf"), playtest: true, runActive);
        }

        private T At<T>(string path) => screen.transform.Find(path).GetComponent<T>();

        [Test]
        public void QuitLeavesTheRunInARun_AndTheGameInTheHangar([Values] bool runActive)
        {
            Open(runActive);

            Assert.AreEqual(runActive, (bool)screen.transform.Find(nameof(PauseScreen.Option.QuitRun)));
            Assert.AreEqual(!runActive, (bool)screen.transform.Find(nameof(PauseScreen.Option.QuitToMainMenu)));
        }

        [UnityTest]
        public IEnumerator EachOption_AnswersToAClickAndToTheKeyShownBesideIt([Values] PauseScreen.Option option)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var runActive = option != PauseScreen.Option.QuitToMainMenu;
            Open(runActive);
            yield return null;
            Assert.IsFalse(screen.Choice.HasValue, "unanswered until a choice");
            var button = At<Button>(option.ToString());
            Assert.AreEqual(Navigation.Mode.None, button.navigation.mode, "no gamepad focus to submit it by accident");
            button.onClick.Invoke();
            Assert.AreEqual(option, screen.Choice);
            screen.Choose(option == PauseScreen.Option.Resume ? PauseScreen.Option.Settings : PauseScreen.Option.Resume);
            Assert.AreEqual(option, screen.Choice, "the first answer stands");

            Open(runActive);
            var key = ShownKey.On(keyboard, At<Text>($"{option}/Key").text);
            input.Press(key);
            yield return null;
            Assert.AreEqual(option, screen.Choice, $"{key.name} answers");
        }
    }
}
#endif
