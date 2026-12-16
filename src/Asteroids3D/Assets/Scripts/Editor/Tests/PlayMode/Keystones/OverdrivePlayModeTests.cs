using System.Collections;
using System.Collections.Generic;
using Damage;
using Combat.Targeting;
using Combat.Weapons.Mods;
using Loot;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Keystones.Kits;
using Ships.Keystones.Tells;
using Ships.Mods;
using Substrate;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("Ships")]
    public class OverdrivePlayModeTests : PlayModeWorldFixture
    {
        private const string ValisPath = "Assets/Prefabs/Ships/Valis.prefab";
        private const string KitPath = "Assets/Prefabs/Keystones/Valis_Overdrive.prefab";
        private const string OrbitPath = "Assets/Settings/Ships/Keystones/Mods/Orbit.asset";
        private const string RelentlessPath = "Assets/Settings/Ships/Keystones/Mods/Relentless.asset";
        private const string RibbonPath = "Assets/Settings/Ships/Keystones/Mods/AfterburnerRibbon.asset";
        private const float RockRadius = 4f;
        private const float Speed = 30f;
        private Ship valis;
        private Ship rival;
        private GameObject kitHost;
        private GameObject rock;
        private GameObject secondRock;

        public override void TearDown()
        {
            ShipTestFactory.DestroyShip(valis);
            ShipTestFactory.DestroyShip(rival);
            if (kitHost) Object.DestroyImmediate(kitHost);
            if (rock) Object.DestroyImmediate(rock);
            if (secondRock) Object.DestroyImmediate(secondRock);
            base.TearDown();
        }

        public enum Pass { Orbiting, NoTurn, TurningAway, NotHeld }

        // The kit flies a point ship past a rock abeam on its left, nose held a little inside the course.
        [Test]
        public void Orbit_BendsTheCourseAroundASkimmedRock_KeepingSpeed_OnlyWhileTurningTowardIt([Values] Pass pass)
        {
            rock = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            rock.layer = LayerIds.Asteroid;
            rock.transform.position = GamePlane.PlanePointToWorld(Vector2.zero);
            rock.transform.localScale = Vector3.one * (RockRadius * 2f);
            kitHost = Object.Instantiate(TestAssets.Load<GameObject>(KitPath));
            var kit = kitHost.GetComponent<Overdrive>();
            var body = new GameObject("Body").AddComponent<Rigidbody>();
            body.transform.SetParent(kitHost.transform);
            kit.Initialize(new KeystoneHost(null, body, 1f, new LockChannel()));
            if (pass != Pass.NotHeld) kit.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(OrbitPath) });
            Physics.SyncTransforms();
            var turn = pass switch { Pass.NoTurn => 0f, Pass.TurningAway => -1f, _ => 1f };

            var dt = Time.fixedDeltaTime;
            var pos = new Vector2(0f, -(RockRadius + 2f));
            var vel = new Vector2(Speed, 0f);
            var closest = float.PositiveInfinity;
            for (var i = 0; i < Mathf.RoundToInt(0.5f / dt); i++)
            {
                var nose = (Vector2)(Quaternion.AngleAxis(20f, Vector3.forward) * vel.normalized);
                var yaw = Mathf.Atan2(-nose.x, nose.y) * Mathf.Rad2Deg;
                var kinematics = new Kinematics(pos, vel, yaw, 0f, 0f);
                vel += kit.Step(in kinematics, i == 0 ? 1f : 0f, dt, out _, Speed, null, turn).Acceleration * dt;
                pos += vel * dt;
                closest = Mathf.Min(closest, pos.magnitude);
            }

            Assert.That(kit.Active, Is.True, "the pass stays inside the window");
            Assert.That(vel.magnitude, Is.EqualTo(Speed).Within(0.01f), "no speed is lost");
            var bend = Vector2.Angle(Vector2.right, vel);
            if (pass != Pass.Orbiting)
            {
                Assert.That(bend, Is.LessThan(0.01f), "the course runs straight on");
                return;
            }
            Assert.That(bend, Is.GreaterThan(90f), "the course bends around the rock");
            Assert.That(closest, Is.GreaterThan(RockRadius + 1f), "skimming it, never into it");
        }

        private static void PutAtRest(Ship ship)
        {
            ship.transform.SetPositionAndRotation(Vector3.zero, GamePlane.Rotation);
            ship.Rigidbody.position = Vector3.zero;
            ship.Rigidbody.rotation = GamePlane.Rotation;
            ship.Rigidbody.linearVelocity = Vector3.zero;
            ship.Rigidbody.angularVelocity = Vector3.zero;
            Physics.SyncTransforms();
        }

        private GameObject Rock(Vector2 at)
        {
            var made = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            made.layer = LayerIds.Asteroid;
            made.transform.position = GamePlane.PlanePointToWorld(at);
            made.transform.localScale = Vector3.one * (RockRadius * 2f);
            return made;
        }

        // Flies the kit straight along +x outside the window, skimming two rocks 2 units off the hull.
        [Test]
        public void Orbit_EachSkimmedRock_StacksSpeedOutsideTheWindow_ThenTheStacksLapse([Values] bool held)
        {
            rock = Rock(new Vector2(20f, RockRadius + 3f));
            secondRock = Rock(new Vector2(60f, -(RockRadius + 3f)));
            kitHost = Object.Instantiate(TestAssets.Load<GameObject>(KitPath));
            var kit = kitHost.GetComponent<Overdrive>();
            var body = new GameObject("Body").AddComponent<Rigidbody>();
            body.transform.SetParent(kitHost.transform);
            kit.Initialize(new KeystoneHost(null, body, 1f, new LockChannel()));
            if (held) kit.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(OrbitPath) });
            var gain = new SerializedObject(kit).FindProperty("skimGain").floatValue;
            Physics.SyncTransforms();

            var dt = Time.fixedDeltaTime;
            var vel = new Vector2(Speed, 0f);
            var yaw = Mathf.Atan2(-vel.x, vel.y) * Mathf.Rad2Deg;
            int Fly(float fromX, float toX)
            {
                var most = 0;
                for (var x = fromX; x < toX; x += Speed * dt)
                {
                    var kinematics = new Kinematics(new Vector2(x, 0f), vel, yaw, 0f, 0f);
                    kit.Step(in kinematics, 0f, dt, out _, Speed);
                    most = Mathf.Max(most, kit.SkimStacks);
                }
                return most;
            }

            Fly(0f, 40f);
            Assert.That(kit.Active, Is.False, "the pass flies outside the window");
            Assert.That(kit.SkimStacks, Is.EqualTo(held ? 1 : 0), "one rock skimmed, one stack");
            Assert.That(kit.SpeedScale, Is.EqualTo(held ? 1f + gain : 1f).Within(1e-4f));
            Assert.That(kit.ThrustScale, Is.EqualTo(held ? 1f + gain : 1f).Within(1e-4f));
            Fly(40f, 80f);
            Assert.That(kit.SkimStacks, Is.EqualTo(held ? 2 : 0), "a second rock stacks on the first");
            Assert.That(kit.SpeedScale, Is.EqualTo(held ? 1f + 2f * gain : 1f).Within(1e-4f));
            Fly(80f, 80f + Speed * 2.5f);
            Assert.That(kit.SkimStacks, Is.EqualTo(0), "away from every rock the stacks lapse");
            Assert.That(kit.SpeedScale, Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator Orbit_TheGhostTell_RunsOverTheWindowsLastStretch_OnlyWhileHeld([Values] bool held)
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            var overdrive = (Overdrive)valis.Keystone;
            if (held) overdrive.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(OrbitPath) });
            var lead = new SerializedObject(overdrive).FindProperty("ghostTellLead").floatValue;
            Assert.That(valis.GetComponentInChildren<OrbitGhostVeil>(), Is.Not.Null, "the kit carries its ghost tell");
            yield return new WaitForFixedUpdate();

            valis.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(overdrive.Active, Is.True);
            var dt = Time.fixedDeltaTime;
            var early = false;
            var late = true;
            var lateSteps = 0;
            for (var since = 0f; overdrive.Active; since += dt)
            {
                var left = overdrive.Window - since;
                if (left > lead + 2f * dt) early |= overdrive.GhostTelling;
                if (left < lead - 2f * dt)
                {
                    late &= overdrive.GhostTelling;
                    lateSteps++;
                }
                yield return new WaitForFixedUpdate();
            }

            Assert.That(early, Is.False, "the tell waits for the lead");
            Assert.That(lateSteps, Is.GreaterThan(0));
            Assert.That(late, Is.EqualTo(held), held ? "the tell runs in the lead" : "without Orbit there is no ghost to tell");
            Assert.That(overdrive.GhostTelling, Is.False, "the window ending ends the tell");
        }

        [UnityTest]
        public IEnumerator Orbit_TheWindowFliesThroughRocks_OnlyWhileHeld([Values] bool held)
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            var overdrive = (Overdrive)valis.Keystone;
            if (held) overdrive.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(OrbitPath) });
            rock = Rock(new Vector2(0f, 12f));
            yield return new WaitForFixedUpdate();

            valis.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(overdrive.Active, Is.True);
            var cameOut = false;
            yield return CoastAtTheRock();
            Assert.That(overdrive.Active, Is.True, "the pass stays inside the window");
            Assert.That(cameOut, Is.EqualTo(held), held ? "the window flies through the rock" : "without Orbit the rock stops the ship");

            while (overdrive.Active) yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            yield return CoastAtTheRock();
            Assert.That(cameOut, Is.False, "after the window the rock stops the ship");

            IEnumerator CoastAtTheRock()
            {
                PutAtRest(valis);
                valis.Rigidbody.linearVelocity = GamePlane.PlaneDirToWorld(new Vector2(0f, 20f));
                cameOut = false;
                for (var i = 0; i < 100 && !cameOut; i++)
                {
                    yield return new WaitForFixedUpdate();
                    cameOut = valis.Kinematics.pos.y > 12f + RockRadius + 2f;
                }
            }
        }

        // The rock lands over the hull mid-window, its centre just ahead, so the window ends inside it.
        [UnityTest]
        public IEnumerator Orbit_AWindowEndingInsideARock_EasesTheHullOutBeforeItGoesSolid()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            var overdrive = (Overdrive)valis.Keystone;
            overdrive.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(OrbitPath) });
            yield return new WaitForFixedUpdate();
            valis.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(overdrive.PassesRocks, Is.True);
            var centre = GamePlane.WorldPointToPlane(valis.Rigidbody.position) + new Vector2(1.5f, 0f);
            rock = Rock(centre);
            Physics.SyncTransforms();
            float Gap() => (GamePlane.WorldPointToPlane(valis.Rigidbody.position) - centre).magnitude;
            var rocks = 1 << LayerIds.Asteroid;
            bool Solid() => (valis.Rigidbody.excludeLayers.value & rocks) == 0;

            while (overdrive.Active) yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            Assert.That(Solid(), Is.False, "the window ended inside the rock: the hull still passes through");

            var startGap = Gap();
            var vel = valis.Rigidbody.linearVelocity;
            var kick = 0f;
            for (var t = 0f; !Solid() && t < 5f; t += Time.fixedDeltaTime)
            {
                yield return new WaitForFixedUpdate();
                kick = Mathf.Max(kick, (valis.Rigidbody.linearVelocity - vel).magnitude);
                vel = valis.Rigidbody.linearVelocity;
            }

            Assert.That(Solid(), Is.True, "clear of the rock, the hull collides again");
            Assert.That(Gap(), Is.GreaterThan(startGap), "eased outward, away from the rock's centre");
            Assert.That(kick, Is.LessThan(1f), "no step's velocity jumps: a nudge, not a depenetration kick");
        }

        [UnityTest]
        public IEnumerator Relentless_GainsMoreSpeedTowardTheNearestEnemy_AndLessAwayFromIt()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            var overdrive = (Overdrive)valis.Keystone;
            var nose = GamePlane.PlaneDirToWorld(valis.Kinematics.Forward);
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), nose * 20f, GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            valis.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();

            var gained = 0f;
            yield return BurnFromRest(enemyAhead: 20f);
            var plain = gained;
            overdrive.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(RelentlessPath) });
            yield return BurnFromRest(enemyAhead: 20f);
            var toward = gained;
            yield return BurnFromRest(enemyAhead: -20f);
            var away = gained;

            Assert.That(overdrive.Active, Is.True, "every burn ran inside the window");
            Assert.That(toward, Is.GreaterThan(plain * 1.05f), "the charge closes on the enemy faster");
            Assert.That(away, Is.LessThan(plain * 0.95f), "and leaves it slower");

            IEnumerator BurnFromRest(float enemyAhead)
            {
                rival.transform.position = rival.Rigidbody.position = nose * enemyAhead;
                PutAtRest(valis);
                for (var i = 0; i < 10; i++)
                {
                    valis.Movement.Drive(new FlightInput { thrust = 1f });
                    yield return new WaitForFixedUpdate();
                }
                gained = valis.Kinematics.Speed;
            }
        }

        [UnityTest]
        public IEnumerator AfterburnerRibbon_LaysWake_BurnsAndSlowsCrossingEnemies_OnlyWhileHeld([Values] bool held)
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), -GamePlane.Right * 100f, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), GamePlane.Right * 100f, GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            valis.Movement.enabled = false;
            rival.Movement.enabled = false;
            rival.Rigidbody.linearDamping = 0f;
            var kit = (Overdrive)valis.Keystone;
            if (held) kit.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(RibbonPath) });

            var dt = Time.fixedDeltaTime;
            void Step(Vector2 at, float press = 0f, float elapsed = 0f)
            {
                var kin = new Kinematics(at, Vector2.right * 30f, -90f, 0f, 0f);
                kit.Step(in kin, press, elapsed > 0f ? elapsed : dt, out _);
            }

            Step(new Vector2(-10f, 0f), 1f);
            Step(new Vector2(-9.5f, 0f));
            Assert.That(kit.RibbonNodes.Count, Is.EqualTo(held ? 1 : 0), "sub-spacing travel does not lay a new point");
            Step(new Vector2(10f, 0f));
            Assert.That(kit.Active, Is.True);
            Assert.That(kit.RibbonNodes.Count, Is.EqualTo(held ? 2 : 0));
            if (held)
                Assert.That(kit.RibbonAge(kit.RibbonNodes[0]), Is.EqualTo(2f * dt).Within(1e-4f));

            var hits = new List<AppliedDamage>();
            rival.Damage.OnDamaged += hits.Add;
            rival.Rigidbody.position = GamePlane.PlanePointToWorld(new Vector2(0f, 0.5f));
            rival.transform.position = rival.Rigidbody.position;
            rival.Rigidbody.linearVelocity = GamePlane.Forward * 5f;
            Physics.SyncTransforms();

            Step(new Vector2(10f, 0f));
            Assert.That(hits.Count, Is.EqualTo(held ? 1 : 0), "crossing the middle of a segment burns, not only near its nodes");
            if (held)
            {
                Assert.That(hits[0].Info.Amount, Is.EqualTo(4.5f).Within(0.01f));
                Assert.That(hits[0].Info.Attacker, Is.EqualTo(valis));
            }
            yield return new WaitForFixedUpdate();
            yield return new WaitForFixedUpdate();
            var speed = Vector3.Dot(rival.Rigidbody.linearVelocity, GamePlane.Forward);
            if (held) Assert.That(speed, Is.LessThan(4.95f));
            else Assert.That(speed, Is.EqualTo(5f).Within(0.01f));

            rival.Rigidbody.position = Vector3.zero;
            rival.transform.position = Vector3.zero;
            rival.Rigidbody.linearVelocity = Vector3.zero;
            Physics.SyncTransforms();
            Step(new Vector2(10f, 0f), elapsed: 0.1f);
            Assert.That(hits.Count, Is.EqualTo(held ? 1 : 0), "no per-step burn");
            Step(new Vector2(10f, 0f), elapsed: 0.16f);
            Assert.That(hits.Count, Is.EqualTo(held ? 2 : 0), "burn ticks again once its interval elapses");

            var tell = kit.GetComponent<AfterburnerRibbonTell>();
            Assert.That(tell, Is.Not.Null);
            tell.ApplyPresentation(false);
            kit.ResetKeystone();
            Assert.That(kit.RibbonNodes, Is.Empty);
            Step(new Vector2(10f, 0f), 1f);
            Assert.That(kit.RibbonNodes.Count, Is.EqualTo(held ? 1 : 0), "a reset begins a new stroke even with presentation off");
        }

        [UnityTest]
        public IEnumerator AfterburnerRibbon_PersistsAfterWindow_AndExpiresOnTheFixedStepClock()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), -GamePlane.Right * 100f, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            valis.Movement.enabled = false;
            var kit = (Overdrive)valis.Keystone;
            kit.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(RibbonPath) });

            var dt = Time.fixedDeltaTime;
            var kin = new Kinematics(Vector2.zero, Vector2.right * 30f, -90f, 0f, 0f);
            kit.Step(in kin, 1f, dt, out _);
            for (var t = dt; t < kit.Window - 2f * dt; t += dt)
                kit.Step(in kin, 0f, dt, out _);
            var last = new Kinematics(Vector2.right * 30f, Vector2.right * 30f, -90f, 0f, 0f);
            kit.Step(in last, 0f, dt, out _);
            Assert.That(kit.Active, Is.True);
            while (kit.Active) kit.Step(in last, 0f, dt, out _);
            Assert.That(kit.RibbonNodes, Is.Not.Empty, "the last wake outlives the active window");
            var tail = kit.RibbonNodes[kit.RibbonNodes.Count - 1];
            Assert.That(tail.Position, Is.EqualTo(last.pos));
            rival = Object.Instantiate(TestAssets.LoadCrimsonPrefab(), GamePlane.PlanePointToWorld(tail.Position), GamePlane.Rotation);
            rival.Initialize(1, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            rival.Movement.enabled = false;
            var hits = new List<AppliedDamage>();
            rival.Damage.OnDamaged += hits.Add;
            Physics.SyncTransforms();
            kit.Step(in last, 0f, dt, out _);
            Assert.That(hits, Has.Count.EqualTo(1), "wake still burns after Overdrive ends");
            while (kit.RibbonAge(tail) < kit.RibbonLifetime - dt)
                kit.Step(in last, 0f, dt, out _);
            Assert.That(kit.RibbonNodes, Is.Not.Empty, "the wake remains until its own age expires");
            kit.Step(in last, 0f, 2f * dt, out _);
            Assert.That(kit.RibbonNodes, Is.Empty);
            var finalHits = hits.Count;
            kit.Step(in last, 0f, 0.3f, out _);
            Assert.That(hits.Count, Is.EqualTo(finalHits), "expired wake no longer burns");
        }

        [UnityTest]
        public IEnumerator Overdrive_FliesPastTheBaseCap_ThenBleedsBackRatherThanSnapping()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            var overdrive = (Overdrive)valis.Keystone;
            var baseCap = valis.Stats.maxSpeed;
            var full = new FlightInput { thrust = 1f };

            for (var i = 0; i < 200; i++)
            {
                valis.Movement.Drive(full);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(valis.Kinematics.Speed, Is.LessThanOrEqualTo(baseCap + 0.01f), "the base cap holds before overdrive");

            valis.Movement.Drive(new FlightInput { thrust = 1f, keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(overdrive.Active, Is.True);
            Assert.That(valis.Dynamics.maxSpeed, Is.EqualTo(baseCap * overdrive.PeakSpeedScale).Within(0.01f), "the live model carries the raised cap");

            var peak = 0f;
            while (overdrive.Active)
            {
                valis.Movement.Drive(full);
                yield return new WaitForFixedUpdate();
                peak = Mathf.Max(peak, valis.Kinematics.Speed);
            }
            Assert.That(peak, Is.GreaterThan(baseCap * 1.15f), "overdrive flies well past the base cap");
            Assert.That(valis.Dynamics.maxSpeed, Is.EqualTo(baseCap).Within(0.01f), "the model returns to base when the window closes");

            for (var i = 0; i < 10; i++)
            {
                valis.Movement.Drive(full);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(valis.Kinematics.Speed, Is.GreaterThan(baseCap + 1f), "0.2 s after the window the speed is still bleeding, not snapped");

            for (var i = 0; i < 150; i++)
            {
                valis.Movement.Drive(full);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(valis.Kinematics.Speed, Is.LessThanOrEqualTo(baseCap + 0.05f), "and settles back at the base cap");
        }

        [UnityTest]
        public IEnumerator Overdrive_ABonusStartingOrEndingAfterTheWindow_LeavesTheSpeedBleeding()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            var bonuses = new LullModStack();
            valis.BindMods(bonuses);
            var damage = TestAssets.Load<WeaponMod>("Assets/Settings/Weapons/Mods/HotRounds.asset");
            var baseCap = valis.Stats.maxSpeed;
            yield return new WaitForFixedUpdate();
            valis.Rigidbody.linearVelocity = GamePlane.PlaneDirToWorld(valis.Kinematics.Forward) * baseCap;
            valis.Movement.Drive(new FlightInput { thrust = 1f, keystone = 1f });
            yield return new WaitForFixedUpdate();
            while (valis.Keystone.Active)
            {
                valis.Movement.Drive(new FlightInput { thrust = 1f });
                yield return new WaitForFixedUpdate();
            }
            valis.Movement.Drive(default);
            Assert.That(valis.Rigidbody.linearVelocity.magnitude, Is.GreaterThan(baseCap * 1.15f), "test premise: the boost leaves extra speed");

            foreach (var change in new System.Action<LullMod>[] { bonuses.Add, bonuses.Remove })
            {
                var before = valis.Rigidbody.linearVelocity.magnitude;
                change(damage);
                yield return new WaitForFixedUpdate();
                yield return new WaitForFixedUpdate();
                var lost = before - valis.Rigidbody.linearVelocity.magnitude;
                Assert.That(lost, Is.LessThan(0.5f * (before - baseCap)), "a damage bonus does not cut the extra speed");
            }
        }

        [UnityTest]
        public IEnumerator Overdrive_TurnsAndStrafesHarderInTheWindow_ThenAsBefore()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            var planned = valis.Dynamics;

            (float strafe, float turn) reached = default;
            yield return SwerveFromRest(press: 0f);
            var before = reached;
            yield return SwerveFromRest(press: 1f);
            var during = reached;
            Assert.That(valis.Keystone.Active, Is.True);
            Assert.That(valis.Dynamics.maxStrafeAcc, Is.GreaterThan(planned.maxStrafeAcc), "the solver plans with the harder strafe");
            Assert.That(valis.Dynamics.yawTorque, Is.GreaterThan(planned.yawTorque), "and the harder turn");
            Assert.That(valis.Rigidbody.maxAngularVelocity, Is.EqualTo(valis.Dynamics.maxYawRate).Within(.001f), "the body turns at the rate the solver plans with");
            while (valis.Keystone.Active) yield return new WaitForFixedUpdate();
            yield return SwerveFromRest(press: 0f);
            var after = reached;

            Assert.That(during.strafe, Is.GreaterThan(before.strafe * 1.1f), "strafes harder in the window");
            Assert.That(during.turn, Is.GreaterThan(before.turn * 1.1f), "turns harder in the window");
            Assert.That(after.strafe, Is.EqualTo(before.strafe).Within(2f).Percent, "strafes as before once it ends");
            Assert.That(after.turn, Is.EqualTo(before.turn).Within(2f).Percent, "turns as before once it ends");

            IEnumerator SwerveFromRest(float press)
            {
                PutAtRest(valis);
                for (var i = 0; i < 10; i++)
                {
                    valis.Movement.Drive(new FlightInput { strafe = 1f, yawTorque = 1f, keystone = press });
                    yield return new WaitForFixedUpdate();
                }
                reached = (valis.Kinematics.Speed, Mathf.Abs(valis.Kinematics.yawRate));
            }
        }

        [UnityTest]
        public IEnumerator ResetDuringOverdrive_RestoresTheBaseCaps()
        {
            valis = Object.Instantiate(TestAssets.Load<Ship>(ValisPath), Vector3.zero, GamePlane.Rotation);
            valis.Initialize(0, 0, Projectiles);
            yield return new WaitForFixedUpdate();
            valis.Movement.Drive(new FlightInput { thrust = 1f, keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(valis.Rigidbody.maxLinearVelocity, Is.GreaterThan(valis.Stats.maxSpeed), "overdrive raised the cap");
            Assert.That(valis.Rigidbody.maxAngularVelocity, Is.GreaterThan(valis.Stats.maxYawRate * Mathf.Deg2Rad));

            valis.ResetShip();

            Assert.That(valis.Rigidbody.maxLinearVelocity, Is.EqualTo(valis.Stats.maxSpeed), "an in-place respawn starts at the base cap");
            Assert.That(valis.Rigidbody.maxAngularVelocity, Is.EqualTo(valis.Stats.maxYawRate * Mathf.Deg2Rad));
            Assert.That(valis.MaxYawRate, Is.EqualTo(valis.Stats.maxYawRate));
            Assert.That(valis.Dynamics.yawTorque, Is.EqualTo(valis.Stats.yawTorque));
            Assert.That(valis.Dynamics.maxStrafeAcc, Is.EqualTo(valis.Stats.maxStrafeForce));
        }
    }
}
