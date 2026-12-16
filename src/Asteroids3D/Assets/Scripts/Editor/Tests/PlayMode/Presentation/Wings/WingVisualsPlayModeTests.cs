using System.Collections;
using System.Linq;
using NUnit.Framework;
using Ships.Command;
using Ships.Presentation;
using Ships.Visuals.Wings;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Presentation.Wings
{
    [Category("Ships")]
    public sealed class WingVisualsPlayModeTests : PlayModeWorldFixture
    {
        private GameObject rig;
        private WingVisuals wings;
        private FlightInput command;
        private Transform main;
        private Transform lower;

        public override void SetUp()
        {
            base.SetUp();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Ships/Valis.prefab");
            rig = Object.Instantiate(prefab.GetComponentInChildren<ShipVisualRig>(true).gameObject);
            wings = rig.GetComponentInChildren<WingVisuals>(true);
            main = rig.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Upper wing right");
            lower = rig.GetComponentsInChildren<Transform>(true).Single(t => t.name == "Lower wing right");
            command = default;
        }

        public override void TearDown()
        {
            Object.DestroyImmediate(rig);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Wings_LeaveTheirRestPoseUnderThrustAlone_AndReturnOnBraking()
        {
            var mainRest = main.localRotation;
            var lowerRest = lower.localRotation;
            yield return new WaitForSeconds(.3f);
            AssertAtRest("an unbound hangar rig holds still");

            wings.Bind(new ShipView(rig.transform, null, () => command, null, false));
            command = new FlightInput { strafe = 1f, yawTorque = 1f };
            yield return new WaitForSeconds(.6f);
            AssertAtRest("turning and strafing leave the wings alone");

            command = new FlightInput { thrust = 1f };
            yield return new WaitForSeconds(.6f);
            Assert.That(Quaternion.Angle(mainRest, main.localRotation), Is.GreaterThan(1f), "thrust sweeps the upper wing");
            Assert.That(Quaternion.Angle(lowerRest, lower.localRotation), Is.GreaterThan(1f), "thrust sweeps the lower wing");

            command = new FlightInput { thrust = -1f };
            yield return new WaitForSeconds(.6f);
            AssertAtRest("braking folds the wings back");

            void AssertAtRest(string why)
            {
                Assert.That(Quaternion.Angle(mainRest, main.localRotation), Is.LessThan(.05f), why);
                Assert.That(Quaternion.Angle(lowerRest, lower.localRotation), Is.LessThan(.05f), why);
            }
        }

        [UnityTest]
        public IEnumerator LiveKeystone_SweepsWingsPastTheThrustPose_AndReturnsWhenItEnds()
        {
            var serialized = new SerializedObject(wings);
            serialized.FindProperty("liveSweepDegrees").floatValue = 8f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            var live = false;
            var rest = main.localRotation;
            wings.Bind(new ShipView(rig.transform, null, () => command, null, false, null, () => live));

            live = true;
            yield return new WaitForSeconds(.6f);
            AssertAngle(main, 8f);
            AssertAngle(lower, 8f);
            Assert.That(Quaternion.Angle(rest, main.localRotation), Is.EqualTo(28f).Within(.04f),
                "the sweep carries on past the thrust pose, away from rest");

            live = false;
            yield return new WaitForSeconds(.6f);
            AssertAngle(main, 20f);
            AssertAngle(lower, 20f);
        }

        private static void AssertAngle(Transform bone, float degrees) =>
            Assert.That(Quaternion.Angle(Quaternion.identity, bone.localRotation), Is.EqualTo(degrees).Within(.04f));
    }
}

