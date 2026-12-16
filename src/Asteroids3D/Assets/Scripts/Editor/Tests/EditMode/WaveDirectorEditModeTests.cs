using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Phases;
using Substrate.Sectors.Factions;
using UnityEngine;
using Object = UnityEngine.Object;
using Tests.EditMode.Sectors;

namespace Tests.EditMode
{
    /// <summary>
    /// The wave director over a phase table with injected time: what it sends and when, how a clear and a hold move
    /// its lulls, the window stations read, and the sectors it refuses when they are dealt.
    /// </summary>
    [TestFixture]
    [Category("Sectors")]
    public class WaveDirectorEditModeTests
    {
        private const float Lull = 5f;
        private const float WaveEvery = 20f;
        private const int OpenMinions = 2;
        private const int LateMinions = 5;

        private SectorPhase[] _phases;

        private GameObject _go;
        private WaveDirector _director;
        private readonly List<Object> _trash = new();

        [SetUp]
        public void SetUp()
        {
            _phases = new[]
            {
                new SectorPhase
                {
                    seconds = 40f, waveEvery = WaveEvery, sendsWaves = true,
                    fewestMinions = OpenMinions, mostMinions = OpenMinions,
                },
                new SectorPhase
                {
                    seconds = 40f, waveEvery = WaveEvery, sendsWaves = true,
                    fewestMinions = LateMinions, mostMinions = LateMinions,
                },
            };

            _go = new GameObject("WaveDirector");
            _director = _go.AddComponent<WaveDirector>();
            _director.Configure(_phases, Lull);
            _director.BeginSchedule(0f);
        }

        [TearDown]
        public void TearDown()
        {
            if (_go) Object.DestroyImmediate(_go);
            foreach (var item in _trash)
                if (item) Object.DestroyImmediate(item);
            _trash.Clear();
        }

        [Test]
        public void Opening_FiresOncePerPhase_AndNeverInALullOrOnceDone()
        {
            _director.Configure(_phases, Lull, openingLullSeconds: 5f);
            _director.BeginSchedule(0f);

            _director.Advance(4.9f);
            Assert.IsTrue(_director.Phase.InOpeningLull);
            Assert.IsNull(_director.WaveDue(4.9f), "The opening lull sends nothing, whatever is due.");

            _director.Advance(5f);
            Assert.AreEqual(OpenMinions, _director.WaveDue(5f), "Phase one opens as the opening lull ends.");
            Assert.IsFalse(_director.OpensPhase(), "A phase opens once.");
            Assert.AreEqual(OpenMinions, _director.WaveDue(5f), "A due wave stays whole until it arrives.");
            _director.Arrived(5f);

            _director.Advance(47f);
            Assert.IsTrue(_director.Phase.InLull);
            Assert.IsNull(_director.WaveDue(1000f), "A lull sends nothing, whatever is due.");

            _director.Advance(50f);
            Assert.AreEqual(LateMinions, _director.WaveDue(50f), "The next phase opens with its own minion count.");

            _director.Advance(200f);
            Assert.IsTrue(_director.Phase.Done);
            Assert.IsFalse(_director.OpensPhase(), "The done table opens nothing.");
        }

        [Test]
        public void WaveEvery_SendsOnItsBeat()
        {
            _director.Configure(new[]
            {
                new SectorPhase { seconds = 1000f, waveEvery = WaveEvery, sendsWaves = true, fewestMinions = 1, mostMinions = 3 },
            }, Lull);
            _director.BeginSchedule(0f);
            for (var beat = 0f; beat < 1000f; beat += WaveEvery)
            {
                _director.Advance(beat);
                Assert.That(_director.WaveDue(beat), Is.InRange(1, 3), $"The beat at {beat} s draws from the phase's range.");
                _director.Arrived(beat);
                Assert.IsNull(_director.WaveDue(beat + WaveEvery - .1f), "The next beat has not arrived.");
            }
        }

        [Test]
        public void RegroupedMinions_FillTheSentWavesPlacesFirst_AndTheRestWait()
        {
            Assert.AreEqual(0, WaveDirector.Rejoined(2, 3), "Two held minions both fit a wave of three.");
            Assert.AreEqual(1, WaveDirector.Rejoined(3, 2), "A wave of two takes two of three held minions.");
            Assert.AreEqual(2, WaveDirector.Rejoined(2, 0), "A wave with no minion room takes none.");
        }

