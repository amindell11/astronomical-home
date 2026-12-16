#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using Combat.Projectiles.Visual;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Damage;
using NUnit.Framework;
using Ships.Damage;
using Ships.Loadout;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Weapons
{
    [Category("Weapons")]
    public class RailgunBeamPlayModeTests : PlayModeWorldFixture
    {
        private const string RailgunPrefabPath = "Assets/Prefabs/Weapons/Railgun.prefab";
        private const string DeepStrikePath = "Assets/Settings/Weapons/Mods/Behaviours/DeepStrike.asset";

        private static readonly Vector3 Aim = GamePlane.PlaneDirToWorld(Vector2.up);
        private static readonly Vector3 Across = GamePlane.PlaneDirToWorld(Vector2.right);

        private readonly List<GameObject> spawned = new();
        private readonly List<IDamageable> struck = new();
        private readonly List<Vector3> hitPoints = new();
        private Railguns railgun;
        private Vector3 beamStart;
        private Vector3 beamEnd;

        /// <summary>Soaks <see cref="Toughness"/> damage, then dies and passes the rest on.</summary>
        private sealed class Soak : MonoBehaviour, IDamageable
        {
            public float Toughness = float.PositiveInfinity;
            public readonly List<DamageInfo> Hits = new();

            public float TakeDamage(in DamageInfo hit)
            {
                Hits.Add(hit);
                var overkill = Mathf.Max(0f, hit.Amount - Toughness);
                Toughness = Mathf.Max(0f, Toughness - hit.Amount);
                return overkill;
            }

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }

        public override void SetUp()
        {
            base.SetUp();
            var prefab = AssetDatabase.LoadAssetAtPath<Railguns>(RailgunPrefabPath);
            Assert.IsNotNull(prefab, $"Failed to load weapon prefab at {RailgunPrefabPath}");
            railgun = Object.Instantiate(prefab, Vector3.zero, GamePlane.Rotation);
            spawned.Add(railgun.gameObject);
            railgun.OnBeamFired += (start, end) => (beamStart, beamEnd) = (start, end);
            railgun.Hit += (point, target) =>
            {
                hitPoints.Add(point);
                struck.Add(target);
            };
        }

        public override void TearDown()
        {
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            struck.Clear();
            hitPoints.Clear();
            base.TearDown();
        }

        private Soak CreateSoak(Vector3 position, float toughness = float.PositiveInfinity, float size = 1f)
        {
            var go = new GameObject("Soak") { layer = LayerIds.Ship };
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = Vector3.one * size;
            var soak = go.AddComponent<Soak>();
            soak.Toughness = toughness;
            DamageableColliderRegistration.Register(soak);
            return soak;
        }

        private Asteroids.AsteroidDamage CreateAbsorbingAsteroid(Vector3 position)
        {
            var go = new GameObject("BackgroundRock") { layer = LayerIds.Asteroid };
            spawned.Add(go);
            go.SetActive(false);
            go.transform.position = position;
            var collider = go.AddComponent<MeshCollider>();
            collider.sharedMesh = UnitSphereMesh();
            collider.convex = true;
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            var damage = go.AddComponent<Asteroids.AsteroidDamage>();
            go.SetActive(true);
            damage.Initialize(1_000_000f, new CollisionDamageLaw(0f, 1f, 1f));
            return damage;
        }

        private static Mesh UnitSphereMesh()
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        private DamageController CreateShip(Vector3 position, float health, float shield)
        {
            var go = new GameObject("Ship") { layer = LayerIds.Ship };
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<BoxCollider>().size = Vector3.one;
            var damage = go.AddComponent<DamageController>();
            damage.PopulateSettings(new ResolvedShipStats { maxHealth = health, maxShield = shield });
            return damage;
        }

        private void Fire()
        {
            Physics.SyncTransforms();
            var fired = 0;
            railgun.OnFire += () => fired++;
            railgun.Charge.Configure(chargeTime: Time.fixedDeltaTime, minChargeToFire: 1f);
            railgun.HandleTrigger(new WeaponCommand { pressed = false, held = true }, Projectiles);
            Assert.AreEqual(1, fired, "one held step reaches full charge and fires");
        }

        private Asteroids.FixedCover CreateCover(Vector3 position)
        {
            var go = new GameObject("Cover") { layer = LayerIds.Asteroid };
            spawned.Add(go);
            go.transform.position = position;
            go.AddComponent<Rigidbody>().isKinematic = true;
            go.AddComponent<BoxCollider>();
            return go.AddComponent<Asteroids.FixedCover>();
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FixedCoverStopsTheBeam_EvenWithDeepStrike(bool deepStrike)
        {
            if (deepStrike)
                railgun.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(DeepStrikePath) });
            var origin = railgun.FireOrigin;
            var cover = CreateCover(origin + Aim * 5f);
            var behind = CreateSoak(origin + Aim * 10f);

            Fire();

            Assert.That(struck, Does.Contain(cover));
            Assert.That(behind.Hits, Is.Empty);
            Assert.That(Vector3.Dot(beamEnd - origin, Aim), Is.LessThan(6f));
        }

        private static float Amount(Soak soak) => soak.Hits[0].Amount;

        private static void AssertSpans(LineRenderer line, Vector3 start, Vector3 end)
        {
            Assert.IsTrue(line.enabled);
            Assert.Less(Vector3.Distance(line.GetPosition(0), start + ShotDepth.Offset), 0.001f);
            Assert.Less(Vector3.Distance(line.GetPosition(1), end + ShotDepth.Offset), 0.001f);
        }

        [UnityTest]
        public IEnumerator ChargeLine_ReachesTheFirstStrike_BrightensWithCharge_AndRestartsAfterAnAbort()
        {
            var line = railgun.GetComponent<LineRenderer>();
            CreateSoak(Aim * 12f);
            Physics.SyncTransforms();
            yield return null;
            Assert.IsFalse(line.enabled, "nothing shows before the trigger");

            railgun.Charge.HandleTrigger(true, railgun.Charge.FullChargeTime * 0.25f);
            yield return null;
            AssertSpans(line, railgun.FireOrigin, railgun.FirstStrikePoint());
            var early = line.startColor.a;

            railgun.Charge.HandleTrigger(true, railgun.Charge.FullChargeTime * 0.5f);
            yield return null;
            Assert.Greater(line.startColor.a, early, "the line brightens as the charge builds");

            railgun.Charge.HandleTrigger(false, Time.fixedDeltaTime);
            Assert.IsFalse(line.enabled, "aborting clears the line before the next rendered frame");
            railgun.Charge.HandleTrigger(true, railgun.Charge.FullChargeTime * 0.25f);
            yield return null;
            Assert.AreEqual(early, line.startColor.a, 0.001f, "the next charge starts over");
        }

        [UnityTest]
        public IEnumerator Shot_DrawsFromMuzzleToStrikeAtOnce_ThenGoes_AndNeverDrawsHeadless()
        {
            var line = railgun.GetComponent<LineRenderer>();
            CreateSoak(Aim * 30f);
            Fire();
            AssertSpans(line, beamStart, beamEnd);
            yield return new WaitForSeconds(railgun.BeamFadeTime + 0.1f);
            Assert.IsFalse(line.enabled);

            railgun.Reset();
            railgun.GetComponent<RailBeamVisual>().ApplyPresentation(false);
            railgun.Charge.HandleTrigger(true, railgun.Charge.FullChargeTime * 0.5f);
            yield return null;
            Assert.IsFalse(line.enabled, "headless runs draw no charge line");
            Fire();
            Assert.IsFalse(line.enabled, "headless runs draw no beam");
        }

        [Test]
        public void KillingBlow_CarriesTheOverkillToTheTargetBehind()
        {
            var weak = CreateShip(Aim * 5f, health: 10f, shield: 5f);
            var behind = CreateSoak(Aim * 10f, toughness: 10f);

            Fire();

            Assert.AreEqual(0f, weak.Health.CurrentValue, "the beam kills the weak ship");
            Assert.That(behind.Hits, Has.Count.EqualTo(1), "the beam pierces to the target behind");
            Assert.AreEqual(railgun.Damage - 15f, Amount(behind), 0.001f, "it arrives with damage less the weak ship's shield + hull");
            CollectionAssert.AreEqual(new IDamageable[] { weak, behind }, struck, "one Hit per target, nearest first");
            Assert.Less(Vector3.Distance(beamEnd, Aim * railgun.BeamRange), 0.001f, "killing the last target too, it runs to full range");
        }

        [Test]
        public void Survivor_BlocksTheTargetBehind_AndEndsTheBeam()
        {
            var survivor = CreateSoak(Aim * 5f);
            var behind = CreateSoak(Aim * 10f);

            Fire();

            Assert.AreEqual(railgun.Damage, Amount(survivor), 0.001f);
            Assert.That(behind.Hits, Is.Empty, "a survivor stops the beam");
            Assert.Less(Vector3.Distance(beamEnd, Aim * 4.5f), 0.01f, "the beam ends on the survivor's near face");
        }

        [Test]
        public void DeepStrike_HitsTheFarthestFirst_AndCarriesTheOverkillBackPastTheNearSurvivor()
        {
            var key = AssetDatabase.LoadAssetAtPath<WeaponBehaviourMod>(DeepStrikePath);
            Assert.IsNotNull(key, DeepStrikePath);
            railgun.Behaviours.Set(new[] { key });
            var rock = CreateSoak(Aim * 5f);
            var far = CreateSoak(Aim * 10f, toughness: 10f);
            Physics.SyncTransforms();
            var predicted = railgun.FirstStrikePoint();
            var deepStrikes = new List<Vector3>();
            railgun.DeepStruck += deepStrikes.Add;

            Fire();

            Assert.That(deepStrikes, Has.Count.EqualTo(1), "only the first strike throws the large spark");
            Assert.Less(Vector3.Distance(deepStrikes[0], Aim * 9.5f), 0.01f, "at the far target");
            Assert.AreEqual(railgun.Damage, Amount(far), 0.001f, "the rock in front no longer shields the far target");
            Assert.AreEqual(railgun.Damage - 10f, Amount(rock), 0.001f, "the overkill comes back to the near rock");
            CollectionAssert.AreEqual(new IDamageable[] { far, rock }, struck, "farthest first");
            Assert.Less(Vector3.Distance(beamEnd, Aim * 9.5f), 0.01f, "the beam reaches the far target's face");
            Assert.Less(Vector3.Distance(predicted, beamEnd), 0.001f, "the aim line ends where the beam reaches");
            var line = railgun.GetComponent<LineRenderer>();
            Assert.Less(Vector3.Distance(line.GetPosition(0), beamEnd + ShotDepth.Offset), 0.001f);
            var zipStart = Vector3.Lerp(beamEnd, beamStart, 0.08f);
            Assert.Less(Vector3.Distance(line.GetPosition(1), zipStart + ShotDepth.Offset), 0.001f,
                "Deep strike starts at the far strike and has only begun zipping back");
        }

        [Test]
        public void DeepStrike_DamagesTheShipBeforeARockBehindIt()
        {
            var key = AssetDatabase.LoadAssetAtPath<WeaponBehaviourMod>(DeepStrikePath);
            Assert.IsNotNull(key, DeepStrikePath);
            railgun.Behaviours.Set(new[] { key });
            var origin = railgun.FireOrigin;
            var ship = CreateShip(origin + Aim * 12f, health: 500f, shield: 0f);
            var rock = CreateAbsorbingAsteroid(origin + Aim * 45f);
            var shipHealth = ship.Health.CurrentValue;
            var rockHealth = rock.Health;
            Physics.SyncTransforms();
            var predicted = railgun.FirstStrikePoint();

            Fire();

            CollectionAssert.AreEqual(new IDamageable[] { ship }, struck,
                "the ship is struck; the rock behind does not eat the beam");
            Assert.AreEqual(shipHealth - railgun.Damage, ship.Health.CurrentValue, 0.001f);
            Assert.AreEqual(rockHealth, rock.Health, 0.001f);
            Assert.Less(Vector3.Distance(beamEnd, origin + Aim * 11.5f), 0.01f, "the beam ends on the ship");
            Assert.Less(Vector3.Distance(predicted, beamEnd), 0.001f, "the aim line ends on that same ship");
        }

        [Test]
        public void DeepStrike_OverkillFromKillingAShip_TravelsBackIntoNearCover_NotBehindTheBeam()
        {
            var key = AssetDatabase.LoadAssetAtPath<WeaponBehaviourMod>(DeepStrikePath);
            Assert.IsNotNull(key, DeepStrikePath);
            railgun.Behaviours.Set(new[] { key });
            var origin = railgun.FireOrigin;
            var nearRock = CreateAbsorbingAsteroid(origin + Aim * 6f);
            var ship = CreateShip(origin + Aim * 12f, health: 10f, shield: 0f);
            var farRock = CreateAbsorbingAsteroid(origin + Aim * 45f);
            var nearHealth = nearRock.Health;
            var farHealth = farRock.Health;
            Physics.SyncTransforms();

            Fire();

            CollectionAssert.AreEqual(new IDamageable[] { ship, nearRock }, struck,
                "overkill travels back along the rendered beam into near cover, never behind the strike");
            Assert.AreEqual(nearHealth - (railgun.Damage - 10f), nearRock.Health, 0.001f);
            Assert.AreEqual(farHealth, farRock.Health, 0.001f, "rock beyond the ship is untouched");
        }

        [Test]
        public void DeepStrike_HitsTheRock_WhenAWreckStandsBehindIt()
        {
            railgun.Behaviours.Set(new[] { TestAssets.Load<WeaponBehaviourMod>(DeepStrikePath) });
            var origin = railgun.FireOrigin;
            var rock = CreateAbsorbingAsteroid(origin + Aim * 6f);
            CreateCover(origin + Aim * 12f);
            var rockHealth = rock.Health;
            Physics.SyncTransforms();
            var predicted = railgun.FirstStrikePoint();

            Fire();

            CollectionAssert.AreEqual(new IDamageable[] { rock }, struck, "the wreck behind does not eat the beam");
            Assert.AreEqual(rockHealth - railgun.Damage, rock.Health, 0.001f);
            Assert.Less(Vector3.Distance(predicted, beamEnd), 0.001f, "the aim line ends on that same rock");
        }

        [Test]
        public void FirstStrikePoint_IsWhereASurvivorEndsTheShot()
        {
            Assert.Less(Vector3.Distance(railgun.FirstStrikePoint(), Aim * railgun.BeamRange), 0.001f, "a clear path is full range");

            CreateSoak(Aim * 5f);
            CreateSoak(Aim * 10f);
            Physics.SyncTransforms();
            var predicted = railgun.FirstStrikePoint();

            Fire();

            Assert.Less(Vector3.Distance(predicted, beamEnd), 0.001f, "the aim line ends where the shot stops");
        }

        [Test]
        public void InvulnerableShip_BlocksTheTargetBehind()
        {
            var ship = CreateShip(Aim * 5f, health: 10f, shield: 0f);
            ship.SetInvulnerability(10f);
            var behind = CreateSoak(Aim * 10f);

            Fire();

            Assert.AreEqual(10f, ship.Health.CurrentValue, "invulnerable: no damage taken");
            CollectionAssert.AreEqual(new IDamageable[] { ship }, struck, "the beam strikes the ship and stops there");
            Assert.That(behind.Hits, Is.Empty);
        }

        [Test]
        public void MultiColliderTarget_CountsOnce()
        {
            var root = new GameObject("TwoHullShip") { layer = LayerIds.Ship };
            spawned.Add(root);
            root.AddComponent<Rigidbody>().isKinematic = true;
            foreach (var along in new[] { 5f, 7f })
            {
                var part = new GameObject("Hull") { layer = LayerIds.Ship };
                part.transform.SetParent(root.transform, false);
                part.transform.position = Aim * along;
                part.AddComponent<BoxCollider>().size = Vector3.one;
            }
            var ship = root.AddComponent<Soak>();
            ship.Toughness = 10f;
            DamageableColliderRegistration.Register(ship);
            var behind = CreateSoak(Aim * 10f);

            Fire();

            Assert.That(ship.Hits, Has.Count.EqualTo(1), "two colliders on one target take one hit");
            Assert.AreEqual(railgun.Damage - 10f, Amount(behind), 0.001f);
        }

        [Test]
        public void TargetBesideTheLine_IsHitWithinBeamRadius_MissedBeyondIt()
        {
            const float size = 0.2f;
            var radius = railgun.BeamRadius;
            Assume.That(radius, Is.GreaterThan(size), "the beam is wider than the probe targets");
            var beyond = CreateSoak(Aim * 3f - Across * (radius + size / 2f + 0.05f), size: size);
            var within = CreateSoak(Aim * 6f + Across * (radius + size / 2f - 0.05f), size: size);

            Fire();

            Assert.That(beyond.Hits, Is.Empty, "a near face 0.05 outside the beam radius is missed");
            Assert.That(within.Hits, Has.Count.EqualTo(1), "a near face 0.05 inside the beam radius is hit");
        }

        [Test]
        public void FirePointTiltedOutOfPlane_StillHitsAnInPlaneTarget()
        {
            railgun.transform.SetPositionAndRotation(GamePlane.Normal * 0.8f,
                Quaternion.AngleAxis(30f, Across) * GamePlane.Rotation);
            Assume.That(Vector3.Angle(railgun.firePoint.up, Aim), Is.EqualTo(30f).Within(0.01f), "the fire point tilts out of the plane");
            var target = CreateSoak(Aim * 10f);

            Fire();

            Assert.That(target.Hits, Has.Count.EqualTo(1), "the beam is cast in the plane");
            Assert.Less(Vector3.Angle(target.Hits[0].HitVelocity, Aim), 0.01f, "the impulse runs along the planar beam");
            Assert.AreEqual(0f, Vector3.Dot(beamStart - GamePlane.Origin, GamePlane.Normal), 0.001f, "beam starts in the plane");
            Assert.AreEqual(0f, Vector3.Dot(beamEnd - GamePlane.Origin, GamePlane.Normal), 0.001f, "beam ends in the plane");
        }

        [Test]
        public void TargetOverlappingTheMuzzle_IsHitAtItsClosestPoint()
        {
            var muzzle = Across * 10f;
            railgun.transform.position = muzzle;
            var target = CreateSoak(muzzle + Aim * 0.3f, size: 0.2f);

            Fire();

            Assert.That(target.Hits, Has.Count.EqualTo(1), "a collider inside the beam's starting sphere is struck");
            Assert.Less(Vector3.Distance(hitPoints[0], muzzle + Aim * 0.2f), 0.001f,
                "the impact sits on the target's near face, not at the zero point the cast reports");
        }
    }
}
#endif
