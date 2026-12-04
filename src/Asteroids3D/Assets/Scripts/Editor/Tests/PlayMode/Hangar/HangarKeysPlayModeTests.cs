#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Tests.PlayMode.Common.SimulatedInput;

namespace Tests.PlayMode.Hangar
{
    [Category("UI")]
    [Category("RequiresGraphics")]
    public sealed class HangarKeysPlayModeTests : PlayModeInputTestFixture
    {
        private const string ConsolePath = "Assets/Prefabs/UI/HangarConsole.prefab";
        private const string ValisPath = "Assets/Prefabs/Ships/Valis.prefab";
        private const string NightshadePath = "Assets/Prefabs/Ships/Nightshade.prefab";

        private HangarConsole console;
        private ItemSubset offer;

        [TearDown]
        public void TearDown()
        {
            if (console) Object.Destroy(console.gameObject);
            if (offer) Object.Destroy(offer);
        }

        [UnityTest]
        public IEnumerator ShipWeaponAndSlotKeysAreIndependent_AndLaunchDisablesThem()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var valis = AssetDatabase.LoadAssetAtPath<Ship>(ValisPath);
            var nightshade = AssetDatabase.LoadAssetAtPath<Ship>(NightshadePath);
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.starter = valis;
            offer.ships = new[] { valis, nightshade };
            var catalog = AssetDatabase.LoadAssetAtPath<Game.GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;
            offer.weapons = catalog.weapons;
            console = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(ConsolePath));
            var launched = false;
            console.Show(offer, new ShipLoadout(valis, null, null), _ => true, tutorial: false, greet: null,
                () => launched = true);
            yield return null;

            Press(keyboard.rightArrowKey);
            InputSystem.Update();
            yield return null;
            Assert.AreSame(nightshade, console.Selection.Ship);
            Release(keyboard.rightArrowKey);
            InputSystem.Update();

            var primary = console.Selection.Weapon;
            var ordnance = console.Selection.Ordnance;
            Press(keyboard.cKey);
            InputSystem.Update();
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            Assert.AreSame(primary, console.Selection.Weapon);
            Assert.AreSame(ordnance, console.Selection.Ordnance);
            Release(keyboard.cKey);
            InputSystem.Update();

            Press(keyboard.eKey);
            InputSystem.Update();
            Assert.AreNotSame(ordnance, console.Selection.Ordnance);
            Assert.AreSame(primary, console.Selection.Weapon);
            Assert.AreSame(nightshade, console.Selection.Ship);
            Release(keyboard.eKey);
            InputSystem.Update();

            Press(keyboard.aKey);
            InputSystem.Update();
            Assert.AreSame(valis, console.Selection.Ship);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            Release(keyboard.aKey);
            InputSystem.Update();
            Press(keyboard.dKey);
            InputSystem.Update();
            Assert.AreSame(nightshade, console.Selection.Ship);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            Release(keyboard.dKey);
            InputSystem.Update();

            Press(keyboard.zKey);
            InputSystem.Update();
            Assert.AreEqual(WeaponSlot.Primary, console.Selection.ShownWeaponSlot);
            Release(keyboard.zKey);
            InputSystem.Update();
            primary = console.Selection.Weapon;
            ordnance = console.Selection.Ordnance;
            Press(keyboard.eKey);
            InputSystem.Update();
            Assert.AreNotSame(primary, console.Selection.Weapon);
            Assert.AreSame(ordnance, console.Selection.Ordnance);
            Release(keyboard.eKey);
            InputSystem.Update();
            Press(keyboard.qKey);
            InputSystem.Update();
            Assert.AreSame(primary, console.Selection.Weapon);
            Assert.AreSame(ordnance, console.Selection.Ordnance);
            Release(keyboard.qKey);
            InputSystem.Update();

            Press(keyboard.enterKey);
            InputSystem.Update();
            yield return null;
            Assert.IsTrue(console.InputLocked, "Enter locks the keys");
            Press(keyboard.leftArrowKey);
            Press(keyboard.eKey);
            Press(keyboard.cKey);
            InputSystem.Update();
            yield return null;
            Assert.AreSame(nightshade, console.Selection.Ship, "ship key after Enter steps nothing");
            Assert.AreSame(primary, console.Selection.Weapon, "weapon key after Enter steps nothing");
            Assert.AreSame(ordnance, console.Selection.Ordnance);
            Assert.AreEqual(WeaponSlot.Primary, console.Selection.ShownWeaponSlot);
            var start = Time.unscaledTime;
            while (!launched && Time.unscaledTime - start < 3f) yield return null;
            Assert.IsTrue(launched, "Enter launches once the screens have powered down");
        }
    }
}
#endif
