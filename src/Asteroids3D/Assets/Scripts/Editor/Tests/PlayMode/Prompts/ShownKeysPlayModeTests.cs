#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using Combat.Weapons;
using Game.Player;
using NUnit.Framework;
using Objectives;
using Objectives.States;
using Ships.Command;
using Ships.Loadout;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI.Hangar.Hardware;
using UI.Prompts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Prompts
{
    /// <summary>Each key a flight hint, the jump prompt or the hangar checklist prints, pressed on the game's own bindings.</summary>
    [Category("UI")]
    public sealed class ShownKeysPlayModeTests
    {
        private readonly PlayModeInputTestFixture input = new();
        private Keyboard keyboard;
        private Mouse mouse;
        private PlayerInputReader reader;
        private GameObject hud;
        private HangarConsole console;

        [SetUp]
        public void SetUp()
        {
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            mouse = InputSystem.AddDevice<Mouse>();
            hud = new GameObject("HUD", typeof(RectTransform), typeof(Canvas));
            reader = new PlayerInputReader(_ => Vector3.zero);
            reader.Enable();
        }

        [TearDown]
        public void TearDown()
        {
            // Immediate, so no frame draws the console's cameras.
            if (console) Object.DestroyImmediate(console.gameObject);
            Object.DestroyImmediate(hud);
            reader.Disable();
            reader.Dispose();
            input.TearDown();
        }

        [Test]
        public void EachFlightHint_NamesTheKeysThatPerformIt([Values] KeyHint hint)
        {
            var font = TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf");
            FirstRunPrompt.Show(hud.transform, font, font, null, hint, "Blink", new TwoWeapons(), reader,
                () => false, () => false);
            var shown = hud.GetComponentInChildren<KeyPrompt>().Key;
            var performed = FirstRunPrompt.UsedProbe(hint, reader);

            if (shown == "MOUSE")
            {
                input.Set(mouse.position, new Vector2(100f, 300f));
                Assert.IsFalse(performed(), "a still mouse performs nothing");
                input.Set(mouse.position, new Vector2(900f, 300f));
                Assert.IsTrue(performed(), $"moving the mouse performs {hint}");
                return;
            }

            foreach (var name in shown.Split('/'))
            {
                Assert.IsFalse(performed(), $"{hint} waits for {name}");
                var control = Named(name);
                input.Press(control);
                Assert.IsTrue(performed(), $"{name} performs {hint}");
                input.Release(control);
            }
        }

        [Test]
        public void TheJumpPrompt_NamesTheKeyThatJumps()
        {
            var jumps = 0;
            reader.JumpPressed += () => jumps++;
            using var extraction = new ExtractionJumpState(new OccupiedZone(), hero: null, onCommit: () => { });
            Assert.IsTrue(extraction.Prompt.HasValue, "a player in the zone is told how to jump");

            input.Press(Named(extraction.Prompt.Value.Key));

            Assert.AreEqual(1, jumps);
        }

        [Test, Category("RequiresLfsPng")]
        public void TheHangarChecklist_NamesTheKeysThatStepEachPick()
        {
            var offer = TestAssets.Load<ItemSubset>("Assets/Settings/Ships/PlayerLoadout.asset");
            console = Object.Instantiate(TestAssets.Load<HangarConsole>("Assets/Prefabs/UI/HangarConsole.prefab"));
            console.Show(offer, new ShipLoadout(offer.starter, null, null), _ => true, tutorial: true, greet: null,
                () => { });
            var picks = new Dictionary<string, Func<object>>
            {
                ["ship"] = () => console.Selection.Ship,
                ["weapon"] = () => console.Selection.Weapon,
                ["slot"] = () => console.Selection.ShownWeaponSlot,
            };

            var line = console.GetComponentsInChildren<Text>(true).Single(text => text.name == "Keys").text;
            var steps = Regex.Matches(line, @"(\w) / (\w)[^:]*: (\w+)");
            Assert.AreEqual(line.Count(c => c == ':'), steps.Count, $"each pick in '{line}' names its two keys");
            CollectionAssert.IsNotEmpty(steps);

            foreach (Match step in steps)
            {
                var back = step.Groups[1].Value;
                var forward = step.Groups[2].Value;
                var pick = step.Groups[3].Value;
                Tap(back);
                var start = picks[pick]();
                Tap(forward);
                Assert.AreNotEqual(start, picks[pick](), $"{forward} steps the {pick}");
                Tap(back);
                Assert.AreEqual(start, picks[pick](), $"{back} steps the {pick} back");
            }
        }

        private void Tap(string key)
        {
            var control = Named(key);
            input.Press(control);
            input.Release(control);
        }

        private ButtonControl Named(string shown) => shown switch
        {
            "LMB" => mouse.leftButton,
            "RMB" => mouse.rightButton,
            _ => ShownKey.On(keyboard, shown),
        };

        private sealed class OccupiedZone : IExtractionZone
        {
            public bool IsPlayerInZone => true;
        }

        private sealed class TwoWeapons : IWeaponReadouts
        {
            public IReadOnlyList<WeaponSlot> Slots { get; } = new[] { WeaponSlot.Primary, WeaponSlot.Secondary };
            public string DisplayName(WeaponSlot slot) => slot.ToString();
            public Sprite Icon(WeaponSlot slot) => null;
            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) => Array.Empty<IWeaponReadout>();
        }
    }
}
#endif
