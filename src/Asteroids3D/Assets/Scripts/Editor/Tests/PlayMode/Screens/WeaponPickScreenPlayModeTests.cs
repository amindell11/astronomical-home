#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Mods;
using Loot;
using NUnit.Framework;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Screens;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Screens
{
    /// <summary>Each weapon card names the mount it replaces, the held mods it would use and the held mods the swap would idle; a key or a click answers once.</summary>
    [Category("UI")]
    public class WeaponPickScreenPlayModeTests
    {
        private readonly PlayModeInputTestFixture input = new();
        private readonly List<WeaponMod> made = new();
        private Keyboard keyboard;
        private GameObject root;
        private WeaponPickScreen screen;
        private WeaponComponent rippers;
        private WeaponComponent lasers;
        private WeaponComponent missiles;
        private WeaponComponent grenades;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            root = new GameObject("UI");
            rippers = Weapon("Rippers");
            lasers = Weapon("Lasers");
            missiles = Weapon("Missiles");
            grenades = Weapon("Grenades");
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(root);
            foreach (var mod in made) Object.DestroyImmediate(mod);
            made.Clear();
            input.TearDown();
        }

        private static WeaponComponent Weapon(string name) =>
            AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");

        private WeaponMod Mod(string name, WeaponModField field, params WeaponComponent[] fits)
        {
            var mod = ScriptableObject.CreateInstance<WeaponMod>();
            mod.Configure(name, field, field == WeaponModField.Magazine ? 6f : 0.25f, fits);
            made.Add(mod);
            return mod;
        }

        private void Open(WeaponComponent ordnance, params WeaponComponent[] offers)
        {
            if (screen) Object.DestroyImmediate(screen.gameObject);
            var stack = new LullModStack();
            var hot = Mod("Hot rounds", WeaponModField.Damage);
            stack.Add(hot);
            stack.Add(hot);
            stack.Add(Mod("Coolant", WeaponModField.Cooling));
            stack.Add(Mod("Deep magazine", WeaponModField.Magazine, rippers));
            stack.Add(Mod("Extra missile", WeaponModField.Magazine, missiles));
            screen = WeaponPickScreen.Create(root.transform, offers, rippers, ordnance, stack, null);
        }

        private string Text(string path) => screen.transform.Find(path).GetComponent<Text>().text;

        private string[] Chips(string path) => screen.transform.Find(path).GetComponentsInChildren<Text>(true)
            .Select(chip => chip.text.TrimStart('+', '−', ' ')).ToArray();

        [Test]
        public void EachCard_NamesItsWeapon_AndTheHeldModsItWouldUse()
        {
            Open(missiles, lasers, grenades);

            Assert.AreEqual(lasers.DisplayName, Text("Offers/Cards/Card1/Body/Name"));
            CollectionAssert.AreEqual(new[] { "HOT ROUNDS ×2", "COOLANT" }, Chips("Offers/Cards/Card1/Body/Uses"));
            Assert.AreEqual(grenades.DisplayName, Text("Offers/Cards/Card2/Body/Name"));
            CollectionAssert.AreEqual(new[] { "HOT ROUNDS ×2" }, Chips("Offers/Cards/Card2/Body/Uses"),
                "grenades build no heat, so coolant does nothing for them");
        }

        [Test]
        public void EachCard_NamesTheMountItsKindReplaces_AndTheModsThatSwapIdles()
        {
            Open(missiles, lasers, grenades);

            StringAssert.AreEqualIgnoringCase(rippers.DisplayName, Text("Offers/Cards/Card1/Body/Replaces"),
                "a weapon replaces the weapon slot's mount");
            CollectionAssert.AreEqual(new[] { "DEEP MAGAZINE" }, Chips("Offers/Cards/Card1/Body/Idles"));
            StringAssert.AreEqualIgnoringCase(missiles.DisplayName, Text("Offers/Cards/Card2/Body/Replaces"),
                "an ordnance replaces the ordnance slot's mount");
            CollectionAssert.AreEqual(new[] { "EXTRA MISSILE" }, Chips("Offers/Cards/Card2/Body/Idles"));
        }

        [Test]
        public void ACardForAnEmptySlot_ReplacesNothing_AndIdlesNothing()
        {
            Open(null, lasers, grenades);

            Assert.AreEqual("EMPTY", Text("Offers/Cards/Card2/Body/Replaces"));
            Assert.AreEqual("NOTHING", Text("Offers/Cards/Card2/Body/Idles/None"));
        }

        [UnityTest]
        public IEnumerator EachKeyAndPadButton_TakesItsOwnCardOrSkips_AndTheFirstAnswerStands()
        {
            var pad = InputSystem.AddDevice<Gamepad>();
            var answers = new (ButtonControl key, int choice)[]
            {
                (keyboard.digit1Key, 0), (keyboard.digit2Key, 1), (keyboard.digit3Key, 2),
                (keyboard.escapeKey, WeaponPickScreen.Skip),
                (pad.buttonWest, 0), (pad.buttonNorth, 1), (pad.buttonEast, 2), (pad.buttonSouth, WeaponPickScreen.Skip),
            };
            for (var i = 0; i < answers.Length; i++)
            {
                Open(missiles, lasers, grenades, rippers);
                Assert.IsFalse(screen.Choice.HasValue, "unanswered until a key");
                yield return input.Tap(answers[i].key);
                Assert.AreEqual(answers[i].choice, screen.Choice, $"{answers[i].key.name} answers");
                yield return input.Tap(answers[(i + 1) % answers.Length].key);
                Assert.AreEqual(answers[i].choice, screen.Choice, "the first answer stands");
            }

            Open(missiles, lasers, grenades);
            yield return input.Tap(keyboard.digit3Key);
            Assert.IsFalse(screen.Choice.HasValue, "3 answers nothing with two cards up");
        }

        [UnityTest]
        public IEnumerator Click_ACardOrTheSkip_AnswersLikeItsKey()
        {
            Open(missiles, lasers, grenades);
            yield return null;
            var card = screen.transform.Find("Offers/Cards/Card2").GetComponent<Button>();
            Assert.IsTrue(card.targetGraphic.raycastTarget, "the card's overlay takes the click");
            Assert.AreEqual(Navigation.Mode.None, card.navigation.mode, "no gamepad focus to submit a card by accident");
            card.onClick.Invoke();
            Assert.AreEqual(1, screen.Choice, "clicking the second card picks it");

            Open(missiles, lasers, grenades);
            yield return null;
            screen.transform.Find("Offers/Skip").GetComponent<Button>().onClick.Invoke();
            Assert.AreEqual(WeaponPickScreen.Skip, screen.Choice, "clicking skip skips");
        }
    }
}
#endif
