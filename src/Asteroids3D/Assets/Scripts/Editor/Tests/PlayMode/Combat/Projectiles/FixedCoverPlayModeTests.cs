using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Asteroids.Fields;
using Combat;
using Combat.Projectiles;
using Damage;
using NUnit.Framework;
using Ships.Registry;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode
{
    [Category("Damage")]
    public sealed class FixedCoverPlayModeTests : PlayModeWorldFixture
    {
        private readonly List<GameObject> spawned = new();
        private AsteroidFieldSettings settings;
        private Mesh mesh;

        private sealed class Recorder : MonoBehaviour, IDamageable
        {
            public float Total { get; private set; }
            public DamageKind Kind { get; private set; }
            public Collider StruckCollider { get; private set; }
            public Vector3 ImpactNormal { get; private set; }
            public Vector3 ImpactImpulse { get; private set; }

            private void OnCollisionEnter(Collision collision)
            {
                if (StruckCollider) return;
                StruckCollider = collision.collider;
                ImpactNormal = collision.GetContact(0).normal;
                ImpactImpulse = collision.impulse;
            }

            public float TakeDamage(in DamageInfo hit)
            {
                Total += hit.Amount;
                Kind = hit.Kind;
                return 0f;
            }

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        private sealed class ShooterStub : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public ShipId Id => ShipId.Invalid;
        }

        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            if (settings) Object.DestroyImmediate(settings);
            if (mesh) Object.DestroyImmediate(mesh);
            base.TearDown();
        }

        private GameObject Make(string name, int layer)
        {
            var host = new GameObject(name) { layer = layer };
            spawned.Add(host);
            return host;
        }

        private FixedCover MakeCover()
        {
            settings = ScriptableObject.CreateInstance<AsteroidFieldSettings>();
            var fieldHost = Make("Field", 0);
            fieldHost.SetActive(false);
            var field = fieldHost.AddComponent<UpdatingAsteroidField>();
            field.settings = settings;
            var host = Make("Cover", LayerIds.Asteroid);
            host.SetActive(false);
            host.AddComponent<Rigidbody>().isKinematic = true;
            var slab = new GameObject("Slab") { layer = LayerIds.Asteroid };
            slab.transform.SetParent(host.transform, false);
            slab.AddComponent<BoxCollider>().size = new Vector3(30f, 1f, 4f);
            var cover = host.AddComponent<FixedCover>();
            field.SetFixedCover(new[] { cover });
            host.SetActive(true);
            return cover;
        }

        private Recorder MakeShip(Vector3 start, bool player, out Rigidbody body)
        {
            var host = Make("Ship", LayerIds.Ship);
            if (player) host.tag = TagNames.Player;
            host.transform.position = start;
            host.AddComponent<SphereCollider>().radius = 0.5f;
            body = host.AddComponent<Rigidbody>();
            body.useGravity = false;
            body.mass = 10f;
            body.linearDamping = 0f;
            body.constraints = RigidbodyConstraints.FreezePositionZ | RigidbodyConstraints.FreezeRotation;
            var recorder = host.AddComponent<Recorder>();
            DamageableColliderRegistration.Register(recorder);
            Physics.SyncTransforms();
            return recorder;
        }

        [Test]
        public void PlacementRefusesConcaveSolidAndEdges_ButAllowsItsOpening()
        {
            var fieldHost = Make("Field", 0);
            fieldHost.SetActive(false);
            var field = fieldHost.AddComponent<UpdatingAsteroidField>();
            var host = Make("ConcaveCover", LayerIds.Asteroid);
            host.SetActive(false);
            host.AddComponent<Rigidbody>().isKinematic = true;
            mesh = ClosedSquareRing();
            host.AddComponent<MeshCollider>().sharedMesh = mesh;
            var cover = host.AddComponent<FixedCover>();
            field.SetFixedCover(new[] { cover });
            host.SetActive(true);
            Physics.SyncTransforms();

            Assert.That(field.AnyObstacleWithin(new Vector2(2f, 0.2f), 0.1f), Is.True,
                "wholly inside the closed shell, too far from every mesh triangle to overlap one");
            Assert.That(field.AnyObstacleWithin(new Vector2(0.9f, 0.2f), 0.2f), Is.True,
                "a sphere in the opening overlaps its inner wall");
            Assert.That(field.AnyObstacleWithin(Vector2.zero, 0.5f), Is.False,
                "the opening is not filled by the mesh bounds");
            Assert.That(field.AnyObstacleWithin(new Vector2(3.2f, 0f), 0.3f), Is.True,
                "a sphere outside the shell overlaps its outer edge");
            Assert.That(field.AnyObstacleWithin(new Vector2(4f, 0f), 0.3f), Is.False);
        }

        private static Mesh ClosedSquareRing()
        {
            var corners = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f),
                new Vector2(1f, 1f), new Vector2(-1f, 1f) };
            var vertices = new Vector3[16];
            for (var i = 0; i < 4; i++)
            {
                var inner = corners[i];
                var outer = inner * 3f;
                vertices[i] = new Vector3(outer.x, outer.y, -1f);
                vertices[i + 4] = new Vector3(inner.x, inner.y, -1f);
                vertices[i + 8] = new Vector3(outer.x, outer.y, 1f);
                vertices[i + 12] = new Vector3(inner.x, inner.y, 1f);
            }

            var triangles = new List<int>();
            void Quad(int a, int b, int c, int d) => triangles.AddRange(new[] { a, b, c, a, c, d });
            for (var i = 0; i < 4; i++)
            {
                var j = (i + 1) % 4;
                Quad(i + 8, j + 8, j + 12, i + 12); // Top.
                Quad(j, i, i + 4, j + 4); // Bottom.
                Quad(i, j, j + 8, i + 8); // Exterior.
                Quad(j + 4, i + 4, i + 12, j + 12); // Interior.
            }
            var ring = new Mesh { vertices = vertices, triangles = triangles.ToArray() };
            ring.RecalculateBounds();
            return ring;
        }

        [UnityTest]
        public IEnumerator SquareShipContact_BlocksAndChargesPlayerCap()
        {
            var cover = MakeCover();
            var ship = MakeShip(new Vector3(0f, -1.2f, 0f), true, out var body);
            body.linearVelocity = Vector3.up * 30f;
            for (var i = 0; i < 5; i++) yield return new WaitForFixedUpdate();

            Assert.That(ship.Total, Is.EqualTo(settings.playerRockHitCap));
            Assert.That(ship.Kind, Is.EqualTo(DamageKind.FixedCoverCollision));
            Assert.That(body.position.y, Is.LessThan(0f));
            Assert.That(body.linearVelocity.y, Is.LessThan(5f));
            Assert.That(cover.transform.position, Is.EqualTo(Vector3.zero));
        }

        [UnityTest]
        public IEnumerator GlanceAtHighSpeed_UsesTheSmallNormalKnock()
        {
            MakeCover();
            var ship = MakeShip(new Vector3(-5f, -1.02f, 0f), false, out var body);
            body.linearVelocity = new Vector3(30f, 1f, 0f);
            for (var i = 0; i < 5; i++) yield return new WaitForFixedUpdate();

            Assert.That(body.position.y, Is.LessThan(-0.5f));
            Assert.That(body.linearVelocity.y, Is.LessThan(0.5f), "the hull contacted the slab");
            Assert.That(body.linearVelocity.x, Is.GreaterThan(20f));
            Assert.That(ship.Total, Is.Zero);
        }

        [UnityTest]
        public IEnumerator AuthoredBreakerBench_GlanceKnocksLessThanSquareContact()
        {
            var sector = TestAssets.RunSector("shoal");
            var field = Object.Instantiate(sector.transform.Find("Shoal Wreck Field").gameObject);
            spawned.Add(field);
            var authored = TestAssets.Load<AsteroidFieldSettings>("Assets/Settings/Asteroids/SparseField.asset");
            var law = new CollisionDamageLaw(authored.graceDeltaV, authored.damagePerDeltaV, 1f,
                authored.playerRockHitCap);
            foreach (var cover in field.GetComponentsInChildren<FixedCover>())
                cover.Initialize(law);
            var bench = field.transform.Find("Breaker yard · cutting bench").GetComponent<FixedCover>();
            var originalPosition = bench.transform.position;
            var originalRotation = bench.transform.rotation;
            Physics.SyncTransforms();

            var (squareStart, squareDirection, glanceStart, glanceDirection, target) = BenchApproaches(bench);
            const float speed = 30f;
            var damages = new float[2];
            var launches = new[] { (squareStart, squareDirection), (glanceStart, glanceDirection) };
            for (var i = 0; i < launches.Length; i++)
            {
                var (start, direction) = launches[i];
                var ship = MakeShip(start, true, out var body);
                body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                body.linearVelocity = direction * speed;
                for (var frame = 0; frame < 8 && !ship.StruckCollider; frame++)
                    yield return new WaitForFixedUpdate();

                Assert.That(ship.StruckCollider, Is.SameAs(target), $"launch {i}: {start}, {direction * speed}");
                var angle = Mathf.Abs(Vector3.Dot(ship.ImpactNormal, direction));
                if (i == 0) Assert.That(angle, Is.GreaterThan(0.8f));
                else Assert.That(angle, Is.LessThan(0.4f));
                var knock = ship.ImpactImpulse.magnitude / body.mass;
                damages[i] = ship.Total;
                Assert.That(ship.Total, Is.EqualTo(law.DamageTo(ship, knock)).Within(0.01f));
                if (ship.Total > 0f) Assert.That(ship.Kind, Is.EqualTo(DamageKind.FixedCoverCollision));
                Assert.That(bench.transform.position, Is.EqualTo(originalPosition));
                Assert.That(bench.transform.rotation, Is.EqualTo(originalRotation));
                TestContext.WriteLine($"{target.name}: start {start}, velocity {direction * speed}, knock {knock:F2}, damage {ship.Total:F2}");
                Object.DestroyImmediate(ship.gameObject);
            }

            Assert.That(damages[0], Is.GreaterThan(damages[1]));

            var shooter = Make("Shooter", 0).AddComponent<ShooterStub>();
            var laser = Object.Instantiate(TestAssets.Load<Laser>("Assets/Prefabs/Weapons/Projectiles/Laser.prefab"),
                squareStart, GamePlane.PlanePose(GamePlane.Normal, squareDirection));
            spawned.Add(laser.gameObject);
            laser.Initialize(shooter);
            laser.Launch(squareDirection, squareStart + squareDirection * 20f);
            laser.GetComponent<Rigidbody>().linearVelocity = squareDirection * 200f;
            IDamageable struck = null;
            laser.Hit += (_, damageable) => struck = damageable;
            for (var i = 0; i < 5 && laser.gameObject.activeSelf; i++)
                yield return new WaitForFixedUpdate();

            Assert.That(struck, Is.SameAs(bench));
            Assert.That(laser.gameObject.activeSelf, Is.False);
        }

        private static (Vector3 squareStart, Vector3 squareDirection, Vector3 glanceStart,
            Vector3 glanceDirection, Collider target) BenchApproaches(FixedCover bench)
        {
            const float radius = 0.5f;
            const float runUp = 2f;
            var mask = LayerIds.Mask(LayerIds.Asteroid);

            bool Sweep(Vector3 from, Vector3 direction, float distance, out RaycastHit hit) =>
                Physics.SphereCast(from, radius, direction, out hit, distance, mask, QueryTriggerInteraction.Ignore);

            var center = bench.transform.Find("Cutting cradle").position;
            center.z = 0f;
            for (var x = -10f; x <= 14f; x += 0.5f)
            {
                var origin = center + new Vector3(x, 22f, 0f);
                if (!Sweep(origin, Vector3.down, 32f, out var face) ||
                    face.collider.attachedRigidbody.gameObject != bench.gameObject || Mathf.Abs(face.normal.z) > 0.1f)
                    continue;

                var touching = origin + Vector3.down * face.distance;
                var normal = new Vector3(face.normal.x, face.normal.y, 0f).normalized;
                var tangent = new Vector3(-normal.y, normal.x, 0f);
                var square = -normal;
                foreach (var side in new[] { -1f, 1f })
                {
                    var glance = (side * tangent - normal * 0.2f).normalized;
                    var squareStart = touching - square * runUp;
                    var glanceStart = touching - glance * runUp;

                    bool ApproachesSameFace(Vector3 start, Vector3 direction)
                    {
                        return !Physics.CheckSphere(start, radius, mask, QueryTriggerInteraction.Ignore) &&
                               Sweep(start, direction, runUp + 0.5f, out var hit) &&
                               hit.collider == face.collider && Vector3.Dot(hit.normal, normal) > 0.96f;
                    }

                    if (ApproachesSameFace(squareStart, square) && ApproachesSameFace(glanceStart, glance) &&
                        Physics.Raycast(squareStart, square, out var shot, runUp + radius + 0.5f,
                            mask, QueryTriggerInteraction.Ignore) && shot.collider == face.collider)
                        return (squareStart, square, glanceStart, glance, face.collider);
                }
            }

            throw new AssertionException("The breaker bench has no exposed face for comparable square and glancing contacts.");
        }

        [UnityTest]
        public IEnumerator FastLaser_StopsAtChildCollider_AndNeverHitsTheShipBehind()
        {
            var cover = MakeCover();
            var ship = MakeShip(new Vector3(0f, 2f, 0f), false, out _);
            var shooter = Make("Shooter", 0).AddComponent<ShooterStub>();
            var laser = Object.Instantiate(TestAssets.Load<Laser>("Assets/Prefabs/Weapons/Projectiles/Laser.prefab"),
                new Vector3(0f, -2f, 0f), GamePlane.PlanePose(GamePlane.Normal, Vector3.up));
            spawned.Add(laser.gameObject);
            laser.Initialize(shooter);
            laser.Launch(Vector3.up, ship.transform.position);
            laser.GetComponent<Rigidbody>().linearVelocity = Vector3.up * 200f;
            IDamageable struck = null;
            laser.Hit += (_, target) => struck = target;
            for (var i = 0; i < 5 && laser.gameObject.activeSelf; i++) yield return new WaitForFixedUpdate();

            Assert.That(struck, Is.SameAs(cover));
            Assert.That(laser.gameObject.activeSelf, Is.False);
            Assert.That(ship.Total, Is.Zero);
            Assert.That(cover.TakeDamage(new DamageInfo(float.MaxValue, DamageKind.Railgun, ShipId.Invalid,
                1f, Vector3.up, Vector3.zero)), Is.Zero);
        }
    }
}
