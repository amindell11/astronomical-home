#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using AI;
using AI.Pilots;
using AI.Tactics;
using Combat.Weapons;
using NUnit.Framework;
using Ships;
using Ships.Command;
using Ships.Status;
using Substrate;
using Substrate.Sectors.Factions;
using Substrate.Services;
using Substrate.Services.Units;
using Tests.PlayMode.Common;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Tests.PlayMode.Factions
{
    /// <summary>A Veil rank flown with only an ordnance kit, spawned through the unit service the way a wave spawns it: the weapon slot stays empty, the pilot ranges, holds and aims by its ordnance and fires it at a hero chasing it, and a minion carrying ion mines runs its mine in the open.</summary>
    [TestFixture]
    [Category("AI")]
    public class OrdnanceOnlyEnemyPlayModeTests : PlayModeWorldFixture
    {
        private const string VeilPath = "Assets/Settings/Factions/Veil.asset";
        private const float FightSeconds = 30f;
        private const float HeroChase = 12f;
        // Slower than the minion's reach, so the chaser follows it instead of pinning it hull to hull.
        private const float NoseFirstChase = 8f;
        private const float StartDistance = 20f;
        // The Veil ring's own radius: a stationary hero gives no chase to bring the minion in.
        private const float StationaryStart = 28f;
        private const float BreakAwaySeconds = 4f;
        private const float BreakAwayDistance = 6f;

        private UnitService _unitService;
        private readonly List<Object> _tracked = new();

        [SetUp]
        public override void SetUp()
        {
            base.SetUp();
            var unitServiceGO = Track(new GameObject("UnitService"));
            _unitService = unitServiceGO.AddComponent<UnitService>();
            ShipServices.Compose(_unitService, unitServiceGO.transform, presentationEnabled: false);
        }

        [TearDown]
        public override void TearDown()
        {
            if (_unitService) _unitService.Clear();
            foreach (var item in _tracked)
                if (item) Object.DestroyImmediate(item);
            _tracked.Clear();
            base.TearDown();
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator OrdnanceOnlyMinion_RangesAndAimsByItsOrdnance_AndFiresIt(
            [Values("IonMines", "Grenades", "Missiles")] string ordnance)
        {
            var kit = Weapon(ordnance);
            var minion = Veil().Minion;
            var hero = SpawnHero();
            var enemy = SpawnEnemy(new FactionRank(minion.ship, kit, minion.pilot, null));

            Assert.IsFalse(enemy.Weapons.Primary, "the weapon slot stays empty");
            Assert.IsTrue(enemy.Weapons.Secondary, "the ordnance slot carries the kit");
            Assert.AreEqual(kit.GetType(), enemy.Weapons.Secondary.GetType());

            var flight = (AIFlight)enemy.Flight;
            Assert.IsTrue(flight.Gunner, "an ordnance-only ship is armed");
            Assert.AreEqual(enemy.Weapons.Secondary.HoldRange, flight.context.HoldRange,
                "the pilot holds at its ordnance's range");

            var fired = false;
            enemy.Weapons.Fired += slot => fired |= slot == WeaponSlot.Secondary;
            var ranged = false;
            var aimed = false;
            for (var t = 0f; t < FightSeconds && !(fired && ranged && aimed); t += Time.fixedDeltaTime)
            {
                Chase(hero, enemy, HeroChase);
                yield return new WaitForFixedUpdate();
                if (!flight.context.Senses.HasTarget) continue;
                var situation = Situation.Read(flight.context, Brain(enemy).AuthoredTemper);
                ranged |= situation.myRange > 0f
                          && Mathf.Approximately(situation.myRange, enemy.Weapons.Secondary.FireRange);
                aimed |= flight.Gunner.PrimaryAimReference().live;
            }

            Assert.IsTrue(ranged, "the situation reads the ordnance's range as the ship's own");
            Assert.IsTrue(aimed, "the gunner aims by the ordnance slot");
            Assert.IsTrue(fired, $"the minion fires its {ordnance} within {FightSeconds} s");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator IonMineMinion_RunsItsMineInTheOpen_AndDropsIt()
        {
            var minion = Veil().Minion;
            var hero = SpawnHero();
            var enemy = SpawnEnemy(new FactionRank(minion.ship, Weapon("IonMines"), minion.pilot, null));
            Assert.IsFalse(Brain(enemy).AuthoredTemper.ambushes, "test premise: the Veil minion never hides");

            var dropped = false;
            enemy.Weapons.Fired += slot => dropped |= slot == WeaponSlot.Secondary;
            var ranMines = false;
            for (var t = 0f; t < FightSeconds && !(dropped && ranMines); t += Time.fixedDeltaTime)
            {
                Chase(hero, enemy, HeroChase);
                yield return new WaitForFixedUpdate();
                ranMines |= Brain(enemy).CurrentTactic == Tactic.MineRun;
            }

            Assert.IsTrue(ranMines, "a minion with an ion mine mounted flies the mine run, on its own temper");
            Assert.IsTrue(dropped, "and drops its mine");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator VeilIonMineMinion_FreesItsNose_AndFliesNoseFirst()
        {
            var mines = AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Enemies/Veil/VeilIonMines.prefab");
            Assert.IsNotNull(mines, "VeilIonMines");
            var minion = Veil().Minion;
            var hero = SpawnHero();
            var enemy = SpawnEnemy(new FactionRank(minion.ship, mines, minion.pilot, null));
            var navigator = ((AIFlight)enemy.Flight).Navigator;
            var release = navigator.mpcSettings.aimServoReleaseWeight;

            var aimed = 0;
            var held = 0;
            var moving = 0;
            var noseFirst = 0;
            for (var t = 0f; t < FightSeconds; t += Time.fixedDeltaTime)
            {
                Chase(hero, enemy, NoseFirstChase);
                yield return new WaitForFixedUpdate();
                if (!enemy) break;
                var aim = navigator.sentence.aim;
                if (aim.armed)
                {
                    aimed++;
                    if (aim.weight >= release) held++;
                }
                var k = enemy.Kinematics;
                if (k.vel.magnitude < 4f) continue;
                moving++;
                if (Vector2.Angle(k.Forward, k.vel) < 45f) noseFirst++;
            }

            TestContext.WriteLine($"aimed={aimed} held={held} moving={moving} noseFirst={noseFirst}");
            Assert.That(aimed, Is.GreaterThan(0), "the minion flies the squad fight");
            Assert.AreEqual(0, held, "a gunless mine layer never latches the aim servo on its target");
            Assert.That(moving, Is.GreaterThan(0), "the minion moves");
            Assert.That(noseFirst * 2, Is.GreaterThan(moving),
                $"most moving ticks fly nose-first ({noseFirst}/{moving} within 45 deg of velocity)");
        }

        [UnityTest]
        [Timeout(120000)]
        public IEnumerator VeilIonMineMinion_ClosesOnAStationaryHero_StallsIt_AndBreaksAway()
        {
            var mines = AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Enemies/Veil/VeilIonMines.prefab");
            Assert.IsNotNull(mines, "VeilIonMines");
            var minion = Veil().Minion;
            var hero = SpawnHero();
            var enemy = SpawnEnemy(new FactionRank(minion.ship, mines, minion.pilot, null), StationaryStart);

            var dropAt = -1f;
            var dropDistance = float.NaN;
            var stalledAt = -1f;
            var minDistance = float.MaxValue;
            var breakAway = 0f;
            var moving = 0;
            var noseFirst = 0;
            enemy.Weapons.Fired += slot =>
            {
                if (slot != WeaponSlot.Secondary || dropAt >= 0f) return;
                dropDistance = Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos);
            };
            for (var t = 0f; t < FightSeconds; t += Time.fixedDeltaTime)
            {
                hero.Body.linearVelocity = Vector3.zero;
                yield return new WaitForFixedUpdate();
                if (!enemy) break;
                var distance = Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos);
                minDistance = Mathf.Min(minDistance, distance);
                if (dropAt < 0f && !float.IsNaN(dropDistance)) dropAt = t;
                if (stalledAt < 0f && hero.Status.Has(StatusEffect.Stalled)) stalledAt = t;
                if (dropAt >= 0f) breakAway = Mathf.Max(breakAway, distance - dropDistance);
                var k = enemy.Kinematics;
                if (k.vel.magnitude >= 4f)
                {
                    moving++;
                    if (Vector2.Angle(k.Forward, k.vel) < 45f) noseFirst++;
                }
                if (stalledAt >= 0f && t - dropAt >= BreakAwaySeconds) break;
            }

            TestContext.WriteLine($"dropAt={dropAt:F2}s dropDistance={dropDistance:F2} minDistance={minDistance:F2} "
                + $"stalledAt={stalledAt:F2}s breakAway={breakAway:F2} moving={moving} noseFirst={noseFirst}");
            Assert.That(dropAt, Is.GreaterThanOrEqualTo(0f), $"the minion drops its mine within {FightSeconds} s");
            Assert.That(stalledAt, Is.GreaterThanOrEqualTo(0f), "the mine lands close enough to stall the hero");
            Assert.That(breakAway, Is.GreaterThan(BreakAwayDistance),
                $"with its mine out, the minion opens past {BreakAwayDistance} u from where it dropped");
        }

        // TEMP #2082 diagnostic: the hero flies only through its own thrusters, so stall, momentum and contact all bind.
        [UnityTest]
        [Timeout(180000)]
        public IEnumerator DiagPhysicalChase([Values("A", "B", "C", "Dcap", "Dfull")] string scenario)
        {
            var mines = AssetDatabase.LoadAssetAtPath<WeaponComponent>("Assets/Prefabs/Weapons/Enemies/Veil/VeilIonMines.prefab");
            Assert.IsNotNull(mines, "VeilIonMines");
            var minion = Veil().Minion;
            var contact = scenario is "C" or "Dcap" or "Dfull";
            var hero = SpawnHero();
            var heroMax = hero.Stats.maxSpeed;
            var cap = scenario is "B" or "Dfull" ? heroMax + 10f : HeroChase;
            Ship enemy;
            if (contact)
            {
                var noseOff = Quaternion.Euler(0f, 0f, 110f) * Vector2.up;
                enemy = _unitService.SpawnShip(minion.ship, minion.pilot, 1, GamePlane.PlanePointToWorld(new Vector2(0f, 1.8f)),
                    GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(noseOff)), null,
                    new FactionRank(minion.ship, mines, minion.pilot, null).Loadout);
            }
            else
            {
                enemy = SpawnEnemy(new FactionRank(minion.ship, mines, minion.pilot, null));
            }
            if (scenario is "Dcap" or "Dfull")
            {
                var so = new SerializedObject(hero);
                so.FindProperty("stallDurationScale").floatValue = 0.01f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            yield return new WaitForFixedUpdate();
            if (contact)
            {
                var v = GamePlane.PlaneDirToWorld(Vector2.up) * 12f;
                hero.Body.linearVelocity = v;
                enemy.Body.linearVelocity = v;
                hero.Body.angularVelocity = Vector3.zero;
                enemy.Body.angularVelocity = Vector3.zero;
            }
            var navigator = ((AIFlight)enemy.Flight).Navigator;
            var startD = Vector2.Distance(enemy.Kinematics.pos, hero.Kinematics.pos);

            var dt = Time.fixedDeltaTime;
            int moving = 0, noseFirst = 0, closeTicks = 0, closeStreak = 0, longestClose = 0;
            int pinTicks = 0, pinStreak = 0, longestPin = 0, stalledTicks = 0, drops = 0, ticks = 0;
            var minD = float.MaxValue;
            var maxD = 0f;
            var finalD = 0f;
            var firstStall = -1f;
            var heroSpeedSum = 0f;
            var heroSpeedMax = 0f;
            var tactics = new Dictionary<string, int>();
            var closeTactics = new Dictionary<string, int>();
            var trace = new System.Text.StringBuilder();
            enemy.Weapons.Fired += slot => { if (slot == WeaponSlot.Secondary) drops++; };
            var end = "time";
            for (var t = 0f; t < FightSeconds; t += dt, ticks++)
            {
                Pursue(hero, enemy, cap);
                yield return new WaitForFixedUpdate();
                if (!enemy || !enemy.gameObject.activeInHierarchy) { end = "minion gone"; break; }
                if (!hero || !hero.gameObject.activeInHierarchy) { end = "hero gone"; break; }
                var k = enemy.Kinematics;
                var hk = hero.Kinematics;
                var d = Vector2.Distance(k.pos, hk.pos);
                finalD = d;
                minD = Mathf.Min(minD, d);
                maxD = Mathf.Max(maxD, d);
                heroSpeedSum += hk.vel.magnitude;
                heroSpeedMax = Mathf.Max(heroSpeedMax, hk.vel.magnitude);
                if (hero.Status.Has(StatusEffect.Stalled))
                {
                    stalledTicks++;
                    if (firstStall < 0f) firstStall = t;
                }
                var tactic = Brain(enemy).CurrentTactic?.ToString() ?? "none";
                tactics[tactic] = tactics.GetValueOrDefault(tactic) + 1;
                if (d < 3f) closeTactics[tactic] = closeTactics.GetValueOrDefault(tactic) + 1;
                var fwdVsVel = Vector2.Angle(k.Forward, k.vel);
                var cmd = navigator.CurrentCommand;
                if (k.vel.magnitude >= 4f)
                {
                    moving++;
                    if (fwdVsVel < 45f) noseFirst++;
                }
                if (d < 2.2f) { closeTicks++; closeStreak++; longestClose = Mathf.Max(longestClose, closeStreak); }
                else closeStreak = 0;
                // Sideways pin: glued to the hull, nose well off velocity, strafing hard.
                var pinned = d < 2.2f && k.vel.magnitude >= 4f && fwdVsVel > 60f && Mathf.Abs(cmd.strafe) > 0.8f;
                if (pinned) { pinTicks++; pinStreak++; longestPin = Mathf.Max(longestPin, pinStreak); }
                else pinStreak = 0;
                if (ticks % 25 == 0)
                    trace.AppendLine($"  t={t:F2} d={d:F2} mSpd={k.vel.magnitude:F1} hSpd={hk.vel.magnitude:F1} fwdVsVel={fwdVsVel:F0} "
                        + $"cmd=({cmd.thrust:F2},{cmd.strafe:F2},{cmd.yawTorque:F2}) tactic={tactic} stalled={hero.Status.Has(StatusEffect.Stalled)} drops={drops}");
            }

            var sb = new System.Text.StringBuilder();
            sb.AppendLine($"[2082-PHYS] scenario={scenario} cap={cap:F0} heroMax={heroMax:F1} minionMax={navigator.dynamics.maxSpeed:F1} startD={startD:F2} end={end} ticks={ticks} dt={dt:F4}");
            sb.AppendLine($"[2082-PHYS] {scenario} moving={moving} noseFirst={noseFirst} ({(moving > 0 ? 100f * noseFirst / moving : 0f):F1}%)");
            sb.AppendLine($"[2082-PHYS] {scenario} minD={minD:F2} maxD={maxD:F2} finalD={finalD:F2} close<2.2={closeTicks * dt:F2}s longestClose={longestClose * dt:F2}s");
            sb.AppendLine($"[2082-PHYS] {scenario} pin={pinTicks * dt:F2}s longestPin={longestPin * dt:F2}s firstStall={firstStall:F2}s stalled={stalledTicks * dt:F2}s drops={drops} heroSpdMean={(ticks > 0 ? heroSpeedSum / ticks : 0f):F1} heroSpdMax={heroSpeedMax:F1}");
            sb.AppendLine($"[2082-PHYS] {scenario} tactics={string.Join(",", tactics.Select(p => $"{p.Key}:{p.Value}"))} close<3={string.Join(",", closeTactics.Select(p => $"{p.Key}:{p.Value}"))}");
            sb.Append(trace);
            TestContext.WriteLine(sb.ToString());
            Debug.Log(sb.ToString());
        }

        // A force-limited pursuer: servo the nose onto the minion, hold forward speed at the cap, damp side-slip.
        private static void Pursue(Ship hero, Ship enemy, float cap)
        {
            var k = hero.Kinematics;
            var to = enemy.Kinematics.pos - k.pos;
            var heading = Mathf.Atan2(-to.x, to.y);
            var dyn = hero.Dynamics;
            var yaw = AI.Navigation.Aim.AimServo.YawTorque(k.yaw * Mathf.Deg2Rad, k.yawRate * Mathf.Deg2Rad, heading, 0f,
                in dyn, 0.6f, 0.06f, 8f);
            var fwd = k.Forward;
            var right = new Vector2(fwd.y, -fwd.x);
            var along = Vector2.Dot(k.vel, fwd);
            var thrust = Vector2.Angle(fwd, to) < 60f ? Mathf.Clamp((cap - along) * 0.5f, -1f, 1f) : 0f;
            var strafe = Mathf.Clamp(-Vector2.Dot(k.vel, right) * 0.3f, -1f, 1f);
            hero.Movement.Drive(new FlightInput { thrust = thrust, strafe = strafe, yawTorque = yaw });
        }

        private Ship SpawnHero() =>
            _unitService.SpawnShip(TestAssets.LoadCrimsonPrefab(), null, 0, GamePlane.PlanePointToWorld(Vector2.zero),
                GamePlane.Rotation, null);

        // The mine pays against a chaser, so the hero flies straight at the enemy.
        private static void Chase(Ship hero, Ship enemy, float speed)
        {
            var toEnemy = enemy.Kinematics.pos - hero.Kinematics.pos;
            hero.Body.linearVelocity = GamePlane.PlaneDirToWorld(toEnemy.normalized) * speed;
        }

        private Ship SpawnEnemy(FactionRank rank, float startDistance = StartDistance)
        {
            var at = new Vector2(0f, startDistance);
            var facingHero = GamePlane.PlanePose(GamePlane.Normal, GamePlane.PlaneDirToWorld(-at.normalized));
            return _unitService.SpawnShip(rank.ship, rank.pilot, 1, GamePlane.PlanePointToWorld(at), facingHero,
                null, rank.Loadout);
        }

        private static Pilot Brain(Ship ship) => ship.Flight.GetComponent<Pilot>();

        private static Faction Veil()
        {
            var veil = AssetDatabase.LoadAssetAtPath<Faction>(VeilPath);
            Assert.IsNotNull(veil, VeilPath);
            return veil;
        }

        private static WeaponComponent Weapon(string name)
        {
            var weapon = AssetDatabase.LoadAssetAtPath<WeaponComponent>($"Assets/Prefabs/Weapons/{name}.prefab");
            Assert.IsNotNull(weapon, name);
            return weapon;
        }

        private T Track<T>(T item) where T : Object
        {
            _tracked.Add(item);
            return item;
        }
    }
}
#endif
