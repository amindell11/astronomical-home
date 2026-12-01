using System.Collections.Generic;
using System.Reflection;
using Combat;
using Combat.Projectiles;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using UnityEngine;

namespace Tests.EditMode.Weapons
{
    /// <summary>A shot meeting solid rock that takes no damage (the giant rock) ends there, as it would on any rock; a trigger on the rock layer lets it fly on.</summary>
    [Category("Weapons")]
    public class ProjectileRockImpactEditModeTests
    {
        private static readonly MethodInfo TriggerEnter =
            typeof(ProjectileBase).GetMethod("OnTriggerEnter", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<GameObject> created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in created)
                if (go) Object.DestroyImmediate(go);
            created.Clear();
        }

        [TestCase(false, ExpectedResult = 1)]
        [TestCase(true, ExpectedResult = 0)]
        public int Laser_MeetingUndamageableRock_EndsOnlyOnSolidRock(bool trigger)
        {
            var laser = Track(new GameObject("Laser")).AddComponent<Laser>();
            laser.Initialize(Track(new GameObject("Shooter")).AddComponent<StubShooter>());
            var rock = Track(new GameObject("Rock") { layer = LayerIds.Asteroid }).AddComponent<BoxCollider>();
            rock.isTrigger = trigger;
            var ended = 0;
            laser.ReturnedToPool += () => ended++;

            TriggerEnter.Invoke(laser, new object[] { rock });
            return ended;
        }

        private GameObject Track(GameObject go)
        {
            created.Add(go);
            return go;
        }

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public ShipId Id => ShipId.Invalid;
        }
    }
}
