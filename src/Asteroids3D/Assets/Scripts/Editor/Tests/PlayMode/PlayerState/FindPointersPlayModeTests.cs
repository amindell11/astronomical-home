using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Objectives;
using Objectives.Presentation;
using Ships;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UI.Objectives;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.PlayerState
{
    /// <summary>
    /// A find beyond the minimap's range points from the rim toward it with its icon; in range, or closed, it shows no pointer.
    /// A live unconcealed enemy beyond range points from the rim with only an arrowhead; in range, concealed, inactive or gone, it shows none.
    /// Off the world camera's view, the same finds and enemies get a screen-edge pointer. In view, an enemy, the player, a concealed or destroyed ship, and a non-pulsing find with no closing time get none; a find with a known closing time keeps its icon and ring there, lifted above it, with no arrow.
    /// A find the objective line names pulses its icon while its ring holds its size; the rest hold still.
    /// </summary>
    [Category("UI")]
    [Category("RequiresLfsPng")]
    public class FindPointersPlayModeTests
    {
        private const string IconPath = "Assets/Visuals/Ui/Minimap/Finds/RepairFind.png";
        private static readonly Color EnemyColour = new Color(1f, .2f, .1f, 1f);

        private GameObject root;
        private ObjectiveService service;
        private Canvas canvas;
        private RectTransform minimap;
        private SubscribedSet<Ship> ships;
        private Ship ship;
        private Ship player;
        private bool holdOpeningObjective;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Find pointers");
            service = root.AddComponent<ObjectiveService>();
            canvas = Child("HUD").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            minimap = (RectTransform)Child("Minimap").transform;
            minimap.SetParent(canvas.transform, false);
            minimap.sizeDelta = new Vector2(200, 200);

            var camera = Child("Minimap camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -50);
            camera.orthographic = true;
            camera.orthographicSize = 56;
            camera.aspect = 1f;
            camera.enabled = false;

            var worldCamera = Child("World camera").AddComponent<Camera>();
            worldCamera.transform.position = Vector3.zero;
            worldCamera.transform.rotation = Quaternion.identity;
            worldCamera.fieldOfView = 60f;
            worldCamera.aspect = 1f;
            worldCamera.enabled = false;
            ships = new SubscribedSet<Ship>();
            FindPointers.Create(minimap, holdOpeningObjective: () => holdOpeningObjective).Initialize(service, camera, worldCamera, canvas, ships, EnemyColour);
        }

        [TearDown]
        public void TearDown()
        {
            ShipTestFactory.DestroyShip(ship);
            ShipTestFactory.DestroyShip(player);
            Object.DestroyImmediate(root);
        }

        private GameObject Child(string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(root.transform, false);
            return child;
        }

        [UnityTest]
        public IEnumerator AFindBeyondRange_PointsFromTheRim_AndInRangeOrClosed_ShowsNone()
        {
            var icon = TestAssets.Load<Sprite>(IconPath);
            var target = Child("Station").transform;
            target.position = new Vector3(200, 100, 0);
            var colour = Color.cyan;
            var find = service.MarkFind(target, icon, colour, FindOffer.Repair);
            yield return null;

            var pointer = minimap.Find("Find pointers/Find pointer").GetComponent<Image>();
            var arrow = minimap.Find("Find pointers/Find pointer arrow").GetComponent<NavTab>();
            var direction = new Vector2(200, 100).normalized;
            Assert.IsTrue(pointer.enabled && arrow.enabled, "A find beyond range shows a pointer.");
            Assert.AreSame(icon, pointer.sprite, "The pointer shows the find's icon.");
            Assert.AreEqual(colour, pointer.color, "The icon takes the find's colour.");
            Assert.AreEqual(colour, arrow.color, "The arrowhead takes the find's colour.");
            Assert.Less(Vector2.Angle(pointer.rectTransform.anchoredPosition, direction), .5f, "The pointer sits toward the find.");
            Assert.That(pointer.rectTransform.anchoredPosition.magnitude, Is.InRange(70f, 100f), "The pointer sits on the rim.");
            Assert.Greater(arrow.rectTransform.anchoredPosition.magnitude, pointer.rectTransform.anchoredPosition.magnitude,
                "The arrowhead sits outside the icon.");
            Assert.Less(Vector2.Angle(arrow.rectTransform.localRotation * Vector3.up, direction), .5f,
                "The arrowhead aims at the find.");

            target.position = new Vector3(20, 10, 0);
            yield return null;
            Assert.IsFalse(pointer.enabled || arrow.enabled, "In range the find's own marker shows instead.");

            target.position = new Vector3(-150, 0, 0);
            yield return null;
            Assert.IsTrue(pointer.enabled);
            Assert.Less(Vector2.Angle(pointer.rectTransform.anchoredPosition, Vector2.left), .5f);

            find.Close();
            yield return null;
            Assert.IsFalse(pointer.enabled || arrow.enabled, "A closed find drops its pointer.");
        }

        [UnityTest]
        public IEnumerator AnEnemyBeyondRange_PointsFromTheRim_AndInRangeConcealedOrGone_ShowsNone()
        {
            ship = ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero);
            ship.transform.position = new Vector3(0f, 200f, 0f);
            ships.Add(ship);
            player = ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero);
            player.tag = "Player";
            player.transform.position = new Vector3(0f, -200f, 0f);
            ships.Add(player);

            yield return null;
            var shown = VisiblePointers();
            Assert.AreEqual(1, shown.arrows.Count, "An enemy beyond range shows one arrowhead.");
            Assert.AreEqual(EnemyColour, shown.arrows[0].color);
            Assert.Less(Vector2.Angle(shown.arrows[0].rectTransform.anchoredPosition, Vector2.up), .5f,
                "The arrowhead sits toward the enemy.");
            Assert.That(shown.arrows[0].rectTransform.anchoredPosition.magnitude, Is.InRange(70f, 100f),
                "The arrowhead sits on the rim.");
            Assert.AreEqual(0, shown.icons.Count, "An enemy pointer has no icon.");

            ship.transform.position = new Vector3(0f, 20f, 0f);
            yield return null;
            Assert.AreEqual(0, VisiblePointers().arrows.Count, "In range an enemy shows no pointer.");

            ship.transform.position = new Vector3(200f, 0f, 0f);
            yield return null;
            shown = VisiblePointers();
            Assert.AreEqual(1, shown.arrows.Count);
            Assert.Less(Vector2.Angle(shown.arrows[0].rectTransform.anchoredPosition, Vector2.right), .5f,
                "The arrowhead aims right.");

            ship.Lock.Conceal();
            yield return null;
            Assert.AreEqual(0, VisiblePointers().arrows.Count, "A concealed enemy shows no pointer.");
            ship.Lock.Reveal();
            yield return null;
            Assert.AreEqual(1, VisiblePointers().arrows.Count, "A revealed enemy shows its pointer again.");

            ship.gameObject.SetActive(false);
            yield return null;
            Assert.AreEqual(0, VisiblePointers().arrows.Count, "An inactive enemy shows no pointer.");
            ship.gameObject.SetActive(true);
            yield return null;
            Assert.AreEqual(1, VisiblePointers().arrows.Count, "A reactivated enemy shows its pointer again.");

            ships.Remove(ship);
            Object.Destroy(ship.gameObject);
            yield return null;
            Assert.AreEqual(0, VisiblePointers().arrows.Count, "A removed enemy shows no pointer.");
        }

        [UnityTest]
        public IEnumerator AnEnemyOffScreen_GetsOneEdgePointerOnItsSide_AndInViewConcealedOrDestroyedGetsNone()
        {
            ship = ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero);
            ship.transform.position = new Vector3(300f, 0f, 100f);
            ships.Add(ship);
            player = ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero);
            player.tag = "Player";
            player.transform.position = new Vector3(0f, 400f, 100f);
            ships.Add(player);
            yield return null;

            var holder = (RectTransform)canvas.transform.Find("Screen pointers");
            var shown = VisibleScreenPointers();
            Assert.AreEqual(1, shown.arrows.Count, "An enemy off the right edge shows one tab.");
            Assert.AreEqual(0, shown.icons.Count, "An enemy pointer has no icon.");
            Assert.AreEqual(EnemyColour, shown.arrows[0].color);
            Assert.Greater(shown.arrows[0].rectTransform.anchoredPosition.x, holder.rect.width * .5f,
                "The tab sits on the right half.");
            Assert.Less(Vector2.Angle(shown.arrows[0].rectTransform.localRotation * Vector3.up, Vector2.right), 1f,
                "The tab aims right.");

            ship.transform.position = new Vector3(-300f, 0f, 100f);
            yield return null;
            shown = VisibleScreenPointers();
            Assert.AreEqual(1, shown.arrows.Count, "An enemy off the left edge shows one tab.");
            Assert.Less(shown.arrows[0].rectTransform.anchoredPosition.x, holder.rect.width * .5f,
                "The tab sits on the left half.");
            Assert.Less(Vector2.Angle(shown.arrows[0].rectTransform.localRotation * Vector3.up, Vector2.left), 1f,
                "The tab aims left.");

            ship.transform.position = new Vector3(0f, 0f, -100f);
            yield return null;
            Assert.AreEqual(1, VisibleScreenPointers().arrows.Count, "An enemy behind the camera is off-screen.");

            ship.transform.position = new Vector3(0f, 0f, 100f);
            yield return null;
            Assert.AreEqual(0, VisibleScreenPointers().arrows.Count, "An enemy in view shows no screen pointer.");

            ship.transform.position = new Vector3(300f, 0f, 100f);
            yield return null;
            Assert.AreEqual(1, VisibleScreenPointers().arrows.Count, "Back off-screen the edge pointer returns.");
            ship.Lock.Conceal();
            yield return null;
            Assert.AreEqual(0, VisibleScreenPointers().arrows.Count, "A concealed enemy shows no screen pointer.");

            ships.Remove(ship);
            Object.Destroy(ship.gameObject);
            yield return null;
            Assert.AreEqual(0, VisibleScreenPointers().arrows.Count, "A removed enemy shows no screen pointer.");
        }

        [UnityTest]
        public IEnumerator AFindOffScreen_GetsAnEdgePointerWithItsIcon()
        {
            var icon = TestAssets.Load<Sprite>(IconPath);
            var target = Child("Station").transform;
            target.position = new Vector3(0f, 300f, 100f);
            var colour = Color.cyan;
            service.MarkFind(target, icon, colour, FindOffer.Repair);
            yield return null;

            var shown = VisibleScreenPointers();
            Assert.AreEqual(1, shown.arrows.Count, "A find above the view shows one screen pointer.");
            Assert.AreEqual(1, shown.icons.Count, "The screen pointer shows the find's icon.");
            Assert.AreSame(icon, shown.icons[0].sprite);
            Assert.AreEqual(colour, shown.icons[0].color, "The icon takes the find's colour.");
            Assert.Less(Vector2.Angle(shown.arrows[0].rectTransform.localRotation * Vector3.up, Vector2.up), 1f,
                "The tab aims up.");

            target.position = new Vector3(0f, 0f, 100f);
            yield return null;
            shown = VisibleScreenPointers();
            Assert.AreEqual(0, shown.arrows.Count, "A find in view shows no screen pointer.");
            Assert.AreEqual(0, shown.icons.Count);
        }

        [UnityTest]
        public IEnumerator AFindBeyondTheMapAndScreen_WithAClosingTime_WearsThatFillOnItsRing()
        {
            var icon = TestAssets.Load<Sprite>(IconPath);
            var target = Child("Station").transform;
            target.position = new Vector3(0f, 300f, 100f);
            var find = service.MarkFind(target, icon, Color.cyan, FindOffer.Repair);
            find.Fill = .5f;
            yield return null;

            var mapRing = minimap.Find("Find pointers/Find pointer/Find pointer ring").GetComponent<NavRing>();
            var screenRing = canvas.transform.Find("Screen pointers/Screen pointer/Screen pointer ring").GetComponent<NavRing>();
            Assert.IsTrue(mapRing.enabled, "A find beyond the map wears a ring on its rim pointer.");
            Assert.AreEqual(.5f, mapRing.Fill.Value, 1e-4f);
            Assert.IsTrue(screenRing.enabled, "The same find wears a ring on its screen pointer.");
            Assert.AreEqual(.5f, screenRing.Fill.Value, 1e-4f);
        }

        [UnityTest]
        public IEnumerator AFindOnScreen_ShowsNoPointerWithoutAClosingTime_AndIconPlusRingWithoutAnArrowWithOne()
        {
            var icon = TestAssets.Load<Sprite>(IconPath);
            var target = Child("Station").transform;
            target.position = new Vector3(0f, 0f, 100f);
            var find = service.MarkFind(target, icon, Color.cyan, FindOffer.Repair);
            yield return null;

            var shown = VisibleScreenPointers();
            Assert.AreEqual(0, shown.arrows.Count, "An on-screen find with no closing time shows no screen pointer.");
            Assert.AreEqual(0, shown.icons.Count);

            find.Fill = .5f;
            yield return null;
            shown = VisibleScreenPointers();
            Assert.AreEqual(0, shown.arrows.Count, "On screen the pointer has no arrow.");
            Assert.AreEqual(1, shown.icons.Count, "On screen the pointer keeps the find's icon.");
            var arrow = canvas.transform.Find("Screen pointers/Screen pointer arrow").GetComponent<NavTab>();
            var ring = canvas.transform.Find("Screen pointers/Screen pointer/Screen pointer ring").GetComponent<NavRing>();
            Assert.IsFalse(arrow.enabled);
            Assert.IsTrue(ring.enabled);
            Assert.AreEqual(.5f, ring.Fill.Value, 1e-4f);
            var world = root.transform.Find("World camera").GetComponent<Camera>();
            ObjectiveMarkers.PinToScreenEdge(world.WorldToScreenPoint(target.position), world.pixelRect, canvas,
                ObjectiveMarkers.MapBounds(minimap, canvas, new Vector3[4]), out var expected);
            Assert.That(Vector2.Distance(shown.icons[0].rectTransform.anchoredPosition, expected + Vector2.up * 80f),
                Is.LessThanOrEqualTo(.01f), "On screen the icon sits above the find.");
        }

        [UnityTest]
        public IEnumerator AFindWithNoClosingTime_KeepsItsRingDisabled()
        {
            var icon = TestAssets.Load<Sprite>(IconPath);
            var target = Child("Station").transform;
            target.position = new Vector3(0f, 300f, 100f);
            service.MarkFind(target, icon, Color.cyan, FindOffer.Repair);
            yield return null;

            var mapIcon = minimap.Find("Find pointers/Find pointer").GetComponent<Image>();
            var mapRing = mapIcon.transform.Find("Find pointer ring").GetComponent<NavRing>();
            var screenRing = canvas.transform.Find("Screen pointers/Screen pointer/Screen pointer ring").GetComponent<NavRing>();
            Assert.IsTrue(mapIcon.enabled, "The find still points from the rim.");
            Assert.IsFalse(mapRing.enabled);
            Assert.IsNull(mapRing.Fill);
            Assert.IsFalse(screenRing.enabled);
            Assert.IsNull(screenRing.Fill);
        }

        [UnityTest]
        public IEnumerator OpeningModPointer_WaitsForRevealAndPulsesInView()
        {
            holdOpeningObjective = true;
            service.SetSpineObjective(
                new MissionDefinition("survive", new Dictionary<string, string>()),
                new Dictionary<string, Func<ObjectiveState>> { ["survive"] = () => new LullState() },
                phaseProgress: () => new SectorPhaseProgress(-1, 3, 0f, false, HuntReading.Held));
            var target = Child("Lead mod station").transform;
            target.position = new Vector3(200f, 0f, 100f);
            var icon = TestAssets.Load<Sprite>(IconPath);
            service.MarkFind(target, icon, Color.yellow, FindOffer.Upgrade);
            yield return null;
            Assert.IsEmpty(VisiblePointers().icons);
            Assert.IsEmpty(VisibleScreenPointers().icons);

            holdOpeningObjective = false;
            yield return null;
            Assert.AreEqual(1, VisiblePointers().icons.Count);
            Assert.AreEqual(1, VisibleScreenPointers().icons.Count);

            target.position = new Vector3(0f, 0f, 100f);
            yield return null;
            var shown = VisibleScreenPointers();
            Assert.AreEqual(1, shown.icons.Count, "The revealed mod icon remains in view.");
            Assert.IsEmpty(shown.arrows, "In view the icon has no edge arrow.");
            Assert.AreSame(icon, shown.icons[0].sprite);
        }

        [UnityTest]
        public IEnumerator InALull_AWantedRepairFindPulses_AndAnUnwantedOneHoldsStill()
        {
            service.SetSpineObjective(
                new MissionDefinition("survive", new Dictionary<string, string>()),
                new Dictionary<string, Func<ObjectiveState>> { ["survive"] = () => new LullState() },
                phaseProgress: () => new SectorPhaseProgress(1, 3, 16f, false, caption: PhaseCaption.Lull));
            var icon = TestAssets.Load<Sprite>(IconPath);
            var wantedTarget = Child("Wanted station").transform;
            wantedTarget.position = new Vector3(200f, 0f, 0f);
            var idleTarget = Child("Idle station").transform;
            idleTarget.position = new Vector3(-200f, 0f, 0f);
            var colour = Color.cyan;
            service.MarkFind(wantedTarget, icon, colour, FindOffer.Repair).Wanted = true;
            service.MarkFind(idleTarget, icon, colour, FindOffer.Repair);

            var pulsed = false;
            for (var frame = 0; frame < 30 && !pulsed; frame++)
            {
                yield return null;
                foreach (var shown in VisiblePointers().icons)
                {
                    var scale = shown.rectTransform.localScale.x;
                    if (shown.rectTransform.anchoredPosition.x > 0f)
                    {
                        pulsed |= !Mathf.Approximately(scale, 1f);
                        Assert.AreEqual(1f, scale * shown.transform.Find("Find pointer ring").localScale.x, 1e-4f,
                            "The ring holds its size while the icon beats.");
                    }
                    else
                    {
                        Assert.AreEqual(1f, scale, "An unwanted find holds still.");
                        Assert.AreEqual(colour, shown.color, "An unwanted find keeps its colour.");
                    }
                }
            }
            Assert.IsTrue(pulsed, "The wanted repair find pulses.");
        }

        private sealed class LullState : ObjectiveState
        {
            public override ObjectiveType StateType => ObjectiveType.Survive;
            public override bool IsComplete => false;
            public override void Tick(float deltaTime) { }
        }

        private (List<NavTab> arrows, List<Image> icons) VisiblePointers() =>
            VisibleUnder(minimap.Find("Find pointers"));

        private (List<NavTab> arrows, List<Image> icons) VisibleScreenPointers() =>
            VisibleUnder(canvas.transform.Find("Screen pointers"));

        private static (List<NavTab> arrows, List<Image> icons) VisibleUnder(Transform holder)
        {
            var arrows = new List<NavTab>();
            var icons = new List<Image>();
            for (var i = 0; i < holder.childCount; i++)
            {
                var child = holder.GetChild(i);
                var arrow = child.GetComponent<NavTab>();
                if (arrow && arrow.enabled)
                    arrows.Add(arrow);
                var icon = child.GetComponent<Image>();
                if (icon && icon.enabled)
                    icons.Add(icon);
            }

            return (arrows, icons);
        }
    }
}
