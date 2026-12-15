using System.Collections.Generic;
using Substrate.Presentation;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace Tests.EditMode
{
    [Category("Presentation")]
    public class PresentationApplierEditModeTests
    {
        private static readonly string[] SpawnedPrefabFolders =
        {
            "Assets/Prefabs/Weapons",
            "Assets/Prefabs/Asteroid",
            "Assets/Prefabs/Ships",
        };

        private GameObject root;

        [TearDown]
        public void TearDown()
        {
            if (root) Object.DestroyImmediate(root);
        }

        /// <summary>A part that owns a renderer the generic sweep also touches.</summary>
        private sealed class OwningPart : MonoBehaviour, IPresentationPart
        {
            public MeshRenderer Owned;

            public void ApplyPresentation(bool visible)
            {
                enabled = visible;
                Owned.enabled = false;
            }
        }

        [Test]
        public void ApplyOn_PartsRunLast_OwnedHardwareStaysOff()
        {
            root = new GameObject("OwnedHardware");
            var owned = root.AddComponent<MeshRenderer>();
            root.AddComponent<OwningPart>().Owned = owned;

            PresentationApplier.Apply(root, true);

            Assert.IsFalse(owned.enabled, "the sweep ran before the part, so the part has the last word");
        }

        [Test]
        public void EverySpawnedPrefab_GoesFullyDark_UnderApplyOff()
        {
            var prefabs = AssetDatabase.FindAssets("t:Prefab", SpawnedPrefabFolders);
            Assert.That(prefabs, Is.Not.Empty);
            var lit = new List<string>();
            foreach (var guid in prefabs)
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                var instance = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(path));
                try
                {
                    PresentationApplier.Apply(instance, false);

                    foreach (var renderer in instance.GetComponentsInChildren<Renderer>(true))
                        if (renderer.enabled) lit.Add($"{path}: renderer '{renderer.name}' is still drawn");
                    foreach (var part in instance.GetComponentsInChildren<IPresentationPart>(true))
                        if (((Behaviour)part).isActiveAndEnabled) lit.Add($"{path}: {part.GetType().Name} is still live");
                }
                finally
                {
                    Object.DestroyImmediate(instance);
                }
            }

            Assert.That(lit, Is.Empty, string.Join("\n", lit));
        }
    }
}
