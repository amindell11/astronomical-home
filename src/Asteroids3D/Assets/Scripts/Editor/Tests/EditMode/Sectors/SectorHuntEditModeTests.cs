using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Ships;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using UnityEditor;
using UnityEngine;
using Game.Preview;
using Substrate.Sessions;

namespace Tests.EditMode.Sectors
{
    /// <summary>The hunt's search clock with injected time, and the wave director holding its opening lull through the gap after it: with no patrol seeing, the clock sounds the alarm itself, and phase one opens when the gap ends, keeping index 0, then the table runs as authored. A guided-opening hunt runs no clock and sounds when the first pick closes. A patrol's route passes beside the start on its own side. The trial positions ask for no patrol, then two, flying the minion rank, and the fixtures opt out.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class SectorHuntEditModeTests
    {
        private const float SearchSeconds = 45f;
        private const float AlarmGrace = 5f;
        private const float OpeningLull = 5f;
        private const float Lull = 12f;

        private readonly List<Object> created = new();
        private readonly List<(int sector, HuntAlarmReason reason, Ship caller)> alarms = new();
        private SectorHunt hunt;
        private WaveDirector director;

        private static SectorPhase[] Phases() => new[]
        {
            new SectorPhase { seconds = 40f },
            new SectorPhase { seconds = 30f },
        };

        [SetUp]
        public void SetUp() => Build(holdsForModPick: false);

        private void Build(bool holdsForModPick)
        {
            var feel = Track(ScriptableObject.CreateInstance<HuntFeelProfile>());
            feel.alarmGraceSeconds = AlarmGrace;
            hunt = Track(new GameObject("Hunt")).AddComponent<SectorHunt>();
            hunt.Configure(feel, null, 0f, searchSeconds: SearchSeconds, holdsForModPick: holdsForModPick);
            var hero = Track(new GameObject("Hero")).AddComponent<Ship>();
            var dealt = ScratchDeals.Shipped(2).Restaged(ScratchDeals.BareLayout(created));
            Drive(hunt.Build(new SectorBuildContext(null, null, true, null, default, hero: hero, dealt: dealt)));
            hunt.AlarmRaised += (sector, reason, caller) => alarms.Add((sector, reason, caller));

            director = Track(new GameObject("WaveDirector")).AddComponent<WaveDirector>();
            director.Configure(Phases(), Lull, openingLullSeconds: OpeningLull, hunt: hunt);
            director.BeginSchedule(0f);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var item in created)
                if (item) Object.DestroyImmediate(item);
            created.Clear();
            alarms.Clear();
        }

        [Test]
        public void SearchClock_SoundsTheAlarm_WithTheSectorIndexAndNoCaller()
        {
            Tick(0f);
            Tick(SearchSeconds - .1f);
            Assert.IsFalse(hunt.Alarmed);
            Assert.AreEqual(.1f, hunt.SearchSecondsLeft, 1e-3f);
            Assert.AreEqual(0f, hunt.SpottedFill, "With no patrol seeing, the meter stays empty.");

            Tick(SearchSeconds);
            Assert.IsTrue(hunt.Alarmed);
            Assert.IsFalse(hunt.Released, "The gap starts at the alarm.");
            Assert.AreEqual(AlarmGrace, hunt.GraceSecondsLeft, 1e-3f);
            Assert.AreEqual(new[] { (2, HuntAlarmReason.SearchClock, (Ship)null) }, alarms);

            Tick(SearchSeconds + AlarmGrace - .1f);
            Assert.IsFalse(hunt.Released);
            Assert.AreEqual(.1f, hunt.GraceSecondsLeft, 1e-3f);

            Tick(SearchSeconds + AlarmGrace);
            Assert.IsTrue(hunt.Released);
            Assert.AreEqual(0f, hunt.GraceSecondsLeft, 1e-4f);
            Tick(SearchSeconds + AlarmGrace + 1f);
            Assert.AreEqual(1, alarms.Count, "The alarm sounds once.");
        }

        [Test]
        public void OpeningHunt_RunsNoClock_AndSoundsWhenThePickCloses()
        {
            Build(holdsForModPick: true);
            Assert.IsTrue(hunt.WaitsForPick);
            Tick(0f);
            Tick(SearchSeconds * 3f);
            Assert.IsFalse(hunt.Alarmed, "With no clock, a player who never docks never starts the waves.");
            Assert.IsTrue(director.Phase.InOpeningLull, "No wave opens before the pick.");

            hunt.PickClosed();
            Assert.IsTrue(hunt.Alarmed);
            Assert.AreEqual(new[] { (2, HuntAlarmReason.PickClosed, (Ship)null) }, alarms);
            Tick(SearchSeconds * 3f + AlarmGrace);
            Assert.IsTrue(hunt.Released, "The gap runs from the pick.");

            hunt.PickClosed();
            Assert.AreEqual(1, alarms.Count, "A later pick sounds nothing more.");
        }

        [Test]
        public void PickClosed_OutsideTheOpening_LeavesTheClockToSound()
        {
            Tick(0f);
            hunt.PickClosed();
            Assert.IsFalse(hunt.WaitsForPick);
            Assert.IsFalse(hunt.Alarmed, "A pick in a later sector sounds nothing.");
            Tick(SearchSeconds);
            Assert.AreEqual(new[] { (2, HuntAlarmReason.SearchClock, (Ship)null) }, alarms);
        }

