using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using NUnit.Framework;
using Objectives;
using Objectives.Presentation;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UI.Objectives;
using UI.PlayerState;
using UI.Prompts;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.PlayerState
{
    [Category("UI")]
    public class ObjectivePresentationPlayModeTests
    {
        private GameObject root;
        private ObjectiveService service;
        private Canvas canvas;

        [SetUp]
        public void SetUp()
        {
            root = new GameObject("Objective presentation");
            service = root.AddComponent<ObjectiveService>();
            canvas = Child("HUD").AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(root);

        private GameObject Child(string name)
        {
            var child = new GameObject(name, typeof(RectTransform));
            child.transform.SetParent(root.transform, false);
            return child;
        }

        private SpineObjectiveHandle Open(Transform target) => service.SetSpineObjective(
            new MissionDefinition("extract", new Dictionary<string, string>()),
            new Dictionary<string, Func<ObjectiveState>> { ["extract"] = () => new ExtractionState() }, target);

        [UnityTest]
        public IEnumerator Opening_FadesToStatus_AndReplaysForANewSectorOnly()
        {
            var readout = CreateReadout();
            readout.Initialize(service);
            var label = readout.GetComponentInChildren<Text>();
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            var target = Child("Destination").transform;
            var handle = Open(target);
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.AreEqual("EXTRACTION OPEN", announcement.text);
            Assert.IsTrue(announcement.enabled);
            Assert.AreEqual(new Vector2(.5f, .5f), announcement.rectTransform.anchorMin);
            Assert.AreEqual(1f, announcement.color.a, .01f);
            AssertShowsJump(readout, label);
            yield return new WaitForSecondsRealtime(2.2f);
            AssertShowsJump(readout, label, "Contextual interaction survives the announcement");
            Assert.IsFalse(announcement.enabled);
            handle.Target = Child("Replacement destination").transform;
            yield return null;
            AssertShowsJump(readout, label, "Retargeting cannot replay the opening");
            Open(target);
            yield return null;
            Assert.IsTrue(announcement.enabled, "A new sector opens without a blank frame between trackers");
            service.ClearAll();
            yield return null;
            Assert.IsEmpty(label.text);
            Assert.IsFalse(announcement.enabled);
        }

        private ObjectiveStatusReadout CreateReadout(Func<bool> isCloseUp = null, Func<bool> hold = null) => ObjectiveStatusReadout.Create(
            canvas.transform,
            TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Rajdhani-Medium.ttf"),
            TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Michroma.ttf"),
            TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf"),
            TestAssets.Load<Font>("Assets/Visuals/Ui/Fonts/Orbitron-Medium.ttf"),
            TestAssets.Load<Material>("Assets/Visuals/Ui/Projection/CanopyText.mat"),
            isCloseUp: isCloseUp, holdOpeningObjective: hold);

        private static void AssertShowsJump(ObjectiveStatusReadout readout, Text replaced, string message = null)
        {
            var prompt = readout.GetComponentInChildren<KeyPrompt>();
            Assert.IsTrue(prompt, message);
            Assert.AreEqual("F", prompt.Key, message);
            Assert.AreEqual("JUMP", prompt.Action, message);
            Assert.IsFalse(replaced.enabled, message);
        }

        [UnityTest]
        public IEnumerator PhaseDisplay_UsesTheSchedule_AndRebindsAfterExtraction()
        {
            var phase = new SectorPhaseProgress(1, 4, 8f, false, caption: PhaseCaption.NextWave);
            var readout = CreateReadout();
            readout.Initialize(service);
            var target = Child("Destination").transform;
            OpenPhases(target, () => phase);
            yield return null;
            var clock = readout.transform.Find("Phase display/Phase clock").GetComponent<Text>();
            var caption = readout.transform.Find("Phase display/Phase caption").GetComponent<Text>();
            var label = readout.transform.Find("Phase display/Label").GetComponent<Text>();
            foreach (var text in readout.GetComponentsInChildren<Text>())
                Assert.That(text.material, Is.SameAs(TestAssets.Load<Material>("Assets/Visuals/Ui/Projection/CanopyText.mat")));
            Assert.AreEqual("0:08", clock.text, "The big clock counts down the next wave, not the sector.");
            Assert.AreEqual("Orbitron-Medium", clock.font.name);
            Assert.AreEqual("NEXT WAVE", caption.text);
            var diamond = readout.transform.Find("Phase display/Elite diamond").GetComponent<Image>();
            Assert.IsFalse(diamond.enabled, "No elite, no diamond.");
            Assert.Greater(readout.transform.Find("Phase display/Sector phase 2").GetComponent<RectTransform>().sizeDelta.x,
                readout.transform.Find("Phase display/Sector phase 1").GetComponent<RectTransform>().sizeDelta.x);
            Assert.AreEqual(.32f, readout.transform.Find("Phase display/Sector phase 4").GetComponent<Image>().color.a);
            phase = new SectorPhaseProgress(3, 4, 14f, false, caption: PhaseCaption.Lull);
            yield return null;
            Assert.AreEqual("0:14", clock.text);
            Assert.AreEqual("LULL", caption.text);
            phase = new SectorPhaseProgress(3, 4, 0f, true);
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            Assert.IsTrue(announcement.enabled);
            Assert.AreEqual("Michroma", announcement.font.name);
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.IsFalse(clock.enabled);
            Assert.AreEqual("EXTRACTION OPEN", label.text);
            Assert.AreEqual("Rajdhani-Medium", label.font.name);
            AssertShowsJump(readout, caption);
            Assert.IsFalse(announcement.enabled);
            service.ClearAll();
            yield return null;
            Assert.IsEmpty(label.text);
            Assert.IsFalse(caption.enabled);
            phase = new SectorPhaseProgress(0, 1, 60f, false, caption: PhaseCaption.Extraction);
            OpenPhases(target, () => phase);
            yield return null;
            yield return null;
            Assert.IsFalse(clock.enabled, "Extraction has no countdown.");
            Assert.AreEqual("EXTRACTION", caption.text);
            phase = new SectorPhaseProgress(0, 1, 12f, false, caption: PhaseCaption.EliteIn, elite: true);
            yield return null;
            Assert.IsTrue(clock.enabled);
            Assert.AreEqual("0:12", clock.text);
            Assert.AreEqual("ELITE IN", caption.text);
            Assert.IsNull(readout.transform.Find("Phase display/Sector phase 2"));
            Assert.IsTrue(diamond.enabled);
            Assert.AreEqual(1f, diamond.color.a);
            phase = new SectorPhaseProgress(0, 1, 0f, false, caption: PhaseCaption.ClearHostiles, elite: true);
            yield return null;
            Assert.IsFalse(clock.enabled, "Clearing hostiles has no countdown.");
            Assert.AreEqual("CLEAR HOSTILES", caption.text);
            Assert.IsTrue(diamond.enabled);
            Assert.AreEqual(.32f, diamond.color.a, 1e-4f);
            phase = new SectorPhaseProgress(-1, 1, 44.2f, false, HuntReading.Searching);
            yield return null;
            Assert.AreEqual("0:45", clock.text);
            Assert.AreEqual("SEARCHING", caption.text, "The hunt's search clock reads as the search.");
            phase = new SectorPhaseProgress(-1, 1, 44.2f, false, HuntReading.Held);
            yield return null;
            Assert.IsFalse(clock.enabled, "A hunt waiting for the pick shows no search clock.");
            Assert.AreEqual("FLY TO THE MOD STATION", caption.text, "A hunt waiting for the pick names the mod station.");
            phase = new SectorPhaseProgress(-1, 1, 44.2f, false, HuntReading.Searching);
            yield return null;
            Assert.IsTrue(clock.enabled);
            Assert.AreEqual("SEARCHING", caption.text);
            phase = new SectorPhaseProgress(-1, 1, 2.1f, false, HuntReading.Spotted, .4f);
            yield return null;
            Assert.AreEqual("0:03", clock.text);
            Assert.AreEqual("SPOTTED", caption.text, "A filling meter reads as spotted.");
            phase = new SectorPhaseProgress(-1, 1, 4.2f, false, HuntReading.Coming);
            yield return null;
            Assert.AreEqual("0:05", clock.text);
            Assert.AreEqual("INCOMING", caption.text, "The gap after the alarm reads as incoming.");
        }

        private SpineObjectiveHandle OpenPhases(Transform target, Func<SectorPhaseProgress> progress,
            Func<InteractionPrompt?> prompt = null) =>
            service.SetSpineObjective(
                new MissionDefinition("survive", new Dictionary<string, string> { ["survive"] = "extract" }),
                new Dictionary<string, Func<ObjectiveState>>
                {
                    ["survive"] = () => new SurvivalState(() => progress().ExtractionOpen, prompt),
                    ["extract"] = () => new ExtractionState()
                }, target, progress);

        [UnityTest]
        public IEnumerator HuntBanners_HoldSpottedOverItsBar_ClearWhenTheMeterEmpties_AndHoldComingThroughTheGap()
        {
            var phase = new SectorPhaseProgress(-1, 2, 40f, false, HuntReading.Searching);
            var readout = CreateReadout();
            readout.Initialize(service);
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            var bar = readout.transform.Find("Extraction announcement/Spotted bar").GetComponent<Image>();
            OpenPhases(null, () => phase);
            yield return null;
            Assert.IsFalse(announcement.enabled, "Searching announces nothing.");
            Assert.IsFalse(bar.enabled);

            phase = new SectorPhaseProgress(-1, 2, 40f, false, HuntReading.Spotted, .25f);
            yield return null;
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.IsTrue(announcement.enabled, "SPOTTED holds for as long as the meter is up.");
            Assert.AreEqual("SPOTTED", announcement.text);
            Assert.AreEqual(1f, announcement.color.a, .01f);
            Assert.Greater(announcement.color.r, announcement.color.g, "SPOTTED reads red.");
            Assert.IsTrue(bar.enabled, "The spotted banner shows its meter.");
            Assert.Greater(bar.color.r, bar.color.g);
            var quarter = bar.rectTransform.sizeDelta.x;
            Assert.Greater(quarter, 0f);

            phase = new SectorPhaseProgress(-1, 2, 40f, false, HuntReading.Spotted, 1f);
            yield return null;
            Assert.AreEqual(quarter * 4f, bar.rectTransform.sizeDelta.x, .05f, "The bar width is the fill.");

            phase = new SectorPhaseProgress(-1, 2, 30f, false, HuntReading.Searching);
            yield return null;
            Assert.IsFalse(announcement.enabled, "An empty meter clears the banner at once.");
            Assert.IsFalse(bar.enabled);

            phase = new SectorPhaseProgress(-1, 2, 4f, false, HuntReading.Coming);
            yield return null;
            yield return new WaitForSecondsRealtime(2.5f);
            Assert.IsTrue(announcement.enabled, "ENEMIES INCOMING holds through the gap.");
            Assert.AreEqual("ENEMIES INCOMING", announcement.text);
            Assert.AreEqual(Color.white, new Color(announcement.color.r, announcement.color.g, announcement.color.b));
            Assert.IsFalse(bar.enabled);

            phase = new SectorPhaseProgress(0, 2, 30f, false);
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(announcement.enabled);
            Assert.AreEqual("ENEMIES INCOMING", announcement.text);
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.IsFalse(announcement.enabled, "The alarm banner fades like the other announcements.");

            phase = new SectorPhaseProgress(-1, 2, 40f, false, HuntReading.Searching);
            yield return null;
            service.ClearAll();
            OpenPhases(null, () => new SectorPhaseProgress(0, 2, 30f, false));
            yield return null;
            Assert.IsFalse(announcement.enabled, "A new tracker never reads as the alarm.");
        }

        [UnityTest]
        public IEnumerator ComingBanner_StaysCentered_AndLiftsWhileCloseUpHolds()
        {
            var idle = CreateReadout();
            var closeUp = false;
            var readout = CreateReadout(() => closeUp);
            idle.Initialize(service);
            readout.Initialize(service);
            var idleBanner = idle.transform.Find("Extraction announcement").GetComponent<Text>();
            var banner = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            var bar = readout.transform.Find("Extraction announcement/Spotted bar").GetComponent<Image>();
            OpenPhases(null, () => new SectorPhaseProgress(-1, 1, 4.2f, false, HuntReading.Coming));
            yield return null;
            yield return WaitUnscaled(.3f);
            Assert.AreEqual("ENEMIES INCOMING", banner.text);
            Assert.AreEqual(new Vector2(.5f, .5f), idleBanner.rectTransform.anchorMin);
            Assert.AreEqual(new Vector2(.5f, .5f), banner.rectTransform.anchorMin);
            Assert.AreEqual(banner.rectTransform.anchorMin, banner.rectTransform.anchorMax);
            Assert.AreSame(banner.transform, bar.transform.parent);

            closeUp = true;
            yield return null;
            yield return WaitUnscaled(.35f);
            Assert.AreEqual("ENEMIES INCOMING", banner.text);
            Assert.AreEqual(new Vector2(.5f, .5f), idleBanner.rectTransform.anchorMin);
            var lifted = banner.rectTransform.anchorMin;
            Assert.AreEqual(.5f, lifted.x);
            Assert.AreEqual(lifted, banner.rectTransform.anchorMax);
            Assert.Greater(lifted.y, .7f);
            Assert.Less(lifted.y + banner.rectTransform.sizeDelta.y * .5f / 600f, .8f,
                "The banner stays under the phase display.");
            Assert.AreSame(banner.transform, bar.transform.parent);

            closeUp = false;
            yield return null;
            yield return WaitUnscaled(.35f);
            Assert.AreEqual(new Vector2(.5f, .5f), banner.rectTransform.anchorMin);
            Assert.AreEqual(banner.rectTransform.anchorMin, banner.rectTransform.anchorMax);
            Assert.AreEqual(new Vector2(.5f, .5f), idleBanner.rectTransform.anchorMin);
        }

        private static IEnumerator WaitUnscaled(float seconds)
        {
            var until = Time.unscaledTime + seconds;
            while (Time.unscaledTime < until)
                yield return null;
            yield return null;
        }

        [UnityTest]
        public IEnumerator HuntSpotted_DimsWhileClockStopped_AndRestoresOnResume()
        {
            var phase = new SectorPhaseProgress(-1, 2, 40f, false, HuntReading.Spotted, .4f);
            var readout = CreateReadout();
            readout.Initialize(service);
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            var bar = readout.transform.Find("Extraction announcement/Spotted bar").GetComponent<Image>();
            OpenPhases(null, () => phase);
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(announcement.enabled);
            Assert.IsTrue(bar.enabled);
            Assert.AreEqual(1f, announcement.color.a, .01f);
            Assert.AreEqual(1f, bar.color.a, .01f);
            var width = bar.rectTransform.sizeDelta.x;
            var scale = Time.timeScale;
            try
            {
                Time.timeScale = 0f;
                yield return new WaitForSecondsRealtime(.6f);
                Assert.IsTrue(announcement.enabled);
                Assert.IsTrue(bar.enabled);
                Assert.AreEqual(.25f, announcement.color.a, .02f);
                Assert.AreEqual(.25f, bar.color.a, .02f);
                Assert.AreEqual(width, bar.rectTransform.sizeDelta.x);
                Time.timeScale = scale;
                yield return new WaitForSecondsRealtime(.35f);
                Assert.IsTrue(announcement.enabled);
                Assert.IsTrue(bar.enabled);
                Assert.AreEqual(1f, announcement.color.a, .01f);
                Assert.AreEqual(1f, bar.color.a, .01f);
                Assert.AreEqual(width, bar.rectTransform.sizeDelta.x);
            }
            finally
            {
                Time.timeScale = scale;
            }
        }

        [UnityTest]
        public IEnumerator Readout_AnnouncesABeacon_WhenASurviveTargetAppears_AndReplaysForTheNext()
        {
            var readout = CreateReadout();
            readout.Initialize(service);
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            var handle = OpenPhases(null, () => new SectorPhaseProgress(0, 2, 20f, false));
            yield return null;
            Assert.IsFalse(announcement.enabled, "Surviving with no beacon announces nothing.");
            var beacon = Child("Beacon").transform;
            handle.Target = beacon;
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(announcement.enabled);
            Assert.AreEqual("MOD BEACON", announcement.text);
            yield return new WaitForSecondsRealtime(2.2f);
            Assert.IsFalse(announcement.enabled);
            handle.Target = null;
            yield return null;
            handle.Target = beacon;
            yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            Assert.IsTrue(announcement.enabled, "The next beacon announces again.");
        }

        private (ObjectiveMarkers markers, Image icon, Camera camera, Sprite exit, Sprite lull) CreateMarkers(
            Material relayRingMaterial = null)
        {
            var camera = Child("World camera").AddComponent<Camera>();
            camera.transform.position = new Vector3(0, 0, -50);
            camera.orthographic = true;
            camera.orthographicSize = 18;
            camera.aspect = 1f;
            canvas.renderMode = RenderMode.ScreenSpaceCamera;
            canvas.worldCamera = camera;
            canvas.planeDistance = 1;
            var minimap = (RectTransform)Child("Minimap").transform;
            minimap.SetParent(canvas.transform, false);
            minimap.anchorMin = minimap.anchorMax = Vector2.one;
            minimap.anchoredPosition = new Vector2(-120, -120);
            minimap.sizeDelta = new Vector2(200, 200);
            var icon = Child("Legacy objective").AddComponent<Image>();
            var markers = Child("Markers").AddComponent<ObjectiveMarkers>();
            var exit = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), Vector2.one * .5f);
            var lull = Sprite.Create(new Texture2D(4, 4), new Rect(0, 0, 4, 4), Vector2.one * .5f);
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            typeof(ObjectiveMarkers).GetField("icon", flags).SetValue(markers, icon);
            typeof(ObjectiveMarkers).GetField("exitIcon", flags).SetValue(markers, exit);
            typeof(ObjectiveMarkers).GetField("lullIcon", flags).SetValue(markers, lull);
            markers.Initialize(service, camera, camera, minimap, canvas, relayRingMaterial: relayRingMaterial);
            return (markers, icon, camera, exit, lull);
        }

        [UnityTest]
        public IEnumerator RelayObjective_ReplacesTheClockAndPointsOnlyAtTheActiveSite()
        {
            var ringMaterial = new Material(Shader.Find("Sprites/Default"));
            try
            {
                var (markers, _, camera, exit, lull) = CreateMarkers(ringMaterial);
                var readout = CreateReadout();
                readout.Initialize(service);
                var label = readout.transform.Find("Phase display/Label").GetComponent<Text>();
                var caption = readout.transform.Find("Phase display/Phase caption").GetComponent<Text>();
                var clock = readout.transform.Find("Phase display/Phase clock").GetComponent<Text>();
                var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
                var screen = canvas.transform.Find("Extraction direction").GetComponent<Image>();
                var arrow = screen.GetComponentInChildren<NavTab>();
                var first = new Vector3(2f, 1f, 0f);
                var second = new Vector3(400f, 300f, 0f);
                var relay = new RelayObjectiveProgress(RelayObjectiveStage.Held);
                OpenPhases(null, () => new SectorPhaseProgress(-1, 3, 2f, false,
                    relay.Stage == RelayObjectiveStage.Held ? HuntReading.Held : HuntReading.Coming, relay: relay));
                yield return null;
                Assert.AreEqual("FLY TO THE MOD STATION", caption.text);
                Assert.IsFalse(screen.enabled);
                Assert.IsFalse(markers.GetComponentInChildren<LineRenderer>());

                relay = new RelayObjectiveProgress(RelayObjectiveStage.Repair, 0, first, 25f);
                camera.orthographicSize = 8f;
                yield return null;
                Assert.AreEqual("RESTORE POWER TO THE JUMP GATE · 0/2", label.text);
                Assert.IsTrue(screen.enabled);
                Assert.AreSame(lull, screen.sprite);
                Assert.IsFalse(arrow.enabled, "The center stays marked when the repair boundary is outside the view.");
                Assert.IsFalse(clock.enabled || announcement.enabled);
                Assert.AreEqual("ENTER RELAY RANGE", caption.text);
                var ring = markers.GetComponentInChildren<LineRenderer>();
                Assert.IsTrue(ring && ring.enabled);
                Assert.AreEqual(25f, Vector3.Distance(first, ring.GetPosition(0)), .001f);

                relay = new RelayObjectiveProgress(RelayObjectiveStage.Repair, 0, first, 25f, .385f, true);
                yield return null;
                Assert.IsTrue(caption.enabled);
                Assert.AreEqual("ELLIS REPAIRING RELAY · 38%", caption.text);

                relay = new RelayObjectiveProgress(RelayObjectiveStage.Repair, 0, first, 25f, .385f);
                yield return null;
                Assert.AreEqual("REPAIR PAUSED · RETURN TO RELAY", caption.text);

                relay = new RelayObjectiveProgress(RelayObjectiveStage.Repair, 1, second, 25f);
                yield return null;
                Assert.AreEqual("RESTORE POWER TO THE JUMP GATE · 1/2", label.text);
                Assert.AreEqual("ENTER RELAY RANGE", caption.text);
                Assert.IsTrue(arrow.enabled);
                Assert.AreEqual(25f, Vector3.Distance(second, ring.GetPosition(0)), .001f);

                relay = new RelayObjectiveProgress(RelayObjectiveStage.Elite, 2, second);
                yield return null;
                Assert.AreEqual("DEFEAT THE SHOAL ELITE", label.text);
                Assert.IsTrue(screen.enabled && arrow.enabled);
                Assert.AreSame(exit, screen.sprite);
                Assert.IsFalse(clock.enabled || announcement.enabled || ring.enabled);

                Open(Child("Jump gate").transform);
                yield return null;
                AssertShowsJump(readout, label);
            }
            finally
            {
                Object.Destroy(ringMaterial);
            }
        }

        [UnityTest]
        public IEnumerator GuardedSites_ShowBothPylonsThenTrackTheEliteAndExtraction()
        {
            var (markers, legacy, camera, exit, _) = CreateMarkers();
            camera.orthographicSize = 8f;
            var readout = CreateReadout();
            readout.Initialize(service);
            var label = readout.transform.Find("Phase display/Label").GetComponent<Text>();
            var caption = readout.transform.Find("Phase display/Phase caption").GetComponent<Text>();
            var clock = readout.transform.Find("Phase display/Phase clock").GetComponent<Text>();
            var announcement = readout.transform.Find("Extraction announcement").GetComponent<Text>();
            var screen = canvas.transform.Find("Extraction direction").GetComponent<Image>();
            var arrow = screen.GetComponentInChildren<NavTab>();
            var gate = Child("Jump gate").transform;
            gate.position = new Vector3(-400f, 300f, 0f);
            var secondaryScreen = canvas.transform.Find("Second pylon direction").GetComponent<Image>();
            var secondaryMap = canvas.transform.Find("Second pylon minimap").GetComponent<Image>();
            var secondaryArrow = secondaryScreen.GetComponentInChildren<NavTab>();
            var map = canvas.transform.Find("Extraction minimap").GetComponent<Image>();
            var site = new GuardedSiteObjectiveProgress(GuardedSiteObjectiveStage.Approach,
                new Vector3(2f, 1f, 0f), new Vector3(400f, 300f, 0f));
            var cleared = 0;
            OpenPhases(null, () => new SectorPhaseProgress(cleared, 2, 0f, false, guardedSite: site));
            yield return null;
            Assert.AreEqual("BREAK THE BASTION DEFENSES · 0/2", label.text);
            Assert.AreEqual("DESTROY THE SHIELD PYLONS", caption.text);
            Assert.IsTrue(label.enabled && caption.enabled && screen.enabled && map.enabled);
            Assert.IsTrue(secondaryScreen.enabled && secondaryMap.enabled && secondaryArrow.enabled);
            Assert.AreSame(exit, secondaryScreen.sprite);
            Assert.AreEqual(screen.color, secondaryScreen.color);
            Assert.AreNotEqual(map.rectTransform.anchoredPosition, secondaryMap.rectTransform.anchoredPosition);
            Assert.IsFalse(clock.enabled || announcement.enabled || legacy.enabled || arrow.enabled);

            cleared = 1;
            site = new GuardedSiteObjectiveProgress(GuardedSiteObjectiveStage.Approach, site.SecondaryTarget.Value);
            yield return null;
            Assert.AreEqual("BREAK THE BASTION DEFENSES · 1/2", label.text);
            Assert.IsTrue(caption.enabled && screen.enabled && arrow.enabled);
            Assert.IsFalse(secondaryScreen.enabled || secondaryMap.enabled || secondaryArrow.enabled);
            var pylonPointer = screen.rectTransform.anchoredPosition;

            cleared = 2;
            site = new GuardedSiteObjectiveProgress(GuardedSiteObjectiveStage.Elite, new Vector3(-300f, 200f, 0f));
            yield return null;
            Assert.AreEqual("DEFEAT THE BASTION ELITE", label.text);
            Assert.IsTrue(screen.enabled && arrow.enabled);
            Assert.AreSame(exit, screen.sprite);
            Assert.Less(screen.rectTransform.anchoredPosition.x, pylonPointer.x);
            Assert.IsFalse(caption.enabled || secondaryScreen.enabled || secondaryMap.enabled);
            Assert.IsFalse(clock.enabled || announcement.enabled || markers.GetComponentInChildren<LineRenderer>());

            Open(gate);
            yield return null;
            AssertShowsJump(readout, label);
        }

        [UnityTest]
        public IEnumerator Markers_StaySmallAcrossZoom_AndHideWhenTheTargetIsDestroyed()
        {
            var (_, icon, camera, _, _) = CreateMarkers();
            var target = Child("Destination").transform;
            target.position = new Vector3(8, 6, 0);
            Open(target);
            yield return null;
            var screen = canvas.transform.Find("Extraction direction").GetComponent<Image>();
            var map = canvas.transform.Find("Extraction minimap").GetComponent<Image>();
            Assert.IsTrue(screen.enabled && map.enabled);
            Assert.IsFalse(icon.enabled);
            var size = screen.rectTransform.rect.size;
            camera.orthographicSize = 60;
            yield return null;
            Assert.AreEqual(size, screen.rectTransform.rect.size);
            Assert.AreEqual(Vector3.one, screen.rectTransform.localScale);
            Assert.Less(map.rectTransform.rect.width, screen.rectTransform.rect.width);
            Assert.AreEqual(Quaternion.identity, map.rectTransform.localRotation);
            Assert.AreEqual(Quaternion.identity, screen.rectTransform.localRotation);
            var mapPosition = map.rectTransform.anchoredPosition;
            camera.transform.position += new Vector3(10, 7, 0);
            target.position += new Vector3(10, 7, 0);
            yield return null;
            Assert.That(Vector2.Distance(mapPosition, map.rectTransform.anchoredPosition), Is.LessThan(.1f),
                "Moving the camera and destination together cannot shift the icon inside the minimap");
            Object.Destroy(target.gameObject);
            yield return null;
            yield return null;
            Assert.IsFalse(screen.enabled || map.enabled || icon.enabled);
        }

        [UnityTest]
        public IEnumerator Markers_InSurvive_ShowTheLullBeacon()
        {
            var (markers, icon, _, _, lull) = CreateMarkers();
            var flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var lullColour = (Color)typeof(ObjectiveMarkers).GetField("lullColour", flags).GetValue(markers);
            var exitColour = (Color)typeof(ObjectiveMarkers).GetField("exitColour", flags).GetValue(markers);
            var target = Child("Beacon").transform;
            target.position = new Vector3(8, 6, 0);
            OpenPhases(target, () => new SectorPhaseProgress(0, 2, 5f, false));
            yield return null;
            var screen = canvas.transform.Find("Extraction direction").GetComponent<Image>();
            var map = canvas.transform.Find("Extraction minimap").GetComponent<Image>();
            Assert.IsTrue(screen.enabled && map.enabled, "A survive-state target shows the lull beacon.");
            Assert.AreSame(lull, screen.sprite);
            Assert.AreSame(lull, map.sprite);
            Assert.AreEqual(lullColour, screen.color);
            Assert.AreEqual(lullColour, map.color);
            Assert.AreNotEqual(lullColour, exitColour);
            Assert.IsFalse(icon.enabled);
        }

        [UnityTest]
        public IEnumerator BeaconBerths_RingTracksTheGraceLeft_AndBlinkWhileExpiring()
        {
            CreateMarkers();
            var target = Child("Beacon").transform;
            target.position = new Vector3(8, 6, 0);
            var phase = new SectorPhaseProgress(0, 2, 5f, false, beaconFill: .4f);
            OpenPhases(target, () => phase);
            yield return null;
            var screen = canvas.transform.Find("Extraction direction").GetComponent<Image>();
            var map = canvas.transform.Find("Extraction minimap").GetComponent<Image>();
            var screenRing = screen.GetComponentInChildren<NavRing>(true);
            var mapRing = map.GetComponentInChildren<NavRing>(true);
            var until = Time.realtimeSinceStartup + .6f;
            while (Time.realtimeSinceStartup < until)
            {
                Assert.AreEqual(.4f, screenRing.Fill);
                Assert.AreEqual(.4f, mapRing.Fill);
                Assert.AreEqual(1f, screen.canvasRenderer.GetAlpha());
                Assert.AreEqual(1f, map.canvasRenderer.GetAlpha());
                yield return null;
            }

            phase = new SectorPhaseProgress(0, 2, 5f, false, beaconFill: .25f);
            yield return null;
            Assert.AreEqual(.25f, screenRing.Fill);
            Assert.AreEqual(.25f, mapRing.Fill);

            phase = new SectorPhaseProgress(0, 2, 5f, false, beaconFill: .25f, beaconExpiring: true);
            var sawLit = false;
            var sawDark = false;
            until = Time.realtimeSinceStartup + .6f;
            while (Time.realtimeSinceStartup < until)
            {
                yield return null;
                var screenAlpha = screen.canvasRenderer.GetAlpha();
                var mapAlpha = map.canvasRenderer.GetAlpha();
                sawLit |= screenAlpha == 1f && mapAlpha == 1f;
                sawDark |= screenAlpha == 0f && mapAlpha == 0f;
            }

            Assert.IsTrue(sawLit);
            Assert.IsTrue(sawDark);
            Open(target);
            yield return null;
            Assert.IsNull(screenRing.Fill);
            Assert.IsNull(mapRing.Fill);
            Assert.AreEqual(1f, screen.canvasRenderer.GetAlpha());
            Assert.AreEqual(1f, map.canvasRenderer.GetAlpha());
        }

        [UnityTest]
        public IEnumerator Markers_BeyondMinimapRange_PinTheBeaconToTheRimWithATab()
        {
            CreateMarkers();
            var target = Child("Destination").transform;
            target.position = new Vector3(400, 300, 0);
            Open(target);
            yield return null;
            var map = canvas.transform.Find("Extraction minimap").GetComponent<Image>();
            var tab = map.GetComponentInChildren<NavTab>();
            var direction = new Vector2(400, 300).normalized;
            Assert.IsTrue(tab.enabled, "A beacon beyond minimap range shows its tab.");
            Assert.Less(Vector2.Angle(tab.rectTransform.localRotation * Vector3.up, direction), 1f,
                "The tab aims at the beacon.");
            target.position = new Vector3(2, 1, 0);
            yield return null;
            Assert.IsFalse(tab.enabled, "In minimap range the beacon has no tab.");
        }

        [UnityTest]
        public IEnumerator GuidedOpening_HidesTheBandButShowsDockPrompt_ThenRevealsTheDestination()
        {
            var held = true;
            InteractionPrompt? prompt = null;
            var readout = CreateReadout(hold: () => held);
            readout.Initialize(service);
            OpenPhases(null, () => new SectorPhaseProgress(-1, 3, 40f, false, HuntReading.Held),
                () => prompt);
            yield return null;
            var label = readout.transform.Find("Phase display/Label").GetComponent<Text>();
            var caption = readout.transform.Find("Phase display/Phase caption").GetComponent<Text>();
            Assert.IsFalse(label.enabled);
            Assert.IsFalse(caption.enabled);
            Assert.IsFalse(readout.GetComponentInChildren<KeyPrompt>());

            prompt = new InteractionPrompt("F", "DOCK");
            yield return null;
            var dock = readout.GetComponentInChildren<KeyPrompt>();
            Assert.IsTrue(dock);
            Assert.AreEqual("F", dock.Key);
            Assert.AreEqual("DOCK", dock.Action);
            Assert.IsFalse(label.enabled, "A fast player sees only the dock prompt.");

            held = false;
            prompt = null;
            yield return null;
            Assert.IsTrue(label.enabled);
            Assert.IsTrue(caption.enabled);
            Assert.AreEqual("FLY TO THE MOD STATION", caption.text);
            Assert.AreEqual(10, caption.fontSize);
            Assert.IsFalse(dock.gameObject.activeSelf);

            prompt = new InteractionPrompt("F", "DOCK");
            yield return null;
            Assert.IsTrue(dock.gameObject.activeSelf);
            Assert.IsFalse(caption.enabled);
        }

        [UnityTest]
        public IEnumerator ObjectiveLine_NamesTheGuidedOpening_ThenTheLullsCall_AndRaisesRepairOncePerTurnOn()
        {
            var phase = new SectorPhaseProgress(-1, 3, 40f, false, HuntReading.Held);
            var readout = CreateReadout();
            readout.Initialize(service);
            var repairsShown = 0;
            readout.RepairObjectiveShown += () => repairsShown++;
            var label = readout.transform.Find("Phase display/Label").GetComponent<Text>();
            var clock = readout.transform.Find("Phase display/Phase clock").GetComponent<Text>();
            var caption = readout.transform.Find("Phase display/Phase caption").GetComponent<Text>();
            var line = readout.transform.Find("Phase display/Objective line").GetComponent<Text>();
            OpenPhases(null, () => phase);
            yield return null;
            Assert.IsTrue(label.enabled, "The guided opening shows its objective label.");
            Assert.AreEqual("OBJECTIVE", label.text);
            Assert.IsFalse(clock.enabled, "The held hunt has no clock.");
            Assert.AreEqual("FLY TO THE MOD STATION", caption.text);
            Assert.IsFalse(line.enabled, "The guided opening has no lull line.");

            var icon = Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.zero);
            var repair = service.MarkFind(Child("Repair").transform, icon, Color.green, FindOffer.Repair);
            var mod = service.MarkFind(Child("Mod").transform, icon, Color.magenta, FindOffer.Upgrade);
            repair.Wanted = mod.Wanted = true;
            phase = new SectorPhaseProgress(1, 3, 16f, false, caption: PhaseCaption.Lull);
            yield return null;
            Assert.IsFalse(label.enabled);
            Assert.AreEqual("LULL", caption.text);
            Assert.IsTrue(line.enabled);
            Assert.AreEqual("HULL LOW · FLY TO REPAIR STATION", line.text, "A wanted repair leads the lull.");
            yield return null;
            Assert.AreEqual(1, repairsShown, "The repair objective raises once when it turns on, not every frame.");

            repair.Wanted = false;
            yield return null;
            Assert.AreEqual("COLLECT UPGRADES", line.text, "With the hull fine the mod station leads.");

            repair.Wanted = true;
            yield return null;
            Assert.AreEqual(2, repairsShown, "Turning on again raises again.");

            repair.Wanted = mod.Wanted = false;
            yield return null;
            Assert.IsFalse(line.enabled, "Nothing to fetch leaves the bare lull clock.");

            mod.Wanted = true;
            phase = new SectorPhaseProgress(2, 3, 16f, false, caption: PhaseCaption.NextWave);
            yield return null;
            Assert.IsFalse(line.enabled, "Outside a lull the line hides.");
            Object.Destroy(icon);
        }

        private sealed class ExtractionState : ObjectiveState
        {
            public override ObjectiveType StateType => ObjectiveType.ExtractionChallenge;
            public override bool IsComplete => false;
            public override InteractionPrompt? Prompt => new InteractionPrompt("F", "JUMP");
            public override void Tick(float deltaTime) { }
        }

        private sealed class SurvivalState : ObjectiveState
        {
            private readonly Func<bool> complete;
            private readonly Func<InteractionPrompt?> prompt;
            public SurvivalState(Func<bool> complete, Func<InteractionPrompt?> prompt)
            {
                this.complete = complete;
                this.prompt = prompt;
            }
            public override InteractionPrompt? Prompt => prompt?.Invoke();
            public override ObjectiveType StateType => ObjectiveType.Survive;
            public override bool IsComplete => complete();
            public override void Tick(float deltaTime) { }
        }
    }
}
