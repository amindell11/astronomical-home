using System.Linq;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Weapons;
using UI.Hangar.Displays;
using UI.Hangar.Selection;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Hangar
{
    [Category("UI")]
    public sealed class HangarSelectionEditModeTests
    {
        private const string VanguardPath = "Assets/Prefabs/Ships/Vanguard.prefab";
        private const string ValisPath = "Assets/Prefabs/Ships/Valis.prefab";
        private const string CrimsonPath = "Assets/Prefabs/Ships/Crimson.prefab";
        private const string RealCatalogPath = "Assets/Settings/Ships/PlayerLoadout.asset";

        private static readonly string[] WeaponPaths =
        {
            "Assets/Prefabs/Weapons/Lasers.prefab",
            "Assets/Prefabs/Weapons/Missiles.prefab",
            "Assets/Prefabs/Weapons/Railgun.prefab",
            "Assets/Prefabs/Weapons/Rippers.prefab",
            "Assets/Prefabs/Weapons/Grenades.prefab",
        };

        private ItemSubset offer;

        [TearDown]
        public void TearDown()
        {
            if (offer && !AssetDatabase.Contains(offer)) Object.DestroyImmediate(offer);
        }

        [Test]
        public void PendingShipNotSelectable_ReseedsToTheStarterWithItsKit()
        {
            var selection = LockedOffer(_ => false, out var vanguard, out _, out var loadout);
            var authored = vanguard.GetComponent<WeaponsController>();

            Assert.AreSame(vanguard, selection.Ship, "a pending ship the player can't fly reseeds to the starter");
            Assert.AreSame(authored.PrimaryMountPrefab, selection.Weapon, "the starter's authored primary");
            Assert.AreSame(authored.SecondaryMountPrefab, selection.Ordnance, "the starter's authored secondary");
            Assert.IsTrue(selection.CanLaunch, "the starter can launch");
            Assert.AreSame(vanguard, loadout.Ship);
        }

        [Test]
        public void LockedShip_StepsInAndBlocksLaunch_UntilEarnedOrSteppedAway()
        {
            var earned = false;
            var selection = LockedOffer(_ => earned, out var vanguard, out var valis, out _);

            selection.StepShip(1);
            Assert.AreSame(valis, selection.Ship);
            Assert.IsTrue(selection.ShipLocked);
            Assert.IsFalse(selection.CanLaunch, "a locked ship can't launch");

            selection.StepShip(-1);
            Assert.AreSame(vanguard, selection.Ship);
            Assert.IsTrue(selection.CanLaunch, "stepping back to the starter allows launch");

            selection.StepShip(1);
            var redrawn = false;
            selection.Changed += () => redrawn = true;
            earned = true;
            selection.Refresh();
            Assert.IsTrue(redrawn, "the screens hear that the lock opened");
            Assert.AreSame(valis, selection.Ship, "earning a ship keeps it picked");
            Assert.IsTrue(selection.CanLaunch, "an earned ship can launch");
        }

        [Test]
        public void WeaponRows_EachCycleTheirKindAndWrap()
        {
            var selection = WeaponOffer(out _, out _);
            foreach (var (slot, kind) in new[]
                     {
                         (WeaponSlot.Primary, OfKind(offer.weapons, ordnance: false)),
                         (WeaponSlot.Secondary, OfKind(offer.weapons, ordnance: true))
                     })
            {
                Assert.That(kind.Length, Is.GreaterThan(1), "test premise: the slot has a cycle to wrap");
                selection.SelectWeapon(slot);
                for (var i = 0; i < kind.Length; i++)
                {
                    selection.StepWeapon(1);
                    Assert.AreEqual(kind[i].DisplayName, selection.WeaponLabel(slot),
                        $"{slot} step {i + 1} shows its kind's item {i} by its display name");
                }

                selection.StepWeapon(1);
                Assert.AreEqual(kind[0].DisplayName, selection.WeaponLabel(slot), $"{slot} wraps past its kind's last item");
                selection.StepWeapon(-1);
                Assert.AreEqual(kind[^1].DisplayName, selection.WeaponLabel(slot), $"{slot} wraps back past its kind's first");
            }
        }

        [Test]
        public void Previous_FromAnEmptyMount_EntersAtTheLastWeapon_AndNextAtTheFirst()
        {
            var selection = WeaponOffer(out _, out var loadout);
            var weapons = OfKind(offer.weapons, ordnance: false);
            selection.SelectWeapon(WeaponSlot.Primary);

            selection.StepWeapon(-1);
            Assert.AreSame(weapons[^1], loadout.PrimaryWeapon);

            loadout.PrimaryWeapon = null;
            selection.StepWeapon(1);
            Assert.AreSame(weapons[0], loadout.PrimaryWeapon);
        }

        [Test]
        public void WeaponStep_WritesOnlyTheShownSlot()
        {
            var selection = WeaponOffer(out var ship, out var loadout);
            var weapons = OfKind(offer.weapons, ordnance: false);
            var ordnance = OfKind(offer.weapons, ordnance: true);

            Assert.AreEqual(WeaponSlot.Primary, selection.ShownWeaponSlot, "the hangar opens on the weapon slot");
            selection.StepWeapon(1);
            Assert.AreSame(weapons[0], selection.ShownWeapon);
            Assert.AreSame(weapons[0], loadout.PrimaryWeapon, "the weapon step sets the weapon slot");
            Assert.IsNull(loadout.SecondaryWeapon, "the weapon step leaves the ordnance slot alone");

            selection.SelectWeapon(WeaponSlot.Secondary);
            Assert.IsNull(selection.ShownWeapon, "looking at ordnance equips none");
            selection.StepWeapon(1);
            selection.StepWeapon(1);
            Assert.AreSame(ordnance[1], selection.ShownWeapon);
            Assert.AreSame(ordnance[1], loadout.SecondaryWeapon, "ordnance steps set the ordnance slot");
            Assert.AreSame(weapons[0], loadout.PrimaryWeapon, "ordnance steps leave the weapon slot alone");
            Assert.AreSame(ship, selection.Ship);
        }

        [Test]
        public void ShipStep_ReseedsBothMountsWithoutChangingShownSlot()
        {
            var selection = LockedOffer(_ => false, out _, out var valis, out var loadout);
            selection.SelectWeapon(WeaponSlot.Secondary);
            loadout.PrimaryWeapon = Load<WeaponComponent>(WeaponPaths[0]);
            loadout.SecondaryWeapon = Load<WeaponComponent>(WeaponPaths[1]);
            selection.StepShip(1);

            Assert.AreSame(valis, selection.Ship);
            Assert.AreSame(valis.Weapons.PrimaryMountPrefab, selection.Weapon);
            Assert.AreSame(valis.Weapons.SecondaryMountPrefab, selection.Ordnance);
            Assert.AreEqual(WeaponSlot.Secondary, selection.ShownWeaponSlot);
            Assert.AreSame(selection.Ordnance, selection.ShownWeapon);
        }

        [Test]
        public void RealCatalog_EveryShipIsReachableByCycling()
        {
            offer = Load<ItemSubset>(RealCatalogPath);
            var selection = new HangarSelection(offer, new ShipLoadout(offer.ships[0], null, null), _ => true);
            Assert.AreSame(offer.ships[0], selection.Ship, "the ship slot opens on the loadout's ship");

            for (var i = 1; i <= offer.ships.Length; i++)
            {
                selection.StepShip(1);
                Assert.AreSame(offer.ships[i % offer.ships.Length], selection.Ship,
                    $"ship step {i} reaches offered ship {i % offer.ships.Length}");
            }
        }

        [Test]
        public void ShipStep_RaisesTheDirection_AndAWeaponSlotChangeDoesNot()
        {
            var selection = LockedOffer(_ => false, out var vanguard, out var valis, out _);
            Ship reported = null;
            var reportedStep = 0;
            var shipEvents = 0;
            selection.ShipChanged += (ship, step) =>
            {
                reported = ship;
                reportedStep = step;
                shipEvents++;
            };

            selection.SelectWeapon(WeaponSlot.Secondary);
            Assert.AreEqual(0, shipEvents, "moving between slots does not change the ship");

            selection.StepShip(1);
            Assert.AreSame(valis, reported);
            Assert.AreEqual(1, reportedStep);
            selection.StepShip(-1);
            Assert.AreSame(vanguard, reported);
            Assert.AreEqual(-1, reportedStep);
            Assert.AreEqual(2, shipEvents);
        }

        [Test]
        public void Rank_PlacesTheWeakestAtOne_TheStrongestAtFive_AndATieAtFive()
        {
            var created = new System.Collections.Generic.List<GameObject>();
            Ship Hull(float health)
            {
                var host = new GameObject("RankHull");
                created.Add(host);
                var ship = host.AddComponent<Ship>();
                ship.maxHealth = health;
                return ship;
            }

            try
            {
                var weak = Hull(0f);
                var mid = Hull(50f);
                var strong = Hull(100f);
                var ships = new[] { weak, mid, strong };
                Assert.AreEqual(1, HangarStats.Rank(weak, ships, HangarStat.Hull));
                Assert.AreEqual(3, HangarStats.Rank(mid, ships, HangarStat.Hull));
                Assert.AreEqual(HangarStats.Ranks, HangarStats.Rank(strong, ships, HangarStat.Hull));
                Assert.AreEqual(1, HangarStats.Rank(Hull(-20f), ships, HangarStat.Hull));
                Assert.AreEqual(HangarStats.Ranks, HangarStats.Rank(Hull(250f), ships, HangarStat.Hull));

                var tied = Hull(40f);
                var tiedToo = Hull(40f);
                var pair = new[] { tied, tiedToo };
                Assert.AreEqual(HangarStats.Ranks, HangarStats.Rank(tied, pair, HangarStat.Hull));
                Assert.AreEqual(HangarStats.Ranks, HangarStats.Rank(tiedToo, pair, HangarStat.Hull));
                var close = Hull(40f);
                var closer = Hull(40f + 5e-5f);
                var almost = new[] { close, closer };
                Assert.AreEqual(HangarStats.Ranks, HangarStats.Rank(close, almost, HangarStat.Hull));
                Assert.AreEqual(HangarStats.Ranks, HangarStats.Rank(closer, almost, HangarStat.Hull));
            }
            finally
            {
                for (var i = 0; i < created.Count; i++)
                    if (created[i]) Object.DestroyImmediate(created[i]);
            }
        }

        private HangarSelection WeaponOffer(out Ship vanguard, out ShipLoadout loadout)
        {
            vanguard = Load<Ship>(VanguardPath);
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.starter = vanguard;
            offer.ships = new[] { vanguard };
            offer.weapons = WeaponPaths.Select(Load<WeaponComponent>).ToArray();
            loadout = new ShipLoadout(vanguard, null, null);
            return new HangarSelection(offer, loadout, _ => true);
        }

        private HangarSelection LockedOffer(System.Func<Ship, bool> earned, out Ship vanguard, out Ship valis,
            out ShipLoadout loadout)
        {
            vanguard = Load<Ship>(VanguardPath);
            valis = Load<Ship>(ValisPath);
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.starter = vanguard;
            offer.ships = new[] { vanguard, valis };
            offer.weapons = System.Array.Empty<WeaponComponent>();
            loadout = new ShipLoadout(Load<Ship>(CrimsonPath), null, null);
            return new HangarSelection(offer, loadout, earned);
        }

        private static WeaponComponent[] OfKind(WeaponComponent[] pool, bool ordnance) =>
            System.Array.FindAll(pool, weapon => weapon.IsOrdnance == ordnance);

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"asset loads: {path}");
            return asset;
        }
    }
}
