using System.Linq;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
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
        public void ShownWeaponSlot_ChangesIndependentlyOfShipAndEquippedWeapons()
        {
            var selection = WeaponOffer(out var ship, out _);
            var weapons = OfKind(offer.weapons, ordnance: false);
            var ordnance = OfKind(offer.weapons, ordnance: true);

            Assert.AreEqual(WeaponSlot.Primary, selection.ShownWeaponSlot);
            Assert.IsNull(selection.ShownWeapon);

            selection.StepWeapon(1);
            Assert.AreSame(weapons[0], selection.ShownWeapon);

            selection.SelectWeapon(WeaponSlot.Secondary);
            Assert.IsNull(selection.ShownWeapon);
            Assert.AreSame(weapons[0], selection.Weapon);
            selection.StepWeapon(1);
            Assert.AreSame(ordnance[0], selection.ShownWeapon);

            selection.SelectWeapon(WeaponSlot.Primary);
            Assert.AreSame(weapons[0], selection.ShownWeapon);
            Assert.AreSame(ordnance[0], selection.Ordnance);
            Assert.AreSame(ship, selection.Ship);
        }

        [Test]
        public void OfferWithShipsButNoStarter_Throws()
        {
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.name = "BareOffer";
            offer.ships = new[] { Load<Ship>(VanguardPath) };
            var loadout = new ShipLoadout(offer.ships[0], null, null);

            var exception = Assert.Throws<System.InvalidOperationException>(
                () => new HangarSelection(offer, loadout, _ => true));

            Assert.AreEqual("Hangar offer 'BareOffer' offers ships but names no starter.", exception.Message);
        }

        [Test]
        public void PendingShipNotSelectable_ReseedsToTheStarterWithItsKit()
        {
            var selection = LockedOffer(_ => false, out var vanguard, out _, out var loadout);
            var authored = vanguard.GetComponent<WeaponsController>();

            Assert.AreSame(vanguard, selection.Ship, "a pending ship the player can't fly reseeds to the starter");
            Assert.AreSame(authored.PrimaryMountPrefab, selection.Weapon, "the starter's authored primary");
            Assert.AreSame(authored.SecondaryMountPrefab, selection.Ordnance, "the starter's authored secondary");
            Assert.AreEqual(vanguard.name, selection.ShipLabel);
            Assert.IsFalse(selection.ShipLocked);
            Assert.IsTrue(selection.CanLaunch, "the starter can launch");
            Assert.AreSame(vanguard, loadout.Ship);
        }

        [Test]
        public void LockedShip_StepsInAndBlocksLaunch_UntilSteppedAway()
        {
            var selection = LockedOffer(_ => false, out var vanguard, out var valis, out _);

            selection.StepShip(1);
            Assert.AreSame(valis, selection.Ship);
            Assert.AreEqual($"{valis.name} (locked)", selection.ShipLabel);
            Assert.IsTrue(selection.ShipLocked);
            Assert.IsFalse(selection.CanLaunch, "a locked ship can't launch");

            selection.StepShip(-1);
            Assert.AreSame(vanguard, selection.Ship);
            Assert.AreEqual(vanguard.name, selection.ShipLabel);
            Assert.IsFalse(selection.ShipLocked);
            Assert.IsTrue(selection.CanLaunch, "stepping back to the starter allows launch");
        }

        [Test]
        public void Refresh_RaisesChangedOnly_AndClearsTheLockWhenTheShipBecomesEarned()
        {
            var earned = false;
            var selection = LockedOffer(_ => earned, out _, out var valis, out _);
            selection.StepShip(1);
            Assert.AreSame(valis, selection.Ship);
            Assert.IsTrue(selection.ShipLocked);
            Assert.IsFalse(selection.CanLaunch);

            var changed = 0;
            var shipChanged = 0;
            var optionChanged = 0;
            var weaponChanged = 0;
            selection.Changed += () => changed++;
            selection.ShipChanged += (_, _) => shipChanged++;
            selection.OptionChanged += () => optionChanged++;
            selection.WeaponChanged += () => weaponChanged++;

            earned = true;
            selection.Refresh();

            Assert.AreEqual(1, changed);
            Assert.AreEqual(0, shipChanged);
            Assert.AreEqual(0, optionChanged);
            Assert.AreEqual(0, weaponChanged);
            Assert.IsFalse(selection.ShipLocked);
            Assert.IsTrue(selection.CanLaunch);
            Assert.AreSame(valis, selection.Ship);
        }

        [Test]
        public void EarnedShip_CanLaunch()
        {
            var valis = Load<Ship>(ValisPath);
            var selection = LockedOffer(ship => ship == valis, out _, out _, out _);

            selection.StepShip(1);

            Assert.AreSame(valis, selection.Ship);
            Assert.AreEqual(valis.name, selection.ShipLabel);
            Assert.IsFalse(selection.ShipLocked);
            Assert.IsTrue(selection.CanLaunch, "an earned ship can launch");
        }

        [Test]
        public void ShipStep_ReseedsWeaponsToAuthoredKit()
        {
            var selection = WeaponOffer(out var vanguard, out var loadout);
            var authored = vanguard.GetComponent<WeaponsController>();
            Assert.IsTrue(authored.PrimaryMountPrefab, "test premise: Vanguard has an authored primary");
            var offKit = System.Array.Find(offer.weapons, weapon => weapon != authored.PrimaryMountPrefab);
            loadout.PrimaryWeapon = offKit;
            loadout.SecondaryWeapon = offKit;

            selection.StepShip(1);

            Assert.AreSame(authored.PrimaryMountPrefab, selection.Weapon,
                "ship step reseeds the primary mount to the ship's authored kit");
            Assert.AreSame(authored.SecondaryMountPrefab, selection.Ordnance,
                "ship step reseeds the secondary mount to the ship's authored kit");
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
        public void WeaponStep_WritesOnlyItsOwnSlot()
        {
            var selection = WeaponOffer(out _, out var loadout);
            var weapons = OfKind(offer.weapons, ordnance: false);
            var ordnance = OfKind(offer.weapons, ordnance: true);

            selection.SelectWeapon(WeaponSlot.Primary);
            selection.StepWeapon(1);
            Assert.AreSame(weapons[0], loadout.PrimaryWeapon, "the weapon step sets the weapon slot");
            Assert.IsNull(loadout.SecondaryWeapon, "the weapon step leaves the ordnance slot alone");

            selection.SelectWeapon(WeaponSlot.Secondary);
            selection.StepWeapon(1);
            selection.StepWeapon(1);
            Assert.AreSame(ordnance[1], loadout.SecondaryWeapon, "ordnance steps set the ordnance slot");
            Assert.AreSame(weapons[0], loadout.PrimaryWeapon, "ordnance steps leave the weapon slot alone");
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
        public void RealCatalog_FiltersEachWeaponSlot()
        {
            offer = Load<ItemSubset>(RealCatalogPath);
            var loadout = new ShipLoadout(offer.ships[0], null, null);
            var selection = new HangarSelection(offer, loadout, _ => true);
            var weapons = OfKind(offer.weapons, ordnance: false);
            var ordnance = OfKind(offer.weapons, ordnance: true);
            Assert.IsNotEmpty(weapons, "test premise: the offer holds weapons");
            Assert.IsNotEmpty(ordnance, "test premise: the offer holds ordnance");
            CollectionAssert.AreEqual(weapons, Cycle(selection, WeaponSlot.Primary, weapons.Length, () => loadout.PrimaryWeapon));
            CollectionAssert.AreEqual(ordnance, Cycle(selection, WeaponSlot.Secondary, ordnance.Length, () => loadout.SecondaryWeapon));
        }

        [Test]
        public void NullWeaponPool_StepDoesNothing()
        {
            var ship = Load<Ship>(VanguardPath);
            offer = ScriptableObject.CreateInstance<ItemSubset>();
            offer.starter = ship;
            offer.ships = new[] { ship };
            var loadout = new ShipLoadout(ship, null, null);
            var selection = new HangarSelection(offer, loadout, _ => true);
            selection.SelectWeapon(WeaponSlot.Primary);

            selection.StepWeapon(1);
            selection.StepWeapon(-1);

            Assert.IsNull(selection.Weapon);
            Assert.IsNull(selection.Ordnance);
        }

        [Test]
        public void RealCatalog_EveryShipIsReachableByCycling()
        {
            offer = Load<ItemSubset>(RealCatalogPath);
            var first = offer.ships[0];
            var selection = new HangarSelection(offer, new ShipLoadout(first, null, null), _ => true);
            Assert.AreEqual(first.name, selection.ShipLabel, "the ship slot opens on the loadout's ship");

            for (var i = 1; i <= offer.ships.Length; i++)
            {
                selection.StepShip(1);
                Assert.AreEqual(offer.ships[i % offer.ships.Length].name, selection.ShipLabel,
                    $"ship step {i} reaches offered ship {i % offer.ships.Length}");
            }
        }

        [Test]
        public void SelectWeapon_SelectsOnlyTheRequestedSlot_AndSelectingCurrentSlotIsQuiet()
        {
            var selection = WeaponOffer(out _, out _);
            var changes = 0;
            selection.Changed += () => changes++;
            Assert.AreEqual(WeaponSlot.Primary, selection.ShownWeaponSlot);

            selection.SelectWeapon(WeaponSlot.Secondary);
            Assert.AreEqual(WeaponSlot.Secondary, selection.ShownWeaponSlot);
            selection.SelectWeapon(WeaponSlot.Secondary);
            Assert.AreEqual(1, changes);
            selection.SelectWeapon(WeaponSlot.Primary);
            Assert.AreEqual(WeaponSlot.Primary, selection.ShownWeaponSlot);
            selection.SelectWeapon(WeaponSlot.Primary);
            Assert.AreEqual(2, changes);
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

        // Read off the prefab asset, where Awake never runs: passes only if every stat source is serialized.
        [TestCase("Assets/Prefabs/Weapons/Lasers.prefab")]
        [TestCase("Assets/Prefabs/Weapons/TurboLasers.prefab")]
        [TestCase("Assets/Prefabs/Weapons/Railgun.prefab")]
        [TestCase("Assets/Prefabs/Weapons/Rippers.prefab")]
        [TestCase("Assets/Prefabs/Weapons/Missiles.prefab")]
        [TestCase("Assets/Prefabs/Weapons/Grenades.prefab")]
        [TestCase("Assets/Prefabs/Weapons/IonMines.prefab")]
        public void Damage_ReadsTheWeaponsOwnValue(string path)
        {
            var weapon = Load<WeaponComponent>(path);
            var (number, caption) = HangarDescriptions.Damage(weapon);
            Assert.AreEqual(DamageNumber(weapon), number, path);
            Assert.That(caption, Is.Not.Empty, path);
        }

        [Test]
        public void RealCatalog_EveryWeaponHasHangarCopyAndADamageReadout()
        {
            offer = Load<ItemSubset>(RealCatalogPath);
            Assert.IsNotEmpty(offer.weapons, "test premise: the offer holds weapons");
            foreach (var weapon in offer.weapons)
            {
                Assert.IsTrue(weapon, "the offer's weapon entries are assigned");
                Assert.That(weapon.HangarDescription, Is.Not.Null.And.Not.Empty, weapon.name);
                Assert.That(weapon.HangarTags.Count, Is.InRange(1, 3), weapon.name);
                Assert.DoesNotThrow(() => HangarDescriptions.Damage(weapon), weapon.name);
            }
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

        [Test]
        public void RealCatalog_EveryStatRanksItsEnds_AndAccelIsThrustOverMass()
        {
            offer = Load<ItemSubset>(RealCatalogPath);
            Assert.IsNotEmpty(offer.ships, "test premise: the offer holds ships");
            foreach (var ship in offer.ships)
                Assert.That(HangarStats.Value(ship, HangarStat.Accel),
                    Is.EqualTo(ship.Engine.forwardForce / ship.mass).Within(1e-5f), ship.name);
            for (var i = 0; i < HangarStats.Count; i++)
            {
                var stat = (HangarStat)i;
                var strongest = 0;
                var weakest = HangarStats.Ranks + 1;
                for (var s = 0; s < offer.ships.Length; s++)
                {
                    var rank = HangarStats.Rank(offer.ships[s], offer.ships, stat);
                    if (rank > strongest) strongest = rank;
                    if (rank < weakest) weakest = rank;
                }

                Assert.AreEqual(HangarStats.Ranks, strongest, stat.ToString());
                if (weakest != HangarStats.Ranks)
                    Assert.AreEqual(1, weakest, stat.ToString());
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

        private static WeaponComponent[] Cycle(HangarSelection selection, WeaponSlot slot, int steps,
            System.Func<WeaponComponent> current)
        {
            selection.SelectWeapon(slot);
            var seen = new WeaponComponent[steps + 1];
            for (var i = 0; i <= steps; i++)
            {
                selection.StepWeapon(1);
                seen[i] = current();
            }
            Assert.AreSame(seen[0], seen[steps], $"{slot} wraps after its {steps} items");
            return seen[..steps];
        }

        private static WeaponComponent[] OfKind(WeaponComponent[] pool, bool ordnance) =>
            System.Array.FindAll(pool, weapon => weapon.IsOrdnance == ordnance);

        private static string DamageNumber(WeaponComponent weapon)
        {
            var grenades = weapon as Grenades;
            if (grenades) return grenades.BlastDamage.ToString("0");
            var ionMines = weapon as IonMines;
            if (ionMines) return $"{ionMines.StallSeconds:0.#}s";
            var railguns = weapon as Railguns;
            if (railguns) return railguns.Damage.ToString("0");
            var rippers = weapon as Rippers;
            if (rippers) return rippers.Damage.ToString("0");
            var scatterguns = weapon as Scatterguns;
            if (scatterguns) return scatterguns.Damage.ToString("0");
            var missiles = weapon as Missiles;
            if (missiles) return missiles.Damage.ToString("0");
            var lasers = weapon as Lasers;
            if (lasers) return lasers.Damage.ToString("0");
            throw new System.InvalidOperationException(weapon.GetType().Name);
        }

        private static T Load<T>(string path) where T : Object
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            Assert.IsNotNull(asset, $"asset loads: {path}");
            return asset;
        }
    }
}