        [Test]
        public void DroppedWave_IsNotHeld_AndTheNextComesOnTheBeat()
        {
            _director.Configure(_phases, Lull, rivalCap: 1, minionCap: 3);
            _director.BeginSchedule(0f);
            _director.Advance(0f);
            var minions = _director.WaveDue(0f);
            Assert.IsFalse(_director.RivalRoom(1), "A live rival fills a rival cap of 1.");
            Assert.AreEqual(OpenMinions, _director.MinionRoom(minions.Value, 1), "Minions that fit arrive whole.");
            Assert.AreEqual(1, _director.MinionRoom(minions.Value, 2), "A wave is trimmed to the room left.");
            Assert.AreEqual(0, _director.MinionRoom(minions.Value, 3), "Three live minions fill a minion cap of 3.");

            _director.Arrived(0f);
            Assert.IsNull(_director.WaveDue(0f), "A dropped wave is not held.");
            Assert.IsNull(_director.WaveDue(WaveEvery - .1f), "Nothing is due again until the next beat.");
            Assert.AreEqual(OpenMinions, _director.WaveDue(WaveEvery), "The next wave comes on the beat.");
        }

        [Test]
        public void LastWaveOut_HoldsThePhaseWhileEnemiesLive_ThenTheClearStartsAFullLull()
        {
            _director.Configure(_phases, 16f);
            _director.BeginSchedule(0f);
            OpenAndArrive(0f);
            OpenAndArrive(WaveEvery);
            _director.Observe(WaveEvery, 3);

            _director.Advance(50f, 3);
            _director.Observe(50f, 3);
            Assert.AreEqual(0, _director.Phase.Index);
            Assert.IsFalse(_director.Phase.InLull, "Enemies alive past the authored end hold the phase.");
            Assert.IsTrue(_director.HoldsForClear);
            Assert.IsFalse(_director.InLullWindow(10f));
            Assert.IsNull(_director.WaveDue(50f), "A held phase sends no more waves.");
            Assert.AreEqual(0f, _director.NextWaveSeconds, 1e-4f);
            Assert.IsTrue(_director.WaveAhead, "A later phase still sends waves.");

            _director.Advance(55f, 0);
            _director.Observe(55f, 0);
            Assert.IsTrue(_director.Phase.InLull, "The clear starts the lull.");
            Assert.AreEqual(1, _director.Phase.Index);
            Assert.AreEqual(16f, _director.Phase.SecondsLeft, 1e-4f);
            Assert.IsFalse(_director.HoldsForClear);
            Assert.IsTrue(_director.InLullWindow(10f));
        }

        [Test]
        public void LastWaveOut_AndAClearBeforeTheAuthoredEnd_StartsAFullLullAtTheClear()
        {
            _director.Configure(_phases, 16f);
            _director.BeginSchedule(0f);
            OpenAndArrive(0f);
            OpenAndArrive(WaveEvery);
            _director.Observe(WaveEvery, 3);

            _director.Advance(25f, 0);
            Assert.IsTrue(_director.Phase.InLull);
            Assert.AreEqual(1, _director.Phase.Index);
            Assert.AreEqual(16f, _director.Phase.SecondsLeft, 1e-4f, "The lull runs flat, not clamped to the authored end.");

            _director.Advance(41f, 0);
            Assert.IsFalse(_director.Phase.InLull);
            Assert.AreEqual(1, _director.Phase.Index);
            Assert.AreEqual(LateMinions, _director.WaveDue(41f), "The next phase opens as the lull ends.");
        }

        [Test]
        public void PhaseThatSendsNoWaves_StaysTimed()
        {
            _director.Configure(new[]
            {
                new SectorPhase { seconds = 40f, waveEvery = WaveEvery, sendsWaves = false },
                _phases[1],
            }, 16f);
            _director.BeginSchedule(0f);
            _director.Advance(0f, 0);
            Assert.IsNull(_director.WaveDue(0f));
            _director.Observe(0f, 0);

            _director.Advance(10f, 0);
            _director.Observe(10f, 0);
            Assert.IsFalse(_director.Phase.InLull, "An empty field does not end a phase that sends no waves.");
            Assert.AreEqual(30f, _director.Phase.SecondsLeft, 1e-4f);

            _director.Advance(40f, 0);
            Assert.IsTrue(_director.Phase.InLull);
            Assert.AreEqual(1, _director.Phase.Index);
            Assert.AreEqual(16f, _director.Phase.SecondsLeft, 1e-4f);
        }

