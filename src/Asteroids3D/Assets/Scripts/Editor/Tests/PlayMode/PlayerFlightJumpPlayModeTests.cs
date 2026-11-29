#if UNITY_EDITOR
using System.Collections;
using Game.Player;
using NUnit.Framework;
using Ships.Command;
using Tests.Common;
using Tests.PlayMode.Common;
using Tests.PlayMode.Common.SimulatedInput;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Utils;

namespace Tests.PlayMode
{
    /// <summary>F reaches the player's ship as one jump request per fresh press, raised inside the input update; a disabled flight raises none.</summary>
    [Category("Core")]
    public class PlayerFlightJumpPlayModeTests : PlayModeWorldFixture
    {
        private sealed class IdlePilot : IThrusters
        {
            public void Drive(in FlightInput cmd) { }
        }

        private sealed class CountingJumpDrive : IJumpDrive
        {
            public int Requests;
            public void RequestJump() => Requests++;
        }

        private PlayModeInputTestFixture input;
        private GameObject flightGo;

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            input = new PlayModeInputTestFixture();
            input.Setup();
        }

        [TearDown]
        public override void TearDown()
        {
            DestroyTestObject(flightGo);
            input.TearDown();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator EachFreshPress_RaisesOneRequest_AndADisabledFlightRaisesNone()
        {
            var keyboard = InputSystem.AddDevice<Keyboard>();
            var flight = Object.Instantiate(TestAssets.LoadPlayerPilot());
            flightGo = flight.gameObject;
            var jump = new CountingJumpDrive();
            flight.Initialize(new ShipControl(new StubShipStatus { transform = flightGo.transform },
                new IdlePilot(), new SeedScope(0), jump: jump));
            yield return null;

            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.AreEqual(1, jump.Requests, "a press raises its request inside the input update");

            yield return null;
            yield return null;
            Assert.AreEqual(1, jump.Requests, "holding F raises nothing more");

            input.Release(keyboard.fKey);
            InputSystem.Update();
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.AreEqual(2, jump.Requests, "a fresh press raises another");

            input.Release(keyboard.fKey);
            InputSystem.Update();
            flight.enabled = false;
            input.Press(keyboard.fKey);
            InputSystem.Update();
            Assert.AreEqual(2, jump.Requests, "a disabled flight raises none");
        }
    }
}
#endif
