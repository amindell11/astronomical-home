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
    public class TitleScreenPlayModeTests
    {
        private readonly PlayModeInputTestFixture input = new();
        private GameObject root;
        private TitleScreen screen;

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

        private void Open()
        {
            if (screen) Object.DestroyImmediate(screen.gameObject);
            screen = TitleScreen.Create(root.transform,
                TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Michroma.ttf"),
                TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf"));
        }

        private T At<T>(string path) => screen.transform.Find(path).GetComponent<T>();

        [UnityTest]
        [Category("RequiresGraphics")]
        public IEnumerator Create_RendersEveryLetterOfTheName()
        {
            Open();
            yield return null;
            Canvas.ForceUpdateCanvases();

            var title = At<Text>("Title");
            Assert.AreEqual(title.text.Length, title.cachedTextGenerator.characterCountVisible,
                "every letter of the name is laid out, none truncated away");
        }

        [UnityTest]
        public IEnumerator EachOption_AnswersToAClickAndToTheKeyShownBesideIt([Values] TitleScreen.Option option)
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            Open();
            yield return null;
            Assert.IsFalse(screen.Choice.HasValue, "unanswered until a choice");
            var button = At<Button>(option.ToString());
            Assert.AreEqual(Navigation.Mode.None, button.navigation.mode, "no gamepad focus to submit it by accident");
            button.onClick.Invoke();
            Assert.AreEqual(option, screen.Choice);
            screen.Choose(option == TitleScreen.Option.Quit ? TitleScreen.Option.Play : TitleScreen.Option.Quit);
            Assert.AreEqual(option, screen.Choice, "the first answer stands");

            Open();
            var key = ShownKey.On(keyboard, At<Text>($"{option}/Key").text);
            input.Press(key);
            yield return null;
            Assert.AreEqual(option, screen.Choice, $"{key.name} answers");
        }

        [UnityTest]
        public IEnumerator Gamepad_SouthPlays_EastQuits()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            Open();
            input.Press(gamepad.buttonSouth);
            yield return null;
            input.Release(gamepad.buttonSouth);
            yield return null;
            Assert.AreEqual(TitleScreen.Option.Play, screen.Choice);

            Open();
            input.Press(gamepad.buttonEast);
            yield return null;
            Assert.AreEqual(TitleScreen.Option.Quit, screen.Choice);
        }
    }
}
#endif
