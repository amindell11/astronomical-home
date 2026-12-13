#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI.Scanning;
using Asteroids;
using Asteroids.Fields;
using Asteroids.Fields.Core;
using Asteroids.Spawning;
using NUnit.Framework;
using Substrate;
using Substrate.Sectors;
using Substrate.Sectors.Elements.Placement;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Sectors
{
    [Category("Sectors")]
    public class AsteroidPlacementClearancePlayModeTests : PlayModeWorldFixture
    {
        private const string FieldPrefabPath = "Assets/Prefabs/Asteroid/AsteroidController.prefab";

        private GameObject fieldGo;
        private GameObject anchorGo;
        private AsteroidFieldSettings placementSettings;

        [TearDown]
        public override void TearDown()
        {
            try
            {
                if (fieldGo) Object.DestroyImmediate(fieldGo);
                if (anchorGo) Object.DestroyImmediate(anchorGo);
                if (placementSettings) Object.DestroyImmediate(placementSettings);
            }
            finally
            {
                base.TearDown();
            }
        }

        [UnityTest]
        public IEnumerator SectorPlacements_StreamAtAuthoredPosesWithTheirChosenMotion()
        {
            fieldGo = new GameObject("Placement sector");
            fieldGo.SetActive(false);
            var sector = fieldGo.AddComponent<Sector>();
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath);
            var fieldObject = Object.Instantiate(prefab, fieldGo.transform);
            var field = fieldObject.GetComponent<UpdatingAsteroidField>();
            field.transform.position = GamePlane.PlanePointToWorld(new Vector2(11f, 3f));
            sector.SetManifest(null, null, null, field);
            placementSettings = ScriptableObject.CreateInstance<AsteroidFieldSettings>();
            placementSettings.averageAsteroidsPerCell = 0f;
            placementSettings.ambientDrift = false;
            field.settings = placementSettings;

            var point = new Vector2(-15f, -5f);
            var rotation = Quaternion.Euler(17f, 37f, 53f);
            var stationary = AddRock(point, rotation, 1.5f, RockMotion.Stationary);
            var loose = AddRock(new Vector2(43f, 17f), Quaternion.identity, 1f, RockMotion.Loose);
            fieldGo.SetActive(true);
            yield return null;

            var rocks = fieldObject.GetComponentsInChildren<AsteroidController>();
            Assert.That(stationary.gameObject.activeInHierarchy, Is.False);
            Assert.That(loose.gameObject.activeInHierarchy, Is.False);
            Assert.That(rocks.Length, Is.EqualTo(2));
            var atRest = System.Array.Find(rocks, rock => rock.Rb.linearVelocity == Vector3.zero);
            Assert.That(atRest, Is.Not.Null);
            Assert.That(Vector3.Distance(atRest.transform.position, GamePlane.PlanePointToWorld(point)),
                Is.LessThan(0.001f));
            Assert.That(Quaternion.Angle(atRest.transform.rotation, rotation), Is.LessThan(0.01f));
            Assert.That(atRest.transform.lossyScale.x, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(atRest.Rb.angularVelocity, Is.EqualTo(Vector3.zero));
            var settings = fieldObject.GetComponent<AsteroidSpawner>().Settings;
            var mass = settings.meshInfos[0].cachedVolume * settings.density * 1.5f * 1.5f * 1.5f;
            Assert.That(atRest.Mass, Is.EqualTo(mass).Within(0.001f));

            var drifting = rocks[0] == atRest ? rocks[1] : rocks[0];
            Assert.That(drifting.Rb.linearVelocity.sqrMagnitude, Is.GreaterThan(0f));
            Assert.That(drifting.Rb.angularVelocity.sqrMagnitude, Is.GreaterThan(0f));
            Assert.That(field.AnyObstacleWithin(point, 0.1f), Is.True);
        }

        private PlacedRock AddRock(Vector2 position, Quaternion rotation, float scale, RockMotion motion)
        {
            var proxy = new GameObject(motion.ToString(), typeof(MeshFilter), typeof(MeshRenderer));
            proxy.transform.SetParent(fieldGo.transform);
            proxy.transform.SetPositionAndRotation(GamePlane.PlanePointToWorld(position), rotation);
            proxy.transform.localScale = Vector3.one * scale;
            var marker = proxy.AddComponent<PlacedRock>();
            marker.motion = motion;
            return marker;
        }

        [UnityTest]
        public IEnumerator FarRock_WithItsHullOff_RefusesAPointInsideItsRadius()
        {
            var field = SpawnAnchoredField();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return null;

            var buffer = new DetectedObstacle[2048];
            var count = field.QueryObstacles(Vector2.zero, 90f, buffer);
            AsteroidController rock = null;
            var rockPlane = Vector2.zero;
            for (var i = 0; i < count; i++)
            {
                var candidate = buffer[i].source;
                if (!candidate) continue;
                var plane = GamePlane.WorldPointToPlane(candidate.transform.position);
                if (plane.magnitude <= 80f) continue;
                rock = candidate;
                rockPlane = plane;
                break;
            }
            Assert.That(rock, Is.Not.Null, "a live rock sits beyond the hull LOD");

            Assert.That(rock.GetComponent<MeshCollider>().enabled, Is.False);
            Assert.That(rock.GetComponentsInChildren<SphereCollider>(true), Is.Empty);
            Assert.That(Physics.CheckSphere(rock.transform.position, 0.1f, LayerIds.Mask(LayerIds.Asteroid)), Is.False);
            Assert.That(ClearPoint.IsClear(field, rockPlane + Vector2.right * (0.5f * rock.Radius), 0.1f), Is.False);
            Assert.That(ClearPoint.IsClear(field, BeyondFieldRadius(field), 6f), Is.True);
            Assert.That(ClearPoint.IsClear(null, rockPlane, 6f), Is.True);
        }

        [UnityTest]
        public IEnumerator DriftedRock_IsFoundFarFromItsHomeChunk()
        {
            var field = SpawnAnchoredField();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            var buffer = new DetectedObstacle[2048];
            var count = field.QueryObstacles(Vector2.zero, 90f, buffer);
            Assert.That(count, Is.GreaterThan(0));
            var rock = buffer[0].source;
            Assert.That(rock, Is.Not.Null);

            var p = BeyondFieldRadius(field);
            Assert.That(ClearPoint.IsClear(field, p, 6f), Is.True);
            var world = GamePlane.PlanePointToWorld(p);
            rock.Rb.position = world;
            rock.transform.position = world;
            Physics.SyncTransforms();
            Assert.That(ClearPoint.IsClear(field, p, 6f), Is.False);
        }

        [UnityTest]
        public IEnumerator UnloadedChunkRock_RefusesAPointOnIt()
        {
            var field = SpawnAnchoredField();
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();

            var start = field.Model.Layout.CellOf(new Vector2(300f, 0f));
            var specs = new List<FieldAsteroidSpec>();
            for (var i = 0; i < 200 && specs.Count == 0; i++)
            {
                var chunk = start + new Vector2Int(i, 0);
                Assert.That(field.streamer.IsLoaded(chunk), Is.False, "the chunk lies beyond the unload radius");
                field.Model.GetChunkContents(chunk, specs);
            }
            Assert.That(specs, Is.Not.Empty, "a rock seeds in an unloaded chunk");

            var rockPlane = specs[0].PlanePosition + GamePlane.WorldPointToPlane(field.transform.position);
            Assert.That(field.AnyObstacleWithin(rockPlane, 0.1f), Is.True);
        }

        // Specs past the field radius are culled, so only out there is a point guaranteed clear.
        private static Vector2 BeyondFieldRadius(UpdatingAsteroidField field) =>
            new(field.Model.Layout.FieldRadius + 50f, 0f);

        private UpdatingAsteroidField SpawnAnchoredField()
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FieldPrefabPath);
            Assert.That(prefab, Is.Not.Null, $"Field prefab not found at {FieldPrefabPath}");
            fieldGo = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            var field = fieldGo.GetComponent<AsteroidField>() as UpdatingAsteroidField;
            Assert.That(field, Is.Not.Null, "Field prefab is not an UpdatingAsteroidField");
            anchorGo = new GameObject("FieldAnchor");
            anchorGo.transform.position = Vector3.zero;
            field.SetAnchor(anchorGo.transform);
            return field;
        }
    }
}
#endif