        [TestCase(1f, 13f, 33f)]
        [TestCase(10f, 20f, 40f)]
        [TestCase(19f, 25f, 45f)]
        [TestCase(20f, 26f, 46f)]
        public void Clear_BoundsTheNextWaveAndRetimesTheRemainingPhase(float clearAt, float waveAt, float phaseEnd)
        {
            _director.Configure(_phases, 12f);
            _director.BeginSchedule(0f);
            OpenAndArrive(0f);
            _director.Observe(0f, 1);

            _director.Advance(clearAt, 0);
            _director.Observe(clearAt, 0);
            Assert.IsFalse(_director.Phase.InLull, "A clear with a wave still to come starts no lull.");
            Assert.AreEqual(waveAt - clearAt, _director.NextWaveSeconds, .001f);
            Assert.AreEqual(phaseEnd - clearAt, _director.Phase.SecondsLeft, .001f);
            Assert.IsNull(_director.WaveDue(waveAt - .01f));
            _director.Advance(waveAt, 0);
            Assert.AreEqual(OpenMinions, _director.WaveDue(waveAt));
            _director.Arrived(waveAt);
            _director.Observe(waveAt, 1);
            _director.Advance(phaseEnd, 1);
            Assert.IsTrue(_director.HoldsForClear, "The last wave is out and an enemy lives.");
            _director.Observe(phaseEnd, 1);
            _director.Advance(phaseEnd + 3f, 0);
            Assert.IsTrue(_director.Phase.InLull);
            Assert.AreEqual(12f, _director.Phase.SecondsLeft, .001f);
        }

        [Test]
        public void InLullWindow_CoversAFollowingLullAndItsGrace()
        {
            _director.Configure(_phases, Lull, openingLullSeconds: 5f);
            _director.BeginSchedule(0f);
            Assert.IsFalse(_director.ClosingLull);

            _director.Advance(1f);
            _director.Observe(1f, 0);
            Assert.IsTrue(_director.Phase.InOpeningLull);
            Assert.IsFalse(_director.InLullWindow(10f), "The opening lull stays dark.");
            Assert.AreEqual(0f, _director.LullWindowSecondsLeft(10f));

            _director.Advance(5f);
            _director.Observe(5f, 1);
            Assert.AreEqual(0, _director.Phase.Index);
            Assert.IsFalse(_director.Phase.InLull);
            Assert.IsFalse(_director.InLullWindow(10f), "The first phase's first seconds stay dark.");
            Assert.AreEqual(0f, _director.LullWindowSecondsLeft(10f));

            _director.Advance(46f);
            _director.Observe(46f, 1);
            Assert.IsTrue(_director.Phase.InLull);
            Assert.IsFalse(_director.Phase.InOpeningLull);
            Assert.IsTrue(_director.InLullWindow(10f), "A lull after a phase is a lull window.");
            Assert.AreEqual(14f, _director.LullWindowSecondsLeft(10f), 1e-4f, "The rest of the lull, then the grace.");

            _director.Advance(50f);
            _director.Observe(50f, 1);
            Assert.IsFalse(_director.Phase.InLull);
            Assert.AreEqual(1, _director.Phase.Index);
            Assert.IsTrue(_director.InLullWindow(10f), "The grace into the next phase.");
            Assert.AreEqual(10f, _director.LullWindowSecondsLeft(10f), 1e-4f);

            _director.Advance(60f);
            _director.Observe(60f, 1);
            Assert.AreEqual(10f, _director.Phase.ElapsedSeconds, 1e-4f);
            Assert.IsFalse(_director.InLullWindow(10f), "The grace has run out.");
            Assert.AreEqual(0f, _director.LullWindowSecondsLeft(10f), 1e-4f);
        }

        [Test]
        public void ClosingLull_SendsNothing_AndItsGraceRunsIntoTheElite()
        {
            var elite = _go.AddComponent<EliteEncounter>();
            _director.Configure(_phases, Lull, elite: elite);
            _director.BeginSchedule(0f);
            Assert.IsTrue(_director.ClosingLull);
            OpenAndArrive(45f);
            OpenAndArrive(45f + WaveEvery);
            _director.Observe(45f + WaveEvery, 2);

            _director.Advance(88f, 2);
            Assert.IsTrue(_director.HoldsForClear, "The last phase waits for its clear.");
            Assert.IsFalse(_director.Phase.Closing);

            _director.Advance(90f, 0);
            _director.Observe(90f, 0);
            Assert.IsTrue(_director.Phase.Closing);
            Assert.IsTrue(_director.Phase.InLull);
            Assert.AreEqual(1, _director.Phase.Index);
            Assert.AreEqual(Lull, _director.Phase.SecondsLeft, 1e-4f, "The clear starts a full closing lull.");
            Assert.IsNull(_director.WaveDue(90f), "The closing lull sends nothing.");
            Assert.IsFalse(_director.WaveAhead, "No wave follows the closing lull.");
            Assert.AreEqual(0f, _director.NextWaveSeconds, 1e-4f);
            Assert.IsTrue(_director.InLullWindow(10f));

            _director.Advance(95f);
            _director.Observe(95f, 0);
            Assert.IsTrue(_director.Phase.Done);
            Assert.IsNull(_director.WaveDue(500f), "A finished table sends nothing before its elite calls.");
            Assert.IsTrue(_director.InLullWindow(10f), "The grace after the closing lull.");

            _director.Advance(105f);
            _director.Observe(105f, 0);
            Assert.IsFalse(_director.InLullWindow(10f));
        }

