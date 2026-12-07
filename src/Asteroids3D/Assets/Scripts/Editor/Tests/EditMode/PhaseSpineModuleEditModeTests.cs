using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Objectives;
using Objectives.Presentation;
using Ships;
using Substrate.Sectors.Elements.Elites;
using Substrate;
using Substrate.Sectors.Activation;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Phases;
using Substrate.Services.Objectives;
using Substrate.Sectors;
using Tests.EditMode.Sectors;
using UnityEngine;

namespace Tests.EditMode
{
    /// <summary>PhaseSpineModule against the objective service: the survive step reads the director's phase into its status line, extraction opens only once the phases are done (zone shown, armed and targeted), the HUD captions the immediate event and counts it down, a held phase reads CLEAR HOSTILES and opens no beacon, a beacon opens as a lull begins, outlives its lull into the next phase's grace, whose fill drains across it and whose warning starts three seconds before it closes, and the next beacon or, with no elite, the table's end closes it unclaimed. The closing lull before an elite gets its own beacon, which stays through that lull and its grace into the elite fight. Teardown closes the spine.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class PhaseSpineModuleEditModeTests
    {
        private readonly List<GameObject> _created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var go in _created)
                if (go) UnityEngine.Object.DestroyImmediate(go);
            _created.Clear();
        }

        private GameObject NewGO(string name)
        {
            var go = new GameObject(name);
            _created.Add(go);
            return go;
        }

        private static void Run(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }

        private (PhaseSpineModule module, WaveDirector director, ExtractionZone zone, ExtractionZone beacon,
            ObjectiveService svc, SectorBuildContext ctx) Build(Ship hero = null, float grace = 10f,
            int phaseCount = 2, float openingLull = 0f, EliteEncounter elite = null)
        {
            var svc = NewGO("ObjectiveService").AddComponent<ObjectiveService>();

            var director = NewGO("WaveDirector").AddComponent<WaveDirector>();
            director.Configure(Enumerable.Range(0, phaseCount)
                .Select(_ => new SectorPhase { seconds = 40f }).ToArray(), lullSeconds: 5f,
                openingLullSeconds: openingLull, elite: elite);
            director.BeginSchedule(0f);

            var zoneGO = NewGO("Zone");
            zoneGO.AddComponent<SphereCollider>().isTrigger = true;
            var zone = zoneGO.AddComponent<ExtractionZone>();

            var beaconGO = NewGO("Beacon");
            beaconGO.AddComponent<SphereCollider>().isTrigger = true;
            var beacon = beaconGO.AddComponent<ExtractionZone>();

            var module = NewGO("Spine").AddComponent<PhaseSpineModule>();
            module.Bind(director, zone, beacon, grace);

            // Bastion places no fixed jump gate, so the spine keeps its own extraction zone.
            var layout = NewGO("Layout").AddComponent<Sector>();
            var dealt = ScratchDeals.Shipped(1).Restaged(layout);
            var ctx = new SectorBuildContext(null, svc, true, layout, default, null, hero, bus: new SectorEventBus(), dealt: dealt);
            return (module, director, zone, beacon, svc, ctx);
        }

        [Test]
        public void Setup_StartsInSurvive_WithThePhaseLine_AndTheZoneHidden()
        {
            var (module, director, zone, _, svc, ctx) = Build();

            Run(module.Setup(ctx));

            Assert.AreEqual(PhaseSpineModule.StepSurvive, svc.SpineStep);
            Assert.AreEqual("PHASE 1/2    0:40", svc.SpineTracker.CurrentStatusLine);
            Assert.AreEqual(45f, svc.SpineTracker.PhaseProgress.Value.SecondsLeft, "The clock counts to the next event, not the sector's end.");
            Assert.AreEqual(2, svc.SpineTracker.PhaseProgress.Value.Count);
            Assert.IsFalse(zone.gameObject.activeSelf, "The zone stays hidden until extraction opens.");
            Assert.IsNull(svc.SpineTarget);

            director.Advance(41.5f);
            Assert.AreEqual("PHASE 2/2 IN 0:04", svc.SpineTracker.CurrentStatusLine, "A lull counts down to the phase it leads into.");
            Assert.AreEqual(0, svc.SpineTracker.PhaseProgress.Value.Index);
            Assert.AreEqual(PhaseCaption.Lull, svc.SpineTracker.PhaseProgress.Value.Caption);
            Assert.AreEqual(3.5f, svc.SpineTracker.PhaseProgress.Value.SecondsLeft, 1e-4f);
        }

        [Test]
        public void PhasesDone_OpensExtraction_ShowingArmingAndTargetingTheZone()
        {
            var (module, director, zone, _, svc, ctx) = Build();
            Run(module.Setup(ctx));

            director.Advance(60f);
            svc.Tick(0.1f);
            Assert.AreEqual(PhaseSpineModule.StepSurvive, svc.SpineStep, "Mid-table, the spine is still surviving.");

            director.Advance(85f);
            svc.Tick(0.1f);
            Assert.AreEqual(PhaseSpineModule.StepExtract, svc.SpineStep);
            Assert.AreEqual(ObjectiveType.ExtractionChallenge, svc.SpineState, "The minimap marker shows targets in this state.");
            Assert.IsTrue(zone.gameObject.activeSelf);
            Assert.AreEqual(zone.transform, svc.SpineTarget);
            Assert.IsNull(svc.SpineTracker.CurrentPrompt);
            Assert.IsTrue(svc.SpineTracker.PhaseProgress.Value.ExtractionOpen);
        }

        private static float PlaneDistance(Transform a, Transform b) =>
            (GamePlane.WorldPointToPlane(a.position) - GamePlane.WorldPointToPlane(b.position)).magnitude;

        [Test]
        public void LullStart_OpensABeaconAwayFromTheHero_AndTargetsIt()
        {
            var hero = NewGO("Hero").AddComponent<Ship>();
            var (module, director, zone, beacon, svc, ctx) = Build(hero);
            Run(module.Setup(ctx));

            director.Advance(39.5f);
            module.Tick();
            Assert.IsFalse(beacon.gameObject.activeSelf, "No beacon opens before the lull.");
            Assert.IsNull(svc.SpineTarget);

            director.Advance(40.5f);
            module.Tick();

            Assert.IsTrue(beacon.gameObject.activeSelf);
            Assert.AreEqual(beacon.transform, svc.SpineTarget);
            Assert.AreEqual(150f, PlaneDistance(beacon.transform, hero.transform), 0.01f);
            Assert.IsFalse(module.BeaconClaimed);
            Assert.IsFalse(zone.gameObject.activeSelf, "The extraction zone stays hidden while a beacon is open.");
        }

        [Test]
        public void HeldPhase_ReadsClearHostiles_AndItsClearOpensTheLullAndItsBeacon()
        {
            var (module, director, _, beacon, svc, ctx) = Build(NewGO("Hero").AddComponent<Ship>());
            var phase = new SectorPhase { seconds = 40f, waveEvery = 20f, sendsWaves = true };
            director.Configure(new[] { phase, phase }, lullSeconds: 16f);
            director.BeginSchedule(0f);
            Run(module.Setup(ctx));
            director.WaveDue(0f);
            director.Arrived(0f);
            director.Observe(0f, 1);
            director.Advance(10f, 1);
            director.Observe(10f, 1);
            var progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(PhaseCaption.NextWave, progress.Caption);
            Assert.AreEqual(10f, progress.SecondsLeft, .001f, "The clock counts down to the next wave.");

            director.Advance(20f, 1);
            director.WaveDue(20f);
            director.Arrived(20f);
            director.Observe(20f, 1);
            director.Advance(45f, 1);
            director.Observe(45f, 1);
            module.Tick();
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.IsTrue(director.HoldsForClear);
            Assert.AreEqual(PhaseCaption.ClearHostiles, progress.Caption);
            Assert.AreEqual(0f, progress.SecondsLeft);
            Assert.AreEqual("CLEAR HOSTILES", svc.SpineTracker.CurrentStatusLine);
            Assert.IsFalse(beacon.gameObject.activeSelf, "A held phase opens no beacon.");

            director.Advance(50f, 0);
            director.Observe(50f, 0);
            module.Tick();
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(PhaseCaption.Lull, progress.Caption);
            Assert.AreEqual(16f, progress.SecondsLeft, .001f);
            Assert.IsTrue(beacon.gameObject.activeSelf, "The clear starts the lull and opens its beacon.");

            director.Advance(75.99f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf);
            director.Advance(76f);
            module.Tick();
            Assert.IsFalse(beacon.gameObject.activeSelf, "Grace runs from the next phase's opening.");
        }

        [Test]
        public void Beacon_StaysThroughTheLull_AndClosesWhenItsGraceRunsOut()
        {
            var (module, director, _, beacon, svc, ctx) = Build(NewGO("Hero").AddComponent<Ship>());
            Run(module.Setup(ctx));
            director.Advance(32.5f);
            module.Tick();

            director.Advance(44f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf, "The lull keeps it.");

            director.Advance(54.5f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf, "Still inside the grace of the next phase.");

            director.Advance(55.5f);
            module.Tick();
            Assert.IsFalse(beacon.gameObject.activeSelf);
            Assert.IsNull(svc.SpineTarget);
            Assert.IsFalse(module.BeaconClaimed);
        }

        [Test]
        public void Beacon_GraceFillDrainsAcrossTheGrace_AndExpiringStartsThreeSecondsBeforeItCloses()
        {
            var (module, director, _, beacon, svc, ctx) = Build(NewGO("Hero").AddComponent<Ship>());
            Run(module.Setup(ctx));

            director.Advance(32.5f);
            module.Tick();
            var progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(1f, progress.BeaconFill);
            Assert.IsFalse(progress.BeaconExpiring);

            director.Advance(44f);
            module.Tick();
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(1f, progress.BeaconFill);
            Assert.IsFalse(progress.BeaconExpiring);

            director.Advance(47.5f);
            module.Tick();
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(0.75f, progress.BeaconFill, 1e-4f);
            Assert.IsFalse(progress.BeaconExpiring);

            director.Advance(51.999f);
            module.Tick();
            Assert.IsFalse(svc.SpineTracker.PhaseProgress.Value.BeaconExpiring);

            director.Advance(52f);
            module.Tick();
            Assert.IsTrue(svc.SpineTracker.PhaseProgress.Value.BeaconExpiring);

            director.Advance(54.5f);
            module.Tick();
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(0.05f, progress.BeaconFill, 1e-4f);
            Assert.IsTrue(progress.BeaconExpiring);

            director.Advance(55.5f);
            module.Tick();
            Assert.IsFalse(beacon.gameObject.activeSelf);
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.IsFalse(progress.BeaconExpiring);
            Assert.AreEqual(1f, progress.BeaconFill);
        }

        [Test]
        public void OpeningLull_OpensNoBeacon()
        {
            var (module, director, _, beacon, svc, ctx) = Build(NewGO("Hero").AddComponent<Ship>(), openingLull: 5f);
            Run(module.Setup(ctx));

            director.Advance(2f);
            module.Tick();

            Assert.IsFalse(beacon.gameObject.activeSelf);
            Assert.IsNull(svc.SpineTarget);
        }

        [Test]
        public void TheNextBeacon_ReplacesAnUnclaimedOne()
        {
            var hero = NewGO("Hero").AddComponent<Ship>();
            var (module, director, _, beacon, _, ctx) = Build(hero, grace: 999f, phaseCount: 3);
            Run(module.Setup(ctx));
            director.Advance(42.5f);
            module.Tick();

            director.Advance(60f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf);

            hero.transform.position = new Vector3(300f, 0f, 0f);
            director.Advance(87.5f);
            module.Tick();

            Assert.IsTrue(beacon.gameObject.activeSelf);
            Assert.AreEqual(150f, PlaneDistance(beacon.transform, hero.transform), 0.01f,
                "The new lull's beacon is placed afresh.");
            Assert.IsFalse(module.BeaconClaimed);
        }

        [Test]
        public void ClosingLull_OpensABeacon_ThatStaysIntoTheElite()
        {
            var elite = NewGO("Elite").AddComponent<EliteEncounter>();
            var (module, director, _, beacon, svc, ctx) = Build(NewGO("Hero").AddComponent<Ship>(), elite: elite);
            Run(module.Setup(ctx));

            director.Advance(84.5f);
            module.Tick();
            Assert.IsFalse(beacon.gameObject.activeSelf, "The closing beacon waits for its lull.");

            director.Advance(85.5f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf, "The closing lull opens its beacon.");

            director.Advance(87f);
            module.Tick();
            Assert.IsTrue(director.Phase.Closing);
            Assert.IsTrue(beacon.gameObject.activeSelf, "The closing lull keeps it.");
            Assert.AreEqual("ELITE IN 0:03", svc.SpineTracker.CurrentStatusLine);
            var progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(1, progress.Index, "The closing lull is still the last phase.");
            Assert.AreEqual(PhaseCaption.EliteIn, progress.Caption);
            Assert.AreEqual(3f, progress.SecondsLeft, 1e-4f);
            Assert.IsTrue(progress.Elite, "The sector ends at an elite.");

            director.Advance(90f);
            module.Tick();
            Assert.IsTrue(director.Phase.Done);
            Assert.IsTrue(beacon.gameObject.activeSelf, "The beacon outlives the table by its grace.");
            Assert.AreEqual(1f, svc.SpineTracker.PhaseProgress.Value.BeaconFill, 1e-4f);

            director.Advance(97f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf);
            progress = svc.SpineTracker.PhaseProgress.Value;
            Assert.AreEqual(0.3f, progress.BeaconFill, 1e-4f);
            Assert.IsTrue(progress.BeaconExpiring);

            director.Advance(100f);
            module.Tick();
            Assert.IsFalse(beacon.gameObject.activeSelf, "The grace into the elite closes it.");
            Assert.IsFalse(module.BeaconClaimed);
        }

        [Test]
        public void TableDone_ClosesTheBeacon_AndLeavesExtractionTargeted()
        {
            var (module, director, zone, beacon, svc, ctx) = Build(NewGO("Hero").AddComponent<Ship>(), grace: 999f);
            Run(module.Setup(ctx));
            director.Advance(42.5f);
            module.Tick();
            Assert.IsTrue(beacon.gameObject.activeSelf);

            director.Advance(85f);
            svc.Tick(0.1f);
            module.Tick();

            Assert.AreEqual(PhaseSpineModule.StepExtract, svc.SpineStep);
            Assert.IsFalse(beacon.gameObject.activeSelf);
            Assert.AreEqual(zone.transform, svc.SpineTarget, "The beacon clears only its own marker.");
        }

        [Test]
        public void WithoutAHero_NoBeaconOpens()
        {
            var (module, director, _, beacon, svc, ctx) = Build();
            Run(module.Setup(ctx));

            director.Advance(41.5f);
            module.Tick();

            Assert.IsFalse(beacon.gameObject.activeSelf);
            Assert.IsNull(svc.SpineTarget);
        }

        [Test]
        public void Teardown_ClosesTheSpine()
        {
            var (module, _, _, _, svc, ctx) = Build();
            Run(module.Setup(ctx));

            Run(module.Teardown(ctx));

            Assert.IsNull(svc.SpineTracker);
        }

        [Test]
        public void Setup_WithoutItsDirectorOrZone_Throws()
        {
            var (module, director, _, beacon, _, ctx) = Build();
            module.Bind(director, null, beacon);

            Assert.Throws<InvalidOperationException>(() => Run(module.Setup(ctx)));
        }

        [Test]
        public void Setup_WithoutItsBeaconZone_Throws()
        {
            var (module, director, zone, _, _, ctx) = Build();
            module.Bind(director, zone, null);

            Assert.Throws<InvalidOperationException>(() => Run(module.Setup(ctx)));
        }
    }
}
