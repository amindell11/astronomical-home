#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using Substrate.Services.Objectives;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Sectors
{
    /// <summary>The shipped find station prefabs on a bare sector, each with a scratch find icon so no PNG art is read.</summary>
    public abstract class FindStationFixture : PlayModeWorldFixture
    {
        protected const float Distance = 40f;
        private const float AlarmGrace = 5f;

        private readonly List<Object> created = new();
        private Sprite icon;
        private float alarmAt;

        protected List<string> Beats { get; } = new();
        protected ObjectiveService Objectives { get; private set; }
        protected Sector Sector { get; private set; }

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            Objectives = Track(new GameObject("Objectives")).AddComponent<ObjectiveService>();
            Sector = Track(new GameObject("Sector")).AddComponent<Sector>();
            icon = Track(Sprite.Create(Texture2D.whiteTexture, new Rect(0f, 0f, 4f, 4f), Vector2.zero));
        }

        [TearDown]
        public override void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
            Beats.Clear();
            base.TearDown();
        }

        protected Ship SpawnHero() =>
            Track(ShipTestFactory.CreateKinematicPrimitiveShipAt(Vector2.zero).gameObject).GetComponent<Ship>();

        protected T NewStation<T>(string prefab) where T : FindStation
        {
            var asset = TestAssets.Load<GameObject>($"Assets/Prefabs/Objectives/{prefab}.prefab");
            var module = Track(Object.Instantiate(asset)).GetComponent<T>();
            GiveIcon(module);
            module.Arrived += kind => Beats.Add($"arrived {kind}");
            module.FindClaimed += kind => Beats.Add($"claimed {kind}");
            return module;
        }

        protected void GiveIcon(FindStation module) =>
            Set(module, "icon", property => property.objectReferenceValue = icon);

        protected static void Set(Object part, string field, Action<SerializedProperty> write)
        {
            using var serialized = new SerializedObject(part);
            write(serialized.FindProperty(field));
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        protected SectorHunt NewHunt(Ship hero, bool holdsForModPick = false)
        {
            var feel = Track(ScriptableObject.CreateInstance<HuntFeelProfile>());
            feel.alarmGraceSeconds = AlarmGrace;
            var hunt = Track(new GameObject("Hunt")).AddComponent<SectorHunt>();
            hunt.Configure(feel, null, 0f, searchSeconds: 1000f, holdsForModPick: holdsForModPick);
            Drive(hunt.Build(Context(hero)));
            return hunt;
        }

        protected void RaiseAlarm(SectorHunt hunt)
        {
            alarmAt = Time.time + 2000f;
            hunt.Tick(alarmAt);
            Assert.IsTrue(hunt.Alarmed, "The search clock ran out.");
            Assert.IsFalse(hunt.Released, "The gap after the alarm has not elapsed.");
        }

        protected void ReleaseHunt(SectorHunt hunt)
        {
            hunt.Tick(alarmAt + AlarmGrace);
            Assert.IsTrue(hunt.Released, "The gap after the alarm has elapsed.");
        }

        // A bare layout, since a scratch director wires no elite profile and would fail the deal check.
        protected SectorBuildContext Context(Ship hero)
        {
            var dealt = TestAssets.Dealt("shoal", 2).Restaged(Track(new GameObject("Layout")).AddComponent<Sector>());
            Sector.SetIdentity(dealt.Faction, dealt.Layout.StationDress);
            return new SectorBuildContext(null, Objectives, true, Sector, default, hero: hero, dealt: dealt);
        }

        protected static IEnumerator FlyTo(Ship hero, Vector3 point)
        {
            ShipTestFactory.MoveKinematicShip(hero, point);
            yield return new WaitForFixedUpdate();
            yield return null;
        }

        protected static Vector3 Away(FindStation.Station station) => station.Position + GamePlane.Right * 100f;

        protected void AssertFinds(FindStation module, params FindStation.Station[] live)
        {
            CollectionAssert.AreEquivalent(live.Select(station => station.Body.transform),
                Objectives.Finds.Select(find => find.Target), "Exactly the live stations are finds.");
            var colour = FindColours.Of(module.Kind);
            foreach (var find in Objectives.Finds)
            {
                Assert.AreSame(icon, find.Icon);
                Assert.AreEqual(colour, find.Colour);
            }
            var block = new MaterialPropertyBlock();
            foreach (var station in live)
            {
                var marker = station.Marker;
                Assert.IsTrue(marker.enabled && marker.gameObject.activeInHierarchy, "A live find shows its minimap marker.");
                Assert.AreEqual(LayerMask.NameToLayer("Minimap_Find"), marker.gameObject.layer);
                marker.GetPropertyBlock(block);
                var tint = block.GetColor("_BaseColor");
                for (var channel = 0; channel < 4; channel++)
                    Assert.AreEqual(colour[channel], tint[channel], 1e-3f);
            }
        }

        protected static float PlaneDistance(Vector3 a, Vector3 b) => Vector2.Distance(
            GamePlane.WorldPointToPlane(a), GamePlane.WorldPointToPlane(b));

        protected static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }

        protected T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }
    }
}
#endif
