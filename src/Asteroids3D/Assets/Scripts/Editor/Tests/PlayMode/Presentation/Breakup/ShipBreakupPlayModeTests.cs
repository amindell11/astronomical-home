using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Combat.Weapons;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Loadout;
using Ships.Registry;
using Ships.Visuals.Breakup;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using Utils;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Presentation.Breakup
{
    [Category("Ships")]
    public sealed class ShipBreakupPlayModeTests : PlayModeWorldFixture
    {
        private GameObject host;
        private UnitService units;
        private DeathFeelProfile feel;
        private static readonly int Visibility = Shader.PropertyToID("_DebrisVisibility");

        public override void SetUp()
        {
            base.SetUp();
            host = new GameObject("[BreakupTestServices]");
            units = host.AddComponent<UnitService>();
            ShipServices.Compose(units, host.transform, presentationEnabled: true);
        }

        public override void TearDown()
        {
            units.Clear();
            Object.DestroyImmediate(host);
            if (feel) Object.Destroy(feel);
            base.TearDown();
        }

        private static IEnumerable<string> Hulls() =>
            AssetDatabase.LoadAssetAtPath<ItemCatalog>(ItemCatalog.AssetPath).Chassis
                .Where(chassis => chassis.VisualRig).Select(chassis => chassis.name);

        [UnityTest]
        public IEnumerator EveryHull_BreaksUpWhereItDied_AndRespawnsWhole([ValueSource(nameof(Hulls))] string name)
        {
            var ship = Spawn(name);
            yield return null;
            var hull = ship.VisualRig.Silhouette.Where(surface => surface.gameObject.activeInHierarchy).ToArray();
            Assert.That(hull, Is.Not.Empty);
            var whole = BoundsOf(hull);
            ship.Rigidbody.linearVelocity = new Vector3(.7f, -.3f, 0f);

            Kill(ship);

            Assert.That(hull.Any(surface => surface.gameObject.activeInHierarchy), Is.False, "The hull gives way to its debris");
            var debris = Wreck();
            var pieces = debris.GetComponentsInChildren<MeshRenderer>();
            var wreck = BoundsOf(pieces);
            Assert.That(whole.Contains(wreck.center), Is.True, "The debris starts where the hull was");
            Assert.That(wreck.size.magnitude / whole.size.magnitude, Is.InRange(.5f, 1.2f), "The debris is the hull's size");
            Assert.That(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None), Has.Length.EqualTo(1), "One explosion");

            var origin = debris.transform.position;
            var packed = pieces.Select(piece => debris.transform.InverseTransformPoint(piece.transform.position)).ToArray();
            yield return new WaitForSeconds(.2f);
            Assert.That(Vector3.Distance(debris.transform.position, origin), Is.GreaterThan(.05f), "The wreck drifts on with the ship's speed");
            Assert.That(pieces.Where((piece, i) =>
                    Vector3.Distance(debris.transform.InverseTransformPoint(piece.transform.position), packed[i]) > .01f),
                Is.Not.Empty, "The pieces fly apart");
            for (var waited = 0f; debris && waited < 5f; waited += Time.deltaTime) yield return null;
            Assert.That(debris == null, Is.True, "The pieces go away");

            ship.ResetShip();
            yield return null;
            Assert.That(hull.All(surface => surface.gameObject.activeInHierarchy), Is.True, "A respawned ship is visible");
            Kill(ship);
            Assert.That(Wreck(), Is.Not.SameAs(debris), "It breaks up again");
        }

        [UnityTest]
        public IEnumerator EveryHull_FliesFiresAndCanBeHit([ValueSource(nameof(Hulls))] string name)
        {
            var ship = Spawn(name);
            ship.Reequip(AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Lasers.prefab"), null);
            yield return null;
            var start = ship.transform.position;
            ship.Movement.Drive(new FlightInput { thrust = 1f });
            yield return new WaitForSeconds(.3f);
            Assert.That(Vector3.Distance(start, ship.transform.position), Is.GreaterThan(.05f), "It flies");
            Assert.That(ship.transform.position.z, Is.EqualTo(0f).Within(.001f), "It stays on the play plane");

            Physics.SyncTransforms();
            var head = new Ray(ship.transform.position + ship.transform.up * 5f, -ship.transform.up);
            Assert.That(ship.GetComponentsInChildren<MeshCollider>().Any(hitbox => hitbox.Raycast(head, out _, 10f)), Is.True,
                "A shot down its nose hits it");

            ship.Weapons.Arm(Projectiles).Fire(WeaponSlot.Primary, new WeaponCommand
            {
                held = true, pressed = true, targetPoint = ship.transform.position + ship.transform.up * 20f
            });
            Assert.That(Projectiles.ActiveCount, Is.GreaterThan(0), "It fires");
        }

        [UnityTest]
        public IEnumerator AShipKilledMidSweep_LeavesItsWingsWhereTheyWere()
        {
            var ship = Spawn("Valis");
            yield return null;
            var rest = BoundsOf(ship.VisualRig.Silhouette);
            ship.Movement.Drive(new FlightInput { thrust = 1f });
            yield return new WaitForSeconds(.2f);
            var swept = BoundsOf(ship.VisualRig.Silhouette);
            Assert.That(Vector3.Distance(swept.size, rest.size), Is.GreaterThan(.02f), "test premise: the wings have left their rest pose");

            Kill(ship);

            var wreck = BoundsOf(Wreck().GetComponentsInChildren<MeshRenderer>());
            Assert.That(Vector3.Distance(wreck.min, swept.min), Is.LessThan(.001f), "The wings do not snap to rest");
            Assert.That(Vector3.Distance(wreck.max, swept.max), Is.LessThan(.001f), "The wings do not snap to rest");
        }

        [UnityTest]
        public IEnumerator Debris_FadesEveryPieceBeforeItsPacedLifetimeEnds([Values(.5f, 3f)] float pace)
        {
            feel = Object.Instantiate(AssetDatabase.LoadAssetAtPath<DeathFeelProfile>("Assets/Settings/Ships/DeathFeel.asset"));
            using (var serializedFeel = new SerializedObject(feel))
            {
                serializedFeel.FindProperty("pace").floatValue = pace;
                serializedFeel.ApplyModifiedPropertiesWithoutUndo();
            }
            var debris = Object.Instantiate(AssetDatabase.LoadAssetAtPath<ShipBreakupDebris>(
                "Assets/Visuals/Ships/Crimson/Breakup/CrimsonBreakup.prefab"));
            var serialized = new SerializedObject(debris);
            var pacedLifetime = serialized.FindProperty("lifetime").floatValue / pace;
            var fade = serialized.FindProperty("fadeDuration").floatValue;
            var pieces = serialized.FindProperty("pieces");
            var authored = Enumerable.Range(0, pieces.arraySize).Select(pieces.GetArrayElementAtIndex)
                .Select(piece => ((Renderer)piece.FindPropertyRelative("renderer").objectReferenceValue,
                    piece.FindPropertyRelative("lifetime").floatValue))
                .ToArray();
            debris.PreparePaint(new Dictionary<Material, Material>());
            debris.Play(Vector3.zero, System.Array.Empty<Transform>(), feel);
            // Summed like the debris's own age: late in a long run, Time.time differences lose precision.
            var elapsed = 0f;
            while (true)
            {
                yield return null;
                elapsed += Time.deltaTime;
                if (!debris) break;
                foreach (var (renderer, lifetime) in authored)
                    Assert.That(VisibilityOf(renderer), Is.EqualTo(Mathf.Clamp01((lifetime - pace * elapsed) / fade)).Within(.001f),
                        "each piece fades on the paced clock, inside its own lifetime");
            }
            Assert.That(elapsed, Is.InRange(pacedLifetime - .001f, pacedLifetime + .1f));
        }

        private static float VisibilityOf(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetFloat(Visibility);
        }

        [UnityTest]
        public IEnumerator DeathConsumesPreparedDebrisAndExplosion_AndReviveOwnsAFreshReserve()
        {
            var ship = Spawn("Crimson");
            yield return null;
            var reserve = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single();
            Assert.IsFalse(reserve.gameObject.activeSelf);
            Assert.AreEqual(ship.gameObject.scene, reserve.gameObject.scene);
            var paint = reserve.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials).Distinct()
                .Where(material => material.HasFloat("_SootStrength")).ToArray();
            Assert.IsNotEmpty(paint);
            var clean = ship.VisualRig.Silhouette.SelectMany(surface => surface.sharedMaterials)
                .Where(material => material.HasFloat("_SootStrength")).Max(material => material.GetFloat("_SootStrength"));
            Assert.That(paint.All(material => material.GetFloat("_SootStrength") > clean), "The wreck is sootier than the hull");
            Assert.That(paint.All(material => material.renderQueue > (int)RenderQueue.Transparent), "The wreck draws in front of its explosion");
            var warmed = Object.FindObjectsByType<PooledVFX>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.IsNotEmpty(warmed);

            Kill(ship);

            Assert.AreSame(reserve, Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single());
            Assert.AreEqual(ship.gameObject.scene, reserve.gameObject.scene);
            CollectionAssert.IsSubsetOf(paint, reserve.GetComponentsInChildren<Renderer>()
                .SelectMany(renderer => renderer.sharedMaterials).Distinct().ToArray());
            var explosion = Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None).Single();
            CollectionAssert.Contains(warmed, explosion);
            yield return new WaitForSeconds(1.6f);
            Assert.IsFalse(reserve);
            Assert.That(paint.All(material => !material), Is.True);

            ship.ResetShip();
            yield return null;
            var next = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Single();
            Assert.IsFalse(next.gameObject.activeSelf);
            var nextPaint = next.GetComponentsInChildren<Renderer>(true)
                .SelectMany(renderer => renderer.sharedMaterials).Distinct()
                .Where(material => material.HasFloat("_SootStrength")).ToArray();
            units.DespawnShip(ship);
            yield return null;
            yield return null;
            Assert.IsFalse(next);
            Assert.That(nextPaint.All(material => !material), Is.True);
        }

        private static ShipBreakupDebris Wreck() =>
            Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single();

        // Renderer bounds are padded boxes of rotated boxes; the vertices give the true outline.
        private static Bounds BoundsOf(IEnumerable<Renderer> surfaces) =>
            GeometryUtility.CalculateBounds(surfaces.SelectMany(surface => Points(surface)).ToArray(), Matrix4x4.identity);

        private static IEnumerable<Vector3> Points(Renderer surface)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(surface.GetComponent<MeshFilter>().sharedMesh);
            using var positions = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(positions);
            return positions.Select(surface.transform.TransformPoint).ToArray();
        }

        private Ship Spawn(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/" + name + ".prefab");
            return units.SpawnShip(prefab, null, 0, new Vector3(3f, -2f), Quaternion.Euler(0f, 0f, 31f), Field);
        }

        private static void Kill(Ship ship) => ship.Damage.TakeDamage(new DamageInfo(
            100000f, DamageKind.Collision, ShipId.Invalid, 0f, Vector3.zero, ship.transform.position));
    }
}
