#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using Asteroids;
using Combat;
using Game.Player.Recorders;
using Ships.Registry;
using Combat.Tethers;
using Combat.Weapons;
using Combat.Weapons.Arsenal;
using Combat.Weapons.Mods;
using Damage;
using NUnit.Framework;
using Ships;
using Ships.Status;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Weapons
{
    /// <summary>
    /// Harpoons ordnance on one prefab. A shot is never cancelled in flight. Trawl is the authored
    /// default: it drags a ship's engines and throws that ship, or slings past an asteroid. Boulder
    /// Sling throws a loose rock, Anchor Pin switches the mount
    /// to a two-point winch, and Whip is the tether mode. Hooking deals no damage. Shooter pulls are
    /// at the center of mass, so a side-mounted muzzle does not yaw it.
    /// </summary>
    [Category("Weapons")]
    public class HarpoonPlayModeTests : PlayModeWorldFixture
    {
        private const string HarpoonPath = "Assets/Prefabs/Weapons/Harpoons.prefab";
        private const string AnchorPinPath = "Assets/Settings/Weapons/Mods/Behaviours/AnchorPin.asset";
        private const string BoulderSlingPath = "Assets/Settings/Weapons/Mods/Behaviours/BoulderSling.asset";
        private const int FlightSteps = 160;

        private readonly List<GameObject> spawned = new();
        private readonly List<Ship> ships = new();

        public override void TearDown()
        {
            foreach (var ship in ships)
                if (ship) Object.DestroyImmediate(ship.gameObject);
            ships.Clear();
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator ReleaseBeforeImpact_DoesNotCancelShot_AndHooksTarget()
        {
            var (_, weapon) = Arm(HarpoonMode.Yank, 200f, Vector3.zero);
            var target = Hull("Target", 80f, Ahead(weapon, 10f), 1f);
            var ammo = weapon.Rounds.AmmoCount;

            Press(weapon);
            Assert.AreEqual(ammo - 1, weapon.Rounds.AmmoCount);
            Assert.IsTrue(weapon.InFlight != null);
            Release(weapon);
            Assert.IsTrue(weapon.InFlight != null, "releasing the trigger leaves the shot in flight");
            Assert.AreEqual(ammo - 1, weapon.Rounds.AmmoCount);

            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the released shot still hooks");
            Assert.AreEqual(0f, target.DamageTaken);
            Assert.IsNull(weapon.Tether);
        }

        [UnityTest]
        public IEnumerator Yank_PullsLighterTargetAfterDelay_WithZeroDamage_NoShooterYaw_AndStockCollisionDamage()
        {
            const float shooterMass = 400f;
            const float targetMass = 70f;
            var (shooter, weapon) = Arm(HarpoonMode.Yank, shooterMass, Vector3.right * 1.25f);
            var delay = Tuned(weapon, "yankDelaySeconds");
            var impulse = Tuned(weapon, "yankImpulse");
            Assert.Greater(delay, Time.fixedDeltaTime * 4f, "test premise: the yank has a visible delay");
            Assert.Greater(impulse, 0f);

            var ship = ShipAt(Ahead(weapon, 40f), targetMass);
            var reach = ExtentAlong(ship, -weapon.FireDirection);
            Assert.Greater(reach, 0f, "test premise: the ship has a hull on the ship layer");
            Park(ship, Ahead(weapon, reach + 10f));
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;
            var expected = impulse / targetMass;

            Press(weapon);
            Release(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks");
            Assert.AreEqual(health, ship.Damage.Health.CurrentValue);
            Assert.AreEqual(shield, ship.Damage.Shield.CurrentValue);

            var quiet = Mathf.Max(0, Mathf.FloorToInt(delay / Time.fixedDeltaTime) - 2);
            for (var i = 0; i < quiet; i++)
            {
                yield return new WaitForFixedUpdate();
                Assert.IsTrue(weapon.HasPendingYank, $"the yank waits, step {i}");
                Assert.Less(Closing(ship.Rigidbody, shooter.Body.worldCenterOfMass), expected * 0.2f);
                Assert.Less(shooter.Body.angularVelocity.magnitude, 0.05f);
            }

            yield return Until(() => !weapon.HasPendingYank, Mathf.CeilToInt(delay / Time.fixedDeltaTime) + 3, "the yank lands");
            Assert.AreEqual(targetMass, ship.Rigidbody.mass, 0.1f);
            Assert.Greater(Closing(ship.Rigidbody, shooter.Body.worldCenterOfMass), expected * 0.45f);
            Assert.Greater(Closing(ship.Rigidbody, shooter.Body.worldCenterOfMass),
                Closing(shooter.Body, ship.Rigidbody.worldCenterOfMass) * 2f);
            Assert.Less(shooter.Body.angularVelocity.magnitude, 0.05f);
            Assert.AreEqual(health, ship.Damage.Health.CurrentValue);
            Assert.AreEqual(shield, ship.Damage.Shield.CurrentValue);
            Assert.AreEqual(1f, ship.Status.SlamDamageScale, 1e-4f);
            Assert.IsNull(weapon.Tether);
        }

        [UnityTest]
        public IEnumerator Yank_SnapsWhenTargetBlinksPastMaxStretchDuringDelay()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Yank, 200f, Vector3.zero);
            var maxStretch = Tuned(weapon, "yankMaxStretch");
            var impulse = Tuned(weapon, "yankImpulse");
            Assert.Greater(maxStretch, 0f, "test premise: a blink past the stretch snaps the yank");
            Assert.Greater(Tuned(weapon, "yankDelaySeconds"), Time.fixedDeltaTime * 4f,
                "test premise: the yank waits long enough to blink");
            Assert.Greater(impulse, 0f);

            var ship = ShipAt(Ahead(weapon, 40f), 200f);
            var reach = ExtentAlong(ship, -weapon.FireDirection);
            Park(ship, Ahead(weapon, reach + 10f));

            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks");
            Assert.IsFalse(ship.Status.Has(StatusEffect.EnginesOut), "engines stay up during the delay");

            var from = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
            var away = GamePlane.WorldDirOnPlane(ship.Rigidbody.worldCenterOfMass - from);
            var dist = Vector3.Distance(from, GamePlane.WorldPointOnPlane(ship.Rigidbody.worldCenterOfMass));
            var dest = GamePlane.WorldPointOnPlane(from + away * (dist + maxStretch + 4f));
            ship.transform.position = dest;
            ship.Rigidbody.position = dest;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            shooter.Body.linearVelocity = Vector3.zero;
            shooter.Body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();

            yield return new WaitForFixedUpdate();
            Assert.IsFalse(weapon.HasPendingYank, "a blink past the stretch snaps the hook");
            Assert.IsNull(weapon.Tether);
            Assert.IsFalse(ship.Status.Has(StatusEffect.EnginesOut));
            Assert.AreEqual(1f, ship.Status.SlamDamageScale, 1e-4f);
            Assert.Less(shooter.Body.linearVelocity.magnitude, impulse / shooter.Body.mass * 0.15f);
            Assert.Less(ship.Rigidbody.linearVelocity.magnitude, impulse / ship.Rigidbody.mass * 0.15f);
        }

        [UnityTest]
        public IEnumerator Yank_ZipsShooterTowardHeavyTarget()
        {
            const float shooterMass = 200f;
            const float targetMass = 10000f;
            var (shooter, weapon) = Arm(HarpoonMode.Yank, shooterMass, Vector3.zero);
            var impulse = Tuned(weapon, "yankImpulse");
            var target = Hull("Heavy", targetMass, Ahead(weapon, 10f), 1f);

            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks the heavy body");
            yield return Until(() => !weapon.HasPendingYank, 40, "the yank lands");

            var shooterSpeed = Closing(shooter.Body, target.Body.worldCenterOfMass);
            Assert.Greater(shooterSpeed, impulse / shooterMass * 0.45f);
            Assert.Less(Closing(target.Body, shooter.Body.worldCenterOfMass), shooterSpeed * 0.25f);
            Assert.AreEqual(0f, target.DamageTaken);
            Assert.Less(shooter.Body.angularVelocity.magnitude, 0.05f);
        }

        [UnityTest]
        public IEnumerator Yank_AppliesEnginesOutToHookedShip()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Yank, 200f, Vector3.zero);
            Assert.Greater(Tuned(weapon, "yankEnginesOutSeconds"), 0f);
            var ship = ShipAt(Ahead(weapon, 40f), 200f);
            var reach = ExtentAlong(ship, -weapon.FireDirection);
            Park(ship, Ahead(weapon, reach + 10f));
            var health = ship.Damage.Health.CurrentValue;
            var shield = ship.Damage.Shield.CurrentValue;

            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks the ship");
            Assert.IsFalse(ship.Status.Has(StatusEffect.EnginesOut), "engines stay up until the yank lands");
            yield return Until(() => !weapon.HasPendingYank, 40, "the yank lands");

            Assert.IsTrue(ship.Status.Has(StatusEffect.EnginesOut));
            Assert.Greater(ship.Status.Remaining(StatusEffect.EnginesOut), 0f);
            Assert.AreEqual(health, ship.Damage.Health.CurrentValue);
            Assert.AreEqual(shield, ship.Damage.Shield.CurrentValue);
            Assert.Less(shooter.Body.angularVelocity.magnitude, 0.05f);
        }

        [UnityTest]
        public IEnumerator Whip_StaysTetheredAtHitDistance_ClampsHighSpeed_AndSecondPressReleasesWithTangentialKick()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Whip, 140f, Vector3.zero);
            var target = Hull("WhipTarget", 50f, Ahead(weapon, 12f), 1f);
            Assert.LessOrEqual(target.Body.mass, shooter.Body.mass * 2f);
            var maxStretch = Tuned(weapon, "whipMaxStretch");
            var kickScale = Tuned(weapon, "whipReleaseKick");
            Assert.Greater(maxStretch, 2f, "test premise: the whip can stretch");
            Assert.Greater(kickScale, 0f, "test premise: the release flings");

            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "the whip hooks");
            var length = weapon.Tether.Length;
            for (var i = 0; i < 6; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(weapon.Tether);
            Assert.That(Vector3.Distance(weapon.Tether.ForcePointA, weapon.Tether.ForcePointB), Is.EqualTo(length).Within(0.75f));

            var between = Blocker((weapon.Tether.ForcePointA + weapon.Tether.ForcePointB) * 0.5f);
            for (var i = 0; i < 4; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(weapon.Tether, "a body between the ends does not cut the rope");
            Object.DestroyImmediate(between);

            var away = GamePlane.WorldDirOnPlane(target.Body.worldCenterOfMass - shooter.Body.worldCenterOfMass);
            var speed = Mathf.Min(16f, maxStretch / (Time.fixedDeltaTime * 12f));
            shooter.Body.linearVelocity = Vector3.zero;
            target.Body.linearVelocity = away * speed;
            for (var i = 0; i < 8; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(weapon.Tether, "separation inside the stretch limit does not snap the whip");
            var separation = Vector3.Dot(target.Body.linearVelocity - shooter.Body.linearVelocity, away);
            Assert.Less(separation, speed * 0.5f);
            Assert.LessOrEqual(Vector3.Distance(weapon.Tether.ForcePointA, weapon.Tether.ForcePointB) - weapon.Tether.Length,
                maxStretch);

            var radial = weapon.Tether.ForcePointB - weapon.Tether.ForcePointA;
            var radialDir = GamePlane.WorldDirOnPlane(radial);
            var tangent = Vector3.Cross(radialDir, GamePlane.Normal).normalized;
            shooter.Body.linearVelocity = Vector3.zero;
            target.Body.linearVelocity = tangent * 10f;
            var expected = TetherLaw.TangentialReleaseKick(target.Body.linearVelocity, shooter.Body.linearVelocity, radial, kickScale);
            var before = target.Body.linearVelocity;
            Press(weapon);
            Assert.IsNull(weapon.Tether);
            Assert.Greater(expected.sqrMagnitude, 0.01f);
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Distance(target.Body.linearVelocity, before + expected), Is.LessThan(0.05f));
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [UnityTest]
        public IEnumerator Whip_SnapsWhenStretchedPastOverloadLimit()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Whip, 140f, Vector3.zero);
            var target = Hull("SnapTarget", 50f, Ahead(weapon, 10f), 1f);
            var maxStretch = Tuned(weapon, "whipMaxStretch");
            Assert.Greater(maxStretch, 0f, "test premise: stretch can snap the whip");

            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "the whip hooks");
            var dir = GamePlane.WorldDirOnPlane(target.Body.position - shooter.Body.position);
            var dest = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass + dir * (weapon.Tether.Length + maxStretch + 4f));
            target.Body.position = dest;
            target.transform.position = dest;
            target.Body.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.IsNull(weapon.Tether);
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [UnityTest]
        public IEnumerator AnchorPin_TwoShotsConnectTwoBodiesWithoutPullingShooter_SpendOneRound_AndBoostSlamDamage()
        {
            var shooter = ShipAt(Vector3.zero, 250f);
            for (var i = 0; i < shooter.Colliders.Length; i++)
                shooter.Colliders[i].enabled = false;
            var weapon = Mount(HarpoonMode.Pin, shooter.transform, Vector3.zero);
            var usage = new HarpoonUsage();
            usage.Bind(weapon);
            usage.Begin();
            Assert.AreEqual(HarpoonMode.Trawl, weapon.Mode, "the prefab stays authored as Trawl");
            Assert.AreEqual(HarpoonMode.Pin, weapon.EffectiveMode);
            var first = Hull("PinA", 90f, shooter.transform.position + weapon.FireDirection * 12f, 0.8f);
            var second = ShipAt(shooter.transform.position + GamePlane.Right * 40f, 90f);
            var reach = ExtentAlong(second, -GamePlane.Right);
            Park(second, shooter.transform.position + GamePlane.Right * (reach + 12f));
            var ammo = weapon.Rounds.AmmoCount;
            var shooterAt = shooter.Body.position;
            var health = second.Damage.Health.CurrentValue;
            var shield = second.Damage.Shield.CurrentValue;
            shooter.Body.linearVelocity = Vector3.zero;
            shooter.Body.angularVelocity = Vector3.zero;

            Press(weapon);
            yield return Until(() => weapon.HasPinAnchor, FlightSteps, "the first pin hooks");
            Assert.AreEqual(ammo - 1, weapon.Rounds.AmmoCount);
            Assert.IsNull(weapon.Tether);
            Assert.AreEqual(1f, shooter.Status.SlamDamageScale, 1e-4f);
            Assert.AreEqual(1f, second.Status.SlamDamageScale, 1e-4f);

            Aim(shooter.transform, shooter.Body, weapon, second.Body.worldCenterOfMass);
            Assert.Greater(Vector3.Dot(weapon.FireDirection, GamePlane.WorldDirOnPlane(second.Body.worldCenterOfMass - weapon.FireOrigin)), 0.99f);
            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "the second pin hooks the other body");
            Assert.AreEqual(ammo - 1, weapon.Rounds.AmmoCount);
            Assert.IsFalse(weapon.HasPinAnchor);
            Assert.IsTrue(weapon.Tether.EndA.Body == first.Body);
            Assert.IsTrue(weapon.Tether.EndB.Body == second.Body);
            Assert.Greater(second.Status.SlamDamageScale, 1f);
            Assert.AreEqual(1f, shooter.Status.SlamDamageScale, 1e-4f);
            CollectionAssert.Contains(second.LiveTethers, weapon.Tether, "the hooked ship reads the pin rope");
            Assert.IsEmpty(shooter.LiveTethers, "the shooter is not on the pin rope");

            var gap = Vector3.Distance(first.Body.position, second.Body.position);
            var closest = gap;
            for (var i = 0; i < 10; i++)
            {
                yield return new WaitForFixedUpdate();
                if (weapon.Tether == null) break;
                closest = Mathf.Min(closest, Vector3.Distance(first.Body.position, second.Body.position));
            }
            Assert.IsNotNull(weapon.Tether);
            Assert.Less(closest, gap - 0.4f);
            Assert.Greater(second.Status.SlamDamageScale, 1f);
            Assert.AreEqual(1f, shooter.Status.SlamDamageScale, 1e-4f);
            Assert.That(Vector3.Distance(shooter.Body.position, shooterAt), Is.LessThan(0.25f));
            Assert.Less(shooter.Body.linearVelocity.magnitude, 0.5f);
            Assert.AreEqual(0f, first.DamageTaken);
            Assert.AreEqual(health, second.Damage.Health.CurrentValue);
            Assert.AreEqual(shield, second.Damage.Shield.CurrentValue);
            usage.End();
            Assert.AreEqual(2, usage.Rows()[0].shots);
            Assert.AreEqual(2, usage.Rows()[0].shipHooks);
            Assert.AreEqual(1, usage.Rows()[0].pins);
            Assert.AreEqual(0, usage.Rows()[0].yanks);
            weapon.enabled = false;
            Assert.IsEmpty(second.LiveTethers, "a disabled mount releases its rope");
            yield return AssertRockSlam(shooter, second, true);
        }

        [UnityTest]
        public IEnumerator AnchorPin_AnchorExpiresIfSecondShotNeverLands()
        {
            var (_, weapon) = Arm(HarpoonMode.Pin, 200f, Vector3.zero);
            var window = Tuned(weapon, "pinWindowSeconds");
            Assert.Greater(window, Time.fixedDeltaTime * 4f, "test premise: the anchor waits");
            var target = Hull("Anchor", 80f, Ahead(weapon, 10f), 1f);

            Press(weapon);
            yield return Until(() => weapon.HasPinAnchor, FlightSteps, "the pin plants an anchor");
            var aliveSteps = Mathf.FloorToInt(window / Time.fixedDeltaTime * 0.4f);
            for (var i = 0; i < aliveSteps; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(weapon.HasPinAnchor, "the anchor waits out its window");
            Assert.IsNull(weapon.Tether);

            var rest = Mathf.CeilToInt(window / Time.fixedDeltaTime) + 3;
            for (var i = 0; i < rest; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsFalse(weapon.HasPinAnchor);
            Assert.IsNull(weapon.Tether);
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [UnityTest]
        public IEnumerator CursorAim_HooksOffAxisTargetWithoutTurningShip()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Yank, 200f, Vector3.zero);
            var target = Hull("OffAxis", 80f, shooter.transform.position + GamePlane.Right * 12f, 2f);
            var rotation = shooter.transform.rotation;

            PressAt(weapon, target.Body.position);
            var shot = weapon.InFlight;
            Assert.IsTrue(shot != null);
            var velocity = shot.GetComponent<Rigidbody>().linearVelocity;
            var aim = GamePlane.WorldDirOnPlane(target.Body.position - weapon.FireOrigin);
            Assert.That(Vector3.Dot(velocity.normalized, aim), Is.GreaterThan(0.95f));
            Assert.That(Vector3.Dot(velocity.normalized, weapon.FireDirection), Is.LessThan(0.2f));
            Assert.That(Quaternion.Angle(shooter.transform.rotation, rotation), Is.LessThan(0.5f));

            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the cursor-aimed shot hooks");
            Assert.That(Quaternion.Angle(shooter.transform.rotation, rotation), Is.LessThan(0.5f));
            Assert.Less(shooter.Body.angularVelocity.magnitude, 0.05f);
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [UnityTest]
        public IEnumerator Yank_AsteroidSlingshotsTangentiallyPastRockEdge()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Yank, 200f, Vector3.zero);
            var usage = new HarpoonUsage();
            usage.Bind(weapon);
            usage.Begin();
            var clearance = Tuned(weapon, "yankRockClearance");
            Assert.Greater(clearance, 0f);
            Assert.Greater(Tuned(weapon, "yankDelaySeconds"), Time.fixedDeltaTime);
            var rock = Hull("Rock", 10000f, Ahead(weapon, 12f), 2f);
            rock.gameObject.layer = LayerIds.Asteroid;
            Physics.SyncTransforms();
            var rockCollider = rock.GetComponent<SphereCollider>();
            var radius = Mathf.Max(rockCollider.bounds.extents.x, rockCollider.bounds.extents.y);
            Assert.Greater(radius, 1f);

            shooter.Body.linearVelocity = GamePlane.Right * 4f;
            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks the rock");

            Vector3 from = default, to = default, hook = default, preVel = default;
            var sampled = false;
            for (var i = 0; i < 40 && weapon.HasPendingYank; i++)
            {
                from = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
                to = GamePlane.WorldPointOnPlane(rock.Body.worldCenterOfMass);
                hook = weapon.GetVisualState().To;
                preVel = shooter.Body.linearVelocity;
                sampled = true;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(sampled, "the yank waited at least one step");
            Assert.IsFalse(weapon.HasPendingYank, "the yank lands");
            var deltaDir = GamePlane.WorldDirOnPlane(shooter.Body.linearVelocity - preVel);
            var radial = GamePlane.WorldDirOnPlane(to - from);
            var planeRadial = GamePlane.WorldDirToPlane(radial);
            var right = GamePlane.PlaneDirToWorld(new Vector2(planeRadial.y, -planeRadial.x));
            var dist = Vector3.Distance(from, to);
            var sinTheta = Mathf.Clamp((radius + clearance) / dist, 0f, 0.96f);
            var expected = TetherLaw.SlingshotDirection(from, preVel, to, hook, radius, clearance);

            Assert.Greater(Vector3.Dot(preVel, right), 0.5f);
            Assert.That(Vector3.Dot(deltaDir, right), Is.EqualTo(sinTheta).Within(0.03f));
            Assert.That(Vector3.Dot(deltaDir, radial), Is.EqualTo(Mathf.Sqrt(1f - sinTheta * sinTheta)).Within(0.03f));
            Assert.Less(Vector3.Dot(deltaDir, radial), 0.98f);
            Assert.That(Vector3.Dot(deltaDir, expected.normalized), Is.GreaterThan(0.99f));
            Assert.Greater(Vector3.Dot(deltaDir, right), 0.15f);
            Assert.AreEqual(0f, rock.DamageTaken);
            usage.End();
            Assert.AreEqual(1, usage.Rows()[0].shots);
            Assert.AreEqual(1, usage.Rows()[0].rockHooks);
            Assert.AreEqual(0, usage.Rows()[0].shipHooks);
            Assert.AreEqual(1, usage.Rows()[0].yanks);
            usage.Bind(null);
            usage.Reset();
            Assert.IsEmpty(usage.Rows());
        }

        [UnityTest]
        public IEnumerator Whip_BoostsTargetRockCollisionDamage_AndNeverPenalizesShooter()
        {
            var shooter = ShipAt(Vector3.zero, 200f);
            for (var i = 0; i < shooter.Colliders.Length; i++)
                shooter.Colliders[i].enabled = false;
            var weapon = Mount(HarpoonMode.Whip, shooter.transform, Vector3.zero);
            var scale = Tuned(weapon, "slamDamageMultiplier");
            var window = Tuned(weapon, "slamWindowSeconds");
            Assert.Greater(scale, 1f);
            Assert.Greater(window, 0.2f);

            var target = ShipAt(Ahead(weapon, 30f), 120f);
            var reach = ExtentAlong(target, -weapon.FireDirection);
            Park(target, Ahead(weapon, reach + 10f));
            shooter.Rigidbody.linearVelocity = Vector3.zero;
            shooter.Rigidbody.angularVelocity = Vector3.zero;

            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "the whip hooks the ship");
            Assert.IsTrue(weapon.Tether.EndB.Ship == target);
            for (var i = 0; i < 4; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(weapon.Tether, "the whip stays up while the vulnerability is live");
            Assert.AreEqual(scale, target.Status.SlamDamageScale, 1e-4f);
            Assert.AreEqual(1f, shooter.Status.SlamDamageScale, 1e-4f);

            var law = new CollisionDamageLaw(0f, 1f, 1f);
            Assert.AreEqual(12f * scale, law.DamageTo(target.Damage, 12f), 1e-3f);
            Assert.AreEqual(12f, law.DamageTo(shooter.Damage, 12f), 1e-3f);

            Press(weapon);
            Assert.IsNull(weapon.Tether);
            Assert.AreEqual(scale, target.Status.SlamDamageScale, 1e-4f);
            Assert.AreEqual(1f, shooter.Status.SlamDamageScale, 1e-4f);
            Assert.AreEqual(12f * scale, law.DamageTo(target.Damage, 12f), 1e-3f);
            Assert.AreEqual(12f, law.DamageTo(shooter.Damage, 12f), 1e-3f);
            yield return AssertRockSlam(shooter, target, true, fixedCover: true);
        }

        [UnityTest]
        public IEnumerator AnchorPin_DropsWaitingAnchorBeyondMaxRange_AndVisualReportsLocalBeacon()
        {
            var (shooter, weapon) = Arm(HarpoonMode.Pin, 200f, Vector3.zero);
            var range = Tuned(weapon, "pinMaxAnchorRange");
            Assert.Greater(range, 0f);
            var target = Hull("Anchor", 80f, Ahead(weapon, 10f), 1f);

            Press(weapon);
            yield return Until(() => weapon.HasPinAnchor, FlightSteps, "the pin plants an anchor");
            Assert.IsTrue(weapon.InFlight == null, "the planted anchor is not the shot still in flight");
            var state = weapon.GetVisualState();
            Assert.IsTrue(state.Active);
            Assert.IsTrue(state.IsBeacon);
            Assert.That(Vector3.Distance(state.From, state.To), Is.LessThan(1e-4f));
            Assert.Greater(Vector3.Distance(state.From, weapon.FireOrigin), 2f);

            var far = GamePlane.WorldPointOnPlane(state.To + GamePlane.Right * (range + 10f));
            shooter.transform.position = far;
            shooter.Body.position = far;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.IsFalse(weapon.HasPinAnchor);
            Assert.IsNull(weapon.Tether);
            Assert.AreEqual(0f, target.DamageTaken);
        }

        [UnityTest]
        public IEnumerator AiGunner_FiresWhenTargetInEnvelope_AndDropsTriggerWhileInFlight()
        {
            var (_, weapon) = Arm(HarpoonMode.Yank, 200f, Vector3.zero);
            var angle = Tuned(weapon, "fireAngleTolerance");
            Assert.Greater(weapon.ProjectileSpeed, 0f);
            Assert.AreEqual(weapon.projectilePrefab.LaunchSpeed, weapon.ProjectileSpeed);
            Assert.AreEqual(Tuned(weapon, "fireDistance"), weapon.FireRange);
            Assert.Greater(angle, 0f);

            var ready = Envelope(weapon.FireRange * 0.5f, angle * 0.5f);
            Assert.IsTrue(weapon.InEnvelope(in ready));
            Assert.IsTrue(weapon.HoldTrigger(ready));

            var wide = Envelope(weapon.FireRange * 0.5f, angle + 1f);
            Assert.IsFalse(weapon.InEnvelope(in wide));
            Assert.IsFalse(weapon.HoldTrigger(wide));

            var far = Envelope(weapon.FireRange + 1f, 0f);
            Assert.IsFalse(weapon.InEnvelope(in far));
            Assert.IsFalse(weapon.HoldTrigger(far));

            var blind = Envelope(weapon.FireRange * 0.5f, 0f, false);
            Assert.IsFalse(weapon.InEnvelope(in blind));
            Assert.IsFalse(weapon.HoldTrigger(blind));

            Hull("AiTarget", 80f, Ahead(weapon, 10f), 1f);
            Press(weapon);
            Assert.IsTrue(weapon.InFlight);
            Assert.IsFalse(weapon.HoldTrigger(ready), "in flight the trigger drops so the next press is a new edge");

            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks");
            Assert.IsTrue(weapon.InFlight == null);
            Assert.IsTrue(weapon.HasPendingYank);
            Assert.IsFalse(weapon.HoldTrigger(ready), "a pending yank keeps the trigger down");
        }

        [UnityTest]
        public IEnumerator Yank_CreditsStockRockDamage_AndRecordsUsage()
        {
            var shooter = ShipAt(Vector3.zero, 200f);
            foreach (var collider in shooter.Colliders) collider.enabled = false;
            var weapon = Mount(HarpoonMode.Yank, shooter.transform, Vector3.zero);
            var usage = new HarpoonUsage();
            usage.Bind(weapon);
            usage.Begin();
            var target = ShipAt(Ahead(weapon, 40f), 200f);
            Park(target, Ahead(weapon, ExtentAlong(target, -weapon.FireDirection) + 10f));

            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "the yank hooks");
            yield return Until(() => !weapon.HasPendingYank, 40, "the yank lands");

            Assert.AreEqual(1f, target.Status.SlamDamageScale);
            Assert.AreEqual(1, usage.Rows()[0].shots);
            Assert.AreEqual(1, usage.Rows()[0].shipHooks);
            Assert.AreEqual(1, usage.Rows()[0].yanks);
            Assert.AreEqual(0, usage.Rows()[0].pins);
            yield return AssertRockSlam(shooter, target, true);
        }

        [UnityTest]
        public IEnumerator UnhookedRockBump_HasNoAttacker()
        {
            var shooter = ShipAt(Vector3.zero, 200f);
            var target = ShipAt(GamePlane.Right * 20f, 200f);
            yield return AssertRockSlam(shooter, target, false);
        }

        [UnityTest]
        public IEnumerator ShooterRockBump_HasNoSelfAttribution()
        {
            var shooter = ShipAt(Vector3.zero, 200f);
            shooter.Status.ApplySlamAttribution(shooter, 1f);
            yield return AssertRockSlam(shooter, shooter, false);
        }

        [UnityTest]
        public IEnumerator Trawl_AppliesEngineDrag_ThrowsShipTowardCursor_SnapsOnBlink_AndSlingshotsAsteroids()
        {
            var shooter = ShipAt(Vector3.zero, 250f);
            foreach (var collider in shooter.Colliders) collider.enabled = false;
            var weapon = Mount(HarpoonMode.Trawl, shooter.transform, Vector3.zero);
            var thrustScale = Tuned(weapon, "trawlThrustScale");
            var maxStretch = Tuned(weapon, "trawlMaxStretch");
            var throwSpeed = Tuned(weapon, "trawlThrowSpeed");
            Assert.Less(thrustScale, 1f, "test premise: the cable drags engines");
            Assert.Greater(maxStretch, 0f, "test premise: a blink past the stretch snaps the cable");
            Assert.Greater(throwSpeed, 0f, "test premise: the second press throws");

            var ship = ShipAt(Ahead(weapon, 40f), 180f);
            Park(ship, Ahead(weapon, ExtentAlong(ship, -weapon.FireDirection) + 10f));
            var targetShield = ship.Damage.Shield.CurrentValue;
            var shooterShield = shooter.Damage.Shield.CurrentValue;

            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "the trawl hooks the ship");
            Assert.IsFalse(weapon.HasPendingYank);
            Assert.IsTrue(weapon.Tether.EndB.Ship == ship);
            for (var i = 0; i < 6; i++)
                yield return new WaitForFixedUpdate();
            Assert.IsNotNull(weapon.Tether, "the cable stays up");
            Assert.AreEqual(thrustScale, ship.Status.ThrustScale, 1e-4f);
            Assert.AreEqual(1f, ship.Status.SlamDamageScale, 1e-4f);
            Assert.AreEqual(targetShield, ship.Damage.Shield.CurrentValue, 1e-3f, "base trawl drains no shield");
            Assert.AreEqual(shooterShield, shooter.Damage.Shield.CurrentValue, 1e-3f, "base trawl restores no shield");

            var from = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
            var away = GamePlane.WorldDirOnPlane(ship.Rigidbody.worldCenterOfMass - from);
            var dist = Vector3.Distance(from, GamePlane.WorldPointOnPlane(ship.Rigidbody.worldCenterOfMass));
            var dest = GamePlane.WorldPointOnPlane(from + away * (dist + maxStretch + 4f));
            ship.transform.position = dest;
            ship.Rigidbody.position = dest;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
            yield return new WaitForFixedUpdate();
            Assert.IsNull(weapon.Tether, "a blink past the stretch snaps the cable");
            Assert.IsFalse(ship.Status.Has(StatusEffect.EnginesOut), "a snap is not a throw");
            Assert.AreEqual(1f, ship.Status.SlamDamageScale, 1e-4f);

            yield return Ready(weapon);
            Park(ship, Ahead(weapon, ExtentAlong(ship, -weapon.FireDirection) + 10f));
            shooter.Body.linearVelocity = Vector3.zero;
            shooter.Body.angularVelocity = Vector3.zero;
            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "the trawl hooks the ship again");
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            shooter.Body.linearVelocity = Vector3.zero;
            var cursor = GamePlane.WorldPointOnPlane(ship.Rigidbody.worldCenterOfMass + GamePlane.Right * 24f);
            var before = ship.Rigidbody.linearVelocity;
            var expected = TetherLaw.WebThrowVelocityChange(weapon.Tether.EndB.CenterOfMass, before,
                weapon.Tether.EndA.CenterOfMass, cursor, Tuned(weapon, "trawlThrowSpeed"), ship.Rigidbody.mass,
                Tuned(weapon, "trawlThrowMaxImpulse"));
            PressAt(weapon, cursor);
            Assert.IsNull(weapon.Tether, "the second press throws and drops the cable");
            Assert.Greater(expected.sqrMagnitude, 1f);
            yield return new WaitForFixedUpdate();
            Assert.That(Vector3.Distance(ship.Rigidbody.linearVelocity, before + expected), Is.LessThan(0.05f));
            var aim = GamePlane.WorldDirOnPlane(cursor - ship.Rigidbody.worldCenterOfMass);
            Assert.That(Vector3.Dot(ship.Rigidbody.linearVelocity.normalized, aim), Is.GreaterThan(0.9f));
            Assert.IsTrue(ship.Status.Has(StatusEffect.EnginesOut));
            Assert.AreEqual(1f, ship.Status.SlamDamageScale, 1e-4f, "a ship throw keeps stock slam damage");
            Assert.AreEqual(targetShield, ship.Damage.Shield.CurrentValue, 1e-3f, "base trawl drains no shield");

            Park(ship, shooter.transform.position + GamePlane.Right * 80f);
            ship.Rigidbody.linearVelocity = Vector3.zero;
            yield return Ready(weapon);
            var clearance = Tuned(weapon, "yankRockClearance");
            Assert.Greater(clearance, 0f);
            var rock = Hull("Rock", 10000f, Ahead(weapon, 12f), 2f);
            rock.gameObject.layer = LayerIds.Asteroid;
            Physics.SyncTransforms();
            var radius = Mathf.Max(rock.GetComponent<SphereCollider>().bounds.extents.x,
                rock.GetComponent<SphereCollider>().bounds.extents.y);
            shooter.Body.linearVelocity = GamePlane.Right * 4f;
            shooter.Body.angularVelocity = Vector3.zero;
            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "an asteroid without Boulder Sling waits to sling");
            Assert.IsNull(weapon.Tether);

            Vector3 slingFrom = default, slingTo = default, hook = default, preVel = default;
            var sampled = false;
            for (var i = 0; i < 40 && weapon.HasPendingYank; i++)
            {
                slingFrom = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
                slingTo = GamePlane.WorldPointOnPlane(rock.Body.worldCenterOfMass);
                hook = weapon.GetVisualState().To;
                preVel = shooter.Body.linearVelocity;
                sampled = true;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(sampled, "the slingshot waited at least one step");
            Assert.IsFalse(weapon.HasPendingYank, "the slingshot lands");
            var deltaDir = GamePlane.WorldDirOnPlane(shooter.Body.linearVelocity - preVel);
            var sling = TetherLaw.SlingshotDirection(slingFrom, preVel, slingTo, hook, radius, clearance);
            Assert.That(Vector3.Dot(deltaDir, sling.normalized), Is.GreaterThan(0.99f));
            Assert.AreEqual(0f, rock.DamageTaken);
            Assert.AreEqual(1f, ship.Status.SlamDamageScale, 1e-4f);
        }

        [UnityTest]
        public IEnumerator BoulderSling_ThrowsDynamicAsteroidWithSlamCredit_AndStillSlingshotsFixedCover()
        {
            var shooter = ShipAt(Vector3.zero, 220f);
            foreach (var collider in shooter.Colliders) collider.enabled = false;
            var weapon = Mount(HarpoonMode.Trawl, shooter.transform, Vector3.zero);
            Hold(weapon, "boulderSling", BoulderSlingPath);
            var scale = Tuned(weapon, "slamDamageMultiplier");
            var throwSpeed = Tuned(weapon, "boulderThrowSpeed");
            Assert.Greater(scale, 1f, "test premise: boulder slam is above stock");
            Assert.Greater(throwSpeed, 0f);

            var law = new CollisionDamageLaw(0f, 0.05f, 1f);
            var boulder = BreakableRock(Ahead(weapon, 12f), 40f, law);
            var enemy = ShipAt(Ahead(weapon, 12f) + GamePlane.Right * 16f, 200f);
            if (enemy.Movement) enemy.Movement.enabled = false;
            DamageInfo? dealt = null;
            enemy.Damage.OnDamaged += applied => dealt ??= applied.Info;
            var contact = boulder.gameObject.AddComponent<ContactDelta>();

            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "Boulder Sling reels the loose rock");
            Assert.IsFalse(weapon.HasPendingYank);
            Assert.IsTrue(weapon.Tether.EndB.Body == boulder.GetComponent<Rigidbody>());
            var cursor = enemy.Body.worldCenterOfMass;
            var before = boulder.GetComponent<Rigidbody>().linearVelocity;
            var expected = TetherLaw.WebThrowVelocityChange(weapon.Tether.EndB.CenterOfMass, before,
                weapon.Tether.EndA.CenterOfMass, cursor, throwSpeed, boulder.GetComponent<Rigidbody>().mass,
                Tuned(weapon, "boulderThrowMaxImpulse"));
            PressAt(weapon, cursor);
            Assert.IsNull(weapon.Tether);
            Assert.Greater(expected.sqrMagnitude, 1f);
            yield return new WaitForFixedUpdate();
            var thrown = boulder.GetComponent<Rigidbody>().linearVelocity;
            var atEnemy = GamePlane.WorldDirOnPlane(cursor - boulder.transform.position);
            Assert.That(Vector3.Dot(thrown.normalized, atEnemy), Is.GreaterThan(0.9f), "the rock launches toward the enemy");

            yield return Until(() => dealt.HasValue, 45, "the thrown rock hits the enemy");
            Assert.Greater(contact.Hits, 0);
            var unscaled = law.Damage(contact.DeltaV);
            Assert.AreEqual(DamageKind.HarpoonSlam, dealt.Value.Kind);
            Assert.AreEqual(shooter.Id, dealt.Value.AttackerId);
            Assert.AreSame(shooter, dealt.Value.Attacker);
            Assert.AreEqual(1f, enemy.Status.SlamDamageScale, 1e-4f);
            Assert.Greater(dealt.Value.Amount, unscaled, "boulder slam is above stock collision damage");
            Assert.AreEqual(unscaled * scale, dealt.Value.Amount, Mathf.Max(0.05f, unscaled * 0.05f));

            yield return Ready(weapon);
            shooter.Body.linearVelocity = Vector3.zero;
            shooter.Body.angularVelocity = Vector3.zero;
            var clearance = Tuned(weapon, "yankRockClearance");
            var cover = FixedCoverRock(Ahead(weapon, 12f), 2f);
            Physics.SyncTransforms();
            var radius = Mathf.Max(cover.GetComponent<Collider>().bounds.extents.x,
                cover.GetComponent<Collider>().bounds.extents.y);
            shooter.Body.linearVelocity = GamePlane.Right * 4f;
            Press(weapon);
            yield return Until(() => weapon.HasPendingYank, FlightSteps, "fixed cover still slings the shooter");
            Assert.IsNull(weapon.Tether);

            Vector3 slingFrom = default, slingTo = default, hook = default, preVel = default;
            var sampled = false;
            for (var i = 0; i < 40 && weapon.HasPendingYank; i++)
            {
                slingFrom = GamePlane.WorldPointOnPlane(shooter.Body.worldCenterOfMass);
                slingTo = GamePlane.WorldPointOnPlane(cover.worldCenterOfMass);
                hook = weapon.GetVisualState().To;
                preVel = shooter.Body.linearVelocity;
                sampled = true;
                yield return new WaitForFixedUpdate();
            }

            Assert.IsTrue(sampled, "the slingshot waited at least one step");
            Assert.IsFalse(weapon.HasPendingYank, "the slingshot lands");
            var deltaDir = GamePlane.WorldDirOnPlane(shooter.Body.linearVelocity - preVel);
            var sling = TetherLaw.SlingshotDirection(slingFrom, preVel, slingTo, hook, radius, clearance);
            Assert.That(Vector3.Dot(deltaDir, sling.normalized), Is.GreaterThan(0.99f));
        }

        [UnityTest]
        public IEnumerator ThrowCue_PreviewsLooseBoulders_ShowsOnAThrowableHook_AndHidesWhenTheThrowIsSpent()
        {
            var shooter = ShipAt(Vector3.zero, 220f);
            shooter.tag = TagNames.Player;
            foreach (var collider in shooter.Colliders) collider.enabled = false;
            var weapon = Mount(HarpoonMode.Trawl, shooter.transform, Vector3.zero);
            Hold(weapon, "boulderSling", BoulderSlingPath);
            Assert.Greater(Tuned(weapon, "boulderThrowSpeed"), 0f);
            var visual = weapon.GetComponent<TetherVisual>();
            Assert.IsTrue(visual != null, "harpoon prefab carries a tether visual");

            var loose = BreakableRock(Ahead(weapon, 12f), 40f, new CollisionDamageLaw(0f, 0.05f, 1f));
            AimCursor(weapon, loose.transform.position);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsTrue(visual.ThrowRingVisible, "a loose rock under the cursor previews the sling");
            Assert.IsFalse(visual.ThrowArrowVisible, "the arrow waits until the rock is hooked");

            var cover = FixedCoverRock(Ahead(weapon, 12f) + GamePlane.Right * 18f, 2f);
            AimCursor(weapon, cover.worldCenterOfMass);
            yield return new WaitForFixedUpdate();
            yield return null;
            Assert.IsFalse(visual.ThrowRingVisible, "fixed cover is not a boulder preview");
            Assert.IsFalse(visual.ThrowArrowVisible);

            Aim(shooter.transform, shooter.Rigidbody, weapon, loose.transform.position);
            PressAt(weapon, loose.transform.position);
            yield return Until(() => weapon.Tether != null, FlightSteps, "Boulder Sling hooks the loose rock");
            yield return null;
            Assert.IsTrue(visual.ThrowRingVisible, "a hooked loose rock shows the throw ring");
            Assert.IsTrue(visual.ThrowArrowVisible, "a hooked loose rock shows the throw arrow");

            var away = GamePlane.WorldDirOnPlane(shooter.Body.worldCenterOfMass - loose.transform.position);
            if (away.sqrMagnitude < 1e-4f) away = GamePlane.Right;
            var thrownTo = shooter.Body.worldCenterOfMass + away * 40f;
            PressAt(weapon, thrownTo);
            Assert.IsNull(weapon.Tether, "the second press throws and drops the cable");
            yield return null;
            Assert.IsFalse(visual.ThrowRingVisible, "the throw drops the ring");
            Assert.IsFalse(visual.ThrowArrowVisible, "the throw drops the arrow");

            loose.gameObject.SetActive(false);
            cover.gameObject.SetActive(false);
            weapon.Behaviours.Set(Array.Empty<WeaponBehaviourMod>());
            shooter.Body.linearVelocity = Vector3.zero;
            shooter.Body.angularVelocity = Vector3.zero;
            yield return Ready(weapon);
            var ship = ShipAt(Ahead(weapon, 40f), 180f);
            Park(ship, Ahead(weapon, ExtentAlong(ship, -weapon.FireDirection) + 10f));
            Press(weapon);
            yield return Until(() => weapon.Tether != null, FlightSteps, "base trawl hooks the ship");
            yield return null;
            Assert.IsTrue(visual.ThrowRingVisible, "a trawled ship shows the throw ring");
            Assert.IsTrue(visual.ThrowArrowVisible, "a trawled ship shows the throw arrow");

            SetTuned(weapon, "trawlThrowSpeed", 0f);
            yield return null;
            Assert.IsFalse(visual.ThrowRingVisible, "a trawl with no throw speed draws no ring");
            Assert.IsFalse(visual.ThrowArrowVisible, "a trawl with no throw speed draws no arrow");
        }

        private IEnumerator AssertRockSlam(Ship shooter, Ship target, bool credited, bool fixedCover = false)
        {
            var dealt = new DamageDealt();
            dealt.Bind(null, () => shooter.Id);
            dealt.Watch(target.Damage, target.Id);
            dealt.Begin();
            var tally = new RunTally();
            tally.Bind(null, () => shooter.Id);
            tally.Watch(target.Damage, target.transform);
            tally.Begin(Time.time);
            var spawns = new SpawnLog();
            spawns.Bind(null, () => shooter.Id);
            spawns.Log(target.Id, target, Time.time);
            target.Damage.OnDeath += (victim, blow) => spawns.MarkDead(victim, blow, Time.time);
            spawns.Begin(Time.time);
            var ledger = new DamageLedger();
            ledger.Bind(target.Damage, null);
            DamageInfo? hit = null;
            target.Damage.OnDeath += (_, blow) => hit = blow;

            var at = GamePlane.Right * 100f;
            Park(target, at);
            var direction = GamePlane.PlaneDirToWorld(Vector2.up);
            var rock = new GameObject("Slam rock") { layer = LayerIds.Asteroid };
            spawned.Add(rock);
            rock.SetActive(false);
            rock.transform.position = at + direction * (ExtentAlong(target, direction) + 3f);
            var body = rock.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            if (fixedCover)
                rock.AddComponent<BoxCollider>().size = Vector3.one * 4f;
            else
                rock.AddComponent<SphereCollider>().radius = 2f;
            var law = new CollisionDamageLaw(0f, 1000f, 1f);
            if (fixedCover)
                rock.AddComponent<FixedCover>().Initialize(law);
            else
                rock.AddComponent<AsteroidController>();
            rock.SetActive(true);
            if (!fixedCover) rock.GetComponent<AsteroidDamage>().Initialize(100f, law);
            Physics.SyncTransforms();
            target.Body.linearVelocity = direction * 30f;

            yield return Until(() => hit.HasValue, 20, "rock collision kills the target");
            var kind = credited ? DamageKind.HarpoonSlam :
                fixedCover ? DamageKind.FixedCoverCollision : DamageKind.Collision;
            Assert.AreEqual(kind, hit.Value.Kind);
            Assert.AreEqual(credited ? shooter.Id : ShipId.Invalid, hit.Value.AttackerId);
            Assert.AreSame(credited ? shooter : null, hit.Value.Attacker);
            Assert.AreEqual(kind, ledger.Rows[0].Kind);
            Assert.AreEqual(credited ? 1 : 0, dealt.Rows.Count);
            Assert.AreEqual(credited ? 1 : 0, tally.Kills);
            if (credited)
            {
                Assert.AreEqual(DamageKind.HarpoonSlam, dealt.Rows[0].Kind);
                Assert.Greater(dealt.Rows[0].Total, 0f);
                Assert.IsTrue(spawns.Entries()[0].KilledByPlayer);
            }
            else if (target != shooter)
                Assert.IsFalse(spawns.Entries()[0].KilledByPlayer);
        }

        private (TestShooter shooter, Harpoons weapon) Arm(HarpoonMode mode, float mass, Vector3 localMuzzle)
        {
            var shooter = Shooter(mass, Vector3.zero);
            var weapon = Mount(mode, shooter.transform, localMuzzle);
            return (shooter, weapon);
        }

        private TestShooter Shooter(float mass, Vector3 at)
        {
            var go = new GameObject("Shooter");
            spawned.Add(go);
            go.transform.SetPositionAndRotation(GamePlane.WorldPointOnPlane(at), GamePlane.Rotation);
            var body = go.AddComponent<Rigidbody>();
            Prepare(body, mass);
            return go.AddComponent<TestShooter>();
        }

        private HookHull Hull(string name, float mass, Vector3 at, float radius)
        {
            var go = new GameObject(name) { layer = LayerIds.Ship };
            spawned.Add(go);
            go.transform.SetPositionAndRotation(GamePlane.WorldPointOnPlane(at), GamePlane.Rotation);
            go.AddComponent<SphereCollider>().radius = radius;
            var body = go.AddComponent<Rigidbody>();
            Prepare(body, mass);
            var hull = go.AddComponent<HookHull>();
            DamageableColliderRegistration.Register(hull);
            return hull;
        }

        private Ship ShipAt(Vector3 at, float mass)
        {
            var ship = ShipTestFactory.CreateShip(TestAssets.LoadCrimsonPrefab(), null, Projectiles, 1,
                GamePlane.WorldPointOnPlane(at), GamePlane.Rotation);
            ships.Add(ship);
            if (ship.Movement) ship.Movement.enabled = false;
            Prepare(ship.Rigidbody, mass);
            return ship;
        }

        private static void Prepare(Rigidbody body, float mass)
        {
            body.useGravity = false;
            body.mass = mass;
            body.linearDamping = 0f;
            body.angularDamping = 0f;
            body.maxLinearVelocity = 500f;
            body.maxAngularVelocity = 50f;
            body.interpolation = RigidbodyInterpolation.None;
            body.constraints = GamePlane.PositionConstraint;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
        }

        private static void Park(Ship ship, Vector3 at)
        {
            var onPlane = GamePlane.WorldPointOnPlane(at);
            ship.transform.position = onPlane;
            ship.Rigidbody.position = onPlane;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private Harpoons Mount(HarpoonMode mode, Transform parent, Vector3 localMuzzle)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<Harpoons>(HarpoonPath);
            Assert.IsNotNull(prefab, HarpoonPath);
            var weapon = Object.Instantiate(prefab, parent);
            weapon.transform.localRotation = Quaternion.identity;
            weapon.transform.localPosition = localMuzzle;
            switch (mode)
            {
                case HarpoonMode.Trawl:
                    Assert.AreEqual(HarpoonMode.Trawl, weapon.EffectiveMode);
                    break;
                case HarpoonMode.Yank:
                    SetAuthoredMode(weapon, HarpoonMode.Yank);
                    Assert.AreEqual(HarpoonMode.Yank, weapon.EffectiveMode);
                    break;
                case HarpoonMode.Pin:
                    var anchorPin = AssetDatabase.LoadAssetAtPath<WeaponBehaviourMod>(AnchorPinPath);
                    Assert.IsNotNull(anchorPin, AnchorPinPath);
                    weapon.Behaviours.Set(new[] { anchorPin });
                    Assert.AreEqual(HarpoonMode.Pin, weapon.EffectiveMode);
                    break;
                case HarpoonMode.Whip:
                    SetAuthoredMode(weapon, HarpoonMode.Whip);
                    Assert.AreEqual(HarpoonMode.Whip, weapon.EffectiveMode);
                    break;
                default:
                    Assert.Fail(mode.ToString());
                    break;
            }
            Assert.IsTrue(weapon.projectilePrefab != null, HarpoonPath);
            Assert.IsTrue(weapon.Rounds != null, HarpoonPath);
            Assert.Greater(weapon.Rounds.AmmoCount, 0, HarpoonPath);
            Assert.Greater(weapon.projectilePrefab.MaxDistance, 8f, HarpoonPath);
            return weapon;
        }

        private static void SetAuthoredMode(Harpoons weapon, HarpoonMode mode)
        {
            var serialized = new SerializedObject(weapon);
            var property = serialized.FindProperty("mode");
            Assert.IsNotNull(property, "mode");
            property.intValue = (int)mode;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static TargetingContext Envelope(float distance, float angle, bool lineOfSight = true) => new()
        {
            distanceToTarget = distance,
            angleToTarget = angle,
            hasLineOfSight = lineOfSight,
        };

        private static Vector3 Ahead(Harpoons weapon, float distance) =>
            weapon.FireOrigin + weapon.FireDirection * distance;

        private static float Tuned(Object component, string field)
        {
            var serialized = new SerializedObject(component);
            var property = serialized.FindProperty(field);
            Assert.IsNotNull(property, field);
            return property.floatValue;
        }

        private static void SetTuned(Object component, string field, float value)
        {
            var serialized = new SerializedObject(component);
            var property = serialized.FindProperty(field);
            Assert.IsNotNull(property, field);
            property.floatValue = value;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static float ExtentAlong(Ship ship, Vector3 direction)
        {
            Physics.SyncTransforms();
            var origin = ship.transform.position;
            var reach = 0f;
            foreach (var collider in ship.Colliders)
            {
                if (!collider || collider.gameObject.layer != LayerIds.Ship) continue;
                var bounds = collider.bounds;
                var along = Vector3.Dot(bounds.center - origin, direction);
                var extent = bounds.extents.x * Mathf.Abs(direction.x)
                    + bounds.extents.y * Mathf.Abs(direction.y)
                    + bounds.extents.z * Mathf.Abs(direction.z);
                reach = Mathf.Max(reach, along + extent);
            }
            return reach;
        }

        private static float Closing(Rigidbody body, Vector3 towardPoint)
        {
            var dir = GamePlane.WorldDirOnPlane(towardPoint - body.worldCenterOfMass);
            return Vector3.Dot(body.linearVelocity, dir);
        }

        private void Press(Harpoons weapon) => PressAt(weapon, Ahead(weapon, 30f));

        private void PressAt(Harpoons weapon, Vector3 targetPoint) =>
            weapon.HandleTrigger(new WeaponCommand { pressed = true, held = true, targetPoint = targetPoint }, Projectiles);

        private void AimCursor(Harpoons weapon, Vector3 targetPoint) =>
            weapon.HandleTrigger(new WeaponCommand { pressed = false, targetPoint = targetPoint }, Projectiles);

        private void Release(Harpoons weapon) =>
            weapon.HandleTrigger(new WeaponCommand { pressed = false, held = false, targetPoint = Ahead(weapon, 30f) }, Projectiles);

        private static void Aim(Transform root, Rigidbody body, Harpoons weapon, Vector3 worldPoint)
        {
            var desired = GamePlane.WorldDirOnPlane(worldPoint - weapon.FireOrigin);
            var angle = Vector3.SignedAngle(weapon.FireDirection, desired, GamePlane.Normal);
            var rotation = Quaternion.AngleAxis(angle, GamePlane.Normal) * root.rotation;
            root.rotation = rotation;
            body.rotation = rotation;
            body.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private GameObject Blocker(Vector3 at)
        {
            var go = new GameObject("Between") { layer = LayerIds.Asteroid };
            spawned.Add(go);
            go.transform.position = GamePlane.WorldPointOnPlane(at);
            var body = go.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            go.AddComponent<SphereCollider>().radius = 0.6f;
            return go;
        }

        private static IEnumerator Until(Func<bool> done, int maxSteps, string label)
        {
            for (var i = 0; i < maxSteps && !done(); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(done(), label);
        }

        private static IEnumerator Ready(Harpoons weapon)
        {
            for (var i = 0; i < 80 && !weapon.CanFire(); i++)
                yield return new WaitForFixedUpdate();
            Assert.IsTrue(weapon.CanFire(), "the harpoon can fire again");
        }

        private static void Hold(Harpoons weapon, string field, string path)
        {
            var mod = AssetDatabase.LoadAssetAtPath<WeaponBehaviourMod>(path);
            Assert.IsNotNull(mod, path);
            var serialized = new SerializedObject(weapon);
            var property = serialized.FindProperty(field);
            Assert.IsNotNull(property, field);
            property.objectReferenceValue = mod;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            weapon.Behaviours.Set(new[] { mod });
            Assert.IsTrue(weapon.Behaviours.Holds(mod));
        }

        private AsteroidDamage BreakableRock(Vector3 at, float mass, CollisionDamageLaw law)
        {
            var rock = new GameObject("Boulder") { layer = LayerIds.Asteroid };
            spawned.Add(rock);
            rock.SetActive(false);
            rock.transform.SetPositionAndRotation(GamePlane.WorldPointOnPlane(at), GamePlane.Rotation);
            rock.transform.localScale = Vector3.one * 4f;
            var body = rock.AddComponent<Rigidbody>();
            Prepare(body, mass);
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
            var collider = rock.AddComponent<MeshCollider>();
            collider.sharedMesh = SphereMesh();
            collider.convex = true;
            rock.AddComponent<AsteroidController>();
            rock.SetActive(true);
            var damage = rock.GetComponent<AsteroidDamage>();
            damage.Initialize(100f, law);
            Physics.SyncTransforms();
            return damage;
        }

        private Rigidbody FixedCoverRock(Vector3 at, float radius)
        {
            var rock = new GameObject("Cover") { layer = LayerIds.Asteroid };
            spawned.Add(rock);
            rock.SetActive(false);
            rock.transform.SetPositionAndRotation(GamePlane.WorldPointOnPlane(at), GamePlane.Rotation);
            var body = rock.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            rock.AddComponent<BoxCollider>().size = Vector3.one * (radius * 2f);
            rock.AddComponent<FixedCover>().Initialize(new CollisionDamageLaw(0f, 0f, 1f));
            rock.SetActive(true);
            Physics.SyncTransforms();
            return body;
        }

        private static Mesh SphereMesh()
        {
            var primitive = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            var mesh = primitive.GetComponent<MeshFilter>().sharedMesh;
            Object.DestroyImmediate(primitive);
            return mesh;
        }

        private sealed class ContactDelta : MonoBehaviour
        {
            public float DeltaV;
            public int Hits;

            private void OnCollisionEnter(Collision collision)
            {
                if (Hits > 0 || collision.gameObject.layer != LayerIds.Ship || !collision.rigidbody) return;
                DeltaV = collision.impulse.magnitude / collision.rigidbody.mass;
                Hits++;
            }
        }

        private sealed class TestShooter : MonoBehaviour, IShooter
        {
            private Rigidbody body;

            public Vector3 Velocity => body.linearVelocity;
            public Rigidbody Body => body;
            public Ships.Registry.ShipId Id => Ships.Registry.ShipId.Invalid;

            private void Awake() => body = GetComponent<Rigidbody>();
        }

        private sealed class HookHull : MonoBehaviour, IDamageable
        {
            public float DamageTaken { get; private set; }
            public Rigidbody Body { get; private set; }

            private void Awake() => Body = GetComponent<Rigidbody>();

            public float TakeDamage(in DamageInfo hit)
            {
                DamageTaken += hit.Amount;
                return 0f;
            }

            private void OnDestroy() => DamageableColliders.Unregister(this);
        }
    }
}
#endif