        [Test]
        public void Director_HoldsTheOpeningLullThroughTheGap_ThenPhaseOneOpensAtTheReleaseAsIndexZero()
        {
            Tick(0f);
            Tick(30f);
            Assert.IsTrue(director.Phase.InOpeningLull, "The hunt outlasts the authored opening lull.");
            Assert.IsFalse(director.OpensPhase());

            Tick(SearchSeconds);
            Assert.IsTrue(hunt.Alarmed);
            Assert.IsFalse(hunt.Released);
            Assert.IsTrue(director.Phase.InOpeningLull, "The opening lull holds through the gap.");
            Assert.IsFalse(director.OpensPhase());

            Tick(SearchSeconds + AlarmGrace);
            Assert.IsTrue(hunt.Released);
            Assert.IsFalse(director.Phase.InLull, "Phase one opens when the gap ends.");
            Assert.AreEqual(0, director.Phase.Index, "The hunt adds no sector phase.");
            Assert.IsTrue(director.OpensPhase());

            Tick(SearchSeconds + AlarmGrace + 39f);
            Assert.AreEqual(0, director.Phase.Index, "Phase one runs its authored length from the release.");
            Tick(SearchSeconds + AlarmGrace + 41f);
            Assert.IsTrue(director.Phase.InLull);
            Assert.AreEqual(1, director.Phase.Index);
        }

        [Test]
        public void Director_FastForwardedPastTheOpening_IsNotPulledBack()
        {
            Tick(0f);
            director.BeginSchedule(-500f);
            director.Advance(0f);
            Tick(1f);
            Assert.IsTrue(director.Phase.Done, "A schedule already past its opening lull runs on.");
        }

        [Test]
        public void PatrolRoute_PassesBesideTheStart_ThenTheCenter_ThenHome_OnEachBearingsOwnSide()
        {
            var start = new Vector2(10f, 0f);
            var center = new Vector2(-5f, 5f);
            var east = PatrolRoute.Waypoints(start, center, start + new Vector2(120f, 0f), 25f);
            Assert.AreEqual(3, east.Length);
            Assert.AreEqual(25f, Vector2.Distance(east[0], start), 1e-4f, "The route passes its distance from the start.");
            Assert.AreEqual(0f, Vector2.Dot(east[0] - start, Vector2.right), 1e-4f, "It passes beside the start, square to the approach.");
            Assert.AreEqual(center, east[1]);
            Assert.AreEqual(start + new Vector2(120f, 0f), east[2], "The route loops back through the spawn point.");

            var west = PatrolRoute.Waypoints(start, center, start - new Vector2(120f, 0f), 25f);
            Assert.AreEqual(50f, Vector2.Distance(east[0], west[0]), 1e-4f, "Patrols on opposite bearings pass on opposite sides.");
        }

        [TestCase(0, 0)]
        [TestCase(1, 2)]
        [TestCase(2, 2)]
        public void TrialSector_HoldsForItsHunt_OfItsPatrolCount_FlyingItsFactionsMinion(int index, int patrols)
        {
            var dealt = AssetDatabase.LoadAssetAtPath<SectorRun>("Assets/Settings/Game/SurvivalTrialRun.asset").InOrder()[index];
            var prefab = dealt.Layout;
            var hunt = prefab.Spawners.OfType<SectorHunt>().Single();
            using var serialized = new SerializedObject(hunt);
            Assert.AreEqual(patrols, serialized.FindProperty("patrols").intValue, "The sector's hunt sets its own patrol count.");
            Assert.IsTrue(serialized.FindProperty("feel").objectReferenceValue, "The hunt reads its feel.");
            Assert.AreSame(prefab.Module<SectorFaction>(), serialized.FindProperty("faction").objectReferenceValue,
                "Patrols fly the sector's faction.");
            Assert.IsTrue(dealt.Faction.Minion.ship, "A patrol flies its faction's minion chassis.");
            Assert.AreNotSame(dealt.Faction.Rival.ship, dealt.Faction.Minion.ship,
                "A patrol flies the minion's own chassis.");
            Assert.IsFalse(dealt.Faction.Minion.ship.Shield, "A minion flies with no shield.");
            Assert.IsNull(serialized.FindProperty("patrolPilot"), "The hunt names no patrol pilot of its own.");
            Assert.IsTrue(serialized.FindProperty("sightWedge").objectReferenceValue, "Patrols draw their sight wedge.");
            Assert.AreSame(hunt, Field(prefab.Spawners.OfType<WaveDirector>().Single(), "hunt"));
            Assert.AreSame(hunt, Field(prefab.GetComponent<PhaseSpineModule>(), "hunt"));
        }

        [TestCase("HudQuietSector")]
        [TestCase("HudExtractionSector")]
        [TestCase("BossSector")]
        [TestCase("EliteSector1")]
        [TestCase("EliteSector2")]
        public void FixtureSector_RunsNoHunt(string sector)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Sector>($"Assets/Prefabs/Sectors/Preview/{sector}.prefab");
            Assert.IsNull(Field(prefab.Spawners.OfType<WaveDirector>().Single(), "hunt"));
            Assert.IsNull(Field(prefab.GetComponent<PhaseSpineModule>(), "hunt"));
            Assert.IsFalse(prefab.GetComponentInChildren<SectorHunt>(true).gameObject.activeSelf);
            using var serialized = new SerializedObject(PreviewHostBootstrap.FixtureSector(sector).Layout.GetComponentInChildren<SectorHunt>(true));
            Assert.AreEqual(0, serialized.FindProperty("patrols").intValue, "Its hunt asks for no patrols.");
        }

        private static Object Field(Object owner, string field)
        {
            using var serialized = new SerializedObject(owner);
            var value = serialized.FindProperty(field).objectReferenceValue;
            return value ? value : null;
        }

        private void Tick(float now)
        {
            hunt.Tick(now);
            director.HoldForHunt(now);
            director.Advance(now);
        }

        private T Track<T>(T item) where T : Object
        {
            created.Add(item);
            return item;
        }

        private static void Drive(IEnumerator routine)
        {
            while (routine.MoveNext()) { }
        }
    }
}
