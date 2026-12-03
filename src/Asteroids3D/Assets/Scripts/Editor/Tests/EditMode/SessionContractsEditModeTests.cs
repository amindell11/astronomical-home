using Game;
using Substrate.Sectors;
using Substrate.Services.Locales;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Substrate.Sectors.Elements.Phases;
using System.Collections.Generic;
using Tests.EditMode.Sectors;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    [Category("Bootstrap")]
    public class SessionContractsEditModeTests
    {
        private const string ArenaPath = "Assets/Prefabs/Sectors/ArenaSector.prefab";

        private readonly List<Object> trash = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        // A throw at construction precedes the session scene, so edit mode can host it.
        private void Construct(bool presentation, params RunSector[] sectors)
        {
            var owner = new GameObject("Session owner");
            trash.Add(owner);
            var run = SectorRun.Create(sectors);
            run.name = "TestRun";
            trash.Add(run);
            _ = new Session(new SessionProfile { run = run, presentation = presentation }, owner,
                owner.AddComponent<UnitService>(), owner.AddComponent<ObjectiveService>());
        }

        // A copy of the shipped first run sector flying its own copy of the first pacing, so a test never edits an asset.
        private RunSector Scratch(System.Action<PacingBlock> edit = null, Sector layout = null)
        {
            var block = ScratchDeals.ShippedRun().Sectors[0].PacingAt(0).block.Copy();
            edit?.Invoke(block);
            return ScratchDeals.RunSector(trash, "ScratchSector", layout, first: ScratchDeals.Pacing(trash, block));
        }

        [Test]
        public void ISector_DeclaresItsLifecycleMembers()
        {
            foreach (var name in new[] { "Initialize", "Setup", "Teardown" })
                Assert.IsNotNull(typeof(ISector).GetMethod(name), $"ISector must declare {name}");
        }

        [TestCase(true)]
        [TestCase(false)]
        public void Session_RefusesARunWithAnEmptyEntry(bool presentation)
        {
            Assert.That(() => Construct(presentation, Scratch(), null),
                Throws.InvalidOperationException.With.Message.Contains("Run 'TestRun'").And.Message.Contains("empty entry at 2"));
        }

        [Test]
        public void Session_RefusesARunSectorWithNoSkies()
        {
            var sector = Scratch();
            sector.Set(sector.Layout, sector.Faction, new LocaleSky[0], sector.PacingAt(0), sector.PacingAt(1), sector.PacingAt(2));
            Assert.That(() => Construct(true, sector),
                Throws.InvalidOperationException.With.Message.Contains("ScratchSector").And.Message.Contains("lists no skies"));
        }

        [TestCase("elite", "EliteEncounter")]
        [TestCase("phases", "WaveDirector")]
        [TestCase("field", "asteroid field")]
        public void Session_RefusesAPacingMissingAValueItsLayoutReads(string value, string reader)
        {
            var sector = Scratch(block =>
            {
                switch (value)
                {
                    case "elite": block.elite = null; break;
                    case "phases": block.phases = System.Array.Empty<SectorPhase>(); break;
                    case "field": block.field = null; break;
                }
            });
            Assert.That(() => Construct(false, sector),
                Throws.InvalidOperationException.With.Message.Contains("'ScratchSector' at position 1").And.Message.Contains(reader));
        }

        [Test]
        public void Session_RefusesAPhaseWhoseMinionRangeRunsBackwards()
        {
            var sector = Scratch(block =>
            {
                var phases = (SectorPhase[])block.phases.Clone();
                phases[0].sendsWaves = true;
                phases[0].fewestMinions = 3;
                phases[0].mostMinions = 1;
                block.phases = phases;
            });
            Assert.That(() => Construct(false, sector),
                Throws.InvalidOperationException.With.Message.Contains("'ScratchSector' at position 1").And.Message.Contains("phase 0"));
        }

        [Test]
        public void Session_RefusesAFieldPresetInThePacing_WhoseLayoutsFieldNamesItsOwn()
        {
            var sector = Scratch(layout: AssetDatabase.LoadAssetAtPath<Sector>(ArenaPath));
            Assert.That(() => Construct(false, sector),
                Throws.InvalidOperationException.With.Message.Contains("'ScratchSector' at position 1").And.Message.Contains("names its own preset"));
        }

        [Test]
        public void SectorResult_Extracted_IsSuccess()
        {
            var result = SectorResult.Extracted(90f);
            Assert.IsTrue(result.Success);
            Assert.IsNull(result.FailReason);
            Assert.AreEqual(90f, result.DepartureHeading);
        }

        [Test]
        public void SectorResult_Failed_HasReason()
        {
            var result = SectorResult.Failed("hull breach");
            Assert.IsFalse(result.Success);
            Assert.AreEqual("hull breach", result.FailReason);
        }

        [Test]
        public void Session_HoldsNoSceneIdentityContainerOrRig()
        {
            var type = typeof(Session);
            Assert.IsFalse(typeof(MonoBehaviour).IsAssignableFrom(type),
                "Session is a plain object, not a scene component");
            Assert.IsNull(type.GetProperty("Services"),
                "the services are named one by one — a session holds no service container");
            Assert.IsNull(type.GetProperty("Rig"),
                "the player is the host's, not the session's — a session holds no rig");
        }

        [Test]
        public void Session_TakesOnlyItsSubstrateAtConstruction()
        {
            var constructors = typeof(Session).GetConstructors();
            Assert.AreEqual(1, constructors.Length, "Session has a single composition root");
            Assert.AreEqual(4, constructors[0].GetParameters().Length,
                "Session(profile, root, units, objectives) — no rig, no policy");

            Assert.IsNull(typeof(Session).GetProperty("OnSectorComplete"),
                "the sector-complete hook rides the load call, not a settable property");
            Assert.IsNull(typeof(Session).GetProperty("OnPlayerDeath"),
                "the player-death hook belongs to the player rig, not the session");
        }

        [Test]
        public void PlayerRig_DeclaresNoRestartEvent()
        {
            Assert.IsNull(typeof(PlayerRig).GetEvent("RestartRequested"),
                "PlayerRig must not declare a RestartRequested event");
        }
    }
}
