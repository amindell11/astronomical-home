#if UNITY_EDITOR
using System.Collections;
using System.Linq;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using UI.Hangar;
using UI.Hangar.Displays;
using UI.Hangar.Hardware;
using UI.Hangar.Hologram;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Hangar
{
    [Category("UI")]
    public sealed class HangarPreviewFlightPlayModeTests
    {
        private static readonly string[] ShipPaths =
        {
            "Assets/Prefabs/Ships/Valis.prefab", "Assets/Prefabs/Ships/Nightshade.prefab",
            "Assets/Prefabs/Ships/Crimson.prefab",
        };

        private HangarPreviewStage stage;
        private HangarHologramProjector projector;
        private GameObject screenRoot;
        private ItemSubset offer;

        [TearDown]
        public void TearDown()
        {
            if (stage) Object.DestroyImmediate(stage.gameObject);
            if (screenRoot) Object.Destroy(screenRoot);
            if (offer) Object.Destroy(offer);
        }

        [Test]
        public void Next_EntersFromTheRight_AndPreviousFromTheLeft_WhileTheLastShipLeavesTheOtherWay()
        {
            var ships = ShipPaths.Take(2).Select(AssetDatabase.LoadAssetAtPath<Ship>).ToArray();
            stage = HangarPreviewStage.Create(null, new Vector2Int(256, 256), new Rect(0f, 0f, 1f, 1f), ships);
            // Hosted runs have no GPU to render with.
            stage.GetComponentInChildren<Camera>().enabled = false;
            stage.Show(ships[0], backwards: false);
            Step(1.8f);

            var shown = 0;
            foreach (var backwards in new[] { false, false, true, true })
            {
                var side = backwards ? -1f : 1f;
                var outgoing = Active().Single();
                var start = outgoing.transform.localPosition.x;
                shown = 1 - shown;
                stage.Show(ships[shown], backwards);

                Step(.15f);
                var incoming = Active().Single(flight => flight != outgoing);
                Assert.That(incoming.name, Is.EqualTo(ships[shown].name + "_Preview"));
                Assert.That(incoming.transform.localPosition.x * side, Is.GreaterThan(0f),
                    backwards ? "Previous enters from the left" : "Next enters from the right");
                Step(.3f);
                Assert.That((outgoing.transform.localPosition.x - start) * side, Is.LessThan(0f), "the last ship leaves the other way");
                Step(1f);
                Assert.That(Active(), Is.EqualTo(new[] { incoming }), "the departed ship is out of view");
            }
        }

        [UnityTest, Category("RequiresGraphics")]
        public IEnumerator TenHertzBursts_KeepAShipInFrame_AndSelectOnThePressFrame()
        {
            var ships = ShipPaths.Select(AssetDatabase.LoadAssetAtPath<Ship>).ToArray();
            var screen = OpenScreen(ships);
            var loadout = screen.loadout;
            var camera = stage.GetComponentInChildren<Camera>();
            var pool = stage.GetComponentsInChildren<HangarPreviewFlight>(true);
            yield return new WaitForSeconds(1.4f);

            var index = 0;
            var pressed = 0;
            foreach (var step in Enumerable.Repeat(1, 15).Concat(Enumerable.Repeat(-1, 15)))
            {
                screen.view.Selection.StepShip(step);
                index = (index + step + ships.Length) % ships.Length;
                Assert.That(loadout.Ship, Is.SameAs(ships[index]), "the selection follows the press on its frame");
                Assert.That(screen.view.GetComponentInChildren<HangarMainDisplayView>().Title,
                    Is.EqualTo(ships[index].name.ToUpperInvariant()));
                for (var end = Time.time + .1f; Time.time < end;)
                {
                    yield return null;
                    AssertAShipInFrame(camera);
                }
                if (pressed++ == 0)
                    Assert.That(Active().Single(flight => flight.name == ships[index].name + "_Preview").transform.localPosition.x,
                        Is.GreaterThan(0f), "the console flies Next in from the right");
            }
            for (var end = Time.time + 1.5f; Time.time < end;)
            {
                yield return null;
                AssertAShipInFrame(camera);
            }

            Assert.That(stage.GetComponentsInChildren<HangarPreviewFlight>(true), Is.EquivalentTo(pool),
                "the burst reuses the pooled clones");
            Assert.That(Active().Single().name, Is.EqualTo(ships[index].name + "_Preview"));
        }

        // The stage camera's viewport is the projector surface; the framing square is where the ship settles.
        private void AssertAShipInFrame(Camera camera)
        {
            var frame = projector.Frame;
            Assert.That(Active().Any(f => frame.Overlaps(ViewportBounds(camera, f))),
                "some ship overlaps the preview on frame {0}", Time.frameCount);
        }

        private static Rect ViewportBounds(Camera camera, Component flight)
        {
            var bounds = Rect.MinMaxRect(float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
            foreach (var r in flight.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents,
                        new Vector3((i & 1) * 2 - 1, ((i >> 1) & 1) * 2 - 1, ((i >> 2) & 1) * 2 - 1));
                    var p = camera.WorldToViewportPoint(corner);
                    bounds.xMin = Mathf.Min(bounds.xMin, p.x);
                    bounds.yMin = Mathf.Min(bounds.yMin, p.y);
                    bounds.xMax = Mathf.Max(bounds.xMax, p.x);
                    bounds.yMax = Mathf.Max(bounds.yMax, p.y);
                }
            }
            return bounds;
        }

        private (HangarConsole view, ShipLoadout loadout) OpenScreen(params Ship[] ships)
        {
            var console = Object.Instantiate(AssetDatabase.LoadAssetAtPath<HangarConsole>("Assets/Prefabs/UI/HangarConsole.prefab"));
            screenRoot = console.gameObject;
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.starter = ships[0];
            offer.ships = ships;
            var loadout = new ShipLoadout(ships[0], null, null);
            console.Show(offer, loadout, _ => true, tutorial: false, greet: null, null);
            projector = console.Projector;
            stage = projector.Stage;
            return (console, loadout);
        }

        private HangarPreviewFlight[] Active() => stage.GetComponentsInChildren<HangarPreviewFlight>();

        private void Step(float seconds)
        {
            for (var elapsed = 0f; elapsed < seconds; elapsed += .02f) stage.Step(.02f);
        }
    }
}
#endif
