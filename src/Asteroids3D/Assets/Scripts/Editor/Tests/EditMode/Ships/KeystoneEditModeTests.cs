using System;
using Combat.Targeting;
using Damage;
using Loot;
using Movement;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones;
using Ships.Damage;
using Ships.Keystones.Kits;
using Ships.Loadout;
using Ships.Mods;
using Ships.Registry;
using Substrate;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace Tests.EditMode.Ships
{
    [TestFixture]
    [Category("Ships")]
    public sealed class KeystoneEditModeTests
    {
        private const float Dt = 0.02f;
        private const float Impulse = 2000f;
        private const float Cooldown = 1f;

        private GameObject host;
        private GameObject contact;

        [TearDown]
        public void TearDown()
        {
            if (host) Object.DestroyImmediate(host);
            if (contact)
            {
                if (contact.TryGetComponent<DamageController>(out var damage))
                    DamageableColliders.Unregister(damage);
                Object.DestroyImmediate(contact);
            }
        }

        private const float Window = 0.4f;

        private Dash NewDash() => NewKit<Dash>();

        private T NewKit<T>() where T : Dash
        {
            host = new GameObject(typeof(T).Name);
            var kit = host.AddComponent<T>();
            var so = new SerializedObject(kit);
            so.FindProperty("impulse").floatValue = Impulse;
            so.FindProperty("cooldown").floatValue = Cooldown;
            var window = so.FindProperty("window");
            if (window != null) window.floatValue = Window;
            WireKey(so, "riposte", "Riposte");
            WireKey(so, "shockCounter", "ShockCounter");
            WireKey(so, "batteringRam", "BatteringRam");
            WireKey(so, "chainRam", "ChainRam");
            WireKey(so, "doubleDash", "DoubleDash");
            so.ApplyModifiedPropertiesWithoutUndo();
            return kit;
        }

        private static Kinematics Facing(float yawDeg) => new(Vector2.zero, Vector2.zero, yawDeg, 0f, 0f);

        private static readonly DamageInfo AnyHit = new(10f, DamageKind.Missile, ShipId.Invalid, 0f, Vector3.zero, Vector3.zero);

        [Test]
        public void GuardDash_BlocksEveryHitForItsWindow_ThenNone()
        {
            var guard = NewKit<GuardDash>();
            var kin = Facing(0f);
            Assert.That(guard.Blocks(in AnyHit), Is.False, "nothing is blocked before the first activation");

            guard.Step(in kin, 1f, Dt, out _);
            var steps = 0;
            while (guard.Blocks(in AnyHit))
            {
                guard.Step(in kin, 0f, Dt, out _);
                steps++;
            }
            Assert.That(steps * Dt, Is.EqualTo(Window).Within(Dt), "the guard lasts its window");
            Assert.That(guard.Guarding, Is.False);
        }

        [Test]
        public void GuardDash_ResetClosesAnOpenWindow()
        {
            var guard = NewKit<GuardDash>();
            var kin = Facing(0f);
            guard.Step(in kin, 1f, Dt, out _);
            Assert.That(guard.Guarding, Is.True);

            guard.ResetKeystone();

            Assert.That(guard.Guarding, Is.False, "a respawn never inherits an open window");
            Assert.That(guard.Activations, Is.EqualTo(0));
        }

        [Test]
        public void GuardDash_BlocksEffectsWhileGuarding_AndABlockedEffectFiresNoRiposte()
        {
            var guard = NewKit<GuardDash>();
            guard.Behaviours.Set(new BehaviourMod[] { Key("Riposte") });
            var kin = Facing(0f);
            Assert.That(guard.BlocksEffects, Is.False, "effects land before the dash");

            guard.Step(in kin, 1f, Dt, out _);
            Assert.That(guard.BlocksEffects, Is.True, "nothing sticks while the guard is up");
            guard.NotifyEffectBlocked();
            Assert.That(guard.Ripostes, Is.EqualTo(0), "a blocked effect fires no shot back");

            while (guard.Guarding)
                guard.Step(in kin, 0f, Dt, out _);
            Assert.That(guard.BlocksEffects, Is.False, "effects land again after the window");
        }

        [Test]
        public void RamDash_AbsorbsEveryFrontalHit_ThroughTheBrakeAndTheLiveRam()
        {
            var ram = NewRam();
            var kin = Facing(0f);
            Assert.That(ram.Blocks(Hit(DamageKind.Laser, Vector2.up)), Is.False, "nothing is braced before activating");

            ram.Step(in kin, 1f, Dt, out _);
            Assert.That(ram.Braking, Is.True);
            Assert.That(ram.BlocksEffects, Is.False, "effects stay open during the brake");
            AssertBracesOnlyTheFront("during the brake");

            while (ram.Braking)
                ram.Step(in kin, 0f, Dt, out _);
            Assert.That(ram.RamLive, Is.True);
            Assert.That(ram.BlocksEffects, Is.False, "effects stay open while the ram is live");
            AssertBracesOnlyTheFront("while the ram is live");

            while (ram.RamLive)
                ram.Step(in kin, 0f, Dt, out _);
            Assert.That(ram.Blocks(Hit(DamageKind.Collision, Vector2.up)), Is.False, "an unspent ram expires after its window");

            void AssertBracesOnlyTheFront(string phase)
            {
                foreach (var kind in new[] { DamageKind.Laser, DamageKind.Collision })
                {
                    Assert.That(ram.Blocks(Hit(kind, Vector2.up)), Is.True, $"{kind} ahead of the nose, {phase}");
                    Assert.That(ram.Blocks(Hit(kind, new Vector2(0.8f, 1f))), Is.True, $"{kind} inside the brace angle, {phase}");
                    Assert.That(ram.Blocks(Hit(kind, Vector2.right)), Is.False, $"{kind} beside the ship, {phase}");
                    Assert.That(ram.Blocks(Hit(kind, Vector2.down)), Is.False, $"{kind} behind the ship, {phase}");
                }
            }

            DamageInfo Hit(DamageKind kind, Vector2 dir) => new(10f, kind, ShipId.Invalid, 0f, Vector3.zero,
                ram.Body.worldCenterOfMass + GamePlane.PlaneDirToWorld(dir));
        }

        [Test]
        public void RamDash_BrakesToAFullStop_ThenLaunchesAlongTheNoseAtThatMoment()
        {
            var ram = NewRam();
            var vel = new Vector2(12f, -7f);
            var yaw = 0f;
            var brakeSteps = 0;
            var progress = 0f;
            KeystoneEffect launch = default;
            for (var n = 0; n < 20; n++)
            {
                if (brakeSteps == 10) yaw = 90f;
                var kin = new Kinematics(Vector2.zero, vel, yaw, 0f, 0f);
                var e = ram.Step(in kin, n == 0 ? 1f : 0f, Dt, out _);
                if (brakeSteps == 15)
                {
                    launch = e;
                    break;
                }

                Assert.That(e.Impulse, Is.EqualTo(Vector2.zero));
                Assert.That(ram.HoldsThrottle, Is.True);
                Assert.That(ram.HoldProgress, Is.InRange(progress, 1f));
                progress = ram.HoldProgress;
                vel += e.Acceleration * Dt;
                brakeSteps++;
            }

            Assert.That(brakeSteps, Is.EqualTo(15));
            Assert.That(vel.magnitude, Is.LessThan(1e-4f));
            Assert.That(Vector2.Distance(launch.Impulse, Facing(90f).Forward * ram.Impulse), Is.LessThan(1e-3f));
            Assert.That(ram.RamLive, Is.True);
            Assert.That(ram.HoldsThrottle, Is.False);
            Assert.That(ram.HoldProgress, Is.EqualTo(0f));
        }

        private RamDash NewRam()
        {
            var ram = NewKit<RamDash>();
            var so = new SerializedObject(ram);
            so.FindProperty("impactFeel").objectReferenceValue =
                AssetDatabase.LoadAssetAtPath<RamImpactFeel>("Assets/Settings/Ships/Keystones/RamImpactFeel.asset");
            so.FindProperty("impulse").floatValue = 13500f;
            so.FindProperty("brake").floatValue = 0.3f;
            so.FindProperty("window").floatValue = 0.6f;
            so.FindProperty("hitCooldown").floatValue = Cooldown;
            so.FindProperty("missDump").floatValue = 0f;
            so.FindProperty("sightAngle").floatValue = 15f;
            so.FindProperty("surgeSpeedScale").floatValue = 1f;
            so.FindProperty("surgeAcceleration").floatValue = 0f;
            so.FindProperty("massScale").floatValue = 1f;
            so.ApplyModifiedPropertiesWithoutUndo();
            ram.Initialize(new KeystoneHost(null, host.AddComponent<Rigidbody>(), 1f, new LockChannel()));
            return ram;
        }

        [Test]
        public void RamDash_SurgesHeavyAlongTheLaunchLine_WhileLive()
        {
            var ram = NewRam();
            var so = new SerializedObject(ram);
            so.FindProperty("surgeSpeedScale").floatValue = 1.5f;
            so.FindProperty("surgeAcceleration").floatValue = 25f;
            so.FindProperty("massScale").floatValue = 2f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var kin = Facing(0f);
            KeystoneEffect launch = default;
            for (var n = 0; n < 40 && !ram.RamLive; n++)
                launch = ram.Step(in kin, n == 0 ? 1f : 0f, Dt, out _);

            Assert.That(ram.RamLive, Is.True);
            Assert.That(Vector2.Distance(launch.Impulse, Facing(0f).Forward * (ram.Impulse * 2f)), Is.LessThan(1e-3f));
            Assert.That(launch.Acceleration, Is.EqualTo(Vector2.zero));
            Assert.That(ram.MassScale, Is.EqualTo(2f));
            Assert.That(ram.SpeedScale, Is.EqualTo(1.5f));
            Assert.That(ram.PeakSpeedScale, Is.EqualTo(1.5f));

            var turned = Facing(90f);
            var alongLaunch = Facing(0f).Forward * 25f;
            var step = ram.Step(in turned, 0f, Dt, out _);
            Assert.That(ram.RamLive, Is.True);
            Assert.That(Vector2.Distance(step.Acceleration, alongLaunch), Is.LessThan(1e-3f));
            while (ram.RamLive)
            {
                step = ram.Step(in turned, 0f, Dt, out _);
                if (ram.RamLive)
                    Assert.That(Vector2.Distance(step.Acceleration, alongLaunch), Is.LessThan(1e-3f));
            }

            Assert.That(ram.MassScale, Is.EqualTo(1f));
            Assert.That(ram.SpeedScale, Is.EqualTo(1f));
            Assert.That(step.Acceleration, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void RamDash_Hit_ShortensTheCooldown_FromThePress()
        {
            var ram = NewRam();
            var so = new SerializedObject(ram);
            so.FindProperty("cooldown").floatValue = 7f;
            so.FindProperty("hitCooldown").floatValue = 3.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            contact = new GameObject("Ram contact");
            var collider = contact.AddComponent<BoxCollider>();

            var kin = Facing(0f);
            ram.Step(in kin, 1f, Dt, out _);
            var steps = 0;
            while (ram.Braking)
            {
                ram.Step(in kin, 0f, Dt, out _);
                steps++;
            }

            var before = ram.CooldownRemaining;
            ram.OnContact(new KeystoneContact(
                ShipId.Invalid, 0f, Vector3.zero, collider, null, Vector3.zero, 1f, 0f));
            Assert.That(ram.CooldownRemaining, Is.LessThanOrEqualTo(before), "contact never lengthens the cooldown");
            Assert.That(ram.CooldownRemaining, Is.EqualTo(3.5f - steps * Dt).Within(Dt),
                "contact cuts the cooldown to hitCooldown from the press");
        }

        [Test]
        public void RamDash_Miss_ShedsSurgeSpeed_ThenKeepsTheFullCooldown()
        {
            var ram = NewRam();
            var so = new SerializedObject(ram);
            so.FindProperty("cooldown").floatValue = 7f;
            so.FindProperty("missDump").floatValue = 0.3f;
            so.FindProperty("window").floatValue = 0.45f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var rest = Facing(0f);
            ram.Step(in rest, 1f, Dt, out _, baseMaxSpeed: 21f);
            var steps = 0;
            while (ram.Braking)
            {
                ram.Step(in rest, 0f, Dt, out _, baseMaxSpeed: 21f);
                steps++;
            }

            var vel = new Vector2(30f, 0f);
            var dumpLimit = Mathf.RoundToInt(0.3f / Dt);
            var dumped = 0;
            for (var n = 0; dumped < dumpLimit && n < 80; n++)
            {
                var kin = new Kinematics(Vector2.zero, vel, 0f, 0f, 0f);
                var effect = ram.Step(in kin, 0f, Dt, out _, baseMaxSpeed: 21f);
                steps++;
                if (ram.RamLive)
                    continue;
                vel += effect.Acceleration * Dt;
                dumped++;
                Assert.That(vel.magnitude, Is.GreaterThanOrEqualTo(21f - 1e-3f));
            }

            Assert.That(dumped, Is.EqualTo(dumpLimit), "the miss sheds within its dump");
            Assert.That(vel.magnitude, Is.LessThanOrEqualTo(21f + 1e-3f));
            Assert.That(ram.CooldownRemaining, Is.EqualTo(7f - steps * Dt).Within(Dt),
                "a miss keeps the full cooldown");
        }

        [Test]
        public void RamDash_Damage_FollowsAim_WithSpeedOnlyAdding()
        {
            var ram = NewRam();
            var so = new SerializedObject(ram);
            so.FindProperty("shipDamage").floatValue = 80f;
            so.FindProperty("damageReferenceSpeed").floatValue = 16f;
            so.FindProperty("maxSpeedBonus").floatValue = 1.6f;
            so.FindProperty("aimFullAngle").floatValue = 30f;
            so.FindProperty("aimFloorAngle").floatValue = 75f;
            so.FindProperty("aimFloor").floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();

            contact = new GameObject("Ram target");
            var collider = contact.AddComponent<BoxCollider>();
            var damage = contact.AddComponent<DamageController>();
            damage.PopulateSettings(new ResolvedShipStats
            {
                maxHealth = 1000f,
                maxShield = 10000f,
                shieldRegenRate = 0f,
                shieldRegenDelay = 1f,
            });
            DamageableColliders.Register(damage, new[] { collider });

            var full = ram.ShipDamage;
            Assert.That(Dealt(Off(0f), 0f), Is.EqualTo(full).Within(1e-3f),
                "below the reference speed, a centred ram still deals a full hit");
            Assert.That(Dealt(Off(0f), 16f), Is.EqualTo(full).Within(1e-3f), "the reference speed is a full hit");
            Assert.That(Dealt(Off(0f), 24f), Is.EqualTo(full * 1.5f).Within(1e-3f), "speed between the reference and the cap adds");
            Assert.That(Dealt(Off(0f), 32f), Is.EqualTo(full * 1.6f).Within(1e-3f), "speed adds only up to the bonus");
            Assert.That(Dealt(Off(20f), 0f), Is.EqualTo(full).Within(1e-3f), "inside the full-aim angle");
            Assert.That(Dealt(Off(52.5f), 0f), Is.EqualTo(full * 0.75f).Within(1e-3f),
                "aim eases from a full hit to the floor");
            Assert.That(Dealt(Off(90f), 0f), Is.EqualTo(full * 0.5f).Within(1e-3f), "past the floor angle the clip stays at the floor");
            Assert.That(Dealt(Off(90f), 32f), Is.EqualTo(full * 0.5f * 1.6f).Within(1e-3f), "speed still adds on a poor aim");
            Assert.That(Dealt(Vector2.zero, 0f), Is.EqualTo(full).Within(1e-3f),
                "a target whose centre sits on the ship counts as centred");

            float Dealt(Vector2 planeOffset, float relativeSpeed)
            {
                contact.transform.position = ram.Body.worldCenterOfMass + GamePlane.PlaneDirToWorld(planeOffset);
                Physics.SyncTransforms();
                ram.ResetKeystone();
                var kin = Facing(0f);
                ram.Step(in kin, 1f, Dt, out _);
                while (ram.Braking)
                    ram.Step(in kin, 0f, Dt, out _);
                damage.ResetDamageState();
                var before = damage.Shield.CurrentValue + damage.Health.CurrentValue;
                ram.OnContact(new KeystoneContact(
                    ShipId.Invalid, 1f, Vector3.zero, collider, null, Vector3.zero, 0f, relativeSpeed));
                return before - (damage.Shield.CurrentValue + damage.Health.CurrentValue);
            }

            static Vector2 Off(float angleDeg)
            {
                var rad = angleDeg * Mathf.Deg2Rad;
                return new Vector2(Mathf.Sin(rad), Mathf.Cos(rad)) * 8f;
            }
        }

        [Test]
        public void ChainRam_AShipKill_RefundsTheWholeCooldown([Values] bool held, [Values] bool kills)
        {
            var ram = NewRam();
            var so = new SerializedObject(ram);
            so.FindProperty("cooldown").floatValue = 7f;
            so.FindProperty("hitCooldown").floatValue = 3.5f;
            so.FindProperty("shipDamage").floatValue = 80f;
            so.ApplyModifiedPropertiesWithoutUndo();
            if (held) ram.Behaviours.Set(new BehaviourMod[] { Key("ChainRam") });

            contact = new GameObject("Ram target");
            contact.transform.position = ram.Body.worldCenterOfMass + GamePlane.PlaneDirToWorld(Vector2.up * 3f);
            var collider = contact.AddComponent<BoxCollider>();
            var damage = contact.AddComponent<DamageController>();
            damage.PopulateSettings(new ResolvedShipStats
            {
                maxHealth = kills ? 10f : 1000f,
                maxShield = 1f,
                shieldRegenRate = 0f,
                shieldRegenDelay = 1f,
            });
            DamageableColliders.Register(damage, new[] { collider });
            Physics.SyncTransforms();

            var kin = Facing(0f);
            ram.Step(in kin, 1f, Dt, out _);
            while (ram.Braking)
                ram.Step(in kin, 0f, Dt, out _);
            ram.OnContact(new KeystoneContact(
                ShipId.Invalid, 1f, Vector3.zero, collider, null, Vector3.zero, 1f, 0f));

            Assert.That(damage.Health.CurrentValue <= 0f, Is.EqualTo(kills), "test premise: the ram kills or not");
            Assert.That(ram.Refunds, Is.EqualTo(held && kills ? 1 : 0), "only a whole refund counts for the tell");
            if (held && kills)
            {
                Assert.That(ram.Ready, Is.True, "a kill refunds the whole cooldown");
                return;
            }
            Assert.That(ram.CooldownRemaining, Is.GreaterThan(3f), "only the contact's part refund");
        }

        [Test]
        public void DoubleDash_AFreshPressFiresTheSecondDash_ThenTheCooldownStarts([Values] bool held)
        {
            var guard = NewKit<GuardDash>();
            if (held) guard.Behaviours.Set(new BehaviourMod[] { Key("DoubleDash") });
            Assert.That(guard.Charges, Is.EqualTo(held ? 2 : 1), "the gauge draws an arc per dash");
            var kin = Facing(0f);

            guard.Step(in kin, 1f, Dt, out var first);
            Assert.That(first, Is.True);
            guard.Step(in kin, 1f, Dt, out var heldOn);
            Assert.That(heldOn, Is.False, "the press that dashed, still held, fires nothing");
            guard.Step(in kin, 0f, Dt, out _);
            Assert.That(guard.FollowUpOpen, Is.EqualTo(held), "the gauge shows the second dash's window");
            var impulse = guard.Step(in kin, 1f, Dt, out var second).Impulse;

            Assert.That(second, Is.EqualTo(held), held ? "a fresh press fires the second dash" : "without Double dash the kit cools");
            if (!held) return;
            Assert.That(impulse.magnitude, Is.EqualTo(Impulse).Within(1e-3f), "the second is a full dash");
            Assert.That(guard.Guarding, Is.True, "with its own guard");
            Assert.That(guard.CooldownRemaining, Is.EqualTo(Cooldown).Within(1e-4f), "the cooldown starts from the second");
            Assert.That(guard.FollowUpOpen, Is.False, "the window closes with the second");
            guard.Step(in kin, 0f, Dt, out _);
            guard.Step(in kin, 1f, Dt, out var third);
            Assert.That(third, Is.False, "two dashes, not three");
        }

        [Test]
        public void DoubleDash_AnUnusedSecond_StartsTheCooldownWhenItsWindowCloses()
        {
            const float window = 0.5f;
            var guard = NewKit<GuardDash>();
            var so = new SerializedObject(guard);
            so.FindProperty("doubleDashWindow").floatValue = window;
            so.ApplyModifiedPropertiesWithoutUndo();
            guard.Behaviours.Set(new BehaviourMod[] { Key("DoubleDash") });
            var kin = Facing(0f);

            guard.Step(in kin, 1f, Dt, out _);
            guard.Step(in kin, 0f, Dt, out _);
            Assert.That(guard.Ready, Is.True, "released, the second dash waits");
            var steps = 2;
            while (guard.Ready && steps < 200)
            {
                guard.Step(in kin, 0f, Dt, out _);
                steps++;
            }

            Assert.That(steps * Dt, Is.EqualTo(window).Within(3f * Dt), "the second waits out its window");
            Assert.That(guard.CooldownRemaining, Is.EqualTo(Cooldown).Within(1e-4f), "then the cooldown starts");
            guard.Step(in kin, 1f, Dt, out var late);
            Assert.That(late, Is.False, "a press after the window fires nothing");
        }

        [Test]
        public void Dash_ActivatesOnce_AlongTheNose_ThenWaitsOutItsCooldown()
        {
            var dash = NewDash();
            var kin = Facing(90f);

            var impulse = dash.Step(in kin, 0f, Dt, out var activated).Impulse;
            Assert.That(activated, Is.False, "no press, no dash");
            Assert.That(impulse, Is.EqualTo(Vector2.zero));
            Assert.That(dash.Ready, Is.True, "and no cooldown");

            impulse = dash.Step(in kin, 1f, Dt, out activated).Impulse;
            Assert.That(activated, Is.True);
            Assert.That(Vector2.Distance(impulse, kin.Forward * Impulse), Is.LessThan(1e-3f));
            Assert.That(dash.Ready, Is.False);
            Assert.That(dash.CooldownPct, Is.EqualTo(1f).Within(1e-5f));

            var steps = 0;
            do
            {
                impulse = dash.Step(in kin, 1f, Dt, out activated).Impulse;
                if (!activated) Assert.That(impulse, Is.EqualTo(Vector2.zero), "held input does not re-fire inside the cooldown");
                steps++;
            } while (!activated && steps < 1000);
            Assert.That(activated, Is.True, "held input re-fires once the cooldown has elapsed");
            Assert.That(steps * Dt, Is.EqualTo(Cooldown).Within(Dt));
        }

        private Overdrive NewOverdrive()
        {
            host = new GameObject("Overdrive");
            var kit = host.AddComponent<Overdrive>();
            var so = new SerializedObject(kit);
            so.FindProperty("cooldown").floatValue = 8f;
            so.FindProperty("window").floatValue = 3f;
            so.FindProperty("speedScale").floatValue = 1.35f;
            so.FindProperty("thrustScale").floatValue = 1.5f;
            so.FindProperty("maneuverabilityScale").floatValue = 1.5f;
            WireKey(so, "orbit", "Orbit");
            WireKey(so, "relentless", "Relentless");
            WireKey(so, "afterburnerRibbon", "AfterburnerRibbon");
            so.ApplyModifiedPropertiesWithoutUndo();
            return kit;
        }

        private static void WireKey(SerializedObject kit, string field, string mod)
        {
            var key = kit.FindProperty(field);
            if (key != null)
                key.objectReferenceValue =
                    AssetDatabase.LoadAssetAtPath<KeystoneMod>($"Assets/Settings/Ships/Keystones/Mods/{mod}.asset");
        }

        private static KeystoneMod Key(string mod) =>
            AssetDatabase.LoadAssetAtPath<KeystoneMod>($"Assets/Settings/Ships/Keystones/Mods/{mod}.asset");

        [Test]
        public void Overdrive_ScalesForItsWindow_ThenReleases()
        {
            var kit = NewOverdrive();
            var cruising = new Kinematics(Vector2.zero, new Vector2(0f, 20f), 0f, 0f, 0f);
            Assert.That(kit.SpeedScale, Is.EqualTo(1f));
            Assert.That(kit.ManeuverabilityScale, Is.EqualTo(1f));

            Assert.That(kit.Step(in cruising, 1f, Dt, out var activated, 32f).Impulse, Is.EqualTo(Vector2.zero), "no impulse");
            Assert.That(activated, Is.True);
            Assert.That(kit.SpeedScale, Is.EqualTo(1.35f));
            Assert.That(kit.ThrustScale, Is.EqualTo(1.5f));
            Assert.That(kit.ManeuverabilityScale, Is.EqualTo(1.5f));

            while (kit.Active) kit.Step(in cruising, 0f, Dt, out _, 32f);
            Assert.That(kit.SpeedScale, Is.EqualTo(1f));
            Assert.That(kit.ThrustScale, Is.EqualTo(1f));
            Assert.That(kit.ManeuverabilityScale, Is.EqualTo(1f));
        }

        [Test]
        public void TargetLock_DropsAConcealedTarget_InTheSameCall()
        {
            host = new GameObject("Locked Ship");
            var target = host.AddComponent<Ship>();
            var released = 0;
            target.Lock.Released += () => released++;
            var targetLock = new Combat.Targeting.TargetLock(0.5f, 3f, () => true);
            Assert.That(targetLock.TryStartLock(target), Is.True);

            target.Lock.Conceal();

            Assert.That(targetLock.State, Is.EqualTo(Combat.Targeting.LockState.Idle), "the lock drops the moment its target conceals");
            Assert.That(targetLock.CurrentTarget, Is.Null);
            Assert.That(released, Is.EqualTo(1), "the lock indicator hears the release");
            Assert.That(targetLock.TryStartLock(target), Is.False, "a concealed ship cannot be locked again");

            target.Lock.Reveal();
            Assert.That(targetLock.TryStartLock(target), Is.True, "and can be once revealed");
        }

        [Test]
        public void ActivateOnArrival_ConcealsStealthAtOnce_AndThrowsWhenNotReady()
        {
            var channel = new LockChannel();
            var kit = NewStealth();
            kit.Initialize(new KeystoneHost(null, host.GetComponent<Rigidbody>(), 1f, channel));
            var kin = Facing(0f);

            kit.ActivateOnArrival(in kin);

            Assert.That(kit.Active, Is.True);
            Assert.That(channel.IsConcealed, Is.True);
            Assert.That(kit.Ready, Is.False);
            Assert.That(kit.CooldownRemaining, Is.EqualTo(kit.Cooldown).Within(1e-4f));
            Assert.Throws<InvalidOperationException>(() => kit.ActivateOnArrival(in kin));
        }

        [Test]
        public void Telling_TurnsOnAtTheLead_AndOffWhenTheWindowEndsOrTheShipFires()
        {
            var kin = Facing(0f);
            var kit = NewStealth(window: 1f, tellLead: 0.4f);
            kit.ActivateOnArrival(in kin);
            Assert.That(kit.Telling, Is.False, "the tell waits for the lead");

            kit.Step(in kin, 0f, 0.5f, out _);
            Assert.That(kit.Telling, Is.False, "still short of window - tellLead");
            kit.Step(in kin, 0f, 0.2f, out _);
            Assert.That(kit.Telling, Is.True, "the tell starts at window - tellLead");

            kit.NotifyFired(WeaponSlot.Primary);
            Assert.That(kit.Telling, Is.False, "firing ends the tell");

            kit.ResetKeystone();
            kit.ActivateOnArrival(in kin);
            kit.Step(in kin, 0f, 0.7f, out _);
            Assert.That(kit.Telling, Is.True);
            kit.Step(in kin, 0f, 0.4f, out _);
            Assert.That(kit.Active, Is.False);
            Assert.That(kit.Telling, Is.False, "the window ending ends the tell");
        }

        [Test]
        public void SilentRunning_RunsTheWindowOnlyWhileThrusting([Values] bool held)
        {
            var kit = NewStealth(window: 1f, tellLead: 0.4f);
            if (held) kit.Behaviours.Set(new BehaviourMod[] { Key("SilentRunning") });
            var kin = Facing(0f);
            kit.ActivateOnArrival(in kin);

            kit.Step(in kin, 0f, 1.5f, out _);
            Assert.That(kit.Active, Is.EqualTo(held), held ? "a coast stays hidden" : "without Silent running the window runs on");
            if (!held) return;

            kit.Step(in kin, 0f, 0.5f, out _, thrusting: true);
            Assert.That(kit.Active, Is.True, "half the window spent thrusting");
            Assert.That(kit.Telling, Is.False);
            kit.Step(in kin, 0f, 0.2f, out _, thrusting: true);
            Assert.That(kit.Telling, Is.True, "the tell follows the thrust left");
            kit.Step(in kin, 0f, 0.4f, out _, thrusting: true);
            Assert.That(kit.Active, Is.False, "thrusting spends the rest");
        }

        [Test]
        public void SilentRunning_ShowsTheShipAtItsHardCap_EvenCoasting()
        {
            var kit = NewStealth(window: 1f, tellLead: 0.4f);
            var so = new SerializedObject(kit);
            so.FindProperty("silentRunningCap").floatValue = 3f;
            so.ApplyModifiedPropertiesWithoutUndo();
            kit.Behaviours.Set(new BehaviourMod[] { Key("SilentRunning") });
            var kin = Facing(0f);
            kit.ActivateOnArrival(in kin);

            kit.Step(in kin, 0f, 2.7f, out _);
            Assert.That(kit.Active && kit.Telling, Is.True, "near the cap the hull tells");
            kit.Step(in kin, 0f, 0.4f, out _);
            Assert.That(kit.Active, Is.False, "the cap shows the ship");
        }

        [Test]
        public void QuietOrdnance_OnlyThePrimarysShotsBreakStealth([Values] bool held)
        {
            var kit = NewStealth(window: 10f);
            if (held) kit.Behaviours.Set(new BehaviourMod[] { Key("QuietOrdnance") });
            var kin = Facing(0f);
            kit.ActivateOnArrival(in kin);

            kit.NotifyFired(WeaponSlot.Secondary);
            Assert.That(kit.Active, Is.EqualTo(held), held ? "ordnance leaves quietly" : "without Quiet ordnance any shot shows the ship");
            if (!held) return;
            kit.NotifyFired(WeaponSlot.Primary);
            Assert.That(kit.Active, Is.False, "the primary still breaks stealth");
        }

        [TestCase(100f, 1)]
        [TestCase(6f, 20)]
        public void Ambush_AddsDamageOnlyUpToItsBudget_HoweverTheShotsSpendIt(float shotDamage, int shots)
        {
            const float budget = 45f;
            var kit = NewStealth(window: 10f);
            var so = new SerializedObject(kit);
            so.FindProperty("ambushDamageScale").floatValue = 2f;
            so.FindProperty("ambushBonusBudget").floatValue = budget;
            so.ApplyModifiedPropertiesWithoutUndo();
            kit.Behaviours.Set(new BehaviourMod[] { Key("Ambush") });
            var kin = Facing(0f);
            Assert.That(kit.ShotDamageScale, Is.EqualTo(1f), "no bonus before stealth");
            kit.ActivateOnArrival(in kin);
            Assert.That(kit.ShotDamageScale, Is.EqualTo(2f));

            var bonus = 0f;
            for (var i = 0; i < shots; i++)
                bonus += shotDamage * (kit.ClaimShotDamageScale(shotDamage) - 1f);

            Assert.That(bonus, Is.EqualTo(budget).Within(1e-3f), "the shots share one budget and spend all of it");
            Assert.That(kit.ShotDamageScale, Is.EqualTo(1f), "a spent budget leaves the shots plain");
        }

        private Stealth NewStealth(float window = 1f, float tellLead = 0.4f)
        {
            host = new GameObject("Stealth");
            var body = host.AddComponent<Rigidbody>();
            var kit = host.AddComponent<Stealth>();
            var so = new SerializedObject(kit);
            so.FindProperty("cooldown").floatValue = Cooldown;
            so.FindProperty("window").floatValue = window;
            so.FindProperty("tellLead").floatValue = tellLead;
            WireKey(so, "ambush", "Ambush");
            WireKey(so, "silentRunning", "SilentRunning");
            WireKey(so, "quietOrdnance", "QuietOrdnance");
            so.ApplyModifiedPropertiesWithoutUndo();
            kit.Initialize(new KeystoneHost(null, body, 1f, new LockChannel()));
            return kit;
        }
    }
}
