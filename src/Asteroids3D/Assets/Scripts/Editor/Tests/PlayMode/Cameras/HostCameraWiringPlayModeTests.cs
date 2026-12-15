using System.Collections;
using System.Linq;
using Cameras;
using Cameras.Shake;
using Game;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Services;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Cameras
{
    /// <summary>
    /// The host's camera, unit service and player rig wired as a session wires them: the camera hears which
    /// ships exist from the registry and which ship is the player's from the rig.
    /// </summary>
    [Category("Camera")]
    public class HostCameraWiringPlayModeTests : PlayModeWorldFixture
    {
        private const string ObserverCamPath = "Assets/Prefabs/Cameras/Main Camera.prefab";
        private const string RigPath = "Assets/Prefabs/MiscObjects/PlayerRig.prefab";
        private const string VanguardPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const float StepSec = 0.02f;

        private GameObject services;
        private GameObject host;
        private UnitService units;
        private ObserverCam observer;
        private PlayerRig rig;
        private CameraShakeProfile shake;
        private bool previousManual;

        public override void SetUp()
        {
            base.SetUp();
            previousManual = CameraSettings.ManualCamera;
            CameraSettings.ManualCamera = false;
        }

        public override void TearDown()
        {
            if (rig) rig.Teardown();
            if (units) units.Clear();
            DestroyTestObject(rig);
            DestroyTestObject(observer);
            DestroyTestObject(host);
            DestroyTestObject(services);
            if (shake) Object.DestroyImmediate(shake);
            CameraSettings.ManualCamera = previousManual;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator AnEnemyBesideThePlayer_IsFramed_UntilItDespawns()
        {
            yield return BuildSession();
            var enemy = units.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 1,
                rig.Player.transform.position + GamePlane.Forward * (observer.Feel.fightRadius / 2f), GamePlane.Rotation, field: null);

            observer.Step(StepSec);
            Assert.IsTrue(observer.Engaged.Contains(enemy.transform), "the camera was never told about the enemy");

            units.DespawnShip(enemy);
            observer.Step(StepSec);
            Assert.That(observer.Engaged.Count, Is.EqualTo(0), "the camera still frames a ship that despawned");
        }

        [UnityTest]
        public IEnumerator ShipSwap_MovesTheCameraAndItsShakesToTheNewShip()
        {
            yield return BuildSession();
            var old = rig.Player;
            rig.Loadout.Ship = TestAssets.Load<Ship>(VanguardPath);
            rig.ApplyLoadout();
            Assert.That(rig.Player, Is.Not.SameAs(old), "test premise: the swap built a new ship");
            Assert.That(observer.Subject, Is.SameAs(rig.Player.transform));

            shake = ScriptableObject.CreateInstance<CameraShakeProfile>();
            old.Shake.Raise(shake, shake, Vector2.up);
            Assert.That(observer.ShakeLayerCount, Is.EqualTo(0), "the discarded ship still shakes the view");
            rig.Player.Shake.Raise(shake, shake, Vector2.up);
            Assert.That(observer.ShakeLayerCount, Is.EqualTo(1), "the new ship does not shake the view");
        }

        private IEnumerator BuildSession()
        {
            services = new GameObject("TestServices");
            units = services.AddComponent<UnitService>();
            ShipServices.Compose(units, services.transform, presentationEnabled: false);

            // An inactive host never starts its own flow, so the camera build runs alone.
            host = new GameObject("TestHost");
            host.SetActive(false);
            var gameHost = host.AddComponent<GameHost>();
            gameHost.observerCamPrefab = TestAssets.Load<ObserverCam>(ObserverCamPath);
            observer = gameHost.BuildObserver(units, presentationEnabled: false, services.transform);

            rig = Object.Instantiate(TestAssets.Load<PlayerRig>(RigPath));
            yield return rig.Build(units, services.AddComponent<ObjectiveService>(), presentationEnabled: false, observer,
                services.transform, new SessionFrame(Vector2.zero), onPlayerDeath: null);
            rig.ApplyLoadout();
        }
    }
}
