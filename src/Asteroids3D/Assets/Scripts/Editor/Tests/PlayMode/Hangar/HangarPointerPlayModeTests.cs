#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Ships.Loadout;
using Ships.Command;
using UI.Hangar.Displays;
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
    public sealed class HangarPointerPlayModeTests
    {
        private const string PrefabPath = "Assets/Prefabs/UI/HangarConsole.prefab";
        private static readonly Vector2Int[] Views = { new(1920, 1080), new(1920, 1200), new(2520, 1080) };

        private HangarConsole console;
        private GameObject eventSystemObject;

        [TearDown]
        public void TearDown()
        {
            if (console) UnityEngine.Object.Destroy(console.gameObject);
            if (eventSystemObject) UnityEngine.Object.Destroy(eventSystemObject);
        }

        [UnityTest]
        public IEnumerator ViewportHitsTheSlotUnderThatGlassPoint_AndTheControlUnderItsCentre(
            [ValueSource(nameof(Views))] Vector2Int pixels)
        {
            console = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath));
            yield return null;

            console.Resize(pixels);
            RenderScreens();
            Canvas.ForceUpdateCanvases();
            var raycaster = console.GetComponent<HangarConsoleRaycaster>();
            var weapons = console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>();
            Hits(raycaster, console.WeaponScreenGlass, console.WeaponDisplay, weapons.Tab(WeaponSlot.Primary), "Primary");
            Hits(raycaster, console.WeaponScreenGlass, console.WeaponDisplay, weapons.Tab(WeaponSlot.Secondary), "Ordnance");
            foreach (var glass in new[] { console.MainScreenGlass, console.WeaponScreenGlass })
            {
                var surface = new MeshSurface(glass.GetComponent<MeshFilter>().sharedMesh);
                var centre = console.HardwareCamera.WorldToViewportPoint(
                    glass.transform.TransformPoint(surface.LocalPoint(new Vector2(.5f, .5f))));
                Assert.IsNull(raycaster.HitAt(new Vector2(centre.x, centre.y)), glass.name + " has no central control");
            }

            foreach (var control in new[]
                     {
                         console.PreviousButton, console.NextButton,
                         console.WeaponPreviousButton, console.WeaponNextButton, console.LaunchButton
                     })
            {
                var viewport = console.HardwareCamera.WorldToViewportPoint(control.GetComponent<Renderer>().bounds.center);
                Assert.AreEqual(control.gameObject, raycaster.HitAt(new Vector2(viewport.x, viewport.y)), control.name);
            }
            foreach (var name in new[] { "PrimaryButton", "SecondaryButton" })
            {
                var part = console.GetComponentsInChildren<Renderer>(true).Single(renderer => renderer.name == name);
                var viewport = console.HardwareCamera.WorldToViewportPoint(part.bounds.center);
                Assert.IsNull(raycaster.HitAt(new Vector2(viewport.x, viewport.y)), name);
            }

            Assert.IsTrue(BodyMisses(console, raycaster), "a viewport point on the console body maps to nothing");
        }

        [UnityTest]
        public IEnumerator APhysicalArrowClick_StepsOnlyItsOwnPanel(
            [ValueSource(nameof(Views))] Vector2Int pixels)
        {
            var offer = AssetDatabase.LoadAssetAtPath<Game.GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;
            console = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath));
            console.Show(offer, new ShipLoadout(offer.starter, null, null), _ => true, tutorial: false, greet: null, null);
            var eventSystem = new GameObject("TestEventSystem").AddComponent<EventSystem>();
            eventSystemObject = eventSystem.gameObject;
            yield return null;

            console.Resize(pixels);
            var ship = console.Selection.Ship;
            foreach (var slot in new[] { WeaponSlot.Primary, WeaponSlot.Secondary })
            {
                console.Selection.SelectWeapon(slot);
                foreach (var button in new[] { console.WeaponNextButton, console.WeaponPreviousButton })
                {
                    var before = console.Selection.ShownWeapon;
                    var other = slot == WeaponSlot.Primary ? console.Selection.Ordnance : console.Selection.Weapon;
                    ClickControl(eventSystem, button);
                    Assert.AreNotSame(before, console.Selection.ShownWeapon, button.name);
                    Assert.AreSame(other, slot == WeaponSlot.Primary ? console.Selection.Ordnance : console.Selection.Weapon);
                    Assert.AreSame(ship, console.Selection.Ship);
                    Assert.AreEqual(slot, console.Selection.ShownWeaponSlot);
                }
            }

            ClickControl(eventSystem, console.NextButton);
            Assert.AreNotSame(ship, console.Selection.Ship);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
            var mounts = console.Selection.Ship.Weapons;
            Assert.AreSame(mounts.PrimaryMountPrefab, console.Selection.Weapon);
            Assert.AreSame(mounts.SecondaryMountPrefab, console.Selection.Ordnance);
            ClickControl(eventSystem, console.PreviousButton);
            Assert.AreSame(ship, console.Selection.Ship);
            Assert.AreEqual(WeaponSlot.Secondary, console.Selection.ShownWeaponSlot);
        }

        [UnityTest]
        public IEnumerator TabClicks_SelectOnlyTheRequestedWeaponSlot_AndPhysicalSlotKeysAreNotRaycastTargets(
            [ValueSource(nameof(Views))] Vector2Int pixels)
        {
            var offer = AssetDatabase.LoadAssetAtPath<Game.GameHost>("Assets/Prefabs/Game/GameHost.prefab").hangarOffer;
            var starter = offer.starter;
            var primary = starter.Weapons.PrimaryMountPrefab;
            var ordnance = starter.Weapons.SecondaryMountPrefab;
            console = UnityEngine.Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath));
            console.Show(offer, new ShipLoadout(starter, primary, ordnance), _ => true, tutorial: false, greet: null, null);
            var eventSystem = new GameObject("TestEventSystem").AddComponent<EventSystem>();
            eventSystemObject = eventSystem.gameObject;
            yield return null;

            console.Resize(pixels);
            RenderScreens();
            Canvas.ForceUpdateCanvases();
            var weapons = console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>();

            foreach (var slot in new[] { WeaponSlot.Secondary, WeaponSlot.Primary })
            {
                Click(eventSystem, console.WeaponDisplay, console.WeaponScreenGlass, weapons.Tab(slot));
                Assert.AreEqual(slot, console.Selection.ShownWeaponSlot);
                Assert.AreSame(primary, console.Selection.Weapon);
                Assert.AreSame(ordnance, console.Selection.Ordnance);
                Assert.AreSame(starter, console.Selection.Ship);
            }

            foreach (var name in new[] { "PrimaryButton", "SecondaryButton" })
            {
                var part = console.GetComponentsInChildren<Renderer>(true).Single(renderer => renderer.name == name);
                var viewport = console.HardwareCamera.WorldToViewportPoint(part.bounds.center);
                Assert.IsNull(console.GetComponent<HangarConsoleRaycaster>().HitAt(new Vector2(viewport.x, viewport.y)), name);
            }
        }

        private void ClickControl(EventSystem eventSystem, Transform control)
        {
            var viewport = console.HardwareCamera.WorldToViewportPoint(control.GetComponent<Renderer>().bounds.center);
            var hit = console.GetComponent<HangarConsoleRaycaster>().HitAt(new Vector2(viewport.x, viewport.y));
            Assert.AreEqual(control.gameObject, hit, control.name);
            var pointer = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(hit, pointer, ExecuteEvents.pointerClickHandler);
        }

        private void Hits(HangarConsoleRaycaster raycaster, MeshRenderer glass, HangarDisplay display, Button button,
            string label)
        {
            var rect = (RectTransform)button.transform;
            var pixel = display.DisplayCamera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
            var uv = new Vector2(pixel.x / display.Resolution.x, pixel.y / display.Resolution.y);
            Assert.That(uv.x, Is.InRange(.05f, .95f), label);
            Assert.That(uv.y, Is.InRange(.05f, .95f), label);
            var surface = new MeshSurface(glass.GetComponent<MeshFilter>().sharedMesh);
            var viewport = console.HardwareCamera.WorldToViewportPoint(
                glass.transform.TransformPoint(surface.LocalPoint(uv)));
            Assert.That(viewport.z, Is.GreaterThan(0f), label);
            Assert.AreEqual(button.gameObject, raycaster.HitAt(new Vector2(viewport.x, viewport.y)), label);
        }

        private void Click(EventSystem eventSystem, HangarDisplay display, MeshRenderer glass, Button button)
        {
            display.DisplayCamera.Render();
            Canvas.ForceUpdateCanvases();
            var hit = console.GetComponent<HangarConsoleRaycaster>().HitAt(Viewport(display, glass, button));
            Assert.AreEqual(button.gameObject, hit, button.name);
            var pointer = new PointerEventData(eventSystem) { button = PointerEventData.InputButton.Left };
            ExecuteEvents.Execute(hit, pointer, ExecuteEvents.pointerClickHandler);
        }

        private void RenderScreens()
        {
            console.MainDisplay.DisplayCamera.Render();
            console.WeaponDisplay.DisplayCamera.Render();
        }

        private Vector2 Viewport(HangarDisplay display, MeshRenderer glass, Button button)
        {
            var rect = (RectTransform)button.transform;
            var pixel = display.DisplayCamera.WorldToScreenPoint(rect.TransformPoint(rect.rect.center));
            var uv = new Vector2(pixel.x / display.Resolution.x, pixel.y / display.Resolution.y);
            var surface = new MeshSurface(glass.GetComponent<MeshFilter>().sharedMesh);
            var viewport = console.HardwareCamera.WorldToViewportPoint(
                glass.transform.TransformPoint(surface.LocalPoint(uv)));
            return new Vector2(viewport.x, viewport.y);
        }

        private static bool BodyMisses(HangarConsole console, HangarConsoleRaycaster raycaster)
        {
            var body = console.GetComponentsInChildren<MeshRenderer>(true).SingleOrDefault(renderer => renderer.name == "ConsoleBody");
            Assert.IsTrue(body, "test premise: the console has a body");
            var mesh = body.GetComponent<MeshFilter>().sharedMesh;
            var surface = new MeshSurface(mesh);
            var vertices = mesh.vertices;
            var triangles = mesh.triangles;
            var camera = console.HardwareCamera;
            for (var i = 0; i < triangles.Length; i += 3)
            {
                var local = (vertices[triangles[i]] + vertices[triangles[i + 1]] + vertices[triangles[i + 2]]) / 3f;
                var world = body.transform.TransformPoint(local);
                var projected = camera.WorldToViewportPoint(world);
                if (projected.z <= 0f || projected.x < .05f || projected.x > .95f || projected.y < .05f || projected.y > .95f)
                    continue;
                var ray = camera.ViewportPointToRay(new Vector3(projected.x, projected.y, 0f));
                if (!surface.Raycast(ray, body.transform, out var distance, out _)) continue;
                if (Mathf.Abs(distance - Vector3.Distance(ray.origin, world)) > .05f) continue;
                if (raycaster.HitAt(new Vector2(projected.x, projected.y))) continue;
                return true;
            }
            return false;
        }
    }
}
#endif
