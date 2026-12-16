#if UNITY_EDITOR
using System.Collections;
using Cameras;
using Game;
using NUnit.Framework;
using Substrate;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Piloting
{
    /// <summary>
    /// Mouse to nose through the rig's own wiring: the real pointer device, the observer camera's
    /// screen-to-plane projection and the flight's aim servo, judged by where the nose points on screen.
    /// </summary>
    [Category("Core")]
    public class PlayerCursorSteeringPlayModeTests : PlayModeWorldFixture
    {
        private const string RigPrefabPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const float OnCursorDegrees = 5f;
        private const float SwingSeconds = 4f;

        private PlayModeInputTestFixture input;
        private Mouse mouse;
        private GameObject servicesGo;
        private UnitService units;
        private ObserverCam observer;
        private PlayerRig rig;

        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
            mouse = InputSystem.AddDevice<Mouse>();
        }

        public override void TearDown()
        {
            if (rig) rig.Teardown();
            if (units) units.Clear();
            DestroyTestObject(rig);
            DestroyTestObject(observer);
            DestroyTestObject(servicesGo);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator TheShip_TurnsItsNoseToTheMouse()
        {
            yield return BuildLiveRig();

            yield return SteerTo(new Vector2(0.9f, 0.5f));
            yield return SteerTo(new Vector2(0.2f, 0.2f));
        }

        private IEnumerator SteerTo(Vector2 viewport)
        {
            Vector2 cursor = observer.Cam.ViewportToScreenPoint(viewport);
            input.Set(mouse.position, cursor);
            Assert.Greater(DegreesOff(cursor), 45f, "test premise: the nose starts well off the cursor");

            for (var t = 0f; t < SwingSeconds && DegreesOff(cursor) > OnCursorDegrees; t += Time.fixedDeltaTime)
                yield return new WaitForFixedUpdate();

            Assert.LessOrEqual(DegreesOff(cursor), OnCursorDegrees, $"the nose swings onto the cursor at {viewport}");
        }

        private float DegreesOff(Vector2 cursor)
        {
            var ship = rig.Player.transform;
            Vector2 centre = observer.Cam.WorldToScreenPoint(ship.position);
            Vector2 nose = observer.Cam.WorldToScreenPoint(ship.position + ship.up);
            return Vector2.Angle(nose - centre, cursor - centre);
        }

        private IEnumerator BuildLiveRig()
        {
            servicesGo = new GameObject("TestServices");
            units = servicesGo.AddComponent<UnitService>();
            var objectives = servicesGo.AddComponent<ObjectiveService>();
            ShipServices.Compose(units, servicesGo.transform, presentationEnabled: false);
            observer = TestAssets.NewObserverCam();
            observer.transform.position = GamePlane.PlanePointToWorld(Vector2.zero) - GamePlane.Normal * 10f;

            rig = Object.Instantiate(TestAssets.Load<PlayerRig>(RigPrefabPath));
            yield return rig.Build(units, objectives, presentationEnabled: false, observer, servicesGo.transform,
                new SessionFrame(Vector2.zero), onPlayerDeath: null);
            rig.ApplyLoadout();
            yield return null;
        }
    }
}
#endif
