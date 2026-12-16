using System;
using System.Collections;
using System.Collections.Generic;
using Combat.Projectiles;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using NUnit.Framework;
using Ships.Command;
using Tests.PlayMode.Common;
using UI.Markers;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    /// <summary>
    /// The HUD prefab's target markers follow the launch readouts it is bound to: one marker per charge in
    /// flight, gone when the charge ends, dropped with a rebind, and hidden with the overlay.
    /// </summary>
    [Category("Weapons")]
    public class ChargeTargetMarkersPlayModeTests
    {
        private const string OverlayPrefabPath = "Assets/Prefabs/UI/UIOverlay.prefab";

        private sealed class FakeFlight : IChargeFlight
        {
            public Vector3 TargetPoint { get; set; }
            public event Action Ended;
            public void End() => Ended?.Invoke();
        }

        private sealed class FakeLaunches : IChargeLaunchReadout
        {
            public event Action<IChargeFlight> Launched;
            public void Launch(IChargeFlight flight) => Launched?.Invoke(flight);
        }

        private sealed class FakeReadouts : IWeaponReadouts
        {
            private readonly IWeaponReadout[] readouts;

            public FakeReadouts(params IWeaponReadout[] readouts) => this.readouts = readouts;

            public IReadOnlyList<WeaponSlot> Slots => new[] { WeaponSlot.Secondary };
            public string DisplayName(WeaponSlot slot) => "Grenades";
            public Sprite Icon(WeaponSlot slot) => null;
            public IReadOnlyList<IWeaponReadout> Readouts(WeaponSlot slot) => readouts;
        }

        private GameObject host;

        [TearDown]
        public void TearDown()
        {
            if (host) UnityEngine.Object.DestroyImmediate(host);
        }

        private ChargeTargetMarkers CreateMarkers(IWeaponReadouts weapons)
        {
            var authored = TestAssets.Load<GameObject>(OverlayPrefabPath).GetComponentInChildren<ChargeTargetMarkers>(true);
            var markers = UnityEngine.Object.Instantiate(authored);
            host = markers.gameObject;
            markers.Initialize(weapons);
            return markers;
        }

        [UnityTest]
        public IEnumerator Launch_AddsAMarkerAtTheTargetPoint_UntilTheChargeEnds()
        {
            var launches = new FakeLaunches();
            var markers = CreateMarkers(new FakeReadouts(launches));
            var flight = new FakeFlight { TargetPoint = new Vector3(4f, -3f, 0f) };

            launches.Launch(flight);

            Assert.AreEqual(1, markers.transform.childCount, "One marker per charge in flight.");
            var ring = markers.GetComponentInChildren<LineRenderer>();
            Assert.IsTrue(ring.sharedMaterial, "the HUD prefab's markers have a ring material");
            var centre = Vector3.zero;
            for (var i = 0; i < ring.positionCount; i++)
                centre += ring.GetPosition(i) / ring.positionCount;
            Assert.Less(Vector3.Distance(centre, flight.TargetPoint), 0.001f, "The ring sits on the target point.");

            flight.End();
            yield return null;

            Assert.AreEqual(0, markers.transform.childCount, "The marker goes when its charge ends.");
        }

        [UnityTest]
        public IEnumerator Rebind_DropsTheOldSourcesAndTheirMarkers()
        {
            var oldLaunches = new FakeLaunches();
            var markers = CreateMarkers(new FakeReadouts(oldLaunches));
            oldLaunches.Launch(new FakeFlight());

            markers.Initialize(new FakeReadouts(new FakeLaunches()));
            yield return null;
            oldLaunches.Launch(new FakeFlight());

            Assert.AreEqual(0, markers.transform.childCount, "A rebind clears live markers and stops listening to the old weapons.");
        }

        [Test]
        public void HiddenOverlay_HidesLiveAndNewMarkers()
        {
            var launches = new FakeLaunches();
            var markers = CreateMarkers(new FakeReadouts(launches));
            launches.Launch(new FakeFlight());

            markers.SetVisible(false);
            launches.Launch(new FakeFlight());

            foreach (Transform marker in markers.transform)
                Assert.IsFalse(marker.gameObject.activeSelf, "Markers hide with the overlay.");

            markers.SetVisible(true);
            foreach (Transform marker in markers.transform)
                Assert.IsTrue(marker.gameObject.activeSelf, "…and come back with it.");
        }
    }
}
