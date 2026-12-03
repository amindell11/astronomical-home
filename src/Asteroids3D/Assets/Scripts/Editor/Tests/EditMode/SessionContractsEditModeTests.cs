using Game;
using Substrate.Sectors;
using Substrate.Services.Locales;
using Substrate.Services.Objectives;
using Substrate.Services.Units;
using Substrate.Sessions;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;
using Substrate.Sectors.Elements;
using System.Collections.Generic;
using System.Linq;
using Tests.EditMode.Sectors;
using Object = UnityEngine.Object;

namespace Tests.EditMode
{
    [Category("Bootstrap")]
    public class SessionContractsEditModeTests
    {

        private readonly List<Object> trash = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var item in trash)
                if (item) Object.DestroyImmediate(item);
            trash.Clear();
        }

        // A throw at construction precedes the session scene, so edit mode can host it.
        private void Construct(bool presentation, params Sector[] sectors)
        {
            var owner = new GameObject("Session owner");
            trash.Add(owner);
            var run = SectorRun.Create(sectors);
            run.name = "TestRun";
            trash.Add(run);
            _ = new Session(new SessionProfile { run = run, presentation = presentation }, owner,
                owner.AddComponent<UnitService>(), owner.AddComponent<ObjectiveService>());
        }

        // A copy of the shipped first run sector, its parts' settings included, so a test never edits an asset.
        private Sector Scratch() => ScratchDeals.RunSector(trash, "ScratchSector");

        private static void Edit<T>(Sector sector, string field, System.Action<SerializedProperty> edit) where T : Component
        {
            using var serialized = new SerializedObject(sector.GetComponentsInChildren<T>(true).Single());
            edit(serialized.FindProperty(field));
            serialized.ApplyModifiedPropertiesWithoutUndo();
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
        public void Session_RefusesARunSectorWithNoLocales()
        {
            var sector = Scratch();
            sector.SetIdentity(sector.Faction, sector.StationDress, new LocaleSky[0]);
            Assert.That(() => Construct(true, sector),
                Throws.InvalidOperationException.With.Message.Contains("ScratchSector").And.Message.Contains("lists no locales"));
        }

        [TestCase("elite", "EliteEncounter")]
        [TestCase("phases", "WaveDirector")]
        [TestCase("field", "asteroid field")]
        public void Session_RefusesASectorWhosePartMissesAValueItReads(string value, string reader)
        {
            var sector = Scratch();
            switch (value)
            {
                case "elite": Edit<WaveDirector>(sector, "eliteProfile", p => p.objectReferenceValue = null); break;
                case "phases": Edit<WaveDirector>(sector, "phases", p => p.arraySize = 0); break;
                case "field": Edit<AsteroidFieldSpawner>(sector, "preset", p => p.objectReferenceValue = null); break;
            }
            Assert.That(() => Construct(false, sector),
                Throws.InvalidOperationException.With.Message.Contains("'ScratchSector' at position 1").And.Message.Contains(reader));
        }

        [Test]
        public void Session_RefusesAPhaseWhoseMinionRangeRunsBackwards()
        {
            var sector = Scratch();
            Edit<WaveDirector>(sector, "phases", phases =>
            {
                var first = phases.GetArrayElementAtIndex(0);
                first.FindPropertyRelative("sendsWaves").boolValue = true;
                first.FindPropertyRelative("fewestMinions").intValue = 3;
                first.FindPropertyRelative("mostMinions").intValue = 1;
            });
            Assert.That(() => Construct(false, sector),
                Throws.InvalidOperationException.With.Message.Contains("'ScratchSector' at position 1").And.Message.Contains("phase 0"));
        }

        [Test]
        public void Session_RefusesASpawnerPreset_WhoseFieldNamesItsOwn()
        {
            var sector = Scratch();
            var field = sector.GetComponentInChildren<Asteroids.Fields.AsteroidField>(true);
            Edit<AsteroidFieldSpawner>(sector, "preset",
                preset => field.settings = (Asteroids.Fields.AsteroidFieldSettings)preset.objectReferenceValue);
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
