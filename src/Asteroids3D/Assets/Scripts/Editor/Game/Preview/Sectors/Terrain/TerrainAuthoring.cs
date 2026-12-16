using System;
using System.Linq;
using Asteroids;
using Asteroids.Spawning;
using Asteroids.Visual;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements;
using UnityEditor;
using UnityEngine;

namespace Game.Preview.Sectors
{
    public static class TerrainAuthoring
    {
        internal const string RootName = "Terrain";

        public static GameObject Place(Sector sector, string formation, int meshIndex, Vector2 point,
            float scale, float angle, RockMotion motion)
        {
            if (!sector) throw new ArgumentNullException(nameof(sector));
            if (!float.IsFinite(scale) || scale <= 0f) throw new ArgumentOutOfRangeException(nameof(scale));
            if (!float.IsFinite(angle)) throw new ArgumentOutOfRangeException(nameof(angle));
            if (!float.IsFinite(point.x) || !float.IsFinite(point.y)) throw new ArgumentOutOfRangeException(nameof(point));
            if (!Enum.IsDefined(typeof(RockMotion), motion)) throw new ArgumentOutOfRangeException(nameof(motion));

            var settings = Rocks(sector);
            if (!settings || settings.meshInfos == null || meshIndex < 0 || meshIndex >= settings.meshInfos.Length)
                throw new ArgumentOutOfRangeException(nameof(meshIndex), "Choose a mesh from the sector's rock palette.");
            var info = settings.meshInfos[meshIndex];
            if (!info.mesh) throw new InvalidOperationException($"Rock {meshIndex} has no render mesh.");
            if (motion == RockMotion.Fixed && !info.colliderMesh)
                throw new InvalidOperationException($"Rock {meshIndex} has no collider mesh.");

            var parent = Formation(sector, formation);
            var rock = new GameObject(info.mesh.name) { layer = LayerIds.Asteroid };
            rock.transform.SetParent(sector.transform, false);
            rock.transform.SetLocalPositionAndRotation(point, Quaternion.Euler(0f, 0f, angle));
            rock.transform.localScale = Vector3.one * scale;
            rock.transform.SetParent(parent, true);

            var marker = rock.AddComponent<PlacedRock>();
            marker.meshIndex = meshIndex;
            marker.motion = motion;
            SetAppearance(rock, settings, meshIndex);

            if (motion == RockMotion.Fixed)
            {
                var body = rock.AddComponent<Rigidbody>();
                body.isKinematic = true;
                body.useGravity = false;
                var collider = rock.AddComponent<MeshCollider>();
                collider.convex = true;
                collider.sharedMesh = info.colliderMesh;
                rock.AddComponent<FixedCover>();
            }

            Undo.RegisterCreatedObjectUndo(rock, "Place Terrain Rock");
            return rock;
        }

        internal static AsteroidSpawnSettings Rocks(Sector sector)
        {
            var spawner = sector.Spawners.OfType<AsteroidFieldSpawner>().FirstOrDefault(field => field);
            return spawner ? spawner.PreviewRocks(sector) : null;
        }

        internal static Transform Formation(Sector sector, string name)
        {
            name = name?.Trim();
            if (string.IsNullOrEmpty(name) || name.Contains('/'))
                throw new ArgumentException("Enter a formation name without slashes.", nameof(name));

            var terrain = Child(sector.transform, RootName);
            return Child(terrain, name);
        }

        private static Transform Child(Transform parent, string name)
        {
            var existing = parent.Find(name);
            if (existing) return existing;
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            Undo.RegisterCreatedObjectUndo(child, $"Create {name}");
            return child.transform;
        }

        private static void SetAppearance(GameObject rock, AsteroidSpawnSettings settings, int meshIndex)
        {
            var mesh = rock.AddComponent<MeshFilter>();
            var renderer = rock.AddComponent<MeshRenderer>();
            mesh.sharedMesh = settings.meshInfos[meshIndex].mesh;
            var prefab = settings.asteroidPrefab;
            if (!prefab) return;
            if (prefab.TryGetComponent<MeshRenderer>(out var template))
                renderer.sharedMaterials = template.sharedMaterials;
            if (prefab.TryGetComponent<DrawnAsteroidAppearance>(out var drawn))
                drawn.ApplyToPreview(meshIndex, mesh, renderer);
        }
    }
}
