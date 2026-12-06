#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Cameras;
using Combat.Weapons;
using Combat.Weapons.Conditions;
using Game;
using Game.Player;
using Game.Tutorial;
using NUnit.Framework;
using Ships.Command;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UI;
using UI.Prompts;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Prompts
{
    /// <summary>The reload chip on a built rig: one magazine readout, one chip, learned on the reload key.</summary>
    [Category("UI")]
    [Category("RequiresGraphics")]
    public class ReloadLessonPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const float Timeout = 2f;

        private PlayModeInputTestFixture input;
        private Keyboard keyboard;
        private GameObject servicesGo;
        private UnitService units;
        private ObjectiveService objectives;
        private ObserverCam observer;
        private PlayerRig rig;
        private readonly List<TutorialLessons> recorded = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            keyboard = InputSystem.AddDevice<Keyboard>();
            recorded.Clear();
        }

        [TearDown]
        public override void TearDown()
        {
            if (rig) rig.Teardown();
            if (units) units.Clear();
            DestroyTestObject(rig ? rig.gameObject : null);
            DestroyTestObject(observer ? observer.gameObject : null);
            DestroyTestObject(servicesGo);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator LowMagazine_ShowsTheChip_AndAReloadPressLearnsIt()
        {
            yield return BuildRig();
            var ammo = new Magazine { AmmoCount = 1 };
            var lesson = Open(ammo);
            Assert.IsEmpty(Chips());

            lesson.Tick();
            AssertReloadChip();

            input.Press(keyboard.rKey);
            yield return null;
            lesson.Tick();
            CollectionAssert.AreEqual(new[] { TutorialLessons.ReloadHint }, recorded);

            lesson.Tick();
            yield return AsyncAssert.WaitUntil(() => Chips().Length == 0, Timeout, "the learned chip fades");
            lesson.Tick();
            yield return null;
            lesson.Tick();
            Assert.IsEmpty(Chips());
            CollectionAssert.AreEqual(new[] { TutorialLessons.ReloadHint }, recorded);
        }

        [UnityTest]
        public IEnumerator TheChip_WaitsForUnderHalfAMagazine([Values(4, 3, 2)] int rounds)
        {
            yield return BuildRig();
            var ammo = new Magazine { AmmoCount = rounds };
            var lesson = Open(ammo);
            lesson.Tick();
            yield return null;
            lesson.Tick();
            Assert.IsEmpty(Chips(), $"{rounds} of 4 rounds is not under half");
            Assert.IsEmpty(recorded);

            ammo.AmmoCount = 1;
            lesson.Tick();
            AssertReloadChip();
        }

        [UnityTest]
        public IEnumerator ReloadingMagazine_HidesTheChip_WithoutLearning()
        {
            yield return BuildRig();
            var ammo = new Magazine { AmmoCount = 1 };
            var lesson = Open(ammo);
            lesson.Tick();
            AssertReloadChip();

            ammo.IsReloading = true;
            ammo.AmmoCount = 0;
            lesson.Tick();
            yield return AsyncAssert.WaitUntil(() => Chips().Length == 0, Timeout, "reloading fades the chip");
            Assert.IsEmpty(recorded);

            ammo.IsReloading = false;
            ammo.AmmoCount = 1;
            lesson.Tick();
            AssertReloadChip();
            Assert.IsEmpty(recorded);
        }

        [UnityTest]
        public IEnumerator WaitsWhileAnotherHintShows()
        {
            yield return BuildRig();
            var lesson = Open(new Magazine { AmmoCount = 1 });
            var dismiss = false;
            rig.Overlay.ShowHint(KeyHint.Thrust, () => dismiss);
            lesson.Tick();
            var shown = Chips();
            Assert.AreEqual(1, shown.Length);
            Assert.AreEqual("W/S", shown[0].GetComponent<KeyPrompt>().Key);

            dismiss = true;
            yield return AsyncAssert.WaitUntil(() => Chips().Length == 0, Timeout, "the other chip fades");
            lesson.Tick();
            AssertReloadChip();
            Assert.IsEmpty(recorded);
        }

        private IEnumerator BuildRig()
        {
            servicesGo = new GameObject("TestServices");
            units = servicesGo.AddComponent<UnitService>();
            objectives = servicesGo.AddComponent<ObjectiveService>();
            ShipServices.Compose(units, servicesGo.transform, presentationEnabled: true);
            observer = TestAssets.NewObserverCam();
            rig = UnityEngine.Object.Instantiate(TestAssets.Load<PlayerRig>(RigPrefabPath));
            yield return rig.Build(units, objectives, presentationEnabled: true, observer, servicesGo.transform,
                new SessionFrame(Vector2.zero), onPlayerDeath: null);
            rig.Player.gameObject.SetActive(true);
        }

        private ReloadLesson Open(Magazine ammo)
        {
            var icon = rig.Player.Keystone.Icon;
            rig.Overlay.Initialize(new HudBinding(rig.Player, rig.Player.Damage,
                new MagazineWeapons(ammo, icon), rig.Tally, rig.Mods, rig.Player, rig.FlightInput,
                rig.Player.Keystone.DisplayName, icon));
            return new ReloadLesson(rig.Overlay, Learn);
        }

        private void Learn(TutorialLessons bit) => recorded.Add(bit);

        private FirstRunPrompt[] Chips() => rig.Overlay.GetComponentsInChildren<FirstRunPrompt>(true);

        private void AssertReloadChip()
        {
            var chips = Chips();
            Assert.AreEqual(1, chips.Length);
            Assert.AreEqual("FirstRunPrompt", chips[0].gameObject.name);
            var prompt = chips[0].GetComponent<KeyPrompt>();
            Assert.AreEqual("R", prompt.Key);
            Assert.AreEqual("RELOAD", prompt.Action);
        }

        private sealed class Magazine : IAmmoReadout
        {
            public int AmmoCount { get; set; }
            public int MaxAmmo => 4;
            public Rounds.RefillMode Refill => Rounds.RefillMode.Magazine;
            public bool IsReloading { get; set; }
            public float ReloadProgress => 0f;
            public float RoundProgress(int index) => index < AmmoCount ? 1f : 0f;
            public event Action<int> OnAmmoCountChanged { add { } remove { } }
            public event Action OnReloadStarted { add { } remove { } }
            public event Action OnReloadCompleted { add { } remove { } }
        }

        private sealed class MagazineWeapons : IWeaponReadouts
        {
            private readonly IWeaponReadout[] readouts;
            private readonly Sprite icon;

            public MagazineWeapons(IAmmoReadout ammo, Sprite icon)
            {
                readouts = new IWeaponReadout[] { ammo };
                this.icon = icon;
            }

            public IReadOnlyList<WeaponSlot> Slots { get; } = new[] { WeaponSlot.Primary };

            public string DisplayName(WeaponSlot slot) => "Rippers";

            public Sprite Icon(WeaponSlot slot) => icon;

            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) =>
                slot == WeaponSlot.Primary ? readouts : Array.Empty<IWeaponReadout>();
        }
    }
}
#endif
