using Game.Travel;
using NUnit.Framework;
using Objectives;
using Substrate;
using UnityEngine;

namespace Tests.EditMode.Sectors.Jump
{
    [TestFixture]
    [Category("Sectors")]
    public class FixedJumpGateEditModeTests
    {
        [Test]
        public void RotatedParent_ProjectsWorldUpOntoThePlane()
        {
            var sector = new GameObject("Sector");
            var profile = ScriptableObject.CreateInstance<SectorJumpProfile>();
            try
            {
                sector.transform.rotation = Quaternion.Euler(25f, 0f, 40f);
                var landmark = new GameObject("Fixed jump gate", typeof(SphereCollider), typeof(FixedJumpGate));
                landmark.transform.SetParent(sector.transform, false);
                landmark.transform.localRotation = Quaternion.Euler(0f, 0f, 15f);
                var outbound = GamePlane.WorldDirToPlane(landmark.transform.up).normalized;
                var heading = landmark.GetComponent<FixedJumpGate>().DepartureHeading;
                var direction = new SectorJumpPassage(profile, 12f, heading).StateAt(0f, 0f).JumpDirection;
                Assert.That(Vector2.Distance(outbound, direction), Is.LessThan(1e-4f));
            }
            finally
            {
                Object.DestroyImmediate(profile);
                Object.DestroyImmediate(sector);
            }
        }
    }
}
