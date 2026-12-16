#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Presentation;
using Ships.Registry;
using Ships.Visuals;
using Ships.Visuals.Breakup;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Locales;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UI.PlayerState;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>
    /// A faction skin on a spawned ship: its hull wears the rank's set slot for slot, its exhaust and RCS jets the
    /// rank's flame and its shield ring the faction colour; its wreck wears the same paint. The run's factions paint
    /// each rank in the palette they map to a locale.
    /// </summary>
    [TestFixture]
    [Category("Sectors")]
    public class FactionSkinPlayModeTests : PlayModeWorldFixture
    {
        private const string ShoalFlamePath = "Assets/Visuals/Ships/_Shared/ThrusFlame_Shoal.mat";
        private const string EliteFlamePath = "Assets/Visuals/Ships/_Shared/ThrusFlame_Elite.mat";

        private static readonly int RingColor = Shader.PropertyToID("_Color");
        private static readonly int PaintRegion = Shader.PropertyToID("_PaintRegionColor3");
        private static readonly Color Marker = Color.magenta;

        private UnitService _unitService;
        private readonly List<Object> _created = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: true);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();
            foreach (var item in _created)
                if (item) Object.DestroyImmediate(item);
            _created.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Dress_PutsTheRanksSetOnTheHull_ItsFlameOnTheThrust_AndTheColourOnTheRing([Values] bool elite)
        {
            var faction = NewFaction(TestAssets.LoadCrimsonPrefab());
            var ship = Spawn(faction.signature.ship);

            Wear(faction, ship, elite);
            yield return null;

            CollectionAssert.AreEqual(Skin(faction, elite), HullSlots(ship));
            AssertFlame(ship, elite ? faction.eliteFlame : faction.flame);
            Assert.AreEqual(faction.shieldRing, ship.VisualRig.GetComponentInChildren<ShieldUI>(true)
                .GetComponent<Image>().material.GetColor(RingColor));
        }

        [Test]
        public void Dress_EveryRunRankWearsItsLocalesPalette_AndItsOwnPaintElsewhere()
        {
            var repainted = 0;
            foreach (var faction in TestAssets.TrialRun().Sectors.Select(sector => sector.Faction))
                foreach (var (chassis, hull, palettes, dress) in Ranks(faction))
                {
                    var own = hull.Length > 0 ? hull : HullSlots(chassis);
                    CollectionAssert.AreEqual(own, Worn(chassis, dress, null), $"{chassis.name} outside a mapped locale");
                    foreach (var entry in faction.localePalettes)
                    {
                        var regions = palettes.Regions(entry.palette).ToDictionary(region => region.name);
                        var expected = own.Select(slot => regions.TryGetValue(slot.name, out var region) ? region : slot)
                            .ToArray();
                        CollectionAssert.AreEqual(expected, Worn(chassis, dress, entry.locale),
                            $"{chassis.name} in {entry.locale.name}");
                        if (!expected.SequenceEqual(own)) repainted++;
                    }
                }
            Assert.Greater(repainted, 0, "test premise: some locale repaints some rank");
        }

        // Crimson's debris scorches copies of the paint; Valis's wears the paint itself.
        [UnityTest]
        public IEnumerator Death_TheWreckWearsTheSkin_AndTakesItsScorchedCopiesWithIt(
            [Values("Crimson", "Crimson elite", "Valis")] string wreck)
        {
            var elite = wreck == "Crimson elite";
            var chassis = wreck == "Valis"
                ? TestAssets.Load<Ship>("Assets/Prefabs/Ships/Valis.prefab") : TestAssets.LoadCrimsonPrefab();
            var faction = NewFaction(chassis);
            var skin = Skin(faction, elite);
            foreach (var material in skin.Where(material => material.HasColor(PaintRegion)))
                material.SetColor(PaintRegion, Marker);
            var ship = Spawn(chassis);
            Wear(faction, ship, elite);
            yield return null;
            ship.Damage.TakeDamage(new DamageInfo(
                100000f, DamageKind.Collision, ShipId.Invalid, 0f, Vector3.zero, ship.transform.position));

            var debris = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single();
            var paints = debris.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials).Where(material => material).ToArray();
            CollectionAssert.IsEmpty(paints.Intersect(HullSlots(chassis)), "no piece shows the chassis's own paint");
            var copies = paints.Except(skin)
                .Where(material => material.HasColor(PaintRegion) && material.GetColor(PaintRegion) == Marker).ToArray();
            CollectionAssert.IsNotEmpty(wreck == "Valis" ? paints.Intersect(skin) : copies, "the wreck wears the skin");

            yield return AsyncAssert.WaitUntil(() => !debris && copies.All(copy => !copy), 10f,
                "the debris clears and takes its copies with it");
        }

        private static IEnumerable<(Ship chassis, Material[] hull, ShipPalettes palettes, Action<Ship, LocaleSky> dress)>
            Ranks(Faction faction)
        {
            yield return (faction.signature.ship, faction.signature.hull, faction.signature.palettes,
                (ship, locale) => faction.Dress(ship, faction.Rival, locale));
            yield return (faction.minion.ship, faction.minion.hull, faction.minion.palettes,
                (ship, locale) => faction.Dress(ship, faction.Minion, locale));
            yield return (faction.elite.ship, faction.elite.hull, faction.elite.palettes,
                (ship, locale) => faction.DressElite(ship, locale));
        }

        private Material[] Worn(Ship chassis, Action<Ship, LocaleSky> dress, LocaleSky locale)
        {
            var ship = Spawn(chassis);
            dress(ship, locale);
            return HullSlots(ship);
        }

        private Faction NewFaction(Ship chassis)
        {
            var slots = chassis.VisualRig.Silhouette.SelectMany(surface => surface.sharedMaterials).ToArray();
            var faction = Track(ScriptableObject.CreateInstance<Faction>());
            faction.signature = new FactionShip
            {
                ship = chassis,
                hull = slots.Select(slot => Track(new Material(slot))).ToArray(),
            };
            faction.minion = new FactionMinion { ship = chassis };
            faction.elite = new FactionElite
            {
                ship = chassis,
                hull = slots.Select(slot => Track(new Material(slot))).ToArray(),
            };
            faction.flame = Track(new Material(AssetDatabase.LoadAssetAtPath<Material>(ShoalFlamePath)));
            faction.eliteFlame = Track(new Material(AssetDatabase.LoadAssetAtPath<Material>(EliteFlamePath)));
            faction.shieldRing = Color.magenta;
            return faction;
        }

        private Ship Spawn(Ship chassis)
        {
            var ship = _unitService.SpawnShip(chassis, null, 1, GamePlane.PlanePointToWorld(new Vector2(500f, 500f)),
                GamePlane.Rotation, null);
            Track(ship.gameObject);
            return ship;
        }

        private static void Wear(Faction faction, Ship ship, bool elite)
        {
            if (elite)
                faction.DressElite(ship, null);
            else
                faction.Dress(ship, new FactionRank(faction.signature.ship, null, null, faction.signature.hull), null);
        }

        private static Material[] Skin(Faction faction, bool elite) => elite ? faction.elite.hull : faction.signature.hull;

        private static Material[] HullSlots(Ship ship) =>
            ship.VisualRig.Silhouette.SelectMany(surface => surface.sharedMaterials).ToArray();

        private static void AssertFlame(Ship ship, Material flame)
        {
            var exhaust = ship.VisualRig.GetComponentsInChildren<EngineFlame>();
            Assert.Greater(exhaust.Length, 0, "test premise: a main exhaust flame");
            foreach (var engine in exhaust)
                Assert.AreEqual(EngineFlame.ColourOf(flame), engine.Colour, engine.name);

            var jets = ship.VisualRig.GetComponentsInChildren<MeshRenderer>(true)
                .Where(renderer => renderer.name == "RcsJet").ToArray();
            CollectionAssert.IsNotEmpty(jets, "test premise: RCS jets");
            var block = new MaterialPropertyBlock();
            foreach (var jet in jets)
            {
                jet.GetPropertyBlock(block);
                Assert.AreEqual((Vector4)EngineFlame.ColourOf(flame), block.GetVector("_Base"), jet.transform.parent.name);
            }
        }

        private T Track<T>(T item) where T : Object
        {
            _created.Add(item);
            return item;
        }
    }
}
#endif
