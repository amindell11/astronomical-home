using System.Collections;
using Cameras;
using NUnit.Framework;
using Substrate;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Cameras
{
    [Category("Camera")]
    public class ObserverCamInputHandlerPlayModeTests : PlayModeInputTestFixture
    {
        private const float StepSec = 0.02f;
        private const float SettleSec = 6f;
        private const float SizeTolerance = 0.05f;
        private const float FollowThreshold = 0.1f;
        private const string FlightCameraPath = "Assets/Settings/Cameras/FlightCamera.asset";

        private Mouse mouse;
        private ObserverCam cam;
        private GameObject subject;
        private bool previousManual;

        public override void Setup()
        {
            base.Setup();
            previousManual = CameraSettings.ManualCamera;
            mouse = InputSystem.AddDevice<Mouse>();
            cam = TestAssets.NewObserverCam();
        }

        public override void TearDown()
        {
            if (subject) Object.DestroyImmediate(subject);
            if (cam) Object.DestroyImmediate(cam.gameObject);
            CameraSettings.ManualCamera = previousManual;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ManualCamera_ScrollWheel_ZoomsOneEqualStepPerNotch()
        {
            CameraSettings.ManualCamera = true;
            yield return Scroll(1f);
            var oneNotchIn = cam.ZoomScale;
            Assert.Less(oneNotchIn, 1f, "scrolling up zooms in");

            yield return Scroll(1f);
            Assert.AreEqual(oneNotchIn * oneNotchIn, cam.ZoomScale, 1e-4f, "each notch is the same step");

            yield return Scroll(-2f);
            Assert.AreEqual(1f, cam.ZoomScale, 1e-4f, "scrolling back down undoes it");
        }

        [UnityTest]
        public IEnumerator ManualCamera_ScrollWheel_StopsAtTheZoomLimits()
        {
            CameraSettings.ManualCamera = true;
            yield return Scroll(100f);
            var closest = cam.ZoomScale;
            yield return Scroll(1f);
            Assert.AreEqual(closest, cam.ZoomScale, "scrolling past the closest zoom holds it");

            yield return Scroll(-100f);
            var widest = cam.ZoomScale;
            yield return Scroll(-1f);
            Assert.AreEqual(widest, cam.ZoomScale, "scrolling past the widest zoom holds it");
            Assert.Less(closest, 1f);
            Assert.Greater(widest, 1f);
        }

        [UnityTest]
        public IEnumerator ManualCamera_ScrollWheel_ScalesTheFraming()
        {
            CameraSettings.ManualCamera = true;
            FollowASubject();
            Settle();
            var framed = cam.Cam.orthographicSize;

            yield return Scroll(-3f);
            Assert.Greater(cam.ZoomScale, 1f, "scrolling down widens the framing");
            Settle();
            Assert.AreEqual(framed * cam.ZoomScale, cam.Cam.orthographicSize, SizeTolerance);
        }

        [UnityTest]
        public IEnumerator ManualCamera_ScrolledFraming_HoldsUnderAManualZoom()
        {
            CameraSettings.ManualCamera = true;
            FollowASubject();
            yield return Scroll(100f);
            Settle();
            var scrolledSize = cam.Cam.orthographicSize;

            cam.SetManualCenter(GamePlane.WorldPointToPlane(subject.transform.position));
            cam.SetManualZoom(scrolledSize);
            Settle();
            Assert.AreEqual(scrolledSize, cam.Cam.orthographicSize, SizeTolerance,
                "pinning the live size as a manual zoom, as the defeat recap does, moved the framing");
        }

        [UnityTest]
        public IEnumerator AutoCamera_ScrollWheel_LeavesTheZoomAlone()
        {
            CameraSettings.ManualCamera = false;
            yield return Scroll(-3f);
            Assert.AreEqual(1f, cam.ZoomScale);
        }

        [UnityTest]
        public IEnumerator Cursor_LeadsTheLockedCameraTowardIt_AndNothingOnceOutsideTheView()
        {
            FollowASubject();
            var feel = TestAssets.Load<FlightCameraProfile>(FlightCameraPath);
            var subjectCenter = GamePlane.WorldPointToPlane(subject.transform.position);

            yield return Point(new Vector3(1f, .5f));
            Settle();
            AssertCentersOn(subjectCenter + GamePlane.WorldDirToPlane(GamePlane.Right) * feel.cursorLead);

            yield return Point(new Vector3(-.2f, .5f));
            Settle();
            AssertCentersOn(subjectCenter);
        }

        private void FollowASubject()
        {
            subject = new GameObject("Subject");
            cam.SetSubject(subject.transform);
        }

        private IEnumerator Scroll(float notches)
        {
            Set(mouse.scroll.y, notches);
            yield return null;
        }

        private IEnumerator Point(Vector3 viewport)
        {
            Set(mouse.position, (Vector2)cam.Cam.ViewportToScreenPoint(viewport));
            yield return null;
        }

        private void Settle()
        {
            for (var t = 0f; t < SettleSec; t += StepSec)
                cam.Step(StepSec);
        }

        private void AssertCentersOn(Vector2 center) => Assert.That(
            Vector2.Distance(GamePlane.WorldPointToPlane(cam.transform.position), center), Is.LessThan(FollowThreshold));
    }
}
