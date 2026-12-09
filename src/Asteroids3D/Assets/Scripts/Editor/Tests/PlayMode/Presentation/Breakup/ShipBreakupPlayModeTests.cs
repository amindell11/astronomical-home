using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Registry;
using Ships.Visuals.Breakup;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using Unity.Collections;
using UnityEngine;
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
        private float savedMaxDelta;
        private static readonly int Visibility = Shader.PropertyToID("_DebrisVisibility");

        public override void SetUp()
        {
            base.SetUp();
            savedMaxDelta = Time.maximumDeltaTime;
            Time.maximumDeltaTime = .05f;
            host = new GameObject("[BreakupTestServices]");
            units = host.AddComponent<UnitService>();
            ShipServices.Compose(units, host.transform, presentationEnabled: true);
        }

        public override void TearDown()
        {
            units.Clear();
            Object.DestroyImmediate(host);
            if (feel) Object.Destroy(feel);
            Time.maximumDeltaTime = savedMaxDelta;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ValisDeath_RestPoseIsContinuous() => ValisDeath("Valis", 14, 0f);

        [UnityTest]
        public IEnumerator ValisDeath_SweptPoseIsContinuous() => ValisDeath("Valis", 14, .6f);

        [UnityTest]
        public IEnumerator ValisDeath_IntermediatePoseIsContinuous() => ValisDeath("Valis", 14, .2f);

        [UnityTest]
        public IEnumerator ValisRivalDeath_RestPoseIsContinuous() => ValisDeath("ValisRival", 12, 0f);

        [UnityTest]
        public IEnumerator ValisEliteDeath_RestPoseIsContinuous() => ValisDeath("ValisElite", 14, 0f);

        [UnityTest]
        public IEnumerator CrimsonDeath_RetainsAuthoredBreakup() => FixedHullDeath("Crimson");

        [UnityTest]
        public IEnumerator VanguardDeath_RetainsAuthoredBreakup() => FixedHullDeath("Vanguard");

        [UnityTest]
        public IEnumerator BulwarkRivalDeath_RetainsAuthoredBreakup() => FixedHullDeath("BulwarkRival");

        [UnityTest]
        public IEnumerator BulwarkMinionDeath_RetainsAuthoredBreakup() => FixedHullDeath("BulwarkMinion");

        [UnityTest]
        public IEnumerator BulwarkEliteDeath_RetainsAuthoredBreakup() => FixedHullDeath("BulwarkElite");

        [UnityTest]
        public IEnumerator NightshadeRivalDeath_RetainsAuthoredBreakup() => FixedHullDeath("NightshadeRival");

        [UnityTest]
        public IEnumerator NightshadeMinionDeath_RetainsAuthoredBreakup() => FixedHullDeath("NightshadeMinion");

        [UnityTest]
        public IEnumerator NightshadeEliteDeath_RetainsAuthoredBreakup() => FixedHullDeath("NightshadeElite");

        [UnityTest]
        public IEnumerator NightshadeDeath_PreservesPaintAndBreaksIntoLargeSections() => PaintedHullDeath("Nightshade", 13);

        [UnityTest]
        public IEnumerator BulwarkDeath_PreservesPaintAndBreaksIntoLargeSections() => PaintedHullDeath("Bulwark", 8);

        [UnityTest]
        public IEnumerator SlowDebris_FadesEveryPieceBeforeItsPacedLifetimeEnds() => PacedDebris(.5f);

        [UnityTest]
        public IEnumerator FastDebris_FadesEveryPieceBeforeItsPacedLifetimeEnds() => PacedDebris(3f);

        [UnityTest]
        public IEnumerator CrimsonDebris_WearsTheHullPaintScorched_InFrontOfTheExplosion() =>
            ScorchedDebris("Crimson", .9f, 3100);

        [UnityTest]
        public IEnumerator NightshadeDebris_WearsTheHullPaintScorched_InFrontOfTheExplosion() =>
            ScorchedDebris("Nightshade", .1f, 3100);

        [UnityTest]
        public IEnumerator Bulwark_FliesFiresAndCollidesOnTheGameplayPlane()
        {
            var ship = Spawn("Bulwark");
            yield return null;
            var start = ship.transform.position;
            ship.Movement.Drive(new Ships.Command.FlightInput { thrust = 1f });
            yield return new WaitForSeconds(.3f);
            Assert.That(Vector3.Distance(start, ship.transform.position), Is.GreaterThan(.05f));
            Assert.That(ship.transform.position.z, Is.EqualTo(0f).Within(.001f));
            var collider = ship.GetComponentInChildren<MeshCollider>();
            Physics.SyncTransforms();
            var ray = new Ray(ship.transform.position + ship.transform.up * 5f, -ship.transform.up);
            Assert.That(collider.Raycast(ray, out _, 10f), Is.True);
            ship.Weapons.Arm(Projectiles).Fire(Ships.Command.WeaponSlot.Primary,
                new Combat.Weapons.WeaponCommand { held = true, pressed = true, targetPoint = ship.transform.position + ship.transform.up * 20f });
            Assert.That(Projectiles.ActiveCount, Is.GreaterThan(0));
        }

        private IEnumerator PacedDebris(float pace)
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
            Assert.That(elapsed, Is.InRange(pacedLifetime - .001f, pacedLifetime + 2f * Time.maximumDeltaTime));
        }

        private IEnumerator ScorchedDebris(string name, float soot, int queue)
        {
            var ship = Spawn(name);
            yield return null;
            Kill(ship);
            var debris = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single();
            var seen = 0;
            foreach (var renderer in debris.GetComponentsInChildren<Renderer>(true))
                foreach (var material in renderer.sharedMaterials)
                {
                    if (!material.HasFloat("_SootStrength")) continue;
                    Assert.That(material.GetFloat("_SootStrength"), Is.EqualTo(soot).Within(.0001f));
                    Assert.That(material.renderQueue, Is.EqualTo(queue));
                    seen++;
                }
            Assert.That(seen, Is.GreaterThan(0));
        }

        private static float VisibilityOf(Renderer renderer)
        {
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            return block.GetFloat(Visibility);
        }

        private IEnumerator PaintedHullDeath(string name, int pieceCount)
        {
            var ship = Spawn(name);
            yield return null;
            var visual = ship.GetComponentInChildren<ShipBreakupVisual>();
            var hull = (Transform)new SerializedObject(visual).FindProperty("hull").objectReferenceValue;
            var before = PaintedCorners(hull.GetComponentsInChildren<MeshFilter>());
            var velocity = new Vector3(.7f, -.3f, 0f);
            ship.Rigidbody.linearVelocity = velocity;
            Kill(ship);
            var debris = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single();
            var pieces = debris.GetComponentsInChildren<MeshFilter>();
            Assert.That(pieces, Has.Length.EqualTo(pieceCount));
            Assert.That(hull.gameObject.activeSelf, Is.False);
            Assert.That(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None)
                .Count(e => e.gameObject.activeInHierarchy), Is.EqualTo(1));
            var after = PaintedCorners(pieces);
            Assert.That(after.Keys, Is.EquivalentTo(before.Keys));
            foreach (var material in before.Keys)
            {
                Assert.That(after[material], Has.Count.EqualTo(before[material].Count), material);
                var buckets = before[material].GroupBy(c => Vector3Int.RoundToInt(c.position / .0001f))
                    .ToDictionary(g => g.Key, g => g.ToList());
                foreach (var corner in after[material])
                {
                    var key = Vector3Int.RoundToInt(corner.position / .0001f);
                    var matched = false;
                    for (var x = -1; x <= 1 && !matched; x++)
                    for (var y = -1; y <= 1 && !matched; y++)
                    for (var z = -1; z <= 1 && !matched; z++)
                    {
                        if (!buckets.TryGetValue(key + new Vector3Int(x, y, z), out var candidates)) continue;
                        var index = candidates.FindIndex(c => Vector3.Distance(c.position, corner.position) < .0001f &&
                            Vector2.Distance(c.uv, corner.uv) < .00001f);
                        if (index < 0) continue;
                        candidates.RemoveAt(index);
                        matched = true;
                    }
                    if (!matched) Assert.Fail(material + " painted corner moved: " + corner);
                }
            }
            yield return VerifyMotionFadeAndCleanup(debris, velocity);
            ship.ResetShip();
            yield return null;
            Assert.That(hull.gameObject.activeInHierarchy, Is.True);
            Kill(ship);
            Assert.That(Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
            Assert.That(hull.gameObject.activeSelf, Is.False);
        }

        private static Dictionary<string, List<(Vector3 position, Vector2 uv)>> PaintedCorners(IEnumerable<MeshFilter> filters)
        {
            var result = new Dictionary<string, List<(Vector3 position, Vector2 uv)>>();
            foreach (var filter in filters)
            {
                var mesh = filter.sharedMesh;
                var materials = filter.GetComponent<Renderer>().sharedMaterials;
                using var data = MeshUtility.AcquireReadOnlyMeshData(mesh);
                using var positions = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
                using var uv = new NativeArray<Vector2>(data[0].vertexCount, Allocator.Temp);
                data[0].GetVertices(positions);
                data[0].GetUVs(0, uv);
                for (var submesh = 0; submesh < mesh.subMeshCount; submesh++)
                {
                    var material = materials[submesh].name;
                    if (!result.TryGetValue(material, out var corners))
                        result[material] = corners = new List<(Vector3, Vector2)>();
                    using var indices = new NativeArray<int>(data[0].GetSubMesh(submesh).indexCount, Allocator.Temp);
                    data[0].GetIndices(indices, submesh);
                    foreach (var index in indices)
                        corners.Add((filter.transform.TransformPoint(positions[index]), uv[index]));
                }
            }
            return result;
        }

        [UnityTest]
        public IEnumerator ValisRevive_RestoresHullAndBreaksAgain()
        {
            var ship = Spawn("Valis");
            yield return null;
            var hull = BreakupHull(ship);
            Kill(ship);
            yield return new WaitForSeconds(1.6f);
            ship.ResetShip();
            yield return null;
            Assert.That(hull.gameObject.activeInHierarchy, Is.True);
            Kill(ship);
            Assert.That(Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
            Assert.That(hull.gameObject.activeSelf, Is.False);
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

        [UnityTest]
        public IEnumerator FixtureSetUp_ClearsTheLastFixturesDeathTransients()
        {
            var ship = Spawn("Crimson");
            yield return null;
            Kill(ship);
            Assert.That(Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None), Has.Length.EqualTo(1));
            Assert.That(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None)
                .Count(e => e.name.StartsWith("LayeredAsteroidExplosion")), Is.EqualTo(1));

            TearDown();
            SetUp();

            Assert.That(Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None), Is.Empty);
            Assert.That(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None), Is.Empty);
        }

        private static (Vector3[] points, Vector2[] uv) Read(MeshFilter filter)
        {
            using var data = MeshUtility.AcquireReadOnlyMeshData(filter.sharedMesh);
            using var positions = new NativeArray<Vector3>(data[0].vertexCount, Allocator.Temp);
            using var uv = new NativeArray<Vector2>(data[0].vertexCount, Allocator.Temp);
            data[0].GetVertices(positions);
            data[0].GetUVs(0, uv);
            return (positions.Select(filter.transform.TransformPoint).ToArray(), uv.ToArray());
        }

        private static Transform BreakupHull(Ship ship) =>
            (Transform)new SerializedObject(ship.GetComponentInChildren<ShipBreakupVisual>()).FindProperty("hull").objectReferenceValue;

        private Ship Spawn(string name)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Ship>("Assets/Prefabs/Ships/" + name + ".prefab");
            return units.SpawnShip(prefab, null, 0, new Vector3(3f, -2f), Quaternion.Euler(0f, 0f, 31f), Field);
        }

        private IEnumerator ValisDeath(string name, int pieceCount, float sweepSeconds)
        {
            var ship = Spawn(name);
            yield return null;
            if (sweepSeconds > 0f)
            {
                ship.Movement.Drive(new Ships.Command.FlightInput { thrust = 1f });
                yield return new WaitForSeconds(sweepSeconds);
            }
            var hull = BreakupHull(ship);
            var wing = hull.GetComponentsInChildren<Transform>().Single(t => t.name == "Upper wing right");
            var angle = Quaternion.Angle(Quaternion.identity, wing.localRotation);
            if (sweepSeconds == 0f) Assert.That(angle, Is.EqualTo(20f).Within(.05f));
            else if (sweepSeconds >= .5f) Assert.That(angle, Is.LessThan(.05f));
            else Assert.That(angle, Is.InRange(2f, 18f));
            var surfaces = hull.GetComponentsInChildren<MeshFilter>();
            var before = surfaces.SelectMany(s => Read(s).points).ToArray();
            var materials = surfaces.SelectMany(s => s.GetComponent<Renderer>().sharedMaterials).Distinct().ToArray();
            var velocity = new Vector3(.7f, -.3f, 0f);
            ship.Rigidbody.linearVelocity = velocity;
            Kill(ship);
            var debris = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single();
            Assert.That(hull.gameObject.activeSelf, Is.False);
            var effects = Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None)
                .Where(e => e.gameObject.activeInHierarchy).ToArray();
            Assert.That(effects, Has.Length.EqualTo(1));
            Assert.That(effects[0].name, Does.StartWith("LayeredAsteroidExplosion"));
            var pieces = debris.GetComponentsInChildren<MeshFilter>();
            Assert.That(pieces, Has.Length.EqualTo(pieceCount));
            var after = pieces.SelectMany(p => Read(p).points).ToArray();
            AssertGeometry(before, after);
            var canopy = AssetDatabase.LoadAssetAtPath<Material>(
                "Assets/Visuals/Ships/Valis/Canopy/jade-iris debris.mat");
            var glass = materials.SingleOrDefault(m => m.shader.name == "Astronomical/Drawn/Canopy");
            Assert.That(glass != null, Is.EqualTo(name == "Valis"), "Only Valis wears the drawn canopy glass; its ranks paint the canopy as a region.");
            if (glass) Assert.That(canopy.parent, Is.EqualTo(glass));
            foreach (var piece in pieces)
            {
                var worn = piece.GetComponent<Renderer>().sharedMaterials;
                if (glass) Assert.That(worn.Contains(canopy), Is.EqualTo(piece.transform.parent.name == "Fuselage and canopy"), piece.transform.parent.name);
                Assert.That(worn.Select(m => m == canopy ? glass : m).Except(materials), Is.Empty, piece.transform.parent.name);
            }
            var sourceUv = surfaces.SelectMany(s => Read(s).uv).OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
            var debrisUv = pieces.SelectMany(p => Read(p).uv).OrderBy(v => v.x).ThenBy(v => v.y).ToArray();
            Assert.That(debrisUv, Is.EqualTo(sourceUv));
            yield return VerifyMotionFadeAndCleanup(debris, velocity);
        }

        private IEnumerator FixedHullDeath(string name)
        {
            var ship = Spawn(name);
            yield return null;
            var visual = ship.GetComponentInChildren<ShipBreakupVisual>();
            var serialized = new SerializedObject(visual);
            var hull = (Transform)serialized.FindProperty("hull").objectReferenceValue;
            var expected = hull.position;
            Kill(ship);
            var debris = Object.FindObjectsByType<ShipBreakupDebris>(FindObjectsSortMode.None).Single();
            Assert.That(visual.gameObject.activeInHierarchy, Is.False);
            Assert.That(hull.gameObject.activeSelf, Is.False);
            Assert.That(Vector3.Distance(debris.transform.position, expected), Is.LessThan(.00001f));
            Assert.That(debris.PoseCount, Is.Zero);
            yield return VerifyMotionFadeAndCleanup(debris, Vector3.zero);
        }

        private static void Kill(Ship ship) => ship.Damage.TakeDamage(new DamageInfo(
            100000f, DamageKind.Collision, ShipId.Invalid, 0f, Vector3.zero, ship.transform.position));

        private static IEnumerator VerifyMotionFadeAndCleanup(ShipBreakupDebris debris, Vector3 velocity)
        {
            Assert.That(Object.FindObjectsByType<PooledVFX>(FindObjectsSortMode.None)
                .Any(e => e.gameObject.activeInHierarchy && e.GetComponent<ParticleSystem>().isPlaying), Is.True);
            var authoredPieces = new SerializedObject(debris).FindProperty("pieces");
            var renderer = (Renderer)Enumerable.Range(0, authoredPieces.arraySize)
                .Select(authoredPieces.GetArrayElementAtIndex)
                .OrderByDescending(p => p.FindPropertyRelative("lifetime").floatValue)
                .First().FindPropertyRelative("renderer").objectReferenceValue;
            var startPiece = debris.transform.InverseTransformPoint(renderer.transform.position);
            var startRoot = debris.transform.position;
            var startTime = Time.time;
            yield return new WaitForSeconds(.2f);
            yield return null;
            Assert.That(Vector3.Distance(debris.transform.InverseTransformPoint(renderer.transform.position), startPiece), Is.GreaterThan(.01f));
            Assert.That(Vector3.Distance(debris.transform.position, startRoot + velocity * (Time.time - startTime)), Is.LessThan(.003f));
            var block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            Assert.That(block.GetFloat(Visibility), Is.EqualTo(1f));
            yield return new WaitForSeconds(1.05f);
            renderer.GetPropertyBlock(block);
            Assert.That(block.GetFloat(Visibility), Is.InRange(.01f, .99f));
            yield return new WaitForSeconds(.3f);
            Assert.That(debris == null, Is.True);
        }

        private static void AssertGeometry(Vector3[] before, Vector3[] after)
        {
            Assert.That(after, Has.Length.EqualTo(before.Length));
            const float tolerance = .00002f;
            var buckets = new Dictionary<Vector3Int, List<Vector3>>();
            foreach (var point in after)
            {
                var key = Vector3Int.RoundToInt(point / tolerance);
                if (!buckets.TryGetValue(key, out var points)) buckets.Add(key, points = new List<Vector3>());
                points.Add(point);
            }
            foreach (var point in before)
            {
                var key = Vector3Int.RoundToInt(point / tolerance);
                var matched = false;
                for (var x = -1; x <= 1 && !matched; x++)
                    for (var y = -1; y <= 1 && !matched; y++)
                        for (var z = -1; z <= 1 && !matched; z++)
                            if (buckets.TryGetValue(key + new Vector3Int(x, y, z), out var points))
                                matched = points.Any(p => Vector3.Distance(p, point) < tolerance);
                if (!matched) Assert.Fail("Debris omitted or moved a visible hull vertex at death: " + point);
            }
        }
    }
}

