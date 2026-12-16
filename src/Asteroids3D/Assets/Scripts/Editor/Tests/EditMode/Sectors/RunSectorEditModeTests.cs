using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using Substrate.Sectors.Elements.Elites;
using Substrate.Sectors.Elements.Hunt;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode.Sectors
{
    /// <summary>
    /// What every sector a run flies promises, whichever faction holds it: it deals at any position, its manifest
    /// matches its children, its parts read their own sector, a held hunt has a station to pick at, and it ends at
    /// an elite.
    /// </summary>
    [TestFixture]
    [Category("Sectors")]
    public class RunSectorEditModeTests
    {
        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void EveryRunSector_DealsAtAnyPosition_AndItsManifestMatchesItsChildren(string path)
        {
            var sector = Load(path);
            for (var position = 0; position < SectorRun.MostSectors; position++)
                Assert.DoesNotThrow(() => SectorRun.Stage(sector, position, sector.Locales[0]), $"position {position}");

            var drift = sector.ComputeDrift();
            Assert.AreEqual((0, 0), (drift.UnsyncedChildren, drift.OrphanedEntries),
                "Press Sync on the sector: a placed part outside the manifest never runs.");
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void EveryRunSectorsParts_ReadTheirOwnSector_AndSetUpAfterTheModulesTheyRead(string path)
        {
            var sector = Load(path);
            var modules = sector.Modules.ToList();
            var parts = sector.GetComponentsInChildren<MonoBehaviour>(true)
                .Where(part => part as SectorSpawner || part as SectorModule || part as EliteEncounter).ToArray();
            var links = parts.SelectMany(part => LinksToParts(part, parts)).ToArray();
            Assert.IsNotEmpty(links, "test premise: sector parts read each other");

            foreach (var (reader, field, read) in links)
            {
                var link = $"{reader.GetType().Name}.{field}";
                CollectionAssert.Contains(parts, read, $"{link} must name this sector's own part.");
                var late = reader as SectorModule;
                var early = read as SectorModule;
                if (late && early)
                    Assert.Less(modules.IndexOf(early), modules.IndexOf(late), $"{link} is read before it is set up.");
            }
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void EveryRunSectorThatHoldsForAPick_PlacesALeadingModStation(string path)
        {
            var sector = Load(path);
            var hunt = sector.GetComponentInChildren<SectorHunt>(true);
            if (!hunt || !hunt.WaitsForPick) return;

            var station = sector.Module<ModStation>();
            Assert.IsTrue(station && station.LeadsOpening, "The opening holds for a pick at the station ahead.");
            Assert.Greater(PlacedBy(station), 0, "With no station to claim, the opening never ends.");
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void EveryRunSector_EndsAtOneEliteOfItsOwnFaction(string path)
        {
            var sector = Load(path);
            Assert.AreEqual(1, sector.GetComponentsInChildren<EliteEncounter>(true).Length);
            Assert.DoesNotThrow(() =>
            {
                _ = sector.Faction.EliteShip;
                _ = sector.Faction.ElitePilot;
                _ = sector.Faction.EliteName;
                _ = sector.Faction.Unlocks;
            });
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void EveryRunSectorsStations_LetShipsIn_AndKeepTheirModelWhenTheyGoDark(string path)
        {
            var bodies = Load(path).GetComponentsInChildren<FindStationBody>(true);
            Assert.IsNotEmpty(bodies);
            foreach (var body in bodies)
            {
                foreach (var collider in body.GetComponentsInChildren<Collider>(true))
                    Assert.IsTrue(collider.isTrigger, $"{collider.name} stops the ship it should let in.");
                Assert.IsTrue(body.Model.transform.IsChildOf(body.transform), body.Model.name);
                Assert.IsFalse(body.Model.transform.IsChildOf(body.Lit.transform), $"{body.Model.name} goes out with the lights.");
            }
        }

        private static Sector Load(string path) => AssetDatabase.LoadAssetAtPath<Sector>(path);

        /// <summary>Fields of <paramref name="reader"/> typed as a part this sector carries, with what each names.</summary>
        private static List<(MonoBehaviour reader, string field, Object read)> LinksToParts(
            MonoBehaviour reader, MonoBehaviour[] parts)
        {
            var carried = new HashSet<string>();
            foreach (var part in parts)
                for (var type = part.GetType(); type != typeof(MonoBehaviour); type = type.BaseType)
                    carried.Add(type.Name);

            var links = new List<(MonoBehaviour, string, Object)>();
            using var serialized = new SerializedObject(reader);
            var property = serialized.GetIterator();
            while (property.NextVisible(true))
                if (property.propertyType == SerializedPropertyType.ObjectReference
                    && carried.Contains(Regex.Match(property.type, @"\w+(?=>)").Value))
                    links.Add((reader, property.propertyPath, property.objectReferenceValue));
            return links;
        }

        private static int PlacedBy(ModStation station)
        {
            using var serialized = new SerializedObject(station);
            return serialized.FindProperty("modStations").intValue;
        }
    }
}
