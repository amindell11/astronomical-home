#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using AI.Jobs.Search;
using AI.Strategy;
using Combat;
using Combat.Projectiles;
using Combat.Weapons;
using Loot;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Keystones.Kits;
using Ships.Mods;
using Ships.Status;
using Substrate;
using Tests.Common;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace Tests.PlayMode.Keystones
{
    [Category("AI")]
    public class StealthPlayModeTests : AIIntegrationFixture
    {
        private const string NightshadePath = "Assets/Prefabs/Ships/Nightshade.prefab";
        private const string MissilePath = "Assets/Prefabs/Weapons/Projectiles/MissileProjectile.prefab";
        private const string AmbushPath = "Assets/Settings/Ships/Keystones/Mods/Ambush.asset";
        private const string SilentRunningPath = "Assets/Settings/Ships/Keystones/Mods/SilentRunning.asset";
        private const string QuietOrdnancePath = "Assets/Settings/Ships/Keystones/Mods/QuietOrdnance.asset";

        private readonly List<GameObject> spawned = new();
        private Ship nightshade;
        private Stealth stealth;

        private sealed class StubShooter : MonoBehaviour, IShooter
        {
            public Vector3 Velocity => Vector3.zero;
            public Rigidbody Body => null;
            public global::Ships.Registry.ShipId Id => global::Ships.Registry.ShipId.Invalid;
        }

        public override void TearDown()
        {
            ShipTestFactory.DestroyShip(nightshade);
            foreach (var go in spawned)
                if (go) Object.DestroyImmediate(go);
            spawned.Clear();
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator Stealth_BreaksAMissilesTrack_OnTheStepItStarts_AndPays()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            var missile = LaunchTrackingMissile(GamePlane.WorldPointToPlane(nightshade.transform.position) - new Vector2(0f, 9f));
            yield return new WaitForFixedUpdate();
            Assert.That(nightshade.Lock.Trackers, Has.Count.EqualTo(1));

            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();

            Assert.That(stealth.Active, Is.True);
            Assert.That(nightshade.Lock.IsConcealed, Is.True);
            Assert.That(nightshade.Lock.Trackers, Is.Empty, "the track breaks on the step stealth starts");
            Assert.That(missile.gameObject.activeSelf, Is.True, "the missile flies on, lost");
            Assert.That(stealth.PaidActivations, Is.EqualTo(1), "breaking a track pays");
        }

        [UnityTest]
        public IEnumerator ScriptedEnemy_LosesTheNightshade_AndItsCombatExitGraceRuns()
        {
            var (_, cmdr) = CreateAIShip(Vector3.zero, team: 0);
            yield return SpawnNightshade(new Vector3(12f, 0f, 0f), team: 1);

            var deadline = Time.realtimeSinceStartup + 5f;
            while (cmdr.context?.Senses.HasTarget != true && Time.realtimeSinceStartup < deadline)
                yield return new WaitForFixedUpdate();
            var ctx = cmdr.context;
            Assert.That(ctx?.Senses.HasTarget, Is.True, "the enemy acquires the Nightshade first");

            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);

            cmdr.enabled = false;
            ctx.Update(0.05f);
            Assert.That(ctx.Senses.HasTarget, Is.False, "a concealed enemy drops out of the tracker");
            ctx.Update(1f);
            Assert.That(ctx.Senses.InCombat, Is.True, "the combat-exit grace keeps it in combat a while");
            ctx.Update(3f);
            Assert.That(ctx.Senses.InCombat, Is.False, "and lets it go once the grace runs out");
        }

        [UnityTest]
        public IEnumerator ScriptedEnemy_PressesTheNightshadesLastHeading_WithGunsColdAndNoRing()
        {
            var (_, cmdr) = CreateAIShip(Vector3.zero, team: 0);
            yield return SpawnNightshade(new Vector3(12f, 0f, 0f), team: 1);
            var brain = cmdr.InstallBrain<ScriptedBrain>();
            brain.searchSettings = TestAssets.Load<SearchSettings>("Assets/Settings/AI/SearchSettings.asset");
            Assert.That(brain.searchSettings, Is.Not.Null, "Assets/Settings/AI/SearchSettings.asset");
            brain.decision = new BrainDecision(NavObjective.Anchored(nightshade.Id).Position(0f, 0f, 6f, 1f), engagePrimary: true);
            yield return new WaitForFixedUpdate();
            Assert.That(cmdr.Gunner.HasTarget, Is.True, "the enemy engages the Nightshade first");

            var seen = nightshade.Kinematics;
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);

            brain.decision = null;
            nightshade.Rigidbody.position = GamePlane.PlanePointToWorld(new Vector2(-30f, 0f));
            for (var i = 0; i < 5; i++)
                yield return new WaitForFixedUpdate();

            var navigator = cmdr.Navigator;
            var lead = brain.searchSettings.pressLeadSeconds;
            Assert.That(brain.Search.Active, Is.True, "the search is on for the concealed Nightshade");
            Assert.That(float.IsNaN(navigator.enemyYaw), Is.True, "the search arms no enemy, so no combat ring");
            Assert.That(navigator.ShouldIdle(), Is.False, "it keeps flying the press instead of freezing");
            Assert.That(Vector2.Distance(brain.Search.PressPoint, seen.pos + seen.vel * lead), Is.LessThan(0.1f),
                "a stationary Nightshade is pressed at the point it was last seen");
            Assert.That(cmdr.Gunner.HasTarget, Is.False, "and its guns stay cold");
        }

        [UnityTest]
        public IEnumerator Stealth_FliesPastTheBaseCap_WhileConcealed()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            var baseCap = nightshade.Stats.maxSpeed;
            var full = new FlightInput { thrust = 1f };
            for (var i = 0; i < 200; i++)
            {
                nightshade.Movement.Drive(full);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(nightshade.Kinematics.Speed, Is.LessThanOrEqualTo(baseCap + 0.01f), "the base cap holds before stealth");

            nightshade.Movement.Drive(new FlightInput { thrust = 1f, keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);

            var peak = 0f;
            while (stealth.Active)
            {
                nightshade.Movement.Drive(full);
                yield return new WaitForFixedUpdate();
                peak = Mathf.Max(peak, nightshade.Kinematics.Speed);
            }
            Assert.That(peak, Is.GreaterThan(baseCap * 1.1f), "concealed, it flies well past the base cap");
            Assert.That(nightshade.Dynamics.maxSpeed, Is.EqualTo(baseCap).Within(0.01f), "the cap returns to base when stealth ends");
        }

        [UnityTest]
        public IEnumerator Firing_EndsStealth_AndTheWindowEndsItOtherwise()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);

            var weapons = nightshade.Weapons.Arm(Projectiles);
            var aim = nightshade.transform.position + GamePlane.PlaneDirToWorld(Vector2.up) * 20f;
            for (var i = 0; i < 10 && stealth.Active; i++)
            {
                weapons.Fire(WeaponSlot.Primary, new WeaponCommand { held = true, pressed = i == 0, targetPoint = aim });
                yield return new WaitForFixedUpdate();
            }
            Assert.That(stealth.Active, Is.False, "the first shot ends stealth");
            Assert.That(nightshade.Lock.IsConcealed, Is.False);

            stealth.ResetKeystone();
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);
            var steps = Mathf.CeilToInt(stealth.Window / Time.fixedDeltaTime) + 2;
            for (var i = 0; i < steps; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.False, "unfired, it ends with its window");
        }

        [UnityTest]
        public IEnumerator Ambush_HighDamageShotUsesAtMostTheBudget()
        {
            yield return ActivateAmbush();
            Assert.That(nightshade.ShotDamageScale, Is.EqualTo(2f));
            Assert.That(100f * nightshade.ClaimShotDamageScale(100f), Is.EqualTo(145f).Within(1e-4f));
            Assert.That(stealth.Ambushing, Is.False);
            Assert.That(nightshade.ClaimShotDamageScale(100f), Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator Ambush_RapidShotsSpendExactlyTheSameBudget()
        {
            yield return ActivateAmbush();
            var bonus = 0f;
            for (var i = 0; i < 10; i++)
            {
                Assert.That(nightshade.ShotDamageScale, Is.EqualTo(i < 8 ? 2f : 1f), "peek never spends");
                var scale = nightshade.ClaimShotDamageScale(6f);
                Assert.That(scale, Is.EqualTo(i < 7 ? 2f : i == 7 ? 1.5f : 1f).Within(1e-4f));
                bonus += 6f * (scale - 1f);
            }
            Assert.That(bonus, Is.EqualTo(45f).Within(1e-4f));
            Assert.That(stealth.Ambushing, Is.False);
        }

        [UnityTest]
        public IEnumerator Ambush_OpeningShotBreaksStealth_AndTimeoutEndsUnspentBudget()
        {
            yield return ActivateAmbush();
            var primary = nightshade.Weapons.Primary;
            var aim = nightshade.transform.position + GamePlane.PlaneDirToWorld(Vector2.up) * 20f;
            var opening = primary.Fire(aim, Projectiles);
            Assert.That(opening, Is.Not.Null);
            Assert.That(stealth.Active, Is.False);
            Assert.That(opening.DamageScale, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(stealth.AmbushLingering, Is.True);
            for (var i = 0; i < 100 && stealth.Ambushing; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.Ambushing, Is.False);
            Assert.That(stealth.AmbushLingering, Is.False);
            Assert.That(nightshade.ClaimShotDamageScale(1f), Is.EqualTo(1f));
        }

        private IEnumerator ActivateAmbush()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            Assert.That(nightshade.ShotDamageScale, Is.EqualTo(1f));
            stealth.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(AmbushPath) });
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);
        }

        [UnityTest]
        public IEnumerator SilentRunning_ACoastStaysHidden_AndThrustingSpendsTheWindow()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            stealth.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(SilentRunningPath) });
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);

            var coast = Mathf.CeilToInt(stealth.Window / Time.fixedDeltaTime) + 10;
            for (var i = 0; i < coast; i++)
            {
                nightshade.Movement.Drive(default);
                yield return new WaitForFixedUpdate();
            }
            Assert.That(stealth.Active, Is.True, "a coast past the window stays hidden");

            var thrusting = 0;
            while (stealth.Active && thrusting < coast)
            {
                nightshade.Movement.Drive(new FlightInput { thrust = 1f });
                yield return new WaitForFixedUpdate();
                thrusting++;
            }
            Assert.That(stealth.Active, Is.False, "thrusting spends the window");
            Assert.That(thrusting * Time.fixedDeltaTime, Is.EqualTo(stealth.Window).Within(0.1f), "the window's worth of thrust");
        }

        [UnityTest]
        public IEnumerator QuietOrdnance_AMissileLeavesStealthWhole_ThePrimaryStillBreaksIt([Values] bool held)
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            if (held) stealth.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(QuietOrdnancePath) });
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);

            var launched = 0;
            nightshade.Weapons.Fired += slot => launched += slot == WeaponSlot.Secondary ? 1 : 0;
            var weapons = nightshade.Weapons.Arm(Projectiles);
            var aim = nightshade.transform.position + GamePlane.PlaneDirToWorld(Vector2.up) * 20f;
            weapons.Fire(WeaponSlot.Secondary, new WeaponCommand { held = true, pressed = true, targetPoint = aim });
            Assert.That(launched, Is.EqualTo(1), "test premise: the ordnance leaves");
            Assert.That(stealth.Active, Is.EqualTo(held), held ? "it leaves quietly" : "without Quiet ordnance it shows the ship");
            if (!held) yield break;

            for (var i = 0; i < 10 && stealth.Active; i++)
            {
                weapons.Fire(WeaponSlot.Primary, new WeaponCommand { held = true, pressed = i == 0, targetPoint = aim });
                yield return new WaitForFixedUpdate();
            }
            Assert.That(stealth.Active, Is.False, "the primary still breaks stealth");
        }

        [UnityTest]
        public IEnumerator Exposed_ShowsAConcealedNightshade_OnTheNextFixedStep()
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(nightshade.Lock.IsConcealed, Is.True);

            nightshade.Status.Apply(StatusEffect.Exposed, 1f);
            yield return new WaitForFixedUpdate();
            Assert.That(nightshade.Lock.IsConcealed, Is.False, "an exposed ship shows on the next fixed step");
        }

        private IEnumerator SpawnNightshade(Vector3 at, int team)
        {
            nightshade = Object.Instantiate(TestAssets.Load<Ship>(NightshadePath), at, GamePlane.Rotation);
            nightshade.Initialize(team, 0, Projectiles);
            registry.ActiveShips.Add(nightshade);
            yield return new WaitForFixedUpdate();
            stealth = nightshade.Keystone as Stealth;
            Assert.That(stealth, Is.Not.Null, "Nightshade carries Stealth");
        }

        private Missile LaunchTrackingMissile(Vector2 from)
        {
            var shooter = new GameObject("Shooter").AddComponent<StubShooter>();
            spawned.Add(shooter.gameObject);
            var heading = GamePlane.PlaneDirToWorld(Vector2.up);
            var missile = Object.Instantiate(AssetDatabase.LoadAssetAtPath<Missile>(MissilePath),
                GamePlane.PlanePointToWorld(from), GamePlane.PlanePose(GamePlane.Normal, heading));
            spawned.Add(missile.gameObject);
            missile.Initialize(shooter);
            missile.Launch(heading, nightshade.transform.position);
            missile.SetTarget(nightshade, holdFor: 0f);
            return missile;
        }
    }
}
#endif
