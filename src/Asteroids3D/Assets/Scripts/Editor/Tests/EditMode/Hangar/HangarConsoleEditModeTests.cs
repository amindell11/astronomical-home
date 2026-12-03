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
                console.MainScreenGlass.transform, console.PrimaryScreenGlass.transform,
                console.OrdnanceScreenGlass.transform,
                console.SelectorKnob, console.PreviousButton, console.NextButton,
                console.LaunchButton, console.ProjectorLens.transform
            };
            Assert.That(parts.Select(part => part.name), Is.EquivalentTo(new[]
            {
                "MainScreenGlass", "PrimaryScreenGlass", "OrdnanceScreenGlass",
                "SelectorKnob", "PreviousButton", "NextButton", "LaunchButton", "ProjectorLens"
            }));
            Assert.That(parts.Distinct().Count(), Is.EqualTo(8));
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
                foreach (var control in new[] { instance.SelectorKnob, instance.PreviousButton,
                             instance.NextButton, instance.LaunchButton, instance.ProjectorLens.transform })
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
                         "mainDisplay", "primaryDisplay", "ordnanceDisplay",
                         "mainView", "weaponView", "rangeView", "displayProfile", "lightProfile",
                         "launchSurface",
                         "selectorKnob", "knob", "previousButton", "nextButton", "launchButton", "launchLegend"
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
            Assert.That(console.GetComponentsInChildren<HangarControl>(true), Has.Length.EqualTo(4));
            foreach (var name in new[]
                     {
                         "PrimaryPreviousButton", "PrimaryNextButton", "OrdnancePreviousButton",
                         "OrdnanceNextButton"
                     })
            {
                var part = console.GetComponentsInChildren<Transform>(true).Single(transform => transform.name == name);
                Assert.IsFalse(part.gameObject.activeSelf, name);
                Assert.IsNull(part.GetComponent<HangarControl>(), name);
            }
            Assert.That(console.GetComponentsInChildren<HangarDisplay>(true), Has.Length.EqualTo(3));
            foreach (var display in console.GetComponentsInChildren<HangarDisplay>(true))
                Assert.IsNull(display.Canvas.GetComponent<UnityEngine.UI.GraphicRaycaster>(), display.name);
        }

        [Test]
        public void ControlsPressAlongTheirAuthoredUp_AwayFromTheCamera_AndTheKnobTurnsAboutIt()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var camera = console.HardwareCamera.transform;
            foreach (var part in new[]
                     {
                         console.SelectorKnob, console.PreviousButton, console.NextButton, console.LaunchButton
                     })
            {
                var axis = new SerializedObject(part.GetComponent<HangarControl>()).FindProperty("pressAxis").vector3Value;
                Assert.That(Vector3.Distance(axis, Vector3.down), Is.LessThan(.001f), part.name + " presses along its own down");
                Assert.That(Vector3.Dot(part.TransformDirection(axis), camera.forward), Is.GreaterThan(0f), part.name + " presses away from the camera");
            }
            Assert.That(Vector3.Distance(console.KnobAxis, Vector3.up), Is.LessThan(.001f));
            var grip = console.SelectorKnob.GetComponent<MeshFilter>().sharedMesh.bounds.center;
            Assert.That(new Vector2(grip.x, grip.z).magnitude, Is.LessThan(.001f), "the knob's grip is centred on its pivot");
        }

        [Test]
        public void EachSlotHasAnArrowPair_AndEachDisplayPlacesALight()
        {
            var console = AssetDatabase.LoadAssetAtPath<HangarConsole>(PrefabPath);
            var main = console.GetComponentInChildren<HangarMainDisplayView>(true);
            foreach (var step in new[] { -1, 1 })
            {
                var arrow = main.Arrow(step);
                Assert.IsTrue(arrow, $"ship {step}");
                Assert.IsTrue(arrow.targetGraphic && arrow.targetGraphic.raycastTarget, $"ship {step} arrow is clickable");
            }
            var weapons = console.GetComponentsInChildren<HangarWeaponDisplayView>(true);
            Assert.AreEqual(1, weapons.Length, "one weapon panel, on the bottom glass");
            Assert.AreSame(weapons[0], console.OrdnanceDisplay.GetComponent<HangarWeaponDisplayView>());
            Assert.IsNull(console.PrimaryDisplay.GetComponent<HangarWeaponDisplayView>());
            var range = console.PrimaryDisplay.GetComponent<HangarRangeView>();
            Assert.IsTrue(range, "the top glass plays the shown weapon");
            var picture = console.PrimaryDisplay.Canvas.transform.Find("Content/Layout/Content");
            Assert.IsTrue(picture && picture.Find("LaneMask") && picture.Find("Frame"),
                "the range glass has its range-lane mask and frame");
            foreach (var step in new[] { -1, 1 })
            {
                var arrow = weapons[0].Arrow(step);
                Assert.IsTrue(arrow, $"weapon {step}");
                Assert.IsTrue(arrow.targetGraphic && arrow.targetGraphic.raycastTarget, $"weapon {step} arrow is clickable");
            }
            foreach (var display in console.GetComponentsInChildren<HangarDisplay>(true))
            {
                var data = new SerializedObject(display);
                Assert.That(data.FindProperty("lightRange").floatValue, Is.GreaterThan(0f), display.name);
                Assert.That(data.FindProperty("lightDistance").floatValue, Is.GreaterThan(0f), display.name);
            }
        }

        [Test]
        public void WeaponTitleArrows_SitAtTheLeftOfTheName()
        {
            var host = new GameObject("weapon-title");
            try
            {
                var view = HangarDisplayBuilder.BuildWeaponDetails(host.transform, Vector3.zero,
                    new Vector2Int(786, 296), new Rect(0f, 0f, 1f, 1f), null);
                var previous = view.Arrow(-1).GetComponent<RectTransform>();
                var next = view.Arrow(1).GetComponent<RectTransform>();
                var layout = view.transform.Find("Canvas/Content/Layout");
                var title = layout.Find("Content/Title").GetComponent<Text>();
                var icon = layout.Find("Content/IconBox").GetComponent<RectTransform>();
                var description = layout.Find("Content/Description").GetComponent<RectTransform>();

                Assert.That(icon.anchoredPosition.x + icon.sizeDelta.x, Is.LessThan(previous.anchoredPosition.x));
                Assert.That(previous.anchoredPosition.x, Is.EqualTo(254f).Within(.1f));
                Assert.That(next.anchoredPosition.x, Is.EqualTo(310f).Within(.1f));
                Assert.That(previous.anchoredPosition.y, Is.EqualTo(-60f).Within(.1f));
                Assert.AreEqual(new Vector2(48f, 56f), previous.sizeDelta);
                Assert.AreEqual(previous.sizeDelta, next.sizeDelta);
                Assert.That(next.anchoredPosition.x + next.sizeDelta.x, Is.LessThan(title.rectTransform.anchoredPosition.x));
                Assert.IsTrue(title.resizeTextForBestFit);
                Assert.That(description.anchoredPosition.x, Is.EqualTo(256f).Within(.1f));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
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
                         console.MainScreenGlass, console.PrimaryScreenGlass, console.OrdnanceScreenGlass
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
                         (console.PrimaryScreenGlass, console.PrimaryDisplay),
                         (console.OrdnanceScreenGlass, console.OrdnanceDisplay)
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
                             instance.MainDisplay, instance.PrimaryDisplay, instance.OrdnanceDisplay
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
                         console.MainDisplay, console.PrimaryDisplay, console.OrdnanceDisplay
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
