#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using UI.Comms;
using UI.Hangar.Displays;
using UI.Hangar.Displays.Range;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Tests.PlayMode.Hangar
{
    [Category("UI")]
    [Category("RequiresGraphics")]
    public sealed class HangarConsolePlayModeTests
    {
        private const string ConsolePath = "Assets/Prefabs/UI/HangarConsole.prefab";
        private const string VanguardPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const string ValisPath = "Assets/Prefabs/Ships/Valis.prefab";
        private const float SettleTimeout = 2f;
        private const float GreetWait = 2.5f;

        private HangarConsole console;
        private ItemSubset offer;
        private int launches;

        [TearDown]
        public void TearDown()
        {
            if (console) Object.Destroy(console.gameObject);
            if (offer) Object.Destroy(offer);
        }

        [UnityTest]
        public IEnumerator Show_FillsTheDisplays_AndTabsSelectOnlyTheShownSlot()
        {
            var ship = Open(_ => true, out _);
            yield return null;

            var main = console.GetComponentInChildren<HangarMainDisplayView>();
            var weapons = console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>();
            Assert.IsTrue(console.WeaponDisplay.GetComponent<HangarRangeView>());
            Assert.AreEqual(ship.name.ToUpperInvariant(), main.Title);
            Assert.AreEqual(ship.HangarDescription, main.Description);
            Assert.IsFalse(main.Locked);
            Assert.AreEqual(WeaponSlot.Primary, weapons.Shown);
            Assert.IsTrue(weapons.Lit(WeaponSlot.Primary));
            Assert.IsFalse(weapons.Lit(WeaponSlot.Secondary));
            Assert.AreEqual("NONE", weapons.TabWeapon(WeaponSlot.Primary));
            Assert.AreEqual("NONE", weapons.TabWeapon(WeaponSlot.Secondary));
            Assert.AreEqual("", weapons.Title);
            Assert.AreEqual("CHANGE PRIMARY", console.WeaponProjectedLabel.text);
            var primaryFrame = weapons.TabFrameColor(WeaponSlot.Primary);
            var primaryIcon = weapons.TabIconColor(WeaponSlot.Primary);

            weapons.Tab(WeaponSlot.Secondary).onClick.Invoke();
            Assert.IsFalse(weapons.Lit(WeaponSlot.Primary));
            Assert.IsTrue(weapons.Lit(WeaponSlot.Secondary));
            Assert.AreEqual(WeaponSlot.Secondary, weapons.Shown);
            Assert.AreEqual("CHANGE SECONDARY", console.WeaponProjectedLabel.text);
            Assert.AreEqual(primaryFrame, weapons.TabFrameColor(WeaponSlot.Secondary), "both slots light the same way");
            Assert.AreEqual(primaryIcon, weapons.TabIconColor(WeaponSlot.Secondary));
            Assert.AreEqual(ship.HangarDescription, main.Description, "the ship screen stays on the hull");
            Assert.IsNull(console.Selection.Weapon);
            Assert.IsNull(console.Selection.Ordnance);
            weapons.Tab(WeaponSlot.Secondary).onClick.Invoke();
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot, "selecting again does not toggle");

            weapons.Tab(WeaponSlot.Primary).onClick.Invoke();
            Assert.AreEqual(WeaponSlot.Primary, console.Selection.ShownWeaponSlot);
            Assert.AreEqual("CHANGE PRIMARY", console.WeaponProjectedLabel.text);
            Assert.IsTrue(weapons.Lit(WeaponSlot.Primary));
            Assert.IsFalse(weapons.Lit(WeaponSlot.Secondary));
            Assert.AreEqual(ship.HangarDescription, main.Description);
        }

        [UnityTest]
        public IEnumerator RangeView_PlaysTheAuthoredPrimary_AndRebuildsWhenItChanges()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<Game.GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;
            var starter = catalog.starter;
            var mounts = starter.Weapons;
            console = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(ConsolePath));
            launches = 0;
            console.Show(catalog, new ShipLoadout(starter, mounts.PrimaryMountPrefab, mounts.SecondaryMountPrefab),
                _ => true, tutorial: false, greet: null, () => launches++);
            yield return null;

            var range = console.GetComponentInChildren<HangarRangeView>();
            Assert.IsTrue(range, "the console binds its range view");
            Assert.IsInstanceOf<Lasers>(console.Selection.ShownWeapon, "the starter's primary is the laser");
            Assert.IsInstanceOf<BoltScene>(range.Scene);

            var before = range.Scene;
            console.Selection.StepWeapon(1);
            Assert.AreNotSame(mounts.PrimaryMountPrefab, console.Selection.ShownWeapon,
                "the catalog has a second primary");
            Assert.IsNotNull(range.Scene);
            Assert.AreNotSame(before, range.Scene, "a new weapon builds a new scene");
        }

        [UnityTest]
        public IEnumerator Bars_RankEachStatFromOneToFive_AndEaseToTheNewRank()
        {
            var vanguard = Open(_ => true, out var valis);
            var main = console.GetComponentInChildren<HangarMainDisplayView>();
            var ships = new[] { vanguard, valis };
            yield return Settled(() => BarsSettled(main));

            for (var i = 0; i < HangarStats.Count; i++)
            {
                var stat = (HangarStat)i;
                var bar = main.Bar(stat);
                var rank = HangarStats.Rank(vanguard, ships, stat);
                Assert.AreEqual(rank, bar.Rank, stat.ToString());
                Assert.That(rank, Is.InRange(1, HangarStats.Ranks), stat.ToString());
            }

            console.Selection.StepShip(1);
            Assert.AreSame(valis, console.Selection.Ship, "test premise: the offer has a second ship");
            var hull = main.Bar(HangarStat.Hull);
            var movedBeforeSettling = false;
            var start = Time.unscaledTime;
            while (!BarsSettled(main) && Time.unscaledTime - start < SettleTimeout)
            {
                if (!Mathf.Approximately(hull.Fill, hull.Target)) movedBeforeSettling = true;
                yield return null;
            }
            Assert.IsTrue(BarsSettled(main), "bars settle after a ship change");
            Assert.IsTrue(movedBeforeSettling || HangarStats.Rank(vanguard, ships, HangarStat.Hull) == HangarStats.Rank(valis, ships, HangarStat.Hull),
                "a changed hull eases to its new rank rather than snapping");
            var hullRank = HangarStats.Rank(valis, ships, HangarStat.Hull);
            Assert.That(hull.Fill, Is.EqualTo(hullRank / (float)HangarStats.Ranks).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator PressedControls_ReturnToRest_AndLaunchReadsUnavailableWhileTheShipIsLocked()
        {
            Open(ship => ship.name == "Vanguard", out var valis);
            yield return null;
            Assert.IsTrue(console.LaunchLegendLit, "the starter can launch, so the legend is lit");

            var next = console.NextButton.GetComponent<HangarControl>();
            var rest = console.NextButton.localPosition;
            next.Press();
            Assert.AreSame(valis, console.Selection.Ship, "the press steps the ship");
            Assert.IsTrue(console.Selection.ShipLocked, "test premise: the second ship is locked");
            Assert.IsFalse(console.LaunchLegendLit, "a locked ship dims the launch legend");
            yield return Settled(() => Vector3.Distance(console.NextButton.localPosition, rest) > next.Travel * .5f);
            yield return Settled(() => !next.Moving);
            Assert.That(Vector3.Distance(console.NextButton.localPosition, rest), Is.LessThan(1e-4f), "the button is back at rest");

            var main = console.GetComponentInChildren<HangarMainDisplayView>();
            Assert.IsTrue(main.Locked, "the display shows the ship as locked");
            Assert.That(main.BodyAlpha, Is.EqualTo(.3f).Within(1e-4f));
            Assert.That(main.HeadingAlpha, Is.EqualTo(.6f).Within(1e-4f));
            console.PreviousButton.GetComponent<HangarControl>().Press();
            Assert.IsTrue(console.LaunchLegendLit, "back on the starter the legend lights again");
            Assert.IsFalse(main.Locked);
            Assert.That(main.BodyAlpha, Is.EqualTo(1f).Within(1e-4f));
            Assert.That(main.HeadingAlpha, Is.EqualTo(1f).Within(1e-4f));
        }

        [UnityTest]
        public IEnumerator Launch_LocksInput_PressesTheButton_PowersTheScreensDown_AndHandsOffOnce()
        {
            Open(_ => true, out _);
            yield return null;
            Assert.IsFalse(console.InputLocked);

            console.Launch();
            Assert.IsTrue(console.InputLocked, "an accepted launch locks the keys and the pointer");
            Assert.IsFalse(console.GetComponent<HangarConsoleRaycaster>().enabled, "the pointer no longer reaches the console");
            Assert.IsTrue(console.LaunchButton.GetComponent<HangarControl>().Moving, "the launch button plays its press");
            Assert.IsTrue(console.MainDisplay.PoweringDown && console.WeaponDisplay.PoweringDown, "the screens power down");
            Assert.AreEqual(0, launches, "the hand-off waits for the power-down");
            console.Launch();

            var start = Time.unscaledTime;
            var mainLit = float.MaxValue;
            while (launches == 0 && Time.unscaledTime - start < SettleTimeout)
            {
                mainLit = Mathf.Min(mainLit, console.MainDisplay.Level);
                yield return null;
            }
            Assert.AreEqual(1, launches, "the callback fires once the power-down is over");
            Assert.That(Time.unscaledTime - start, Is.GreaterThanOrEqualTo(HangarDisplay.PowerDownSeconds * .8f), "not before the screens are dark");
            Assert.That(console.MainDisplay.Level, Is.LessThan(.01f), "the main screen ends dark");
            Assert.That(console.WeaponDisplay.Level, Is.LessThan(.01f), "the weapon screen ends dark");
            console.Launch();
            yield return new WaitForSecondsRealtime(HangarDisplay.PowerDownSeconds + .2f);
            Assert.AreEqual(1, launches, "later launches do nothing");
        }

        [UnityTest]
        public IEnumerator Launch_ShowsTheLampsArmed_ThenPressedOrBlack()
        {
            Open(_ => true, out _);
            yield return null;
            var data = new SerializedObject(console);
            var profile = (HangarLightProfile)data.FindProperty("lightProfile").objectReferenceValue;
            var lamps = data.FindProperty("launchLamps");
            Assert.That(lamps.arraySize, Is.GreaterThan(0), "the console wires its launch lamps");
            var emission = Shader.PropertyToID("_ConstantEmission");
            var block = new MaterialPropertyBlock();
            for (var i = 0; i < lamps.arraySize; i++)
            {
                var lamp = (MeshRenderer)lamps.GetArrayElementAtIndex(i).objectReferenceValue;
                lamp.GetPropertyBlock(block);
                Assert.IsTrue(block.GetColor(emission) == lamp.sharedMaterial.GetColor(emission), lamp.name);
            }

            console.Launch();
            yield return null;
            var pressed = profile.LaunchPressedColor;
            for (var i = 0; i < lamps.arraySize; i++)
            {
                var lamp = (MeshRenderer)lamps.GetArrayElementAtIndex(i).objectReferenceValue;
                lamp.GetPropertyBlock(block);
                var color = block.GetColor(emission);
                Assert.IsTrue(color == pressed || color == Color.black, lamp.name);
            }
        }

        [UnityTest]
        public IEnumerator StatusLamps_EachBlinkOnItsOwn()
        {
            Open(_ => true, out _);
            yield return null;
            var data = new SerializedObject(console);
            var lamps = data.FindProperty("statusLamps");
            var glows = data.FindProperty("statusLampGlows");
            Assert.AreEqual(6, lamps.arraySize, "six status lamps");
            Assert.AreEqual(6, glows.arraySize, "one glow per status lamp");

            for (var i = 0; i < glows.arraySize; i++)
                Assert.IsTrue(glows.GetArrayElementAtIndex(i).FindPropertyRelative("card").objectReferenceValue,
                    $"status lamp {i + 1} has a glow card");

            // Noise can hold a lamp steady for a while, so sample until each has changed, within a bound.
            var seen = new HashSet<Color>[lamps.arraySize];
            for (var i = 0; i < seen.Length; i++) seen[i] = new HashSet<Color>();
            var differed = false;
            var start = Time.unscaledTime;
            while (Time.unscaledTime - start < 1.5f ||
                   (Time.unscaledTime - start < 6f && (!differed || System.Array.Exists(seen, values => values.Count < 2))))
            {
                yield return null;
                var levels = new float[seen.Length];
                for (var i = 0; i < seen.Length; i++)
                {
                    var color = LampColor(lamps, i);
                    seen[i].Add(color);
                    levels[i] = color.maxColorComponent /
                                glows.GetArrayElementAtIndex(i).FindPropertyRelative("color").colorValue.maxColorComponent;
                    if (Mathf.Abs(levels[i] - levels[0]) > .01f) differed = true;
                }
            }
            for (var i = 0; i < seen.Length; i++)
                Assert.That(seen[i].Count, Is.GreaterThan(1), $"status lamp {i + 1} blinks");
            Assert.IsTrue(differed, "the status lamps are not all alike in some frame");
        }

        [UnityTest]
        public IEnumerator Launch_DoesNothing_WhileTheShipIsLocked()
        {
            Open(ship => ship.name == "Vanguard", out _);
            yield return null;
            console.Selection.StepShip(1);
            Assert.IsTrue(console.Selection.ShipLocked, "test premise: the second ship is locked");

            console.Launch();
            Assert.IsFalse(console.InputLocked, "a refused launch leaves the console live");
            Assert.IsFalse(console.MainDisplay.PoweringDown);
            Assert.IsFalse(console.WeaponDisplay.PoweringDown);
            yield return new WaitForSecondsRealtime(HangarDisplay.PowerDownSeconds + .2f);
            Assert.AreEqual(0, launches);
            Assert.That(console.MainDisplay.Level, Is.GreaterThan(.8f), "the screen stays lit");
            Assert.That(console.WeaponDisplay.Level, Is.GreaterThan(.8f), "the weapon screen stays lit");
        }

        [UnityTest]
        public IEnumerator PhysicalButtons_StepShipAndShownWeaponIndependently()
        {
            var catalog = ShowCatalog(onlyStarter: false);
            yield return null;
            var primaries = Kind(catalog, ordnance: false);
            var ordnance = Kind(catalog, ordnance: true);
            Assert.That(primaries.Length, Is.GreaterThan(1));
            Assert.That(ordnance.Length, Is.GreaterThan(1));

            var ship = console.Selection.Ship;
            Press(console.WeaponNextButton);
            Assert.AreSame(primaries[0], console.Selection.Weapon);
            Assert.IsNull(console.Selection.Ordnance);
            Assert.AreSame(ship, console.Selection.Ship);
            Press(console.WeaponNextButton);
            Assert.AreSame(primaries[1], console.Selection.Weapon);
            Press(console.WeaponPreviousButton);
            Assert.AreSame(primaries[0], console.Selection.Weapon);

            console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>()
                .Tab(WeaponSlot.Secondary).onClick.Invoke();
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            Press(console.WeaponNextButton);
            Assert.AreSame(ordnance[0], console.Selection.Ordnance);
            Assert.AreSame(primaries[0], console.Selection.Weapon);
            Press(console.WeaponNextButton);
            Assert.AreSame(ordnance[1], console.Selection.Ordnance);
            Press(console.WeaponPreviousButton);
            Assert.AreSame(ordnance[0], console.Selection.Ordnance);
            Assert.AreSame(primaries[0], console.Selection.Weapon);
            Assert.AreSame(ship, console.Selection.Ship);

            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            Press(console.NextButton);
            Assert.AreNotSame(ship, console.Selection.Ship);
            var mounts = console.Selection.Ship.Weapons;
            Assert.AreSame(mounts.PrimaryMountPrefab, console.Selection.Weapon);
            Assert.AreSame(mounts.SecondaryMountPrefab, console.Selection.Ordnance);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            Press(console.PreviousButton);
            Assert.AreSame(ship, console.Selection.Ship);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
        }

        [UnityTest]
        public IEnumerator LockedShip_DimsTheWeaponPanel_AndItReadsEachWeapon()
        {
            var catalog = ShowCatalog(onlyStarter: true);
            yield return null;
            var main = console.GetComponentInChildren<HangarMainDisplayView>();
            var weapons = console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>();
            Assert.IsFalse(weapons.Dimmed, "the starter leaves the weapon panel lit");

            var prose = weapons.transform.Find("Canvas/Content/Layout/Content/Description").GetComponent<Text>();
            foreach (var slot in new[] { WeaponSlot.Primary, WeaponSlot.Secondary })
            {
                var offered = Kind(catalog, ordnance: slot == WeaponSlot.Secondary);
                Assert.That(offered.Length, Is.GreaterThan(0));
                console.Selection.SelectWeapon(slot);
                for (var i = 0; i < offered.Length; i++)
                {
                    console.Selection.StepWeapon(1);
                    var weapon = offered[i];
                    Assert.AreSame(weapon, console.Selection.ShownWeapon, weapon.name);
                    Assert.AreEqual(weapon.DisplayName.ToUpperInvariant(), weapons.Title, weapon.name);
                    Assert.AreEqual(weapon.HangarDescription, weapons.Description, weapon.name);
                    Assert.AreEqual(weapon.DisplayName.ToUpperInvariant(), weapons.TabWeapon(slot), weapon.name);
                    var tabIcon = weapons.transform.Find("Canvas/Content/Layout/Content/" +
                        (slot == WeaponSlot.Primary ? "PrimaryIcon" : "OrdnanceIcon")).GetComponent<Image>();
                    Assert.AreSame(weapon.HudIcon, tabIcon.sprite, weapon.name);
                    Canvas.ForceUpdateCanvases();
                    Assert.That(prose.preferredHeight, Is.LessThanOrEqualTo(prose.rectTransform.rect.height), weapon.name);
                }
            }

            Assert.That(catalog.ships.Length, Is.GreaterThan(1));
            Assert.AreEqual(WeaponSlot.Secondary, weapons.Shown);
            Assert.IsFalse(weapons.Lit(WeaponSlot.Primary));
            Assert.IsTrue(weapons.Lit(WeaponSlot.Secondary));
            console.Selection.StepShip(1);
            Assert.AreEqual(WeaponSlot.Secondary, weapons.Shown);
            Assert.IsTrue(console.Selection.ShipLocked, "test premise: the other ship is locked");
            Assert.AreEqual(console.Selection.Ship.HangarDescription, main.Description);
            Assert.That(Prose(main).color.a, Is.EqualTo(1f).Within(1e-4f), "a locked hull's prose stays full strength");
            Assert.IsTrue(weapons.Dimmed, "a locked ship dims the weapon panel");
            console.Selection.StepShip(-1);
            Assert.IsFalse(console.Selection.ShipLocked);
            Assert.IsFalse(weapons.Dimmed, "the starter leaves the weapon panel lit");
        }

        [UnityTest]
        public IEnumerator Show_PaintsAtLeastSixLightsOnEveryPart()
        {
            Open(_ => true, out _);
            yield return null;
            var painted = new SerializedObject(console).FindProperty("paintedParts");
            var block = new MaterialPropertyBlock();
            var countId = Shader.PropertyToID("_HangarLightCount");
            for (var i = 0; i < painted.arraySize; i++)
            {
                var part = (MeshRenderer)painted.GetArrayElementAtIndex(i).objectReferenceValue;
                part.GetPropertyBlock(block);
                Assert.That(block.GetFloat(countId), Is.GreaterThanOrEqualTo(6f), part.name);
            }
        }

        [UnityTest]
        public IEnumerator OfferedHulls_ShowTheirProseOnTheShipScreen_FittedAndUnclipped()
        {
            var catalog = ShowCatalog(onlyStarter: false);
            yield return null;
            Canvas.ForceUpdateCanvases();
            var main = console.GetComponentInChildren<HangarMainDisplayView>();
            var prose = Prose(main);
            var ability = main.transform.Find("Canvas/Content/Layout/Body/KeystoneDescription").GetComponent<Text>();
            for (var i = 0; i < catalog.ships.Length; i++)
            {
                var ship = catalog.ships[i];
                Assert.AreSame(ship, console.Selection.Ship, ship.name);
                Assert.AreEqual(ship.name.ToUpperInvariant(), main.Title, ship.name);
                Assert.AreEqual(ship.HangarDescription, main.Description, ship.name);
                Assert.That(string.IsNullOrWhiteSpace(main.Description), Is.False, ship.name);
                Assert.AreEqual(ship.HangarKeystoneDescription, ability.text, ship.name);
                Assert.That(string.IsNullOrWhiteSpace(ability.text), Is.False, ship.name);
                Assert.IsFalse(main.Locked, ship.name);
                Assert.AreEqual(ship.KeystonePrefab.DisplayName.ToUpperInvariant(), main.KeystoneName, ship.name);
                Canvas.ForceUpdateCanvases();
                Assert.That(prose.preferredHeight, Is.LessThanOrEqualTo(prose.rectTransform.rect.height), ship.name);
                Assert.That(ability.preferredHeight, Is.LessThanOrEqualTo(ability.rectTransform.rect.height), ship.name);
                if (i + 1 < catalog.ships.Length) console.Selection.StepShip(1);
            }
        }

        [UnityTest]
        public IEnumerator ShowWithTutorial_ShowsTheChecklist_AndGreetsOnce()
        {
            var greeted = new List<CommLine>();
            Open(_ => true, out _, tutorial: true, greeted.Add);
            yield return null;

            Assert.IsTrue(console.ChecklistShown, "the bay checklist is up");
            StringAssert.Contains("A / D", console.transform.Find("Checklist/Keys").GetComponent<Text>().text);

            yield return Elapsed(GreetWait);
            Assert.AreEqual(1, greeted.Count, "the bay greets once per visit");
            Assert.AreSame(console.CommLine, greeted[0], "the greeting is handed the bay's comm line");
            var canvas = console.transform.Find("HangarCommCanvas").GetComponent<Canvas>();
            Assert.AreEqual(RenderMode.ScreenSpaceOverlay, canvas.renderMode);
            Assert.AreEqual(HangarConsole.CompositeSortingOrder + 2, canvas.sortingOrder);
            Assert.IsTrue(console.CommLine.transform.IsChildOf(canvas.transform));
            console.CommLine.Show(new CommMessage("Ellis", Color.white, "Welcome back."), 10f, .2f);
            console.SetPaused(true, false);
            Assert.IsTrue(console.CommLine.Paused);
            Assert.IsFalse(console.CommLine.Speaking);
            console.SetPaused(false, false);
            Assert.IsFalse(console.ChecklistShown);
            Assert.IsTrue(console.CommLine.Speaking, "The checklist does not own the comm line.");
            console.Launch();
            Assert.IsFalse(console.CommLine.Speaking);
            Assert.IsEmpty(console.CommLine.Line);
        }

        [UnityTest]
        public IEnumerator ShowWithoutTutorial_ShowsNoChecklistOrHint_AndNeverGreets()
        {
            var greeted = new List<CommLine>();
            Open(_ => true, out _, tutorial: false, greeted.Add);
            yield return null;

            Assert.IsFalse(console.ChecklistShown);
            yield return Elapsed(GreetWait);
            Assert.IsEmpty(greeted, "no tutorial, no greeting");
        }

        private static IEnumerator Elapsed(float seconds)
        {
            var start = Time.unscaledTime;
            while (Time.unscaledTime - start < seconds) yield return null;
        }

        private static Text Prose(HangarMainDisplayView main) =>
            main.transform.Find("Canvas/Content/Layout/Heading/Description").GetComponent<Text>();

        private Ship Open(System.Func<Ship, bool> earned, out Ship second, bool tutorial = false,
            System.Action<CommLine> greet = null)
        {
            var vanguard = AssetDatabase.LoadAssetAtPath<Ship>(VanguardPath);
            second = AssetDatabase.LoadAssetAtPath<Ship>(ValisPath);
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.starter = vanguard;
            offer.ships = new[] { vanguard, second };
            console = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(ConsolePath));
            launches = 0;
            console.Show(offer, new ShipLoadout(vanguard, null, null), earned, tutorial, greet, () => launches++);
            return vanguard;
        }

        private ItemSubset ShowCatalog(bool onlyStarter)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<Game.GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;
            console = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(ConsolePath));
            launches = 0;
            System.Func<Ship, bool> earned = _ => true;
            if (onlyStarter) earned = ship => ship == catalog.starter;
            console.Show(catalog, new ShipLoadout(catalog.starter, null, null), earned, tutorial: false, greet: null,
                () => launches++);
            return catalog;
        }

        [UnityTest]
        public IEnumerator PointerHover_OutlinesAnArrow_AndLaunchKeepsItsRim()
        {
            Open(_ => true, out _);
            yield return null;
            var eventSystem = new GameObject("TestEventSystem").AddComponent<EventSystem>();
            try
            {
                var part = console.NextButton;
                var control = part.GetComponent<HangarControl>();
                var outline = console.HoverOutlineFor(part);
                Assert.IsFalse(control.Hovered, part.name);
                Assert.IsFalse(outline.activeSelf, part.name);
                var pointer = new PointerEventData(eventSystem);
                ExecuteEvents.Execute(part.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.IsTrue(control.Hovered, part.name);
                yield return null;
                Assert.IsTrue(outline.activeSelf, part.name);
                ExecuteEvents.Execute(part.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Assert.IsFalse(control.Hovered, part.name);
                yield return null;
                Assert.IsFalse(outline.activeSelf, part.name);

                var launch = console.LaunchButton;
                var launchControl = launch.GetComponent<HangarControl>();
                yield return null;
                Assert.IsTrue(console.LaunchRim.activeSelf);
                var launchPointer = new PointerEventData(eventSystem);
                ExecuteEvents.Execute(launch.gameObject, launchPointer, ExecuteEvents.pointerEnterHandler);
                Assert.IsTrue(launchControl.Hovered);
                yield return null;
                Assert.IsTrue(console.LaunchRim.activeSelf);
                Assert.IsTrue(launchControl.Hovered);
                ExecuteEvents.Execute(launch.gameObject, launchPointer, ExecuteEvents.pointerExitHandler);
                Assert.IsFalse(launchControl.Hovered);
                yield return null;
                Assert.IsTrue(console.LaunchRim.activeSelf);
            }
            finally
            {
                Object.Destroy(eventSystem.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator TabHover_BrightensOnlyTheUnshownTab_AndNeverFillsIt()
        {
            Open(_ => true, out _);
            yield return null;
            var weapons = console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>();
            var eventSystem = new GameObject("TestEventSystem").AddComponent<EventSystem>();
            try
            {
                Assert.That(weapons.TabPlateColor(WeaponSlot.Primary).a, Is.GreaterThan(0f));
                Assert.AreEqual(0f, weapons.TabPlateColor(WeaponSlot.Secondary).a);

                var secondaryRest = weapons.TabFrameColor(WeaponSlot.Secondary);
                var secondary = weapons.TabHover(WeaponSlot.Secondary);
                var pointer = new PointerEventData(eventSystem);
                ExecuteEvents.Execute(secondary.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.AreNotEqual(secondaryRest, weapons.TabFrameColor(WeaponSlot.Secondary));
                Assert.AreEqual(0f, weapons.TabPlateColor(WeaponSlot.Secondary).a);
                ExecuteEvents.Execute(secondary.gameObject, pointer, ExecuteEvents.pointerExitHandler);
                Assert.AreEqual(secondaryRest, weapons.TabFrameColor(WeaponSlot.Secondary));

                var primaryRest = weapons.TabFrameColor(WeaponSlot.Primary);
                var primary = weapons.TabHover(WeaponSlot.Primary);
                ExecuteEvents.Execute(primary.gameObject, pointer, ExecuteEvents.pointerEnterHandler);
                Assert.AreEqual(primaryRest, weapons.TabFrameColor(WeaponSlot.Primary));
            }
            finally
            {
                Object.Destroy(eventSystem.gameObject);
            }
        }

        private static void Press(Transform part) => part.GetComponent<HangarControl>().Press();

        private static Color LampColor(SerializedProperty lamps, int index)
        {
            var lamp = (MeshRenderer)lamps.GetArrayElementAtIndex(index).objectReferenceValue;
            var block = new MaterialPropertyBlock();
            lamp.GetPropertyBlock(block);
            return block.GetColor(Shader.PropertyToID("_ConstantEmission"));
        }

        private static WeaponComponent[] Kind(ItemSubset catalog, bool ordnance)
        {
            var list = new List<WeaponComponent>();
            foreach (var weapon in catalog.weapons)
                if (weapon && weapon.IsOrdnance == ordnance) list.Add(weapon);
            return list.ToArray();
        }

        private static bool BarsSettled(HangarMainDisplayView main)
        {
            for (var i = 0; i < HangarStats.Count; i++)
            {
                var bar = main.Bar((HangarStat)i);
                if (!Mathf.Approximately(bar.Fill, bar.Target)) return false;
            }
            return true;
        }

        private static IEnumerator Settled(System.Func<bool> done)
        {
            var start = Time.unscaledTime;
            while (!done() && Time.unscaledTime - start < SettleTimeout) yield return null;
            Assert.IsTrue(done(), $"settled within {SettleTimeout} s");
        }

    }
}
#endif