        [Test]
        public void CheckDealt_RefusesABadTableCapOrFaction_AndAllowsAQuietPhase()
        {
            var wired = _go.AddComponent<SectorFaction>();
            var whole = CompleteFaction("Shoal");
            var pilotless = CompleteFaction("Veil");
            pilotless.minion.pilot = null;
            var quiet = new[] { new SectorPhase { sendsWaves = false } };
            var backwards = new[] { new SectorPhase { sendsWaves = true, fewestMinions = 3, mostMinions = 1 } };

            void Check(Faction side, SectorFaction faction, SectorPhase[] phases, int rivalCap = 1, int minionCap = 4)
            {
                _director.Configure(phases, Lull, faction: faction, rivalCap: rivalCap, minionCap: minionCap);
                _director.CheckDealt(ScratchDeals.Dealt(_trash, side));
            }
            void Refuses(string fault, TestDelegate check) =>
                StringAssert.Contains(fault, Assert.Throws<System.InvalidOperationException>(check, fault).Message);

            Assert.DoesNotThrow(() => Check(whole, wired, quiet), "A phase may send no waves.");
            Refuses("needs its faction", () => Check(whole, null, quiet));
            Refuses("minion pilot", () => Check(pilotless, wired, quiet));
            Refuses("rival cap", () => Check(whole, wired, quiet, rivalCap: 0));
            Refuses("minion cap", () => Check(whole, wired, quiet, minionCap: -1));
            Refuses("phase 0", () => Check(whole, wired, backwards));
        }

        [Test]
        public void Threat_ReadsOffTheDealtSectorAndItsSectorPrefabAsset_BeforeItLoads()
        {
            foreach (var dealt in ScratchDeals.ShippedRun().InOrder())
            {
                var faction = dealt.Faction;
                var threat = dealt.Layout.Module<PhaseSpineModule>().Threat(dealt);

                CollectionAssert.AreEquivalent(
                    new[] { faction.Rival.ship, faction.Minion.ship, faction.EliteShip }.Distinct(), threat.Ships,
                    "Each chassis the sector sends is listed once.");
                CollectionAssert.AreEquivalent(faction.waves.SelectMany(wave => wave.minions.Append(wave.rival))
                    .Select(entry => entry.kit).Append(faction.Rival.kit).Append(faction.Minion.kit).Distinct(),
                    threat.Weapons, "Each kit the sector sends is listed once.");
            }
        }

        private void OpenAndArrive(float now)
        {
            _director.Advance(now);
            Assert.IsNotNull(_director.WaveDue(now));
            _director.Arrived(now);
        }

        private Faction CompleteFaction(string factionName)
        {
            var faction = ScriptableObject.CreateInstance<Faction>();
            faction.name = factionName;
            var ship = new GameObject("Valis").AddComponent<Ship>();
            ship.transform.SetParent(_go.transform);
            var kit = _go.AddComponent<PoolWeapon>();
            var pilot = new GameObject("Pilot").AddComponent<StubFlight>();
            pilot.transform.SetParent(_go.transform);
            faction.signature = new FactionShip { ship = ship, kit = kit, pilot = pilot };
            faction.minion = new FactionMinion
            {
                ship = ship, kit = kit, pilot = pilot,
            };
            _trash.Add(faction);
            return faction;
        }

        private sealed class PoolWeapon : WeaponComponent
        {
            public override Combat.Projectiles.ProjectileBase Fire(UnityEngine.Vector3 targetPoint, Substrate.Services.Projectiles.IProjectileService projectiles) => null;
        }

        private sealed class StubFlight : Flight
        {
            public override void Initialize(in ShipControl control) { }
        }
    }
}
