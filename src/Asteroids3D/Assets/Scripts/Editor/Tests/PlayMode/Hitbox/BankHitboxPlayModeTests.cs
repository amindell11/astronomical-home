using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using Ships;
using Ships.Loadout;
using Substrate;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Hitbox
{
    [Category("Ships")]
    public sealed class BankHitboxPlayModeTests : PlayModeWorldFixture
    {
        private const string OfferPath = "Assets/Settings/Ships/PlayerLoadout.asset";

        private GameObject host;
        private UnitService units;

        public override void SetUp()
        {
            base.SetUp();
            host = new GameObject("[BankHitboxTestServices]");
            units = host.AddComponent<UnitService>();
            ShipServices.Compose(units, host.transform, presentationEnabled: false);
        }

        public override void TearDown()
        {
            units.Clear();
            Object.DestroyImmediate(host);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator EveryOfferedShip_RolledToFullBank_SlipsAShotAtItsEdge_ButNotOneNearItsMiddle()
        {
            var prefabs = TestAssets.Load<ItemSubset>(OfferPath).ships;
            Assert.That(prefabs, Is.Not.Empty, OfferPath);
            var ships = new List<Ship>();
            var centersOfMass = new List<Vector3>();
            foreach (var prefab in prefabs)
            {
                var ship = units.SpawnShip(prefab, null, 0, GamePlane.Right * (100f * ships.Count), GamePlane.Rotation, Field);
                ships.Add(ship);
                centersOfMass.Add(ship.Rigidbody.centerOfMass);
            }
            yield return null;

            for (var i = 0; i < ships.Count; i++)
            {
                var ship = ships[i];
                Assert.That(ship.Rigidbody.centerOfMass, Is.EqualTo(centersOfMass[i]), $"{ship.name} still turns about the same point");

                var halfWidth = HittableHalfWidth(ship);
                // At full bank the drawn hull is narrower than this.
                var edge = halfWidth * 0.9f;
                Assert.IsTrue(ShotHits(ship, edge), $"{ship.name}, level, takes the shot at its edge");

                ship.transform.Rotate(0f, ship.maxBankAngle, 0f, Space.Self);
                Physics.SyncTransforms();
                Assert.IsFalse(ShotHits(ship, edge), $"{ship.name}, rolled, slips the shot at its edge");
                Assert.IsTrue(ShotHits(ship, halfWidth * 0.1f), $"{ship.name}, rolled, still takes one near its middle");
            }
        }

        private static float HittableHalfWidth(Ship ship)
        {
            var offset = ship.ShipRadius * 3f;
            while (offset > 0f && !ShotHits(ship, offset))
                offset -= 0.02f;
            Assert.That(offset, Is.Positive, $"{ship.name} can be hit");
            return offset;
        }

        /// <summary>A shot up the play plane, <paramref name="offset"/> to the side of the ship's middle.</summary>
        private static bool ShotHits(Ship ship, float offset)
        {
            var from = ship.transform.position + GamePlane.Right * offset - GamePlane.Forward * 20f;
            return Physics.Raycast(from, GamePlane.Forward, 40f, LayerIds.Mask(LayerIds.Ship), QueryTriggerInteraction.Ignore);
        }
    }
}
