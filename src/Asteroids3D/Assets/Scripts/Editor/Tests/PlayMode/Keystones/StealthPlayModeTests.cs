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
        public IEnumerator Stealth_BreaksAMissilesTrack_AndRaisesTheSpeedCap_OnTheStepItStarts()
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
            Assert.That(nightshade.Dynamics.maxSpeed, Is.GreaterThan(nightshade.Stats.maxSpeed),
                "hidden, it can outrun where it was last seen");
        }

        [UnityTest]
        public IEnumerator ScriptedEnemy_StopsShootingOnceTheNightshadeHides_EvenWithItsTriggerHeld()
        {
            var (enemy, cmdr) = CreateAIShip(Vector3.zero, team: 0);
            yield return SpawnNightshade(GamePlane.PlanePointToWorld(new Vector2(0f, 12f)), team: 1);
            var brain = cmdr.InstallBrain<ScriptedBrain>();
            brain.searchSettings = TestAssets.Load<SearchSettings>("Assets/Settings/AI/SearchSettings.asset");
            brain.decision = new BrainDecision(NavObjective.Anchored(nightshade.Id).Position(0f, 0f, 6f, 1f), engagePrimary: true);
            var shots = 0;
            enemy.Weapons.Fired += _ => shots++;
            for (var i = 0; i < 500 && shots < 3; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(shots, Is.GreaterThanOrEqualTo(3), "test premise: the enemy is shooting at the Nightshade");

            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForSeconds(stealth.Window * 0.4f);
            var shotsOnceLost = shots;
            yield return new WaitForSeconds(stealth.Window * 0.4f);

            Assert.That(nightshade.Lock.IsConcealed, Is.True, "test premise: still hidden");
            Assert.That(shots, Is.EqualTo(shotsOnceLost), "its guns go cold while the Nightshade is hidden");
        }

        [UnityTest]
        public IEnumerator Firing_AQuietMissileLeavesStealthWhole_ThePrimaryEndsIt()
        {
            yield return HideHolding(QuietOrdnancePath);
            var launched = 0;
            nightshade.Weapons.Fired += slot => launched += slot == WeaponSlot.Secondary ? 1 : 0;
            var weapons = nightshade.Weapons.Arm(Projectiles);
            var aim = nightshade.transform.position + GamePlane.PlaneDirToWorld(Vector2.up) * 20f;
            weapons.Fire(WeaponSlot.Secondary, new WeaponCommand { held = true, pressed = true, targetPoint = aim });
            Assert.That(launched, Is.EqualTo(1), "test premise: the ordnance leaves");
            Assert.That(stealth.Active, Is.True, "the missile leaves quietly");

            for (var i = 0; i < 10 && stealth.Active; i++)
            {
                weapons.Fire(WeaponSlot.Primary, new WeaponCommand { held = true, pressed = i == 0, targetPoint = aim });
                yield return new WaitForFixedUpdate();
            }
            Assert.That(stealth.Active, Is.False, "the first primary shot ends stealth");
            Assert.That(nightshade.Lock.IsConcealed, Is.False);
        }

        [UnityTest]
        public IEnumerator Ambush_OpeningShotBreaksStealth_AndTimeoutEndsUnspentBudget()
        {
            yield return HideHolding(AmbushPath);
            var scale = nightshade.ShotDamageScale;
            Assert.That(scale, Is.GreaterThan(1f), "hidden, the next shot hits harder");
            var primary = nightshade.Weapons.Primary;
            var aim = nightshade.transform.position + GamePlane.PlaneDirToWorld(Vector2.up) * 20f;
            var opening = primary.Fire(aim, Projectiles);
            Assert.That(opening, Is.Not.Null);
            Assert.That(stealth.Active, Is.False);
            Assert.That(opening.DamageScale, Is.EqualTo(scale).Within(1e-4f));
            Assert.That(stealth.AmbushLingering, Is.True);
            for (var i = 0; i < 100 && stealth.Ambushing; i++)
                yield return new WaitForFixedUpdate();
            Assert.That(stealth.Ambushing, Is.False);
            Assert.That(stealth.AmbushLingering, Is.False);
            Assert.That(nightshade.ClaimShotDamageScale(1f), Is.EqualTo(1f));
        }

        [UnityTest]
        public IEnumerator SilentRunning_ACoastStaysHidden_AndThrustingSpendsTheWindow()
        {
            yield return HideHolding(SilentRunningPath);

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

        private IEnumerator HideHolding(string modPath)
        {
            yield return SpawnNightshade(Vector3.zero, team: 1);
            stealth.Behaviours.Set(new BehaviourMod[] { TestAssets.Load<KeystoneMod>(modPath) });
            nightshade.Movement.Drive(new FlightInput { keystone = 1f });
            yield return new WaitForFixedUpdate();
            Assert.That(stealth.Active, Is.True);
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
