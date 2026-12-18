using System.Linq;
using NUnit.Framework;
using UI.Hangar.Audio;
using UI.Hangar.Displays;
using UI.Hangar.Displays.Range;
using UI.Hangar.Hardware;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class HangarConsoleEditModeTests
    {
        private const string PrefabPath = "Assets/Prefabs/UI/HangarConsole.prefab";

        [Test]
        public void ControlsHaveIndependentUnitScalePivotsAndRealMeshes()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var parts = new[]
            {
                console.MainScreenGlass.transform, console.WeaponScreenGlass.transform,
                Named(console, "PrimaryButton"), Named(console, "SecondaryButton"), console.PreviousButton, console.NextButton,
                console.WeaponPreviousButton, console.WeaponNextButton, console.LaunchButton, console.ProjectorLens.transform
            };
            Assert.That(parts.Select(part => part.name), Is.EquivalentTo(new[]
            {
                "MainScreenGlass", "WeaponScreenGlass",
                "PrimaryButton", "SecondaryButton", "PreviousButton", "NextButton", "WeaponPreviousButton", "WeaponNextButton", "LaunchButton", "ProjectorLens"
            }));
            Assert.That(parts.Distinct().Count(), Is.EqualTo(10));
            foreach (var part in parts)
            {
                Assert.That(Vector3.Distance(part.lossyScale, Vector3.one), Is.LessThan(.001f), part.name);
                var mesh = part.GetComponent<MeshFilter>().sharedMesh;
                Assert.That(mesh.vertexCount, Is.GreaterThanOrEqualTo(8), part.name);
                Assert.That(mesh.bounds.center.magnitude, Is.LessThan(.5f), part.name + " pivot");
            }
        }

        [TestCase(1920, 1080)]
        [TestCase(1920, 1200)]
        [TestCase(2520, 1080)]
        public void AllControlsRemainInsideTheFrame(int width, int height)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath));
            try
            {
                instance.Resize(new Vector2Int(width, height));
                var camera = instance.HardwareCamera;
                camera.aspect = (float)width / height;
                foreach (var control in new[] { Named(instance, "PrimaryButton"), Named(instance, "SecondaryButton"), instance.PreviousButton,
                             instance.NextButton, instance.WeaponPreviousButton, instance.WeaponNextButton, instance.LaunchButton, instance.ProjectorLens.transform })
                {
                    var point = camera.WorldToViewportPoint(control.position);
                    Assert.That(point.x, Is.InRange(.01f, .99f), control.name);
                    Assert.That(point.y, Is.InRange(.01f, .99f), control.name);
                    Assert.That(point.z, Is.GreaterThan(0f), control.name);
                }
                Assert.That(instance.Texture.width, Is.EqualTo(width));
                Assert.That(instance.Texture.height, Is.EqualTo(height));
            }
            finally
            {
                Object.DestroyImmediate(instance.gameObject);
            }
        }

        [Test]
        public void TallerViewKeepsHeaderAndDeckCoveringTheFrame()
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath));
            try
            {
                instance.Resize(new Vector2Int(1920, 1080));
                var camera = instance.HardwareCamera;
                var top = camera.ViewportToWorldPoint(new Vector3(.5f, 1f, 10f));
                var bottom = camera.ViewportToWorldPoint(new Vector3(.5f, 0f, 10f));
                // Source-camera silhouette measurements constrain the finite header and deck.
                var headerEdge = camera.ViewportToWorldPoint(new Vector3(.5f, 1.035f, 10f));
                var deckEdge = camera.ViewportToWorldPoint(new Vector3(.5f, -.076f, 10f));

                instance.Resize(new Vector2Int(1920, 1200));
                Assert.That(camera.WorldToViewportPoint(headerEdge).y, Is.InRange(1f, 1.01f));
                Assert.That(camera.WorldToViewportPoint(deckEdge).y, Is.InRange(-.01f, 0f));

                foreach (var size in new[] { new Vector2Int(2520, 1080), new Vector2Int(1920, 1080) })
                {
                    instance.Resize(size);
                    Assert.That(camera.WorldToViewportPoint(top).y, Is.EqualTo(1f).Within(.0001f));
                    Assert.That(camera.WorldToViewportPoint(bottom).y, Is.EqualTo(0f).Within(.0001f));
                }
            }
            finally
            {
                Object.DestroyImmediate(instance.gameObject);
            }
        }

        [Test]
        public void Projector_SitsOnTheLens_AndIsWired()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var projector = console.Projector;
            Assert.IsTrue(projector, "the console wires its projector");
            Assert.IsTrue(projector.transform.IsChildOf(console.transform), "the projector is nested in the console");
            Assert.That(Vector3.Distance(projector.transform.position, console.ProjectorLens.transform.position),
                Is.LessThan(0.01f));
        }

        [Test]
        public void DisplaysControlsAndRaycasterAreWired()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var data = new SerializedObject(console);
            foreach (var name in new[]
                     {
                         "mainDisplay", "weaponDisplay",
                         "mainView", "weaponView", "rangeView", "displayProfile", "lightProfile",
                         "launchSurface",
                         "previousButton", "nextButton", "weaponPreviousButton", "weaponNextButton", "launchButton", "launchLegend",
                         "previousSurface", "nextSurface", "weaponPreviousSurface", "weaponNextSurface",
                         "previousLegend", "nextLegend", "weaponPreviousLegend", "weaponNextLegend",
                         "previousOutline", "nextOutline", "weaponPreviousOutline", "weaponNextOutline", "launchRim",
                         "weaponProjectedLabel"
                     })
                Assert.IsTrue(data.FindProperty(name).objectReferenceValue, name);
            Assert.IsTrue(console.GetComponent<HangarConsoleRaycaster>(), "the console raycasts its own pointers");
            var audio = console.GetComponent<HangarAudio>();
            Assert.IsTrue(audio, "the console wires its HangarAudio");
            var audioData = new SerializedObject(audio);
            foreach (var (field, path) in new[]
                     {
                         ("ambienceEvent", "event:/Hangar/Ambience"),
                         ("holoAmbienceEvent", "event:/Hangar/HoloAmbience"),
                         ("holoSwapEvent", "event:/Hangar/HoloSwap"),
                         ("launchButtonEvent", "event:/Hangar/LaunchButton"),
                         ("launchDeniedEvent", "event:/Hangar/LaunchDenied"),
                         ("stepButtonEvent", "event:/Hangar/StepButton"),
                         ("commMessageEvent", "event:/HUD/CommMessage")
                     })
                Assert.AreEqual(path, audioData.FindProperty(field).FindPropertyRelative("Path").stringValue, field);
            Assert.That(console.GetComponentsInChildren<HangarControl>(true), Has.Length.EqualTo(5));
            foreach (var name in new[] { "PrimaryButton", "SecondaryButton" })
            {
                var mesh = Named(console, name);
                Assert.IsNull(mesh.GetComponent<HangarControl>(), name);
            }
            foreach (var name in new[] { "PrimaryLegend", "SecondaryLegend" })
                Assert.IsFalse(Named(console, name).gameObject.activeSelf, name);
            foreach (var control in new[] { console.WeaponPreviousButton, console.WeaponNextButton })
            {
                Assert.IsTrue(control.gameObject.activeSelf, control.name);
                Assert.IsTrue(control.GetComponent<HangarControl>(), control.name);
            }
            Assert.That(console.GetComponentsInChildren<HangarDisplay>(true), Has.Length.EqualTo(2));
            foreach (var display in console.GetComponentsInChildren<HangarDisplay>(true))
                Assert.IsNull(display.Canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>(), display.name);
        }

        [Test]
        public void ControlsPressAlongTheirAuthoredUp_AwayFromTheCamera()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var camera = console.HardwareCamera.transform;
            foreach (var part in new[]
                     {
                         console.PreviousButton, console.NextButton,
                         console.WeaponPreviousButton, console.WeaponNextButton, console.LaunchButton
                     })
            {
                var axis = new SerializedObject(part.GetComponent<HangarControl>()).FindProperty("pressAxis").vector3Value;
                Assert.That(Vector3.Distance(axis, Vector3.down), Is.LessThan(.001f), part.name + " presses along its own down");
                Assert.That(Vector3.Dot(part.TransformDirection(axis), camera.forward), Is.GreaterThan(0f), part.name + " presses away from the camera");
            }
            foreach (var (button, legend) in new[]
                     {
                         (console.PreviousButton, "PreviousLegend"), (console.NextButton, "NextLegend"),
                         (console.WeaponPreviousButton, "WeaponPreviousLegend"), (console.WeaponNextButton, "WeaponNextLegend")
                     })
                Assert.IsNotNull(button.Find(legend), legend + " moves with its keycap");
            var data = new SerializedObject(console);
            var rim = (MeshRenderer)data.FindProperty("launchRim").objectReferenceValue;
            Assert.AreNotSame(console.LaunchButton.GetComponent<MeshFilter>().sharedMesh,
                rim.GetComponent<MeshFilter>().sharedMesh, "An enlarged key projects its engraving across LAUNCH.");
            var launchLegend = Named(console, "LaunchLegend");
            var legendMaterial = launchLegend.GetComponent<MeshRenderer>().sharedMaterial;
            var nextMesh = Named(console, "NextLegend").GetComponent<MeshFilter>().sharedMesh;
            var previousMesh = Named(console, "PreviousLegend").GetComponent<MeshFilter>().sharedMesh;
            var chevrons = data.FindProperty("launchChevrons");
            Assert.AreEqual(4, chevrons.arraySize);
            var expected = new[]
            {
                (mesh: nextMesh, x: .68f),
                (mesh: nextMesh, x: .80f),
                (mesh: previousMesh, x: -.68f),
                (mesh: previousMesh, x: -.80f)
            };
            for (var i = 0; i < expected.Length; i++)
            {
                var renderer = chevrons.GetArrayElementAtIndex(i).objectReferenceValue as MeshRenderer;
                Assert.IsTrue(renderer, "launch chevron " + i);
                Assert.AreSame(launchLegend, renderer.transform.parent, renderer.name);
                Assert.AreSame(expected[i].mesh, renderer.GetComponent<MeshFilter>().sharedMesh, renderer.name);
                Assert.AreSame(legendMaterial, renderer.sharedMaterial, renderer.name);
                Assert.That(Vector3.Distance(renderer.transform.localPosition, new Vector3(expected[i].x, .005f, 0f)),
                    Is.LessThan(.0001f), renderer.name);
                Assert.IsNull(renderer.GetComponent<Collider>(), renderer.name);
            }
        }

        [TestCase("Ship", "CHANGE SHIP")]
        [TestCase("Weapon", "CHANGE PRIMARY")]
        public void ProjectedLabelsFollowTheirOwnEmittersAndKeyPairs(string name, string value)
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var camera = console.HardwareCamera;
            var parts = console.GetComponentsInChildren<MeshRenderer>(true);
            var emitter = parts.Single(part => part.name == name + "LabelEmitter");
            var fan = parts.Single(part => part.name == name + "LabelFan");
            var label = console.transform.Find(name + "ProjectedLabel");
            Assert.IsNotNull(label);
            var text = label.GetComponentInChildren<Text>(true);
            Assert.AreEqual(value, text.text);
            Assert.AreEqual("Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf", AssetDatabase.GetAssetPath(text.font));
            Assert.IsFalse(text.raycastTarget);
            Assert.IsNull(label.GetComponent<GraphicRaycaster>());
            Assert.That(label.GetComponent<Canvas>().renderMode, Is.EqualTo(RenderMode.WorldSpace));
            Assert.That(label.gameObject.layer, Is.EqualTo(emitter.gameObject.layer));
            Assert.That(fan.gameObject.layer, Is.EqualTo(emitter.gameObject.layer));

            var source = camera.WorldToViewportPoint(emitter.transform.position);
            var projected = camera.WorldToViewportPoint(label.position);
            Assert.That(projected.x, Is.EqualTo(source.x).Within(.001f));
            Assert.That(projected.y - source.y, Is.InRange(.017f, .025f));
            Assert.That(projected.z, Is.LessThan(source.z));
            Assert.That(Vector3.Angle(label.forward, camera.transform.forward), Is.LessThan(.01f));
            var previous = name == "Ship" ? console.PreviousButton : console.WeaponPreviousButton;
            var next = name == "Ship" ? console.NextButton : console.WeaponNextButton;
            var between = (previous.position + next.position) * .5f;
            var across = Vector3.ProjectOnPlane(next.position - previous.position, camera.transform.forward).normalized;
            Assert.That(Mathf.Abs(Vector3.Dot(label.right, across)), Is.GreaterThan(.999f));
            Assert.That(Mathf.Abs(Vector3.Dot(emitter.transform.position - between, across)), Is.LessThan(.1f));
            var foot = fan.transform.TransformPoint(Vector3.down * .5f);
            Assert.That(Vector3.Distance(foot, emitter.transform.position), Is.LessThan(.03f));
        }
        [Test]
        public void WeaponPanelAndDemoShareOneGlass_AndEachDisplayPlacesALight()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var weapons = console.GetComponentsInChildren<HangarWeaponDisplayView>(true);
            Assert.AreEqual(1, weapons.Length);
            Assert.AreSame(weapons[0], console.WeaponDisplay.GetComponent<HangarWeaponDisplayView>());
            Assert.IsTrue(console.WeaponDisplay.GetComponent<HangarRangeView>());
            var demo = console.WeaponDisplay.Canvas.transform.Find("Content/Layout/Demo");
            Assert.IsTrue(demo.Find("LaneMask") && demo.Find("ReadoutBand/Frame"));
            foreach (var name in new[] { "Reach", "Range", "Close", "Mid", "Long" })
                Assert.IsNull(demo.Find(name), name);
            Assert.AreEqual(0, console.MainDisplay.Canvas.GetComponentsInChildren<Button>(true).Length,
                "ship arrows are hardware only");
            Assert.That(console.WeaponDisplay.Canvas.GetComponentsInChildren<Button>(true)
                .Select(button => button.name), Is.EquivalentTo(new[] { "PrimaryTab", "OrdnanceTab" }));
            foreach (var display in console.GetComponentsInChildren<HangarDisplay>(true))
            {
                var data = new SerializedObject(display);
                Assert.That(data.FindProperty("lightRange").floatValue, Is.GreaterThan(0f), display.name);
                Assert.That(data.FindProperty("lightDistance").floatValue, Is.GreaterThan(0f), display.name);
            }
        }

        [Test]
        public void WeaponGlassUsesTheApprovedFullFaceLayout()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            Assert.AreEqual(new Vector2Int(850, 812), console.WeaponDisplay.Resolution);
            var layout = (RectTransform)console.WeaponDisplay.Canvas.transform.Find("Content/Layout");
            Assert.AreEqual(new Vector2(737f, 704f), layout.sizeDelta);
            Assert.That(layout.localScale.x, Is.EqualTo(850f / 737f).Within(.002f));
            AssertBox(layout, "Content/Icon", 132f, 25f, 54f, 54f);
            AssertBox(layout, "Content/Title", 198f, 14f, 503f, 76f);
            AssertBox(layout, "Content/Description", 36f, 98f, 665f, 80f);
            AssertBox(layout, "PrimaryTab", 36f, 484f, 324f, 186f);
            AssertBox(layout, "OrdnanceTab", 377f, 484f, 324f, 186f);
            AssertBox(layout, "Content/PrimaryFrame", 36f, 484f, 324f, 186f);
            AssertBox(layout, "Content/OrdnanceFrame", 377f, 484f, 324f, 186f);
            Assert.IsNull(layout.Find("Demo/Brackets"));
            Assert.IsNull(layout.Find("Demo/ReadoutBand/CautionWord"));
            Assert.AreEqual("SECONDARY", layout.Find("Content/OrdnanceSlot").GetComponent<Text>().text);
            Assert.AreEqual("PRIMARY", layout.Find("Content/PrimarySlot").GetComponent<Text>().text);
            var primaryTab = (RectTransform)layout.Find("PrimaryTab");
            var primaryIcon = (RectTransform)layout.Find("Content/PrimaryIcon");
            var primaryWeapon = (RectTransform)layout.Find("Content/PrimaryWeapon");
            var primarySlot = (RectTransform)layout.Find("Content/PrimarySlot");
            var iconMid = -primaryIcon.anchoredPosition.y + primaryIcon.sizeDelta.y * .5f;
            var tabMid = -primaryTab.anchoredPosition.y + primaryTab.sizeDelta.y * .5f;
            Assert.That(iconMid, Is.EqualTo(tabMid).Within(.01f), "the icon is centered in the tab");
            Assert.That(primaryWeapon.anchoredPosition.x, Is.GreaterThan(primaryIcon.anchoredPosition.x),
                "the weapon name sits to the right of the icon");
            Assert.AreEqual(primarySlot.anchoredPosition.x, primaryWeapon.anchoredPosition.x,
                "the slot label and weapon name align left");
            Assert.That(-primarySlot.anchoredPosition.y + primarySlot.sizeDelta.y,
                Is.LessThanOrEqualTo(-primaryWeapon.anchoredPosition.y),
                "the slot label sits above the weapon name");
            Assert.IsNotNull(layout.Find("Content/PrimaryPlate"));
            Assert.IsNotNull(layout.Find("Content/OrdnancePlate"));
            AssertBox(layout, "Content/PrimaryIcon", 52f, 537f, 80f, 80f);
            AssertBox(layout, "Content/PrimaryWeapon", 140f, 559f, 206f, 80f);
            AssertBox(layout, "Content/PrimarySlot", 140f, 515f, 206f, 44f);
            AssertBox(layout, "Content/PrimaryPlate", 36f, 484f, 324f, 186f);
            AssertBox(layout, "Content/OrdnancePlate", 377f, 484f, 324f, 186f);
            var primary = layout.Find("Content/PrimaryWeapon").GetComponent<Text>();
            var ordnance = layout.Find("Content/OrdnanceWeapon").GetComponent<Text>();
            Assert.AreEqual(primary.color, ordnance.color);
            Assert.AreEqual(primary.resizeTextMaxSize, ordnance.resizeTextMaxSize);
        }

        private static Transform Named(Component root, string name) =>
            root.GetComponentsInChildren<Transform>(true).Single(part => part.name == name);

        private static void AssertBox(RectTransform layout, string path, float x, float y, float width, float height)
        {
            var box = (RectTransform)layout.Find(path);
            Assert.AreEqual(new Vector2(x, -y), box.anchoredPosition, path);
            Assert.AreEqual(new Vector2(width, height), box.sizeDelta, path);
        }

        [Test]
        public void CameraMatchesTheApprovedLensAndPose()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var camera = console.HardwareCamera;
            Assert.That(Vector3.Distance(camera.transform.localPosition, new Vector3(0f, 6.8f, -18f)), Is.LessThan(.0001f));
            Assert.That(Vector3.Angle(camera.transform.forward, new Vector3(0f, -.1131574f, .9935771f)), Is.LessThan(.001f));
            Assert.That(camera.fieldOfView, Is.EqualTo(34.11393f).Within(.0001f));
        }

        [Test]
        public void GlassUsesTheWholeDisplayUvRange()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            foreach (var glass in new[]
                     {
                         console.MainScreenGlass, console.WeaponScreenGlass
                     })
            {
                var mesh = glass.GetComponent<MeshFilter>().sharedMesh;
                var data = Mesh.AcquireReadOnlyMeshData(mesh);
                using var uv = new Unity.Collections.NativeArray<Vector2>(data[0].vertexCount, Unity.Collections.Allocator.Temp);
                data[0].GetUVs(0, uv);
                Assert.That(uv.Min(point => point.x), Is.EqualTo(0f).Within(.001f), glass.name);
                Assert.That(uv.Max(point => point.x), Is.EqualTo(1f).Within(.001f), glass.name);
                Assert.That(uv.Min(point => point.y), Is.EqualTo(0f).Within(.001f), glass.name);
                Assert.That(uv.Max(point => point.y), Is.EqualTo(1f).Within(.001f), glass.name);
                data.Dispose();
            }
        }

        [Test]
        public void GlassCarriesNoReference_AndItsDisplayIsTheGlassAtTwoHundredPixelsPerUnit()
        {
            const float pixelsPerUnit = 200f;
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            foreach (var (glass, display) in new[]
                     {
                         (console.MainScreenGlass, console.MainDisplay),
                         (console.WeaponScreenGlass, console.WeaponDisplay)
                     })
            {
                Assert.IsNull(glass.sharedMaterial.GetTexture("_BaseMap"), glass.name);
                Assert.IsNull(glass.sharedMaterial.GetTexture("_EmissionMap"), glass.name);
                Assert.That(glass.sharedMaterial.GetFloat("_UseEmissionAlpha"), Is.EqualTo(0f), glass.name);
                var size = glass.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                var face = new[] { size.x, size.y, size.z };
                System.Array.Sort(face);
                var pixels = new[] { display.Resolution.x / pixelsPerUnit, display.Resolution.y / pixelsPerUnit };
                System.Array.Sort(pixels);
                Assert.That(pixels[0], Is.EqualTo(face[1]).Within(.005f), glass.name);
                Assert.That(pixels[1], Is.EqualTo(face[2]).Within(.005f), glass.name);
            }
        }

        [TestCase(1920, 1080)]
        [TestCase(1920, 1200)]
        [TestCase(2520, 1080)]
        public void DisplayRootsSitOutsideTheHardwareFrustum(int width, int height)
        {
            var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath));
            try
            {
                instance.Resize(new Vector2Int(width, height));
                var planes = GeometryUtility.CalculateFrustumPlanes(instance.HardwareCamera);
                foreach (var display in new[]
                         {
                             instance.MainDisplay, instance.WeaponDisplay
                         })
                {
                    var corners = new Vector3[4];
                    display.Canvas.GetComponent<RectTransform>().GetWorldCorners(corners);
                    var bounds = new Bounds(corners[0], Vector3.zero);
                    for (var i = 1; i < corners.Length; i++) bounds.Encapsulate(corners[i]);
                    Assert.IsFalse(GeometryUtility.TestPlanesAABB(planes, bounds), display.name);
                }
            }
            finally
            {
                Object.DestroyImmediate(instance.gameObject);
            }
        }

        [Test]
        public void GlowCardsMatchTheLampsAndOverheads()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var data = new SerializedObject(console);
            var lamps = data.FindProperty("lampGlows");
            var overheads = data.FindProperty("overheadGlows");
            Assert.That(overheads.arraySize, Is.LessThanOrEqualTo(2));
            foreach (var cards in new[] { lamps, overheads })
                for (var i = 0; i < cards.arraySize; i++)
                    Assert.IsTrue(cards.GetArrayElementAtIndex(i).FindPropertyRelative("card").objectReferenceValue,
                        cards.name);
            for (var i = 0; i < lamps.arraySize; i++)
                Assert.That(lamps.GetArrayElementAtIndex(i).FindPropertyRelative("color").colorValue,
                    Is.Not.EqualTo(Color.black), "lamp " + i);
            Assert.IsTrue(data.FindProperty("lensGlow").FindPropertyRelative("card").objectReferenceValue, "lens glow");
        }

        [Test]
        public void EachDisplayFitsItsLayoutInsideTheContentRectangle()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            foreach (var display in new[]
                     {
                         console.MainDisplay, console.WeaponDisplay
                     })
            {
                var content = display.Canvas.transform.Find("Content") as RectTransform;
                Assert.IsTrue(content, display.name);
                var layout = content.Find("Layout") as RectTransform;
                Assert.IsTrue(layout, display.name);
                var scale = layout.localScale;
                Assert.That(scale.x, Is.GreaterThan(0f), display.name);
                Assert.That(scale.y, Is.EqualTo(scale.x).Within(.0001f), display.name);
                Assert.That(scale.z, Is.EqualTo(scale.x).Within(.0001f), display.name);
                var scaled = new Vector2(layout.rect.width * scale.x, layout.rect.height * scale.y);
                var span = content.anchorMax - content.anchorMin;
                var room = new Vector2(span.x * display.Resolution.x, span.y * display.Resolution.y);
                Assert.That(scaled.x, Is.LessThanOrEqualTo(room.x + .5f), display.name);
                Assert.That(scaled.y, Is.LessThanOrEqualTo(room.y + .5f), display.name);
            }
        }
    }
}
