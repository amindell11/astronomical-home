using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Stations;
using Substrate.Sectors.Elements.Stations.Visual;
using Substrate.Sessions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Sectors
{
    /// <summary>A sector that places stations must dress them, and a dressed model paints every plate its art marks for each role.</summary>
    [TestFixture]
    [Category("Sectors")]
    public class StationDressEditModeTests
    {
        private static readonly (string role, Color colour)[] Roles =
        {
            ("bone", Color.red), ("canvas", Color.green), ("slate", Color.blue),
            ("ochre", Color.cyan), ("brick", Color.magenta), ("blue", Color.white)
        };

        [Test]
        public void ADealtSectorWhoseDressDressesNoStations_FailsItsCheck(
            [Values("Repair Station", "Mod Station", "Armory")] string station, [Values] bool hasModels)
        {
            var trash = new List<Object>();
            try
            {
                var holder = new GameObject("Stations");
                trash.Add(holder);
                holder.SetActive(false);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/Prefabs/Objectives/{station}.prefab");
                var module = Object.Instantiate(prefab, holder.transform).GetComponent<FindStation>();
                using (var placed = new SerializedObject(module))
                {
                    placed.FindProperty(CountField(module)).intValue = 1;
                    placed.ApplyModifiedPropertiesWithoutUndo();
                }
                var sector = ScratchDeals.RunSector(trash, "UndressedSector", true);
                using (var serialized = new SerializedObject(sector))
                {
                    var dress = serialized.FindProperty(Sector.StationDressField);
                    dress.FindPropertyRelative(nameof(StationDress.palettes)).arraySize = hasModels ? 0 : 1;
                    if (!hasModels)
                        foreach (var model in new[] { nameof(StationDress.repair), nameof(StationDress.mod), nameof(StationDress.armory) })
                            dress.FindPropertyRelative(model).objectReferenceValue = null;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
                var run = SectorRun.Create(sector);
                trash.Add(run);
                var dealt = run.InOrder()[0];
                Assert.Throws<InvalidOperationException>(() => ((IDealtSectorReader)module).CheckDealt(dealt));
            }
            finally
            {
                foreach (var item in trash)
                    if (item) Object.DestroyImmediate(item);
            }
        }

        [TestCaseSource(typeof(ScratchDeals), nameof(ScratchDeals.RunSectorPaths))]
        public void EveryDressedModel_PaintsEachRolesPlates_AndLightsAWindow(string path)
        {
            var dress = AssetDatabase.LoadAssetAtPath<Sector>(path).StationDress;
            foreach (StationKind kind in Enum.GetValues(typeof(StationKind)))
            {
                var model = Object.Instantiate(dress.ModelFor(kind));
                try
                {
                    model.Wear(new StationPalette
                    {
                        bone = Roles[0].colour, canvas = Roles[1].colour, slate = Roles[2].colour,
                        ochre = Roles[3].colour, brick = Roles[4].colour, blue = Roles[5].colour, windowLight = Color.white
                    });
                    AssertPainted(model, $"{kind}");
                }
                finally
                {
                    Object.DestroyImmediate(model.gameObject);
                }
            }
        }

        private static void AssertPainted(StationModel model, string where)
        {
            var renderers = model.GetComponentsInChildren<Renderer>(true);
            var mesh = model.GetComponentInChildren<MeshFilter>(true).sharedMesh;
            var slots = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(mesh)).GetExternalObjectMap();
            var block = new MaterialPropertyBlock();
            foreach (var (role, colour) in Roles)
            {
                var plate = slots.Single(slot => slot.Key.name == role).Value;
                CollectionAssert.AreEquivalent(renderers.Where(renderer => renderer.sharedMaterial == plate),
                    renderers.Where(renderer => Wears(renderer, colour)), $"{where} {role}");
            }
            Assert.IsTrue(renderers.Any(Glows), $"{where} shows no lit window.");

            bool Wears(Renderer renderer, Color colour)
            {
                renderer.GetPropertyBlock(block);
                return ((Vector4)(block.GetColor("_PaperColor") - colour)).magnitude < .01f;
            }

            bool Glows(Renderer renderer)
            {
                renderer.GetPropertyBlock(block);
                return block.GetVector("_EmissionColor") != Vector4.zero;
            }
        }

        private static string CountField(FindStation module) => module.Kind switch
        {
            StationKind.Repair => "repairStations",
            StationKind.Mod => "modStations",
            StationKind.Armory => "armories",
            _ => throw new ArgumentOutOfRangeException(nameof(module), module.Kind, "No station count for this kind.")
        };
    }
}
